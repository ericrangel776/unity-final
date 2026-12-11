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

        /// <summary>The wordmark and its card fan: centred right of the deck (the deck holds the left).</summary>
        public static readonly Vector2 ArtCentre = new Vector2(330f, 30f);

        private bool openPending;
        private CommandDeck deck;
        private TitleCardFan fan;

        /// <summary>The three fanned cards above the wordmark (empty without a skin).</summary>
        public TitleCardFan Fan => fan;

        /// <summary>The TITLE command deck (docs/specs/m5.9-ui-brand.md): Start, How to Play, Options, Credits, Quit.</summary>
        public CommandDeck Deck => deck;

        public override float DimAlpha => UiPalette.TitleDimAlpha;

        protected override void Build(RectTransform root)
        {
            var centre = new Vector2(0.5f, 0.5f);
            float wordmarkBottom = BuildArt(root, centre);
            var hook = RunWidgets.Label(root, "Hook", centre, centre, new Vector2(ArtCentre.x, wordmarkBottom - 75f),
                new Vector2(900f, 108f), UiType.Body, TextAnchor.MiddleCenter, UiPalette.Ivory, wrap: true);
            hook.text = FrontEndText.TitleHook;
            var bottomRight = new Vector2(1f, 0f);
            RunWidgets.Label(root, "Version", bottomRight, bottomRight, new Vector2(-45f, 45f), new Vector2(300f, 42f),
                UiType.Caption, TextAnchor.MiddleRight, RunWidgets.Muted).text = "v" + Application.version;

            deck = new CommandDeck(root, "TitleDeck", "Title", centre, new Vector2(-870f, 255f), 690f);
            string[] labels = { "Start", "How to Play", "Options", "Credits", "Quit" };
            string[] names = { "Start", "HowToPlay", "Options", "Credits", "Quit" };
            for (int i = 0; i < labels.Length; i++)
            {
                int index = i;
                deck.Add(names[i], (i + 1).ToString(), labels[i], () => Select(index));
            }
            RunWidgets.Hint(root).text = "W/S: move   ·   Enter: select   ·   1-5: pick   ·   Esc: quit";
        }

        /// <summary>
        /// The card fan, then the wordmark over the cards' feet (as in the marketing logo), both at 3 ref units per
        /// sprite pixel. Without a skin, the title in display text. Returns the wordmark's bottom edge.
        /// </summary>
        private float BuildArt(RectTransform root, Vector2 centre)
        {
            var skin = UiSkin.Active;
            float px = PixelGrid.RefUnitsPerUiPixel;
            if (skin == null || skin.Wordmark == null)
            {
                RunWidgets.Label(root, "Title", centre, centre, ArtCentre, new Vector2(900f, 120f), UiType.TitleLine,
                    TextAnchor.MiddleCenter, RunWidgets.Gold).text = GameTitle;
                return ArtCentre.y - 60f;
            }
            var markSize = new Vector2(skin.Wordmark.rect.width, skin.Wordmark.rect.height) * px;
            float markTop = ArtCentre.y + markSize.y * 0.5f;
            var fanRoot = UiFactory.CreateRect(root, "CardFan", centre, centre, Vector2.zero, Vector2.zero);
            fan = fanRoot.gameObject.AddComponent<TitleCardFan>();
            fan.Build(skin.TitleCards, new Vector2(ArtCentre.x, markTop - TitleCardFan.Overlap));
            var mark = UiFactory.CreateImage(root, "Wordmark", centre, centre, ArtCentre, markSize, Color.white);
            mark.sprite = skin.Wordmark;
            return ArtCentre.y - markSize.y * 0.5f;
        }

        public override void Opened() => deck.SelectFirst();
        public override System.Collections.Generic.IReadOnlyList<RectTransform> DealInItems() => deck.SlipRects();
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
