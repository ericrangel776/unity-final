using System.Collections.Generic;
using DeckArpg.Core;
using DeckArpg.Gameplay;
using NUnit.Framework;
using UnityEngine;

namespace DeckArpg.Tests.PlayMode
{
    /// <summary>
    /// Who wears which model in the run (docs/specs/m5.4a-misprints.md): Brutes the Blot, Casters the Ghosting, Rushers
    /// the Bleed; the Elite also wears its trial's accessory; the boss wears Belfry. Uses a stand-in model set, so
    /// no art is needed.
    /// </summary>
    public class CharacterModelRunTests : RunSceneTest
    {
        private CharacterModelSet set;
        private readonly List<Object> templates = new List<Object>();

        private static readonly Dictionary<EnemyVariant, string> MeshOf = new Dictionary<EnemyVariant, string>
        {
            { EnemyVariant.Brute, "BruteMesh" },
            { EnemyVariant.Caster, "CasterMesh" },
            { EnemyVariant.Rusher, "RusherMesh" },
        };

        protected override void OnRunLoaded()
        {
            set = ScriptableObject.CreateInstance<CharacterModelSet>();
            set.Brute = Template(MeshOf[EnemyVariant.Brute], withBones: true);
            set.Caster = Template(MeshOf[EnemyVariant.Caster], withBones: false);
            set.Rusher = Template(MeshOf[EnemyVariant.Rusher], withBones: false);
            set.FaceDown = Template("FaceDownMesh", withBones: false);
            set.BlankHand = Template("BlankHandMesh", withBones: false);
            set.HouseEdge = Template("HouseEdgeMesh", withBones: false);
        }

        /// <summary>An inactive template with one named mesh; a Blot stand-in also has the accessory bones.</summary>
        private GameObject Template(string meshName, bool withBones)
        {
            var template = new GameObject(meshName + "StandIn");
            templates.Add(template);
            FxShapes.CreateVisual(PrimitiveType.Sphere, meshName, template.transform, Color.white);
            if (withBones)
            {
                var armature = new GameObject("Armature").transform;
                armature.SetParent(template.transform, false);
                foreach (var bone in new[] { "head", "hand.R", "chest" })
                    new GameObject(bone).transform.SetParent(armature, false);
            }
            template.SetActive(false);
            return template;
        }

        [TearDown]
        public void DestroyStandIns()
        {
            foreach (var t in templates) if (t != null) Object.Destroy(t);
            templates.Clear();
            if (set != null) Object.Destroy(set);
        }

        private static CharacterModelSlot Slot(TrainingDummyEnemy e) => e.GetComponent<CharacterModelSlot>();

        private static bool Wears(TrainingDummyEnemy e) => Slot(e).HasModel;

