using DeckArpg.Gameplay;
using UnityEngine;

namespace DeckArpg.UI
{
    /// <summary>
    /// The pause menu (docs/specs/m5.7-front-end.md). Esc opens it when no screen is open, the run isn't over and no
    /// Deadlock is running (<see cref="CanOpen"/>; the Deadlock counts on real time and would run on behind the menu).
    /// 1 Resume (also Esc/Enter), 2 How to Play, 3 Options, 4 Return to title (asks first), Quit (click only).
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
            RunWidgets.Header(menu.transform, "Header").text = "Paused";
            string[] labels = { "1  Resume", "2  How to Play", "3  Options", "4  Return to title" };
            string[] names = { "Resume", "HowToPlay", "Options", "ReturnToTitle" };
            for (int i = 0; i < labels.Length; i++)
            {
                int index = i;
                RunWidgets.TextButton(menu.transform, names[i], centre, centre, new Vector2(0f, 200f - i * 95f),
                    new Vector2(460f, 75f), labels[i], () => Select(index), out _);
            }
            // Click only, so a player mashing number keys can't quit by accident.
            RunWidgets.TextButton(menu.transform, "Quit", centre, centre, new Vector2(0f, 200f - 4 * 95f - 20f),
                new Vector2(460f, 75f), "Quit game", GameQuit.Quit, out _);
            RunWidgets.Hint(menu.transform).text = "Esc or Enter: resume   ·   click Quit to exit";

            confirm = UiFactory.CreateRect(root, "Confirm", centre, centre, Vector2.zero, Vector2.zero).gameObject;
            RunScreens.Stretch((RectTransform)confirm.transform);
            RunWidgets.Label(confirm.transform, "Question", centre, centre, new Vector2(0f, 120f), new Vector2(1400f, 80f),
                40, TextAnchor.MiddleCenter, Color.white).text = "Abandon this run and return to the title?";
            RunWidgets.Label(confirm.transform, "Note", centre, centre, new Vector2(0f, 55f), new Vector2(1400f, 50f), 26,
                TextAnchor.MiddleCenter, RunWidgets.Muted).text = "The run is lost. The guest book doesn't count it.";
            RunWidgets.TextButton(confirm.transform, "Yes", centre, centre, new Vector2(-200f, -60f), new Vector2(340f, 75f),
                "1  Yes, abandon", () => Select(ConfirmYesIndex), out _);
            RunWidgets.TextButton(confirm.transform, "No", centre, centre, new Vector2(200f, -60f), new Vector2(340f, 75f),
                "2  No, keep playing", () => Select(ConfirmNoIndex), out _);
            RunWidgets.Hint(confirm.transform).text = "Esc: back to the pause menu";
            confirm.SetActive(false);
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

        public override void Confirm()
        {
            if (!Confirming) Resume();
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
