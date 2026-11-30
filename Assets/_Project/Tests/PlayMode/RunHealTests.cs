using System.Collections;
using System.Linq;
using DeckArpg.Core;
using DeckArpg.Gameplay;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace DeckArpg.Tests.PlayMode
{
    /// <summary>
    /// Heals in a real run. The run restores HP to its room-clear value at every door, so a heal played after the room
    /// is cleared used to show "+9" and then vanish in the next room (playtest bug: "heals do nothing"). Heals now work
    /// only while a fight is on; outside one the card is rejected.
    /// </summary>
    public class RunHealTests : RunSceneTest
    {
        private CombatantStatus player;
        private DeckRuntimeManager playerDeck;

        protected override void OnRunLoaded()
        {
            player = director.Player.GetComponent<CombatantStatus>();
            playerDeck = director.Player.GetComponent<DeckRuntimeManager>();
            TrainingDummyEnemy.DebugFreezeAI = true; // no enemy swing may interrupt a channel
            director.RestartRun(5);
        }

        [TearDown]
        public void UnfreezeAI() => TrainingDummyEnemy.DebugFreezeAI = false;

        /// <summary>Swaps every non-0 card in the run deck for a Mend 3 and re-deals, so the hand holds heals.</summary>
        private void UseOnlyMends()
        {
            foreach (var card in director.Run.Deck.Where(c => !c.IsZeroBreaker).ToList()) director.Run.RemoveCard(card);
            var mend = CardData.Create("run_heal_test_mend", 3, heal: true);
            for (int i = 0; i < 3; i++) director.Run.AddCard(mend);
            director.DebugAddCard(mend); // re-deals the player's cycle
        }

        private int HealSlot()
        {
            for (int i = 0; i < DeckCycle.HandSize; i++)
                if (playerDeck.Cycle.Hand[i] != null && playerDeck.Cycle.Hand[i].IsHeal) return i;
            Assert.Fail("No heal card in hand.");
            return -1;
        }

        /// <summary>The kill's hit-stop freezes time; wait it out so the channel runs on normal time.</summary>
        private static IEnumerator HitStopOver() => TestWait.UntilRealtime(() => Time.timeScale > 0f, 3f);

        /// <summary>Clears a Vanguard room at 50 HP and closes the reward: the player stands at the exit door.</summary>
        private IEnumerator ClearRoomToDoorAt50Hp()
        {
            director.DebugEnterRoom(new MapCard(MapCardKind.Vanguard, 3));
            director.DebugSetPlayerHp(50);
            director.DebugDefeatAllEnemies();
            director.FinishReward();
            Assert.AreEqual(RunDirectorState.ChoosingDoor, director.State);
            yield return HitStopOver();
        }

        [UnityTest]
        public IEnumerator HealAtDoor_HpShownMatchesHpInNextRoom()
        {
            yield return ClearRoomToDoorAt50Hp();
            UseOnlyMends();
            director.Player.Execute(CombatCommand.PlaySlot1 + HealSlot());
            yield return TestWait.UntilRealtime(() => !director.Player.HealChannel.IsChannelling, 3f);
            int shown = player.Hp;

            director.ChooseDoor(0);

            Assert.AreEqual(shown, player.Hp, "a heal the HUD showed at the door must not vanish in the next room");
        }

        [UnityTest]
        public IEnumerator HealAtDoor_IsRejected_CardStaysInHand()
        {
            yield return ClearRoomToDoorAt50Hp();
            UseOnlyMends();
            int slot = HealSlot();
            var card = playerDeck.Cycle.Hand[slot];

            Assert.IsFalse(director.Player.Execute(CombatCommand.PlaySlot1 + slot));

            Assert.IsFalse(director.Player.HealChannel.IsChannelling);
            Assert.AreSame(card, playerDeck.Cycle.Hand[slot]);
            Assert.AreEqual(50, player.Hp);
        }

        [UnityTest]
        public IEnumerator HealAtDoor_RaisesHealBlocked()
        {
            yield return ClearRoomToDoorAt50Hp();
            UseOnlyMends();
            CombatantStatus blocked = null;
            void OnBlocked(CombatantStatus who) => blocked = who;
            PlayerCombatInput.HealBlocked += OnBlocked;
            try
            {
                director.Player.Execute(CombatCommand.PlaySlot1 + HealSlot());
            }
            finally
            {
                PlayerCombatInput.HealBlocked -= OnBlocked;
            }
            Assert.AreSame(player, blocked);
            var view = Object.FindAnyObjectByType<DeckArpg.UI.DamageNumberView>();
            Assert.IsNotNull(view, "the run scene has the damage-number view");
            Assert.IsTrue(view.Active.Any(s => s.Text == DeckArpg.UI.DamageNumberView.HealBlockedText),
                "the player sees \"No foes\"");
        }

        [UnityTest]
        public IEnumerator MidFightHeal_CarriesIntoNextRoom()
        {
            director.DebugEnterRoom(new MapCard(MapCardKind.Vanguard, 3));
            director.DebugSetPlayerHp(50);
            UseOnlyMends();
            yield return HitStopOver();
            // Execute skips the input loop's "not stunned" gate, so wait like the game would.
            yield return TestWait.UntilRealtime(() => !player.IsStunned, 3f);
            string interruptedBy = "not interrupted";
            void Record() => interruptedBy = System.Environment.StackTrace;
            director.Player.HealChannel.Interrupted += Record;
            var log = new System.Text.StringBuilder();
            void Healed(int a) => log.Append($" healed {a} (hp {player.Hp}) f{Time.frameCount};");
            void Hurt(int d) => log.Append($" damaged {d} (hp {player.Hp}) f{Time.frameCount}: {System.Environment.StackTrace};");
            player.Healed += Healed;
            player.Damaged += Hurt;
            Assert.IsTrue(director.Player.Execute(CombatCommand.PlaySlot1 + HealSlot()),
                $"stunned={player.IsStunned} dead={player.IsDead} hp={player.Hp}/{player.MaxHp} ts={Time.timeScale}");
            Assert.IsTrue(director.Player.HealChannel.IsChannelling, "a played heal card always starts its channel");
            yield return TestWait.UntilRealtime(() => !director.Player.HealChannel.IsChannelling, 3f);
            director.Player.HealChannel.Interrupted -= Record;
            player.Healed -= Healed;
            player.Damaged -= Hurt;
            Assert.AreEqual(59, player.Hp, interruptedBy + " |" + log);

            director.DebugEnterRoom(new MapCard(MapCardKind.Vanguard, 3)); // clears the room, then the next door

            Assert.AreEqual(59, player.Hp);
        }

        [Test]
        public void HealsAllowed_OnlyWhileFighting()
        {
            Assert.AreEqual(RunDirectorState.ChoosingDoor, director.State);
            Assert.IsFalse(director.Player.HealsAllowed, "at the first door");
            director.DebugEnterRoom(new MapCard(MapCardKind.Vanguard, 3));
            Assert.IsTrue(director.Player.HealsAllowed, "in a fight");
            director.DebugDefeatAllEnemies();
            Assert.IsFalse(director.Player.HealsAllowed, "at the reward");
        }
    }
}
