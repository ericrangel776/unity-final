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

        [TestCase(1, 24)]
        [TestCase(22, 24)]
        [TestCase(35, 24)]
        [TestCase(36, 48)]
        [TestCase(44, 48)]
        [TestCase(60, 72)]
        [TestCase(84, 96)]
        [TestCase(200, 96)]
        public void DisplayFor_MapsAnyRequestedSize_ToTheNearestCrispDisplaySize(int requested, int expected) =>
            Assert.AreEqual(expected, UiType.DisplayFor(requested));

        [TestCase(16, 48)]
        [TestCase(71, 48)]
        [TestCase(72, 96)]
        public void BodyFor_MapsAnyRequestedSize_ToACrispBodySize(int requested, int expected) =>
            Assert.AreEqual(expected, UiType.BodyFor(requested));

        [Test]
        public void MappedSizes_AreAlwaysWholeMultiples()
        {
            for (int s = -5; s < 150; s++)
            {
                Assert.IsTrue(UiType.IsWholeMultiple(UiType.DisplayFor(s), UiType.DisplayNativePx), $"display {s}");
                Assert.IsTrue(UiType.IsWholeMultiple(UiType.BodyFor(s), UiType.BodyNativePx), $"body {s}");
            }
        }

        [TestCase(30, 8)]
        [TestCase(36, 8)]
        [TestCase(24, 16)]
        [TestCase(0, 8)]
        [TestCase(-24, 8)]
        public void IsWholeMultiple_RejectsFractionalOrEmptySizes(int size, int native) =>
            Assert.IsFalse(UiType.IsWholeMultiple(size, native));
    }
}
