using System.IO;
using System.Linq;
using DeckArpg.Editor;
using DeckArpg.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace DeckArpg.Tests.EditMode
{
    /// <summary>
    /// Guards for the M5.9 UI assets (docs/specs/m5.9-ui-brand.md, Assets and licences): every font is a hinted-raster
    /// pixel font with its licence, its source and a Credits line, and the UI skin has no empty slot. Step 2 adds the
    /// UI atlas sprites.
    /// </summary>
    public class UiAssetGuardTests
    {
        private static string[] FontPaths() =>
            AssetDatabase.FindAssets("t:Font", new[] { ArtImportRules.FontRoot.TrimEnd('/') })
                .Select(AssetDatabase.GUIDToAssetPath).ToArray();

        [Test]
        public void TheUiFonts_AreInTheProject()
        {
            CollectionAssert.IsSubsetOf(new[] { UiSkinBuilder.DisplayFontPath, UiSkinBuilder.BodyFontPath }, FontPaths());
        }

        [Test]
        public void EveryFont_ImportsAsAHintedRasterDynamicFont()
        {
            foreach (var path in FontPaths())
            {
                var importer = AssetImporter.GetAtPath(path) as TrueTypeFontImporter;
                Assert.IsNotNull(importer, path);
                Assert.AreEqual(FontRenderingMode.HintedRaster, importer.fontRenderingMode, path);
                Assert.AreEqual(FontTextureCase.Dynamic, importer.fontTextureCase, path);
            }
        }

        [Test]
        public void EveryFont_HasItsLicenceAndSource_NextToIt()
        {
            foreach (var path in FontPaths())
            {
                string dir = Path.GetDirectoryName(path);
                bool licence = File.Exists(Path.Combine(dir, "LICENSE.txt")) || File.Exists(Path.Combine(dir, "OFL.txt"));
                Assert.IsTrue(licence, $"{path}: no LICENSE.txt or OFL.txt next to it.");
                Assert.IsTrue(File.Exists(Path.Combine(dir, "SOURCE.md")), $"{path}: no SOURCE.md next to it.");
            }
        }

        [Test]
        public void EveryFont_HasACreditsLine()
        {
            foreach (var path in FontPaths())
            {
                var importer = (TrueTypeFontImporter)AssetImporter.GetAtPath(path);
                string family = importer.fontTTFName;
                Assert.IsFalse(string.IsNullOrEmpty(family), path);
                StringAssert.Contains($"\"{family}\"", FrontEndText.CreditsText, $"{path}: no Credits line.");
            }
        }

        [Test]
        public void UiSkin_Exists_AndHasNoEmptySlot()
        {
            var skin = AssetDatabase.LoadAssetAtPath<UiSkin>(UiSkinBuilder.SkinPath);
            Assert.IsNotNull(skin, $"Missing {UiSkinBuilder.SkinPath}: run DeckArpg/Art/Build UI Skin.");
            CollectionAssert.IsEmpty(skin.MissingSlots());
            Assert.AreEqual(UiSkinBuilder.DisplayFontPath, AssetDatabase.GetAssetPath(skin.DisplayFont));
            Assert.AreEqual(UiSkinBuilder.BodyFontPath, AssetDatabase.GetAssetPath(skin.BodyFont));
        }

        [Test]
        public void UiSkin_LoadsFromResources()
        {
            Assert.IsNotNull(Resources.Load<UiSkin>(UiSkin.ResourcePath));
        }
    }
}
