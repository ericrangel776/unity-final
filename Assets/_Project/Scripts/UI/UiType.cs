namespace DeckArpg.UI
{
    /// <summary>
    /// Font sizes (docs/specs/m5.9-ui-brand.md, Typography), in 1920x1080 reference units. Every size is
    /// 3 x n x the font's native pixel size, so one font pixel is n UI pixels, a whole number of screen pixels at
    /// every integer scale (<see cref="PixelGrid"/>).
    /// </summary>
    public static class UiType
    {
        /// <summary>Silkscreen, the display font, is drawn on an 8 px grid (caps 5 px; lower case draws as small caps).</summary>
        public const int DisplayNativePx = 8;
        /// <summary>Pixel Operator, the body font, is drawn on a 16 px grid (caps 9 px).</summary>
        public const int BodyNativePx = 16;

        /// <summary>Display, n = 1: small caps labels and hints.</summary>
        public const int Caption = 3 * 1 * DisplayNativePx;
        /// <summary>Display, n = 2: headers and buttons.</summary>
        public const int Heading = 3 * 2 * DisplayNativePx;
        /// <summary>Display, n = 3: the title line.</summary>
        public const int TitleLine = 3 * 3 * DisplayNativePx;
        /// <summary>Display, n = 4: hand card values.</summary>
        public const int CardValue = 3 * 4 * DisplayNativePx;

        /// <summary>Body, n = 1: rules text, How to Play, Credits, story text.</summary>
        public const int Body = 3 * 1 * BodyNativePx;
        /// <summary>Body, n = 2: large body text.</summary>
        public const int BodyLarge = 3 * 2 * BodyNativePx;

        /// <summary>The display sizes, smallest first.</summary>
        public static readonly int[] DisplaySizes = { Caption, Heading, TitleLine, CardValue };
        /// <summary>The body sizes, smallest first.</summary>
        public static readonly int[] BodySizes = { Body, BodyLarge };

        /// <summary>
        /// The crisp display size for a size an older layout asked for (UiFactory maps every caller through this):
        /// up to 35 -> <see cref="Caption"/>, up to 59 -> <see cref="Heading"/>, up to 83 -> <see cref="TitleLine"/>,
        /// above -> <see cref="CardValue"/>.
        /// </summary>
        public static int DisplayFor(int requested)
        {
            if (requested < 36) return Caption;
            if (requested < 60) return Heading;
            return requested < 84 ? TitleLine : CardValue;
        }

        /// <summary>The crisp body size for a requested size: below 72 -> <see cref="Body"/>, else <see cref="BodyLarge"/>.</summary>
        public static int BodyFor(int requested) => requested < 72 ? Body : BodyLarge;

        /// <summary>The size of n font pixels per UI pixel for a font drawn on a <paramref name="nativePx"/> grid.</summary>
        public static int SizeFor(int nativePx, int n) => PixelGrid.RefUnitsPerUiPixel * n * nativePx;

        /// <summary>True when <paramref name="size"/> is a whole, positive multiple of 3 x the native size.</summary>
        public static bool IsWholeMultiple(int size, int nativePx) =>
            size > 0 && nativePx > 0 && size % (PixelGrid.RefUnitsPerUiPixel * nativePx) == 0;
    }
}
