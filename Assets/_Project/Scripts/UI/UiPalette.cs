using UnityEngine;

namespace DeckArpg.UI
{
    /// <summary>
    /// The UI colour tokens (docs/specs/m5.9-ui-brand.md, Palette): the only place UI colours are defined. Frames and
    /// panels stay neutral (felt, ivory, gold), so only the element colours and the Heal green are fully saturated.
    /// </summary>
    public static class UiPalette
    {
        /// <summary>Panel base and the screen dim.</summary>
        public static readonly Color Felt = Hex(0x1B1B1F);
        /// <summary>Unselected slots and HUD plates (drawn at <see cref="PlateAlpha"/>).</summary>
        public static readonly Color FeltRaised = Hex(0x26262C);
        /// <summary>Inner rules and empty slots.</summary>
        public static readonly Color FeltLine = Hex(0x3A3A42);
        /// <summary>Card stock, pages and the selected slot.</summary>
        public static readonly Color Ivory = Hex(0xEFE6D2);
        /// <summary>The ivory bevel and shadow side.</summary>
        public static readonly Color IvoryShade = Hex(0xD8CDB4);
        /// <summary>Text and outlines on ivory, and the 1-px pixel outline everywhere.</summary>
        public static readonly Color Ink = Hex(0x2A2238);
        /// <summary>Frames, the cursor, headings on felt, Rare.</summary>
        public static readonly Color Gold = Hex(0xC9A04A);
        /// <summary>The gold highlight pixel and the selected glint.</summary>
        public static readonly Color GoldLight = Hex(0xF0CE74);
        /// <summary>The House card back, hotkey chips and header tabs.</summary>
        public static readonly Color CardBack = Hex(0x5B1F2E);
        /// <summary>The wordmark shadow and confirm accents.</summary>
        public static readonly Color Clubs = Hex(0x1E5A3C);
        /// <summary>Warnings on ivory, the guest book, HP loss.</summary>
        public static readonly Color Oxblood = Hex(0x6E2A2A);
        /// <summary>Hints and secondary text on felt.</summary>
        public static readonly Color MutedOnFelt = Hex(0xA9A196);
        /// <summary>The 0 card only (canon: near-white means the Blank).</summary>
        public static readonly Color Blank = Hex(0xF2F2FF);

        /// <summary>Rarity: Common is stone, Uncommon a deep CRT blue (well away from Ice), Rare is <see cref="Gold"/>.</summary>
        public static readonly Color RarityCommon = Hex(0x8C8578);
        public static readonly Color RarityUncommon = Hex(0x3D4A94);
        public static Color RarityRare => Gold;

        /// <summary>A rarity's colour: the spade on a card face, rarity labels.</summary>
        public static Color RarityColor(Core.Rarity rarity)
        {
            switch (rarity)
            {
                case Core.Rarity.Uncommon: return RarityUncommon;
                case Core.Rarity.Rare: return RarityRare;
                default: return RarityCommon;
            }
        }

        /// <summary>Map Card families, shown as the frame band on an ivory face (Green is darker than Heal).</summary>
        public static readonly Color FamilyRed = Hex(0xA23A34);
        public static readonly Color FamilyGreen = Hex(0x3F7A4A);
        public static readonly Color FamilyBlue = Hex(0x3D4A94);

        /// <summary>The screen dim's opacity over the world, and the lighter one on the title.</summary>
        public const float DimAlpha = 0.8f;
        public const float TitleDimAlpha = 0.7f;
        /// <summary>HUD plates: <see cref="FeltRaised"/> at this opacity (readability rule 1 asks for at least 85%).</summary>
        public const float PlateAlpha = 0.9f;
        /// <summary>Readability rule 1: the least opacity of a felt plate that HUD text may sit on.</summary>
        public const float ReadablePlateAlpha = 0.85f;

        /// <summary>Contrast targets: body text, and large numbers and headings.</summary>
        public const float BodyContrast = 4.5f;
        public const float LargeContrast = 3f;

        /// <summary>A text colour on a plate colour, and whether it is body text (or only large text).</summary>
        public readonly struct Pairing
        {
            public readonly string Name;
            public readonly Color Text;
            public readonly Color Plate;
            public readonly bool Body;

            public Pairing(string name, Color text, Color plate, bool body)
            {
                Name = name;
                Text = text;
                Plate = plate;
                Body = body;
            }

            public float Target => Body ? BodyContrast : LargeContrast;
        }

        /// <summary>
        /// Every text/plate pair the UI uses (readability rule 2: ink only on ivory, ivory and gold only on felt).
        /// A new pairing goes here, so the contrast test covers it.
        /// </summary>
        public static readonly Pairing[] Pairings =
        {
            new Pairing("Ivory on Felt", Ivory, Felt, true),
            new Pairing("Gold on Felt", Gold, Felt, true),
            new Pairing("GoldLight on Felt", GoldLight, Felt, true),
            new Pairing("MutedOnFelt on Felt", MutedOnFelt, Felt, true),
            new Pairing("Ivory on FeltRaised", Ivory, FeltRaised, true),
            new Pairing("Gold on FeltRaised", Gold, FeltRaised, true),
            new Pairing("MutedOnFelt on FeltRaised", MutedOnFelt, FeltRaised, true),
            new Pairing("Ink on Ivory", Ink, Ivory, true),
            new Pairing("Ink on IvoryShade", Ink, IvoryShade, true),
            new Pairing("Oxblood on Ivory", Oxblood, Ivory, true),
            new Pairing("Ink on Blank", Ink, Blank, true),
            new Pairing("Ivory on CardBack (hotkey chip)", Ivory, CardBack, true),
            new Pairing("GoldLight on CardBack (header tab)", GoldLight, CardBack, true),
            new Pairing("Ivory on Clubs", Ivory, Clubs, true),
            new Pairing("Ivory on FamilyRed band", Ivory, FamilyRed, true),
            new Pairing("Ivory on FamilyBlue band", Ivory, FamilyBlue, true),
            new Pairing("Ivory on FamilyGreen band", Ivory, FamilyGreen, false),
            new Pairing("Ivory on RarityUncommon", Ivory, RarityUncommon, true),
            new Pairing("Ink on RarityCommon", Ink, RarityCommon, false),
            new Pairing("Ink on Gold (Rare)", Ink, Gold, true),
        };

        /// <summary>A colour from a 0xRRGGBB literal, opaque.</summary>
        public static Color Hex(int rgb) =>
            new Color(((rgb >> 16) & 0xFF) / 255f, ((rgb >> 8) & 0xFF) / 255f, (rgb & 0xFF) / 255f, 1f);

        /// <summary>The colour at another opacity.</summary>
        public static Color WithAlpha(Color c, float alpha) => new Color(c.r, c.g, c.b, alpha);

        /// <summary>WCAG relative luminance of an sRGB colour (alpha ignored).</summary>
        public static float Luminance(Color c) =>
            0.2126f * Linear(c.r) + 0.7152f * Linear(c.g) + 0.0722f * Linear(c.b);

        /// <summary>WCAG contrast ratio between two colours, 1 to 21.</summary>
        public static float ContrastRatio(Color a, Color b)
        {
            float la = Luminance(a), lb = Luminance(b);
            return (Mathf.Max(la, lb) + 0.05f) / (Mathf.Min(la, lb) + 0.05f);
        }

        private static float Linear(float v) => v <= 0.04045f ? v / 12.92f : Mathf.Pow((v + 0.055f) / 1.055f, 2.4f);
    }
}
