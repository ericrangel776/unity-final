using DeckArpg.Core;
using DeckArpg.Gameplay;
using UnityEngine;
using UnityEngine.UI;

namespace DeckArpg.UI
{
    /// <summary>
    /// The shared card face (docs/specs/m5.9-ui-brand.md, "Card faces"), in three sizes. Full: ivory stock with a corner
    /// value, an art window, a name bar in the frame colour, rules text, the rarity spade and collector number, and a
    /// footer. Hand (and the smaller Parry): the element colour fills the field inside a 3-px ivory border, with a big
    /// value, a short name and a hotkey chip. Chip: the frame colour and the value. Every size can carry the Premium
    /// foil (a stepped hatch sweeping across inside a <see cref="RectMask2D"/>, no shader) and show the card back
    /// (burned). Layout is in UI pixels (1 UI px = <see cref="PixelGrid.RefUnitsPerUiPixel"/> reference units).
    /// </summary>
    public sealed class CardFaceView : MonoBehaviour
    {
        public enum FaceSize { Full, Hand, Parry, Chip }

        public static readonly Vector2Int FullPx = new Vector2Int(112, 148);
        public static readonly Vector2Int HandPx = new Vector2Int(44, 60);
        public static readonly Vector2Int ParryPx = new Vector2Int(34, 46);
        public static readonly Vector2Int ChipPx = new Vector2Int(16, 22);
        /// <summary>A Full face's size in reference units (336x444).</summary>
        public static Vector2 FullRefSize => (Vector2)FullPx * PixelGrid.RefUnitsPerUiPixel;

        /// <summary>The foil sweeps once every this many seconds (unscaled), taking <see cref="FoilSweepSeconds"/>.</summary>
        public const float FoilCycleSeconds = 2f;
        public const float FoilSweepSeconds = 0.5f;
        /// <summary>The foil strip's width and its step, in UI px.</summary>
        public const int FoilWidthPx = 24, FoilStepPx = 4;

        // Full layout, UI px from the top left.
        private const int ArtX = 6, ArtY = 6, ArtW = 100, ArtH = 34;
        private const int BarX = 4, BarY = 42, BarW = 104, BarH = 13, BarTwoLineH = 22;
        private const int RulesX = 7, RulesY = 58, RulesW = 98, RulesBottom = 128;
        private const int FooterY = 128, BottomY = 138, CornerMinW = 18;
        /// <summary>Rules lines are 9 UI px apart (Silkscreen's own line is 11).</summary>
        private const float RulesLineSpacing = 9f / 11f;

        private static int K => PixelGrid.RefUnitsPerUiPixel;

        public FaceSize Size { get; private set; }
        public RectTransform Rect { get; private set; }
        /// <summary>The face's base image: the ivory stock (Full), the field (Hand, Parry) or the chip.</summary>
        public Image Back { get; private set; }
        /// <summary>The element colour: the art window's field (Full), the whole inner field (Hand), the chip itself.</summary>
        public Image Field { get; private set; }
        public Image Art { get; private set; }
        public Image NameBar { get; private set; }
        public Image Mark { get; private set; }
        public Image Suit { get; private set; }
        public Image HotkeyChip { get; private set; }
        /// <summary>The ivory notch behind the corner value (Full only); it widens to fit "+3" or "20%".</summary>
        public Image Corner { get; private set; }

        /// <summary>The corner value (OptionTile.Badge). Empty for the Blank.</summary>
        public Text Value { get; private set; }
        /// <summary>The bottom-right copy of <see cref="Value"/> (Full only).</summary>
        public Text MirrorValue { get; private set; }
        /// <summary>What the corner value means: the rarity letter on a card, INTENSITY on a Map Card (OptionTile.BadgeLabel).</summary>
        public Text Label { get; private set; }
        public Text Title { get; private set; }
        public Text Rules { get; private set; }
        public Text Footer { get; private set; }
        public Text Hotkey { get; private set; }
        public Text Number { get; private set; }

        /// <summary>The Premium foil's mask; active only on a Premium card.</summary>
        public GameObject Foil { get; private set; }
        public Image FoilStrip { get; private set; }
        /// <summary>The card back, shown over everything while the card is burned.</summary>
        public GameObject CardBack { get; private set; }
        public GameObject Dim { get; private set; }

        public bool Premium => Foil.activeSelf;
        public bool Burned => CardBack.activeSelf;
        public Color FrameColor { get; private set; }

