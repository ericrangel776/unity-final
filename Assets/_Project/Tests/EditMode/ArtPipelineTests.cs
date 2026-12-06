using System.Linq;
using DeckArpg.Gameplay;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace DeckArpg.Tests.EditMode
{
    /// <summary>
    /// Guards the Blender -> Unity pipeline with the reward chest prop (ArtSource/environment/prop_chest.blend,
    /// exported by ArtSource/tools/export_fbx.py). If these fail after a re-export, the export settings or the import
    /// rules (DeckArpg.Editor.ArtImportRules) changed.
    /// </summary>
    public class ArtPipelineTests
    {
        private const string ChestFbx = "Assets/_Project/Art/Models/Props/prop_chest.fbx";
        private const string ChestTexture = "Assets/_Project/Art/Textures/Props/prop_chest.png";
        private const string ChestMaterial = "Assets/_Project/Art/Materials/Props/prop_chest.mat";

        private GameObject _chest;

        [SetUp]
        public void SetUp()
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(ChestFbx);
            Assert.IsNotNull(asset, "chest FBX missing: re-run ArtSource/tools/export_fbx.py");
            _chest = Object.Instantiate(asset);
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(_chest);

        [Test]
        public void Chest_IsOneMesh_WithinThePropTriangleBudget()
        {
            var filters = _chest.GetComponentsInChildren<MeshFilter>();
            Assert.AreEqual(1, filters.Length, "props export as one joined mesh");
            int tris = filters[0].sharedMesh.triangles.Length / 3;
            Assert.That(tris, Is.InRange(20, 200), "arena kit budget is 20-200 tris (art-direction.md)");
        }

        [Test]
        public void Chest_HasNoRootRotationOrScale()
        {
            foreach (var t in _chest.GetComponentsInChildren<Transform>())
            {
                Assert.That(Quaternion.Angle(Quaternion.identity, t.localRotation), Is.LessThan(0.01f),
                    t.name + ": the axis change should be baked into the mesh (bake_space_transform)");
                Assert.That(Vector3.Distance(Vector3.one, t.localScale), Is.LessThan(0.0001f),
                    t.name + ": 1 Blender unit should be 1 Unity unit");
            }
        }

        [Test]
        public void Chest_IsMetreScale_AndStandsOnTheOrigin()
        {
            var b = _chest.GetComponentInChildren<Renderer>().bounds;
            Assert.That(b.min.y, Is.EqualTo(0f).Within(0.01f), "base at the origin");
            Assert.That(b.size.y, Is.InRange(0.5f, 0.75f), "height in metres");
            Assert.That(b.size.x, Is.InRange(0.75f, 0.9f), "width in metres");
        }

        [Test]
        public void Chest_FacesPlusZ()
        {
            // Only the latch sticks out of the front (-Y in Blender), so the bounds lean toward Unity's forward.
            var b = _chest.GetComponentInChildren<Renderer>().bounds;
            Assert.That(b.center.z, Is.GreaterThan(0.01f), "front (latch) should face +Z");
        }

        [Test]
        public void ChestTexture_IsPointSampled64px_WithoutMipmaps()
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath(ChestTexture);
            Assert.IsNotNull(importer);
            Assert.AreEqual(FilterMode.Point, importer.filterMode);
            Assert.IsFalse(importer.mipmapEnabled);

            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(ChestTexture);
            Assert.AreEqual(64, tex.width, "props use 64 px textures");
            Assert.AreEqual(64, tex.height);
        }

        [Test]
        public void PropTextures_AreCappedAt64px()
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath(ChestTexture);
            Assert.AreEqual(64, importer.maxTextureSize, "art-direction.md: at most 64 px for props");
        }

        [Test]
        public void ChestMaterial_UsesDsLit_WithoutAnOutline()
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>(ChestMaterial);
            Assert.AreEqual(DsShaders.LitName, mat.shader.name);
            Assert.IsFalse(mat.GetShaderPassEnabled(DsShaders.OutlinePass), "props are not outlined");
            Assert.AreEqual(Color.white, mat.color, "BodyTint-ready white base");
        }

        [Test]
        public void ChestFbx_CarriesNoTexturePaths()
        {
            // The exporter strips image links so no absolute paths from the artist's machine land in git.
            string text = System.Text.Encoding.ASCII.GetString(System.IO.File.ReadAllBytes(ChestFbx));
            StringAssert.DoesNotContain(".png", text);
        }

        [Test]
        public void ChestFbx_CarriesNoAbsolutePaths()
        {
            // Blender writes the absolute .blend path into the FBX header; export_fbx.py overwrites it, so no paths
            // from the artist's machine (with their user folder) land in git.
            string text = System.Text.Encoding.ASCII.GetString(System.IO.File.ReadAllBytes(ChestFbx));
            Assert.IsFalse(System.Text.RegularExpressions.Regex.IsMatch(text, @"[A-Za-z]:[\\/]"),
                "found a drive-letter path in the FBX: re-export with ArtSource/tools/export_fbx.py");
        }

        [Test]
        public void ChestFbx_RemapsItsMaterial_ToTheCommittedAsset()
        {
            var importer = (ModelImporter)AssetImporter.GetAtPath(ChestFbx);
            var remap = importer.GetExternalObjectMap()
                .Where(kv => kv.Key.type == typeof(Material) && kv.Key.name == "prop_chest")
                .Select(kv => kv.Value).FirstOrDefault();
            Assert.IsNotNull(remap, "run DeckArpg/Art/Bind Model Materials");
            Assert.AreEqual(ChestMaterial, AssetDatabase.GetAssetPath(remap));
        }

        [Test]
        public void ChestMaterial_UsesTheChestTexture()
        {
            var mats = _chest.GetComponentsInChildren<Renderer>().SelectMany(r => r.sharedMaterials).ToArray();
            Assert.AreEqual(1, mats.Length);
            Assert.IsNotNull(mats[0].mainTexture, "the chest material should use prop_chest.png");
            Assert.AreEqual("prop_chest", mats[0].mainTexture.name);
        }
    }
}
