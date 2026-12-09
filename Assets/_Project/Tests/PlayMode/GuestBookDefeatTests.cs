using System.Collections;
using DeckArpg.Core;
using DeckArpg.Gameplay;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace DeckArpg.Tests.PlayMode
{
    /// <summary>
    /// The guest book gets one mark per defeat in the real run scene (docs/specs/m5.7-front-end.md), and test runs never
    /// write the player's real saved settings.
    /// </summary>
    public class GuestBookDefeatTests : RunSceneTest
    {
        private ISettingsStore savedStore;
        private CombatantStatus playerStatus;

        protected override void OnRunLoaded()
        {
            savedStore = RetroSettings.Store;
            RetroSettings.Store = new MemorySettingsStore();
            playerStatus = director.Player.GetComponent<CombatantStatus>();
        }

        [TearDown]
        public void RestoreStore()
        {
            if (savedStore != null) RetroSettings.Store = savedStore;
            savedStore = null;
        }

        private IEnumerator Die()
        {
            var lethal = new AttackPayload(12345, Team.Enemy, 999, false, true, Time.frameCount, CardShape.Strike,
                Element.Physical);
            playerStatus.TakeHit(lethal);
            yield return null;
        }

        [UnityTest]
        public IEnumerator Defeat_AddsOneMark()
        {
            director.DebugEnterRoom(new MapCard(MapCardKind.Vanguard, 1));
            yield return null;
            Assert.AreEqual(RunDirectorState.Fighting, director.State);

            yield return Die();

            Assert.AreEqual(RunDirectorState.Defeat, director.State);
            Assert.AreEqual(1, GuestBook.Attempts);
        }

        [UnityTest]
        public IEnumerator SecondLethalHit_AfterDefeat_DoesNotAddAnotherMark()
        {
            director.DebugEnterRoom(new MapCard(MapCardKind.Vanguard, 1));
            yield return null;
            yield return Die();
            yield return Die();
            Assert.AreEqual(1, GuestBook.Attempts);
        }

        [UnityTest]
        public IEnumerator EachDefeatedRun_AddsItsOwnMark()
        {
            for (int run = 0; run < 2; run++)
            {
                director.RestartRun(run + 1);
                yield return null;
                director.DebugEnterRoom(new MapCard(MapCardKind.Vanguard, 1));
                yield return null;
                yield return Die();
            }
            Assert.AreEqual(2, GuestBook.Attempts);
        }

        [UnityTest]
        public IEnumerator RestartingWithoutADefeat_AddsNoMark()
        {
            director.RestartRun(7);
            yield return null;
            Assert.AreEqual(0, GuestBook.Attempts);
        }

        [Test]
        public void Batchmode_KeepsTheMemoryStore_NotPlayerPrefs()
        {
            if (!Application.isBatchMode) Assert.Ignore("Only meaningful in a batchmode run.");
            Assert.IsNotInstanceOf<PlayerPrefsSettingsStore>(savedStore,
                "Batchmode test runs must not read or write the player's real PlayerPrefs.");
        }
    }
}