        private string laidOutTitle;
        private string laidOutValue;
        private string laidOutHandValue;
        /// <summary>True while the face shows a card: its corner notch stays even when empty (the Blank).</summary>
        private bool showingCard;

        public static Vector2Int PixelSize(FaceSize size)
        {
            switch (size)
            {
                case FaceSize.Hand: return HandPx;
                case FaceSize.Parry: return ParryPx;
                case FaceSize.Chip: return ChipPx;
                default: return FullPx;
            }
        }

        /// <summary>Builds a face of <paramref name="size"/> under <paramref name="parent"/>.</summary>
        public static CardFaceView Create(Transform parent, string name, FaceSize size, Vector2 anchor, Vector2 pivot,
            Vector2 position)
        {
            var px = PixelSize(size);
            var skin = UiSkin.Active;
            Image back;
            switch (size)
            {
                case FaceSize.Full:
                    back = UiFactory.CreateFrame(parent, name, anchor, pivot, position, (Vector2)px * K,
                        skin != null ? skin.CardFull : null, skin != null ? Color.white : UiPalette.Ivory);
                    break;
                case FaceSize.Chip:
                    back = UiFactory.CreateFrame(parent, name, anchor, pivot, position, (Vector2)px * K,
                        skin != null ? skin.CardChip : null, Color.white);
                    break;
                default:
                    back = UiFactory.CreateImage(parent, name, anchor, pivot, position, (Vector2)px * K, UiPalette.Ivory);
                    break;
            }
            var face = back.gameObject.AddComponent<CardFaceView>();
            face.Size = size;
            face.Back = back;
            face.Rect = back.rectTransform;
            face.Build(skin);
            face.Clear();
            return face;
        }

        private void Build(UiSkin skin)
        {
            switch (Size)
            {
                case FaceSize.Full: BuildFull(skin); break;
                case FaceSize.Chip: BuildChip(); break;
                default: BuildHand(skin); break;
            }
            BuildOverlays(skin);
        }

        // ---- building ----

        private RectTransform Box(Transform parent, string name, int x, int y, int w, int h) =>
            UiFactory.CreateRect(parent, name, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(x * K, -y * K),
                new Vector2(w * K, h * K));

