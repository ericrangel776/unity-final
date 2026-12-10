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
    /// The whole front-end loop in the real run scene (docs/specs/m5.7-front-end.md, step 6): title -> Start -> intro ->
    /// boss -> ending -> Return to title, once won and once lost. It ends on the title over a fresh run, with time running
    /// and the input held by the title; a defeat adds exactly one guest-book mark.
    /// </summary>
    public class FrontEndFlowTests : RunSceneTest
    {
        private const int FirstSeed = 4242; // a fixed seed, so "a new seed" can't collide with the clock-based one

        private RunScreens screens;
        private ISettingsStore savedStore;

        protected override void OnRunLoaded()
        {
            screens = Object.FindAnyObjectByType<RunScreens>();
            savedStore = RetroSettings.Store;
            RetroSettings.Store = new MemorySettingsStore();
            director.RestartRun(FirstSeed);
        }

        [TearDown]
        public void Restore()
        {
            HitStop.SetBaseTimeScale(1f);
            if (savedStore != null) RetroSettings.Store = savedStore;
            savedStore = null;
        }

        /// <summary>Title -> Start -> intro -> closed into play, then straight into the boss room.</summary>
        private IEnumerator TitleToBoss()
        {
            TitleView.Open(screens);
            Assert.IsInstanceOf<TitleView>(screens.Current);

            screens.HandleKey(TitleView.StartIndex);
            Assert.IsInstanceOf<IntroView>(screens.Current, "Start plays the intro");
            yield return null;

            screens.HandleConfirm();
            Assert.IsNull(screens.Current, "the intro closes into play");
            yield return null;
            Assert.IsFalse(director.Player.InputBlocked);
            Assert.AreEqual(FirstSeed, director.LastSeed);

            director.DebugEnterRoom(new MapCard(MapCardKind.Boss, RunState.BossIntensity));
            Assert.AreEqual(RunDirectorState.Fighting, director.State);
            Assert.IsNotNull(director.Boss);
            yield return null;
        }

        private void ClickReturnToTitle()
        {
            Assert.IsInstanceOf<RunEndView>(screens.Current);
            Button button = null;
            foreach (var b in screens.Canvas.GetComponentsInChildren<Button>(true))
                if (b.name == "ReturnToTitle" && b.transform.parent.name == nameof(RunEndView)) button = b;
            Assert.IsNotNull(button, "RunEndView has no Return to title button.");
            button.onClick.Invoke();
        }

        private IEnumerator AssertBackOnTheTitle(RunState finished)
        {
            Assert.IsInstanceOf<TitleView>(screens.Current, "the title shows over the new run");
            Assert.AreEqual(RunDirectorState.ChoosingDoor, director.State);
            Assert.AreNotSame(finished, director.Run, "a fresh run was dealt");
            Assert.AreNotEqual(FirstSeed, director.LastSeed, "the fresh run has a new seed");
            Assert.AreEqual(1, director.Run.RoomNumber);
            Assert.IsFalse(director.Player.GetComponent<CombatantStatus>().IsDead);
            Assert.IsFalse(PauseView.IsPaused);
            Assert.AreEqual(1f, HitStop.BaseTimeScale, 1e-6f, "nothing left the base time scale changed");
            // A hit-stop from the last blow may still be counting down on real time; it must end at 1.
            yield return TestWait.UntilRealtime(() => Time.timeScale == 1f, 2f);
            Assert.AreEqual(1f, Time.timeScale, 1e-6f, "time runs on the title");
            Assert.IsTrue(director.Player.InputBlocked, "the title holds the input");

            // And the loop goes round again: Start plays the intro once more.
            screens.HandleKey(TitleView.StartIndex);
            Assert.IsInstanceOf<IntroView>(screens.Current);
        }

        [UnityTest]
        public IEnumerator Victory_ThenReturnToTitle()
        {
            yield return TitleToBoss();

            director.DebugDefeatAllEnemies();
            Assert.AreEqual(RunDirectorState.Victory, director.State);
            var end = (RunEndView)screens.Current;
            Assert.IsTrue(end.Won);
            Assert.AreEqual(FrontEndText.Lines(FrontEndText.VictoryOutro), end.StoryText);
            Assert.AreEqual(0, GuestBook.Attempts);
            yield return null;

            var finished = director.Run;
            ClickReturnToTitle();
            yield return AssertBackOnTheTitle(finished);
            Assert.AreEqual(0, GuestBook.Attempts, "a victory leaves the guest book alone");
        }

        [UnityTest]
        public IEnumerator Defeat_ThenReturnToTitle_AddsOneMark()
        {
            RetroSettings.Store.SetInt(GuestBook.AttemptsKey, 2);
            yield return TitleToBoss();

            var lethal = new AttackPayload(12345, Team.Enemy, 999, false, true, Time.frameCount, CardShape.Strike,
                Element.Physical);
            director.Player.GetComponent<CombatantStatus>().TakeHit(lethal);
            Assert.AreEqual(RunDirectorState.Defeat, director.State);
            var end = (RunEndView)screens.Current;
            Assert.IsFalse(end.Won);
            Assert.AreEqual(3, GuestBook.Attempts, "the tally goes up by one");
            StringAssert.EndsWith(FrontEndText.GuestBookLine(3), end.GuestBookText);
            yield return null;

            var finished = director.Run;
            ClickReturnToTitle();
            yield return AssertBackOnTheTitle(finished);
            Assert.AreEqual(3, GuestBook.Attempts, "returning to the title adds no second mark");
        }
    }
}
