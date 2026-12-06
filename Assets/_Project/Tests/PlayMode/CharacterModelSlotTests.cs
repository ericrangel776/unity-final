using System.Collections;
using System.Collections.Generic;
using DeckArpg.Core;
using DeckArpg.Gameplay;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace DeckArpg.Tests.PlayMode
{
    /// <summary>
    /// The model slot (docs/specs/m5.3-pipeline-pilot.md): an authored model replaces the greybox at spawn and is
    /// tinted, flashed and popped like the capsule was. Uses a stand-in model, so no art is needed.
    /// </summary>
    public class CharacterModelSlotTests
    {
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private readonly List<Object> spawned = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            foreach (var o in spawned) if (o != null) Object.Destroy(o);
            spawned.Clear();
            Time.timeScale = 1f;
        }

        private sealed class Character
        {
            public GameObject Root;
            public CombatantStatus Status;
            public CharacterModelSlot Slot;
            public GameObject Body, Nose;
        }

        /// <summary>Like the builder's character root: body, nose, blob shadow last, tint and death pop on the root.</summary>
        private Character Greybox()
        {
            var root = new GameObject("SlotCharacter");
            spawned.Add(root);
            root.AddComponent<CharacterController>();
            var body = FxShapes.CreateVisual(PrimitiveType.Capsule, "Body", root.transform, Color.red);
            body.transform.localPosition = Vector3.up;
            var nose = FxShapes.CreateVisual(PrimitiveType.Cube, "Facing", root.transform, Color.white);
            nose.transform.localPosition = new Vector3(0f, 1.4f, 0.45f);
            var blobMat = BlobShadow.CreateMaterial(BlobShadow.CreateTexture());
            spawned.Add(blobMat);
            BlobShadow.Create(root.transform, blobMat);
            var status = root.AddComponent<CombatantStatus>();
            status.Team = Team.Enemy;
            status.SetMaxHp(5);
            root.AddComponent<HitFlash>(); // creates the tint owner in Awake, like the prefab
            root.AddComponent<DeathPop>();
            var slot = root.AddComponent<CharacterModelSlot>();
            slot.SetGreybox(body, nose);
            return new Character { Root = root, Status = status, Slot = slot, Body = body, Nose = nose };
        }

        /// <summary>Shaped like an FBX instance: no renderer on the root, the mesh on a child.</summary>
        private GameObject StandInModel()
        {
            var model = new GameObject("BlotStandIn");
            spawned.Add(model);
            var mesh = FxShapes.CreateVisual(PrimitiveType.Sphere, "Mesh", model.transform, Color.white);
            mesh.transform.localPosition = Vector3.up;
            model.SetActive(false); // a template: never drawn itself
            return model;
        }

        private static Renderer ModelRenderer(CharacterModelSlot slot) => slot.Model.GetComponentInChildren<Renderer>();

        private static Color BlockColor(Renderer r)
        {
            var block = new MaterialPropertyBlock();
            r.GetPropertyBlock(block);
            return block.GetColor(BaseColorId);
        }

        private static AttackPayload Lethal() =>
            new AttackPayload(1, Team.Player, 9, false, false, 0, CardShape.Strike, Element.Physical);

        [Test]
        public void Equip_Null_KeepsTheGreybox()
        {
            var c = Greybox();

            Assert.IsNull(c.Slot.Equip(null));
            Assert.IsFalse(c.Slot.HasModel);
            Assert.IsTrue(c.Body.activeSelf);
            Assert.IsTrue(c.Nose.activeSelf);
        }

        private static void AssertColor(Color expected, Color actual)
        {
            // The property block round trip is not bit-exact.
            for (int i = 0; i < 4; i++) Assert.AreEqual(expected[i], actual[i], 1e-3f, $"channel {i}");
        }

        [UnityTest]
        public IEnumerator Equip_PutsTheModelFirst_RemovesTheGreybox_AndKeepsTheOtherChildrenInOrder()
        {
            var c = Greybox();
            var blob = c.Root.GetComponentInChildren<BlobShadow>().transform;
            int blobIndex = blob.GetSiblingIndex();

            var model = c.Slot.Equip(StandInModel());

            Assert.IsNotNull(model);
            Assert.IsTrue(model.activeSelf);
            Assert.AreEqual(CharacterModelSlot.ModelName, model.name);
            Assert.AreSame(model.transform, c.Root.transform.GetChild(0));
            Assert.IsFalse(c.Body.activeSelf, "hidden at once");
            var first = c.Root.GetComponentInChildren<Renderer>();
            Assert.IsTrue(first.transform.IsChildOf(model.transform), "the first renderer is the model's");
            // The blob is the prefab's last child (DsSceneAssetTests); at runtime DeathPop adds its FX after it. The model
            // goes in front, so everything else keeps its order.
            Assert.AreEqual(blobIndex + 1, blob.GetSiblingIndex());

            yield return null;
            Assert.IsTrue(c.Body == null && c.Nose == null, "the greybox is destroyed");
        }

        [Test]
        public void Equip_Twice_KeepsTheFirstModel()
        {
            var c = Greybox();
            var first = c.Slot.Equip(StandInModel());

            Assert.AreSame(first, c.Slot.Equip(StandInModel()));
            Assert.AreEqual(1, c.Root.GetComponentsInChildren<CharacterModelSlot>().Length);
            int models = 0;
            foreach (Transform child in c.Root.transform) if (child.name == CharacterModelSlot.ModelName) models++;
            Assert.AreEqual(1, models);
        }

        [UnityTest]
        public IEnumerator Flash_ReachesTheModel_AndClearsOffIt()
        {
            var c = Greybox();
            c.Slot.Equip(StandInModel());
            var tint = c.Root.GetComponent<BodyTint>();

            tint.Set(BodyTint.Layer.Flash, Color.cyan);
            yield return null; // the tint applies in LateUpdate
            AssertColor(Color.cyan, BlockColor(ModelRenderer(c.Slot)));

            tint.Clear(BodyTint.Layer.Flash);
            yield return null;
            var block = new MaterialPropertyBlock();
            ModelRenderer(c.Slot).GetPropertyBlock(block);
            Assert.IsTrue(block.isEmpty, "no override left on the model");
        }

        [Test]
        public void BaseColour_SetBeforeEquip_ReachesTheModel()
        {
            var c = Greybox();
            var green = new Color(0.1f, 0.8f, 0.2f, 1f);
            BodyTint.For(c.Root).SetBaseColor(green);

            c.Slot.Equip(StandInModel());

            AssertColor(green, BlockColor(ModelRenderer(c.Slot)));
        }

        [UnityTest]
        public IEnumerator Death_SquashesAndHidesTheModel_AndReviveRestoresIt()
        {
            var c = Greybox();
            var model = c.Slot.Equip(StandInModel());
            var mesh = ModelRenderer(c.Slot);

            c.Status.TakeHit(Lethal());
            yield return TestWait.UntilRealtime(() => !mesh.enabled, 1f);
            Assert.IsFalse(mesh.enabled, "the model is hidden after the squash");
            Assert.Less(model.transform.localScale.x, 0.05f);

            c.Status.Revive();
            Assert.IsTrue(mesh.enabled);
            Assert.AreEqual(Vector3.one, model.transform.localScale);
        }

        // --- M5.4a: counter-scale and accessories (docs/specs/m5.4a-misprints.md) ----------------------------------

        private static readonly Vector3 HeadRest = new Vector3(0f, 1.6f, 0f);
        private static readonly Vector3 MaskOffset = new Vector3(0f, 1.6f, 0.35f); // in model space, in front of the face

        /// <summary>A stand-in shaped like a rigged FBX: Armature/hips/head, the mesh beside the armature.</summary>
        private GameObject RiggedStandIn()
        {
            var model = StandInModel();
            var armature = new GameObject("Armature").transform;
            armature.SetParent(model.transform, false);
            var hips = new GameObject("hips").transform;
            hips.SetParent(armature, false);
            hips.localPosition = new Vector3(0f, 0.9f, 0f);
            var head = new GameObject("head").transform;
            head.SetParent(hips, false);
            head.position = hips.position + (HeadRest - hips.localPosition);
            return model;
        }

        /// <summary>
        /// Like an imported rigged FBX: a skin bound to hips and head at the rest pose, but the bones left in another
        /// pose (an FBX keeps the pose it was exported in). Returns the rest local positions to put the bones back.
        /// </summary>
        private GameObject PosedSkinnedStandIn(out Vector3 hipsRest, out Vector3 headRest)
        {
            var model = RiggedStandIn();
            var hips = Bone(model, "hips");
            var head = Bone(model, "head");
            var body = new GameObject("Body").AddComponent<SkinnedMeshRenderer>();
            body.transform.SetParent(model.transform, false);
            var mesh = new Mesh { name = "BodyMesh" };
            mesh.vertices = new[] { Vector3.zero, Vector3.up, Vector3.right };
            mesh.triangles = new[] { 0, 1, 2 };
            mesh.boneWeights = new[] { new BoneWeight { weight0 = 1f }, new BoneWeight { weight0 = 1f }, new BoneWeight { weight0 = 1f } };
            mesh.bindposes = new[]
            {
                hips.worldToLocalMatrix * body.transform.localToWorldMatrix,
                head.worldToLocalMatrix * body.transform.localToWorldMatrix,
            };
            body.sharedMesh = mesh;
            body.bones = new[] { hips, head };
            spawned.Add(mesh);
            hipsRest = hips.localPosition;
            headRest = head.localPosition;
            hips.localRotation = Quaternion.Euler(70f, 0f, 30f); // the exported pose, not the rest
            hips.localPosition += new Vector3(0.2f, -0.3f, 0.1f);
            head.localPosition += new Vector3(0f, 0.4f, -0.2f);
            return model;
        }

        /// <summary>Like an imported static FBX: an empty root at the model origin, the mesh at its authored place.</summary>
        private GameObject StandInAccessory(bool withCollider = false)
        {
            var accessory = new GameObject("MaskStandIn");
            spawned.Add(accessory);
            var mesh = FxShapes.CreateVisual(PrimitiveType.Cube, "Mask", accessory.transform, Color.white);
            mesh.transform.localPosition = MaskOffset;
            mesh.transform.localScale = Vector3.one * 0.2f;
            if (withCollider) mesh.AddComponent<BoxCollider>();
            accessory.SetActive(false);
            return accessory;
        }

        private static Transform Bone(GameObject model, string name)
        {
            foreach (var t in model.GetComponentsInChildren<Transform>(true)) if (t.name == name) return t;
            return null;
        }

        private static void AssertNear(Vector3 expected, Vector3 actual, string message = null)
        {
            Assert.Less(Vector3.Distance(expected, actual), 1e-4f, $"{message} expected {expected} got {actual}");
        }

        [UnityTest]
        public IEnumerator CounterScale_IsKept_AfterDeathAndRevive()
        {
            var c = Greybox();
            var counter = EnemyVariantLook.ModelScaleOf(EnemyVariant.Caster);
            var model = c.Slot.Equip(StandInModel(), counter);
            Assert.AreEqual(counter, model.transform.localScale);
            var mesh = ModelRenderer(c.Slot);

            c.Status.TakeHit(Lethal());
            yield return TestWait.UntilRealtime(() => !mesh.enabled, 1f);
            Assert.IsFalse(mesh.enabled);

            c.Status.Revive();
            AssertNear(counter, model.transform.localScale, "the pop restores the counter-scale");
        }

        [Test]
        public void Attach_PutsTheAccessoryUnderTheBone_WithItsAuthoredOffset()
        {
            var c = Greybox();
            var model = c.Slot.Equip(RiggedStandIn());
            var head = Bone(model, "head");

            var accessory = c.Slot.Attach(StandInAccessory(), "head");

            Assert.IsNotNull(accessory);
            Assert.IsTrue(accessory.activeSelf);
            Assert.AreSame(head, accessory.transform.parent);
            var mask = accessory.GetComponentInChildren<Renderer>().transform;
            AssertNear(model.transform.TransformPoint(MaskOffset), mask.position, "authored place at the rest pose");

            // It now follows the bone.
            head.localPosition += Vector3.up * 0.5f;
            AssertNear(model.transform.TransformPoint(MaskOffset + Vector3.up * 0.5f), mask.position, "follows the bone");
        }

        [Test]
        public void Attach_ToASkinnedModelExportedOffRest_KeepsTheOffsetFromTheBindPose()
        {
            var c = Greybox();
            var model = c.Slot.Equip(PosedSkinnedStandIn(out var hipsRest, out var headRest));
            var hips = Bone(model, "hips");
            var head = Bone(model, "head");

            var accessory = c.Slot.Attach(StandInAccessory(), "head");

            Assert.AreSame(head, accessory.transform.parent);
            // Back at rest, the piece is where it was authored, not shifted by the exported pose.
            hips.localRotation = Quaternion.identity;
            hips.localPosition = hipsRest;
            head.localPosition = headRest;
            var mask = accessory.GetComponentInChildren<Renderer>().transform;
            AssertNear(model.transform.TransformPoint(MaskOffset), mask.position, "authored place at the bind pose");
            AssertNear(Vector3.one * 0.2f, mask.lossyScale, "unscaled");
        }

        [Test]
        public void Attach_UnderACounterScaledModel_KeepsItsAuthoredPlace()
        {
            var c = Greybox();
            c.Root.transform.localScale = EnemyVariantLook.ScaleOf(EnemyVariant.Rusher);
            var model = c.Slot.Equip(RiggedStandIn(), EnemyVariantLook.ModelScaleOf(EnemyVariant.Rusher));

            var accessory = c.Slot.Attach(StandInAccessory(), "head");

            var mask = accessory.GetComponentInChildren<Renderer>().transform;
            AssertNear(c.Root.transform.position + MaskOffset, mask.position, "world size, unsquashed");
            AssertNear(Vector3.one * 0.2f, mask.lossyScale, "unsquashed");
        }

        [Test]
        public void Attach_WithNoModel_ReturnsNull()
        {
            var c = Greybox();

            Assert.IsNull(c.Slot.Attach(StandInAccessory(), "head"));
            Assert.IsNull(c.Root.GetComponentInChildren<BoxCollider>());
        }

        [Test]
        public void Attach_NullPrefab_ReturnsNull()
        {
            var c = Greybox();
            c.Slot.Equip(RiggedStandIn());

            Assert.IsNull(c.Slot.Attach(null, "head"));
        }

        [Test]
        public void Attach_MissingBone_ReturnsNull_AndAddsNothing()
        {
            var c = Greybox();
            var model = c.Slot.Equip(RiggedStandIn());
            int renderers = model.GetComponentsInChildren<Renderer>(true).Length;

            Assert.IsNull(c.Slot.Attach(StandInAccessory(), "hand.R"));
            Assert.IsNull(c.Slot.Attach(StandInAccessory(), null));
            Assert.AreEqual(renderers, model.GetComponentsInChildren<Renderer>(true).Length);
        }

        [UnityTest]
        public IEnumerator Attach_RemovesColliders()
        {
            var c = Greybox();
            c.Slot.Equip(RiggedStandIn());

            var accessory = c.Slot.Attach(StandInAccessory(withCollider: true), "head");

            var collider = accessory.GetComponentInChildren<Collider>();
            Assert.IsTrue(collider == null || !collider.enabled, "off at once");
            yield return null;
            Assert.IsNull(accessory.GetComponentInChildren<Collider>(), "destroyed");
        }

        [UnityTest]
        public IEnumerator Flash_ReachesTheAccessory()
        {
            var c = Greybox();
            c.Slot.Equip(RiggedStandIn());
            var accessory = c.Slot.Attach(StandInAccessory(), "head");
            var tint = c.Root.GetComponent<BodyTint>();

            tint.Set(BodyTint.Layer.Flash, Color.cyan);
            yield return null;

            AssertColor(Color.cyan, BlockColor(accessory.GetComponentInChildren<Renderer>()));
        }
    }
}
