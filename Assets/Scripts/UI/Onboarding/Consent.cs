using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;
#if UNITY_ANDROID
using UnityEngine.Android;
#endif

namespace MemeHunter.UI.Onboarding
{
    /// <summary>
    /// The player's consent to the terms / privacy policy (stored on the device with the policy version)
    /// and the two phone permissions the game needs: location and camera.
    /// </summary>
    public static class Consent
    {
        /// <summary>Fallback consent version until the server's notice (GET /privacy-notice) was downloaded once.</summary>
        public const int PolicyVersion = 1;

        const string VersionKey = "ConsentPolicyVersion";          // old key: the number accepted before the notice came from the server
        const string NoticeVersionKey = "ConsentNoticeVersion";    // the consent_version the player accepted
        const string LatestKey = "PrivacyLatestVersion";           // the newest consent_version the server announced
        const string NoticeJsonKey = "PrivacyNoticeJson";
        const string AtKey = "ConsentAcceptedAt";

        public struct Section
        {
            public string Title, Body;
        }

        public static string LatestVersion => PlayerPrefs.GetString(LatestKey, PolicyVersion.ToString());

        public static string AcceptedVersion
        {
            get
            {
                var version = PlayerPrefs.GetString(NoticeVersionKey, string.Empty);
                if (version.Length == 0 && PlayerPrefs.GetInt(VersionKey, 0) >= 1) return "1";
                return version;
            }
        }

        /// <summary>The player agreed to the current version of the notice.</summary>
        public static bool Accepted => AcceptedVersion == LatestVersion;

        /// <summary>The player agreed to some version once (so a different one means "Consent updated").</summary>
        public static bool EverAccepted => AcceptedVersion.Length > 0;

        public static void Accept()
        {
            PlayerPrefs.SetString(NoticeVersionKey, LatestVersion);
            PlayerPrefs.SetInt(VersionKey, PolicyVersion);
            PlayerPrefs.SetString(AtKey, DateTime.UtcNow.ToString("o"));   // when consent was given (for the record)
            PlayerPrefs.Save();
        }

        // ---------- The notice text (server, with the Figma text as a fallback) ----------

        static readonly Section[] Fallback =
        {
            new Section { Title = "Who processes your data", Body = "Operator name and contact e-mail (filled before release)." },
            new Section { Title = "What we collect and why", Body = "Player ID and nickname, year of birth, consent version, game progress, the place and time of each photo, and the photo itself. Your live location is used only to show cards and is not stored." },
            new Section { Title = "Photos", Body = "Re-saved without metadata. Seen only by volunteers and admins. Photos with recognisable people, readable number plates or restricted sites are rejected." },
            new Section { Title = "Who we share data with", Body = "Accepted photos, the place and the accessibility assessment go to doskaz.kz. Your nickname and player ID are not sent." },
            new Section { Title = "Where the data is stored", Body = "During the beta: a server in France. For a public release: a server in Kazakhstan." },
            new Section { Title = "Your rights", Body = "Ask what we store, correct it, withdraw consent or ask us to delete it." },
        };

