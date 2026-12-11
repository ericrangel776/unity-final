using System;
using System.Collections;
using DeckArpg.Core;
using DeckArpg.Gameplay;
using DeckArpg.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace DeckArpg.Tests.PlayMode
{
    /// <summary>
    /// The ending: run summary and restart (docs/specs/m3-ui.md, sub-step 6), the outro, the defeat line with the guest
    /// book, and Return to title (docs/specs/m5.7-front-end.md).
    /// </summary>
    public class RunEndViewTests : RunSceneTest
    {
        private RunScreens screens;
        private RunEndView end;
        private ISettingsStore savedStore;

        protected override void OnRunLoaded()
        {
            screens = Object.FindAnyObjectByType<RunScreens>();
            end = Object.FindAnyObjectByType<RunEndView>();
            Assert.IsNotNull(end, "RunEndView missing from M3_Run (rebuild the scene).");
            savedStore = RetroSettings.Store;
            RetroSettings.Store = new MemorySettingsStore(); // a fresh guest book
        }

        [TearDown]
        public void RestoreStore()
        {
            if (savedStore != null) RetroSettings.Store = savedStore;
            savedStore = null;
        }

        private void WinTheRun()
        {
            for (int room = 1; room <= RunState.BossRoom; room++)
            {
                director.ChooseDoor(0);
                ClearCurrentRoom();
            }
            Assert.AreEqual(RunDirectorState.Victory, director.State);
        }

        private Button EndButton(string name)
        {
            foreach (var button in screens.Canvas.GetComponentsInChildren<Button>(true))
                if (button.name == name && button.transform.parent.name == nameof(RunEndView)) return button;
            Assert.Fail($"RunEndView has no {name} button.");
            return null;
        }

        private void KillPlayer()
        {
            var lethal = new AttackPayload(12345, Team.Enemy, 999, false, true, Time.frameCount, CardShape.Strike, Element.Physical);
            director.Player.GetComponent<CombatantStatus>().TakeHit(lethal);
            Assert.AreEqual(RunDirectorState.Defeat, director.State);
        }

        private void ClearCurrentRoom()
        {
            if (director.State == RunDirectorState.Fighting)
            {
                director.DebugDefeatAllEnemies();
                if (director.State == RunDirectorState.Reward) director.FinishReward();
            }
            else director.LeaveUtility();
        }

        [Test]
        public void Defeat_ShowsTheSummary()
        {
            director.ChooseDoor(0);
            KillPlayer();

            Assert.IsTrue(end.IsOpen);
            Assert.IsFalse(end.Won);
            Assert.AreEqual("DEFEAT", end.TitleText);
            StringAssert.Contains($"Rooms cleared  0/{RunState.BossRoom}", end.StatsText);
            StringAssert.Contains($"Average Intensity  {RunUiText.AverageIntensity(director.Run)}", end.StatsText);
            StringAssert.Contains(RunUiText.MapCardName(director.Run.CurrentRoom.Kind), end.PathText);
        }

        [Test]
        public void Victory_ShowsTheSummary_WithAllRoomsCleared()
        {
            for (int room = 1; room <= RunState.BossRoom; room++)
            {
                director.ChooseDoor(0);
                ClearCurrentRoom();
            }
            Assert.AreEqual(RunDirectorState.Victory, director.State);
            Assert.IsTrue(end.IsOpen);
            Assert.IsTrue(end.Won);
            Assert.AreEqual("VICTORY", end.TitleText);
            StringAssert.Contains($"Rooms cleared  {RunState.BossRoom}/{RunState.BossRoom}", end.StatsText);
        }

        [Test]
        public void Back_DoesNotCloseTheSummary()
        {
            director.ChooseDoor(0);
            KillPlayer();
            screens.HandleBack();
            Assert.IsTrue(end.IsOpen);
        }

        [UnityTest]
        public IEnumerator Restart_StartsAFreshRun_AtTheFirstDoor()
        {
            director.ChooseDoor(0);
            KillPlayer();

            screens.HandleConfirm();

            Assert.IsFalse(end.IsOpen);
            Assert.AreEqual(RunDirectorState.ChoosingDoor, director.State);
            Assert.AreEqual(1, director.Run.RoomNumber);
            Assert.IsFalse(director.Player.GetComponent<CombatantStatus>().IsDead);
            yield return null;
            Assert.IsFalse(director.Player.InputBlocked);
        }
        [Test]
        public void Victory_ShowsTheOutro_AndNoGuestBook()
        {
            WinTheRun();
            Assert.AreEqual(FrontEndText.Lines(FrontEndText.VictoryOutro), end.StoryText);
            Assert.AreEqual(string.Empty, end.GuestBookText);
            Assert.AreEqual(0, GuestBook.Attempts, "a victory adds no mark");
        }

        [Test]
        public void Defeat_ShowsTheDefeatLine_AndTheGuestBookWithThisRunsMark()
        {
            director.ChooseDoor(0);
            KillPlayer();
            Assert.AreEqual(FrontEndText.Lines(FrontEndText.DefeatLines), end.StoryText);
            Assert.AreEqual(FrontEndText.GuestBookHeader + "\n|   1 attempt", end.GuestBookText);
        }

        [Test]
        public void Defeat_TallyCountsEarlierAttempts()
        {
            RetroSettings.Store.SetInt(GuestBook.AttemptsKey, 6);
            director.ChooseDoor(0);
            KillPlayer();
            StringAssert.EndsWith("||||/ ||   7 attempts", end.GuestBookText);
        }

        [Test]
        public void Victory_AfterADefeat_HidesTheGuestBookAgain()
        {
            director.ChooseDoor(0);
            KillPlayer();
            screens.HandleConfirm(); // New run
            WinTheRun();
            Assert.AreEqual(string.Empty, end.GuestBookText);
            Assert.AreEqual(FrontEndText.Lines(FrontEndText.VictoryOutro), end.StoryText);
        }

        [UnityTest]
        public IEnumerator ReturnToTitle_DealsAFreshRun_UnderTheTitle()
        {
            director.ChooseDoor(0);
            KillPlayer();
            var lost = director.Run;

            EndButton("ReturnToTitle").onClick.Invoke();

            Assert.IsFalse(end.IsOpen);
            Assert.IsInstanceOf<TitleView>(screens.Current);
            Assert.AreEqual(RunDirectorState.ChoosingDoor, director.State);
            Assert.AreEqual(1, director.Run.RoomNumber);
            Assert.AreNotSame(lost, director.Run, "a new run was dealt");
            Assert.IsFalse(director.Player.GetComponent<CombatantStatus>().IsDead);
            Assert.AreEqual(1, GuestBook.Attempts, "returning to the title adds no second mark");
            yield return null;
            Assert.IsTrue(director.Player.InputBlocked, "the title holds the input");
        }

        // ---- M5.9 layout (docs/specs/m5.9-step7-ship.md, part 1) ----

        private static readonly string[] LedgerLabels =
            { "Rooms cleared", "Average Intensity", "Pips", "Deck", "Relics" };

        private void AddEveryRelic()
        {
            foreach (RelicId relic in Enum.GetValues(typeof(RelicId))) director.Run.AddRelic(relic);
        }

        /// <summary>Clears rooms 1-5, then dies in the boss room: the longest path and a full relic row.</summary>
        private void LoseInTheBossRoom()
        {
            AddEveryRelic();
            for (int room = 1; room < RunState.BossRoom; room++)
            {
                director.ChooseDoor(0);
                ClearCurrentRoom();
            }
            director.ChooseDoor(0);
            KillPlayer();
        }

        private void AssertLedgerRows()
        {
            var entries = new System.Collections.Generic.List<string>(end.LedgerEntries);
            Assert.AreEqual(LedgerLabels.Length, end.LedgerRows.Count, "one ledger row per stat");
            for (int i = 0; i < LedgerLabels.Length; i++)
                StringAssert.StartsWith(LedgerLabels[i] + "|", entries[i]);
            StringAssert.StartsWith($"Rooms cleared|{RunUiText.RoomsCleared(director.Run)}/{RunState.BossRoom}", entries[0]);
            Assert.AreEqual($"Pips|{director.Run.Currency}", entries[2]);
            Assert.AreEqual($"Deck|{director.Run.Deck.Count} cards", entries[3]);
        }

        private void AssertPageFitsAboveTheButtons()
        {
            // The page is centred in the band between the buttons and the HUD strip; at the 1080-unit reference height
            // that band is 1080 - BandBottom - BandTopInset tall, and the page must fit inside it.
            var page = end.Page;
            Assert.AreSame(end.Band, page.parent, "the page sits in the band");
            Assert.AreEqual(RunEndView.BandBottom, end.Band.offsetMin.y, 0.01f);
            Assert.AreEqual(-RunEndView.BandTopInset, end.Band.offsetMax.y, 0.01f);
            Assert.AreEqual(Vector2.zero, page.anchoredPosition, "centred in the band");
            Assert.LessOrEqual(page.sizeDelta.y, 1080f - RunEndView.BandBottom - RunEndView.BandTopInset,
                "the page overlaps the buttons or the HUD strip");
            Assert.AreEqual(0f, Mathf.Repeat(page.sizeDelta.y, 6f), 0.01f, "an even number of grid steps keeps the edges on the grid");
            var lastRow = end.LedgerRows[end.LedgerRows.Count - 1];
            Assert.Greater(lastRow.sizeDelta.y, 0f);
        }

        private void AssertPageOnTheGrid()
        {
            foreach (var rect in end.Page.GetComponentsInChildren<RectTransform>(true))
            {
                Assert.AreEqual(0f, Mathf.Repeat(rect.anchoredPosition.x, 3f), 0.01f, rect.name + " x off the grid");
                Assert.AreEqual(0f, Mathf.Repeat(rect.anchoredPosition.y, 3f), 0.01f, rect.name + " y off the grid");
                Assert.AreEqual(0f, Mathf.Repeat(rect.sizeDelta.y, 3f), 0.01f, rect.name + " height off the grid");
            }
        }

        [Test]
        public void Victory_LedgerHasOneRowPerStat_AndNoRegister()
        {
            WinTheRun();
            AssertLedgerRows();
            Assert.IsFalse(end.RegisterShown, "the guest book shows only on a defeat");
        }

        [Test]
        public void Defeat_LedgerHasOneRowPerStat_AndTheRegister()
        {
            director.ChooseDoor(0);
            KillPlayer();
            AssertLedgerRows();
            Assert.IsTrue(end.RegisterShown);
            StringAssert.Contains("Relics|None", string.Join("\n", end.LedgerEntries));
        }

        [Test]
        public void Victory_WithEveryRelic_FitsOnePage_OnTheGrid()
        {
            AddEveryRelic();
            WinTheRun();
            Assert.AreEqual($"Relics|{RunUiText.Relics(director.Run.Relics, 0)}",
                new System.Collections.Generic.List<string>(end.LedgerEntries)[4]);
            AssertPageFitsAboveTheButtons();
            AssertPageOnTheGrid();
        }

        [Test]
        public void Defeat_InTheBossRoom_WithEveryRelic_FitsOnePage_OnTheGrid()
        {
            RetroSettings.Store.SetInt(GuestBook.AttemptsKey, 41); // a long tally
            LoseInTheBossRoom();
            Assert.IsTrue(end.RegisterShown);
            AssertPageFitsAboveTheButtons();
            AssertPageOnTheGrid();
        }

        [Test]
        public void ReturnToTitle_IsClickOnly()
        {
            director.ChooseDoor(0);
            KillPlayer();
            for (int i = 0; i < 9; i++) screens.HandleKey(i);
            Assert.AreSame(end, screens.Current, "the number keys don't leave the ending");
        }
    }
}
