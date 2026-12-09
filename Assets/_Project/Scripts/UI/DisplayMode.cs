using UnityEngine;

namespace DeckArpg.UI
{
    /// <summary>
    /// Fullscreen or windowed, for Options (docs/specs/m5.7-front-end.md). Unity saves the window mode itself, so this
    /// keeps no setting of its own. Tests set <see cref="Override"/> so they can flip it without touching the real window.
    /// </summary>
    public static class DisplayMode
    {
        /// <summary>When set, read and written instead of the real window (tests).</summary>
        public static bool? Override;

        // A mode change lands at the end of the frame; until then report what was asked for, so Options shows it.
        private static bool? pending;

        public static bool Fullscreen
        {
            get
            {
                if (Override.HasValue) return Override.Value;
                bool actual = Screen.fullScreenMode != FullScreenMode.Windowed;
                if (pending.HasValue && pending.Value != actual) return pending.Value;
                pending = null;
                return actual;
            }
            set
            {
                if (Override.HasValue) { Override = value; return; }
                pending = value;
                if (value)
                {
                    Screen.SetResolution(Display.main.systemWidth, Display.main.systemHeight, FullScreenMode.FullScreenWindow);
                }
                else
                {
                    // A 16:9 window three quarters of the screen's width (a windowed native-size window would hide the
                    // title bar off the top of the screen).
                    int width = Mathf.Max(640, Display.main.systemWidth * 3 / 4);
                    Screen.SetResolution(width, width * 9 / 16, FullScreenMode.Windowed);
                }
            }
        }
    }
}
