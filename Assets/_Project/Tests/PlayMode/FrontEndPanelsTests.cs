using DeckArpg.Core;
using DeckArpg.Gameplay;
using DeckArpg.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace DeckArpg.Tests.PlayMode
{
    /// <summary>
    /// The title's pages (docs/specs/m5.7-front-end.md): How to Play, Options and Credits open from the title, go back
    /// to it, keep player input blocked, and Options changes the saved settings. Settings go to a memory store and the
    /// window mode to <see cref="DisplayMode.Override"/>, so nothing real is touched.
    /// </summary>
    public class FrontEndPanelsTests : RunSceneTest
    {
        private RunScreens screens;
        private TitleView title;
        private ISettingsStore savedStore;
        private int quits;

        protected override void OnRunLoaded()
        {
            screens = Object.FindAnyObjectByType<RunScreens>();
            savedStore = RetroSettings.Store;
            RetroSettings.Store = new MemorySettingsStore();
            DisplayMode.Override = true;
            quits = 0;
            GameQuit.Override = () => quits++;
            title = TitleView.Open(screens);
        }

        [TearDown]
        public void Restore()
        {
            if (savedStore != null) RetroSettings.Store = savedStore;
            savedStore = null;
            DisplayMode.Override = null;
            GameQuit.Override = null;
        }

        private OptionsView OpenOptions()
        {
            screens.HandleKey(TitleView.OptionsIndex);
            var options = screens.Current as OptionsView;
            Assert.IsNotNull(options, "Key 3 on the title should open Options.");
            return options;
        }

        // ---- title and pages ----

        [Test]
        public void Open_ShowsTheTitle_OverTheRun_WithInputBlocked()
        {
            Assert.IsTrue(title.IsOpen);
            Assert.AreEqual(RunDirectorState.ChoosingDoor, director.State);
            Assert.IsTrue(director.Player.InputBlocked);
        }

        [TestCase(TitleView.HowToPlayIndex, typeof(HowToPlayView))]
        [TestCase(TitleView.OptionsIndex, typeof(OptionsView))]
        [TestCase(TitleView.CreditsIndex, typeof(CreditsView))]
        public void TitleKey_OpensItsPage_AndEscReturnsToTheTitle(int key, System.Type page)
        {
            screens.HandleKey(key);
            Assert.IsInstanceOf(page, screens.Current);
            Assert.IsTrue(director.Player.InputBlocked);
            Assert.AreSame(title, ((FrontEndPanel)screens.Current).ReturnTo);

            screens.HandleBack();
            Assert.IsTrue(title.IsOpen);
            Assert.IsTrue(director.Player.InputBlocked);
            Assert.AreEqual(0, quits, "Esc on a page goes back; it must not reach the title's Esc = Quit.");
        }

        [Test]
        public void Enter_OnAPage_AlsoReturnsToTheTitle()
        {
            screens.HandleKey(TitleView.CreditsIndex);
            screens.HandleConfirm();
            Assert.IsTrue(title.IsOpen);
        }

        [Test]
        public void BackButton_ReturnsToTheTitle()
        {
            screens.HandleKey(TitleView.HowToPlayIndex);
            Button back = null;
            foreach (var button in screens.Canvas.GetComponentsInChildren<Button>())
                if (button.name == "Back" && button.transform.parent.name == nameof(HowToPlayView)) back = button;
            Assert.IsNotNull(back, "HowToPlayView has no Back button.");
            back.onClick.Invoke();
            Assert.IsTrue(title.IsOpen);
        }

        [Test]
        public void Page_ClosesWhenTheRunLeavesTheTitle()
        {
            screens.HandleKey(TitleView.OptionsIndex);
            director.ChooseDoor(0);
            Assert.IsNull(screens.Current);
        }

        [Test]
        public void HowToPlay_ShowsTheRules_AndTheControls()
        {
            screens.HandleKey(TitleView.HowToPlayIndex);
            var page = (HowToPlayView)screens.Current;
            foreach (var rule in FrontEndText.Rules) StringAssert.Contains(rule, page.RulesText);
            StringAssert.Contains("Dash (i-frames)", page.ControlsText);
            StringAssert.Contains("DEADLOCK", page.ControlsText);
        }

        [Test]
        public void Credits_ShowTheThirdPartyCredit_AndHideABlankMadeBy()
        {
            screens.HandleKey(TitleView.CreditsIndex);
            var page = (CreditsView)screens.Current;
            Assert.AreEqual(FrontEndText.CreditsText, page.CreditsText);
            Assert.AreEqual(!string.IsNullOrWhiteSpace(FrontEndText.MadeBy), page.MadeByShown);
        }

        /// <summary>
        /// CC BY 4.0 for Nico's base model (ArtSource/README.md, Credits): the title and author, the source, the licence
        /// with its link, and a note that it was changed, one keypress from the title at every boot (moved here from the
        /// title screen by M5.7, with the same checks).
        /// </summary>
        [Test]
        public void Credits_NameTheBaseModel_ItsSource_TheLicence_AndTheChanges()
        {
            screens.HandleKey(TitleView.CreditsIndex);
            string credits = ((CreditsView)screens.Current).CreditsText;
            StringAssert.Contains("\"Anime male character - PSX style\"", credits);
            StringAssert.Contains("by Wandergeist", credits);
            StringAssert.Contains("sketchfab.com/3d-models/anime-male-character-psx-style-2481e2e3fb094b4183bdd87fd00a9cba",
                credits);
            StringAssert.Contains("CC BY 4.0", credits);
            StringAssert.Contains("creativecommons.org/licenses/by/4.0", credits);
            StringAssert.Contains("modified", credits);
        }

        /// <summary>The M5.6 combat effects' sprite pack (CC0; ArtSource/README.md, Credits): title, author, source.</summary>
        [Test]
        public void Credits_NameTheFxSpritePack_ItsAuthor_AndItsSource()
        {
            screens.HandleKey(TitleView.CreditsIndex);
            string credits = ((CreditsView)screens.Current).CreditsText;
            StringAssert.Contains("\"PVFX Foundry\" by Pixel VFX Studio", credits);
            StringAssert.Contains("nerijs.itch.io/pvfx-foundry", credits);
        }

        /// <summary>Belfry's base model (CC0, so no credit is owed; ArtSource/README.md gives it anyway): title, author, source.</summary>
        [Test]
        public void Credits_NameBelfrysBaseModel_ItsAuthor_AndItsSource()
        {
            screens.HandleKey(TitleView.CreditsIndex);
            string credits = ((CreditsView)screens.Current).CreditsText;
            StringAssert.Contains("Belfry's model is based on \"Bell Tower\" by Quaternius", credits);
            StringAssert.Contains("CC0", credits);
            StringAssert.Contains("poly.pizza/m/ux44tbeQvj", credits);
        }

        /// <summary>The M5.5 environment kits (CC0; ArtSource/README.md, Credits): author, the kits, source.</summary>
        [Test]
        public void Credits_NameTheEnvironmentKits_TheirAuthor_AndTheirSource()
        {
            screens.HandleKey(TitleView.CreditsIndex);
            string credits = ((CreditsView)screens.Current).CreditsText;
            StringAssert.Contains("by Kenney (CC0, public domain)", credits);
            foreach (var kit in new[] { "Retro Urban Kit", "Retro Textures Liminal", "Furniture Kit", "Mini Arcade", "Retro Fantasy Kit" })
                StringAssert.Contains(kit, credits);
            StringAssert.Contains("kenney.nl", credits);
        }

        // ---- options ----

        [Test]
        public void Options_RetroKey_TogglesAndSaves()
        {
            var options = OpenOptions();
            Assert.AreEqual("On", options.ValueOf(OptionsView.RetroRow));
            screens.HandleKey(OptionsView.RetroRow);
            Assert.IsFalse(RetroSettings.Enabled);
            Assert.AreEqual(0, RetroSettings.Store.GetInt(RetroSettings.EnabledKey, -1));
            Assert.AreEqual("Off", options.ValueOf(OptionsView.RetroRow));
        }

        [Test]
        public void Options_ResolutionKey_StepsThroughThePresets_Wrapping()
        {
            OpenOptions();
            Assert.AreEqual(240, RetroSettings.Lines);
            screens.HandleKey(OptionsView.LinesRow);
            Assert.AreEqual(270, RetroSettings.Lines);
            screens.HandleKey(OptionsView.LinesRow);
            Assert.AreEqual(192, RetroSettings.Lines);
        }

        [Test]
        public void Options_ResolutionAndDither_AreLockedWhileRetroIsOff()
        {
            var options = OpenOptions();
            RetroSettings.Enabled = false;
            options.Refresh();
            Assert.IsFalse(options.RowEnabled(OptionsView.LinesRow));
            Assert.IsFalse(options.RowEnabled(OptionsView.DitherRow));

            screens.HandleKey(OptionsView.LinesRow);
            screens.HandleKey(OptionsView.DitherRow);
            options.Step(OptionsView.LinesRow, +1);
            Assert.AreEqual(240, RetroSettings.Lines);
            Assert.IsTrue(RetroSettings.Dither);
        }

        [Test]
        public void Options_VolumeKey_Wraps_ButTheArrowsStopAtTheEnds()
        {
            var options = OpenOptions();
            Assert.AreEqual(10, SoundSettings.MasterVolume);
            options.Step(OptionsView.VolumeRow, +1);
            Assert.AreEqual(10, SoundSettings.MasterVolume, "> stops at the top");
            screens.HandleKey(OptionsView.VolumeRow);
            Assert.AreEqual(0, SoundSettings.MasterVolume, "the key wraps 10 -> 0");
            options.Step(OptionsView.VolumeRow, -1);
            Assert.AreEqual(0, SoundSettings.MasterVolume, "< stops at the bottom");
            options.Step(OptionsView.VolumeRow, +1);
            Assert.AreEqual(1, SoundSettings.MasterVolume);
            Assert.AreEqual("1 / 10", options.ValueOf(OptionsView.VolumeRow));
        }

        [Test]
        public void Options_WindowKey_TogglesFullscreen()
        {
            var options = OpenOptions();
            Assert.AreEqual("Fullscreen", options.ValueOf(OptionsView.WindowRow));
            screens.HandleKey(OptionsView.WindowRow);
            Assert.IsFalse(DisplayMode.Fullscreen);
            Assert.AreEqual("Windowed", options.ValueOf(OptionsView.WindowRow));
        }

        [Test]
        public void Options_Reset_RestoresRetroAndVolume_ButNotTheWindow()
        {
            OpenOptions();
            RetroSettings.Enabled = false;
            RetroSettings.Lines = 192;
            RetroSettings.Dither = false;
            SoundSettings.MasterVolume = 3;
            DisplayMode.Fullscreen = false;

            screens.HandleKey(OptionsView.ResetRow);

            Assert.IsTrue(RetroSettings.Enabled);
            Assert.AreEqual(RetroSettings.DefaultLines, RetroSettings.Lines);
            Assert.IsTrue(RetroSettings.Dither);
            Assert.AreEqual(SoundSettings.DefaultVolume, SoundSettings.MasterVolume);
            Assert.IsFalse(DisplayMode.Fullscreen);
        }

        [Test]
        public void Options_Volume_ReachesTheListener_InTheRunScene()
        {
            Assert.IsNotNull(AudioService.Current, "M3_Run should have an AudioService.");
            OpenOptions();
            screens.HandleKey(OptionsView.VolumeRow); // 10 -> 0
            Assert.AreEqual(0f, AudioListener.volume, 1e-6f);
            SoundSettings.MasterVolume = SoundSettings.DefaultVolume;
            Assert.AreEqual(1f, AudioListener.volume, 1e-6f);
        }

        [TestCase(5, 1, false, 6)]
        [TestCase(10, 1, false, 10)]
        [TestCase(0, -1, false, 0)]
        [TestCase(10, 1, true, 0)]
        [TestCase(0, -1, true, 10)]
        public void StepVolume_ClampsOrWraps(int volume, int direction, bool wrap, int expected) =>
            Assert.AreEqual(expected, OptionsView.StepVolume(volume, direction, wrap));
    }
}
