using System;
using System.Collections.Generic;
using MemeHunter.Dev;
using MemeHunter.Net;
using MemeHunter.UI;               // ARGameUIController marks the AR scene; AppNav
using MemeHunter.UI.Hunt;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MemeHunter.Game
{
    /// <summary>
    /// Game logic of one hunt: find nearest card -> claim -> walk (distance drives the HUD) -> catch (photo + upload).
    /// Lives only in the AR scene. It is created from code when a scene with the designer's ARGameUIController
    /// loads; the old overlay is hidden and replaced by the code-built HuntHud (Figma "Game" section).
    /// </summary>
    public sealed class HuntController : MonoBehaviour
    {
        public static HuntController Instance { get; private set; }

        const double CatchRadiusM = 30.0;        // closer than this -> the meme appears, Catch can be used
        const double LeaveRadiusM = 50.0;        // Near is left only beyond this (GPS jumps indoors, so no flicker at 30 m)
        const double MaxSearchRadiusM = 3000.0;  // cards farther than this are ignored (server returns all for now)
        const double CatchAllowedM = CatchRadiusM * 2;   // GPS tolerance when the photo is actually sent
        const int MaxClaimAttempts = 5;                  // cards tried one after another when other hunters take them first
        const int PhotosPerHunt = 3;                     // photo 1 is the Catch, photos 2 and 3 are taken from other angles
        const float HoldStillSeconds = 0.6f;             // the phone must be this long steady before an automatic photo
        const float NewAngleDegrees = 25f;               // a new photo needs a turn of at least this much ...
        const float NewPositionMeters = 1f;              // ... or a step of at least this much from every earlier photo

        HuntHud hud;
        ClaimDto hunt;                           // the claimed card (exact coordinates) or null
        bool busy;                               // a network call / photo is in progress
        float nextCheck;                         // distance is evaluated twice a second, not every frame
        double lastDistanceM = -1;
        double lastAccuracyM;                    // GPS error radius of the last position (DEV label)
        bool near;
        bool shutterPressed;                     // the Take photo button was tapped while collecting photos

        // ---------- Automatic creation when the AR scene loads ----------

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterAssembliesLoaded)]
        static void Hook()
        {
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            // Only the scene that contains the designer's AR controller is the hunt scene.
            var arUi = FindFirstObjectByType<ARGameUIController>();
            if (arUi == null) return;

            arUi.transform.root.gameObject.SetActive(false);    // old overlay: replaced by HuntHud
            new GameObject("HuntController").AddComponent<HuntController>();
        }

        // ---------- Lifecycle ----------

        void Awake() { Instance = this; }
        void OnDestroy() { if (Instance == this) Instance = null; }

        async void Start()
        {
            TemplateUiCleanup.Run();                        // no tap-to-place cubes / template prompts in the hunt
            hud = HuntHud.Create();
            hud.CatchRequested += OnCatchPressed;
            hud.StartHuntRequested += StartHunt;

            hunt = Session.ActiveHunt;                      // resume a hunt after restarting the app
            if (hunt != null && Session.HuntExpired(hunt))  // the 30 minutes ran out while the app was closed
            {
                Session.ClearHunt();
                hunt = null;
                HuntErrors.TimeUp();
            }
            if (hunt == null)
            {
                hud.SetPhase(HuntPhase.NoHunt);
                if (AppNav.StartHuntOnOpen)                 // opened from the map's Camera / "Start hunt" button
                {
                    AppNav.StartHuntOnOpen = false;
                    StartHunt();
                }
                return;
            }

            hud.SetRarity(hunt.Rarity);
            hud.SetTarget(hunt.Lat, hunt.Lng);
            hud.SetPhase(HuntPhase.Walking);
            if (!await Geo.StartAsync())
                HuntErrors.LocationDenied();
        }

        void Update()
        {
            if (hunt == null || busy || Time.unscaledTime < nextCheck) return;
            nextCheck = Time.unscaledTime + 0.5f;

            if (Session.HuntExpired(hunt)) { ExpireHunt(); return; }
            hud.SetTimeLeft(Session.HuntTimeLeft(hunt));

            if (!Geo.TryGetFix(out var fix)) return;
            lastDistanceM = Geo.DistanceMeters(fix.Lat, fix.Lng, hunt.Lat, hunt.Lng);
            lastAccuracyM = fix.AccuracyM;
            hud.SetDistance(lastDistanceM);

            // Entering Near needs <= 30 m, leaving it needs > 50 m (hysteresis), so a jumping GPS does not
            // switch back and forth. Only act when the state really changes.
            var wantNear = lastDistanceM <= (near ? LeaveRadiusM : CatchRadiusM);
            if (wantNear == near) return;
            near = wantNear;
            if (near)
            {
                MemeSpawner.Show(hunt.Rarity, hunt.CardId);              // the meme appears in the camera view
                Handheld.Vibrate();                         // "it's here!"
            }
            else
            {
                MemeSpawner.Hide();
            }
            hud.SetPhase(near ? HuntPhase.Near : HuntPhase.Walking);
        }

        // ---------- Start a hunt ----------

        /// <summary>Finds the nearest card and claims it. Safe to call from any button.</summary>
        public async void StartHunt()
        {
            if (busy || hunt != null) return;

            busy = true;
            hud.SetPhase(HuntPhase.Searching);
            var started = false;
            try
            {
                if (!await EnsurePlayer()) return;

                if (!await Geo.StartAsync())
                {
                    HuntErrors.LocationDenied();
                    return;
                }
                if (!Geo.TryGetFix(out var fix))
                {
                    HuntErrors.NoGps();
                    return;
                }

                // 1) Ask the server which cards exist and pick the nearest one
                //    (the server rounds positions to ~100 m, good enough for choosing).
                var cards = await Api.GetNearby(fix.Lat, fix.Lng);
                var candidates = new List<(NearbyCardDto card, double distance)>();
                foreach (var card in cards)
                {
                    var d = Geo.DistanceMeters(fix.Lat, fix.Lng, card.ApproxLat, card.ApproxLng);
                    if (d <= MaxSearchRadiusM) candidates.Add((card, d));
                }
                if (candidates.Count == 0)
                {
                    UI.Kit.Popup.Show("No memes here yet", "There are no memes around you right now. New ones appear every day, so check again later!");
                    return;
                }
                candidates.Sort((a, b) => a.distance.CompareTo(b.distance));   // cards at the same spot come in random order

                // 2) Claim the nearest one: the answer contains the EXACT place. If another hunter took it a moment
                //    earlier (the server answers 400), try the next nearest card.
                ClaimDto claim = null;
                for (var i = 0; i < candidates.Count && i < MaxClaimAttempts && claim == null; i++)
                {
                    try
                    {
                        claim = await Api.ClaimCard(candidates[i].card.Id, Session.PlayerId);
                    }
                    catch (ApiException e) when (e.StatusCode == 400)
                    {
                        // taken or not available: next card
                    }
                }
                if (claim == null)
                {
                    UI.Kit.Popup.Show("Too late!", "The memes around you were just caught by other hunters. Try again in a moment!");
                    return;
                }
                Session.SaveHunt(claim);                     // survives an app restart
                hunt = claim;
                near = false;
                nextCheck = 0f;                              // evaluate the distance on the next frame
                hud.SetRarity(claim.Rarity);
                hud.SetTarget(claim.Lat, claim.Lng);
                started = true;
            }
            catch (ApiException e)
            {
                HuntErrors.From(e);                          // e.g. offline, or someone claimed it a second ago
            }
            finally
            {
                busy = false;
                hud.SetPhase(started ? HuntPhase.Walking : HuntPhase.NoHunt);
            }
        }

        /// <summary>DEV: places a local test meme ~80 m north of the player and starts hunting it (no server).</summary>
        public void StartTestHunt(string rarity = "legendary")
        {
            if (busy || !Geo.TryGetFix(out var fix)) return;
            if (hunt != null) CancelHunt();
            hunt = TestMeme.SpawnNear(fix.Lat, fix.Lng, rarity);
            near = false;
            nextCheck = 0f;
            hud.SetRarity(hunt.Rarity);
            hud.SetTarget(hunt.Lat, hunt.Lng);
            hud.SetPhase(HuntPhase.Walking);
        }

        /// <summary>Same as tapping the Catch button (used by the editor simulation).</summary>
        public void Catch() => OnCatchPressed();

        /// <summary>
        /// Creates the server player from the onboarding nickname if this device has none yet. Once per run the saved
        /// id is checked: after a server reset it is unknown (404) and every hunt failed with "Player not found",
        /// so it is forgotten and the player registers again.
        /// </summary>
        static async Awaitable<bool> EnsurePlayer()
        {
            if (Session.HasPlayer)
            {
                try
                {
                    Session.SetPlayer(await Api.GetPlayer(Session.PlayerId));   // also refreshes the coin balance
                    return true;
                }
                catch (ApiException e) when (e.StatusCode == 404)
                {
                    Session.Clear();     // the server does not know this player any more (database reset): register again
                }
            }
            var nickname = PlayerPrefs.GetString("Nickname", string.Empty);
            if (string.IsNullOrWhiteSpace(nickname)) nickname = "Hunter";
            var player = await Api.CreatePlayer(nickname);   // ApiException is handled by the caller
            Session.SavePlayer(player);
            return true;
        }

        /// <summary>Forget the local hunt (the card stays claimed on the server).</summary>
        public void CancelHunt()
        {
            hunt = null;
            near = false;
            lastDistanceM = -1;
            Session.ClearHunt();
            MemeSpawner.Hide();
            hud.SetDistance(-1);
            hud.ClearTarget();
            hud.SetPhase(HuntPhase.NoHunt);
        }

        /// <summary>The claim ran out (30 minutes): the server gave the card back to everyone.</summary>
        void ExpireHunt()
        {
            CancelHunt();
            HuntErrors.TimeUp();
        }

        // ---------- Catch: photo -> upload -> reveal ----------

        async void OnCatchPressed()
        {
            if (busy || hunt == null) return;
            if (Session.HuntExpired(hunt)) { ExpireHunt(); return; }

            // Position at the moment of pressing (before the photo is taken).
            if (!Geo.TryGetFix(out var fix))
            {
                HuntErrors.NoGps();
                return;
            }
            if (Geo.DistanceMeters(fix.Lat, fix.Lng, hunt.Lat, hunt.Lng) > CatchAllowedM)
            {
                UI.Kit.Popup.Show("Too far away", "The meme slipped away! Walk a bit closer and try again.");
                return;
            }

            if (TestMeme.IsTest(hunt.CardId))
            {
                // Local test meme: no photo, no upload. Nothing leaves the phone.
                ShutterFlash.Play();
                var caught = hunt;
                CancelHunt();
                var progress = PlayerProgress.RecordCatch(caught.CardId, caught.Rarity);
                CatchReveal.Show(progress, caught.Rarity, TestMeme.Reward(caught.Rarity));
                return;
            }

            busy = true;
            try
            {
                // 1) Photo of the AR view: every canvas and the meme itself are hidden for that frame.
                var jpeg = await PhotoCapture.TakeAsync();
                if (jpeg == null) return;                    // cancelled: the hunt stays active, the player can retry

                // 2) Photos 2 and 3: the game takes them itself from other angles (or the Take photo button does).
                var photos = new List<byte[]> { jpeg };
                if (!await CollectMorePhotosAsync(photos)) return;   // the player left, or the 30 minutes ran out

                // 3) Upload all photos in one request (can take many seconds: the backend forwards them to doskaz.kz)
                hud.SetBusy("Catching the meme...");
                var result = await Api.SubmitPhotos(Session.PlayerId, hunt.CardId, fix.Lat, fix.Lng, photos);

                if (result.Status == "sent")
                {
                    var caught = hunt;
                    Session.ClearHunt();
                    hunt = null;
                    near = false;
                    lastDistanceM = -1;
                    MemeSpawner.Hide();
                    hud.SetBusy(null);
                    hud.SetDistance(-1);
                    hud.ClearTarget();
                    hud.SetPhase(HuntPhase.NoHunt);

                    PlayerProgress.RecordCatch(caught.CardId, caught.Rarity);   // the phone's own record (fallback, simulations)
                    CatchReveal.ShowServer(caught.CardId, caught.Rarity, result, Session.Player, GoToMap);
                    await RefreshPlayer();                    // new coins, XP, rank, streak for Profile
                    _ = ServerProgress.Refresh();             // the new card in the collection
                }
                else
                {
                    // The backend could not hand it to doskaz (e.g. expired token): the catch fails, the hunt stays.
                    HuntErrors.Generic("The meme got away this time. Please try catching it again in a moment.");
                }
            }
            catch (ApiException e)
            {
                if (e.StatusCode == 400 && e.Message.IndexOf("claimed by this player", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    // The claim ran out (or the server released the card): this photo can no longer count.
                    ExpireHunt();
                }
                else if (e.StatusCode == 404)
                {
                    // The server does not know this player or card any more (database reset): this hunt can never finish.
                    if (e.Message.IndexOf("player", StringComparison.OrdinalIgnoreCase) >= 0) Session.Clear();
                    CancelHunt();
                    HuntErrors.Generic("This meme is not available any more. Start a new hunt!");
                }
                else
                {
                    HuntErrors.From(e);                       // offline / timeout / server error: the hunt stays active
                }
            }
            finally
            {
                busy = false;
                if (hud != null) hud.SetBusy(null);           // the player may already have left the AR screen
            }
        }

        // ---------- Photos 2 and 3 ----------

        /// <summary>
        /// Photo 1 is the catch moment. The other photos are taken automatically when the phone is held steady after a turn
        /// of at least 25 degrees or a step of 1 m, and the picture is sharp and bright enough. The Take photo button is the
        /// manual fallback. Returns false when the hunt ended or the player left the screen meanwhile.
        /// </summary>
        async Awaitable<bool> CollectMorePhotosAsync(List<byte[]> photos)
        {
            var poses = new List<(Vector3 position, Vector3 forward)>();
            NotePose(poses);                                  // where photo 1 was taken
            var steadyFor = 0f;
            var rejected = 0;
            var cooldown = 0.8f;
            shutterPressed = false;
            hud.ShutterRequested += OnShutter;
            try
            {
                while (photos.Count < PhotosPerHunt)
                {
                    if (this == null || hud == null) return false;
                    if (hunt == null) return false;
                    if (Session.HuntExpired(hunt)) { ExpireHunt(); return false; }

                    var dt = Time.unscaledDeltaTime;
                    cooldown -= dt;
                    steadyFor = hud.IsSteady ? steadyFor + dt : 0f;
                    var newAngle = IsNewAngle(poses);
                    hud.SetCollecting(photos.Count, PhotosPerHunt, HintFor(photos.Count, newAngle, steadyFor));

                    if (shutterPressed)
                    {
                        shutterPressed = false;
                        var manual = await PhotoCapture.TakeAsync();
                        if (manual != null) { photos.Add(manual); NotePose(poses); steadyFor = 0f; cooldown = 0.8f; }
                    }
                    else if (AutoShots && newAngle && steadyFor >= HoldStillSeconds && cooldown <= 0f)
                    {
                        // After two rejected pictures the next one is kept anyway, so a dark street cannot block the hunt.
                        var auto = await PhotoCapture.TakeAutoAsync(acceptAny: rejected >= 2);
                        if (auto != null) { photos.Add(auto); NotePose(poses); rejected = 0; steadyFor = 0f; cooldown = 0.8f; }
                        else { rejected++; cooldown = 1.5f; }
                    }
                    await Awaitable.NextFrameAsync();
                }
                return true;
            }
            finally
            {
                if (hud != null) { hud.ShutterRequested -= OnShutter; hud.ClearCollecting(); }
            }
        }

        void OnShutter() => shutterPressed = true;

        /// <summary>The Editor has no camera and the native camera app cannot run by itself: there only the button takes photos.</summary>
        static bool AutoShots
        {
            get
            {
#if UNITY_EDITOR
                return false;
#else
                return !ApiConfig.UseNativeCamera;
#endif
            }
        }

        static string HintFor(int taken, bool newAngle, float steadyFor)
        {
            var label = $"Photo {taken + 1} of {PhotosPerHunt}: ";
            if (!newAngle) return label + "turn or step to a new angle";
            if (!AutoShots) return label + "tap Take photo";
            return label + (steadyFor < HoldStillSeconds ? "hold still..." : "taking it...");
        }

        static bool TryGetPose(out Vector3 position, out Vector3 forward)
        {
            var cam = Camera.main;
            position = cam != null ? cam.transform.position : default;
            forward = cam != null ? cam.transform.forward : default;
            return cam != null;
        }

        static void NotePose(List<(Vector3 position, Vector3 forward)> poses)
        {
            if (TryGetPose(out var position, out var forward)) poses.Add((position, forward));
        }

        /// <summary>true when the camera is far enough (in angle or position) from every earlier photo.</summary>
        static bool IsNewAngle(List<(Vector3 position, Vector3 forward)> poses)
        {
            if (!TryGetPose(out var position, out var forward)) return true;
            foreach (var pose in poses)
                if (Vector3.Angle(pose.forward, forward) < NewAngleDegrees && Vector3.Distance(pose.position, position) < NewPositionMeters)
                    return false;
            return true;
        }

        /// <summary>After the "Meme caught!" popup the player lands on the map again.</summary>
        static void GoToMap() => AppNav.OpenScreen(AppNav.Map);

        /// <summary>Re-reads the player so the new coin balance is available everywhere (Session.PlayerChanged).</summary>
        static async Awaitable RefreshPlayer()
        {
            try
            {
                var player = await Api.GetPlayer(Session.PlayerId);
                Session.SetPlayer(player);
            }
            catch (ApiException)
            {
                // Not critical: Profile fetches the balance again when it opens.
            }
        }

        /// <summary>Editor only: moves the fake GPS position this many meters toward the meme.</summary>
        public void WalkToward(double meters)
        {
            if (hunt == null) return;
            var d = Geo.DistanceMeters(Geo.FakeLat, Geo.FakeLng, hunt.Lat, hunt.Lng);
            var t = d <= meters ? 1.0 : meters / d;
            Geo.FakeLat += (hunt.Lat - Geo.FakeLat) * t;
            Geo.FakeLng += (hunt.Lng - Geo.FakeLng) * t;
        }

        // ---------- Developer panel (hidden when ApiConfig.ShowDevTools = false) ----------

        void OnGUI()
        {
            if (!ApiConfig.ShowDevTools || DevGui.Hidden) return;
            DevGui.Scale();

            GUILayout.BeginArea(new Rect(8, 140, 190, 280));
            GUILayout.Label(hunt == null ? "No active hunt" : $"Distance: {lastDistanceM:F0} m (GPS ±{lastAccuracyM:F0} m)");

            GUI.enabled = !busy;
            if (hunt == null && GUILayout.Button("[DEV] Test meme nearby", GUILayout.Height(34)))
                StartTestHunt();
            if (hunt != null)
            {
                if (GUILayout.Button("[DEV] Cancel hunt", GUILayout.Height(34)))
                    CancelHunt();
#if UNITY_EDITOR
                // The Editor has no GPS: move the fake position instead of walking.
                if (GUILayout.Button("[DEV] Teleport to card", GUILayout.Height(34)))
                { Geo.FakeLat = hunt.Lat; Geo.FakeLng = hunt.Lng; }
                if (GUILayout.Button("[DEV] Walk 10 m closer", GUILayout.Height(34)))
                    WalkToward(10.0);
                if (GUILayout.Button("[DEV] Move 100 m away", GUILayout.Height(34)))
                { Geo.FakeLat = hunt.Lat + 0.0009; Geo.FakeLng = hunt.Lng; }   // 0.0009 deg latitude ~ 100 m
#endif
            }
            GUI.enabled = true;
            GUILayout.EndArea();
        }
    }
}
