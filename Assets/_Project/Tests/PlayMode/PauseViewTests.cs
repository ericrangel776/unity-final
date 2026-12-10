using System.Collections;
using DeckArpg.Core;
using DeckArpg.Gameplay;
using DeckArpg.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace DeckArpg.Tests.PlayMode
{
    /// <summary>
    /// The pause menu (docs/specs/m5.7-front-end.md): Esc in a fight stops time and sound through the one time-scale
    /// owner, everything that leaves the menu puts them back exactly, and it never opens where it would break something
    /// (a Deadlock, an ended run, the Esc that just closed a screen).
    /// </summary>
    public class PauseViewTests : RunSceneTest
    {
        private RunScreens screens;
        private ISettingsStore savedStore;
        private Keyboard keyboard;
        private InputSettings.BackgroundBehavior savedBackground;
        private InputSettings.EditorInputBehaviorInPlayMode savedEditorInput;
        private GameObject foe;
        private int quits;

        protected override void OnRunLoaded()
        {
            screens = Object.FindAnyObjectByType<RunScreens>();
            savedStore = RetroSettings.Store;
            RetroSettings.Store = new MemorySettingsStore();
            quits = 0;
            GameQuit.Override = () => quits++;
            director.DebugEnterRoom(new MapCard(MapCardKind.Vanguard, 1));
            Assert.AreEqual(RunDirectorState.Fighting, director.State);
            Assert.IsNull(screens.Current);
        }

        [TearDown]
        public void Restore()
        {
            var view = Object.FindAnyObjectByType<PauseView>();
            if (view != null && view.IsOpen) view.Resume();
            HitStop.SetBaseTimeScale(1f);
            AudioListener.pause = false;
            GameQuit.Override = null;
            if (savedStore != null) RetroSettings.Store = savedStore;
            savedStore = null;
            if (foe != null) Object.Destroy(foe);
            if (keyboard == null) return;
            InputSystem.RemoveDevice(keyboard);
            keyboard = null;
            InputSystem.settings.backgroundBehavior = savedBackground;
            InputSystem.settings.editorInputBehaviorInPlayMode = savedEditorInput;
        }

        private PauseView OpenPause()
        {
            Assert.IsTrue(screens.TryPause(), "Esc in a fight should pause.");
            return (PauseView)screens.Current;
        }

        private static void AssertPaused()
        {
            Assert.IsTrue(PauseView.IsPaused);
            Assert.AreEqual(0f, Time.timeScale);
            Assert.AreEqual(0f, HitStop.BaseTimeScale);
            Assert.IsTrue(AudioListener.pause);
        }

        private static void AssertRunning(float scale = 1f)
        {
            Assert.IsFalse(PauseView.IsPaused);
            Assert.AreEqual(scale, Time.timeScale, 1e-6f);
            Assert.AreEqual(scale, HitStop.BaseTimeScale, 1e-6f);
            Assert.IsFalse(AudioListener.pause);
        }

        // ---- opening ----

        [Test]
        public void Pause_StopsTimeAndSound_AndBlocksInput()
        {
            OpenPause();
            AssertPaused();
            Assert.IsTrue(director.Player.InputBlocked);
            Assert.IsTrue(screens.CombatHudHidden);
        }

        [UnityTest]
        public IEnumerator EscKey_PausesThenResumes()
        {
            savedBackground = InputSystem.settings.backgroundBehavior;
            savedEditorInput = InputSystem.settings.editorInputBehaviorInPlayMode;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            InputSystem.settings.editorInputBehaviorInPlayMode =
                InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            keyboard = InputSystem.AddDevice<Keyboard>();
            yield return null;

            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Escape));
            yield return null;
            Assert.IsInstanceOf<PauseView>(screens.Current, "Esc in play opens the pause menu");
            AssertPaused();
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            yield return null;

            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Escape));
            yield return null;
            Assert.IsNull(screens.Current, "Esc on the pause menu resumes, and the same Esc doesn't pause again");
            AssertRunning();
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
        }

        [Test]
        public void Pause_IsRefused_AfterTheRunEnds()
        {
            var lethal = new AttackPayload(12345, Team.Enemy, 999, false, true, Time.frameCount, CardShape.Strike,
                Element.Physical);
            director.Player.GetComponent<CombatantStatus>().TakeHit(lethal);
            Assert.AreEqual(RunDirectorState.Defeat, director.State);
            screens.Hide(); // even with the summary closed
            Assert.IsFalse(PauseView.CanOpen(director));
        }

        [UnityTest]
        public IEnumerator Pause_IsRefused_DuringADeadlock()
        {
            director.RestartRun(5); // no room enemies to join the clash
            var deadlock = DeadlockController.Current;
            var playerCombat = director.Player.GetComponent<CombatActionController>();
            var forward = Vector3.forward;
            director.Player.GetComponent<PlayerMotor>().SetAimDirection(forward);
            foe = new GameObject("PauseDeadlockFoe");
            foe.transform.position = director.Player.transform.position + forward * 2.2f;
            var status = foe.AddComponent<CombatantStatus>();
            status.Team = Team.Enemy;
            var enemy = foe.AddComponent<CombatActionController>();
            enemy.Spawn(new AttackPayload(status.OwnerId, Team.Enemy, 5, false, false, 1, CardShape.Strike,
                Element.Physical), -forward);
            playerCombat.Spawn(new AttackPayload(playerCombat.Status.OwnerId, Team.Player, 5, false, false, 2,
                CardShape.Strike, Element.Physical), forward);
            yield return TestWait.UntilRealtime(() => deadlock.IsActive, 2f);
            Assert.IsTrue(deadlock.IsActive, "an equal-value clash starts the Deadlock");

            Assert.IsFalse(screens.TryPause(), "Esc during a Deadlock does nothing");
            Assert.IsFalse(PauseView.IsPaused);
        }

        [UnityTest]
        public IEnumerator EscThatClosesAScreen_DoesNotAlsoPause()
        {
            director.RestartRun(3);
            IntroView.Open(screens);
            screens.HandleBack(); // the Esc closes the intro...
            Assert.IsFalse(screens.TryPause(), "...and must not open the pause menu in the same frame");
            yield return null;
            Assert.IsTrue(screens.TryPause(), "a later Esc does pause (walking to the first door)");
        }

        [Test]
        public void SecondOpen_DoesNotSaveZero_AsTheResumeScale()
        {
            var view = OpenPause();
            PauseView.Open(screens); // a second pause while paused
            view.Resume();
            AssertRunning();
        }

        // ---- resuming ----

        [TestCase(0)] // key 1
        [TestCase(-1)] // Esc
        [TestCase(-2)] // Enter
        public void Resume_RestoresTimeAndSound(int how)
        {
            OpenPause();
            if (how == -1) screens.HandleBack();
            else if (how == -2) screens.HandleConfirm();
            else screens.HandleKey(how);
            Assert.IsNull(screens.Current);
            AssertRunning();
        }

        [UnityTest]
        public IEnumerator Resume_ReleasesInput_AfterTheFrame()
        {
            OpenPause().Resume();
            Assert.IsTrue(director.Player.InputBlocked, "released only in LateUpdate");
            yield return null;
            yield return null;
            Assert.IsFalse(director.Player.InputBlocked);
        }

        [Test]
        public void Resume_KeepsADebugSlowMo()
        {
            HitStop.SetBaseTimeScale(0.5f);
            OpenPause().Resume();
            AssertRunning(0.5f);
        }

        [UnityTest]
        public IEnumerator Pause_DuringAHitStopFreeze_ResumesAtFullSpeed()
        {
            var hitStop = Object.FindAnyObjectByType<HitStop>();
            Assert.IsNotNull(hitStop, "M3_Run has a HitStop.");
            hitStop.Freeze(0.2f);
            Assert.IsTrue(hitStop.IsFrozen);
            var view = OpenPause();
            yield return TestWait.Realtime(0.4f); // the freeze ends behind the menu
            Assert.IsFalse(hitStop.IsFrozen);
            Assert.AreEqual(0f, Time.timeScale, "still paused after the freeze ended");
            view.Resume();
            AssertRunning();
        }

        [Test]
        public void DisablingTheMenu_WhilePaused_Unpauses()
        {
            var view = OpenPause();
            view.enabled = false; // as when the scene unloads
            AssertRunning();
            view.enabled = true;
        }

        [UnityTest]
        public IEnumerator DeathWhilePaused_EndsThePause()
        {
            OpenPause();
            var lethal = new AttackPayload(12345, Team.Enemy, 999, false, true, Time.frameCount, CardShape.Strike,
                Element.Physical);
            director.Player.GetComponent<CombatantStatus>().TakeHit(lethal); // only a test can land a hit now
            Assert.IsInstanceOf<RunEndView>(screens.Current);
            yield return null;
            // The pause is over at once. The lethal hit also started the normal player-hurt hit-stop freeze, and
            // SetBaseTimeScale leaves a running freeze alone, so full speed comes back when that freeze ends.
            Assert.IsFalse(PauseView.IsPaused);
            Assert.AreEqual(1f, HitStop.BaseTimeScale, 1e-6f);
            Assert.IsFalse(AudioListener.pause);
            yield return TestWait.UntilRealtime(() => !Object.FindAnyObjectByType<HitStop>().IsFrozen, 2f);
            AssertRunning();
        }

        // ---- pages ----

        [TestCase(PauseView.HowToPlayIndex, typeof(HowToPlayView))]
        [TestCase(PauseView.OptionsIndex, typeof(OptionsView))]
        public void PausePages_StayPaused_AndEscReturnsToThePauseMenu(int key, System.Type page)
        {
            var view = OpenPause();
            screens.HandleKey(key);
            Assert.IsInstanceOf(page, screens.Current);
            Assert.AreSame(view, ((FrontEndPanel)screens.Current).ReturnTo);
            AssertPaused();
            screens.HandleBack();
            Assert.AreSame(view, screens.Current);
            AssertPaused();
        }

        [UnityTest]
        public IEnumerator OptionsFromPause_StaysPausedOverFrames()
        {
            OpenPause();
            screens.HandleKey(PauseView.OptionsIndex);
            yield return null;
            yield return null;
            AssertPaused();
        }

        // ---- return to title and quit ----

        [Test]
        public void ReturnToTitle_AsksFirst_AndNoGoesBack()
        {
            var view = OpenPause();
            screens.HandleKey(PauseView.ReturnToTitleIndex);
            Assert.IsTrue(view.Confirming);
            Assert.AreSame(view, screens.Current);
            AssertPaused();

            screens.HandleKey(PauseView.ConfirmNoIndex);
            Assert.IsFalse(view.Confirming);
            Assert.AreEqual(RunDirectorState.Fighting, director.State);

            screens.HandleKey(PauseView.ReturnToTitleIndex);
            screens.HandleBack(); // Esc also backs out of the question
            Assert.IsFalse(view.Confirming);
            Assert.AreSame(view, screens.Current);
        }

        [Test]
        public void ReturnToTitle_Yes_DealsAFreshRun_UnderTheTitle_WithoutAGuestBookMark()
        {
            var abandoned = director.Run;
            OpenPause();
            screens.HandleKey(PauseView.ReturnToTitleIndex);
            screens.HandleKey(PauseView.ConfirmYesIndex);

            Assert.IsInstanceOf<TitleView>(screens.Current);
            Assert.AreEqual(RunDirectorState.ChoosingDoor, director.State);
            Assert.AreEqual(1, director.Run.RoomNumber);
            Assert.AreNotSame(abandoned, director.Run, "a new run was dealt");
            Assert.AreEqual(0, GuestBook.Attempts, "an abandoned run is not a defeat");
            AssertRunning();
        }

        [Test]
        public void Quit_IsClickOnly()
        {
            OpenPause();
            for (int i = 3; i < 9; i++) if (i != PauseView.ReturnToTitleIndex) screens.HandleKey(i);
            Assert.AreEqual(0, quits);

            Button quit = null;
            foreach (var button in screens.Canvas.GetComponentsInChildren<Button>(true))
                if (button.name == "Quit" && button.transform.parent.name == "Menu") quit = button;
            Assert.IsNotNull(quit, "PauseView has no Quit button.");
            quit.onClick.Invoke();
            Assert.AreEqual(1, quits);
        }
    }
}
