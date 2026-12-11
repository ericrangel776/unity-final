using DeckArpg.Core;
using DeckArpg.Gameplay;
using UnityEngine;
using UnityEngine.UI;

namespace DeckArpg.UI
{
    /// <summary>
    /// The Active Reload bar, drawn on a screen overlay that follows the player and sits at the reload's
    /// rolled <see cref="ReloadPromptAnchor"/>. Shows the rolled Good/Perfect zones, a marker sweeping at the
    /// rolled speed, a draining red fill while jammed, an ember tint during an Overburn, and a short
    /// PERFECT / GOOD / JAMMED popup. M5.9 look: a felt track 5 UI px tall in a gold frame, the sweet spot an ivory block
    /// with gold ends, the needle a 1-px ink tick with a 3-px ivory head; a jam shakes the track 1 UI px in oxblood, and
    /// Perfect flashes a gold plate behind its popup for two stepped frames (the bar itself hides on completion).
    /// </summary>
    public sealed class ReloadBarView : MonoBehaviour
    {
        [SerializeField] private DeckRuntimeManager deck;
        [SerializeField] private Transform player;
        [SerializeField] private float popupSeconds = 0.6f;

        public const float BarWidth = 264f; // 88 UI px
        private const float BarHeight = 15f; // 5 UI px
        /// <summary>A jam shakes the track for this long (unscaled), 1 UI px side to side per loop frame.</summary>
        public const float JamShakeSeconds = 0.25f;
        /// <summary>Perfect's gold flash lasts two stepped loop frames.</summary>
        public const float PerfectFlashSeconds = 2f / UiMotion.LoopFps;
        private static int K => PixelGrid.RefUnitsPerUiPixel;
        private const float EdgeMargin = 40f;
        private static readonly Vector2 BarHalfExtents = new Vector2(BarWidth * 0.5f + 30f, 40f);

        private static readonly Color BackColor = UiPalette.Felt;
        private static readonly Color OverburnBackColor = UiPalette.CardBack;
        private static readonly Color GoodColor = UiPalette.WithAlpha(UiPalette.IvoryShade, 0.55f);
        private static readonly Color PerfectColor = UiPalette.Ivory;
        private static readonly Color DimColor = UiPalette.WithAlpha(UiPalette.FeltLine, 0.8f);
        private static readonly Color JamColor = UiPalette.Oxblood;
        private static readonly Color MissTextColor = new Color(1f, 0.45f, 0.4f);
        private static readonly Color GoodTextColor = new Color(0.6f, 0.85f, 1f);

        private Camera cameraOverride;
        private Canvas canvas;
        private RectTransform canvasRect;
        private RectTransform root;
        private Image back, good, perfect, marker, jamFill;
        private GameObject perfectEnds;
        private Image flash;
        private float jamStartedAt = -1f, flashUntil;
        private Text title;
        private Text popup;
        private RectTransform popupRect;
        private float popupRemaining;
        private ActiveReload subscribed;
        private ReloadState lastState;

        public bool IsBarVisible => root != null && root.gameObject.activeSelf;
        public float MarkerProgress => marker.rectTransform.anchoredPosition.x / BarWidth;
        public float ZoneCenter01 => good.rectTransform.anchoredPosition.x / BarWidth;
        public float GoodZoneWidth01 => good.rectTransform.sizeDelta.x / BarWidth;
        public bool IsJammedStyle => jamFill.enabled;
        public bool IsOverburnTint => back.color == OverburnBackColor;
        public bool IsFlashing => flash != null && flash.enabled;
        public string GradeText => popup.enabled ? popup.text : null;
        public string TitleText => title.text;
        /// <summary>Where the bar sits relative to the projected player point (after clamping).</summary>
        public Vector2 BarScreenOffset { get; private set; }

        public void Bind(DeckRuntimeManager deckManager, Transform playerTransform, Camera cam = null)
        {
            deck = deckManager;
            player = playerTransform;
            cameraOverride = cam;
        }

        private void Awake()
        {
            if (deck == null)
            {
                var p = FindAnyObjectByType<PlayerCombatInput>();
                if (p != null)
                {
                    deck = p.GetComponent<DeckRuntimeManager>();
                    player = p.transform;
                }
            }
            Build();
        }

        private void OnDisable() => Subscribe(null);