        private Image BoxImage(Transform parent, string name, int x, int y, int w, int h, Color color)
        {
            var image = Box(parent, name, x, y, w, h).gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        private Text BoxText(Transform parent, string name, int x, int y, int w, int h, int size, TextAnchor align,
            Color color, bool shadow = false)
        {
            var text = UiFactory.CreateText(Box(parent, name, x, y, w, h), name + "Text", size, align, color);
            if (!shadow) UiFactory.NoShadow(text);
            return text;
        }

        private void BuildFull(UiSkin skin)
        {
            var root = Rect;
            var px = FullPx;
            // Art window: a 1-px ink edge around the field.
            BoxImage(root, "ArtEdge", ArtX - 1, ArtY - 1, ArtW + 2, ArtH + 2, UiPalette.Ink);
            Field = BoxImage(root, "Field", ArtX, ArtY, ArtW, ArtH, UiPalette.IvoryShade);
            Art = BoxImage(Field.rectTransform, "Art", 0, 0, 32, 32, Color.white);
            var art = Art.rectTransform;
            art.anchorMin = art.anchorMax = art.pivot = new Vector2(0.5f, 0.5f);
            art.anchoredPosition = Vector2.zero;

            // Corner value on an ivory notch over the art window's top left.
            Corner = UiFactory.CreateFrame(root, "Corner", new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(3 * K, -3 * K), new Vector2(CornerMinW * K, 20 * K), skin != null ? skin.CardChip : null,
                UiPalette.Ivory);
            Value = BoxText(Corner.rectTransform, "Value", 0, 0, CornerMinW, 20, UiType.Heading, TextAnchor.MiddleCenter,
                UiPalette.Ink);

            HotkeyChip = UiFactory.CreateFrame(root, "HotkeyChip", new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(84 * K, -3 * K), new Vector2(24 * K, 11 * K), skin != null ? skin.ChipKey : null,
                skin != null ? Color.white : UiPalette.CardBack);
            Hotkey = BoxText(HotkeyChip.rectTransform, "Hotkey", 0, 0, 24, 11, UiType.Caption, TextAnchor.MiddleCenter,
                UiPalette.Ivory);

            NameBar = UiFactory.CreateFrame(root, "NameBar", new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(BarX * K, -BarY * K), new Vector2(BarW * K, BarH * K), skin != null ? skin.CardChip : null,
                Color.white);
            Title = BoxText(NameBar.rectTransform, "Title", 3, 1, BarW - 14, BarH - 2, UiType.Caption,
                TextAnchor.MiddleLeft, UiPalette.Ink);
            Title.horizontalOverflow = HorizontalWrapMode.Wrap;
            Title.lineSpacing = RulesLineSpacing;
            Mark = BoxImage(NameBar.rectTransform, "Mark", BarW - 10, 3, 7, 7, UiPalette.Ink);

            Rules = BoxText(root, "Rules", RulesX, RulesY, RulesW, RulesBottom - RulesY, UiType.Caption,
                TextAnchor.UpperCenter, UiPalette.Ink);
            Rules.horizontalOverflow = HorizontalWrapMode.Wrap;
            Rules.lineSpacing = RulesLineSpacing;

            Footer = BoxText(root, "Footer", 4, FooterY, px.x - 8, 9, UiType.Caption, TextAnchor.MiddleCenter,
                UiPalette.Ink);
            Suit = BoxImage(root, "Suit", 6, BottomY, 7, 7, UiPalette.RarityCommon);
            // A card's row: spade, rarity letter, "014/033", mirrored value. A token's: its label, right-aligned.
            Number = BoxText(root, "Number", 23, BottomY - 1, 40, 9, UiType.Caption, TextAnchor.MiddleLeft, UiPalette.Ink);
            Label = BoxText(root, "Label", 6, BottomY - 1, 101, 9, UiType.Caption, TextAnchor.MiddleRight, UiPalette.Ink);
            MirrorValue = BoxText(root, "MirrorValue", 99, BottomY - 1, 9, 9, UiType.Caption, TextAnchor.MiddleRight,
                UiPalette.Ink);
            if (skin != null) Suit.sprite = skin.SuitRarity;
        }

        private void BuildHand(UiSkin skin)
        {
            var px = PixelSize(Size);
            bool parry = Size == FaceSize.Parry;
            Back.color = Color.clear; // the field and the frame draw the face
            Field = BoxImage(Rect, "Field", 1, 1, px.x - 2, px.y - 2, UiPalette.IvoryShade);
            var frame = UiFactory.CreateFrame(Rect, "Frame", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, (Vector2)px * K, skin != null ? skin.CardHand : null, skin != null ? Color.white : Color.clear);
            frame.raycastTarget = false;
            int valueH = parry ? 20 : 34;
            Value = BoxText(Rect, "Value", 4, 8, px.x - 8, valueH, parry ? UiType.Heading : UiType.CardValue,
                TextAnchor.MiddleCenter, UiPalette.Ivory);
            InkOutline(Value);
            Title = BoxText(Rect, "Title", 1, px.y - 14, px.x - 2, 9, UiType.Caption, TextAnchor.MiddleCenter,
                UiPalette.Ivory);
            Title.horizontalOverflow = HorizontalWrapMode.Wrap;
            Title.lineSpacing = RulesLineSpacing;
            InkOutline(Title);
            HotkeyChip = UiFactory.CreateFrame(Rect, "HotkeyChip", new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(-2 * K, 2 * K), new Vector2(12 * K, 11 * K), skin != null ? skin.ChipKey : null,
                skin != null ? Color.white : UiPalette.CardBack);
            Hotkey = BoxText(HotkeyChip.rectTransform, "Hotkey", 0, 0, 12, 11, UiType.Caption, TextAnchor.MiddleCenter,
                UiPalette.Ivory);
        }

        private void BuildChip()
        {
            Field = Back;
            Value = BoxText(Rect, "Value", 0, 0, ChipPx.x, ChipPx.y, UiType.Caption, TextAnchor.MiddleCenter, UiPalette.Ink);
        }

        private void BuildOverlays(UiSkin skin)
        {
            var px = PixelSize(Size);
            int inset = Size == FaceSize.Chip ? 1 : 2;
            var mask = Box(Rect, "Foil", inset, inset, px.x - 2 * inset, px.y - 2 * inset);
            mask.gameObject.AddComponent<RectMask2D>();
            Foil = mask.gameObject;
            FoilStrip = BoxImage(mask, "FoilStrip", 0, 0, FoilWidthPx, px.y, Color.white);
            if (skin != null && skin.FoilBand != null && skin.FoilBand.Length > 0)
                UiFactory.ApplyFrame(FoilStrip, skin.FoilBand[0], tiled: true);
            else FoilStrip.color = new Color(1f, 1f, 1f, 0.35f);

            Dim = BoxImage(Rect, "FaceDim", 0, 0, px.x, px.y, UiPalette.WithAlpha(UiPalette.Felt, 0.55f)).gameObject;

            var back = UiFactory.CreateFrame(Rect, "CardBack", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, (Vector2)px * K, skin != null ? skin.CardBack : null,
                skin != null ? Color.white : UiPalette.CardBack, tiled: true);
            back.raycastTarget = false;
            CardBack = back.gameObject;
        }

        private static void InkOutline(Text text)
        {
            UiFactory.ReadableOutline(text, 0f);
            text.GetComponent<Outline>().effectColor = UiPalette.Ink;
        }

        // ---- showing ----

        /// <summary>
        /// Resets the face to a plain token: no art, no number or rarity, no foil, not burned or dimmed, and every text
        /// empty except the hotkey (it belongs to the slot, not the card).
        /// </summary>
        public void Clear()
        {
            SetText(Value, "");
            SetText(Label, "");
            SetText(Title, "");
            SetText(Rules, "");
            SetText(Footer, "");
            SetText(Number, "");
            if (Footer != null) Footer.color = UiPalette.Ink;
            if (Suit != null) Suit.gameObject.SetActive(false);
            if (Mark != null) Mark.gameObject.SetActive(false);
            SetArt(null);
            SetPremium(false);
            SetBurned(false);
            SetDimmed(false);
            SetFrame(UiPalette.IvoryShade);
            showingCard = false;
            laidOutValue = null;
            PlaceLabel(false);
        }

        /// <summary>
        /// Sets the frame colour: the name bar and the art field (Full), the field (Hand, Parry), the chip itself. Text on
        /// it switches between ink and ivory, whichever reads.
        /// </summary>
        public void SetFrame(Color color)
        {
            color.a = 1f;
            FrameColor = color;
            var onFrame = TextOn(color);
            if (NameBar != null)
            {
                NameBar.color = color;
                Title.color = onFrame;
                Mark.color = onFrame;
            }
            if (Field != null) Field.color = color;
            if (Size == FaceSize.Chip) Value.color = onFrame;
        }

        /// <summary>The art window's picture (Full only): the card's art, or a shape glyph at integer scale; null hides it.</summary>
        public void SetArt(Sprite sprite, int scale = 2)
        {
            if (Art == null) return;
            Art.sprite = sprite;
            Art.gameObject.SetActive(sprite != null);
            if (sprite == null) return;
            var r = sprite.rect;
            int s = Mathf.Max(1, Mathf.Min(scale, Mathf.FloorToInt(Mathf.Min(ArtW / r.width, ArtH / r.height))));
            Art.rectTransform.sizeDelta = new Vector2(r.width * s * K, r.height * s * K);
        }

        /// <summary>
        /// A Map Card's art window: the room's palette swatch (the place name is the card's name, on the name bar).
        /// </summary>
        public void SetPlace(Color swatch)
        {
            if (Field != null) Field.color = new Color(swatch.r, swatch.g, swatch.b, 1f);
        }

        /// <summary>Shows <paramref name="card"/> with <paramref name="upgrade"/> applied (draft, shop, hand, chips).</summary>
        public void ShowCard(CardData card, int upgrade = 0)
        {
            ShowCard(card, card.IsZeroBreaker ? "" : RunUiText.CardValue(card, upgrade));
            SetText(Rules, RunUiText.CardDetails(card, upgrade));
        }

        /// <summary>Shows <paramref name="card"/> with <paramref name="value"/> in the corner (the Blank's stays empty).</summary>
        public void ShowCard(CardData card, string value)
        {
            Clear();
            SetFrame(FaceColor(card));
            showingCard = true;
            SetText(Value, card.IsZeroBreaker ? "" : value);
            SetText(Title, Size == FaceSize.Full ? card.DisplayName : card.IsZeroBreaker ? "" : RunUiText.HandKind(card));
            SetText(Label, RarityLetter(card.Rarity));
            PlaceLabel(true);
            SetText(Number, CollectorLine(card));
            var skin = UiSkin.Active;
            if (Suit != null)
            {
                Suit.gameObject.SetActive(true);
                Suit.color = UiPalette.RarityColor(card.Rarity);
            }
            int shape = (int)card.Shape;
            if (Mark != null && skin != null && skin.ShapeMarks != null && shape < skin.ShapeMarks.Length && !card.IsZeroBreaker)
            {
                Mark.sprite = skin.ShapeMarks[shape];
                Mark.gameObject.SetActive(Mark.sprite != null);
            }
            Sprite art = card.Art;
            if (art == null && !card.IsZeroBreaker && skin != null && skin.ShapeGlyphs != null && shape < skin.ShapeGlyphs.Length)
                art = skin.ShapeGlyphs[shape];
            SetArt(art);
            SetPremium(card.IsPremium);
        }

        /// <summary>A card's rarity on its face: the spade's colour and this letter beside it.</summary>
        public static string RarityLetter(Rarity rarity) => rarity.ToString().Substring(0, 1);

        /// <summary>
        /// A card's label is its rarity letter beside the spade; a token's (INTENSITY, HEAL, RELIC) sits right-aligned
        /// across the bottom row, where a card has its mirrored value.
        /// </summary>
        private void PlaceLabel(bool card)
        {
            if (Size != FaceSize.Full) return;
            var box = (RectTransform)Label.rectTransform.parent;
            box.anchoredPosition = new Vector2((card ? 15 : 6) * K, -(BottomY - 1) * K);
            box.sizeDelta = new Vector2((card ? 7 : 101) * K, 9 * K);
            Label.alignment = card ? TextAnchor.MiddleLeft : TextAnchor.MiddleRight;
            MirrorValue.gameObject.SetActive(card);
        }

        /// <summary>"014/033" for a card in the player's set, empty for enemy cards.</summary>
        public static string CollectorLine(CardData card) =>
            card.CollectorNumber > 0 ? $"{card.CollectorNumber:000}/{CardData.CollectorSetSize:000}" : "";

        public void SetPremium(bool premium)
        {
            Foil.SetActive(premium);
            if (premium) Step(Time.unscaledTime);
        }

        public void SetBurned(bool burned) => CardBack.SetActive(burned);

        /// <summary>Dims the face (a card the player can't afford stays clickable but looks it).</summary>
        public void SetDimmed(bool dimmed) => Dim.SetActive(dimmed);

        /// <summary>The colour a card's frame takes: its element, the Heal green, or the Blank's white.</summary>
        public static Color FaceColor(CardData card)
        {
            if (card.IsZeroBreaker) return UiPalette.Blank;
            var c = card.IsHeal ? ElementColors.Heal : ElementColors.For(card.Element);
            return new Color(c.r, c.g, c.b, 1f);
        }

        /// <summary>Ink or ivory, whichever reads better on <paramref name="background"/>.</summary>
        public static Color TextOn(Color background) =>
            UiPalette.ContrastRatio(UiPalette.Ink, background) >= UiPalette.ContrastRatio(UiPalette.Ivory, background)
                ? UiPalette.Ink
                : UiPalette.Ivory;

        private static void SetText(Text text, string value)
        {
            if (text != null) text.text = value;
        }

        // ---- per frame ----

        private void LateUpdate()
        {
            if (MirrorValue != null && MirrorValue.text != Value.text) MirrorValue.text = Value.text;
            if (HotkeyChip != null && HotkeyChip.gameObject.activeSelf == string.IsNullOrEmpty(Hotkey.text))
                HotkeyChip.gameObject.SetActive(!string.IsNullOrEmpty(Hotkey.text));
            if (Size == FaceSize.Full && Title.text != laidOutTitle) LayoutTitle();
            else if ((Size == FaceSize.Hand || Size == FaceSize.Parry) && Title.text != laidOutTitle) LayoutHandTitle();
            if (Size == FaceSize.Hand && Value.text != laidOutHandValue) LayoutHandValue();
            if (Corner != null && Value.text != laidOutValue) LayoutCorner();
            if (Foil.activeSelf) Step(Time.unscaledTime);
        }

        /// <summary>
        /// The corner notch fits its value ("+3", "20%") and hides on a token face with nothing in it (relics); a card's
        /// notch stays, so the Blank shows its empty corner.
        /// </summary>
        private void LayoutCorner()
        {
            laidOutValue = Value.text;
            Corner.gameObject.SetActive(showingCard || !string.IsNullOrEmpty(Value.text));
            int w = Mathf.Max(CornerMinW, Mathf.CeilToInt(Value.preferredWidth / K) + 6);
            Corner.rectTransform.sizeDelta = new Vector2(w * K, Corner.rectTransform.sizeDelta.y);
            ((RectTransform)Value.rectTransform.parent).sizeDelta = new Vector2(w * K, 20 * K);
        }

        /// <summary>
        /// A hand face's kind ("Frost Blast") too wide for one line wraps onto two, the box growing upward into the space
        /// under the value.
        /// </summary>
        private void LayoutHandTitle()
        {
            laidOutTitle = Title.text;
            var px = PixelSize(Size);
            bool twoLines = Title.preferredWidth > (px.x - 2) * K;
            var box = (RectTransform)Title.rectTransform.parent;
            int h = twoLines ? 18 : 9;
            box.anchoredPosition = new Vector2(K, -(px.y - 5 - h) * K);
            box.sizeDelta = new Vector2((px.x - 2) * K, h * K);
        }

        /// <summary>A hand value too wide for the big size ("+3" on a Heal card) drops to the heading size.</summary>
        private void LayoutHandValue()
        {
            laidOutHandValue = Value.text;
            var box = (RectTransform)Value.rectTransform.parent;
            Value.fontSize = UiType.CardValue;
            if (Value.preferredWidth > box.sizeDelta.x) Value.fontSize = UiType.Heading;
        }

        /// <summary>
        /// True when the title fits its box: every word fits its width, and it wraps into no more 9-px lines than the
        /// box holds.
        /// </summary>
        public bool TitleFits
        {
            get
            {
                var box = (RectTransform)Title.rectTransform.parent;
                var generator = new TextGenerator();
                var unbounded = Title.GetGenerationSettings(new Vector2(float.MaxValue, float.MaxValue));
                unbounded.horizontalOverflow = HorizontalWrapMode.Overflow;
                foreach (var word in Title.text.Split(' '))
                    if (generator.GetPreferredWidth(word, unbounded) / Title.pixelsPerUnit > box.sizeDelta.x + 0.5f)
                        return false;
                var wrapped = Title.GetGenerationSettings(box.sizeDelta);
                generator.Populate(Title.text, wrapped);
                return generator.lineCount <= Mathf.RoundToInt(box.sizeDelta.y / (9f * K));
            }
        }

        /// <summary>A name too long for one line takes two, and the rules move down to make room.</summary>
        private void LayoutTitle()
        {
            laidOutTitle = Title.text;
            bool twoLines = Title.preferredWidth > (BarW - 14) * K;
            int barH = twoLines ? BarTwoLineH : BarH;
            NameBar.rectTransform.sizeDelta = new Vector2(BarW * K, barH * K);
            Title.rectTransform.parent.GetComponent<RectTransform>().sizeDelta = new Vector2((BarW - 14) * K, (barH - 2) * K);
            int rulesY = RulesY + barH - BarH;
            var rules = (RectTransform)Rules.rectTransform.parent;
            rules.anchoredPosition = new Vector2(RulesX * K, -rulesY * K);
            rules.sizeDelta = new Vector2(RulesW * K, (RulesBottom - rulesY) * K);
        }

        /// <summary>
        /// Places the foil strip for <paramref name="time"/> (unscaled seconds): it steps across the face during the first
        /// <see cref="FoilSweepSeconds"/> of each cycle and waits off the face otherwise. With motion off it rests,
        /// unmoving, across the middle, so a Premium card still reads.
        /// </summary>
        public void Step(float time)
        {
            var px = PixelSize(Size);
            int travel = px.x + FoilWidthPx;
            int x;
            int frame = 0;
            if (!UiMotion.Enabled) x = (px.x - FoilWidthPx) / 2;
            else
            {
                float phase = Mathf.Repeat(time, FoilCycleSeconds);
                if (phase >= FoilSweepSeconds) x = px.x + FoilWidthPx; // parked past the right edge
                else
                {
                    int steps = Mathf.FloorToInt(phase / FoilSweepSeconds * travel / FoilStepPx);
                    x = -FoilWidthPx + steps * FoilStepPx;
                }
                frame = Mathf.FloorToInt(time * UiMotion.LoopFps) % UiSkin.FoilFrameCount;
            }
            FoilStrip.rectTransform.anchoredPosition = new Vector2(x * K, 0f);
            var skin = UiSkin.Active;
            if (skin != null && skin.FoilBand != null && frame < skin.FoilBand.Length && skin.FoilBand[frame] != null)
                FoilStrip.sprite = skin.FoilBand[frame];
        }
    }
}
