using DeckArpg.UI;
using NUnit.Framework;
using UnityEngine;

namespace DeckArpg.Tests.EditMode
{
    /// <summary>
    /// The integer UI scale (docs/specs/m5.9-ui-brand.md, Pixel-crisp rendering):
    /// k = max(1, min(floor(w / 640), floor(h / 360))), scale factor = k / 3. <see cref="PixelCanvasScaler"/> applies it.
    /// </summary>
    public class PixelCanvasScalerTests
    {
        [TestCase(1280, 720, 2)]
        [TestCase(1920, 1080, 3)]
        [TestCase(2560, 1440, 4)]
        [TestCase(3840, 2160, 6)]
        [TestCase(1024, 768, 1)]
        [TestCase(2560, 1080, 3)]
        [TestCase(1366, 768, 2)]
        [TestCase(1919, 1080, 2)]
        [TestCase(320, 200, 1)]
        [TestCase(0, 0, 1)]
        public void IntegerScale_IsTheLargestWhole640x360MultipleThatFits(int w, int h, int k) =>
            Assert.AreEqual(k, PixelGrid.IntegerScale(w, h));

        [TestCase(1920, 1080, 1f)]
        [TestCase(1280, 720, 2f / 3f)]
        [TestCase(3840, 2160, 2f)]
        public void ScaleFactor_IsKOver3(int w, int h, float expected) =>
            Assert.AreEqual(expected, PixelGrid.ScaleFactor(w, h), 1e-6f);

        [Test]
        public void OneUiPixel_IsKScreenPixels_AtEveryScale()
        {
            foreach (var (w, h) in new[] { (1280, 720), (1920, 1080), (2560, 1440), (3840, 2160), (1024, 768) })
            {
                float screenPx = PixelGrid.RefUnitsPerUiPixel * PixelGrid.ScaleFactor(w, h);
                Assert.AreEqual(PixelGrid.IntegerScale(w, h), screenPx, 1e-4f, $"{w}x{h}");
            }
        }

        [TestCase(0f, 0f)]
        [TestCase(1f, 0f)]
        [TestCase(1.6f, 3f)]
        [TestCase(4.4f, 3f)]
        [TestCase(-4.6f, -6f)]
        [TestCase(120f, 120f)]
        public void Snap_RoundsToWholeUiPixels(float refUnits, float expected) =>
            Assert.AreEqual(expected, PixelGrid.Snap(refUnits), 1e-4f);

        [Test]
        public void Snap_Vector_SnapsBothAxes() =>
            Assert.AreEqual(new Vector2(3f, -9f), PixelGrid.Snap(new Vector2(2f, -8f)));
    }
}
