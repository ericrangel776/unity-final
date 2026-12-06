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
    }
}
