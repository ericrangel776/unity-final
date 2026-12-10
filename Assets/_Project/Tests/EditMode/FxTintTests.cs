using DeckArpg.Core;
using DeckArpg.Gameplay;
using NUnit.Framework;
using UnityEngine;

namespace DeckArpg.Tests.EditMode
{
    /// <summary>The M5.6 sprite FX tint (docs/specs/m5.6-vfx-restyle.md): element colours, Wind lightened.</summary>
    public class FxTintTests
    {
        private static AttackPayload Of(Element element, bool zero = false) =>
            new AttackPayload(1, Team.Player, 4, zero, false, 0, CardShape.Strike, element);

        [TestCase(Element.Physical)]
        [TestCase(Element.Fire)]
        [TestCase(Element.Ice)]
        [TestCase(Element.Lightning)]
        public void NonWindElements_KeepTheirGameplayColour_Opaque(Element element)
        {
            var expected = ElementColors.For(element);
            expected.a = 1f;
            Assert.AreEqual(expected, ElementColors.Fx(Of(element)));
        }

        [Test]
        public void Wind_IsLightenedHalfwayToWhite_AndOpaque()
        {
            var slate = ElementColors.For(Element.Wind);
            var fx = ElementColors.Fx(Of(Element.Wind));
            Assert.AreEqual(1f, fx.a);
            Assert.AreEqual(Mathf.Lerp(slate.r, 1f, ElementColors.WindFxLighten), fx.r, 1e-5f);
            Assert.AreEqual(Mathf.Lerp(slate.b, 1f, ElementColors.WindFxLighten), fx.b, 1e-5f);
            Assert.Greater(fx.grayscale, slate.grayscale, "lighter than the gameplay slate");
            Assert.Greater(fx.b, fx.r, "still reads as the blue-grey Wind hue");
        }

        [Test]
        public void ZeroBreaker_KeepsTheBlankColour_EvenOnWind()
        {
            var expected = ElementColors.Zero;
            expected.a = 1f;
            Assert.AreEqual(expected, ElementColors.Fx(Of(Element.Wind, zero: true)));
        }
    }
}
