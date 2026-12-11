using DeckArpg.Core;
using DeckArpg.Gameplay;
using DeckArpg.UI;
using NUnit.Framework;
using UnityEngine;

namespace DeckArpg.Tests.EditMode
{
    /// <summary>The UI palette (docs/specs/m5.9-ui-brand.md, Palette): its tokens, contrast and no hue twins.</summary>
    public class UiPaletteTests
    {
        [Test]
        public void EveryTextPlatePairing_ReachesItsContrastTarget()
        {
            Assert.IsNotEmpty(UiPalette.Pairings);
            foreach (var p in UiPalette.Pairings)
            {
                float ratio = UiPalette.ContrastRatio(p.Text, p.Plate);
                Assert.GreaterOrEqual(ratio, p.Target, $"{p.Name}: {ratio:0.00}:1 is under {p.Target}:1.");
            }
        }

        [Test]
        public void ContrastRatio_MatchesWcag_ForBlackOnWhite_AndIsSymmetric()
        {
            Assert.AreEqual(21f, UiPalette.ContrastRatio(Color.black, Color.white), 0.01f);
            Assert.AreEqual(1f, UiPalette.ContrastRatio(UiPalette.Felt, UiPalette.Felt), 0.0001f);
            Assert.AreEqual(UiPalette.ContrastRatio(UiPalette.Ink, UiPalette.Ivory),
                UiPalette.ContrastRatio(UiPalette.Ivory, UiPalette.Ink), 0.0001f);
        }

        [TestCase(0x1B1B1F, 27, 27, 31)]
        [TestCase(0xEFE6D2, 239, 230, 210)]
        [TestCase(0xC9A04A, 201, 160, 74)]
        public void Hex_ReadsRgbBytes_Opaque(int rgb, int r, int g, int b)
        {
            Color32 c = UiPalette.Hex(rgb);
            Assert.AreEqual(new Color32((byte)r, (byte)g, (byte)b, 255), c);
        }

        [Test]
        public void Tokens_AreTheSpecsHexValues()
        {
            AssertHex(0x1B1B1F, UiPalette.Felt);
            AssertHex(0x26262C, UiPalette.FeltRaised);
            AssertHex(0x3A3A42, UiPalette.FeltLine);
            AssertHex(0xEFE6D2, UiPalette.Ivory);
            AssertHex(0xD8CDB4, UiPalette.IvoryShade);
            AssertHex(0x2A2238, UiPalette.Ink);
            AssertHex(0xC9A04A, UiPalette.Gold);
            AssertHex(0xF0CE74, UiPalette.GoldLight);
            AssertHex(0x5B1F2E, UiPalette.CardBack);
            AssertHex(0x1E5A3C, UiPalette.Clubs);
            AssertHex(0x6E2A2A, UiPalette.Oxblood);
            AssertHex(0xA9A196, UiPalette.MutedOnFelt);
            AssertHex(0xF2F2FF, UiPalette.Blank);
        }

        [Test]
        public void Uncommon_IsWellAwayFromIce_InHue()
        {
            Color.RGBToHSV(UiPalette.RarityUncommon, out float uncommon, out _, out _);
            Color.RGBToHSV(ElementColors.For(Element.Ice), out float ice, out _, out _);
            float degrees = Mathf.Abs(Mathf.DeltaAngle(uncommon * 360f, ice * 360f));
            Assert.Greater(degrees, 25f, "Uncommon blue reads as Ice.");
        }

        [Test]
        public void GreenFamily_IsDarkerThanHeal()
        {
            Assert.Less(UiPalette.Luminance(UiPalette.FamilyGreen), UiPalette.Luminance(ElementColors.Heal) * 0.5f);
        }

        [Test]
        public void HudPlates_AreAtLeast85PercentOpaque()
        {
            Assert.GreaterOrEqual(UiPalette.PlateAlpha, 0.85f);
        }

        private static void AssertHex(int rgb, Color actual)
        {
            Assert.AreEqual((Color32)UiPalette.Hex(rgb), (Color32)actual, $"#{rgb:X6}");
        }
    }
}
