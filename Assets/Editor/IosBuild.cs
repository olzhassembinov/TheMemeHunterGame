using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;
#if UNITY_IOS
using UnityEditor.Callbacks;
using UnityEditor.iOS.Xcode;
#endif

namespace MemeHunter.Editor
{
    /// <summary>
    /// Meme Hunter / Build iOS project (beta release): the Xcode project for TestFlight, with BETA_RELEASE defined
    /// (see ApiConfig.BetaRelease). It goes to ../Builds/MemeHunter-iOS-beta, next to the project folder (outside git).
    /// Then: open Unity-iPhone.xcodeproj in Xcode, Product > Archive, Distribute App > App Store Connect.
    /// </summary>
    public static class IosBuild
    {
        const string OutputPath = "../Builds/MemeHunter-iOS-beta";

        [MenuItem("Meme Hunter/Build iOS project (beta release)")]
        public static void RunRelease()
        {
            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.iOS)
            {
                EditorUtility.DisplayDialog("Meme Hunter",
                    "Switch the platform to iOS first: File > Build Profiles > iOS > Switch Platform.", "OK");
                return;
            }

            var options = new BuildPlayerOptions
            {
                scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray(),
                locationPathName = OutputPath,
                target = BuildTarget.iOS,
                extraScriptingDefines = new[] { "BETA_RELEASE" },
                options = BuildOptions.None
            };
            var summary = BuildPipeline.BuildPlayer(options).summary;
            Debug.Log($"[IosBuild] {summary.result}: {Path.GetFullPath(OutputPath)} ({summary.totalTime})");
            if (summary.result == BuildResult.Succeeded)
                EditorUtility.RevealInFinder(Path.Combine(OutputPath, "Unity-iPhone.xcodeproj"));
        }
    }

#if UNITY_IOS
    /// <summary>
    /// Fixes the Xcode project's Info.plist after every iOS build. Runs after the NativeCamera plugin, which writes
    /// its own generic camera / microphone texts over ours:
    /// - the camera text from Player Settings (what the player sees when iOS asks for the camera);
    /// - a clear microphone text (the game only takes photos and never records sound);
    /// - ITSAppUsesNonExemptEncryption = NO: the app uses only standard HTTPS, so App Store Connect does not ask
    ///   the export compliance question for every upload.
    /// </summary>
    public static class IosPlistFix
    {
        [PostProcessBuild(1000)]
        public static void OnPostprocessBuild(BuildTarget target, string path)
        {
            if (target != BuildTarget.iOS) return;
            var plistPath = Path.Combine(path, "Info.plist");
            var plist = new PlistDocument();
            plist.ReadFromFile(plistPath);
            var root = plist.root;

            if (!string.IsNullOrEmpty(PlayerSettings.iOS.cameraUsageDescription))
                root.SetString("NSCameraUsageDescription", PlayerSettings.iOS.cameraUsageDescription);
            if (root.values.ContainsKey("NSMicrophoneUsageDescription"))
                root.SetString("NSMicrophoneUsageDescription", "Meme Hunter only takes photos and does not record sound.");
            root.SetBoolean("ITSAppUsesNonExemptEncryption", false);

            plist.WriteToFile(plistPath);
        }
    }
#endif
}
