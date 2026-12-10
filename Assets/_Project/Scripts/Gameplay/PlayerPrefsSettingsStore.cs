using DeckArpg.Core;
using UnityEngine;

namespace DeckArpg.Gameplay
{
    /// <summary>
    /// Saves player settings in PlayerPrefs (the registry on Windows). Installed before the first scene loads, so the
    /// game reads saved settings from the first frame. Not in batchmode: test runs keep the default
    /// <see cref="MemorySettingsStore"/>, so they never read the player's real settings or add a guest-book mark for a
    /// test that loses a fight (docs/specs/m5.7-front-end.md).
    /// </summary>
    public sealed class PlayerPrefsSettingsStore : ISettingsStore
    {
        public int GetInt(string key, int fallback) => PlayerPrefs.GetInt(key, fallback);
        public void SetInt(string key, int value) => PlayerPrefs.SetInt(key, value);
        public void DeleteKey(string key) => PlayerPrefs.DeleteKey(key);
        public void Save() => PlayerPrefs.Save();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Install()
        {
            if (!Application.isBatchMode) RetroSettings.Store = new PlayerPrefsSettingsStore();
        }
    }
}
