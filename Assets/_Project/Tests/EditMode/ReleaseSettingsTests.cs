using DeckArpg.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;

namespace DeckArpg.Tests.EditMode
{
    /// <summary>
    /// The saved player settings match <see cref="ReleaseSettings"/> (v0.1.1 polish), so a build made without the
    /// builder (File > Build) ships the same version, icon and first-launch window.
    /// </summary>
    public class ReleaseSettingsTests
    {
        [Test]
        public void Version_IsTheReleaseVersion() =>
            Assert.AreEqual(ReleaseSettings.Version, PlayerSettings.bundleVersion);

        [Test]
        public void FirstLaunch_IsBorderlessFullscreen_AndTheWindowCanBeResized()
        {
            Assert.AreEqual(FullScreenMode.FullScreenWindow, PlayerSettings.fullScreenMode);
            Assert.IsTrue(PlayerSettings.resizableWindow, "Options' windowed mode needs a resizable window");
        }

        [Test]
        public void DefaultIcon_IsTheClockFace()
        {
            var icon = AssetDatabase.LoadAssetAtPath<Texture2D>(ReleaseSettings.IconPath);
            Assert.IsNotNull(icon, $"no icon at {ReleaseSettings.IconPath}");
            var icons = PlayerSettings.GetIcons(NamedBuildTarget.Unknown, IconKind.Any);
            Assert.IsNotEmpty(icons, "no default icon set");
            Assert.AreSame(icon, icons[0]);
        }

        [Test]
        public void Icon_IsLargeSquareAndUncompressed_WithTransparentCorners()
        {
            var icon = AssetDatabase.LoadAssetAtPath<Texture2D>(ReleaseSettings.IconPath);
            Assert.IsNotNull(icon);
            Assert.AreEqual(icon.width, icon.height, "square");
            Assert.GreaterOrEqual(icon.width, 256, "the OS scales it down, never up");
            var importer = (TextureImporter)AssetImporter.GetAtPath(ReleaseSettings.IconPath);
            Assert.AreEqual(TextureImporterCompression.Uncompressed, importer.textureCompression);
            Assert.IsFalse(importer.mipmapEnabled);
            Assert.IsTrue(importer.alphaIsTransparency);
            Assert.IsTrue(importer.DoesSourceTextureHaveAlpha(), "the rounded tile's corners are transparent");
        }
    }
}
