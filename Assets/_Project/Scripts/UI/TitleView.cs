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
        private CommandDeck deck;

        /// <summary>The TITLE command deck (docs/specs/m5.9-ui-brand.md): Start, How to Play, Options, Credits, Quit.</summary>
        public CommandDeck Deck => deck;

        public override float DimAlpha => UiPalette.TitleDimAlpha;

        protected override void Build(RectTransform root)
        {
            var centre = new Vector2(0.5f, 0.5f);
            // The wordmark replaces this line in step 4 of the M5.9 spec.
            RunWidgets.Label(root, "Title", centre, centre, new Vector2(0f, 300f), new Vector2(1500f, 120f), UiType.TitleLine,
                TextAnchor.MiddleCenter, RunWidgets.Gold).text = GameTitle;
            RunWidgets.Label(root, "Hook", centre, centre, new Vector2(0f, 201f), new Vector2(1500f, 60f), UiType.Body,
                TextAnchor.MiddleCenter, UiPalette.Ivory, wrap: true).text = FrontEndText.TitleHook;
            var bottomRight = new Vector2(1f, 0f);
            RunWidgets.Label(root, "Version", bottomRight, bottomRight, new Vector2(-45f, 45f), new Vector2(300f, 42f),
                UiType.Caption, TextAnchor.MiddleRight, RunWidgets.Muted).text = "v" + Application.version;

            deck = new CommandDeck(root, "TitleDeck", "Title", centre, new Vector2(-870f, 60f), 690f);
            string[] labels = { "Start", "How to Play", "Options", "Credits", "Quit" };
            string[] names = { "Start", "HowToPlay", "Options", "Credits", "Quit" };
            for (int i = 0; i < labels.Length; i++)
            {
                int index = i;
                deck.Add(names[i], (i + 1).ToString(), labels[i], () => Select(index));
            }
            RunWidgets.Hint(root).text = "W/S: move   ·   Enter: select   ·   1-5: pick   ·   Esc: quit";
        }

        public override void Opened() => deck.SelectFirst();
        public override void Navigate(int delta) => deck.Navigate(delta);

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
                case StartIndex: StartRun(); break;
                case HowToPlayIndex: FrontEndPanel.Open<HowToPlayView>(Screens, this); break;
                case OptionsIndex: FrontEndPanel.Open<OptionsView>(Screens, this); break;
                case CreditsIndex: FrontEndPanel.Open<CreditsView>(Screens, this); break;
                case QuitIndex: GameQuit.Quit(); break;
            }
        }

        /// <summary>Enter or Space: the selected slip (the deck opens on Start).</summary>
        public override void Confirm()
        {
            if (IsOpen) deck.Activate();
        }

        /// <summary>Start: the story intro replaces the title; closing it puts the player in the first room.</summary>
        private void StartRun()
        {
            if (IsOpen) IntroView.Open(Screens);
        }

        public override void Back() => GameQuit.Quit();
    }
}
