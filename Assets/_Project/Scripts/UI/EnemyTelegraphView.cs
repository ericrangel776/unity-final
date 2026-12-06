using DeckArpg.Gameplay;
using UnityEngine;
using UnityEngine.UI;

namespace DeckArpg.UI
{
    /// <summary>
    /// The numbers over an enemy: the value of the card it is winding up (so the player can answer with a higher card
    /// or a timed 0), its HP, and for the boss the "SLEIGHT N" warning. They sit on one shared screen-space overlay that
    /// draws after the low-res DS image, so fog, dither, the 240-line upscale and scenery never hide or blur them, and
    /// they are kept inside the screen edges so an enemy at the edge of the view still shows its numbers.
    /// </summary>
    public sealed class EnemyTelegraphView : MonoBehaviour
    {
        public const string CanvasName = "EnemyTelegraphCanvas";
        /// <summary>Above the hand, stock and boss HUD (0-2); below the reload bar (5) and damage numbers (9).</summary>
        public const int SortingOrder = 3;
        /// <summary>Reference pixels (1920x1080 canvas) kept between a label and the screen edge.</summary>
        public const float EdgeMargin = 12f;
        /// <summary>Labels stay below the run HUD strip: it sorts above the run screens, so it would cover them.</summary>
        public const float TopInset = RunHudStripView.BottomFromTop;

        // Widget layout in reference pixels: the value is centred on the anchor and the HP line hangs below it.
        private const float WidgetWidth = 140f, WidgetHeight = 110f, HpWidth = 200f, HpHeight = 32f, FillSize = 72f;
        private const float SleightWidth = 360f, SleightHeight = 70f;

        [SerializeField] private TrainingDummyEnemy enemy;
        [SerializeField] private float height = 2.6f;

        private static Canvas sharedCanvas;
        private static int liveViews;

        private RectTransform widget;
        private RectTransform sleightRect;
        private Text valueText;
        private Text hpText;
        private Text sleightText;
        private Image fill;
        private BossTelegraphFx bossFx;
        private bool built;
        private (int hp, bool stunned, bool dead) shownStatus = (-1, false, false);

        /// <summary>The overlay all enemy labels share (null until the first view is built).</summary>
        public static Canvas SharedCanvas => sharedCanvas;
        public string ValueText => valueText != null ? valueText.text : "";
        public string HpText => hpText != null ? hpText.text : "";
        public string SleightText => sleightText != null && sleightText.enabled ? sleightText.text : "";
        public bool IsShowing => widget != null && widget.gameObject.activeSelf;
        public RectTransform Widget => widget;
        public RectTransform SleightLabel => sleightRect;

        private void Awake()
        {
            if (enemy == null) enemy = GetComponentInParent<TrainingDummyEnemy>();
            Build();
        }

        private void OnEnable()
        {
            if (widget != null) widget.gameObject.SetActive(true);
        }

        private void OnDisable()
        {
            if (widget != null) widget.gameObject.SetActive(false);
            if (sleightRect != null) sleightRect.gameObject.SetActive(false);
        }

        private void OnDestroy()
        {
            if (widget != null) Destroy(widget.gameObject);
            if (sleightRect != null) Destroy(sleightRect.gameObject);
            if (!built) return;
            built = false;
            liveViews--;
            if (liveViews <= 0)
            {
                liveViews = 0;
                if (sharedCanvas != null) Destroy(sharedCanvas.gameObject);
                sharedCanvas = null;
            }
        }

        private static Canvas GetOrCreateCanvas()
        {
            if (sharedCanvas == null)
            {
                // Unparented: a scaled enemy (the boss) must not scale the overlay. Unloads with the scene.
                sharedCanvas = UiFactory.CreateOverlayCanvas(null, CanvasName, SortingOrder);
                liveViews = 0;
            }
            return sharedCanvas;
        }

        private void Build()
        {
            var canvas = GetOrCreateCanvas();
            liveViews++;
            built = true;

            widget = UiFactory.CreateRect(canvas.transform, "Telegraph_" + name, new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(WidgetWidth, WidgetHeight));
            fill = UiFactory.CreateImage(widget, "WindUp", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0f),
                new Vector2(0f, -FillSize * 0.5f), new Vector2(FillSize, FillSize), new Color(1f, 0.3f, 0.2f, 0.35f));
            valueText = UiFactory.CreateText(widget, "Value", 64, TextAnchor.MiddleCenter, Color.white);
            valueText.fontStyle = FontStyle.Bold;
            UiFactory.ReadableOutline(valueText, 2f);
            var hpRect = UiFactory.CreateRect(widget, "Hp", new Vector2(0.5f, 0f), new Vector2(0.5f, 1f),
                Vector2.zero, new Vector2(HpWidth, HpHeight));
            hpText = UiFactory.CreateText(hpRect, "HpText", 26, TextAnchor.UpperCenter, Color.white);
            UiFactory.ReadableOutline(hpText, 2f);

