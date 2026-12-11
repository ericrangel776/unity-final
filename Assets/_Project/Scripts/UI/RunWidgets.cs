using System;
using UnityEngine;
using UnityEngine.UI;

namespace DeckArpg.UI
{
    /// <summary>
    /// A clickable option on a run screen, drawn as a Full <see cref="CardFaceView"/>. Its texts map onto the face:
    /// Badge = corner value, BadgeLabel = what the value means (rarity, INTENSITY...), Title = name bar, Body = rules,
    /// Footer = footer, Hotkey = key chip. Every run screen uses these, so tests read the same fields everywhere.
    /// </summary>
    public sealed class OptionTile
    {
        public RectTransform Rect;
        public Button Button;
        public Image Back;
        public CardFaceView Face;
        public Text Hotkey, Badge, BadgeLabel, Title, Body, Footer;

        public bool Visible => Rect.gameObject.activeSelf;
        public bool Interactable => Button.interactable;

        public void SetVisible(bool visible)
        {
            if (Rect.gameObject.activeSelf != visible) Rect.gameObject.SetActive(visible);
        }
    }

    /// <summary>
    /// Widget builders for the run screens (on top of <see cref="UiFactory"/>), in the M5.9 House-table style: buttons
    /// and tiles are framed plates, headings gold, long text and hints in the body font.
    /// </summary>
    internal static class RunWidgets
    {
        public static readonly Color ButtonColor = UiPalette.FeltRaised;
        public static readonly Color Muted = UiPalette.MutedOnFelt;
        public static readonly Color Gold = UiPalette.Gold;
        public static readonly Color CellColor = UiPalette.FeltLine;

        /// <summary>
        /// Layout bands in the 1920x1080 reference. The HUD strip owns the top ~140 px; the combat HUD is hidden while a
        /// screen is open, so the bottom is free. Top-anchored: header, subheader, prompt. Bottom-anchored: feedback,
        /// buttons, key hint.
        /// </summary>
        public const float HeaderY = -175f, SubheaderY = -232f, PromptY = -280f;
        public const float FeedbackY = 205f, ButtonY = 115f, HintY = 60f;
        public static readonly Color Warning = new Color(1f, 0.45f, 0.4f);

        /// <summary>A text label in its own rect, so it can be placed inside a parent.</summary>
        public static Text Label(Transform parent, string name, Vector2 anchor, Vector2 pivot, Vector2 position,
            Vector2 size, int fontSize, TextAnchor alignment, Color color, bool wrap = false)
        {
            var rect = UiFactory.CreateRect(parent, name, anchor, pivot, position, size);
            var text = UiFactory.CreateText(rect, name + "Text", fontSize, alignment, color);
            if (wrap)
            {
                text.horizontalOverflow = HorizontalWrapMode.Wrap;
                UiFactory.UseBody(text, fontSize); // long text reads in the body font
            }
            return text;
        }

        /// <summary>A plain text button (Continue, Leave, Skip...).</summary>
        public static Button TextButton(Transform parent, string name, Vector2 anchor, Vector2 pivot, Vector2 position,
            Vector2 size, string label, Action onClick, out Text labelText) =>
            TextButton(parent, name, anchor, pivot, position, size, label, onClick, out labelText, ButtonColor);

        public static Button TextButton(Transform parent, string name, Vector2 anchor, Vector2 pivot, Vector2 position,
            Vector2 size, string label, Action onClick, out Text labelText, Color color)
        {
            var image = UiFactory.CreateFrame(parent, name, anchor, pivot, position, size, Plate, Color.white); // tinted below
            image.raycastTarget = true;
            var button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.colors = Tint(color);
            if (onClick != null) button.onClick.AddListener(() => onClick());
            button.onClick.AddListener(() => UiMotionOffset.For(image).Press());
            labelText = UiFactory.CreateText(image.transform, "Label", 26, TextAnchor.MiddleCenter, Color.white);
            labelText.text = label;
            return button;
        }

