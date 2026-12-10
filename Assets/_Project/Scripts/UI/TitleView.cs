using DeckArpg.Gameplay;
using UnityEngine;

namespace DeckArpg.UI
{
    /// <summary>
    /// The title screen (docs/specs/m5.7-front-end.md): 1 Start (also Enter), 2 How to Play, 3 Options, 4 Credits,
    /// 5 Quit (also Esc). The run is already dealt behind it, and <see cref="RunScreens"/> blocks player input while it
    /// shows. It opens once per app session when the run scene loads (<see cref="OpenOnBoot"/>), except in batchmode, so
    /// scene tests still start straight in the run; <see cref="Open"/> shows it again (Return to title).
    /// </summary>
    public sealed class TitleView : RunScreen
    {
        public const string GameTitle = FrontEndText.GameTitle;
        public const int StartIndex = 0, HowToPlayIndex = 1, OptionsIndex = 2, CreditsIndex = 3, QuitIndex = 4;

        private static bool shownThisSession;

        private bool openPending;

        protected override void Build(RectTransform root)
        {
            var centre = new Vector2(0.5f, 0.5f);
            RunWidgets.Label(root, "Title", centre, centre, new Vector2(0f, 300f), new Vector2(1400f, 120f), 96,
                TextAnchor.MiddleCenter, RunWidgets.Gold).text = GameTitle;
            RunWidgets.Label(root, "Hook", centre, centre, new Vector2(0f, 200f), new Vector2(1300f, 50f), 30,
                TextAnchor.MiddleCenter, Color.white, wrap: true).text = FrontEndText.TitleHook;
            RunWidgets.Label(root, "Version", centre, centre, new Vector2(0f, 150f), new Vector2(1300f, 40f), 22,
                TextAnchor.MiddleCenter, RunWidgets.Muted).text = "Early build (v" + Application.version + "): art in progress.";

            string[] labels = { "1  Start", "2  How to Play", "3  Options", "4  Credits", "5  Quit" };
            string[] names = { "Start", "HowToPlay", "Options", "Credits", "Quit" };
            for (int i = 0; i < labels.Length; i++)
            {
                int index = i;
                RunWidgets.TextButton(root, names[i], centre, centre, new Vector2(-720f + i * 360f, -200f),
                    new Vector2(330f, 70f), labels[i], () => Select(index), out _);
            }
            RunWidgets.Hint(root).text = "Enter: start   ·   Esc: quit";
        }

        // Editor Play with domain reload off keeps statics between plays; reset so each Play shows the title.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetSession() => shownThisSession = false;

        /// <summary>Adds the title to the run scene's screens on load (player builds and Editor Play, not batchmode).</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void OpenOnBoot()
        {
            if (shownThisSession || Application.isBatchMode) return;
            var screens = FindAnyObjectByType<RunScreens>();
            if (screens == null) return;
            shownThisSession = true;
            screens.Get<TitleView>().openPending = true; // shown in Update, after every Start ran (the director deals the run in Start)
        }

        /// <summary>Shows the title over the current run (Return to title deals a fresh run first).</summary>
        public static TitleView Open(RunScreens screens)
        {
            var view = screens.Get<TitleView>();
            view.openPending = false;
            screens.Show(view);
            return view;
        }

        private void Update()
        {
            if (!openPending) return;
            openPending = false;
            if (Director != null && ValidIn(Director.State)) Screens.Show(this);
        }

        public override bool ValidIn(RunDirectorState state) => state == RunDirectorState.ChoosingDoor;

        public override void Refresh() { }

        public override void Select(int index)
        {
            switch (index)
            {
                case StartIndex: Confirm(); break;
                case HowToPlayIndex: FrontEndPanel.Open<HowToPlayView>(Screens, this); break;
                case OptionsIndex: FrontEndPanel.Open<OptionsView>(Screens, this); break;
                case CreditsIndex: FrontEndPanel.Open<CreditsView>(Screens, this); break;
                case QuitIndex: GameQuit.Quit(); break;
            }
        }

        /// <summary>Start: the story intro replaces the title; closing it puts the player in the first room.</summary>
        public override void Confirm()
        {
            if (IsOpen) IntroView.Open(Screens);
        }

        public override void Back() => GameQuit.Quit();
    }
}
