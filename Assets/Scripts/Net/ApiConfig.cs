using UnityEngine;

namespace MemeHunter.Net
{
    /// <summary>
    /// The ONLY place that knows where the backend lives and how long we wait for it.
    /// </summary>
    public static class ApiConfig
    {
        // Inside the Unity Editor the backend runs on the same Mac.
        const string EditorUrl = "http://localhost:8000";

        // Default for phone builds: the deployed backend (Kamatera server, nginx + Let's Encrypt HTTPS).
        const string DeviceUrl = "https://api.zyangame.online";

        // PlayerPrefs key where the DEV panel stores a temporary address.
        const string OverrideKey = "ApiBaseUrl";

        /// <summary>
        /// The beta build for testers (menu: Meme Hunter / Build Android APK (beta release), which defines BETA_RELEASE):
        /// features that are not ready for them stay hidden (the full onboarding form, the consent screens, Donate, the
        /// DEV buttons). Profile, Collections, Leaderboard and Boosts are shown: they work with the server.
        /// false in the Editor and in development builds: the full UI.
        /// readonly, not const: no "unreachable code" warnings where it is used.
        /// </summary>
#if BETA_RELEASE
        public static readonly bool BetaRelease = true;
#else
        public static readonly bool BetaRelease = false;
#endif

        /// <summary>
        /// Developer buttons (DEV menu, test meme, teleport, net test panel). On inside the Unity Editor and in
        /// development builds (menu: Meme Hunter / Build Android APK defines DEV_TOOLS). Never in the beta build.
        /// </summary>
#if UNITY_EDITOR || DEV_TOOLS
        public static readonly bool ShowDevTools = true;
#else
        public static readonly bool ShowDevTools = false;
#endif

        /// <summary>
        /// Beta: skips the Terms of use and the Allow geolocation &amp; camera screens (the phone still asks for
        /// location and camera the moment the game needs them). Elsewhere (the demo build) they show after registration.
        /// Declared after BetaRelease on purpose: static fields are initialised in the order they are written.
        /// </summary>
        public static readonly bool SkipConsentScreens = BetaRelease;

        /// <summary>
        /// false: the AR screen is the viewfinder and Catch takes the photo in the app.
        /// true: open the phone's camera app instead (the old way, a fallback if the in-app photo is too poor).
        /// </summary>
        public static readonly bool UseNativeCamera = false;

        /// <summary>
        /// Donation page opened by the Donate screen ("?amount=N" is appended). Empty = donations are not open yet:
        /// the screen then says so instead of pretending a payment happened.
        /// </summary>
        public const string DonateUrl = "";

        public const int DefaultTimeoutSeconds = 15;  // normal calls
        public const int SubmitTimeoutSeconds = 90;   // upload of up to 3 photos: can be slow on a weak mobile network

        /// <summary>Address without a trailing slash, e.g. http://192.168.0.12:8000</summary>
        public static string BaseUrl
        {
            get
            {
                var custom = PlayerPrefs.GetString(OverrideKey, string.Empty);
                if (!string.IsNullOrWhiteSpace(custom))
                    return custom.Trim().TrimEnd('/');
#if UNITY_EDITOR
                return EditorUrl;
#else
                return DeviceUrl;
#endif
            }
        }

        public static void SetOverride(string url)
        {
            PlayerPrefs.SetString(OverrideKey, url ?? string.Empty);
            PlayerPrefs.Save();
        }
    }
}
