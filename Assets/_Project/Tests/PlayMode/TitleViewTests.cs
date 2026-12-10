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
    /// <summary>The title screen (docs/specs/m5.7-front-end.md) and the run summary's Quit button.</summary>
    public class TitleViewTests : RunSceneTest
    {
        private RunScreens screens;
        private TitleView title;
        private int quits;

        protected override void OnRunLoaded()
        {
            screens = Object.FindAnyObjectByType<RunScreens>();
            Assert.IsNull(Object.FindAnyObjectByType<TitleView>(), "The title must not open itself in batchmode.");
            quits = 0;
            GameQuit.Override = () => quits++;
            title = screens.gameObject.AddComponent<TitleView>();
            screens.Show(title);
        }

        [TearDown]
        public void ClearQuitOverride() => GameQuit.Override = null;

        [Test]
        public void Title_BlocksInput_OverTheFirstDoor()
        {
            Assert.IsTrue(title.IsOpen);
            Assert.AreEqual(RunDirectorState.ChoosingDoor, director.State);
            Assert.IsTrue(director.Player.InputBlocked);
            Assert.IsTrue(screens.CombatHudHidden);
        }

        [UnityTest]
        public IEnumerator Start_ShowsTheIntro_WithInputStillBlocked()
        {
            screens.HandleKey(TitleView.StartIndex);
            Assert.IsFalse(title.IsOpen);
            Assert.IsInstanceOf<IntroView>(screens.Current);
            yield return null;
            yield return null;
            Assert.IsTrue(director.Player.InputBlocked, "The intro holds the input until it closes.");
            Assert.AreEqual(RunDirectorState.ChoosingDoor, director.State);
        }

        [Test]
        public void Enter_Starts()
        {
            screens.HandleConfirm();
            Assert.IsFalse(title.IsOpen);
            Assert.IsInstanceOf<IntroView>(screens.Current);
            Assert.AreEqual(0, quits);
        }

        [Test]
        public void Title_HasItsFiveButtons_InOrder()
        {
            string[] expected = { "Start", "HowToPlay", "Options", "Credits", "Quit" };
            foreach (var name in expected)
            {
                Button found = null;
                foreach (var button in screens.Canvas.GetComponentsInChildren<Button>())
                    if (button.name == name && button.transform.parent.name == nameof(TitleView)) found = button;
                Assert.IsNotNull(found, $"TitleView has no {name} button.");
            }
        }

        [Test]
        public void Quit_KeyAndEsc_Quit()
        {
            screens.HandleKey(TitleView.QuitIndex);
            Assert.AreEqual(1, quits);
            screens.HandleBack();
            Assert.AreEqual(2, quits);
        }

        [Test]
        public void Title_ClosesWhenTheRunLeavesTheDoorChoice()
        {
            director.ChooseDoor(0);
            Assert.IsFalse(title.IsOpen);
        }

        [Test]
        public void RunEnd_QuitButton_Quits_AndKeysDoNot()
        {
            screens.Hide();
            director.ChooseDoor(0);
            var lethal = new AttackPayload(12345, Team.Enemy, 999, false, true, Time.frameCount, CardShape.Strike, Element.Physical);
            director.Player.GetComponent<CombatantStatus>().TakeHit(lethal);
            var end = Object.FindAnyObjectByType<RunEndView>();
            Assert.IsTrue(end.IsOpen);

            for (int i = 0; i < 3; i++) screens.HandleKey(i); // card keys mashed at death
            Assert.AreEqual(0, quits);
            Assert.IsTrue(end.IsOpen);

            Button quit = null;
            foreach (var button in screens.Canvas.GetComponentsInChildren<Button>())
                if (button.name == "Quit" && button.transform.parent.name == nameof(RunEndView)) quit = button;
            Assert.IsNotNull(quit, "RunEndView has no Quit button.");
            quit.onClick.Invoke();
            Assert.AreEqual(1, quits);
        }
    }
}
