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
    /// M5.9: the lines sit on an ivory page under a "Prologue" tab and appear one by one, a stepped
    /// <see cref="LineSeconds"/> apart on unscaled time (all at once when <see cref="UiMotion.Enabled"/> is off).
    /// </summary>
    public sealed class IntroView : RunScreen
    {
        /// <summary>The time between two lines appearing.</summary>
        public const float LineSeconds = 0.25f;
        public static readonly Vector2 PageSize = new Vector2(1680f, 570f);

        private readonly System.Collections.Generic.List<Text> lines = new System.Collections.Generic.List<Text>();
        private RectTransform page;
        private int openedFrame = -1;
        private float openedAt;

        /// <summary>Every intro line, one per row (shown or still to appear).</summary>
        public string LinesText
        {
            get
            {
                var all = new string[lines.Count];
                for (int i = 0; i < lines.Count; i++) all[i] = lines[i].text;
                return string.Join("\n", all);
            }
        }

        /// <summary>How many lines are showing.</summary>
        public int LinesShown
        {
            get
            {
                int n = 0;
                foreach (var line in lines) if (line.gameObject.activeSelf) n++;
                return n;
            }
        }

        protected override void Build(RectTransform root)
        {
            // A clear full-screen button under the text, so a click anywhere closes the intro.
            var catcher = UiFactory.CreateImage(root, "ClickToContinue", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero, new Color(0f, 0f, 0f, 0f));
            RunScreens.Stretch(catcher.rectTransform);
            catcher.raycastTarget = true;
            catcher.gameObject.AddComponent<Button>().onClick.AddListener(Close);

            var content = FrontEndPanel.BuildIvoryPage(root, "Prologue", PageSize, new Vector2(0f, 30f), out page);
            var topLeft = new Vector2(0f, 1f);
            float pitch = (PageSize.y - 2f * FrontEndPanel.PageMargin - CommandDeck.TabHeight * 0.5f)
                          / FrontEndText.IntroLines.Length;
            for (int i = 0; i < FrontEndText.IntroLines.Length; i++)
            {
                var row = UiFactory.CreateRect(content, $"Line{i}", topLeft, topLeft, new Vector2(0f, -i * pitch),
                    new Vector2(PageSize.x - 2f * FrontEndPanel.PageMargin, pitch));
                var line = FrontEndPanel.PageText(row, "Text", TextAnchor.MiddleCenter);
                line.text = FrontEndText.IntroLines[i];
                line.raycastTarget = false;
                lines.Add(line);
            }
            RunWidgets.Hint(root).text = "Press any key or click to begin";
        }

        /// <summary>Opens the intro over the run (called by the title's Start).</summary>
        public static IntroView Open(RunScreens screens)
        {
            var view = screens.Get<IntroView>();
            view.openedFrame = Time.frameCount;
            view.openedAt = Time.unscaledTime;
            screens.Show(view);
            return view;
        }

        public override bool ValidIn(RunDirectorState state) => state == RunDirectorState.ChoosingDoor;

        public override void Refresh() => RevealLines();

        public override System.Collections.Generic.IReadOnlyList<RectTransform> DealInItems() => new[] { page };

        /// <summary>Shows the lines whose time has come (stepped), or all of them with motion off.</summary>
        private void RevealLines()
        {
            int shown = UiMotion.Enabled
                ? 1 + Mathf.FloorToInt((Time.unscaledTime - openedAt) / LineSeconds)
                : lines.Count;
            for (int i = 0; i < lines.Count; i++)
            {
                bool on = i < shown;
                if (lines[i].gameObject.activeSelf != on) lines[i].gameObject.SetActive(on);
            }
        }

        public override void Select(int index) => Close();
        public override void Confirm() => Close();
        public override void Back() => Close();

        private void Update()
        {
            // Any other key (Space, WASD...) closes it too, as the hint says; RunScreens routes only the menu keys.
            // Skip the frame the intro opened on, so the key that pressed Start can't also close it.
            if (!IsOpen) return;
            RevealLines();
            if (Time.frameCount == openedFrame) return;
            var keyboard = Keyboard.current;
            if (keyboard != null && keyboard.anyKey.wasPressedThisFrame) Close();
        }

        private void Close()
        {
            if (IsOpen) Screens.Hide();
        }
    }
}
