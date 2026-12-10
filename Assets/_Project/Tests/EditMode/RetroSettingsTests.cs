using DeckArpg.Core;
using NUnit.Framework;

namespace DeckArpg.Tests.EditMode
{
    /// <summary>The retro-look settings and the whole-number scale (docs/specs/m5.2-ds-lookdev.md).</summary>
    public class RetroSettingsTests
    {
        private ISettingsStore previous;
        private MemorySettingsStore store;
        private int changes;

        [SetUp]
        public void SetUp()
        {
            previous = RetroSettings.Store;
            store = new MemorySettingsStore();
            RetroSettings.Store = store;
            changes = 0;
            RetroSettings.Changed += CountChange;
        }

        [TearDown]
        public void TearDown()
        {
            RetroSettings.Changed -= CountChange;
            RetroSettings.Store = previous;
        }

        private void CountChange() => changes++;

        [Test]
        public void Defaults_AreOnAt240LinesWithDither()
        {
            Assert.IsTrue(RetroSettings.Enabled);
            Assert.AreEqual(240, RetroSettings.Lines);
            Assert.IsTrue(RetroSettings.Dither);
        }

        [TestCase(100, 192)]
        [TestCase(191, 192)]
        [TestCase(216, 216)]
        [TestCase(271, 270)]
        [TestCase(9999, 270)]
        public void Lines_AreClampedToTheArtDirectionRange(int requested, int expected)
        {
            RetroSettings.Lines = requested;
            Assert.AreEqual(expected, RetroSettings.Lines);
        }

        [Test]
        public void Lines_SavedOutOfRangeByHand_ReadBackClamped()
        {
            store.SetInt(RetroSettings.LinesKey, 50);
            Assert.AreEqual(RetroSettings.MinLines, RetroSettings.Lines);
        }

        [Test]
        public void Settings_AreWrittenToTheStore()
        {
            RetroSettings.Enabled = false;
            RetroSettings.Lines = 216;
            RetroSettings.Dither = false;

            Assert.AreEqual(0, store.GetInt(RetroSettings.EnabledKey, -1));
            Assert.AreEqual(216, store.GetInt(RetroSettings.LinesKey, -1));
            Assert.AreEqual(0, store.GetInt(RetroSettings.DitherKey, -1));
        }

        [Test]
        public void Settings_ComeFromTheInstalledStore()
        {
            var saved = new MemorySettingsStore();
            saved.SetInt(RetroSettings.EnabledKey, 0);
            saved.SetInt(RetroSettings.LinesKey, 270);
            RetroSettings.Store = saved;

            Assert.IsFalse(RetroSettings.Enabled);
            Assert.AreEqual(270, RetroSettings.Lines);
        }

        [Test]
        public void Changed_FiresOncePerRealChange()
        {
            RetroSettings.Enabled = false;
            RetroSettings.Enabled = false; // same value: no event
            RetroSettings.Lines = 216;
            Assert.AreEqual(2, changes);
        }

        [Test]
        public void ResetToDefaults_RestoresDefaultsAndNotifies()
        {
            RetroSettings.Enabled = false;
            RetroSettings.Lines = 192;
            RetroSettings.Dither = false;
            changes = 0;

            RetroSettings.ResetToDefaults();

            Assert.IsTrue(RetroSettings.Enabled);
            Assert.AreEqual(240, RetroSettings.Lines);
            Assert.IsTrue(RetroSettings.Dither);
            Assert.AreEqual(1, changes);
        }

        [Test]
        public void NullStore_InstallsAnEmptyMemoryStore()
        {
            RetroSettings.Enabled = false;
            RetroSettings.Store = null;
            Assert.IsInstanceOf<MemorySettingsStore>(RetroSettings.Store);
            Assert.IsTrue(RetroSettings.Enabled);
        }

        [TestCase(1080, 240, 4)] // 4.5 is a tie: more lines (270) wins
        [TestCase(1081, 240, 5)]
        [TestCase(1440, 240, 6)]
        [TestCase(720, 240, 3)]
        [TestCase(1200, 240, 5)]
        [TestCase(900, 240, 4)]
        [TestCase(2160, 240, 9)]
        [TestCase(300, 240, 1)]
        [TestCase(100, 240, 1)]
        [TestCase(0, 240, 1)]
        [TestCase(-5, 240, 1)]
        [TestCase(1080, 0, 1)]
        [TestCase(4320, 192, 10)] // 22.5x clamps to URP's minimum renderScale of 0.1
        [TestCase(1080, 192, 5)]  // x6 would draw 180 lines, under the 192 minimum: x5 draws 216
        [TestCase(1600, 270, 6)]  // x6 draws 266 lines, inside the range
        [TestCase(550, 240, 2)]   // x2 draws 275 (over 270), but x3 would draw 183 (under 192): keep the nearest
        public void ScaleFactor_RoundsToTheNearestWholeFactor(int height, int lines, int expected)
        {
            Assert.AreEqual(expected, RetroMath.ScaleFactor(height, lines));
        }

        [TestCase(1080, 240, 270)]
        [TestCase(1440, 240, 240)]
        [TestCase(720, 240, 240)]
        [TestCase(1080, 192, 216)]
        [TestCase(0, 240, 240)]
        public void EffectiveLines_IsTheHeightOverTheFactor(int height, int lines, int expected)
        {
            Assert.AreEqual(expected, RetroMath.EffectiveLines(height, lines));
        }

        [TestCase(240, 1, 270)]
        [TestCase(270, 1, 192)]  // wraps forward
        [TestCase(192, -1, 270)] // wraps back
        [TestCase(230, 1, 270)]  // steps from the nearest preset, 240
        [TestCase(205, -1, 192)] // nearest is 216
        public void NextLines_StepsFromTheNearestPreset_Wrapping(int lines, int direction, int expected)
        {
            Assert.AreEqual(expected, RetroSettings.NextLines(lines, direction));
        }

        [Test]
        public void LinePresets_AreAllInsideTheArtDirectionRange()
        {
            foreach (int lines in RetroSettings.LinePresets)
                Assert.AreEqual(lines, RetroSettings.ClampLines(lines));
        }
    }
}
