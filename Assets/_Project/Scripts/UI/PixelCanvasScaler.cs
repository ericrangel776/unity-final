using UnityEngine;
using UnityEngine.UI;

namespace DeckArpg.UI
{
    /// <summary>
    /// Scales a canvas by the integer pixel-grid scale (<see cref="PixelGrid"/>), so UI pixel art and pixel fonts are
    /// never drawn at a fractional size. The layout stays in 1920x1080 reference units; the space left at odd sizes
    /// stays empty around it.
    /// </summary>
    [AddComponentMenu("Layout/Pixel Canvas Scaler")]
    public sealed class PixelCanvasScaler : CanvasScaler
    {
        private Canvas canvas;

        protected override void Handle()
        {
            if (canvas == null) canvas = GetComponent<Canvas>();
            if (canvas == null || !canvas.isRootCanvas) return;
            if (canvas.renderMode == RenderMode.WorldSpace)
            {
                HandleWorldCanvas();
                return;
            }
            var size = TargetSize(canvas);
            SetScaleFactor(PixelGrid.ScaleFactor(size.x, size.y));
            SetReferencePixelsPerUnit(referencePixelsPerUnit);
        }

        /// <summary>
        /// The pixel size the canvas is drawn at: the camera's render texture for a camera-space canvas that renders
        /// into one (the screenshot captures), otherwise the screen.
        /// </summary>
        public static Vector2Int TargetSize(Canvas canvas)
        {
            if (canvas != null && canvas.renderMode == RenderMode.ScreenSpaceCamera && canvas.worldCamera != null
                && canvas.worldCamera.targetTexture != null)
            {
                var target = canvas.worldCamera.targetTexture;
                return new Vector2Int(target.width, target.height);
            }
            return new Vector2Int(Screen.width, Screen.height);
        }
    }
}