        private void Build()
        {
            canvas = UiFactory.CreateOverlayCanvas(transform, "ReloadBarCanvas", sortingOrder: 5);
            canvasRect = (RectTransform)canvas.transform;
            root = UiFactory.CreateRect(canvasRect, "ReloadBar", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(BarWidth, BarHeight));

            // Ink edge, gold frame, felt track.
            UiFactory.CreateImage(root, "Edge", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero,
                new Vector2(BarWidth + 4 * K, BarHeight + 4 * K), UiPalette.Ink);
            UiFactory.CreateImage(root, "Frame", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero,
                new Vector2(BarWidth + 2 * K, BarHeight + 2 * K), UiPalette.Gold);
            back = Bar("Back", 0.5f, BarWidth, BackColor);
            good = Bar("GoodZone", 0.5f, 0f, GoodColor);
            perfect = Bar("PerfectZone", 0.5f, 0f, PerfectColor);
            perfectEnds = new GameObject("Ends", typeof(RectTransform));
            var ends = (RectTransform)perfectEnds.transform;
            ends.SetParent(perfect.rectTransform, false);
            ends.anchorMin = Vector2.zero;
            ends.anchorMax = Vector2.one;
            ends.sizeDelta = Vector2.zero;
            UiFactory.CreateImage(ends, "Left", new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), Vector2.zero,
                new Vector2(K, BarHeight), UiPalette.Gold);
            UiFactory.CreateImage(ends, "Right", new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), Vector2.zero,
                new Vector2(K, BarHeight), UiPalette.Gold);
            jamFill = Bar("JamFill", 0f, BarWidth, JamColor);
            jamFill.rectTransform.pivot = new Vector2(0f, 0.5f);
            // The needle: a 1-px ink tick standing 2 px past the track, with a 3-px ivory head on top.
            marker = UiFactory.CreateImage(root, "Marker", new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(K, BarHeight + 4 * K), UiPalette.Ink);
            UiFactory.CreateImage(marker.rectTransform, "Head", new Vector2(0.5f, 1f), new Vector2(0.5f, 0f),
                Vector2.zero, new Vector2(3 * K, 3 * K), UiPalette.Ivory);

            var skin = UiSkin.Active;
            var key = UiFactory.CreateFrame(root, "Key", new Vector2(0f, 0.5f), new Vector2(1f, 0.5f),
                new Vector2(-6 * K, 0f), new Vector2(12 * K, 11 * K), skin != null ? skin.ChipKey : null,
                skin != null ? Color.white : UiPalette.CardBack);
            UiFactory.CreateText(key.transform, "KeyText", UiType.Caption, TextAnchor.MiddleCenter, UiPalette.Ivory).text = "R";
            var titleRect = UiFactory.CreateRect(root, "Title", new Vector2(0.5f, 1f), new Vector2(0.5f, 0f),
                new Vector2(0f, 4 * K), new Vector2(BarWidth, 9 * K));
            title = UiFactory.CreateText(titleRect, "TitleText", UiType.Caption, TextAnchor.LowerCenter, UiPalette.Ivory);

