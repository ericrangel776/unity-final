using System.IO;
using System.Linq;
using DeckArpg.Editor;
using DeckArpg.Gameplay;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace DeckArpg.Tests.EditMode
{
    /// <summary>
    /// The builder's materials, prefabs and scenes carry the DS look (docs/specs/m5.2-ds-lookdev.md), and the scenes
    /// reference everything the look needs so it ships in player builds.
    /// </summary>
    public class DsSceneAssetTests
    {
        private static readonly string[] Characters = { "Player", "Enemy", "Accent" };
        private static readonly string[] Ground = { "Floor", "Wall" };
        private static readonly string[] Scenes = { GreyboxArenaBuilder.ScenePath, GreyboxArenaBuilder.RunScenePath };
        private static readonly string[] Prefabs = { GreyboxArenaBuilder.PlayerPrefabPath, GreyboxArenaBuilder.DummyPrefabPath };

        private static Material Mat(string name)
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>($"{GreyboxArenaBuilder.MaterialFolder}/{name}.mat");
            Assert.IsNotNull(mat, $"{name}.mat missing");
            return mat;
        }

        [TestCaseSource(nameof(Characters))]
        [TestCaseSource(nameof(Ground))]
        public void BuilderMaterial_UsesDsLit(string name)
        {
            Assert.AreEqual(DsShaders.LitName, Mat(name).shader.name);
        }

        [TestCaseSource(nameof(Characters))]
        public void CharacterMaterial_HasTheOutline(string name)
        {
            var mat = Mat(name);
            Assert.IsTrue(mat.GetShaderPassEnabled(DsShaders.OutlinePass));
            Assert.AreEqual(GreyboxArenaBuilder.OutlinePixels, mat.GetFloat(DsShaders.OutlineWidthId));
        }

        [TestCaseSource(nameof(Ground))]
        public void GroundMaterial_HasNoOutline(string name)
        {
            Assert.IsFalse(Mat(name).GetShaderPassEnabled(DsShaders.OutlinePass));
        }

        [Test]
        public void BlobMaterial_IsTransparentDsUnlitWithTheDiscTexture()
        {
            var mat = Mat(GreyboxArenaBuilder.BlobMaterialName);
            Assert.AreEqual(DsShaders.UnlitName, mat.shader.name);
            Assert.AreEqual((int)UnityEngine.Rendering.RenderQueue.Transparent, mat.renderQueue);
            Assert.IsNotNull(mat.mainTexture, "no disc texture");
            Assert.IsNotEmpty(AssetDatabase.GetAssetPath(mat.mainTexture), "the texture must be an asset to ship");
        }

        [TestCaseSource(nameof(Prefabs))]
        public void CharacterPrefab_EndsWithAColliderlessBlobShadow(string path)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            var root = prefab.transform;
            var blob = root.GetChild(root.childCount - 1).GetComponent<BlobShadow>();
            Assert.IsNotNull(blob, "the blob is not the last child");
            Assert.IsNull(blob.GetComponent<Collider>());
            Assert.AreEqual(GreyboxArenaBuilder.BlobMaterialName, blob.GetComponent<Renderer>().sharedMaterial.name);
            Assert.AreEqual(1, prefab.GetComponentsInChildren<BlobShadow>().Length);
        }

        // Shaders only reached through Shader.Find (FxShapes, BlobShadow at runtime) ship because the scenes use them.
        [TestCaseSource(nameof(Scenes))]
        public void Scene_DependsOnBothDsShaders(string scene)
        {
            var deps = AssetDatabase.GetDependencies(scene, true);
            var shaders = deps.Select(AssetDatabase.LoadAssetAtPath<Shader>).Where(s => s != null).Select(s => s.name).ToArray();
            CollectionAssert.Contains(shaders, DsShaders.LitName);
            CollectionAssert.Contains(shaders, DsShaders.UnlitName);
        }

        [TestCaseSource(nameof(Scenes))]
        public void Scene_HasTheRetroLookOnItsCamera(string scene)
        {
            var deps = AssetDatabase.GetDependencies(scene, true);
            Assert.That(deps, Has.Some.EndsWith("/RetroLook.cs"));
        }

        [Test]
        public void RunScene_HasRoomAtmosphere()
        {
            var deps = AssetDatabase.GetDependencies(GreyboxArenaBuilder.RunScenePath, true);
            Assert.That(deps, Has.Some.EndsWith("/RoomAtmosphere.cs"));
        }

        // Saved with linear fog on (Linear = 1); the run scene's RoomAtmosphere changes the colour per room.
        [TestCaseSource(nameof(Scenes))]
        public void Scene_IsSavedWithLinearFog(string scene)
        {
            string yaml = File.ReadAllText(scene);
            StringAssert.Contains("m_Fog: 1", yaml);
            StringAssert.Contains("m_FogMode: 1", yaml);
        }

        [TestCaseSource(nameof(Scenes))]
        public void Scene_LightCastsNoRealtimeShadows(string scene)
        {
            string yaml = File.ReadAllText(scene);
            StringAssert.DoesNotContain("m_Type: 2", yaml.Substring(yaml.IndexOf("m_Shadows:")), "soft shadows");
            StringAssert.Contains("m_Shadows:\n    m_Type: 0", yaml.Replace("\r\n", "\n"));
        }
    }
}
