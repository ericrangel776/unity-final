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
    /// A player card that ties the card an enemy is winding up starts a Deadlock instead of cancelling (with a
    /// DeadlockController in the scene; TelegraphClashTests cover the no-controller fallback). The controller's clock is
    /// faked and the enemy's roll forced, so every outcome is deterministic.
    /// </summary>
    public class TelegraphDeadlockTests
    {
        private const int TelegraphValue = 5;
        private const float Start = 100f;
        private readonly List<Object> spawned = new List<Object>();
        private readonly List<ClashEvent> clashes = new List<ClashEvent>();
        private readonly List<DeadlockResult> results = new List<DeadlockResult>();
        private DeadlockController controller;
        private float fakeNow;

        [SetUp]
        public void SetUp()
        {
            Time.timeScale = 1f;
            fakeNow = Start;
            var go = new GameObject("ClashFx");
            spawned.Add(go);
            controller = go.AddComponent<DeadlockController>(); // adds HitStop too
            controller.Clock = () => fakeNow;
            clashes.Clear();
            results.Clear();
            ClashSystem.ClashOccurred += RecordClash;
            DeadlockController.Resolved += RecordResult;
        }

        [TearDown]
        public void TearDown()
        {
            ClashSystem.ClashOccurred -= RecordClash;
            DeadlockController.Resolved -= RecordResult;
            foreach (var o in spawned) if (o != null) Object.Destroy(o);
            spawned.Clear();
            Time.timeScale = 1f;
        }

        private void RecordClash(ClashEvent e) => clashes.Add(e);
        private void RecordResult(DeadlockResult r) => results.Add(r);

        private CombatActionController MakePlayer(Vector3 position)
        {
            var go = new GameObject("TelegraphPlayer");
            spawned.Add(go);
            go.transform.position = position;
            go.AddComponent<CombatantStatus>().Team = Team.Player;
            return go.AddComponent<CombatActionController>();
        }

        // No target: once winding up it stays frozen until a test sets one, so it can't race the physics steps.
        private TrainingDummyEnemy MakeDummy(Vector3 position)
        {
            var go = new GameObject("TelegraphDummy");
            spawned.Add(go);
            go.transform.position = position;
            go.AddComponent<CharacterController>();
            var dummy = go.AddComponent<TrainingDummyEnemy>();
            var cards = new List<CardData>();
            for (int i = 0; i < 6; i++)
            {
                var data = CardData.Create($"tdl_{i}", TelegraphValue, CardShape.Strike, Element.Physical);
                cards.Add(data);
                spawned.Add(data);
            }
            dummy.Deck.SetStartingDeck(cards, newSeed: 3);
            return dummy;
        }

        private static AttackPayload Card(CombatActionController c, int value) =>
            new AttackPayload(c.Status.OwnerId, Team.Player, value, false, false, Time.frameCount, CardShape.Strike,
                Element.Physical);

        /// <summary>Player at the origin swings an equal card into a dummy winding up 1.6 m ahead.</summary>
        private IEnumerator StartTelegraphTie(CombatActionController player, TrainingDummyEnemy dummy)
        {
            yield return null; // the dummy's Start() resets it to Recover, so the wind-up must begin after it
            dummy.ForceTelegraph();
            Assert.IsNotNull(dummy.CurrentTelegraph, "Setup: the dummy should be winding up.");
            player.Spawn(Card(player, TelegraphValue), Vector3.forward);
            yield return TestWait.UntilRealtime(() => controller.IsActive, 2f);
            Assert.IsTrue(controller.IsActive, "an equal card against a wind-up starts the Deadlock");
        }

        private IEnumerator FinishWindow()
        {
            fakeNow = Start + DeadlockRules.WindowSeconds + 0.01f;
            yield return TestWait.UntilRealtime(() => !controller.IsActive, 2f);
            Assert.IsFalse(controller.IsActive);
            Assert.AreEqual(1, results.Count, "exactly one Deadlock result");
        }

        /// <summary>After the freeze, give physics a few steps to land (or not land) the held hit.</summary>
        private static IEnumerator AfterFreeze()
        {
            yield return TestWait.UntilRealtime(() => Time.timeScale > 0f, 3f);
            for (int i = 0; i < 4; i++) yield return new WaitForFixedUpdate();
        }

        [UnityTest]
        public IEnumerator TelegraphTie_StartsDeadlock_AndDoesNotHitYet()
        {
            var player = MakePlayer(Vector3.zero);
            var dummy = MakeDummy(new Vector3(0f, 0f, 1.6f));
            yield return StartTelegraphTie(player, dummy);

            Assert.AreEqual(1, player.ActiveHitboxCount, "the player's swing is held, not cancelled");
            Assert.IsNotNull(dummy.CurrentTelegraph, "the enemy is still winding up");
            Assert.AreEqual(dummy.Status.MaxHp, dummy.Status.Hp, "no damage before the Deadlock ends");
            Assert.AreEqual(0f, Time.timeScale, "the world is frozen");
            CollectionAssert.IsEmpty(clashes, "the outcome is reported when the Deadlock ends");
        }

        [UnityTest]
        public IEnumerator TelegraphDeadlock_PlayerWins_BreaksEnemy_HitLands()
        {
            var player = MakePlayer(Vector3.zero);
            var dummy = MakeDummy(new Vector3(0f, 0f, 1.6f));
            controller.EnemyRollOverride = (DeadlockGrade.Miss, false);
            yield return StartTelegraphTie(player, dummy);

            fakeNow = Start + DeadlockRules.TargetTime;
            controller.SubmitPlayer(DeadlockChoice.Poke); // Perfect: 3 vs 0
            yield return FinishWindow();
            yield return AfterFreeze();

            Assert.AreEqual(ClashOutcome.AWins, results[0].Outcome);
            Assert.IsNull(dummy.CurrentTelegraph, "the anticipated attack is broken");
            Assert.AreEqual(1, dummy.Deck.Cycle.DiscardCount, "the broken card is spent");
            Assert.IsTrue(dummy.Status.IsStunned, "the enemy is card-broken");
            Assert.Less(dummy.Status.Hp, dummy.Status.MaxHp, "the winning swing follows through");
            Assert.AreEqual(1, clashes.Count);
            Assert.IsTrue(clashes[0].FromDeadlock);
            Assert.AreEqual(ClashOutcome.AWins, clashes[0].Result.Outcome);
        }

        [UnityTest]
        public IEnumerator TelegraphDeadlock_PushTie_GoesToThePlayer()
        {
            var player = MakePlayer(Vector3.zero);
            var dummy = MakeDummy(new Vector3(0f, 0f, 1.6f));
            controller.EnemyRollOverride = (DeadlockGrade.Miss, false);
            yield return StartTelegraphTie(player, dummy);

            yield return FinishWindow(); // no press: 0 vs 0

            Assert.AreEqual(0, results[0].PlayerPower);
            Assert.AreEqual(0, results[0].EnemyPower);
            Assert.AreEqual(ClashOutcome.AWins, results[0].Outcome, "nothing cancels");
            yield return AfterFreeze();
            Assert.IsTrue(dummy.Status.IsStunned);
        }

        [UnityTest]
        public IEnumerator TelegraphDeadlock_EnemyWins_BreaksPlayer_EnemyStillWindsUp()
        {
            var player = MakePlayer(Vector3.zero);
            var dummy = MakeDummy(new Vector3(0f, 0f, 1.6f));
            controller.EnemyRollOverride = (DeadlockGrade.Perfect, false);
            yield return StartTelegraphTie(player, dummy);
            var anticipated = dummy.CurrentTelegraph;

            yield return FinishWindow(); // no press: 0 vs 3

            Assert.AreEqual(ClashOutcome.BWins, results[0].Outcome);
            Assert.AreEqual(0, player.ActiveHitboxCount, "the player's card is broken");
            Assert.IsTrue(player.Status.IsStunned);
            Assert.AreSame(anticipated, dummy.CurrentTelegraph, "the enemy keeps winding up the same card");
            Assert.AreEqual(0, dummy.Deck.Cycle.DiscardCount, "its card is not spent yet");
            yield return AfterFreeze();
            Assert.AreEqual(dummy.Status.MaxHp, dummy.Status.Hp, "the broken swing never lands");
        }

        [UnityTest]
        public IEnumerator TelegraphDeadlock_EnemyCommit_NeverSpendsTheWindupCard()
        {
            var player = MakePlayer(Vector3.zero);
            var dummy = MakeDummy(new Vector3(0f, 0f, 1.6f));
            controller.EnemyRollOverride = (DeadlockGrade.Perfect, true);
            yield return StartTelegraphTie(player, dummy);
            var anticipated = dummy.CurrentTelegraph;

            yield return FinishWindow();

            Assert.AreEqual(TelegraphValue, results[0].EnemyCommittedValue, "it commits another hand card");
            Assert.AreSame(anticipated, dummy.CurrentTelegraph, "the wound-up card is still the one it will swing");
            CollectionAssert.DoesNotContain(dummy.Deck.Cycle.DiscardPile, anticipated);
        }

        [UnityTest]
        public IEnumerator DeadlockAlreadyRunning_TelegraphTieFallsBackToCancel()
        {
            var player = MakePlayer(Vector3.zero);
            var dummy = MakeDummy(new Vector3(0f, 0f, 1.6f));
            var other = MakePlayer(new Vector3(5f, 0f, 0f));
            var otherDummy = MakeDummy(new Vector3(5f, 0f, 1.6f));
            yield return StartTelegraphTie(player, dummy);

            // A second tie while the first Deadlock runs: resolved directly as today's cancel.
            otherDummy.ForceTelegraph();
            var hitbox = other.Spawn(Card(other, TelegraphValue), Vector3.forward);
            Assert.IsFalse(otherDummy.ResolveTelegraphClash(hitbox), "not held: there is no second Deadlock");
            Assert.AreEqual(0, other.ActiveHitboxCount, "the second tie cancels");
            Assert.IsNull(otherDummy.CurrentTelegraph);
        }
    }
}
