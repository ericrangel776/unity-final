using DeckArpg.Core;
using DeckArpg.Gameplay;
using DeckArpg.UI;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace DeckArpg.Tests.PlayMode
{
    /// <summary>
    /// The M5.9 command deck (docs/specs/m5.9-ui-brand.md, The command deck): W/S move with wrap and skip disabled or
    /// click-only slips, Enter activates the selection, every deck opens on its first slip, A/D adjust Options and turn
    /// pages, and the intro's lines appear one by one.
    /// </summary>
    public class CommandDeckTests : RunSceneTest
    {
        private RunScreens screens;
        private ISettingsStore savedStore;
        private bool savedMotion;
        private int quits;

        protected override void OnRunLoaded()
        {
            screens = Object.FindAnyObjectByType<RunScreens>();
            savedStore = RetroSettings.Store;
            RetroSettings.Store = new MemorySettingsStore();
            DisplayMode.Override = true;
            savedMotion = UiMotion.Enabled;
            quits = 0;
            GameQuit.Override = () => quits++;
        }

        [TearDown]
        public void Restore()
        {
            var pause = Object.FindAnyObjectByType<PauseView>();
            if (pause != null && pause.IsOpen) pause.Resume();
            HitStop.SetBaseTimeScale(1f);
            AudioListener.pause = false;
            if (savedStore != null) RetroSettings.Store = savedStore;
            savedStore = null;
            DisplayMode.Override = null;
            GameQuit.Override = null;
            UiMotion.Enabled = savedMotion;
        }

        private TitleView OpenTitle() => TitleView.Open(screens);

        private PauseView OpenPause()
        {
            director.DebugEnterRoom(new MapCard(MapCardKind.Vanguard, 1));
            Assert.IsTrue(screens.TryPause(), "Esc in a fight should pause.");
            return (PauseView)screens.Current;
        }

        // ---- the title ----

        [Test]
        public void Title_OpensOnStart_AndEveryButtonIsASlip()
        {
            var title = OpenTitle();
            Assert.AreEqual("TITLE", title.Deck.Title);
            Assert.AreEqual(TitleView.StartIndex, title.Deck.Selected);
            string[] names = { "Start", "HowToPlay", "Options", "Credits", "Quit" };
            Assert.AreEqual(names.Length, title.Deck.Slips.Count);
            for (int i = 0; i < names.Length; i++)
            {
                Assert.AreEqual(names[i], title.Deck.Slips[i].Name);
                Assert.AreEqual((i + 1).ToString(), title.Deck.Slips[i].Key.text, "each slip shows its number key");
            }
        }

        [Test]
        public void Title_DownThenEnter_OpensHowToPlay()
        {
            OpenTitle();
            screens.HandleNavigate(+1);
            screens.HandleConfirm();
            Assert.IsInstanceOf<HowToPlayView>(screens.Current);
        }

        [Test]
        public void Title_UpFromStart_WrapsToQuit()
        {
            var title = OpenTitle();
            screens.HandleNavigate(-1);
            Assert.AreEqual(TitleView.QuitIndex, title.Deck.Selected);
            screens.HandleConfirm();
            Assert.AreEqual(1, quits);
        }

        [Test]
        public void Title_DownFromQuit_WrapsToStart()
        {
            var title = OpenTitle();
            for (int i = 0; i < title.Deck.Slips.Count; i++) screens.HandleNavigate(+1);
            Assert.AreEqual(TitleView.StartIndex, title.Deck.Selected);
        }

        [Test]
        public void Title_ReopensOnStart_AfterAPage()
        {
            var title = OpenTitle();
            screens.HandleNavigate(+1);
            screens.HandleNavigate(+1);
            screens.HandleConfirm(); // Options
            screens.HandleBack();
            Assert.AreSame(title, screens.Current);
            Assert.AreEqual(TitleView.StartIndex, title.Deck.Selected, "Enter must still mean Start");
        }

        [Test]
        public void MovingTheSelection_KeepsThePlayersInputBlocked()
        {
            OpenTitle();
            screens.HandleNavigate(+1);
            screens.HandleAdjust(+1);
            Assert.IsTrue(director.Player.InputBlocked);
        }

        [Test]
        public void TheCursor_SitsBesideTheSelectedSlip_AndTheSlipIsNudged()
        {
            var title = OpenTitle();
            var first = title.Deck.Slips[0].Rect;
            var second = title.Deck.Slips[1].Rect;
            float firstX = first.anchoredPosition.x, secondX = second.anchoredPosition.x;
            screens.HandleNavigate(+1);
            Assert.AreEqual(firstX - CommandDeck.NudgeRef, first.anchoredPosition.x, 1e-3f);
            Assert.AreEqual(secondX + CommandDeck.NudgeRef, second.anchoredPosition.x, 1e-3f);
            Assert.AreEqual(second.anchoredPosition.y - CommandDeck.SlipHeight * 0.5f,
                title.Deck.Cursor.anchoredPosition.y, PixelGrid.RefUnitsPerUiPixel);
        }

        // ---- the pause menu ----

        [Test]
        public void Pause_OpensOnResume_AndEnterResumes()
        {
            var pause = OpenPause();
            Assert.AreEqual(PauseView.ResumeIndex, pause.Deck.Selected);
            screens.HandleConfirm();
            Assert.IsNull(screens.Current);
            Assert.IsFalse(PauseView.IsPaused);
        }

        [Test]
        public void Pause_Keys_SkipTheClickOnlyQuit()
        {
            var pause = OpenPause();
            screens.HandleNavigate(-1);
            Assert.AreEqual(PauseView.ReturnToTitleIndex, pause.Deck.Selected, "up from Resume skips Quit");
            screens.HandleNavigate(+1);
            Assert.AreEqual(PauseView.ResumeIndex, pause.Deck.Selected, "down from Return to title wraps past Quit");
            for (int i = 0; i < 12; i++) screens.HandleNavigate(+1);
            Assert.AreNotEqual("Quit", pause.Deck.Slips[pause.Deck.Selected].Name);
            Assert.AreEqual(0, quits);
        }

        [Test]
        public void Pause_TheQuestion_OpensOnNo_SoEnterKeepsPlaying()
        {
            var pause = OpenPause();
            screens.HandleKey(PauseView.ReturnToTitleIndex);
            Assert.IsTrue(pause.Confirming);
            Assert.AreEqual(PauseView.ConfirmNoIndex, pause.ConfirmDeck.Selected);
            screens.HandleConfirm();
            Assert.IsFalse(pause.Confirming);
            Assert.AreEqual(RunDirectorState.Fighting, director.State);
            Assert.IsTrue(PauseView.IsPaused, "No goes back to the pause menu");
        }

        [Test]
        public void Pause_TheQuestion_UpThenEnter_Abandons()
        {
            var pause = OpenPause();
            screens.HandleKey(PauseView.ReturnToTitleIndex);
            screens.HandleNavigate(-1);
            Assert.AreEqual(PauseView.ConfirmYesIndex, pause.ConfirmDeck.Selected);
            screens.HandleConfirm();
            Assert.IsInstanceOf<TitleView>(screens.Current);
        }

        // ---- options ----

        private OptionsView OpenOptions()
        {
            OpenTitle();
            screens.HandleKey(TitleView.OptionsIndex);
            return (OptionsView)screens.Current;
        }

        [Test]
        public void Options_Down_SkipsTheRowsLockedWhileRetroIsOff()
        {
            var options = OpenOptions();
            RetroSettings.Enabled = false;
            options.Refresh();
            Assert.AreEqual(OptionsView.RetroRow, options.Deck.Selected);
            screens.HandleNavigate(+1);
            Assert.AreEqual(OptionsView.VolumeRow, options.Deck.Selected, "Resolution and Dither are skipped");
        }

        [Test]
        public void Options_LeftRight_StepTheSelectedRow_AndStopAtTheEnds()
        {
            var options = OpenOptions();
            for (int i = 0; i < OptionsView.VolumeRow; i++) screens.HandleNavigate(+1);
            Assert.AreEqual(OptionsView.VolumeRow, options.Deck.Selected);
            Assert.AreEqual(10, SoundSettings.MasterVolume);
            screens.HandleAdjust(+1);
            Assert.AreEqual(10, SoundSettings.MasterVolume, "right stops at the top");
            screens.HandleAdjust(-1);
            Assert.AreEqual(9, SoundSettings.MasterVolume);
            Assert.AreEqual("9 / 10", options.Deck.Slips[OptionsView.VolumeRow].Value.text);
        }

        [Test]
        public void Options_Enter_StepsTheSelectedRow_LikeItsNumberKey()
        {
            var options = OpenOptions();
            Assert.IsTrue(RetroSettings.Enabled);
            screens.HandleConfirm();
            Assert.IsFalse(RetroSettings.Enabled);
            Assert.AreSame(options, screens.Current, "Enter on a row changes it; Esc goes back");
        }

        [Test]
        public void Options_NumberKey_MovesTheSelectionToItsRow()
        {
            var options = OpenOptions();
            screens.HandleKey(OptionsView.WindowRow);
            Assert.AreEqual(OptionsView.WindowRow, options.Deck.Selected);
        }

        [Test]
        public void Options_EnterOnReset_Resets()
        {
            var options = OpenOptions();
            RetroSettings.Enabled = false;
            options.Refresh();
            screens.HandleNavigate(-1);
            Assert.AreEqual(OptionsView.ResetRow, options.Deck.Selected);
            screens.HandleConfirm();
            Assert.IsTrue(RetroSettings.Enabled);
        }

        // ---- pages ----

        [Test]
        public void HowToPlay_LeftRight_TurnThePage_AndReopenOnTheFirst()
        {
            OpenTitle();
            screens.HandleKey(TitleView.HowToPlayIndex);
            var page = (HowToPlayView)screens.Current;
            Assert.AreEqual(2, page.PageCount);
            Assert.AreEqual(HowToPlayView.RulesPage, page.PageIndex);
            screens.HandleAdjust(+1);
            Assert.AreEqual(HowToPlayView.ControlsPage, page.PageIndex);
            screens.HandleAdjust(+1);
            Assert.AreEqual(HowToPlayView.ControlsPage, page.PageIndex, "the last page stays");
            screens.HandleBack();
            screens.HandleKey(TitleView.HowToPlayIndex);
            Assert.AreEqual(HowToPlayView.RulesPage, page.PageIndex);
        }

        [Test]
        public void Credits_EveryLine_IsOnSomePage()
        {
            OpenTitle();
            screens.HandleKey(TitleView.CreditsIndex);
            var credits = (CreditsView)screens.Current;
            Assert.GreaterOrEqual(credits.PageCount, 1);
            var shown = new System.Text.StringBuilder();
            foreach (var text in credits.GetComponentsInChildren<UnityEngine.UI.Text>(true))
                if (text.name == "Credits") shown.Append(text.text).Append("\n\n");
            foreach (var paragraph in FrontEndText.CreditsText.Split(new[] { "\n\n" }, System.StringSplitOptions.None))
                StringAssert.Contains(paragraph, shown.ToString());
        }

        // ---- the intro ----

        [Test]
        public void Intro_ShowsOneLineAtFirst_WithMotionOn()
        {
            UiMotion.Enabled = true;
            OpenTitle();
            screens.HandleKey(TitleView.StartIndex);
            var intro = (IntroView)screens.Current;
            Assert.AreEqual(1, intro.LinesShown);
        }

        [Test]
        public void Intro_ShowsEveryLine_WithMotionOff()
        {
            UiMotion.Enabled = false;
            OpenTitle();
            screens.HandleKey(TitleView.StartIndex);
            var intro = (IntroView)screens.Current;
            Assert.AreEqual(FrontEndText.IntroLines.Length, intro.LinesShown);
        }
    }
}
