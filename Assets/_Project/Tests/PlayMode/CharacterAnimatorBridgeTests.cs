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

        // ---- the player (docs/specs/m5.4b-nico.md) ----

        private PlayerStandIn Player()
        {
            var ground = FxShapes.CreateVisual(PrimitiveType.Cube, "Ground", null, Color.grey);
            ground.transform.localScale = new Vector3(40f, 0.2f, 40f);
            ground.transform.position = new Vector3(0f, -0.1f, 0f);
            ground.AddComponent<BoxCollider>();
            spawned.Add(ground);
            var rig = PlayerStandIn.Make(spawned, PlayerStandIn.Template(spawned), Vector3.zero);
            Assert.IsNotNull(rig.Bridge, "the stand-in's Animator gets a bridge");
            Assert.IsNotNull(rig.Animator);
            return rig;
        }

        private static float UpperWeight(Animator a) => a.GetLayerWeight(P.UpperBodyLayer);

        [TestCase(Element.Physical, CardShape.Strike, CardShape.Strike)]
        [TestCase(Element.Physical, CardShape.Throw, CardShape.Throw)]
        [TestCase(Element.Physical, CardShape.Arcana, CardShape.Arcana)]
        [TestCase(Element.Fire, CardShape.Strike, CardShape.Throw)]
        [TestCase(Element.Lightning, CardShape.Arcana, CardShape.Throw)]
        [TestCase(Element.Ice, CardShape.Strike, CardShape.Arcana)]
        [TestCase(Element.Wind, CardShape.Throw, CardShape.Arcana)]
        public void PlayerAttack_PosesByDelivery(Element element, CardShape printed, CardShape pose)
        {
            var rig = Player();

            rig.Combat.Spawn(rig.Card(element, printed), Vector3.forward);

            Assert.IsTrue(rig.Animator.GetBool(P.AttackId), "Attack fired");
            Assert.AreEqual((int)pose, rig.Animator.GetInteger(P.ShapeId), $"{element} {printed} poses as {pose}");
            Assert.IsFalse(rig.Animator.GetBool(P.SleightId));
            Assert.IsTrue(rig.Bridge.ActionFacingAim, "an attack faces the aim");
        }

        [UnityTest]
        public IEnumerator PlayerStrikeSleight_TriggersSleightOnce_AndNeverAttack()
        {
            var rig = Player();
            var hitboxes = new List<AttackHitbox>();
            rig.Combat.HitboxSpawned += hitboxes.Add;
            yield return null;

            rig.Combat.SpawnSleight(rig.StrikeSleight(), Vector3.forward);
            Assert.IsTrue(rig.Animator.GetBool(P.SleightId), "Sleight fired");
            Assert.AreEqual((int)CardShape.Strike, rig.Animator.GetInteger(P.ShapeId));
            Assert.IsFalse(rig.Animator.GetBool(P.AttackId));
            rig.Animator.ResetTrigger(P.SleightId);

            yield return TestWait.UntilRealtime(() => hitboxes.Count >= 3, 3f);
            Assert.AreEqual(3, hitboxes.Count, "Setup: the combo spawns three hits");
            Assert.IsFalse(rig.Animator.GetBool(P.SleightId), "the later hits don't re-fire the Sleight");
            Assert.IsFalse(rig.Animator.GetBool(P.AttackId), "a Sleight's hits never play an attack");
        }

        [UnityTest]
        public IEnumerator PlayerSleight_ByAnotherCaster_IsIgnored()
        {
            var rig = Player();
            var other = PlayerStandIn.Make(spawned, null, new Vector3(10f, 0f, 0f), "OtherCaster");
            yield return null;

            other.Combat.SpawnSleight(other.StrikeSleight(), Vector3.forward);

            Assert.IsFalse(rig.Animator.GetBool(P.SleightId));
        }

        [UnityTest]
        public IEnumerator PlayerDash_SetsDashing_UntilItEnds()
        {
            var rig = Player();
            yield return null;

            Assert.IsTrue(rig.Motor.TryDash());
            yield return null;
            Assert.IsTrue(rig.Animator.GetBool(P.DashingId));

            yield return TestWait.UntilRealtime(() => !rig.Motor.IsDashing, 2f);
            yield return null;
            Assert.IsFalse(rig.Animator.GetBool(P.DashingId));
        }

        [UnityTest]
        public IEnumerator PlayerHeal_SetsHealing_WithTheUpperLayerOn_UntilItCompletes()
        {
            var rig = Player();
            bool completed = false;
            rig.Heal.Completed += _ => completed = true;
            yield return null;
            Assert.AreEqual(0f, UpperWeight(rig.Animator), "the upper layer starts off");

            Assert.IsTrue(rig.BeginHeal());
            yield return null;
            Assert.IsTrue(rig.Animator.GetBool(P.HealingId));
            Assert.AreEqual(1f, UpperWeight(rig.Animator));
            Assert.IsTrue(rig.Bridge.ActionFacingAim);

            yield return TestWait.UntilRealtime(() => completed, 3f);
            Assert.IsTrue(completed, "Setup: the heal completes");
            yield return null;
            Assert.IsFalse(rig.Animator.GetBool(P.HealingId));
            Assert.AreEqual(0f, UpperWeight(rig.Animator));
        }

        [UnityTest]
        public IEnumerator PlayerHeal_Interrupted_DropsTheUpperLayer()
        {
            var rig = Player();
            yield return null;
            Assert.IsTrue(rig.BeginHeal());
            yield return null;
            Assert.AreEqual(1f, UpperWeight(rig.Animator));

            Assert.IsTrue(rig.Motor.TryDash()); // a dash cancels the channel
            yield return null;

            Assert.IsFalse(rig.Animator.GetBool(P.HealingId));
            Assert.IsTrue(rig.Animator.GetBool(P.DashingId));
            Assert.AreEqual(0f, UpperWeight(rig.Animator));
        }

        [UnityTest]
        public IEnumerator PlayerReload_SetsReloading_WithTheUpperLayerOn_UntilItEnds()
        {
            var rig = Player();
            yield return null;

            Assert.IsTrue(rig.BeginReload(), "Setup: the deck can reload");
            yield return null;
            Assert.IsTrue(rig.Animator.GetBool(P.ReloadingId));
            Assert.AreEqual(1f, UpperWeight(rig.Animator));
            Assert.IsTrue(rig.Bridge.ActionFacingAim);

            rig.Deck.Reload.Cancel();
            yield return null;
            Assert.IsFalse(rig.Animator.GetBool(P.ReloadingId));
            Assert.AreEqual(0f, UpperWeight(rig.Animator));
        }

        [UnityTest]
        public IEnumerator PlayerDeath_ClearsEveryPlayerParameter_AndTheUpperLayer()
        {
            var rig = Player();
            yield return null;
            Assert.IsTrue(rig.BeginReload());
            rig.Combat.SpawnSleight(rig.StrikeSleight(), Vector3.forward);
            yield return null;
            Assert.AreEqual(1f, UpperWeight(rig.Animator), "Setup: reloading");

            rig.Status.TakeHit(rig.Lethal());
            Assert.IsTrue(rig.Status.IsDead, "Setup: the hit is lethal");
            yield return null;
            yield return null;

            Assert.IsTrue(rig.Animator.GetBool(P.DeadId));
            Assert.IsTrue(rig.Animator.GetBool(P.DeathId));
            Assert.IsFalse(rig.Animator.GetBool(P.SleightId));
            Assert.IsFalse(rig.Animator.GetBool(P.AttackId));
            Assert.IsFalse(rig.Animator.GetBool(P.DashingId));
            Assert.IsFalse(rig.Animator.GetBool(P.HealingId));
            Assert.IsFalse(rig.Animator.GetBool(P.ReloadingId), "the reload still runs, but the dead don't reload");
            Assert.AreEqual(0f, UpperWeight(rig.Animator));
        }

        [Test]
        public void PlayerSetVictory_WritesVictory_AndHoldsTheAim()
        {
            var rig = Player();

            rig.Bridge.SetVictory(true);
            Assert.IsTrue(rig.Animator.GetBool(P.VictoryId));
            Assert.IsTrue(rig.Bridge.ActionFacingAim);

            rig.Bridge.SetVictory(false);
            Assert.IsFalse(rig.Animator.GetBool(P.VictoryId));
            Assert.IsFalse(rig.Bridge.ActionFacingAim);
        }

        [UnityTest]
        public IEnumerator PlayerAttack_FacesTheAim_ForActionFacingSeconds()
        {
            var rig = Player();
            yield return null;

            rig.Combat.Spawn(rig.Card(), Vector3.forward);
            Assert.IsTrue(rig.Bridge.ActionFacingAim);
            yield return TestWait.Realtime(CharacterAnimatorBridge.ActionFacingSeconds + 0.15f);

            Assert.IsFalse(rig.Bridge.ActionFacingAim);
        }
    }
}
#endif
