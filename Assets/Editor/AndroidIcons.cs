#if UNITY_ANDROID
using UnityEditor;
using UnityEditor.Android;
using UnityEditor.Build;
using UnityEngine;

namespace MemeHunter.EditorTools
{
    /// <summary>
    /// Menu "Meme Hunter / Apply Android Icons": puts the icons from Assets/AppIcon/Android into Player Settings
    /// (adaptive background + foreground, round, legacy). The adaptive foreground is padded so launchers that crop
    /// the icon to a circle or a squircle keep the whole picture. Run once after changing the PNGs.
    /// </summary>
    public static class AndroidIcons
    {
        const string Folder = "Assets/AppIcon/Android/";

        [MenuItem("Meme Hunter/Apply Android Icons")]
        public static void Apply()
        {
            var background = Load("AdaptiveBackground");
            var foreground = Load("AdaptiveForeground");
            var round = Load("IconRound");
            var legacy = Load("IconLegacy");
            if (background == null || foreground == null || round == null || legacy == null) return;

            var target = NamedBuildTarget.Android;

            var adaptive = PlayerSettings.GetPlatformIcons(target, AndroidPlatformIconKind.Adaptive);
            foreach (var icon in adaptive) icon.SetTextures(background, foreground);
            PlayerSettings.SetPlatformIcons(target, AndroidPlatformIconKind.Adaptive, adaptive);

            var roundIcons = PlayerSettings.GetPlatformIcons(target, AndroidPlatformIconKind.Round);
            foreach (var icon in roundIcons) icon.SetTexture(round);
            PlayerSettings.SetPlatformIcons(target, AndroidPlatformIconKind.Round, roundIcons);

            var legacyIcons = PlayerSettings.GetPlatformIcons(target, AndroidPlatformIconKind.Legacy);
            foreach (var icon in legacyIcons) icon.SetTexture(legacy);
            PlayerSettings.SetPlatformIcons(target, AndroidPlatformIconKind.Legacy, legacyIcons);

            AssetDatabase.SaveAssets();
            Debug.Log("Android icons applied (adaptive, round, legacy).");
        }

        static Texture2D Load(string name)
        {
            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(Folder + name + ".png");
            if (texture == null) Debug.LogError("Missing icon: " + Folder + name + ".png");
            return texture;
        }
    }
}
#endif
