using DeckArpg.Gameplay;
using UnityEngine;

namespace DeckArpg.UI
{
    /// <summary>
    /// The pause menu (docs/specs/m5.7-front-end.md). Esc opens it when no screen is open, the run isn't over and no
    /// Deadlock is running (<see cref="CanOpen"/>; the Deadlock counts on real time and would run on behind the menu).
    /// 1 Resume (also Esc/Enter), 2 How to Play, 3 Options, 4 Return to title (asks first), Quit (click only).
    /// M5.9: the items are a PAUSE command deck (W/S move, Enter picks; it opens on Resume), and the question is a
    /// small felt panel with a Yes/No deck that opens on No, so a stray Enter can't abandon the run.
    /// </summary>
    /// <remarks>
    /// Time and sound stop through one owner: <see cref="Pause"/> saves <see cref="HitStop.BaseTimeScale"/> and sets it
    /// to 0 with <see cref="HitStop.SetBaseTimeScale"/>, and <see cref="Unpause"/> puts the saved value back, so a debug
    /// slow-mo survives a pause and a pause that starts during a hit-stop freeze resumes right. The static
    /// <see cref="IsPaused"/> guard means a second pause can't save 0 as the "previous" scale (CLAUDE.md). The pause holds
    /// while this menu or a page it opened is showing; any other way out (a state change, the scene unloading) unpauses
    /// in <see cref="Update"/> or <see cref="OnDisable"/>. The debug menu's own Pause also goes through
    /// <c>SetBaseTimeScale</c>: closing this menu restores the scale it saved, which is fine for a dev-only tool.
    /// </remarks>
    public sealed class PauseView : RunScreen
    {
        public const int ResumeIndex = 0, HowToPlayIndex = 1, OptionsIndex = 2, ReturnToTitleIndex = 3;
        public const int ConfirmYesIndex = 0, ConfirmNoIndex = 1;

        private static float savedTimeScale = 1f;

        /// <summary>True while a pause menu has stopped time.</summary>
        public static bool IsPaused { get; private set; }

        private GameObject menu, confirm;
        private CommandDeck deck, confirmDeck;

        /// <summary>The PAUSE command deck (Quit is on it, click only).</summary>
        public CommandDeck Deck => deck;
        /// <summary>The abandon-run question's two slips (Yes, No); it opens on No.</summary>
        public CommandDeck ConfirmDeck => confirmDeck;

        /// <summary>True while the "Abandon this run?" question is up.</summary>
        public bool Confirming => confirm != null && confirm.activeSelf;

        // Statics survive Editor plays when domain reload is off.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            IsPaused = false;
            savedTimeScale = 1f;
        }

        /// <summary>Whether Esc may pause now: a run is going, it isn't over, and no Deadlock is running.</summary>
        public static bool CanOpen(RunDirector director)
        {
            if (director == null || director.Run == null) return false;
            if (director.State == RunDirectorState.Victory || director.State == RunDirectorState.Defeat) return false;
            var deadlock = DeadlockController.Current;
            return deadlock == null || !deadlock.IsActive;
        }

        /// <summary>Stops time and sound, then shows the menu.</summary>
        public static PauseView Open(RunScreens screens)
        {
            var view = screens.Get<PauseView>();
            view.SetConfirming(false);
            Pause();
            screens.Show(view);
            return view;
        }

