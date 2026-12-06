using System.Linq;
using DeckArpg.Core;
using DeckArpg.Editor;
using DeckArpg.Gameplay;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace DeckArpg.Tests.EditMode
{
    /// <summary>
    /// Guards the three Elite accessories (ArtSource/characters/build_accessories.py, exported by
    /// ArtSource/tools/export_fbx.py, put in the model set by DeckArpg/Art/Build Character Models).
    /// docs/specs/m5.4a-misprints.md. The fit checks place each piece the way <see cref="CharacterModelSlot.Attach"/>
    /// does: at the Blot model's identity, measured against the Blot's rest (bind) pose.
    /// </summary>
    [TestFixtureSource(nameof(Cases))]
    public class AccessoryArtTests
    {
        private const string ModelSet = "Assets/_Project/ScriptableObjects/CharacterModels.asset";

        /// <summary>
        /// Where the Blot's face glyph sits on its body, in model space (build_blot.py's face: Blender
        /// (0.015, -0.54, 0.94), which is (-0.015, 0.94, 0.54) facing +Z).
        /// </summary>
        private static readonly Vector3 BlotFace = new Vector3(-0.015f, 0.94f, 0.54f);

        public static readonly EliteTrial[] Cases = { EliteTrial.Veiled, EliteTrial.Counterpuncher, EliteTrial.Hexer };

        private readonly CharacterAnimatorBuilder.Accessory accessory;
        private GameObject blot;
        private GameObject piece;

        public AccessoryArtTests(EliteTrial trial) =>
            accessory = CharacterAnimatorBuilder.Accessories.First(a => a.Trial == trial);

        private string Fbx => accessory.FbxPath;
        private string Name => System.IO.Path.GetFileNameWithoutExtension(accessory.Fbx);
        private string Texture => $"{ArtImportRules.AccessoryTextureRoot}{Name}.png";
        private string MaterialPath => $"{ArtImportRules.MaterialRoot}Accessories/{Name}.mat";

        [SetUp]
        public void SetUp()
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(Fbx);
            Assert.IsNotNull(model, $"{Name} FBX missing: re-run ArtSource/tools/export_fbx.py");
            var blotFbx = AssetDatabase.LoadAssetAtPath<GameObject>(CharacterAnimatorBuilder.ModelFolder + "blot.fbx");
            Assert.IsNotNull(blotFbx, "Blot FBX missing");
            blot = Object.Instantiate(blotFbx);
            piece = Object.Instantiate(model, blot.transform, false);
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(blot);

        /// <summary>Where a Blot bone's joint is at the rest (bind) pose: the FBX's bones start in its exported pose.</summary>
        private Vector3 BlotRest(string name)
        {
            var skin = blot.GetComponentInChildren<SkinnedMeshRenderer>();
            int i = System.Array.FindIndex(skin.bones, t => t.name == name);
            Assert.That(i, Is.GreaterThanOrEqualTo(0), name + " is not a skinned Blot bone");
            return (skin.transform.localToWorldMatrix * skin.sharedMesh.bindposes[i].inverse).GetColumn(3);
        }

        private Bounds PieceBounds() => piece.GetComponentInChildren<Renderer>().bounds;

        [Test]
        public void Importer_IsStatic_WithoutAnimationOrColliders()
        {
            var importer = (ModelImporter)AssetImporter.GetAtPath(Fbx);
            Assert.AreEqual(ModelImporterAnimationType.None, importer.animationType);
            Assert.IsFalse(importer.importAnimation);
            Assert.IsFalse(importer.addCollider);
            Assert.AreEqual(0, piece.GetComponentsInChildren<Collider>(true).Length);
            Assert.IsNull(piece.GetComponentInChildren<Animator>(true));
        }

        [Test]
        public void Model_IsOneStaticRenderer_WithinTheAccessoryTriangleBudget()
        {
            var renderers = piece.GetComponentsInChildren<Renderer>(true);
            Assert.AreEqual(1, renderers.Length);
            Assert.IsInstanceOf<MeshRenderer>(renderers[0], "a piece rides a bone rigidly: no skinning");
            var mesh = piece.GetComponentInChildren<MeshFilter>().sharedMesh;
            Assert.That(mesh.triangles.Length / 3, Is.InRange(50, 150), "spec budget");
        }

        [Test]
        public void Model_HasNoRootRotationOrScale()
        {
            foreach (var t in piece.GetComponentsInChildren<Transform>(true))
            {
                Assert.That(Quaternion.Angle(Quaternion.identity, t.localRotation), Is.LessThan(0.01f), t.name);
                Assert.AreEqual(Vector3.one, t.localScale, t.name);
            }
        }

        [Test]
        public void Texture_IsPointSampled64px_WithoutMipmaps()
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath(Texture);
            Assert.IsNotNull(importer, "texture missing: export_fbx.py copies it");
            Assert.AreEqual(FilterMode.Point, importer.filterMode);
            Assert.IsFalse(importer.mipmapEnabled);
            Assert.AreEqual(64, importer.maxTextureSize);
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(Texture);
            Assert.AreEqual(64, tex.width);
            Assert.AreEqual(64, tex.height);
        }

        [Test]
        public void Material_IsOutlinedDsLit_WithAWhiteBase_AndItsTexture()
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            Assert.IsNotNull(mat, "run DeckArpg/Art/Build Character Models");
            Assert.AreEqual(DsShaders.LitName, mat.shader.name);
            Assert.IsTrue(mat.GetShaderPassEnabled(DsShaders.OutlinePass), "accessories share the character outline");
            Assert.AreEqual(GreyboxArenaBuilder.OutlinePixels, mat.GetFloat(DsShaders.OutlineWidthId));
            Assert.AreEqual(Color.white, mat.color, "BodyTint-ready white base");
            Assert.AreEqual(AssetDatabase.LoadAssetAtPath<Texture2D>(Texture), mat.mainTexture);
            Assert.AreEqual(mat, piece.GetComponentInChildren<Renderer>().sharedMaterial, "the FBX remaps to it");
        }

        [Test]
        public void Fbx_CarriesNoLocalPaths()
        {
            string text = System.Text.Encoding.ASCII.GetString(System.IO.File.ReadAllBytes(Fbx));
            StringAssert.DoesNotContain(".png", text);
            Assert.IsFalse(System.Text.RegularExpressions.Regex.IsMatch(text, @"[A-Za-z]:[\\/]"),
                "found a drive-letter path in the FBX: re-export with ArtSource/tools/export_fbx.py");
        }

        [Test]
        public void ModelSet_HoldsIt_ForItsTrial()
        {
            var set = AssetDatabase.LoadAssetAtPath<CharacterModelSet>(ModelSet);
            Assert.AreEqual(AssetDatabase.LoadAssetAtPath<GameObject>(Fbx), set.AccessoryFor(accessory.Trial));
        }

        [Test]
        public void Fit_SitsOnItsBone()
        {
            var bounds = PieceBounds();
            string boneName = CharacterModelRules.AccessoryBone(accessory.Trial);
            var bone = BlotRest(boneName);
            switch (accessory.Trial)
            {
                case EliteTrial.Veiled:
                    Assert.That(bounds.center.z, Is.GreaterThan(bone.z + 0.3f), $"the mask is in front of the {boneName} (+Z)");
                    Assert.That(Vector3.Distance(bounds.center, BlotFace), Is.LessThan(0.2f),
                        $"the mask covers the face: its centre is {bounds.center}");
                    break;
                case EliteTrial.Counterpuncher:
                    Assert.IsTrue(bounds.Contains(bone), $"the gauntlet {bounds} holds hand.R at {bone}");
                    break;
                default:
                    var flat = new Vector2(bounds.center.x - bone.x, bounds.center.z - bone.z);
                    Assert.That(flat.magnitude, Is.LessThan(0.2f), "the trim rings the body around the chest");
                    Assert.That(Mathf.Abs(bounds.center.y - bone.y), Is.LessThan(0.3f),
                        "the trim sits at chest height");
                    break;
            }
        }
    }
}
