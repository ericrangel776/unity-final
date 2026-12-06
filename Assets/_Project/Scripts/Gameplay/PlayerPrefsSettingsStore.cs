using DeckArpg.Core;
using UnityEngine;

namespace DeckArpg.Gameplay
{
    /// <summary>
    /// Saves player settings in PlayerPrefs (the registry on Windows). Installed before the first scene loads, so the
    /// game reads saved settings from the first frame. Tests replace it with a <see cref="MemorySettingsStore"/>.
    /// </summary>
    public sealed class PlayerPrefsSettingsStore : ISettingsStore
    {
        public int GetInt(string key, int fallback) => PlayerPrefs.GetInt(key, fallback);
        public void SetInt(string key, int value) => PlayerPrefs.SetInt(key, value);
        public void DeleteKey(string key) => PlayerPrefs.DeleteKey(key);
        public void Save() => PlayerPrefs.Save();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Install() => RetroSettings.Store = new PlayerPrefsSettingsStore();
    }
}
