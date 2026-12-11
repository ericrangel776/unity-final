using UnityEngine;

namespace DeckArpg.UI
{
    /// <summary>
    /// UI motion settings (docs/specs/m5.9-ui-brand.md, Motion and feedback). Everything runs on unscaled time and is
    /// stepped; "pops" are offsets in whole UI pixels, never scales or alpha fades on text. When <see cref="Enabled"/>
    /// is off, every screen shows its final layout on the frame it opens (tests run that way, except the motion tests).
    /// </summary>
    public static class UiMotion
    {
        /// <summary>The one switch for UI motion.</summary>
        public static bool Enabled { get; set; } = true;

        /// <summary>Deal-in: each card or slip slides this many UI pixels up into place.</summary>
        public const int DealInRisePx = 6;
        public const float DealInSeconds = 0.12f;
        public const float DealInStaggerSeconds = 0.04f;
        /// <summary>The longest a whole screen's open may take.</summary>
        public const float MaxOpenSeconds = 0.25f;

        /// <summary>Select: a nudge of this many UI pixels.</summary>
        public const int SelectNudgePx = 2;
        public const float SelectSeconds = 0.06f;
        /// <summary>Press: this many UI pixels down.</summary>
        public const int PressPx = 1;
        public const float PressSeconds = 0.05f;

        /// <summary>Decorative loops (the cursor bob, the foil sheen) tick at this rate.</summary>
        public const float LoopFps = 8f;

        // Domain reload may be disabled: a test that turned motion off must not leak into the next play session.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Enabled = true;
    }
}