            popupRect = UiFactory.CreateRect(canvasRect, "ReloadGrade", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(300f, 40f));
            flash = UiFactory.CreateImage(popupRect, "Flash", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(300f, 45f), UiPalette.GoldLight);
            flash.enabled = false;
            popup = UiFactory.CreateText(popupRect, "GradeText", UiType.Heading, TextAnchor.MiddleCenter, Color.white);
            UiFactory.ReadableOutline(popup, 0f);
            popup.enabled = false;
            root.gameObject.SetActive(false);
        }

        private Image Bar(string name, float pivotX, float width, Color color)
        {
            var image = UiFactory.CreateImage(root, name, new Vector2(0f, 0.5f), new Vector2(pivotX, 0.5f),
                new Vector2(pivotX * BarWidth, 0f), new Vector2(width, BarHeight), color);
            return image;
        }

        private void LateUpdate()
        {
            var reload = deck != null ? deck.Reload : null;
            Subscribe(reload); // lazily: the deck may have been created after this view
            TickPopup();
            if (flash.enabled && Time.unscaledTime >= flashUntil) flash.enabled = false;
            if (reload == null)
            {
                root.gameObject.SetActive(false);
                return;
            }

            // A new bar clears a lingering popup from the previous reload.
            if (lastState == ReloadState.Idle && reload.State == ReloadState.Running) HidePopup();
            if (lastState != ReloadState.Jammed && reload.State == ReloadState.Jammed)
            {
                ShowPopup("JAMMED", MissTextColor);
                jamStartedAt = Time.unscaledTime;
            }
            lastState = reload.State;

            bool visible = reload.State != ReloadState.Idle && Place(reload.Anchor);
            if (root.gameObject.activeSelf != visible) root.gameObject.SetActive(visible);
            if (!visible) return;

            bool jammed = reload.State == ReloadState.Jammed;
            back.color = reload.IsOverburn ? OverburnBackColor : BackColor;
            // The popup already says JAMMED; the title says what the bar is doing now.
            title.text = jammed ? "RECHARGING" : reload.IsOverburn ? "OVERDRAW" : "RELOAD";
            SetZone(good, reload.Target01, ActiveReloadRules.GoodTolerance01, jammed ? DimColor : GoodColor);
            SetZone(perfect, reload.Target01, ActiveReloadRules.PerfectTolerance01, jammed ? DimColor : PerfectColor);
            perfectEnds.SetActive(!jammed);

            marker.gameObject.SetActive(!jammed);
            marker.rectTransform.anchoredPosition = new Vector2(Mathf.Round(reload.Progress01 * BarWidth / K) * K, 0f);
            jamFill.enabled = jammed;
            if (jammed) jamFill.rectTransform.sizeDelta = new Vector2(BarWidth * (1f - reload.Progress01), BarHeight);
        }

        private static void SetZone(Image zone, float center01, float halfWidth01, Color color)
        {
            zone.rectTransform.anchoredPosition = new Vector2(center01 * BarWidth, 0f);
            zone.rectTransform.sizeDelta = new Vector2(halfWidth01 * 2f * BarWidth, BarHeight);
            zone.color = color;
        }

        /// <summary>Positions the bar at the anchor around the projected player. False if the player is behind the camera.</summary>
        private bool Place(ReloadPromptAnchor anchor)
        {
            var basePos = Vector2.zero;
            var cam = cameraOverride != null ? cameraOverride : Camera.main;
            if (cam != null && player != null)
            {
                var screen = cam.WorldToScreenPoint(player.position + Vector3.up);
                if (screen.z < 0f) return false;
                RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, screen, UiFactory.CanvasCamera(canvas), out basePos);
            }

            var limit = canvasRect.rect.size * 0.5f - BarHalfExtents - Vector2.one * EdgeMargin;
            limit = Vector2.Max(limit, Vector2.zero);
            var pos = basePos + AnchorOffset(anchor);
            pos = new Vector2(Mathf.Clamp(pos.x, -limit.x, limit.x), Mathf.Clamp(pos.y, -limit.y, limit.y));
            root.anchoredPosition = pos + new Vector2(JamShake(Time.unscaledTime) * K, 0f);
            popupRect.anchoredPosition = pos + new Vector2(0f, 64f);
            BarScreenOffset = pos - basePos;
            return true;
        }

        /// <summary>
        /// The jam shake at <paramref name="time"/>, in UI px: -1 / +1 alternating per loop frame for
        /// <see cref="JamShakeSeconds"/> after a jam, then 0 (always 0 with motion off).
        /// </summary>
        public int JamShake(float time)
        {
            if (!UiMotion.Enabled || jamStartedAt < 0f || time - jamStartedAt >= JamShakeSeconds) return 0;
            return Mathf.FloorToInt((time - jamStartedAt) * UiMotion.LoopFps * 2f) % 2 == 0 ? 1 : -1;
        }

        /// <summary>Canvas-unit offset (1920x1080 reference) from the player for each anchor.</summary>
        public static Vector2 AnchorOffset(ReloadPromptAnchor anchor)
        {
            switch (anchor)
            {
                case ReloadPromptAnchor.Above: return new Vector2(0f, 150f);
                case ReloadPromptAnchor.UpperRight: return new Vector2(200f, 110f);
                case ReloadPromptAnchor.Right: return new Vector2(250f, 0f);
                case ReloadPromptAnchor.Below: return new Vector2(0f, -120f);
                case ReloadPromptAnchor.Left: return new Vector2(-250f, 0f);
                default: return new Vector2(-200f, 110f); // UpperLeft
            }
        }

        private void Subscribe(ActiveReload reload)
        {
            if (subscribed == reload) return;
            if (subscribed != null) subscribed.Completed -= HandleCompleted;
            subscribed = reload;
            if (subscribed != null) subscribed.Completed += HandleCompleted;
        }

        private void HandleCompleted(ReloadGrade grade)
        {
            if (grade == ReloadGrade.Perfect)
            {
                ShowPopup("PERFECT!", UiPalette.Gold);
                flash.enabled = UiMotion.Enabled;
                flashUntil = Time.unscaledTime + PerfectFlashSeconds;
            }
            else if (grade == ReloadGrade.Good) ShowPopup("GOOD", GoodTextColor);
        }

        private void ShowPopup(string text, Color color)
        {
            popup.text = text;
            popup.color = new Color(color.r, color.g, color.b, 1f);
            popup.enabled = true;
            popupRemaining = popupSeconds;
        }

        private void HidePopup()
        {
            popup.enabled = false;
            flash.enabled = false;
            popupRemaining = 0f;
        }

        private void TickPopup()
        {
            if (popupRemaining <= 0f) return;
            popupRemaining -= Time.unscaledDeltaTime;
            if (popupRemaining <= 0f) popup.enabled = false;
        }
    }
}
