using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace DeckArpg.UI
{
    /// <summary>
    /// Builds the uGUI widgets in code, in the M5.9 House-table style (docs/specs/m5.9-ui-brand.md): pixel fonts at
    /// crisp sizes, a hard felt drop shadow, 9-sliced frame sprites at 1 sprite px = 1 UI px, rects on the 3-unit grid,
    /// and the integer canvas scale. Stays on legacy <see cref="Text"/> (no TMP). Without a <see cref="UiSkin"/> it
    /// falls back to the built-in font and flat boxes.
    /// </summary>
    internal static class UiFactory
    {
        private static Font builtin;

        private static Font Builtin => builtin != null ? builtin : (builtin = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"));

        /// <summary>The display font (headings, numbers, buttons), or the built-in font without a skin.</summary>
        public static Font Font => UiSkin.Active != null && UiSkin.Active.DisplayFont != null ? UiSkin.Active.DisplayFont : Builtin;

        /// <summary>The body font (long text, hints), or the built-in font without a skin.</summary>
        public static Font BodyFont => UiSkin.Active != null && UiSkin.Active.BodyFont != null ? UiSkin.Active.BodyFont : Builtin;

        /// <summary>True when the pixel fonts are in use, so sizes snap to <see cref="UiType"/>.</summary>
        private static bool PixelFonts => UiSkin.Active != null && UiSkin.Active.DisplayFont != null;

        /// <summary>An image's pixelsPerUnitMultiplier that draws one sprite pixel as one UI pixel (3 reference units).</summary>
        public const float SpritePixelMultiplier = 1f / PixelGrid.RefUnitsPerUiPixel;

        public static Canvas CreateOverlayCanvas(Transform parent, string name, int sortingOrder = 0)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = sortingOrder;
            canvas.pixelPerfect = true;
            go.AddComponent<PixelCanvasScaler>(); // k / 3: whole screen pixels per UI pixel
            return canvas;
        }

        /// <summary>Clickable screens need one EventSystem (with the Input System module); creates it if the scene has none.</summary>
        public static void EnsureEventSystem()
        {
            if (Object.FindAnyObjectByType<EventSystem>() != null) return;
            new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
        }

        /// <summary>Ease-out cubic on [0, 1]: fast start, soft landing (pop-up punch-in).</summary>
        public static float EaseOutCubic(float p) => 1f - (1f - p) * (1f - p) * (1f - p);

        /// <summary>Overlay canvases convert screen points with a null camera; camera-space canvases need theirs.</summary>
        public static Camera CanvasCamera(Canvas canvas) =>
            canvas == null || canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;

        /// <summary>Screen point -> local point in a canvas rect, with the right camera for its render mode.</summary>
        public static Vector2 ScreenToCanvasLocal(RectTransform canvasRect, Vector3 screen)
        {
            RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, screen,
                CanvasCamera(canvasRect.GetComponent<Canvas>()), out var local);
            return local;
        }

        public static RectTransform CreateRect(Transform parent, string name, Vector2 anchor, Vector2 pivot,
            Vector2 anchoredPosition, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = pivot;
            rt.anchoredPosition = PixelGrid.Snap(anchoredPosition);
            rt.sizeDelta = PixelGrid.Snap(size);
            return rt;
        }

        public static Image CreateImage(Transform parent, string name, Vector2 anchor, Vector2 pivot,
            Vector2 anchoredPosition, Vector2 size, Color color)
        {
            var image = CreateRect(parent, name, anchor, pivot, anchoredPosition, size).gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        /// <summary>
        /// An image drawing a frame sprite: 9-sliced (or with a tiled centre) at 1 sprite px = 1 UI px. Without the
        /// sprite (no skin) it stays a flat box.
        /// </summary>
        public static Image CreateFrame(Transform parent, string name, Vector2 anchor, Vector2 pivot,
            Vector2 anchoredPosition, Vector2 size, Sprite sprite, Color color, bool tiled = false)
        {
            var image = CreateImage(parent, name, anchor, pivot, anchoredPosition, size, color);
            ApplyFrame(image, sprite, tiled);
            return image;
        }

        /// <summary>Puts a frame sprite on an existing image (see <see cref="CreateFrame"/>).</summary>
        public static void ApplyFrame(Image image, Sprite sprite, bool tiled = false)
        {
            if (image == null || sprite == null) return;
            image.sprite = sprite;
            image.type = tiled ? Image.Type.Tiled : Image.Type.Sliced;
            image.fillCenter = true;
            image.pixelsPerUnitMultiplier = SpritePixelMultiplier;
        }

        public static Text CreateText(Transform parent, string name, int fontSize, TextAnchor alignment, Color color)
        {
            var rt = CreateRect(parent, name, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.sizeDelta = Vector2.zero;
            var text = rt.gameObject.AddComponent<Text>();
            text.font = Font;
            text.fontSize = PixelFonts ? UiType.DisplayFor(fontSize) : fontSize;
            text.alignment = alignment;
            text.color = color;
            text.raycastTarget = false;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            HardShadow(text);
            return text;
        }

        /// <summary>The hard 1-UI-px felt drop shadow every text gets on felt or over the world (not ink on ivory).</summary>
        public static Shadow HardShadow(Text text)
        {
            var shadow = text.GetComponent<Shadow>();
            if (shadow == null) shadow = text.gameObject.AddComponent<Shadow>();
            shadow.effectColor = UiPalette.Felt;
            shadow.effectDistance = new Vector2(PixelGrid.RefUnitsPerUiPixel, -PixelGrid.RefUnitsPerUiPixel);
            return shadow;
        }

        /// <summary>Removes a text's shadow (ink text on ivory gets none).</summary>
        public static void NoShadow(Text text)
        {
            var shadow = text.GetComponent<Shadow>();
            if (shadow != null) Object.DestroyImmediate(shadow);
        }

        /// <summary>The crisp display size for a size picked at runtime (a whole multiple with the pixel fonts).</summary>
        public static int DisplaySize(int requested) => PixelFonts ? UiType.DisplayFor(requested) : requested;

        /// <summary>A hard 1-UI-px ink outline (clash words and card values on light fields).</summary>
        public static void InkOutline(Text text)
        {
            ReadableOutline(text, 0f);
            text.GetComponent<Outline>().effectColor = UiPalette.Ink;
        }

        /// <summary>Switches a text to the body font at the crisp body size for the size it asked for.</summary>
        public static void UseBody(Text text, int requestedSize)
        {
            text.font = BodyFont;
            if (PixelFonts) text.fontSize = UiType.BodyFor(requestedSize);
        }

        /// <summary>
        /// Puts a text back on the built-in font at <paramref name="fontSize"/>, for a text whose layout the pixel fonts
        /// don't fit yet (its screen's restyle step moves it over).
        /// </summary>
        public static void UseBuiltinFont(Text text, int fontSize)
        {
            text.font = Builtin;
            text.fontSize = fontSize;
        }

        /// <summary>
        /// Gives a text a hard 4-way outline so numbers stay readable on light cards and floors. The distance argument
        /// is kept for older callers; the outline is always 1 UI px (3 reference units), in felt. Replaces the drop
        /// shadow <see cref="CreateText"/> adds, so the text mesh is copied only once per effect.
        /// </summary>
        public static void ReadableOutline(Text text, float distance)
        {
            var shadow = text.GetComponent<Shadow>();
            if (shadow != null && !(shadow is Outline)) Object.DestroyImmediate(shadow);
            var outline = text.GetComponent<Outline>();
            if (outline == null) outline = text.gameObject.AddComponent<Outline>();
            outline.effectColor = UiPalette.Felt;
            outline.effectDistance = new Vector2(PixelGrid.RefUnitsPerUiPixel, -PixelGrid.RefUnitsPerUiPixel);
        }
    }
}