            sleightRect = UiFactory.CreateRect(canvas.transform, "Sleight_" + name, new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(SleightWidth, SleightHeight));
            sleightText = UiFactory.CreateText(sleightRect, "SleightText", 52, TextAnchor.MiddleCenter,
                BossTelegraphFx.SleightColor);
            sleightText.fontStyle = FontStyle.Bold;
            UiFactory.ReadableOutline(sleightText, 3f);
            sleightText.enabled = false;
            sleightRect.gameObject.SetActive(false);
        }

        private void LateUpdate()
        {
            if (enemy == null || widget == null) return;
            var cam = Camera.main;
            var canvasRect = (RectTransform)sharedCanvas.transform;
            var canvasCam = UiFactory.CanvasCamera(sharedCanvas);

            // The boss's components arrive after this view is built; once found, its world label stays hidden.
            if (bossFx == null)
            {
                bossFx = GetComponent<BossTelegraphFx>();
                if (bossFx != null) bossFx.DrawLabelInWorld = false;
            }

            bool onScreen = Place(widget, cam, canvasRect, canvasCam, transform.TransformPoint(Vector3.up * height),
                Mathf.Max(WidgetWidth, HpWidth) * 0.5f, WidgetHeight * 0.5f + HpHeight, WidgetHeight * 0.5f);
            if (widget.gameObject.activeSelf != onScreen) widget.gameObject.SetActive(onScreen);

            var card = enemy.CurrentTelegraph;
            valueText.text = card == null ? "" : enemy.IsTelegraphVeiled ? "?"
                : card.IsZeroBreaker ? "0" : RunUiText.Number(card.GetEffectiveValue());
            fill.enabled = card != null;
            fill.rectTransform.sizeDelta = new Vector2(FillSize, FillSize * enemy.TelegraphProgress);

            UpdateSleight(cam, canvasRect, canvasCam);

            var status = enemy.Status;
            var now = (status.Hp, status.IsStunned, status.IsDead);
            if (now == shownStatus) return;
            shownStatus = now;
            hpText.text = status.IsDead ? "down" : status.IsStunned ? $"STUNNED  {status.Hp}" : $"HP {status.Hp}";
        }

        private void UpdateSleight(Camera cam, RectTransform canvasRect, Camera canvasCam)
        {
            string label = bossFx != null ? bossFx.LabelText : "";
            bool show = label.Length > 0
                && Place(sleightRect, cam, canvasRect, canvasCam, bossFx.LabelWorldPosition,
                    SleightWidth * 0.5f, SleightHeight * 0.5f, SleightHeight * 0.5f);
            if (sleightRect.gameObject.activeSelf != show) sleightRect.gameObject.SetActive(show);
            sleightText.enabled = show;
            if (!show) return;
            sleightText.text = label;
            sleightRect.localScale = Vector3.one * (1f + 0.15f * Mathf.Sin(Time.unscaledTime * 14f));
        }

        /// <summary>
        /// Puts <paramref name="rect"/> over the screen point of <paramref name="world"/>, kept inside the canvas and
        /// below the run HUD strip. False (nothing placed) without a camera or when the point is behind it.
        /// </summary>
        private static bool Place(RectTransform rect, Camera cam, RectTransform canvasRect, Camera canvasCam,
            Vector3 world, float halfWidth, float below, float above)
        {
            if (cam == null) return false;
            var screen = cam.WorldToScreenPoint(world);
            if (screen.z <= 0f) return false;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, screen, canvasCam, out var local);
            rect.anchoredPosition = ClampInside(local, canvasRect.rect, halfWidth, below, above + TopInset, EdgeMargin);
            return true;
        }

        /// <summary>
        /// Moves a point so a box around it (<paramref name="halfWidth"/> each side, <paramref name="below"/> and
        /// <paramref name="above"/> it) stays <paramref name="margin"/> inside <paramref name="bounds"/>. A box too big
        /// for an axis is centred on that axis.
        /// </summary>
        public static Vector2 ClampInside(Vector2 point, Rect bounds, float halfWidth, float below, float above,
            float margin)
        {
            float minX = bounds.xMin + halfWidth + margin, maxX = bounds.xMax - halfWidth - margin;
            float minY = bounds.yMin + below + margin, maxY = bounds.yMax - above - margin;
            float x = minX <= maxX ? Mathf.Clamp(point.x, minX, maxX) : bounds.center.x;
            float y = minY <= maxY ? Mathf.Clamp(point.y, minY, maxY) : bounds.center.y;
            return new Vector2(x, y);
        }
    }
}
