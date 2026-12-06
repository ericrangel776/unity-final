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
    /// Gameplay events drive the shared humanoid Animator (docs/specs/m5.3-pipeline-pilot.md). A stand-in model with an
    /// Animator on the generated Humanoid.controller replaces the art, so no FBX is needed.
    /// </summary>
    public class CharacterAnimatorBridgeTests
    {
        private const string ControllerPath = "Assets/_Project/Art/Animation/Humanoid.controller";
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
            public TrainingDummyEnemy Enemy;
            public CombatantStatus Status;
            public Animator Animator;
            public CharacterAnimatorBridge Bridge;
        }

        /// <summary>An enemy wearing a stand-in model that has an Animator on the humanoid controller.</summary>
        private Rig Enemy()
        {
            var root = new GameObject("AnimatedEnemy");
            spawned.Add(root);
            root.AddComponent<CharacterController>();
            var enemy = root.AddComponent<TrainingDummyEnemy>();
            enemy.RespawnOnDeath = false;
            var cards = new List<CardData>();
            for (int i = 0; i < 6; i++)
            {
                var data = CardData.Create($"anim_{i}", 4, CardShape.Strike, Element.Physical);
                cards.Add(data);
                spawned.Add(data);
            }
            enemy.Deck.SetStartingDeck(cards, newSeed: 2);
            var slot = root.AddComponent<CharacterModelSlot>();

            var template = new GameObject("AnimatedStandIn");
            spawned.Add(template);
            FxShapes.CreateVisual(PrimitiveType.Sphere, "Mesh", template.transform, Color.white);
            var templateAnimator = template.AddComponent<Animator>();
            templateAnimator.runtimeAnimatorController =
                AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(ControllerPath);
            Assert.IsNotNull(templateAnimator.runtimeAnimatorController, "Humanoid.controller missing");
            template.SetActive(false);

            var model = slot.Equip(template);
            root.GetComponent<CombatantStatus>().SetMaxHp(5); // so a 9 is lethal
            return new Rig
            {
                Enemy = enemy,
                Status = root.GetComponent<CombatantStatus>(),
                Animator = model.GetComponent<Animator>(),
                Bridge = root.GetComponent<CharacterAnimatorBridge>(),
            };
        }

        private static bool In(Animator a, string state) => a.GetCurrentAnimatorStateInfo(0).IsName(state);

        /// <summary>The dummy's AI (and so its wind-up timer) only runs with a target. One right in front keeps it still.</summary>
        private void GiveTarget(TrainingDummyEnemy enemy)
        {
            var target = new GameObject("AnimTarget");
            spawned.Add(target);
            target.transform.position = enemy.transform.position + enemy.transform.forward * 1f;
            enemy.Target = target.transform;
        }

        private static AttackPayload Lethal() =>
            new AttackPayload(1, Team.Player, 9, false, false, 0, CardShape.Strike, Element.Physical);

        [UnityTest]
        public IEnumerator Equip_AModelWithAnAnimator_AddsTheBridge_WithoutRootMotion()
        {
            var rig = Enemy();
            yield return null;

            Assert.IsNotNull(rig.Bridge);
            Assert.AreSame(rig.Animator, rig.Bridge.Animator);
            Assert.IsFalse(rig.Animator.applyRootMotion);
            Assert.IsTrue(In(rig.Animator, P.IdleState));
            LogAssert.NoUnexpectedReceived();
        }

        [Test]
        public void Equip_AModelWithoutAnAnimator_AddsNoBridge()
        {
            var root = new GameObject("PlainEnemy");
            spawned.Add(root);
            var slot = root.AddComponent<CharacterModelSlot>();
            var template = new GameObject("PlainStandIn");
            spawned.Add(template);
            FxShapes.CreateVisual(PrimitiveType.Sphere, "Mesh", template.transform, Color.white);

            slot.Equip(template);

            Assert.IsNull(root.GetComponent<CharacterAnimatorBridge>());
        }

        [UnityTest]
        public IEnumerator Telegraph_HoldsTheWindUp_WithMotionTimeEqualToProgress()
        {
            var rig = Enemy();
            GiveTarget(rig.Enemy);
            yield return null;

            rig.Enemy.ForceTelegraph();
            yield return null;
            yield return null;

            Assert.IsTrue(In(rig.Animator, P.WindUpState));
            Assert.IsTrue(rig.Animator.GetBool(P.WindingUpId));
            Assert.AreEqual(rig.Enemy.TelegraphProgress, rig.Animator.GetFloat(P.WindUpTimeId), 1e-5f);
            Assert.Greater(rig.Animator.GetFloat(P.WindUpTimeId), 0f);
        }

        [UnityTest]
        public IEnumerator ExtendedTelegraph_StaysInTheWindUp_UntilTheRealSwing()
        {
            var rig = Enemy();
            GiveTarget(rig.Enemy);
            yield return null;
            int swungFrame = -1;
            rig.Enemy.Swung += _ => swungFrame = Time.frameCount;

            rig.Enemy.ForceTelegraph();
            rig.Enemy.ExtendTelegraph(0.15f); // the Elite heavy-card extension
            yield return TestWait.UntilRealtime(() => In(rig.Animator, P.WindUpState), 1f);
            Assert.IsTrue(In(rig.Animator, P.WindUpState));
            yield return TestWait.UntilRealtime(() => swungFrame >= 0 || !In(rig.Animator, P.WindUpState), 3f);
            Assert.AreNotEqual(-1, swungFrame, "the wind-up pose ended before the swing");

            yield return null;
            Assert.IsTrue(In(rig.Animator, P.SwingState), "the swing pose plays on the swing");
        }

        [UnityTest]
        public IEnumerator Break_PlaysTheHitPose()
        {
            var rig = Enemy();
            yield return null;

            rig.Status.ApplyBreak();
            yield return null;
            yield return null;

            Assert.IsTrue(In(rig.Animator, P.HitState) || In(rig.Animator, P.StunState));
        }

        [UnityTest]
        public IEnumerator Death_PlaysDeath_AndReviveReturnsToIdle()
        {
            var rig = Enemy();
            yield return null;

            rig.Status.TakeHit(Lethal());
            yield return null;
            yield return null;
            Assert.IsTrue(In(rig.Animator, P.DeathState));
            Assert.IsTrue(rig.Animator.GetBool(P.DeadId));

            rig.Status.Revive();
            yield return null;
            Assert.IsTrue(In(rig.Animator, P.IdleState));
            Assert.IsFalse(rig.Animator.GetBool(P.DeadId));
        }

        [UnityTest]
        public IEnumerator Moving_Walks_AndStopping_Idles()
        {
            var rig = Enemy();
            var body = rig.Enemy.GetComponent<CharacterController>();
            yield return null;

            for (int i = 0; i < 4; i++)
            {
                body.Move(Vector3.right * (3f * Mathf.Max(Time.deltaTime, 0.01f)));
                yield return null;
            }
            Assert.Greater(rig.Bridge.LastSpeed, P.WalkThreshold);
            yield return null;
            Assert.IsTrue(In(rig.Animator, P.WalkState));

            for (int i = 0; i < 3; i++) yield return null;
            Assert.Less(rig.Bridge.LastSpeed, P.WalkThreshold);
            Assert.IsTrue(In(rig.Animator, P.IdleState));
        }

        [UnityTest]
        public IEnumerator HitStop_FreezesThePose()
        {
            var rig = Enemy();
            for (int i = 0; i < 5; i++) yield return null;

            Time.timeScale = 0f;
            yield return null; // this frame's delta was taken before the freeze
            float before = rig.Animator.GetCurrentAnimatorStateInfo(0).normalizedTime;
            for (int i = 0; i < 5; i++) yield return null;

            Assert.AreEqual(before, rig.Animator.GetCurrentAnimatorStateInfo(0).normalizedTime, 1e-6f);
        }
    }
}
#endif
