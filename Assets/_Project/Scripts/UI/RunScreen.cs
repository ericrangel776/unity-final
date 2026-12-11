using System.Collections.Generic;
using DeckArpg.Gameplay;
using UnityEngine;

namespace DeckArpg.UI
{
    /// <summary>
    /// One full-screen panel in the run flow (door choice, reward, Shop/Forge/Rest, run end).
    /// <see cref="RunScreens"/> shows at most one at a time and routes keys to it: `1`-`9` -> <see cref="Select"/>,
    /// `Esc` -> <see cref="Back"/>, `Enter`/`Space` -> <see cref="Confirm"/>, W/S or Up/Down -> <see cref="Navigate"/>,
    /// A/D or Left/Right -> <see cref="Adjust"/>. Mouse buttons call the same methods.
    /// </summary>
    public abstract class RunScreen : MonoBehaviour
    {
        protected RunScreens Screens { get; private set; }
        protected RunDirector Director => Screens != null ? Screens.Director : null;

        public bool IsOpen => Screens != null && Screens.Current == this;

        /// <summary>Called once by <see cref="RunScreens"/> before the screen is first shown. Build widgets under <paramref name="root"/>.</summary>
        internal void Attach(RunScreens screens, RectTransform root)
        {
            Screens = screens;
            Build(root);
        }

        protected abstract void Build(RectTransform root);

        /// <summary>Redraw from the run state. Called on show and after every action.</summary>
        public abstract void Refresh();

        /// <summary>
        /// Whether this screen still applies in <paramref name="state"/>. <see cref="RunScreens"/> hides the open screen
        /// when the run moves to a state where it doesn't (e.g. the debug menu or a test finishes a reward directly).
        /// </summary>
        public virtual bool ValidIn(RunDirectorState state) => true;

        /// <summary>Option <paramref name="index"/> (0-based) was chosen.</summary>
        public virtual void Select(int index) { }

        /// <summary>`Esc`: back out, skip or leave, depending on the screen.</summary>
        public virtual void Back() { }

        /// <summary>`Enter`: the screen's main button (Continue / Restart), or a command deck's selected slip.</summary>
        public virtual void Confirm() { }

        /// <summary>W/S or Up/Down: move a command deck's selection by <paramref name="delta"/> (-1 = up).</summary>
        public virtual void Navigate(int delta) { }

        /// <summary>A/D or Left/Right: change the selected value by <paramref name="delta"/> (Options).</summary>
        public virtual void Adjust(int delta) { }

        /// <summary>Called by <see cref="RunScreens.Show"/> each time the screen is shown, before <see cref="Refresh"/>
        /// (a command deck opens on its first slip).</summary>
        public virtual void Opened() { }

        /// <summary>
        /// The items dealt in when the screen opens (docs/specs/m5.9-step7-ship.md, Motion): command-deck slips, Full
        /// card faces, or the ivory page as one item. Null: nothing deals in.
        /// </summary>
        public virtual IReadOnlyList<RectTransform> DealInItems() => null;

        /// <summary>Deals <paramref name="items"/> in now (a screen that swaps its content, e.g. the abandon question).</summary>
        protected void DealIn(IReadOnlyList<RectTransform> items)
        {
            if (Screens != null) Screens.DealIn(this, items);
        }

        /// <summary>The felt dim's opacity behind this screen (the title's is lighter, over the live run).</summary>
        public virtual float DimAlpha => UiPalette.DimAlpha;
    }
}
