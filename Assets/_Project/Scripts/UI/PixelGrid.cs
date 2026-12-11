using UnityEngine;

namespace DeckArpg.UI
{
    /// <summary>
    /// The UI's 640x360 pixel grid (docs/specs/m5.9-ui-brand.md, Pixel-crisp rendering). Layouts keep the 1920x1080
    /// reference units: 1 UI pixel = 3 reference units = k screen pixels, where k is the largest integer scale at which
    /// 640x360 fits the screen.
    /// </summary>
    public static class PixelGrid
    {
        public const int Width = 640;
        public const int Height = 360;
        /// <summary>Reference units (1920x1080 layout) per UI pixel.</summary>
        public const int RefUnitsPerUiPixel = 3;

        /// <summary>k = max(1, min(floor(w / 640), floor(h / 360))).</summary>
        public static int IntegerScale(int screenWidth, int screenHeight) =>
            Mathf.Max(1, Mathf.Min(screenWidth / Width, screenHeight / Height));

        /// <summary>The canvas scale factor for a screen: k / 3.</summary>
        public static float ScaleFactor(int screenWidth, int screenHeight) =>
            IntegerScale(screenWidth, screenHeight) / (float)RefUnitsPerUiPixel;

        /// <summary>Rounds reference units to the nearest whole UI pixel (a multiple of 3).</summary>
        public static float Snap(float refUnits) =>
            Mathf.Round(refUnits / RefUnitsPerUiPixel) * RefUnitsPerUiPixel;

        public static Vector2 Snap(Vector2 refUnits) => new Vector2(Snap(refUnits.x), Snap(refUnits.y));
    }
}