        private static Transform Find(GameObject root, string name)
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true)) if (t.name == name) return t;
            return null;
        }

        [TestCase(MapCardKind.Vanguard)]
        [TestCase(MapCardKind.Hexfire)]
        public void CombatRoom_EveryVariantWearsItsOwnModel(MapCardKind kind)
        {
            director.Models = set;
            director.RestartRun(5);
            director.DebugEnterRoom(new MapCard(kind, 9));

            Assert.IsNotEmpty(director.Enemies);
            var seen = new HashSet<EnemyVariant>();
            foreach (var e in director.Enemies)
            {
                Assert.IsTrue(Wears(e), $"{e.name} ({e.Variant})");
                Assert.IsNotNull(Find(Slot(e).Model, MeshOf[e.Variant]), $"{e.name} wears the {e.Variant} model");
                // The root carries room size x variant scale; the model undoes the variant part, so it stays uniform.
                var s = Slot(e).Model.transform.lossyScale;
                Assert.AreEqual(s.x, s.y, 1e-4f, $"{e.name}: the model is not squashed ({s})");
                Assert.AreEqual(s.x, s.z, 1e-4f, $"{e.name}: the model is not squashed ({s})");
                seen.Add(e.Variant);
            }
            Assert.Greater(seen.Count, 1, $"a level-9 {kind} room mixes variants");
        }

        [TestCase(EliteTrial.Veiled, "FaceDownMesh", "chest")]
        [TestCase(EliteTrial.Counterpuncher, "BlankHandMesh", "hand.R")]
        [TestCase(EliteTrial.Hexer, "HouseEdgeMesh", "chest")]
        public void EliteRoom_TheEliteWearsTheBlotAndItsTrialAccessory(EliteTrial trial, string accessory, string bone)
        {
            director.Models = set;
            director.RestartRun(5);
            director.DebugEnterRoom(new MapCard(MapCardKind.EliteTrial, 4, trial));

            Assert.IsNotEmpty(director.Enemies);
            foreach (var e in director.Enemies)
            {
                Assert.IsTrue(Wears(e), e.name);
                Assert.IsNotNull(Find(Slot(e).Model, MeshOf[EnemyVariant.Brute]), e.name);
                var mesh = Find(Slot(e).Model, accessory);
                Assert.IsNotNull(mesh, $"{e.name} wears {accessory}");
                Assert.IsTrue(mesh.IsChildOf(Find(Slot(e).Model, bone)), $"{accessory} is on {bone}");
            }
        }

        [Test]
        public void EliteRoom_WithNoAccessoryAsset_IsAPlainBlot()
        {
            set.FaceDown = null;
            director.Models = set;
            director.RestartRun(5);
            director.DebugEnterRoom(new MapCard(MapCardKind.EliteTrial, 4, EliteTrial.Veiled));

            Assert.IsNotEmpty(director.Enemies);
            foreach (var e in director.Enemies)
            {
                Assert.IsTrue(Wears(e), e.name);
                Assert.IsNull(Find(Slot(e).Model, "FaceDownMesh"));
            }
        }

        [Test]
        public void CombatRoom_NoBruteWearsAnAccessory()
        {
            director.Models = set;
            director.RestartRun(5);
            director.DebugEnterRoom(new MapCard(MapCardKind.Vanguard, 9));

            foreach (var e in director.Enemies)
                foreach (var name in new[] { "FaceDownMesh", "BlankHandMesh", "HouseEdgeMesh" })
                    Assert.IsNull(Find(Slot(e).Model, name), $"{e.name} has no {name}");
        }

        [Test]
        public void BossRoom_TheBossWearsBelfry_AtItsAuthoredSize()
        {
            set.Boss = Template("BelfryMesh", withBones: false);
            director.Models = set;
            director.RestartRun(5);
            director.DebugEnterRoom(new MapCard(MapCardKind.Boss, 5));

            Assert.IsNotNull(director.Boss);
            var body = director.Boss.GetComponent<TrainingDummyEnemy>();
            Assert.IsTrue(Wears(body));
            Assert.IsNotNull(Find(Slot(body).Model, "BelfryMesh"), "the boss wears Belfry, not the Blot");
            Assert.IsNull(Find(Slot(body).Model, MeshOf[EnemyVariant.Brute]));
            // The root carries the boss scale (the hitbox); Belfry is authored at its in-game height, so it undoes it.
            var root = body.transform.lossyScale;
            var model = Slot(body).Model.transform.lossyScale;
            Assert.Greater(root.y, 1.5f, "Setup: the boss root is scaled up");
            Assert.AreEqual(root.x / 1.8f, model.x, 1e-4f);
            Assert.AreEqual(root.y / 1.8f, model.y, 1e-4f);
            Assert.AreEqual(root.z / 1.8f, model.z, 1e-4f);
        }

        [Test]
        public void BossRoom_NoBelfryInTheSet_KeepsTheGreybox()
        {
            director.Models = set;
            director.RestartRun(5);
            director.DebugEnterRoom(new MapCard(MapCardKind.Boss, 5));

            Assert.IsNotNull(director.Boss);
            Assert.IsFalse(Wears(director.Boss.GetComponent<TrainingDummyEnemy>()));
        }

        [Test]
        public void EmptyModelSet_EveryEnemyStaysGreybox()
        {
            director.Models = ScriptableObject.CreateInstance<CharacterModelSet>();
            templates.Add(director.Models);
            director.RestartRun(5);
            director.DebugEnterRoom(new MapCard(MapCardKind.Hexfire, 9));

            Assert.IsNotEmpty(director.Enemies);
            foreach (var e in director.Enemies) Assert.IsFalse(Wears(e), e.name);
        }

        [Test]
        public void NoModelSet_EveryEnemyStaysGreybox()
        {
            director.Models = null;
            director.RestartRun(5);
            director.DebugEnterRoom(new MapCard(MapCardKind.Vanguard, 9));

            Assert.IsNotEmpty(director.Enemies);
            foreach (var e in director.Enemies) Assert.IsFalse(Wears(e), e.name);
        }
    }
}
