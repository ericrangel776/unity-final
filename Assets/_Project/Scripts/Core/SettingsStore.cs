using System.Collections.Generic;

namespace DeckArpg.Core
{
    /// <summary>
    /// Where player settings are saved. The game installs a PlayerPrefs-backed store at startup; tests install a
    /// <see cref="MemorySettingsStore"/> so they never touch the real saved settings.
    /// </summary>
    public interface ISettingsStore
    {
        int GetInt(string key, int fallback);
        void SetInt(string key, int value);
        void DeleteKey(string key);
        /// <summary>Writes pending changes to disk (a no-op for memory stores).</summary>
        void Save();
    }

    /// <summary>An in-memory store: the default before the game installs its own, and the one tests use.</summary>
    public sealed class MemorySettingsStore : ISettingsStore
    {
        private readonly Dictionary<string, int> values = new Dictionary<string, int>();

        public int GetInt(string key, int fallback) => values.TryGetValue(key, out int v) ? v : fallback;
        public void SetInt(string key, int value) => values[key] = value;
        public void DeleteKey(string key) => values.Remove(key);
        public void Save() { }
    }
}
