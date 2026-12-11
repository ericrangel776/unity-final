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
    /// pixel font with its licence, its source and a Credits line; every UI sprite is a crisp single sprite with its
    /// 9-slice border; and the UI skin has no empty slot.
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

        private static string[] UiSpritePaths() =>
            AssetDatabase.FindAssets("t:Texture2D", new[] { ArtImportRules.UiTextureRoot.TrimEnd('/') })
                .Select(AssetDatabase.GUIDToAssetPath).ToArray();

        [Test]
        public void TheUiKit_IsInTheProject()
        {
            Assert.GreaterOrEqual(UiSpritePaths().Length, 16, "Run ArtSource/tools/build_ui_atlas.py.");
            Assert.IsTrue(File.Exists(ArtImportRules.UiTextureRoot + ArtImportRules.UiSpriteIndexFile));
        }

        [Test]
        public void EveryUiSprite_IsAPointFilteredUncompressedSingleSprite_WithNoMips()
        {
            foreach (var path in UiSpritePaths())
            {
                var importer = (TextureImporter)AssetImporter.GetAtPath(path);
                Assert.AreEqual(TextureImporterType.Sprite, importer.textureType, path);
                Assert.AreEqual(SpriteImportMode.Single, importer.spriteImportMode, path);
                Assert.AreEqual(FilterMode.Point, importer.filterMode, path);
                Assert.IsFalse(importer.mipmapEnabled, path);
                Assert.AreEqual(TextureImporterCompression.Uncompressed, importer.textureCompression, path);
                Assert.AreEqual(ArtImportRules.UiSpritePixelsPerUnit, importer.spritePixelsPerUnit, path);
            }
        }

        [Test]
        public void EveryUiSprite_ImportsAtItsAuthoredSize()
        {
            Assert.GreaterOrEqual(ArtImportRules.MaxTextureSizeFor(UiSkinBuilder.SpritePath("wordmark")), 256);
            foreach (var path in UiSpritePaths())
            {
                var png = new Texture2D(2, 2);
                Assert.IsTrue(png.LoadImage(File.ReadAllBytes(path)), path);
                var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
                Assert.AreEqual(png.width, sprite.rect.width, path);
                Assert.AreEqual(png.height, sprite.rect.height, path);
                Object.DestroyImmediate(png);
            }
        }

        [Test]
        public void EverySlicedUiSprite_HasTheBorderFromTheIndex()
        {
            string json = File.ReadAllText(ArtImportRules.UiTextureRoot + ArtImportRules.UiSpriteIndexFile);
            foreach (var name in new[] { "panel_felt", "page_ivory", "slip_felt", "slip_ivory", "tab_cardback", "chip_key", "plate_tint" })
            {
                var expected = ArtImportRules.UiSpriteBorder(json, name);
                Assert.AreNotEqual(Vector4.zero, expected, $"{name} has no border in the index.");
                var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(UiSkinBuilder.SpritePath(name));
                Assert.IsNotNull(sprite, name);
                Assert.AreEqual(expected, sprite.border, name);
            }
        }

        [Test]
        public void UiSpriteBorder_ReadsTheNamedSprite_AndIsZeroWhenMissing()
        {
            const string json = "{\"sprites\":[{\"name\":\"a\",\"border\":[1,2,3,4],\"tiled\":false}]}";
            Assert.AreEqual(new Vector4(1, 2, 3, 4), ArtImportRules.UiSpriteBorder(json, "a"));
            Assert.AreEqual(Vector4.zero, ArtImportRules.UiSpriteBorder(json, "b"));
            Assert.AreEqual(Vector4.zero, ArtImportRules.UiSpriteBorder(null, "a"));
            Assert.AreEqual(Vector4.zero, ArtImportRules.UiSpriteBorder("", "a"));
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
