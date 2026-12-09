using DeckArpg.Gameplay;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace DeckArpg.UI
{
    /// <summary>
    /// The story intro (docs/specs/m5.7-front-end.md), shown after every Start from the title (a New run from an ending
    /// skips it). Any key or a click closes it (Enter, Esc and the number keys through <see cref="RunScreens"/>), and
    /// the player is in the first room. The closing key can't reach the player: <see cref="RunScreens"/> releases the input
    /// block only in LateUpdate, after every Update this frame has read it.
    /// </summary>
    public sealed class IntroView : RunScreen
    {
        private Text lines;
        private int openedFrame = -1;

        public string LinesText => lines.text;

        protected override void Build(RectTransform root)
        {
            // A clear full-screen button under the text, so a click anywhere closes the intro.
            var catcher = UiFactory.CreateImage(root, "ClickToContinue", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero, new Color(0f, 0f, 0f, 0f));
            RunScreens.Stretch(catcher.rectTransform);
            catcher.raycastTarget = true;
            catcher.gameObject.AddComponent<Button>().onClick.AddListener(Close);

            var centre = new Vector2(0.5f, 0.5f);
            lines = RunWidgets.Label(root, "Lines", centre, centre, new Vector2(0f, 40f), new Vector2(1500f, 560f), 36,
                TextAnchor.MiddleCenter, Color.white, wrap: true);
            lines.lineSpacing = 1.6f;
            lines.text = FrontEndText.Lines(FrontEndText.IntroLines);
            lines.raycastTarget = false;
            RunWidgets.Hint(root).text = "Press any key or click to begin";
        }

        /// <summary>Opens the intro over the run (called by the title's Start).</summary>
        public static IntroView Open(RunScreens screens)
        {
            var view = screens.Get<IntroView>();
            view.openedFrame = Time.frameCount;
            screens.Show(view);
            return view;
        }

        public override bool ValidIn(RunDirectorState state) => state == RunDirectorState.ChoosingDoor;

        public override void Refresh() { }

        public override void Select(int index) => Close();
        public override void Confirm() => Close();
        public override void Back() => Close();

        private void Update()
        {
            // Any other key (Space, WASD...) closes it too, as the hint says; RunScreens routes only the menu keys.
            // Skip the frame the intro opened on, so the key that pressed Start can't also close it.
            if (!IsOpen || Time.frameCount == openedFrame) return;
            var keyboard = Keyboard.current;
            if (keyboard != null && keyboard.anyKey.wasPressedThisFrame) Close();
        }

        private void Close()
        {
            if (IsOpen) Screens.Hide();
        }
    }
}
