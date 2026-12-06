using DeckArpg.Core;
using DeckArpg.Gameplay;
using NUnit.Framework;
using UnityEngine;

namespace DeckArpg.Tests.PlayMode
{
    /// <summary>
    /// Who wears the Blot in the run (docs/specs/m5.3-pipeline-pilot.md): Brutes and Elites do; Caster, Rusher and the
    /// boss keep the greybox. Uses a stand-in model set, so no art is needed.
    /// </summary>
    public class CharacterModelRunTests : RunSceneTest
    {
        private CharacterModelSet set;
        private GameObject template;

        protected override void OnRunLoaded()
        {
            template = new GameObject("RunStandIn");
            FxShapes.CreateVisual(PrimitiveType.Sphere, "Mesh", template.transform, Color.white);
            template.SetActive(false);
            set = ScriptableObject.CreateInstance<CharacterModelSet>();
            set.Brute = template;
        }

        [TearDown]
        public void DestroyStandIns()
        {
            if (template != null) Object.Destroy(template);
            if (set != null) Object.Destroy(set);
        }

        private static bool Wears(TrainingDummyEnemy e) => e.GetComponent<CharacterModelSlot>().HasModel;

        [Test]
        public void CombatRoom_BrutesWearTheModel_OtherVariantsDont()
        {
            director.Models = set;
            director.RestartRun(5);
            director.DebugEnterRoom(new MapCard(MapCardKind.Vanguard, 9));

            Assert.IsNotEmpty(director.Enemies);
            int wearing = 0;
            foreach (var e in director.Enemies)
            {
                bool expected = CharacterModelRules.UsesBruteModel(e.Variant, MapCardKind.Vanguard);
                Assert.AreEqual(expected, Wears(e), $"{e.name} ({e.Variant})");
                if (Wears(e)) wearing++;
            }
            Assert.Greater(wearing, 0, "a combat room always has Brutes first");
        }

        [Test]
        public void EliteRoom_TheEliteWearsTheModel()
        {
            director.Models = set;
            director.RestartRun(5);
            director.DebugEnterRoom(new MapCard(MapCardKind.EliteTrial, 4, EliteTrial.Veiled));

            Assert.IsNotEmpty(director.Enemies);
            foreach (var e in director.Enemies) Assert.IsTrue(Wears(e), e.name);
        }

        [Test]
        public void BossRoom_TheBossKeepsTheGreybox()
        {
            director.Models = set;
            director.RestartRun(5);
            director.DebugEnterRoom(new MapCard(MapCardKind.Boss, 5));

            Assert.IsNotNull(director.Boss);
            Assert.IsFalse(Wears(director.Boss.GetComponent<TrainingDummyEnemy>()));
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
