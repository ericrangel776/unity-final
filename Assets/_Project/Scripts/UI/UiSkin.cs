using System.Collections.Generic;
using UnityEngine;

namespace DeckArpg.UI
{
    /// <summary>
    /// The UI's fonts and frame-kit sprites (docs/specs/m5.9-ui-brand.md). Filled by DeckArpg/Art/Build UI Skin and
    /// loaded from Resources, so no scene needs rewiring. While there is no skin (<see cref="Active"/> is null: the
    /// asset is missing) the UI keeps the built-in font and flat boxes.
    /// </summary>
    [CreateAssetMenu(menuName = "DeckArpg/UI Skin", fileName = "UiSkin")]
    public sealed class UiSkin : ScriptableObject
    {
        public const string ResourcePath = "UiSkin";

        [Tooltip("Headings, card values, HUD numbers, buttons (Silkscreen, 8 px grid).")]
        [SerializeField] private Font displayFont;
        [Tooltip("Rules text, How to Play, Credits, story text, hints (Pixel Operator, 16 px grid).")]
        [SerializeField] private Font bodyFont;

        [Header("Frames (9-sliced, drawn at 1 sprite px = 1 UI px)")]
        [SerializeField] private Sprite panelFelt;
        [SerializeField] private Sprite pageIvory;
        [SerializeField] private Sprite slipFelt;
        [SerializeField] private Sprite slipIvory;
        [Tooltip("Tiled centre: the card-back lattice repeats instead of stretching.")]
        [SerializeField] private Sprite tabCardBack;
        [SerializeField] private Sprite chipKey;
        [Tooltip("White, tinted per use (buttons, plain tiles).")]
        [SerializeField] private Sprite plateTint;

        [Header("Cursor and icons")]
        [Tooltip("The Clubs cursor's two bob frames.")]
        [SerializeField] private Sprite[] cursorClub = new Sprite[2];
        [SerializeField] private Sprite iconArrowRight;
        [SerializeField] private Sprite iconTriLeft;
        [SerializeField] private Sprite iconTriRight;
        [SerializeField] private Sprite iconPipFull;
        [SerializeField] private Sprite iconPipEmpty;
        [SerializeField] private Sprite iconEllipsisV;
        [SerializeField] private Sprite iconTimes;

        [Header("Title")]
        [Tooltip("The pixel wordmark (ArtSource/tools/wordmark.py), drawn at 3x on the title.")]
        [SerializeField] private Sprite wordmark;
        [Tooltip("The title fan, left to right: the 9 with the bell, the cracked Belfry, the red 0.")]
        [SerializeField] private Sprite[] titleCards = new Sprite[TitleCardCount];

        [Header("Card faces")]
        [Tooltip("Ivory stock with a gold inner frame (Full faces).")]
        [SerializeField] private Sprite cardFull;
        [Tooltip("A 3-px ivory border around a clear centre: the element field shows through (Hand faces).")]
        [SerializeField] private Sprite cardHand;
        [Tooltip("White, tinted to the frame colour (Chip faces).")]
        [SerializeField] private Sprite cardChip;
        [Tooltip("The House back, shown for burned cards. Tiled centre.")]
        [SerializeField] private Sprite cardBack;
        [Tooltip("The Premium foil sweep's four frames (tiled hatch).")]
        [SerializeField] private Sprite[] foilBand = new Sprite[FoilFrameCount];
        [Tooltip("16-px art-window glyphs in CardShape order: Strike, Throw, Arcana.")]
        [SerializeField] private Sprite[] shapeGlyphs = new Sprite[ShapeCount];
        [Tooltip("7-px white name-bar marks in CardShape order, tinted to the bar text.")]
        [SerializeField] private Sprite[] shapeMarks = new Sprite[ShapeCount];
        [Tooltip("The rarity spade, white, tinted by rarity.")]
        [SerializeField] private Sprite suitRarity;

        private static UiSkin loaded;
        private static bool triedLoad;

