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
    /// The story intro after Start (docs/specs/m5.7-front-end.md): it shows the approved lines, any of its keys or a
    /// click closes it into the first room, and the closing key never reaches the player.
    /// </summary>
    public class IntroViewTests : RunSceneTest
    {
        private RunScreens screens;
        private IntroView intro;
        private Keyboard keyboard;
        private InputSettings.BackgroundBehavior savedBackground;
        private InputSettings.EditorInputBehaviorInPlayMode savedEditorInput;

        protected override void OnRunLoaded()
        {
            screens = Object.FindAnyObjectByType<RunScreens>();
            TitleView.Open(screens);
            screens.HandleKey(TitleView.StartIndex);
            intro = screens.Current as IntroView;
            Assert.IsNotNull(intro, "Start should open the intro.");
        }

        [TearDown]
        public void RestoreInput()
        {
            if (keyboard == null) return;
            InputSystem.RemoveDevice(keyboard);
            keyboard = null;
            InputSystem.settings.backgroundBehavior = savedBackground;
            InputSystem.settings.editorInputBehaviorInPlayMode = savedEditorInput;
        }

        /// <summary>A fake keyboard that batchmode lets through (it has no focused window).</summary>
        private void AddKeyboard()
        {
            savedBackground = InputSystem.settings.backgroundBehavior;
            savedEditorInput = InputSystem.settings.editorInputBehaviorInPlayMode;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            InputSystem.settings.editorInputBehaviorInPlayMode =
                InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            keyboard = InputSystem.AddDevice<Keyboard>();
        }

        [Test]
        public void Intro_ShowsTheApprovedLines_OverTheFirstDoor()
        {
            Assert.AreEqual(FrontEndText.Lines(FrontEndText.IntroLines), intro.LinesText);
            Assert.AreEqual(RunDirectorState.ChoosingDoor, director.State);
            Assert.IsTrue(director.Player.InputBlocked);
            Assert.IsTrue(screens.CombatHudHidden);
        }

        [UnityTest]
        public IEnumerator Enter_ClosesTheIntro_AndReleasesInputAfterTheFrame()
        {
            screens.HandleConfirm();
            Assert.IsFalse(intro.IsOpen);
            Assert.IsNull(screens.Current);
            Assert.IsTrue(director.Player.InputBlocked, "Released only in LateUpdate, so the key isn't read in play.");
            yield return null;
            yield return null;
            Assert.IsFalse(director.Player.InputBlocked);
            Assert.IsFalse(screens.CombatHudHidden);
            Assert.AreEqual(RunDirectorState.ChoosingDoor, director.State, "the player walks to the first door");
        }

        [Test]
        public void Esc_ClosesTheIntro()
        {
            screens.HandleBack();
            Assert.IsFalse(intro.IsOpen);
        }

        [TestCase(0)]
        [TestCase(2)]
        [TestCase(8)]
        public void AnyNumberKey_ClosesTheIntro(int key)
        {
            screens.HandleKey(key);
            Assert.IsFalse(intro.IsOpen);
        }

        [Test]
        public void ClickAnywhere_ClosesTheIntro()
        {
            Button catcher = null;
            foreach (var button in screens.Canvas.GetComponentsInChildren<Button>())
                if (button.name == "ClickToContinue" && button.transform.parent.name == nameof(IntroView)) catcher = button;
            Assert.IsNotNull(catcher, "IntroView has no full-screen click target.");
            Assert.IsTrue(catcher.GetComponent<Image>().raycastTarget);
            catcher.onClick.Invoke();
            Assert.IsFalse(intro.IsOpen);
        }

        [UnityTest]
        public IEnumerator Space_ClosesTheIntro_WithoutDashing()
        {
            AddKeyboard();
            var motor = director.Player.GetComponent<PlayerMotor>();
            yield return null; // past the frame the intro opened on
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Space));
            yield return null;
            Assert.IsFalse(intro.IsOpen, "Space closes the intro.");
            Assert.IsFalse(motor.IsDashing, "the Space that closed the intro must not dash");
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            yield return null;
            yield return null;
            Assert.IsFalse(director.Player.InputBlocked);
            Assert.IsFalse(motor.IsDashing);

            // Control: in play, the same fake Space does dash, so the checks above aren't vacuous.
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Space));
            yield return null;
            Assert.IsTrue(motor.IsDashing, "Space dashes once the intro is gone");
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
        }

        [UnityTest]
        public IEnumerator AnyOtherKey_ClosesTheIntro_AsTheHintSays()
        {
            AddKeyboard();
            yield return null; // past the frame the intro opened on
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.W));
            yield return null;
            Assert.IsFalse(intro.IsOpen, "W isn't a menu key, but \"press any key\" means it closes the intro");
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
        }

        [Test]
        public void Intro_ClosesWhenTheRunLeavesTheDoorChoice()
        {
            director.ChooseDoor(0);
            Assert.IsFalse(intro.IsOpen);
        }

        [UnityTest]
        public IEnumerator NewRun_FromAnEnding_SkipsTheIntro()
        {
            screens.HandleConfirm();
            director.ChooseDoor(0);
            var lethal = new AttackPayload(12345, Team.Enemy, 999, false, true, Time.frameCount, CardShape.Strike,
                Element.Physical);
            director.Player.GetComponent<CombatantStatus>().TakeHit(lethal);
            yield return null;
            Assert.IsInstanceOf<RunEndView>(screens.Current);

            screens.HandleConfirm(); // New run
            Assert.AreEqual(RunDirectorState.ChoosingDoor, director.State);
            Assert.IsNull(screens.Current, "a New run goes straight back into play");
        }
    }
}
