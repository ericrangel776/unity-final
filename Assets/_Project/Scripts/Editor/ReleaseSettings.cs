using UnityEditor;
using UnityEditor.Build;
using UnityEngine;

namespace DeckArpg.Editor
{
    /// <summary>
    /// The player settings a release ships with, in one place: the version, the app icon (Belfry's cracked clock face,
    /// drawn by <c>ArtSource/tools/make_icon.py</c>) and the first-launch window (borderless fullscreen; Options switches
    /// to a window). <see cref="ReleaseBuilder"/> applies them before every build. Bump <see cref="Version"/> per release.
    /// Batchmode: <c>-executeMethod DeckArpg.Editor.ReleaseSettings.Apply -quit</c>.
    /// </summary>
    public static class ReleaseSettings
    {
        public const string Version = "0.1.4";
        public const string IconPath = "Assets/_Project/Art/Icons/app_icon.png";
        public const FullScreenMode FirstLaunchMode = FullScreenMode.FullScreenWindow;

        [MenuItem("DeckArpg/Apply Release Settings")]
        public static void Apply()
        {
            PlayerSettings.bundleVersion = Version;
            PlayerSettings.fullScreenMode = FirstLaunchMode;
            PlayerSettings.resizableWindow = true;

            var importer = AssetImporter.GetAtPath(IconPath) as TextureImporter;
            if (importer == null)
            {
                Debug.LogError($"Release icon missing at {IconPath}: run ArtSource/tools/make_icon.py.");
                return;
            }
            // The OS scales the icon down from 1024 px: keep it sharp and uncompressed, with real transparency.
            bool changed = importer.mipmapEnabled || importer.textureCompression != TextureImporterCompression.Uncompressed ||
                           !importer.alphaIsTransparency;
            importer.mipmapEnabled = false;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.alphaIsTransparency = true;
            if (changed) importer.SaveAndReimport();

            var icon = AssetDatabase.LoadAssetAtPath<Texture2D>(IconPath);
            PlayerSettings.SetIcons(NamedBuildTarget.Unknown, new[] { icon }, IconKind.Any);
            AssetDatabase.SaveAssets();
            Debug.Log($"Release settings applied: v{Version}, icon {IconPath}, {FirstLaunchMode} on first launch.");
        }
    }
}