        public Font DisplayFont { get => displayFont; set => displayFont = value; }
        public Font BodyFont { get => bodyFont; set => bodyFont = value; }
        public Sprite PanelFelt { get => panelFelt; set => panelFelt = value; }
        public Sprite PageIvory { get => pageIvory; set => pageIvory = value; }
        public Sprite SlipFelt { get => slipFelt; set => slipFelt = value; }
        public Sprite SlipIvory { get => slipIvory; set => slipIvory = value; }
        public Sprite TabCardBack { get => tabCardBack; set => tabCardBack = value; }
        public Sprite ChipKey { get => chipKey; set => chipKey = value; }
        public Sprite PlateTint { get => plateTint; set => plateTint = value; }
        public Sprite[] CursorClub { get => cursorClub; set => cursorClub = value; }
        public Sprite IconArrowRight { get => iconArrowRight; set => iconArrowRight = value; }
        public Sprite IconTriLeft { get => iconTriLeft; set => iconTriLeft = value; }
        public Sprite IconTriRight { get => iconTriRight; set => iconTriRight = value; }
        public Sprite IconPipFull { get => iconPipFull; set => iconPipFull = value; }
        public Sprite IconPipEmpty { get => iconPipEmpty; set => iconPipEmpty = value; }
        public Sprite IconEllipsisV { get => iconEllipsisV; set => iconEllipsisV = value; }
        public Sprite IconTimes { get => iconTimes; set => iconTimes = value; }
        public const int TitleCardCount = 3;
        public Sprite Wordmark { get => wordmark; set => wordmark = value; }
        public Sprite[] TitleCards { get => titleCards; set => titleCards = value; }
        public const int FoilFrameCount = 4;
        public const int ShapeCount = 3;
        public Sprite CardFull { get => cardFull; set => cardFull = value; }
        public Sprite CardHand { get => cardHand; set => cardHand = value; }
        public Sprite CardChip { get => cardChip; set => cardChip = value; }
        public Sprite CardBack { get => cardBack; set => cardBack = value; }
        public Sprite[] FoilBand { get => foilBand; set => foilBand = value; }
        public Sprite[] ShapeGlyphs { get => shapeGlyphs; set => shapeGlyphs = value; }
        public Sprite[] ShapeMarks { get => shapeMarks; set => shapeMarks = value; }
        public Sprite SuitRarity { get => suitRarity; set => suitRarity = value; }

        /// <summary>The names of the slots that are still empty (the asset guard wants none).</summary>
        public List<string> MissingSlots()
        {
            var missing = new List<string>();
            if (displayFont == null) missing.Add(nameof(displayFont));
            if (bodyFont == null) missing.Add(nameof(bodyFont));
            void Check(Object slot, string name) { if (slot == null) missing.Add(name); }
            Check(panelFelt, nameof(panelFelt));
            Check(pageIvory, nameof(pageIvory));
            Check(slipFelt, nameof(slipFelt));
            Check(slipIvory, nameof(slipIvory));
            Check(tabCardBack, nameof(tabCardBack));
            Check(chipKey, nameof(chipKey));
            Check(plateTint, nameof(plateTint));
            if (cursorClub == null || cursorClub.Length != 2) missing.Add(nameof(cursorClub));
            else for (int i = 0; i < 2; i++) Check(cursorClub[i], $"{nameof(cursorClub)}[{i}]");
            Check(iconArrowRight, nameof(iconArrowRight));
            Check(iconTriLeft, nameof(iconTriLeft));
            Check(iconTriRight, nameof(iconTriRight));
            Check(iconPipFull, nameof(iconPipFull));
            Check(iconPipEmpty, nameof(iconPipEmpty));
            Check(iconEllipsisV, nameof(iconEllipsisV));
            Check(iconTimes, nameof(iconTimes));
            Check(wordmark, nameof(wordmark));
            if (titleCards == null || titleCards.Length != TitleCardCount) missing.Add(nameof(titleCards));
            else for (int i = 0; i < TitleCardCount; i++) Check(titleCards[i], $"{nameof(titleCards)}[{i}]");
            Check(cardFull, nameof(cardFull));
            Check(cardHand, nameof(cardHand));
            Check(cardChip, nameof(cardChip));
            Check(cardBack, nameof(cardBack));
            CheckArray(foilBand, FoilFrameCount, nameof(foilBand));
            CheckArray(shapeGlyphs, ShapeCount, nameof(shapeGlyphs));
            CheckArray(shapeMarks, ShapeCount, nameof(shapeMarks));
            Check(suitRarity, nameof(suitRarity));
            return missing;

            void CheckArray(Sprite[] slots, int count, string name)
            {
                if (slots == null || slots.Length != count) { missing.Add(name); return; }
                for (int i = 0; i < count; i++) Check(slots[i], $"{name}[{i}]");
            }
        }

        /// <summary>Tests: replace the skin. Reset each play session.</summary>
        public static UiSkin Override { get; set; }

        /// <summary>The skin the UI uses, or null when there is none.</summary>
        public static UiSkin Active
        {
            get
            {
                if (Override != null) return Override;
                if (!triedLoad)
                {
                    triedLoad = true;
                    loaded = Resources.Load<UiSkin>(ResourcePath);
                }
                return loaded;
            }
        }

        // Domain reload may be disabled: don't keep a destroyed skin or test override across play sessions.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Override = null;
            loaded = null;
            triedLoad = false;
        }
    }
}
