using System.Collections.Generic;
using System.Linq;
using DeckArpg.Editor;
using DeckArpg.Gameplay;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace DeckArpg.Tests.EditMode
{
    /// <summary>
    /// Guards the character pipeline with the Blot (ArtSource/characters/blot.blend, exported by
    /// ArtSource/tools/export_character.py, built into a prefab by DeckArpg/Art/Build Character Models).
    /// docs/specs/m5.3-pipeline-pilot.md. If these fail after a re-export, the export settings, the import rules
    /// (ArtImportRules) or the character builder changed.
    /// </summary>
    public class CharacterArtTests
    {
        private const string Fbx = "Assets/_Project/Art/Models/Characters/blot.fbx";
        private const string Texture = "Assets/_Project/Art/Textures/Characters/blot.png";
        private const string MaterialPath = "Assets/_Project/Art/Materials/Characters/blot.mat";
        private const string ModelSet = "Assets/_Project/ScriptableObjects/CharacterModels.asset";
        private const float Frame = 1f / 24f;

        private static readonly Dictionary<string, float> ClipSeconds = new Dictionary<string, float>
        {
            { "Idle", 24 * Frame }, { "Walk", 16 * Frame }, { "WindUp", 12 * Frame },
            { "Swing", 10 * Frame }, { "Hit", 8 * Frame }, { "Death", 12 * Frame },
        };

        private static readonly string[] Bones =
        {
            "root", "hips", "spine", "chest", "neck", "head",
            "upper_arm.L", "forearm.L", "hand.L", "upper_arm.R", "forearm.R", "hand.R",
            "thigh.L", "shin.L", "foot.L", "thigh.R", "shin.R", "foot.R",
        };

        private GameObject blot;

        [SetUp]
        public void SetUp()
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(Fbx);
            Assert.IsNotNull(asset, "Blot FBX missing: re-run ArtSource/tools/export_character.py");
            blot = Object.Instantiate(asset);
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(blot);

        private Transform Bone(string name) =>
            blot.GetComponentsInChildren<Transform>().First(t => t.name == name);

        private static Dictionary<string, AnimationClip> Clips() => CharacterAnimatorBuilder.ModelClips(Fbx);

        [Test]
        public void Importer_IsAGenericRig_WithUncompressedClips_AndNoAxisBake()
        {
            var importer = (ModelImporter)AssetImporter.GetAtPath(Fbx);
            Assert.AreEqual(ModelImporterAnimationType.Generic, importer.animationType);
            Assert.AreEqual(ModelImporterAvatarSetup.CreateFromThisModel, importer.avatarSetup);
            Assert.AreEqual(ModelImporterAnimationCompression.Off, importer.animationCompression,
                "compression would smear the stepped keys");
            Assert.IsFalse(importer.bakeAxisConversion, "on an armature it turns the model to face -Z");
            Assert.IsFalse(importer.optimizeGameObjects, "M5.4 hangs weapons off the hand bones");
            Assert.IsTrue(string.IsNullOrEmpty(importer.motionNodeName), "no root motion node");
        }

        [Test]
        public void Clips_AreTheSixActions_WithTheirLengths_AndOnlyIdleAndWalkLoop()
        {
            var clips = Clips();
            CollectionAssert.AreEquivalent(ClipSeconds.Keys, clips.Keys);
            foreach (var pair in ClipSeconds)
            {
                Assert.AreEqual(pair.Value, clips[pair.Key].length, Frame / 2, pair.Key + " length");
                Assert.AreEqual(pair.Key == "Idle" || pair.Key == "Walk", clips[pair.Key].isLooping, pair.Key + " loop");
            }
        }

        [Test]
        public void Clips_AreStepped_ASampleBetweenKeysHoldsTheEarlierKey()
        {
            foreach (var clip in Clips().Values)
            foreach (var binding in AnimationUtility.GetCurveBindings(clip))
            {
                var curve = AnimationUtility.GetEditorCurve(clip, binding);
                for (int i = 0; i + 1 < curve.length; i++)
                {
                    float mid = (curve.keys[i].time + curve.keys[i + 1].time) / 2f;
                    Assert.AreEqual(curve.keys[i].value, curve.Evaluate(mid), 1e-5f,
                        $"{clip.name} {binding.path}.{binding.propertyName} between keys {i} and {i + 1}");
                }
            }
        }

        [Test]
        public void Clips_NeverMoveTheRootSideways_OnlyItsVerticalBob()
        {
            var root = Bone("root");
            Vector3 rest = root.position;
            foreach (var clip in Clips().Values)
                for (float t = 0f; t <= clip.length + 1e-4f; t += Frame)
                {
                    clip.SampleAnimation(blot, t);
                    Assert.AreEqual(rest.x, root.position.x, 1e-3f, $"{clip.name} at {t:F3}s: x travel");
                    Assert.AreEqual(rest.z, root.position.z, 1e-3f, $"{clip.name} at {t:F3}s: z travel");
                }
        }

        [Test]
        public void Clips_KeepTheFeetOnTheFloor()
        {
            var mesh = blot.GetComponentInChildren<SkinnedMeshRenderer>();
            var baked = new Mesh();
            try
            {
                foreach (var clip in Clips().Values)
                    for (float t = 0f; t <= clip.length + 1e-4f; t += 2 * Frame)
                    {
                        clip.SampleAnimation(blot, t);
                        mesh.BakeMesh(baked, true);
                        float low = baked.vertices.Min(v => mesh.transform.TransformPoint(v).y);
                        Assert.AreEqual(0f, low, 0.01f, $"{clip.name} at {t:F3}s: lowest point");
                    }
            }
            finally
            {
                Object.DestroyImmediate(baked);
            }
        }

        [Test]
        public void Rig_HasEverySharedBone()
        {
            var names = new HashSet<string>(blot.GetComponentsInChildren<Transform>().Select(t => t.name));
            foreach (var bone in Bones) Assert.IsTrue(names.Contains(bone), bone);
        }

        [Test]
        public void Model_IsOneSkinnedMesh_WithinTheEnemyTriangleBudget()
        {
            var skins = blot.GetComponentsInChildren<SkinnedMeshRenderer>();
            Assert.AreEqual(1, skins.Length);
            Assert.That(skins[0].sharedMesh.triangles.Length / 3, Is.InRange(500, 800), "art-direction.md budget");
            Assert.AreEqual(0, blot.GetComponentsInChildren<MeshRenderer>().Length);
        }

        [Test]
        public void Model_StandsOnTheOrigin_FacingPlusZ_WithItsLeftAtMinusX()
        {
            Assert.That(Quaternion.Angle(Quaternion.identity, blot.transform.localRotation), Is.LessThan(0.01f),
                "the model root must not carry the axis change");
            var skin = blot.GetComponentInChildren<SkinnedMeshRenderer>();
            var baked = new Mesh();
            skin.BakeMesh(baked, true);
            float low = baked.vertices.Min(v => skin.transform.TransformPoint(v).y);
            Object.DestroyImmediate(baked);
            Assert.AreEqual(0f, low, 0.01f, "feet on the origin");
            Assert.That(Bone("upper_arm.L").position.x, Is.LessThan(-0.1f), ".L is the Blot's left: -X when facing +Z");

            float restHead = Bone("head").position.z;
            Clips()["Swing"].SampleAnimation(blot, 0f);
            Assert.That(Bone("head").position.z, Is.GreaterThan(restHead + 0.1f), "the slam lunges forward, to +Z");
        }

        [Test]
        public void Texture_IsPointSampled128px_WithoutMipmaps()
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath(Texture);
            Assert.IsNotNull(importer, "texture missing: export_character.py copies it");
            Assert.AreEqual(FilterMode.Point, importer.filterMode);
            Assert.IsFalse(importer.mipmapEnabled);
            Assert.AreEqual(128, importer.maxTextureSize);
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(Texture);
            Assert.AreEqual(128, tex.width);
            Assert.AreEqual(128, tex.height);
        }

        [Test]
        public void Material_IsOutlinedDsLit_WithAWhiteBase_AndTheBlotTexture()
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            Assert.IsNotNull(mat, "run DeckArpg/Art/Build Character Models");
            Assert.AreEqual(DsShaders.LitName, mat.shader.name);
            Assert.IsTrue(mat.GetShaderPassEnabled(DsShaders.OutlinePass), "characters are outlined");
            Assert.AreEqual(GreyboxArenaBuilder.OutlinePixels, mat.GetFloat(DsShaders.OutlineWidthId));
            Assert.AreEqual(Color.white, mat.color, "BodyTint-ready white base");
            Assert.AreEqual(AssetDatabase.LoadAssetAtPath<Texture2D>(Texture), mat.mainTexture);
        }

        [Test]
        public void Fbx_RemapsItsMaterial_ToTheCommittedAsset()
        {
            var importer = (ModelImporter)AssetImporter.GetAtPath(Fbx);
            var remap = importer.GetExternalObjectMap()
                .Where(kv => kv.Key.type == typeof(Material) && kv.Key.name == "blot")
                .Select(kv => kv.Value).FirstOrDefault();
            Assert.IsNotNull(remap, "run DeckArpg/Art/Build Character Models");
            Assert.AreEqual(MaterialPath, AssetDatabase.GetAssetPath(remap));
        }

        [Test]
        public void Fbx_CarriesNoLocalPaths()
        {
            string text = System.Text.Encoding.ASCII.GetString(System.IO.File.ReadAllBytes(Fbx));
            StringAssert.DoesNotContain(".png", text);
            Assert.IsFalse(System.Text.RegularExpressions.Regex.IsMatch(text, @"[A-Za-z]:[\\/]"),
                "found a drive-letter path in the FBX: re-export with ArtSource/tools/export_character.py");
        }

        [Test]
        public void Override_GivesEveryControllerStateABlotClip()
        {
            var blotCharacter = CharacterAnimatorBuilder.Characters.First(c => c.Name == "Blot");
            var overrides = AssetDatabase.LoadAssetAtPath<AnimatorOverrideController>(blotCharacter.OverridePath);
            Assert.IsNotNull(overrides, "run DeckArpg/Art/Build Character Models");
            Assert.AreEqual(CharacterAnimatorBuilder.ControllerPath,
                AssetDatabase.GetAssetPath(overrides.runtimeAnimatorController));
            var clips = Clips();
            foreach (var state in CharacterAnimatorBuilder.States)
            {
                var placeholder = AssetDatabase.LoadAssetAtPath<AnimationClip>(CharacterAnimatorBuilder.PlaceholderPath(state));
                string expected = CharacterAnimatorBuilder.ClipFor(state, clips.Keys);
                Assert.IsNotNull(expected, state);
                Assert.AreEqual(clips[expected], overrides[placeholder], state);
            }
        }

        [Test]
        public void Prefab_WearsTheOverride_WithoutRootMotion_AndTheRunUsesIt()
        {
            var blotCharacter = CharacterAnimatorBuilder.Characters.First(c => c.Name == "Blot");
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(blotCharacter.PrefabPath);
            Assert.IsNotNull(prefab);
            var animator = prefab.GetComponent<Animator>();
            Assert.IsNotNull(animator);
            Assert.IsFalse(animator.applyRootMotion, "gameplay moves the character, never the clip");
            Assert.AreEqual(blotCharacter.OverridePath, AssetDatabase.GetAssetPath(animator.runtimeAnimatorController));
            Assert.AreEqual(prefab, AssetDatabase.LoadAssetAtPath<CharacterModelSet>(ModelSet).Brute,
                "Brutes and Elites wear the Blot");
        }
    }
}
