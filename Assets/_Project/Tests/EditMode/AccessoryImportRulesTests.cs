using DeckArpg.Editor;
using NUnit.Framework;

namespace DeckArpg.Tests.EditMode
{
    /// <summary>
    /// Import rules for the Elite accessories (docs/specs/m5.4a-misprints.md): static like props, 64 px textures, and
    /// the character outline because they are worn on the Blot.
    /// </summary>
    public class AccessoryImportRulesTests
    {
        private const string Models = "Assets/_Project/Art/Models/";
        private const string Textures = "Assets/_Project/Art/Textures/";

        [TestCase(Models + "Accessories/elite_face_down.fbx", true)]
        [TestCase(Models + "Characters/blot.fbx", false)]
        [TestCase(Models + "Props/prop_chest.fbx", false)]
        [TestCase(Models + "elite_face_down.fbx", false)]
        [TestCase(Textures + "Accessories/elite_face_down.png", false)]
        public void IsAccessory_OnlyUnderTheAccessoriesModelFolder(string path, bool expected) =>
            Assert.AreEqual(expected, ArtImportRules.IsAccessory(path));

        [TestCase(Models + "Accessories/elite_blank_hand.fbx", true)]
        [TestCase(Models + "Props/prop_chest.fbx", true)]
        [TestCase(Models + "Characters/blot.fbx", false)]
        public void AccessoriesAndProps_ImportStatic_CharactersDont(string path, bool isStatic) =>
            Assert.AreEqual(isStatic, ArtImportRules.IsStaticModel(path));

        [TestCase(Textures + "Accessories/elite_house_edge.png", 64)]
        [TestCase(Textures + "Props/prop_chest.png", 64)]
        [TestCase(Textures + "Characters/blot.png", 128)]
        public void AccessoryTextures_AreCappedLikeProps(string path, int max) =>
            Assert.AreEqual(max, ArtImportRules.MaxTextureSizeFor(path));

        [Test]
        public void AccessoryAndCharacterMaterials_GetTheOutline_PropsDont()
        {
            Assert.AreEqual(GreyboxArenaBuilder.OutlinePixels, ArtMaterialBinder.OutlinePixelsFor(Models + "Accessories/elite_face_down.fbx"));
            Assert.AreEqual(GreyboxArenaBuilder.OutlinePixels, ArtMaterialBinder.OutlinePixelsFor(Models + "Characters/blot.fbx"));
            Assert.AreEqual(0f, ArtMaterialBinder.OutlinePixelsFor(Models + "Props/prop_chest.fbx"));
            Assert.Greater(GreyboxArenaBuilder.OutlinePixels, 0f);
        }
    }
}
