using System.Linq;
using MemeHunter.Game;
using MemeHunter.Net;
using MemeHunter.UI.Avatars;
using MemeHunter.UI.Hunt;
using MemeHunter.UI.Kit;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MemeHunter.UI.Profile
{
    /// <summary>
    /// Figma "Profile" (158:15), without the I AM / MY FRIENDS / GLOBAL tabs (no social features):
    /// avatar circle, nickname, age + city, rank, XP bar, coins, daily streak and streak freezes, the XP booster
    /// with its timer and the BOOSTS shop button, BEST MEME CARDS (2x2), close button.
    /// Rank, XP, coins, streak and booster come from the server profile; the cards from the server collection.
    /// </summary>
    public sealed class ProfileScreen : FigmaScreen
    {
        static readonly Color StreakOn = Fig.Hex("FF8A3D");     // today's photo is done: the flame is lit
        static readonly Color StreakOff = Fig.SubText;          // grey until today's photo
        static readonly Color Muted = Fig.MainText.WithAlpha(0.6f);

        bool refreshedThisVisit;                                // one server refresh each time the page is opened

        static int placeCache = -1;                                 // the player's position, from the leaderboard

        protected override void Build(RectTransform root)
        {
            var player = Session.Player;
            BuildAvatar(root);

            var nickname = Fig.Display(root, Nickname(player), 36f, Fig.MainText);
            nickname.alignment = TextAlignmentOptions.MidlineLeft;
            nickname.enableAutoSizing = true;
            nickname.fontSizeMin = 22f;
            nickname.fontSizeMax = 36f;
            nickname.rectTransform.At(164f, 64f, 302f, 42f);

            var rankId = player != null ? player.Rank : null;
            var rank = Fig.Body(root, Ranks.Name(rankId).ToUpperInvariant(), 15f, Chip.Blue, TextWeight.Bold);
            rank.alignment = TextAlignmentOptions.MidlineLeft;
            rank.Tracking(2f);
            rank.rectTransform.At(164f, 112f, 302f, 22f);

            // XP bar: 302x12, XP inside the current rank.
            var (current, needed) = Ranks.Progress(player);
            var topRank = player != null && player.XpToNextRank == null;
            var track = Ui.Rounded("XP Track", root, Chip.Pale, 6f);
            track.raycastTarget = false;
            track.rectTransform.At(164f, 140f, 302f, 12f);
            var fill = Ui.Rounded("XP Fill", root, Color.white, 6f);
            fill.raycastTarget = false;
            fill.gameObject.AddComponent<HorizontalGradientEffect>().SetColors(Fig.XpFrom, Fig.XpTo);
            fill.rectTransform.At(164f, 140f, Mathf.Max(12f, 302f * (topRank ? 1f : (float)current / Mathf.Max(1, needed))), 12f);

            var xpLine = topRank ? $"{player.Xp} XP" : $"{current} / {needed} XP";
            var xp = Fig.Body(root, xpLine, 18f, Fig.MainText, TextWeight.Bold);
            xp.alignment = TextAlignmentOptions.MidlineLeft;
            xp.rectTransform.At(164f, 158f, 170f, 26f);
            var next = Fig.Body(root, topRank ? "Top rank" : $"{needed - current} to next", 15f, Muted, TextWeight.Regular);
            next.alignment = TextAlignmentOptions.MidlineRight;
            next.rectTransform.At(330f, 160f, 136f, 24f);

            // Status chips: streak, freezes, coins (+ the XP booster while one is on).
            var streak = player != null ? player.CurrentStreak : 0;
            var done = player != null && player.StreakDoneToday;
            var streakChip = Chip.Create(root, "Streak", "flame", streak == 1 ? "1 DAY" : streak + " DAYS", true, done ? StreakOn : StreakOff, Color.white, 127f);
            streakChip.At(32f, 208f, 127f, 40f);
            var freezes = player != null ? player.StreakFreezeCount : 0;
            var freezeChip = Chip.Create(root, "Freezes", "snow", $"{freezes}/{BoostShop.MaxFreezes}", false, default, Chip.Blue, 93f);
            freezeChip.At(169f, 208f, 93f, 40f);
            var coinChip = Chip.Create(root, "Coins", "coin", player != null ? player.CurrencyBalance.ToString() : "0", false, default, Chip.Ink, 97f);
            coinChip.At(272f, 208f, 97f, 40f);
            if (player != null && player.BoosterActive)
            {
                var boost = Chip.Create(root, "Boost", "bolt", "x" + player.Booster.Multiplier, true, Chip.Blue, Color.white, 87f);
                boost.At(379f, 208f, 87f, 40f);
            }

            // BOOSTS & FREEZES (the label shows the booster countdown while one is on).
            var (boosts, label) = Widgets.Secondary(root, BoostsLabel(player), BoostShop.Open);
            ((RectTransform)boosts.transform).At(32f, 268f, 434f, 64f);
            boostsLabel = label;

            // Three stat tiles.
            var cardsOwned = ProfileSection.CatalogRarestFirst().Count(m => ProfileSection.Count(m) > 0);
            Widgets.StatTile(root, "TOTAL XP", player != null ? player.Xp.ToString() : "0").At(32f, 352f, 136.67f, 96f);
            Widgets.StatTile(root, "PLACE", placeCache > 0 ? "#" + placeCache : "-").At(180.67f, 352f, 136.67f, 96f);
            Widgets.StatTile(root, "CARDS", cardsOwned.ToString()).At(329.33f, 352f, 136.67f, 96f);

            Widgets.SectionTitle(root, "BEST MEME CARDS", 32f, 468f, 434f);

            // Two best cards (rarest first).
            var best = ProfileSection.CatalogRarestFirst().Where(m => ProfileSection.Count(m) > 0).Take(2).ToList();
            for (var i = 0; i < 2; i++)
            {
                var x = 40f + i * (MemeTile.Width + 34f);
                RectTransform slot;
                if (i < best.Count)
                {
                    var meme = best[i];
                    slot = MemeTile.Card(root, meme, true, ProfileSection.Count(meme), () => MemeCardScreen.Open(meme));
                }
                else
                {
                    slot = MemeTile.Empty(root, () => AppNav.OpenScreen(AppNav.Collections));
                }
                slot.At(x, 512f, MemeTile.Width, MemeTile.Height);
            }

            if (Features.Donate)
            {
                var (donate, _) = Widgets.Secondary(root, "SUPPORT THE PROJECT", DonateScreen.Open);
                ((RectTransform)donate.transform).At(32f, 818f, 434f, 56f);
            }

            if (!Application.isPlaying) return;
            Session.PlayerChanged -= OnPlayerChanged;
            Session.PlayerChanged += OnPlayerChanged;
            ServerProgress.Changed -= OnCollectionChanged;
            ServerProgress.Changed += OnCollectionChanged;
            if (!refreshedThisVisit)
            {
                refreshedThisVisit = true;
                RefreshFromServer();
                if (!AvatarCatalog.HasChoice) StartCoroutine(AskForAvatarWhenShown());
            }
        }

        TextMeshProUGUI boostsLabel;

        static string BoostsLabel(PlayerDto player)
        {
            if (player == null || !player.BoosterActive) return "BOOSTS & FREEZES";
            var left = System.TimeSpan.FromSeconds(player.BoosterSecondsLeft);
            return $"XP x{player.Booster.Multiplier} · {(int)left.TotalHours:00}:{left.Minutes:00}:{left.Seconds:00}";
        }

        void Update()
        {
            // The booster countdown ticks on the phone (from the server's seconds_left).
            if (boostsLabel != null && Session.Player != null && Session.Player.BoosterActive)
                boostsLabel.text = BoostsLabel(Session.Player);
        }

        // ---------- Server data ----------

        async void RefreshFromServer()
        {
            await ServerProgress.RefreshPlayer();                         // coins, rank, XP, streak, booster
            await ServerProgress.Refresh();                               // the caught cards (BEST MEME CARDS)
            if (!Session.HasPlayer) return;
            try
            {
                var board = await Api.GetLeaderboard(Session.PlayerId, 1);
                placeCache = board != null && board.Me != null ? board.Me.Position : -1;
                if (this != null && isActiveAndEnabled) Render();
            }
            catch (ApiException) { }                                       // the tile just shows "-"
        }

        void OnPlayerChanged(PlayerDto _) { if (isActiveAndEnabled) Render(); }
        void OnCollectionChanged() { if (isActiveAndEnabled) Render(); }

        void OnDisable()
        {
            Session.PlayerChanged -= OnPlayerChanged;
            ServerProgress.Changed -= OnCollectionChanged;
            refreshedThisVisit = false;
            AvatarPicker.Close();                                           // leaving Profile: no picker over another page
        }

        /// <summary>
        /// First visit: ask for a face, but only once Profile is really on screen. When the scene loads, every page is
        /// briefly active before the navigator picks one; hiding Profile in that frame stops this coroutine.
        /// </summary>
        System.Collections.IEnumerator AskForAvatarWhenShown()
        {
            yield return null;
            if (isActiveAndEnabled && !AvatarCatalog.HasChoice) AvatarPicker.Open(Rebuild);
        }

        void Rebuild()
        {
            gameObject.SetActive(false);                                    // OnEnable rebuilds with fresh data
            gameObject.SetActive(true);
        }

        void BuildAvatar(RectTransform root)
        {
            // Figma: 183 px circle with a ~5 px #7BB8FF ring (193 px overall) at (17, 86).
            var ring = Ui.Rounded("Avatar Ring", root, Fig.AvatarRing, 56f);
            ring.rectTransform.At(32f, 70f, 112f, 112f);
            var circle = Ui.Rounded("Avatar", ring.transform, new Color32(168, 216, 255, 255), 52f);
            circle.rectTransform.Stretch(4f);
            circle.raycastTarget = false;
            circle.gameObject.AddComponent<Mask>().showMaskGraphic = true;
            var face = Ui.Image("Face", circle.transform, AvatarCatalog.Selected);
            face.rectTransform.Stretch();
            face.rectTransform.offsetMin = new Vector2(-20f, -26f);       // the Figma avatars have margins: fill the circle
            face.rectTransform.offsetMax = new Vector2(20f, 12f);
            face.enabled = face.sprite != null;

            var button = ring.gameObject.AddComponent<Button>();
            button.targetGraphic = ring;
            button.transition = Selectable.Transition.None;
            button.onClick.AddListener(() => AvatarPicker.Open(Rebuild));
        }

        static string Nickname(PlayerDto player) =>
            player != null && !string.IsNullOrEmpty(player.DisplayName) ? player.DisplayName : PlayerPrefs.GetString("Nickname", "Hunter");

        static string Subtitle()
        {
            var city = PlayerPrefs.GetString("City", string.Empty);
            if (!PlayerPrefs.HasKey("Year")) return city;
            var today = System.DateTime.Today;
            var age = today.Year - PlayerPrefs.GetInt("Year");
            if (PlayerPrefs.HasKey("Month"))
            {
                var month = PlayerPrefs.GetInt("Month", 1);
                if (today.Month < month || (today.Month == month && today.Day < PlayerPrefs.GetInt("Day", 1))) age--;
            }
            var text = $"Age {Mathf.Max(0, age)}";
            return city.Length > 0 ? text + ", " + city : text;
        }
    }
}
