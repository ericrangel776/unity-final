using DeckArpg.Gameplay;
using UnityEngine;

namespace DeckArpg.UI
{
    /// <summary>
    /// A page opened from the title or the pause menu (How to Play, Options, Credits; docs/specs/m5.7-front-end.md).
    /// It remembers the screen that opened it, goes back there on Esc, Enter or its Back button, and stays valid only
    /// as long as that screen would be.
    /// </summary>
    public abstract class FrontEndPanel : RunScreen
    {
        /// <summary>The screen Back returns to (null: Back just closes).</summary>
        public RunScreen ReturnTo { get; private set; }

        /// <summary>Opens <typeparamref name="T"/> over <paramref name="screens"/>, returning to <paramref name="opener"/>.</summary>
        public static T Open<T>(RunScreens screens, RunScreen opener) where T : FrontEndPanel
        {
            var panel = screens.Get<T>();
            panel.ReturnTo = opener;
            screens.Show(panel);
            return panel;
        }

        public override bool ValidIn(RunDirectorState state) => ReturnTo == null || ReturnTo.ValidIn(state);

        public override void Back() => Close();
        public override void Confirm() => Close();

        private void Close()
        {
            if (!IsOpen) return;
            if (ReturnTo != null) Screens.Show(ReturnTo);
            else Screens.Hide();
        }

        /// <summary>The page title, its Back button and key hint, the same on every page.</summary>
        protected void BuildFrame(RectTransform root, string header)
        {
            RunWidgets.Header(root, "Header").text = header;
            var bottom = new Vector2(0.5f, 0f);
            RunWidgets.TextButton(root, "Back", bottom, bottom, new Vector2(0f, RunWidgets.ButtonY),
                new Vector2(320f, 70f), "Back", Back, out _);
            RunWidgets.Hint(root).text = "Esc or Enter: back";
        }
    }
}
