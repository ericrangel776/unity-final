using System;
using System.IO;
using System.Linq;
using DeckArpg.Core;
using DeckArpg.Editor;
using DeckArpg.Gameplay;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace DeckArpg.Tests.EditMode
{
    /// <summary>
    /// The M5.5 room kit and set (docs/specs/m5.5-environment.md): static imports, point-sampled tiles at 128 px or less,
    /// pieces within the triangle budget, and place looks that swap only the kit's own slots.
    /// </summary>
    public class EnvironmentKitTests
    {
        private const int MaxTrianglesPerPiece = 200;
        private const int MaxEnvironmentTexture = 128;
        // Obstacles + ledge decor; with the kit (~600 visible) it keeps a room inside the spec's 6-8k tris.
        private const int MaxPropTrianglesPerPlace = 6000;

        [TestCase(ArtImportRules.EnvironmentRoot + "kit_shared.fbx", true)]
        [TestCase(ArtImportRules.EnvironmentRoot + "Props/lobby_desk.fbx", true)]
        [TestCase(ArtImportRules.ModelRoot + "Characters/blot.fbx", false)]
        public void EnvironmentModels_ImportStatic(string path, bool isStatic) =>
            Assert.AreEqual(isStatic, ArtImportRules.IsStaticModel(path));

        [Test]
        public void EnvironmentMaterials_GetNoOutline() =>
            Assert.AreEqual(0f, ArtMaterialBinder.OutlinePixelsFor(RoomSetBuilder.KitPath));

        [TestCase(ArtImportRules.EnvironmentTextureRoot + "MAT_Kit_Side.png")]
        [TestCase(RoomSetBuilder.PlaceTextureRoot + "rush_hour_platform_Floor.png")]
        public void EnvironmentTextures_AreCappedAt128(string path) =>
            Assert.LessOrEqual(ArtImportRules.MaxTextureSizeFor(path), MaxEnvironmentTexture);

        [Test]
        public void EveryEnvironmentTexture_IsPointSampled_WithoutMips_AndSmall()
        {
            var guids = AssetDatabase.FindAssets("t:Texture2D", new[] { ArtImportRules.EnvironmentTextureRoot.TrimEnd('/') });
            Assert.IsNotEmpty(guids, "the kit's textures are committed");
            foreach (var guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var importer = (TextureImporter)AssetImporter.GetAtPath(path);
                Assert.AreEqual(FilterMode.Point, importer.filterMode, path);
                Assert.IsFalse(importer.mipmapEnabled, path);
                var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
                Assert.LessOrEqual(Mathf.Max(tex.width, tex.height), MaxEnvironmentTexture, path);
            }
        }

        [Test]
        public void KitPieces_AreWithinTheTriangleBudget_AndStatic()
        {
            var meshes = AssetDatabase.LoadAllAssetsAtPath(RoomSetBuilder.KitPath).OfType<Mesh>().ToList();
            CollectionAssert.IsSupersetOf(meshes.Select(m => m.name),
                new[] { RoomSetBuilder.WallSegmentMesh, RoomSetBuilder.WallCornerMesh, RoomSetBuilder.FloorMesh });
            foreach (var mesh in meshes)
            {
                int tris = 0;
                for (int i = 0; i < mesh.subMeshCount; i++) tris += (int)mesh.GetIndexCount(i) / 3;
                Assert.That(tris, Is.InRange(2, MaxTrianglesPerPiece), mesh.name);
            }
            var importer = (ModelImporter)AssetImporter.GetAtPath(RoomSetBuilder.KitPath);
            Assert.AreEqual(ModelImporterAnimationType.None, importer.animationType);
            Assert.IsFalse(importer.importAnimation);
        }

        [Test]
        public void TheBuiltSet_IsValid_NamesRealPlaces_AndUsesDsShaders()
        {
            var set = AssetDatabase.LoadAssetAtPath<RoomSet>(RoomSetBuilder.SetPath);
            Assert.IsNotNull(set, "DeckArpg/Art/Build Room Set has been run and its asset committed");
            Assert.IsTrue(set.IsValid);
            var places = Enum.GetValues(typeof(MapCardKind)).Cast<MapCardKind>().Select(k => RoomPalette.For(k).Place)
                .Append(RoomPalette.RunStart.Place).ToList();
            Assert.IsNotEmpty(set.Places);
            foreach (var look in set.Places)
            {
                CollectionAssert.Contains(places, look.place, "a look is keyed by a RoomPalette place");
                var props = look.props != null
                    ? look.props.GetComponentsInChildren<Renderer>(true).SelectMany(r => r.sharedMaterials)
                    : Enumerable.Empty<Material>();
                foreach (var m in new[] { look.side, look.cap, look.floor }.Where(m => m != null).Concat(props))
                {
                    Assert.IsNotNull(m, $"{look.place}: every props slot has a material");
                    StringAssert.StartsWith("DeckArpg/DS", m.shader.name, $"{look.place} {m.name}");
                }
            }
            foreach (var m in set.WallSegment.materials.Concat(set.WallCorner.materials).Concat(set.Floor.materials))
                StringAssert.StartsWith("DeckArpg/DS", m.shader.name, m.name);
        }

        [Test]
        public void EveryRecipeTile_IsInTheArtSources()
        {
            foreach (var r in RoomSetBuilder.Recipes)
            foreach (var slot in new[] { r.Side, r.Cap, r.Floor })
                Assert.IsTrue(File.Exists(RoomSetBuilder.TileRoot + slot.Tile), $"{r.Place}: {slot.Tile}");
        }

        [Test]
        public void EveryRecipeProps_IsAnImportedStaticModel_WithoutColliders()
        {
            foreach (var r in RoomSetBuilder.Recipes.Where(r => r.Props != null))
            {
                string path = RoomSetBuilder.PropsRoot + r.Props;
                var importer = AssetImporter.GetAtPath(path) as ModelImporter;
                Assert.IsNotNull(importer, $"{r.Place}: {path} is imported");
                Assert.IsTrue(ArtImportRules.IsStaticModel(path), path);
                Assert.IsFalse(importer.addCollider, $"{path}: no mesh colliders (RoomDressing adds a box to each OB_ piece)");
                var model = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                Assert.IsEmpty(model.GetComponentsInChildren<Collider>(true), path);
                int tris = model.GetComponentsInChildren<MeshFilter>(true).Sum(f => (int)f.sharedMesh.triangles.Length / 3);
                Assert.LessOrEqual(tris, MaxPropTrianglesPerPlace, $"{r.Place}: props triangle budget");
            }
        }

        [Test]
        public void MaterialsFor_SwapsOnlyTheKitSlotsTheLookSets()
        {
            var shader = Shader.Find("DeckArpg/DS Lit");
            Material M(string name) => new Material(shader) { name = name };
            var side = M(RoomSet.SideMaterial);
            var cap = M(RoomSet.CapMaterial);
            var metal = M("MAT_Kit_Metal");
            var piece = new RoomKitPiece { materials = new[] { side, cap, metal } };
            var look = new RoomPlaceLook { side = M("place_side") };
            try
            {
                var result = RoomSet.MaterialsFor(piece, look);
                CollectionAssert.AreEqual(new[] { look.side, cap, metal }, result, "no cap in the look: the kit's cap stays");
                Assert.AreNotSame(piece.materials, result, "a new array: the kit piece is never changed");
                Assert.AreSame(side, piece.materials[0]);
                CollectionAssert.AreEqual(piece.materials, RoomSet.MaterialsFor(piece, null), "no look: the kit's own");
            }
            finally
            {
                foreach (var m in new[] { side, cap, metal, look.side }) Object.DestroyImmediate(m);
            }
        }

        [TestCase("Rush Hour Platform", "rush_hour_platform")]
        [TestCase("Lost & Found", "lost_found")]
        [TestCase("The Lobby", "the_lobby")]
        public void FileSafe_MakesLowerSnakeCaseNames(string place, string expected) =>
            Assert.AreEqual(expected, RoomSetBuilder.FileSafe(place));
    }
}