        /// <summary>A card-shaped option. <paramref name="onClick"/> gets the same call as the matching number key.</summary>
        /// <summary>A Full card face (<see cref="CardFaceView.FullRefSize"/>) as a button.</summary>
        public static OptionTile Tile(Transform parent, string name, Vector2 position, Action onClick)
        {
            var face = CardFaceView.Create(parent, name, CardFaceView.FaceSize.Full, new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f), position);
            var tile = new OptionTile
            {
                Face = face, Back = face.Back, Rect = face.Rect, Hotkey = face.Hotkey, Badge = face.Value,
                BadgeLabel = face.Label, Title = face.Title, Body = face.Rules, Footer = face.Footer,
            };
            tile.Back.raycastTarget = true;
            tile.Button = tile.Back.gameObject.AddComponent<Button>();
            tile.Button.targetGraphic = tile.Back;
            tile.Button.colors = FaceTint;
            if (onClick != null) tile.Button.onClick.AddListener(() => onClick());
            // Motion (docs/specs/m5.9-step7-ship.md): the face lifts 2 UI px on hover and dips 1 UI px on a click.
            var rect = tile.Rect;
            tile.Button.onClick.AddListener(() => UiMotionOffset.For(rect).Press());
            var hover = tile.Back.gameObject.AddComponent<UnityEngine.EventSystems.EventTrigger>();
            var enter = new UnityEngine.EventSystems.EventTrigger.Entry { eventID = UnityEngine.EventSystems.EventTriggerType.PointerEnter };
            enter.callback.AddListener(_ => { if (tile.Button.interactable) UiMotionOffset.For(rect).SetLifted(true); });
            var exit = new UnityEngine.EventSystems.EventTrigger.Entry { eventID = UnityEngine.EventSystems.EventTriggerType.PointerExit };
            exit.callback.AddListener(_ => UiMotionOffset.For(rect).SetLifted(false));
            hover.triggers.Add(enter);
            hover.triggers.Add(exit);
            return tile;
        }

        /// <summary>The ivory face's button tint: white at rest, darker when pressed, greyed when disabled.</summary>
        private static ColorBlock FaceTint
        {
            get
            {
                var colors = Tint(Color.white);
                colors.disabledColor = new Color(0.5f, 0.5f, 0.5f, 1f);
                return colors;
            }
        }

        /// <summary>Shows a card on a tile's face (draft and shop show cards alike).</summary>
        public static void ShowCard(OptionTile tile, Core.CardData card, int upgrade = 0) => tile.Face.ShowCard(card, upgrade);

        /// <summary>Clears a tile to a plain token face in <paramref name="color"/> (relics, Forge, Rest, Map Cards).</summary>
        public static void Paint(OptionTile tile, Color color)
        {
            tile.Face.Clear();
            tile.Face.SetFrame(color);
        }

        /// <summary>
        /// A felt HUD plate (the tintable frame in <see cref="UiPalette.Felt"/> at <see cref="UiPalette.PlateAlpha"/>),
        /// so no HUD text sits loose on the world.
        /// </summary>
        public static Image HudPlate(Transform parent, string name, Vector2 anchor, Vector2 pivot, Vector2 position,
            Vector2 size, float alpha = UiPalette.PlateAlpha) =>
            UiFactory.CreateFrame(parent, name, anchor, pivot, position, size, Plate, UiPalette.WithAlpha(UiPalette.Felt, alpha));

        /// <summary>The white, tintable frame plate (ink edge, grey bevel), or null without a skin.</summary>
        private static Sprite Plate => UiSkin.Active != null ? UiSkin.Active.PlateTint : null;

        internal static ColorBlock Tint(Color color)
        {
            var colors = ColorBlock.defaultColorBlock;
            colors.normalColor = color;
            colors.highlightedColor = Color.Lerp(color, Color.white, 0.25f);
            colors.pressedColor = Color.Lerp(color, Color.black, 0.2f);
            colors.selectedColor = color;
            colors.disabledColor = Color.Lerp(color, new Color(0.15f, 0.15f, 0.15f, 1f), 0.7f);
            colors.fadeDuration = 0.05f;
            return colors;
        }

        /// <summary>The screen title band at the top of a run screen (below the HUD strip).</summary>
        public static Text Header(Transform root, string name)
        {
            return Label(root, name, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, HeaderY),
                new Vector2(1600f, 60f), 44, TextAnchor.MiddleCenter, Gold);
        }

        /// <summary>The key-hint line at the bottom of a run screen.</summary>
        public static Text Hint(Transform root)
        {
            var hint = Label(root, "Hint", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, HintY),
                new Vector2(1600f, 36f), 22, TextAnchor.MiddleCenter, Muted);
            UiFactory.UseBody(hint, 22);
            return hint;
        }
    }
}
