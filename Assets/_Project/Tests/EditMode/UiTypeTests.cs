using DeckArpg.UI;
using NUnit.Framework;

namespace DeckArpg.Tests.EditMode
{
    /// <summary>
    /// Font sizes (docs/specs/m5.9-ui-brand.md, Typography): each is 3 x n x its font's native size, so a font pixel
    /// is a whole number of screen pixels at every integer UI scale.
    /// </summary>
    public class UiTypeTests
    {
        [Test]
        public void DisplaySizes_AreWholeMultiplesOfTheDisplayFontsNativeSize()
        {
            foreach (int size in UiType.DisplaySizes)
                Assert.IsTrue(UiType.IsWholeMultiple(size, UiType.DisplayNativePx), $"display size {size}");
        }

        [Test]
        public void BodySizes_AreWholeMultiplesOfTheBodyFontsNativeSize()
        {
            foreach (int size in UiType.BodySizes)
                Assert.IsTrue(UiType.IsWholeMultiple(size, UiType.BodyNativePx), $"body size {size}");
        }

        [Test]
        public void Sizes_AreTheSpecsExamples_ForAn8PxDisplayFont()
        {
            Assert.AreEqual(8, UiType.DisplayNativePx);
            CollectionAssert.AreEqual(new[] { 24, 48, 72, 96 }, UiType.DisplaySizes);
            Assert.AreEqual(16, UiType.BodyNativePx);
            CollectionAssert.AreEqual(new[] { 48, 96 }, UiType.BodySizes);
        }

        [Test]
        public void Sizes_AreDistinct_AndGrowWithN()
        {
            for (int i = 1; i < UiType.DisplaySizes.Length; i++)
                Assert.Greater(UiType.DisplaySizes[i], UiType.DisplaySizes[i - 1]);
            for (int i = 1; i < UiType.BodySizes.Length; i++)
                Assert.Greater(UiType.BodySizes[i], UiType.BodySizes[i - 1]);
        }

        [TestCase(8, 1, 24)]
        [TestCase(8, 3, 72)]
        [TestCase(16, 2, 96)]
        public void SizeFor_Is3TimesNTimesNative(int native, int n, int expected) =>
            Assert.AreEqual(expected, UiType.SizeFor(native, n));

        [TestCase(30, 8)]
        [TestCase(36, 8)]
        [TestCase(24, 16)]
        [TestCase(0, 8)]
        [TestCase(-24, 8)]
        public void IsWholeMultiple_RejectsFractionalOrEmptySizes(int size, int native) =>
            Assert.IsFalse(UiType.IsWholeMultiple(size, native));
    }
}
