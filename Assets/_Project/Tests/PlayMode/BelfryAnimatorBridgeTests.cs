#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using DeckArpg.Core;
using DeckArpg.Gameplay;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using P = DeckArpg.Gameplay.CharacterAnimatorParams;

namespace DeckArpg.Tests.PlayMode
{
    /// <summary>
    /// The bridge's boss path on Belfry.controller (docs/specs/m5.4c-belfry.md): a Bell card's wind-up chimes, the
    /// Sleight wind-up follows the boss's state clock, the Sleight fires its clip, and the reload and Exhausted windows
    /// have their poses. The boss has no target, so the tests drive every turn.
    /// </summary>
    public class BelfryAnimatorBridgeTests
    {
        private const string ControllerPath = "Assets/_Project/Art/Animation/Belfry.controller";
        private readonly List<Object> spawned = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            foreach (var o in spawned) if (o != null) Object.Destroy(o);
            spawned.Clear();
            Time.timeScale = 1f;
        }

        private sealed class Rig
        {
            public BossEnemy Boss;
            public Animator Animator;
            public CharacterAnimatorBridge Bridge;
        }

        /// <summary>
        /// A boss wearing a stand-in on Belfry.controller, built in the run's order: the model first, then the boss
        /// component (so the bridge must find it late), then the deck.
        /// </summary>
        private Rig Boss(int cardValue)
        {
            var root = new GameObject("AnimatedBoss");
            spawned.Add(root);
            root.AddComponent<CharacterController>();
            var body = root.AddComponent<TrainingDummyEnemy>();
            body.RespawnOnDeath = false;
            var slot = root.AddComponent<CharacterModelSlot>();

            var template = new GameObject("BelfryStandIn");
            spawned.Add(template);
            FxShapes.CreateVisual(PrimitiveType.Cylinder, "Mesh", template.transform, Color.white);
            var controller = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(ControllerPath);
            Assert.IsNotNull(controller, "Belfry.controller missing");
            template.AddComponent<Animator>().runtimeAnimatorController = controller;
            template.SetActive(false);
            var model = slot.Equip(template);

            var boss = root.AddComponent<BossEnemy>();
            var cards = new List<CardData>();
            for (int i = 0; i < 15; i++)
            {
                var data = CardData.Create($"belfry_{i}", cardValue, CardShape.Arcana, Element.Physical);
                cards.Add(data);
                spawned.Add(data);
            }
            body.Deck.SetStartingDeck(cards, newSeed: 7);
            body.Status.SetMaxHp(500);
            return new Rig
            {
                Boss = boss,
                Animator = model.GetComponent<Animator>(),
                Bridge = root.GetComponent<CharacterAnimatorBridge>(),
            };
        }

        private static bool In(Animator a, string state) => a.GetCurrentAnimatorStateInfo(0).IsName(state);

        [UnityTest]
        public IEnumerator BellCardWindUp_Chimes()
        {
            var rig = Boss(cardValue: 8);
            yield return null;

            rig.Boss.Body.ForceTelegraph();
            yield return null;
            yield return null;

            Assert.IsTrue(rig.Animator.GetBool(P.HeavyId));
            Assert.IsTrue(In(rig.Animator, P.ChimeState));
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest]
        public IEnumerator LighterWindUp_WindsUpWithoutAChime()
        {
            var rig = Boss(cardValue: 7);
            yield return null;

            rig.Boss.Body.ForceTelegraph();
            yield return null;
            yield return null;

            Assert.IsFalse(rig.Animator.GetBool(P.HeavyId));
            Assert.IsTrue(In(rig.Animator, P.WindUpState));
        }

        [UnityTest]
        public IEnumerator SleightWindup_IsPosedByTheBossStateClock_ThenTheSleightFires()
        {
            var rig = Boss(cardValue: 5);
            yield return null;
            Assert.IsNotNull(rig.Bridge);

            Assert.IsTrue(rig.Boss.ForceSleight());
            yield return null;
            yield return null;
            yield return null;

            Assert.AreEqual(BossState.SleightWindup, rig.Boss.State);
            Assert.AreEqual((int)BossState.SleightWindup, rig.Animator.GetInteger(P.BossStateId));
            Assert.IsTrue(In(rig.Animator, P.SleightWindupState));
            float progress = rig.Animator.GetFloat(P.BossStateTimeId);
            Assert.Greater(progress, 0f);
            Assert.Less(progress, 1f);

            int fired = 0;
            rig.Boss.SleightFired += _ => fired++;
            rig.Boss.FireNow();
            Assert.AreEqual(1, fired, "Setup: the Sleight should fire now");
            yield return null;
            yield return null;

            Assert.IsTrue(In(rig.Animator, P.BossSleightState));
        }

        [UnityTest]
        public IEnumerator ReloadWindow_Rewinds_UntilItEnds()
        {
            var rig = Boss(cardValue: 5);
            yield return null;

            rig.Boss.ForceCycleEnd();
            yield return null;
            yield return null;

            Assert.AreEqual(BossState.ReloadWindow, rig.Boss.State);
            Assert.IsTrue(In(rig.Animator, P.RewindState));

            rig.Boss.ForceStateEnd();
            yield return TestWait.UntilRealtime(() => rig.Boss.State != BossState.ReloadWindow, 2f);
            yield return null;
            yield return null;

            Assert.IsTrue(In(rig.Animator, P.IdleState));
        }

        [UnityTest]
        public IEnumerator Exhausted_Slumps()
        {
            var rig = Boss(cardValue: 5);
            yield return null;

            rig.Boss.ForceExhausted();
            yield return null;
            yield return null;

            Assert.AreEqual(BossState.Exhausted, rig.Boss.State);
            Assert.IsTrue(In(rig.Animator, P.SlumpState));
        }

        [UnityTest]
        public IEnumerator DestroyingTheModel_UnhooksTheBoss()
        {
            var rig = Boss(cardValue: 5);
            yield return null;

            Object.Destroy(rig.Bridge);
            yield return null;

            Assert.IsTrue(rig.Boss.ForceSleight());
            rig.Boss.FireNow(); // the bridge is gone: firing must not reach it
            yield return null;
            LogAssert.NoUnexpectedReceived();
        }
    }
}
#endif
