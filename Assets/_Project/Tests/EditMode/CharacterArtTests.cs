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
    /// Guards the character pipeline with every character model: the Blot, the Ghosting, the Bleed, Nico, the player,
    /// and Belfry, the boss (ArtSource/characters/*.blend, exported by ArtSource/tools/export_character.py, built into
    /// prefabs by DeckArpg/Art/Build Character Models). docs/specs/m5.3-pipeline-pilot.md, m5.4a-misprints.md,
    /// m5.4b-nico.md, m5.4c-belfry.md. If
    /// these fail after a re-export, the export settings, the import rules (ArtImportRules) or the character builder
    /// changed.
    /// </summary>
    [TestFixtureSource(nameof(Cases))]
    public class CharacterArtTests
    {
        private const string ModelSet = "Assets/_Project/ScriptableObjects/CharacterModels.asset";
        private const float Frame = 1f / 24f;

        // Declared before Cases: static fields initialise in order, and every Expectation reads this.
        private static readonly string[] HumanoidBones =
        {
            "root", "hips", "spine", "chest", "neck", "head",
            "upper_arm.L", "forearm.L", "hand.L", "upper_arm.R", "forearm.R", "hand.R",
            "thigh.L", "shin.L", "foot.L", "thigh.R", "shin.R", "foot.R",
        };

        /// <summary>What one character's art must be.</summary>
        public sealed class Expectation
        {
            public string Name;
            public string File;
            /// <summary>Every clip the FBX must carry, and its length in frames (24 fps).</summary>
            public Dictionary<string, int> ClipFrames;
            /// <summary>Which of those clips loop.</summary>
            public System.Func<string, bool> Loops;
            public int MinTris, MaxTris;
            public int TextureSize;
            /// <summary>The lowest point in every clip frame: 0 for walkers, a float band for the Ghosting.</summary>
            public float FloorMin, FloorMax;
            /// <summary>The bone that <see cref="LungeClip"/>'s first frame carries forward (+Z), which proves the facing.</summary>
            public string LungeBone;
            public string LungeClip;
            public System.Func<CharacterModelSet, GameObject> Slot;
            /// <summary>Every bone the rig must carry: the shared humanoid one, or Belfry's own.</summary>
            public string[] Bones = HumanoidBones;
            /// <summary>A bone on the model's left at rest (-X when facing +Z), which proves it isn't mirrored.</summary>
            public string LeftBone = "upper_arm.L";

            public string Fbx => $"Assets/_Project/Art/Models/Characters/{File}.fbx";
            public string Texture => $"Assets/_Project/Art/Textures/Characters/{File}.png";
            public string MaterialPath => $"Assets/_Project/Art/Materials/Characters/{File}.mat";
            public bool Floats => FloorMin > 0f;
            public override string ToString() => Name;
        }

        /// <summary>A Misprint: the six enemy clips (art-direction.md), 500-800 tris, a 128 px texture.</summary>
        private static Expectation Enemy(string name, int walkFrames, float floorMin, float floorMax, string lungeBone,
            System.Func<CharacterModelSet, GameObject> slot) => new Expectation
        {
            Name = name, File = name.ToLowerInvariant(),
            ClipFrames = new Dictionary<string, int>
            {
                { "Idle", 24 }, { "Walk", walkFrames }, { "WindUp", 12 }, { "Swing", 10 }, { "Hit", 8 }, { "Death", 12 },
            },
            Loops = CharacterAnimatorBuilder.IsLooping, MinTris = 500, MaxTris = 800, TextureSize = 128,
            FloorMin = floorMin, FloorMax = floorMax, LungeBone = lungeBone, LungeClip = "Swing", Slot = slot,
        };

        public static readonly Expectation[] Cases =
        {
            Enemy("Blot", 16, 0f, 0f, "head", set => set.Brute),
            Enemy("Ghosting", 16, 0.1f, 0.35f, "hand.R", set => set.Caster),
            Enemy("Bleed", 12, 0f, 0f, "hand.R", set => set.Rusher),
            // The player (docs/specs/m5.4b-nico.md "Clips"): 15 clips, 600-1350 tris, a 256 px atlas.
            new Expectation
            {
                Name = "Nico", File = "nico",
                ClipFrames = new Dictionary<string, int>
                {
                    { "Idle", 24 }, { "Run", 12 }, { "Dash", 4 },
                    { "Attack_Strike", 6 }, { "Attack_Throw", 6 }, { "Attack_Arcana", 6 },
                    { "Sleight_Strike", 10 }, { "Sleight_Throw", 10 }, { "Sleight_Arcana", 10 },
                    { "Heal", 12 }, { "Reload", 12 }, { "Hit", 4 }, { "Stun", 12 }, { "Death", 16 }, { "Victory", 24 },
                },
                Loops = CharacterAnimatorBuilder.IsPlayerLooping, MinTris = 600, MaxTris = 1350, TextureSize = 256,
                FloorMin = 0f, FloorMax = 0f, LungeBone = "hand.R", LungeClip = "Attack_Strike", Slot = set => set.Player,
            },
            // The boss (docs/specs/m5.4c-belfry.md "Clips"): its own generic rig, 11 clips, about 3000 tris, 256 px.
            // The hour hand hangs on its left; Swing's contact pitches the face forward.
            new Expectation
            {
                Name = "Belfry", File = "belfry",
                ClipFrames = new Dictionary<string, int>
                {
                    { "Idle", 32 }, { "Walk", 16 }, { "WindUp", 12 }, { "Chime", 12 }, { "Swing", 10 },
                    { "SleightWindup", 16 }, { "Sleight", 12 }, { "Hit", 8 }, { "Slump", 24 }, { "Rewind", 32 },
                    { "Death", 12 },
                },
                Loops = CharacterAnimatorBuilder.IsBelfryLooping, MinTris = 2000, MaxTris = 3000, TextureSize = 256,
                FloorMin = 0f, FloorMax = 0f, LungeBone = "face", LungeClip = "Swing", Slot = set => set.Boss,
                Bones = new[]
                {
                    "root", "bell", "clapper", "tower", "face",
                    "hand.hour", "hand.hour.blade", "hand.minute", "hand.minute.blade",
                },
                LeftBone = "hand.hour.blade",
            },
        };

        /// <summary>The Ghosting may dip below its float band, but never this close to the floor.</summary>
        private const float GhostingHardFloor = 0.05f;

        private readonly Expectation art;
        private string Fbx => art.Fbx;
        private string Texture => art.Texture;
        private string MaterialPath => art.MaterialPath;

        public CharacterArtTests(Expectation art) => this.art = art;

        private GameObject model;

        [SetUp]
        public void SetUp()
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(Fbx);
            Assert.IsNotNull(asset, $"{art.Name} FBX missing: re-run ArtSource/tools/export_character.py");
            model = Object.Instantiate(asset);
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(model);

        private Transform Bone(string name) =>
            model.GetComponentsInChildren<Transform>().First(t => t.name == name);

        /// <summary>Where a bone's joint is at the rest (bind) pose, in world space.</summary>
        private Vector3 RestPosition(string name)
        {
            var skin = model.GetComponentInChildren<SkinnedMeshRenderer>();
            int i = System.Array.IndexOf(skin.bones, Bone(name));
            Assert.That(i, Is.GreaterThanOrEqualTo(0), name + " is not skinned");
            return (skin.transform.localToWorldMatrix * skin.sharedMesh.bindposes[i].inverse).GetColumn(3);
        }

        private Dictionary<string, AnimationClip> Clips() => CharacterAnimatorBuilder.ModelClips(Fbx);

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
        public void Clips_AreTheCharactersActions_WithTheirLengths_AndLoopFlags()
        {
            var clips = Clips();
            CollectionAssert.AreEquivalent(art.ClipFrames.Keys, clips.Keys);
            foreach (var pair in art.ClipFrames)
            {
                Assert.AreEqual(pair.Value * Frame, clips[pair.Key].length, Frame / 2, pair.Key + " length");
                Assert.AreEqual(art.Loops(pair.Key), clips[pair.Key].isLooping, pair.Key + " loop");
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
                    clip.SampleAnimation(model, t);
                    Assert.AreEqual(rest.x, root.position.x, 1e-3f, $"{clip.name} at {t:F3}s: x travel");
                    Assert.AreEqual(rest.z, root.position.z, 1e-3f, $"{clip.name} at {t:F3}s: z travel");
                }
        }

        [Test]
        public void Clips_KeepTheFeetOnTheFloor_OrTheGhostingInItsFloatBand()
        {
            var mesh = model.GetComponentInChildren<SkinnedMeshRenderer>();
            var baked = new Mesh();
            try
            {
                // Every frame, sampled at its middle: on an exact key time one curve can already step to the next
                // pose while another still holds the last (float key times), which lifts a rocking body for an
                // instant no frame ever shows.
                foreach (var clip in Clips().Values)
                    for (int frame = 0; (frame + 0.5f) * Frame < clip.length; frame++)
                    {
                        float t = (frame + 0.5f) * Frame;
                        clip.SampleAnimation(model, t);
                        mesh.BakeMesh(baked, true);
                        float low = baked.vertices.Min(v => mesh.transform.TransformPoint(v).y);
                        string at = $"{clip.name} at {t:F3}s: lowest point";
                        if (!art.Floats) Assert.AreEqual(0f, low, 0.01f, at);
                        else
                        {
                            Assert.That(low, Is.GreaterThanOrEqualTo(GhostingHardFloor), at + " touches the floor");
                            Assert.That(low, Is.InRange(art.FloorMin - 0.005f, art.FloorMax + 0.005f), at);
                        }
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
            var names = new HashSet<string>(model.GetComponentsInChildren<Transform>().Select(t => t.name));
            foreach (var bone in art.Bones) Assert.IsTrue(names.Contains(bone), bone);
        }

        [Test]
        public void Model_IsOneSkinnedMesh_WithinItsTriangleBudget()
        {
            var skins = model.GetComponentsInChildren<SkinnedMeshRenderer>();
            Assert.AreEqual(1, skins.Length);
            Assert.That(skins[0].sharedMesh.triangles.Length / 3, Is.InRange(art.MinTris, art.MaxTris),
                "art-direction.md budget");
            Assert.AreEqual(0, model.GetComponentsInChildren<MeshRenderer>().Length);
        }

        [Test]
        public void Model_StandsOnTheOrigin_FacingPlusZ_WithItsLeftAtMinusX()
        {
            Assert.That(Quaternion.Angle(Quaternion.identity, model.transform.localRotation), Is.LessThan(0.01f),
                "the model root must not carry the axis change");
            // The rest pose is the skin's bind pose: an imported FBX's bones start in the pose it was exported in.
            var skin = model.GetComponentInChildren<SkinnedMeshRenderer>();
            float low = skin.sharedMesh.vertices.Min(v => skin.transform.TransformPoint(v).y);
            Assert.AreEqual(0f, low, 0.01f, "the rest mesh stands on the origin (the clips lift the Ghosting)");
            Assert.That(RestPosition(art.LeftBone).x, Is.LessThan(-0.1f),
                $"{art.LeftBone} is the model's left: -X when facing +Z");

            float rest = RestPosition(art.LungeBone).z;
            Clips()[art.LungeClip].SampleAnimation(model, 0f);
            Assert.That(Bone(art.LungeBone).position.z, Is.GreaterThan(rest + 0.1f),
                $"{art.LungeClip} carries {art.LungeBone} forward, to +Z");
        }

        [Test]
        public void Texture_IsPointSampled_AtItsSize_WithoutMipmaps()
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath(Texture);
            Assert.IsNotNull(importer, "texture missing: export_character.py copies it");
            Assert.AreEqual(FilterMode.Point, importer.filterMode);
            Assert.IsFalse(importer.mipmapEnabled);
            Assert.AreEqual(art.TextureSize, importer.maxTextureSize);
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(Texture);
            Assert.AreEqual(art.TextureSize, tex.width);
            Assert.AreEqual(art.TextureSize, tex.height);
        }

        [Test]
        public void Material_IsOutlinedDsLit_WithAWhiteBase_AndItsTexture()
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
                .Where(kv => kv.Key.type == typeof(Material) && kv.Key.name == art.File)
                .Select(kv => kv.Value).FirstOrDefault();
            Assert.IsNotNull(remap, "run DeckArpg/Art/Build Character Models");
            Assert.AreEqual(MaterialPath, AssetDatabase.GetAssetPath(remap));
        }

        [Test]
        public void Fbx_CarriesNoLocalPaths()
        {
            string text = System.Text.Encoding.ASCII.GetString(System.IO.File.ReadAllBytes(Fbx));
            StringAssert.DoesNotContain(".png", text);
            Assert.IsFalse(HasLocalPath(text),
                "found a drive-letter path in the FBX: re-export with ArtSource/tools/export_character.py");
        }

        /// <summary>
        /// A drive-letter path in text decoded from a binary FBX: a drive, a separator and a run of path characters.
        /// The run keeps binary node ids out (an int64 type code <c>L</c> plus id bytes can read <c>L:/</c>, and the
        /// ASCII decoder turns other bytes into <c>?</c>, which no Windows path holds).
        /// </summary>
        public static bool HasLocalPath(string text) =>
            System.Text.RegularExpressions.Regex.IsMatch(text, @"[A-Za-z]:[\\/][A-Za-z0-9 _.()\-\\/]{3,}");

        [Test]
        public void Override_GivesEveryControllerStateOneOfItsClips()
        {
            var character = CharacterAnimatorBuilder.Characters.First(c => c.Name == art.Name);
            var overrides = AssetDatabase.LoadAssetAtPath<AnimatorOverrideController>(character.OverridePath);
            Assert.IsNotNull(overrides, "run DeckArpg/Art/Build Character Models");
            Assert.AreEqual(character.Controller.Path, AssetDatabase.GetAssetPath(overrides.runtimeAnimatorController));
            var clips = Clips();
            foreach (var state in character.Controller.States)
            {
                var placeholder = AssetDatabase.LoadAssetAtPath<AnimationClip>(character.Controller.PlaceholderPath(state));
                string expected = CharacterAnimatorBuilder.ClipFor(state, clips.Keys);
                Assert.IsNotNull(expected, state);
                Assert.AreEqual(clips[expected], overrides[placeholder], state);
            }
        }

        [Test]
        public void Prefab_WearsTheOverride_WithoutRootMotion_AndTheRunUsesIt()
        {
            var character = CharacterAnimatorBuilder.Characters.First(c => c.Name == art.Name);
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(character.PrefabPath);
            Assert.IsNotNull(prefab);
            var animator = prefab.GetComponent<Animator>();
            Assert.IsNotNull(animator);
            Assert.IsFalse(animator.applyRootMotion, "gameplay moves the character, never the clip");
            Assert.AreEqual(character.OverridePath, AssetDatabase.GetAssetPath(animator.runtimeAnimatorController));
            Assert.AreEqual(prefab, art.Slot(AssetDatabase.LoadAssetAtPath<CharacterModelSet>(ModelSet)),
                $"the model set's slot for the {art.Name}");
        }
    }

    /// <summary><see cref="CharacterArtTests.HasLocalPath"/> catches real paths and ignores binary FBX bytes.</summary>
    public class FbxLocalPathPatternTests
    {
        [TestCase(@"Filename: C:\Users\someone\art\nico.png", true)]
        [TestCase("RelativeFilename: D:/art/textures/x.png", true)]
        [TestCase(@"e:\Projects (old)\a.fbx", true)]
        [TestCase("AnimationCurveL:/?\u000f\u0000\u0000", false)]
        [TestCase("OPL:/???\u0000L", false)]
        [TestCase("textures/nico.png", false)]
        [TestCase("", false)]
        public void HasLocalPath_MatchesDrivePaths_NotBinaryIds(string text, bool expected) =>
            Assert.AreEqual(expected, CharacterArtTests.HasLocalPath(text));
    }
}