        public static List<Section> NoticeSections()
        {
            try
            {
                var json = PlayerPrefs.GetString(NoticeJsonKey, string.Empty);
                if (json.Length > 0)
                {
                    var parsed = ParseSections(JToken.Parse(json));
                    if (parsed.Count > 0) return parsed;
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning("Privacy notice cache is unreadable: " + e.Message);
            }
            return new List<Section>(Fallback);
        }

        static List<Section> ParseSections(JToken token)
        {
            var list = new List<Section>();
            if (!(token is JObject obj)) return list;

            if ((obj["sections"] ?? obj["items"]) is JArray array)
            {
                foreach (var item in array.OfType<JObject>())
                {
                    var title = Text(item, "title", "heading", "name") ?? string.Empty;
                    var body = item["body"] ?? item["text"] ?? item["content"];
                    var text = body is JArray lines ? string.Join("\n", lines.Select(l => l.ToString())) : body?.ToString();
                    if (!string.IsNullOrEmpty(text)) list.Add(new Section { Title = title, Body = text });
                }
            }
            else
            {
                var text = Text(obj, "text", "body", "content", "notice");
                if (!string.IsNullOrEmpty(text)) list.Add(new Section { Title = string.Empty, Body = text });
            }
            return list;
        }

        static string Text(JObject obj, params string[] names)
        {
            foreach (var name in names)
            {
                var value = obj[name];
                if (value != null && value.Type != JTokenType.Null && value.Type != JTokenType.Array && value.Type != JTokenType.Object)
                    return value.ToString();
            }
            return null;
        }

        /// <summary>
        /// Downloads the notice and its consent_version (once per start, quiet when offline). If the player agreed to
        /// an older version, the "Consent updated" screen opens.
        /// </summary>
        public static async void RefreshNotice()
        {
            if (MemeHunter.Net.ApiConfig.SkipConsentScreens) return;
            try
            {
                var token = await MemeHunter.Net.Api.GetPrivacyNotice();
                if (token is JObject obj)
                {
                    var version = Text(obj, "consent_version", "version");
                    if (!string.IsNullOrEmpty(version)) PlayerPrefs.SetString(LatestKey, version);
                    PlayerPrefs.SetString(NoticeJsonKey, obj.ToString(Newtonsoft.Json.Formatting.None));
                    PlayerPrefs.Save();
                }
            }
            catch (MemeHunter.Net.ApiException)
            {
                return;                                                    // offline: the saved notice stays
            }
            if (EverAccepted && !Accepted && !ConsentFlow.IsOpen) ConsentFlow.ShowUpdated(null);
        }

        /// <summary>Opens this app's page in the phone settings (to turn location / camera on again).</summary>
        public static void OpenSettings()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
                using var activity = player.GetStatic<AndroidJavaObject>("currentActivity");
                var package = activity.Call<string>("getPackageName");
                using var uriClass = new AndroidJavaClass("android.net.Uri");
                using var uri = uriClass.CallStatic<AndroidJavaObject>("fromParts", "package", package, null);
                using var intent = new AndroidJavaObject("android.content.Intent", "android.settings.APPLICATION_DETAILS_SETTINGS", uri);
                intent.Call<AndroidJavaObject>("addFlags", 0x10000000);
                activity.Call("startActivity", intent);
            }
            catch (Exception e)
            {
                Debug.LogWarning("Could not open the settings: " + e.Message);
            }
#elif UNITY_IOS && !UNITY_EDITOR
            Application.OpenURL("app-settings:");
#endif
        }

        // ---------- Permissions ----------

        public static bool HasLocation
        {
            get
            {
#if UNITY_ANDROID && !UNITY_EDITOR
                return Permission.HasUserAuthorizedPermission(Permission.FineLocation);
#elif UNITY_IOS && !UNITY_EDITOR
                return Input.location.isEnabledByUser && Input.location.status != LocationServiceStatus.Failed;
#else
                return true;                                      // Editor / desktop: nothing to ask
#endif
            }
        }

        public static bool HasCamera
        {
            get
            {
#if UNITY_ANDROID && !UNITY_EDITOR
                return Permission.HasUserAuthorizedPermission(Permission.Camera);
#elif UNITY_IOS && !UNITY_EDITOR
                return Application.HasUserAuthorization(UserAuthorization.WebCam);
#else
                return true;
#endif
            }
        }

        /// <summary>Shows the system dialog for location; calls back with the result.</summary>
        public static void RequestLocation(Action<bool> done)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            Request(Permission.FineLocation, done);
#elif UNITY_IOS && !UNITY_EDITOR
            Input.location.Start();                               // iOS shows its dialog when location starts
            done?.Invoke(Input.location.isEnabledByUser);
#else
            done?.Invoke(true);
#endif
        }

        public static void RequestCamera(Action<bool> done)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            Request(Permission.Camera, done);
#elif UNITY_IOS && !UNITY_EDITOR
            var op = Application.RequestUserAuthorization(UserAuthorization.WebCam);
            op.completed += _ => done?.Invoke(Application.HasUserAuthorization(UserAuthorization.WebCam));
#else
            done?.Invoke(true);
#endif
        }

#if UNITY_ANDROID && !UNITY_EDITOR
        static void Request(string permission, Action<bool> done)
        {
            if (Permission.HasUserAuthorizedPermission(permission)) { done?.Invoke(true); return; }
            var callbacks = new PermissionCallbacks();
            callbacks.PermissionGranted += _ => done?.Invoke(true);
            callbacks.PermissionDenied += _ => done?.Invoke(false);      // also "don't ask again" (Unity 6)
            Permission.RequestUserPermission(permission, callbacks);
        }
#endif
    }
}
