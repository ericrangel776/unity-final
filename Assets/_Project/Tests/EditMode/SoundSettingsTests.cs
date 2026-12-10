using DeckArpg.Core;
using NUnit.Framework;

namespace DeckArpg.Tests.EditMode
{
    /// <summary>The saved master volume (docs/specs/m5.7-front-end.md).</summary>
    public class SoundSettingsTests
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
            SoundSettings.Changed += CountChange;
        }

        [TearDown]
        public void TearDown()
        {
            SoundSettings.Changed -= CountChange;
            RetroSettings.Store = previous;
        }

        private void CountChange() => changes++;

        [Test]
        public void Default_IsFullVolume()
        {
            Assert.AreEqual(SoundSettings.MaxVolume, SoundSettings.MasterVolume);
            Assert.AreEqual(1f, SoundSettings.MasterGain);
        }

        [TestCase(-5, 0)]
        [TestCase(0, 0)]
        [TestCase(3, 3)]
        [TestCase(10, 10)]
        [TestCase(99, 10)]
        public void MasterVolume_IsClampedToZeroToTen(int requested, int expected)
        {
            SoundSettings.MasterVolume = requested;
            Assert.AreEqual(expected, SoundSettings.MasterVolume);
        }

        [Test]
        public void MasterVolume_SavedOutOfRangeByHand_ReadsBackClamped()
        {
            store.SetInt(SoundSettings.VolumeKey, 42);
            Assert.AreEqual(SoundSettings.MaxVolume, SoundSettings.MasterVolume);
            store.SetInt(SoundSettings.VolumeKey, -1);
            Assert.AreEqual(0, SoundSettings.MasterVolume);
        }

        [TestCase(0, 0f)]
        [TestCase(3, 0.3f)]
        [TestCase(10, 1f)]
        public void MasterGain_IsTheVolumeAsAFraction(int volume, float gain)
        {
            SoundSettings.MasterVolume = volume;
            Assert.AreEqual(gain, SoundSettings.MasterGain, 1e-6f);
        }

        [Test]
        public void MasterVolume_IsWrittenToTheInstalledStore()
        {
            SoundSettings.MasterVolume = 4;
            Assert.AreEqual(4, store.GetInt(SoundSettings.VolumeKey, -1));
        }

        [Test]
        public void Changed_FiresOncePerRealChange()
        {
            SoundSettings.MasterVolume = 6;
            SoundSettings.MasterVolume = 6;
            SoundSettings.MasterVolume = 60; // clamps to 10, a change
            SoundSettings.MasterVolume = 10; // same as the clamped value
            Assert.AreEqual(2, changes);
        }

        [Test]
        public void ResetToDefaults_RestoresFullVolume_AndFiresChanged()
        {
            SoundSettings.MasterVolume = 2;
            changes = 0;
            SoundSettings.ResetToDefaults();
            Assert.AreEqual(SoundSettings.DefaultVolume, SoundSettings.MasterVolume);
            Assert.AreEqual(1, changes);
        }
    }
}
