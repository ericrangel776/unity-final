using System;
using System.Collections.Generic;

namespace DeckArpg.Core
{
    /// <summary>
    /// The player's retro-look settings (docs/specs/m5.2-ds-lookdev.md): on/off, the target line count and the dither.
    /// Saved through <see cref="Store"/>. Flipped from the F1 menu now, from Options in M5.7.
    /// </summary>
    public static class RetroSettings
    {
        public const int MinLines = 192;
        public const int MaxLines = 270;
        public const int DefaultLines = 240;

        public const string EnabledKey = "settings.retro.enabled";
        public const string LinesKey = "settings.retro.lines";
        public const string DitherKey = "settings.retro.dither";

        private static ISettingsStore store = new MemorySettingsStore();

        /// <summary>Fires after any setting changes, and when the store is swapped.</summary>
        public static event Action Changed;

        /// <summary>Where the settings live. Assigning null installs a fresh memory store.</summary>
        public static ISettingsStore Store
        {
            get => store;
            set
            {
                store = value ?? new MemorySettingsStore();
                Changed?.Invoke();
            }
        }

        /// <summary>Low-res render, vertex snap and 6-bit colour. Default on.</summary>
        public static bool Enabled
        {
            get => store.GetInt(EnabledKey, 1) != 0;
            set => Set(EnabledKey, value ? 1 : 0);
        }

        /// <summary>Target lines, clamped to [<see cref="MinLines"/>, <see cref="MaxLines"/>]. Default 240.</summary>
        public static int Lines
        {
            get => ClampLines(store.GetInt(LinesKey, DefaultLines));
            set => Set(LinesKey, ClampLines(value));
        }

        /// <summary>Ordered dither on top of the 6-bit colour. Default on.</summary>
        public static bool Dither
        {
            get => store.GetInt(DitherKey, 1) != 0;
            set => Set(DitherKey, value ? 1 : 0);
        }

        public static int ClampLines(int lines) => Math.Max(MinLines, Math.Min(MaxLines, lines));

        /// <summary>The line counts Options and the debug menu step through: each is a whole-number scale of 1080p.</summary>
        public static readonly IReadOnlyList<int> LinePresets = new[] { 192, 216, 240, 270 };

        /// <summary>
        /// The preset after (<paramref name="direction"/> +1) or before (-1) the one nearest to <paramref name="lines"/>,
        /// wrapping around the ends.
        /// </summary>
        public static int NextLines(int lines, int direction)
        {
            int nearest = 0;
            for (int i = 1; i < LinePresets.Count; i++)
                if (Math.Abs(LinePresets[i] - lines) < Math.Abs(LinePresets[nearest] - lines)) nearest = i;
            int n = LinePresets.Count;
            return LinePresets[((nearest + Math.Sign(direction)) % n + n) % n];
        }

        public static void ResetToDefaults()
        {
            store.DeleteKey(EnabledKey);
            store.DeleteKey(LinesKey);
            store.DeleteKey(DitherKey);
            store.Save();
            Changed?.Invoke();
        }

        private static void Set(string key, int value)
        {
            if (store.GetInt(key, int.MinValue) == value) return;
            store.SetInt(key, value);
            store.Save();
            Changed?.Invoke();
        }
    }

    /// <summary>Whole-number pixel scaling for the retro look.</summary>
    public static class RetroMath
    {
        /// <summary>URP clamps renderScale to at least 0.1, so the factor tops out at 10.</summary>
        public const int MaxScaleFactor = 10;

        /// <summary>
        /// The whole-number upscale factor that brings <paramref name="pixelHeight"/> closest to
        /// <paramref name="lines"/>; an exact half rounds down (more lines). Every DS pixel is then k x k screen pixels,
        /// so nothing shimmers: 1080 -> x4 (270 lines), 1440 -> x6 and 720 -> x3 (240 lines). If rounding lands outside
        /// the art direction's [192, 270] lines and the neighbouring factor lands inside, the neighbour wins
        /// (1080 at 192 -> x5, 216 lines, not x6 at 180). At least 1.
        /// </summary>
        public static int ScaleFactor(int pixelHeight, int lines)
        {
            if (pixelHeight <= 0 || lines <= 0) return 1;
            // Round half down of pixelHeight / lines, in integers.
            int k = (2 * pixelHeight + lines - 1) / (2 * lines);
            k = Math.Max(1, Math.Min(MaxScaleFactor, k));
            if (k > 1 && pixelHeight / k < RetroSettings.MinLines && pixelHeight / (k - 1) <= RetroSettings.MaxLines) k--;
            else if (k < MaxScaleFactor && pixelHeight / k > RetroSettings.MaxLines
                     && pixelHeight / (k + 1) >= RetroSettings.MinLines) k++;
            return k;
        }

        /// <summary>The lines actually drawn at that scale.</summary>
        public static int EffectiveLines(int pixelHeight, int lines)
        {
            if (pixelHeight <= 0) return lines;
            return pixelHeight / ScaleFactor(pixelHeight, lines);
        }
    }
}