        protected override void Build(RectTransform root)
        {
            var centre = new Vector2(0.5f, 0.5f);
            menu = UiFactory.CreateRect(root, "Menu", centre, centre, Vector2.zero, Vector2.zero).gameObject;
            RunScreens.Stretch((RectTransform)menu.transform);
            deck = new CommandDeck(menu.transform, "PauseDeck", "Pause", centre, new Vector2(-870f, 300f), 720f);
            string[] labels = { "Resume", "How to Play", "Options", "Return to title" };
            string[] names = { "Resume", "HowToPlay", "Options", "ReturnToTitle" };
            for (int i = 0; i < labels.Length; i++)
            {
                int index = i;
                deck.Add(names[i], (i + 1).ToString(), labels[i], () => Select(index));
            }
            // Click only, so a player mashing number or arrow keys can't quit by accident.
            deck.Add("Quit", null, "Quit game", GameQuit.Quit, keyboard: false);
            RunWidgets.Hint(menu.transform).text = "W/S: move   ·   Enter: select   ·   Esc: resume   ·   click Quit to exit";

            confirm = UiFactory.CreateRect(root, "Confirm", centre, centre, Vector2.zero, Vector2.zero).gameObject;
            RunScreens.Stretch((RectTransform)confirm.transform);
            var skin = UiSkin.Active;
            UiFactory.CreateFrame(confirm.transform, "Panel", centre, centre, new Vector2(0f, 12f), new Vector2(1260f, 480f),
                skin != null ? skin.PanelFelt : null, skin != null ? Color.white : UiPalette.Felt);
            var question = RunWidgets.Label(confirm.transform, "Question", centre, centre, new Vector2(0f, 168f),
                new Vector2(1170f, 60f), UiType.Body, TextAnchor.MiddleCenter, UiPalette.Ivory);
            UiFactory.UseBody(question, UiType.Body); // the display caps are too wide for the whole question
            question.text = "Abandon this run and return to the title?";
            var note = RunWidgets.Label(confirm.transform, "Note", centre, centre, new Vector2(0f, 108f),
                new Vector2(1170f, 54f), UiType.Body, TextAnchor.MiddleCenter, RunWidgets.Muted);
            UiFactory.UseBody(note, UiType.Body);
            note.text = "The run is lost. The guest book doesn't count it.";
            confirmDeck = new CommandDeck(confirm.transform, "ConfirmDeck", "Abandon?", centre, new Vector2(-450f, 63f), 900f);
            confirmDeck.Add("Yes", "1", "Yes, abandon", () => Select(ConfirmYesIndex));
            confirmDeck.Add("No", "2", "No, keep playing", () => Select(ConfirmNoIndex));
            RunWidgets.Hint(confirm.transform).text = "W/S: move   ·   Enter: select   ·   Esc: back to the pause menu";
            confirm.SetActive(false);
        }

        public override void Opened() => deck.SelectFirst();
        public override System.Collections.Generic.IReadOnlyList<RectTransform> DealInItems() => deck.SlipRects();

        public override void Navigate(int delta)
        {
            if (Confirming) confirmDeck.Navigate(delta);
            else deck.Navigate(delta);
        }

        public override bool ValidIn(RunDirectorState state) =>
            state != RunDirectorState.Victory && state != RunDirectorState.Defeat;

        public override void Refresh() { }

        public override void Select(int index)
        {
            if (Confirming)
            {
                if (index == ConfirmYesIndex) ReturnToTitle();
                else if (index == ConfirmNoIndex) SetConfirming(false);
                return;
            }
            switch (index)
            {
                case ResumeIndex: Resume(); break;
                case HowToPlayIndex: FrontEndPanel.Open<HowToPlayView>(Screens, this); break;
                case OptionsIndex: FrontEndPanel.Open<OptionsView>(Screens, this); break;
                case ReturnToTitleIndex: SetConfirming(true); break;
            }
        }

        /// <summary>Enter or Space: the selected slip (Resume when the menu opens, No when the question does).</summary>
        public override void Confirm()
        {
            if (Confirming) confirmDeck.Activate();
            else deck.Activate();
        }

        public override void Back()
        {
            if (Confirming) SetConfirming(false);
            else Resume();
        }

        public void Resume()
        {
            if (!IsOpen) return;
            Unpause();
            Screens.Hide();
        }

        /// <summary>Abandons the run: time back on, a fresh run dealt, and the title over it. No guest-book mark.</summary>
        private void ReturnToTitle()
        {
            SetConfirming(false);
            Unpause();
            Screens.Hide();
            if (Director != null) Director.RestartRun();
            TitleView.Open(Screens);
        }

        private void SetConfirming(bool on)
        {
            if (menu == null) return; // not built yet
            confirm.SetActive(on);
            menu.SetActive(!on);
            if (on) confirmDeck.Select(ConfirmNoIndex);
            else deck.SelectFirst();
            if (IsOpen) DealIn((on ? confirmDeck : deck).SlipRects());
        }

        private void Update()
        {
            // The pause belongs to this menu and the pages it opened; anything else showing (or nothing) ends it.
            if (!IsPaused || Screens == null) return;
            var current = Screens.Current;
            if (current == this) return;
            if (current is FrontEndPanel panel && panel.ReturnTo == this) return;
            Unpause();
        }

        private void OnDisable() => Unpause();

        private static void Pause()
        {
            if (IsPaused) return;
            savedTimeScale = HitStop.BaseTimeScale;
            HitStop.SetBaseTimeScale(0f);
            AudioListener.pause = true;
            IsPaused = true;
        }

        private static void Unpause()
        {
            if (!IsPaused) return;
            IsPaused = false;
            HitStop.SetBaseTimeScale(savedTimeScale);
            AudioListener.pause = false;
        }
    }
}
