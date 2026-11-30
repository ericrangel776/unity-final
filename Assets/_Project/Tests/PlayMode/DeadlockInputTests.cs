using System.Collections;
using DeckArpg.Core;
using DeckArpg.Gameplay;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;

namespace DeckArpg.Tests.PlayMode
{
    /// <summary>
    /// The Deadlock answered through real input: the run scene's player, its PlayerCombatInput and the project's
    /// Input System bindings, pressed on virtual devices. (DeadlockTests call SubmitPlayer directly.)
    /// </summary>
    public class DeadlockInputTests : RunSceneTest
    {
        private Keyboard keyboard;
        private Mouse mouse;
        private InputSettings.BackgroundBehavior savedBackground;
        private InputSettings.EditorInputBehaviorInPlayMode savedEditorInput;
        private DeadlockController deadlock;
        private CombatActionController playerCombat;
        private GameObject foe;

        protected override void OnRunLoaded()
        {
            deadlock = DeadlockController.Current;
            Assert.IsNotNull(deadlock, "M3_Run has a DeadlockController.");
            playerCombat = director.Player.GetComponent<CombatActionController>();
            // Batchmode has no focused window, and unfocused input is dropped by default: let the fake devices through.
            savedBackground = InputSystem.settings.backgroundBehavior;
            savedEditorInput = InputSystem.settings.editorInputBehaviorInPlayMode;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            InputSystem.settings.editorInputBehaviorInPlayMode =
                InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            keyboard = InputSystem.AddDevice<Keyboard>();
            mouse = InputSystem.AddDevice<Mouse>();
        }

        [TearDown]
        public void RestoreInput()
        {
            if (keyboard != null) InputSystem.RemoveDevice(keyboard);
            if (mouse != null) InputSystem.RemoveDevice(mouse);
            keyboard = null;
            mouse = null;
            InputSystem.settings.backgroundBehavior = savedBackground;
            InputSystem.settings.editorInputBehaviorInPlayMode = savedEditorInput;
            if (foe != null) Object.Destroy(foe);
        }

        /// <summary>A bare enemy combatant in front of the player; both swing an equal 5 so a Deadlock starts.</summary>
        private IEnumerator StartTie()
        {
            var player = director.Player.transform;
            var forward = Vector3.forward;
            director.Player.GetComponent<PlayerMotor>().SetAimDirection(forward);
            foe = new GameObject("DeadlockInputFoe");
            foe.transform.position = player.position + forward * 2.2f;
            var status = foe.AddComponent<CombatantStatus>();
            status.Team = Team.Enemy;
            var enemy = foe.AddComponent<CombatActionController>();

            enemy.Spawn(new AttackPayload(status.OwnerId, Team.Enemy, 5, false, false, 1, CardShape.Strike,
                Element.Physical), -forward);
            playerCombat.Spawn(new AttackPayload(playerCombat.Status.OwnerId, Team.Player, 5, false, false, 2,
                CardShape.Strike, Element.Physical), forward);
            yield return TestWait.UntilRealtime(() => deadlock.IsActive, 2f);
            Assert.IsTrue(deadlock.IsActive, "an equal-value clash starts the Deadlock");
            deadlock.EnemyRollOverride = null;
        }

        private IEnumerator UntilTarget() =>
            TestWait.UntilRealtime(() => !deadlock.IsActive || deadlock.Elapsed >= deadlock.TargetTime - 0.02f, 2f);

        [UnityTest]
        public IEnumerator PressingOne_AtTheTarget_CommitsSlot1()
        {
            yield return StartTie();
            var slot1 = deadlock.PlayerCycle.Hand[0];
            Assert.IsNotNull(slot1, "the player has a card in slot 1");
            yield return UntilTarget();

            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Digit1));
            yield return null;
            yield return null;
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            yield return null;

            Assert.IsTrue(deadlock.HasPlayerSubmitted, "key 1 reaches the Deadlock");
            Assert.AreNotEqual(DeadlockGrade.Miss, deadlock.PlayerGrade, "pressed at the target");
            if (!slot1.IsZeroBreaker) Assert.AreEqual(slot1.GetEffectiveValue(), deadlock.PlayerCommittedValue);
        }

        [UnityTest]
        public IEnumerator LeftClick_AtTheTarget_Pushes()
        {
            yield return StartTie();
            yield return UntilTarget();

            InputSystem.QueueStateEvent(mouse, new MouseState { buttons = 1 });
            yield return null;
            yield return null;
            InputSystem.QueueStateEvent(mouse, new MouseState());
            yield return null;

            Assert.IsTrue(deadlock.HasPlayerSubmitted, "left click reaches the Deadlock");
            Assert.AreNotEqual(DeadlockGrade.Miss, deadlock.PlayerGrade);
            Assert.AreEqual(0, deadlock.PlayerCommittedValue, "a click pushes on timing alone");
        }
    }
}
