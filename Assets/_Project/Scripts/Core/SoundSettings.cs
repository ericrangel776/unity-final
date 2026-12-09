using System;

namespace DeckArpg.Core
{
    /// <summary>
    /// The player's sound settings (docs/specs/m5.7-front-end.md): one master volume in whole steps, changed from
    /// Options. Saved through <see cref="RetroSettings.Store"/>, the one installed settings store, so a test's
    /// <see cref="MemorySettingsStore"/> covers it too.
    /// </summary>
    public static class SoundSettings
    {
        public const int MaxVolume = 10;
        /// <summary>Full volume: the game's loudness before this setting existed.</summary>
        public const int DefaultVolume = MaxVolume;
        public const string VolumeKey = "settings.sound.master";

        /// <summary>Fires after the volume changes. A store swap fires <see cref="RetroSettings.Changed"/> instead.</summary>
        public static event Action Changed;

        /// <summary>Master volume in steps, clamped to [0, <see cref="MaxVolume"/>]. Default <see cref="DefaultVolume"/>.</summary>
        public static int MasterVolume
        {
            get => ClampVolume(RetroSettings.Store.GetInt(VolumeKey, DefaultVolume));
            set
            {
                int clamped = ClampVolume(value);
                var store = RetroSettings.Store;
                if (store.GetInt(VolumeKey, int.MinValue) == clamped) return;
                store.SetInt(VolumeKey, clamped);
                store.Save();
                Changed?.Invoke();
            }
        }

        /// <summary><see cref="MasterVolume"/> as a 0-1 gain (what <c>AudioListener.volume</c> takes).</summary>
        public static float MasterGain => MasterVolume / (float)MaxVolume;

        public static int ClampVolume(int volume) => Math.Max(0, Math.Min(MaxVolume, volume));

        public static void ResetToDefaults()
        {
            var store = RetroSettings.Store;
            store.DeleteKey(VolumeKey);
            store.Save();
            Changed?.Invoke();
        }
    }
}
