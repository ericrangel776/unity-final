using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace DeckArpg.UI
{
    /// <summary>
    /// The House-themed command menu (docs/specs/m5.9-ui-brand.md, The command deck): a card-back header tab over a
    /// felt window holding a vertical stack of slips. Each slip has a hotkey chip, a label and an optional ◀ value ▶.
    /// The selected slip is ivory with ink text, nudged 2 UI px right, with the Clubs cursor bobbing at its left.
    /// Disabled slips are greyed and skipped. W/S move (wrapping), Enter activates, number keys and clicks pick
    /// directly, hover selects. The deck opens on its first selectable slip (<see cref="SelectFirst"/>).
    /// </summary>
    /// <remarks>
    /// Slips are Buttons created as direct children of the parent the deck is built in, named as given, so screens and
    /// tests find them as before. The window, tab and cursor are siblings behind and above them.
    /// </remarks>
    public sealed class CommandDeck
    {
        public sealed class Slip
        {
            public string Name;
            public RectTransform Rect;
            public Button Button;
            public Image Back, Chip;
            public Text Label, Key, Value;
            public Button Prev, Next;
            /// <summary>False for a click-only slip (Quit on Pause): keys never select or activate it.</summary>
            public bool Keyboard = true;
            internal Action OnActivate;
            internal float BaseX;

            public bool Enabled => Button.interactable;
            public bool Selectable => Enabled && Keyboard;
        }

        public const float SlipHeight = 66f;
        public const float SlipPitch = 81f;
        public const float TabHeight = 54f;
        public const float Pad = 18f;
        public const float ChipSize = 48f;
        /// <summary>The width of a value slip's ◀ value ▶ column, arrows included.</summary>
        public const float ValueColumn = 540f;
        /// <summary>The selected slip's nudge: 2 UI px.</summary>
        public const float NudgeRef = UiMotion.SelectNudgePx * PixelGrid.RefUnitsPerUiPixel;

        private readonly Transform parent;
        private readonly Vector2 anchor, origin;
        private readonly float width;
        private readonly Image window, cursor;
        private readonly Text tabText;
        private readonly List<Slip> slips = new List<Slip>();

        public IReadOnlyList<Slip> Slips => slips;
        /// <summary>The selected slip's index, or -1 when nothing is selectable.</summary>
        public int Selected { get; private set; } = -1;
        public string Title => tabText.text;
        public RectTransform Cursor => cursor.rectTransform;

        /// <param name="origin">The deck's top-left corner (the tab's), in <paramref name="anchor"/>'s frame.</param>
        public CommandDeck(Transform parent, string name, string title, Vector2 anchor, Vector2 origin, float width)
        {
            this.parent = parent;
            this.anchor = anchor;
            this.origin = origin;
            this.width = width;
            var skin = UiSkin.Active;
            var topLeft = new Vector2(0f, 1f);
            window = UiFactory.CreateFrame(parent, name + "Window", anchor, topLeft, origin + new Vector2(0f, -TabHeight * 0.5f),
                new Vector2(width, TabHeight), skin != null ? skin.PanelFelt : null,
                skin != null ? Color.white : UiPalette.Felt);
            var tab = UiFactory.CreateFrame(parent, name + "Tab", anchor, topLeft, origin + new Vector2(Pad * 2f, 0f),
                new Vector2(TabWidth(title), TabHeight), skin != null ? skin.TabCardBack : null,
                skin != null ? Color.white : UiPalette.CardBack, tiled: true);
            tabText = UiFactory.CreateText(tab.transform, "Title", UiType.Heading, TextAnchor.MiddleCenter, UiPalette.GoldLight);
            tabText.text = title.ToUpperInvariant();
            cursor = UiFactory.CreateImage(parent, name + "Cursor", anchor, new Vector2(1f, 0.5f), origin, Vector2.zero, Color.white);
            var frames = skin != null ? skin.CursorClub : null;
            if (frames != null && frames.Length > 0 && frames[0] != null)
            {
                cursor.sprite = frames[0];
                cursor.rectTransform.sizeDelta = new Vector2(frames[0].rect.width, frames[0].rect.height)
                                                 * PixelGrid.RefUnitsPerUiPixel;
                cursor.gameObject.AddComponent<CommandDeckCursor>().Frames = frames;
            }
            else
            {
                cursor.color = UiPalette.Gold;
                cursor.rectTransform.sizeDelta = new Vector2(24f, 24f);
            }
        }

        private static float TabWidth(string title) =>
            PixelGrid.Snap(Mathf.Max(180f, title.Length * 36f + 60f));

        /// <summary>Adds a slip. <paramref name="key"/> is the chip's digit (null: no chip).</summary>
        public Slip Add(string name, string key, string label, Action onActivate, bool withValue = false, bool keyboard = true)
        {
            int index = slips.Count;
            var skin = UiSkin.Active;
            var topLeft = new Vector2(0f, 1f);
            float x = origin.x + Pad * 2f;
            float y = origin.y - TabHeight - Pad - index * SlipPitch;
            float w = width - Pad * 4f;
            var back = UiFactory.CreateFrame(parent, name, anchor, topLeft, new Vector2(x, y), new Vector2(w, SlipHeight),
                skin != null ? skin.SlipFelt : null, skin != null ? Color.white : UiPalette.FeltRaised);
            back.raycastTarget = true;
            var button = back.gameObject.AddComponent<Button>();
            button.targetGraphic = back;
            button.transition = UnityEngine.UI.Selectable.Transition.None; // the deck draws the states itself
            var slip = new Slip
            {
                Name = name, Rect = back.rectTransform, Button = button, Back = back, Keyboard = keyboard,
                OnActivate = onActivate, BaseX = back.rectTransform.anchoredPosition.x,
            };
            button.onClick.AddListener(() => onActivate?.Invoke());
            button.onClick.AddListener(() => UiMotionOffset.For(back).Press());
            var hover = back.gameObject.AddComponent<EventTrigger>();
            var enter = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter };
            enter.callback.AddListener(_ => { if (slip.Selectable) Select(index); });
            hover.triggers.Add(enter);

            // Every label starts after the chip column, chip or not (Pause's Quit has none), so labels line up.
            float labelX = 15f + ChipSize + 18f;
            if (!string.IsNullOrEmpty(key))
            {
                slip.Chip = UiFactory.CreateFrame(back.transform, "Chip", new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                    new Vector2(15f, 0f), new Vector2(ChipSize, ChipSize), skin != null ? skin.ChipKey : null,
                    skin != null ? Color.white : UiPalette.CardBack);
                slip.Key = UiFactory.CreateText(slip.Chip.transform, "Key", UiType.Heading, TextAnchor.MiddleCenter, UiPalette.Ivory);
                slip.Key.text = key;
            }
            var labelRect = UiFactory.CreateRect(back.transform, "LabelArea", new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                new Vector2(labelX, 0f), new Vector2(w - labelX - (withValue ? ValueColumn + 6f : 12f), SlipHeight));
            slip.Label = UiFactory.CreateText(labelRect, "Label", UiType.Heading, TextAnchor.MiddleLeft, UiPalette.Ivory);
            slip.Label.text = label;
            if (withValue) AddValue(slip, skin);

            slips.Add(slip);
            float windowHeight = TabHeight * 0.5f + Pad + slips.Count * SlipPitch + Pad - (SlipPitch - SlipHeight);
            window.rectTransform.sizeDelta = PixelGrid.Snap(new Vector2(width, windowHeight));
            cursor.transform.SetAsLastSibling();
            if (Selected < 0 && slip.Selectable) Selected = index;
            Redraw();
            return slip;
        }

        private static void AddValue(Slip slip, UiSkin skin)
        {
            var right = new Vector2(1f, 0.5f);
            slip.Next = IconButton(slip.Back.transform, "Next", right, new Vector2(-15f, 0f),
                skin != null ? skin.IconTriRight : null, ">");
            var valueRect = UiFactory.CreateRect(slip.Back.transform, "ValueArea", right, right, new Vector2(-66f, 0f),
                new Vector2(ValueColumn - 2f * 66f, SlipHeight));
            slip.Value = UiFactory.CreateText(valueRect, "Value", UiType.Heading, TextAnchor.MiddleCenter, UiPalette.Gold);
            slip.Prev = IconButton(slip.Back.transform, "Prev", right, new Vector2(-(ValueColumn - 66f), 0f),
                skin != null ? skin.IconTriLeft : null, "<");
        }

        /// <summary>A small arrow button: the icon sprite at 3 UI px per sprite px, or a text arrow without a skin.</summary>
        private static Button IconButton(Transform parent, string name, Vector2 anchor, Vector2 position, Sprite icon, string fallback)
        {
            var hit = UiFactory.CreateImage(parent, name, anchor, new Vector2(1f, 0.5f), position, new Vector2(48f, 54f),
                new Color(0f, 0f, 0f, 0f));
            hit.raycastTarget = true;
            var button = hit.gameObject.AddComponent<Button>();
            button.targetGraphic = hit;
            button.transition = UnityEngine.UI.Selectable.Transition.None;
            if (icon != null)
            {
                var image = UiFactory.CreateImage(hit.transform, "Icon", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                    Vector2.zero, new Vector2(icon.rect.width, icon.rect.height) * PixelGrid.RefUnitsPerUiPixel, UiPalette.Gold);
                image.sprite = icon;
            }
            else UiFactory.CreateText(hit.transform, "Arrow", UiType.Heading, TextAnchor.MiddleCenter, UiPalette.Gold).text = fallback;
            return button;
        }

        /// <summary>The slips' rects, top to bottom (what the deal-in moves).</summary>
        public List<RectTransform> SlipRects()
        {
            var rects = new List<RectTransform>(slips.Count);
            foreach (var slip in slips) rects.Add(slip.Rect);
            return rects;
        }

        /// <summary>Selects the first selectable slip (the deck always opens there).</summary>
        public void SelectFirst() => SelectFrom(0, +1, includeStart: true);

        /// <summary>Selects slip <paramref name="index"/> if it is selectable.</summary>
        public void Select(int index)
        {
            if (index < 0 || index >= slips.Count || !slips[index].Selectable) return;
            Selected = index;
            Redraw();
        }

        /// <summary>Moves the selection by <paramref name="delta"/>, wrapping and skipping slips that can't be selected.</summary>
        public void Navigate(int delta)
        {
            if (delta == 0 || slips.Count == 0) return;
            SelectFrom(Selected < 0 ? 0 : Selected, Math.Sign(delta), includeStart: Selected < 0);
        }

        /// <summary>Activates the selected slip. Returns false when nothing is selected.</summary>
        public bool Activate()
        {
            if (Selected < 0 || !slips[Selected].Selectable) return false;
            UiMotionOffset.For(slips[Selected].Rect).Press();
            slips[Selected].OnActivate?.Invoke();
            return true;
        }

        /// <summary>Enables or disables a slip (and its arrows); a disabled selected slip passes the selection on.</summary>
        public void SetEnabled(int index, bool enabled)
        {
            var slip = slips[index];
            slip.Button.interactable = enabled;
            if (slip.Prev != null) slip.Prev.interactable = enabled;
            if (slip.Next != null) slip.Next.interactable = enabled;
            if (!enabled && Selected == index) Navigate(+1);
            if (Selected >= 0 && !slips[Selected].Selectable) Selected = -1;
            if (Selected < 0) SelectFirst();
            Redraw();
        }

        private void SelectFrom(int start, int step, bool includeStart)
        {
            int n = slips.Count;
            for (int i = includeStart ? 0 : 1; i <= n; i++)
            {
                int index = ((start + step * i) % n + n) % n;
                if (!slips[index].Selectable) continue;
                Selected = index;
                Redraw();
                return;
            }
            Selected = -1;
            Redraw();
        }

        /// <summary>Draws every slip's state and puts the cursor beside the selected one.</summary>
        public void Redraw()
        {
            var skin = UiSkin.Active;
            var greyed = new Color(UiPalette.MutedOnFelt.r * 0.8f, UiPalette.MutedOnFelt.g * 0.8f, UiPalette.MutedOnFelt.b * 0.8f, 1f);
            for (int i = 0; i < slips.Count; i++)
            {
                var slip = slips[i];
                bool selected = i == Selected;
                bool enabled = slip.Enabled;
                if (skin != null) slip.Back.sprite = selected ? skin.SlipIvory : skin.SlipFelt;
                slip.Back.color = skin != null
                    ? (enabled ? Color.white : new Color(0.7f, 0.7f, 0.7f, 1f))
                    : (selected ? UiPalette.Ivory : UiPalette.FeltRaised);
                var pos = slip.Rect.anchoredPosition;
                slip.Rect.anchoredPosition = new Vector2(slip.BaseX + (selected ? NudgeRef : 0f), pos.y);
                var textColor = selected ? UiPalette.Ink : enabled ? UiPalette.Ivory : greyed;
                slip.Label.color = textColor;
                if (selected) UiFactory.NoShadow(slip.Label);
                else UiFactory.HardShadow(slip.Label);
                if (slip.Value != null)
                {
                    slip.Value.color = selected ? UiPalette.Oxblood : enabled ? UiPalette.Gold : greyed;
                    if (selected) UiFactory.NoShadow(slip.Value);
                    else UiFactory.HardShadow(slip.Value);
                }
            }
            bool show = Selected >= 0;
            cursor.gameObject.SetActive(show);
            if (!show) return;
            var target = slips[Selected].Rect;
            cursor.rectTransform.anchoredPosition = PixelGrid.Snap(new Vector2(target.anchoredPosition.x - 9f,
                target.anchoredPosition.y - SlipHeight * 0.5f));
        }
    }

    /// <summary>Bobs the command-deck cursor between its two frames at a stepped 4 fps, on unscaled time (Pause runs at 0).</summary>
    public sealed class CommandDeckCursor : MonoBehaviour
    {
        public const float Fps = 4f;
        public Sprite[] Frames;
        private Image image;

        private void Awake() => image = GetComponent<Image>();

        private void Update()
        {
            if (image == null || Frames == null || Frames.Length < 2) return;
            int frame = UiMotion.Enabled ? (int)(Time.unscaledTime * Fps) % 2 : 0;
            var sprite = Frames[frame];
            if (sprite != null && image.sprite != sprite) image.sprite = sprite;
        }
    }
}
