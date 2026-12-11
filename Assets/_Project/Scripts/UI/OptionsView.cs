using System;
using System.Collections.Generic;
using DeckArpg.Core;
using UnityEngine;

namespace DeckArpg.UI
{
    /// <summary>
    /// Options (docs/specs/m5.7-front-end.md), opened from the title or pause. Each row has ◀ ▶ buttons; its number
    /// key steps it forward, wrapping. Changes apply at once and are saved (<see cref="RetroSettings"/>,
    /// <see cref="SoundSettings"/>; Unity saves the window mode). Row 6 resets the retro look and the volume, not the window.
    /// M5.9: the rows are an OPTIONS command deck whose slips carry ◀ value ▶. W/S move (skipping rows greyed out while
    /// retro is off), A/D or Left/Right step the selected row (stopping at the ends), and Enter steps it like its number
    /// key (or resets, on the last slip). Esc and the Back button go back.
    /// </summary>
    public sealed class OptionsView : FrontEndPanel
    {
        public const int RetroRow = 0, LinesRow = 1, DitherRow = 2, VolumeRow = 3, WindowRow = 4, ResetRow = 5;

        private sealed class Row
        {
            public string Name;
            public Func<string> Value;
            /// <summary>Direction -1/+1, and whether to wrap at the ends (number keys wrap, the arrows stop).</summary>
            public Action<int, bool> Step;
            public Func<bool> Enabled = () => true;
        }

        private readonly List<Row> rows = new List<Row>();
        private CommandDeck deck;

        public int RowCount => rows.Count + 1; // + Reset
        public CommandDeck Deck => deck;

        protected override void Build(RectTransform root)
        {
            BuildFrame(root, null).text = "W/S: move   ·   A/D: change   ·   Enter or 1-6: step   ·   Esc: back";
            rows.Add(new Row
            {
                Name = "Retro look", Value = () => OnOff(RetroSettings.Enabled),
                Step = (d, w) => RetroSettings.Enabled = !RetroSettings.Enabled,
            });
            rows.Add(new Row
            {
                Name = "Resolution", Value = () => $"{RetroSettings.Lines} lines",
                Step = (d, w) => RetroSettings.Lines = RetroSettings.NextLines(RetroSettings.Lines, d),
                Enabled = () => RetroSettings.Enabled,
            });
            rows.Add(new Row
            {
                Name = "Dither", Value = () => OnOff(RetroSettings.Dither),
                Step = (d, w) => RetroSettings.Dither = !RetroSettings.Dither,
                Enabled = () => RetroSettings.Enabled,
            });
            rows.Add(new Row
            {
                Name = "Master volume", Value = () => $"{SoundSettings.MasterVolume} / {SoundSettings.MaxVolume}",
                Step = (d, w) => SoundSettings.MasterVolume = StepVolume(SoundSettings.MasterVolume, d, w),
            });
            rows.Add(new Row
            {
                Name = "Window", Value = () => DisplayMode.Fullscreen ? "Fullscreen" : "Windowed",
                Step = (d, w) => DisplayMode.Fullscreen = !DisplayMode.Fullscreen,
            });

            var centre = new Vector2(0.5f, 0.5f);
            deck = new CommandDeck(root, "OptionsDeck", "Options", centre, new Vector2(-630f, 330f), 1260f);
            for (int i = 0; i < rows.Count; i++)
            {
                int index = i;
                var slip = deck.Add($"Row{i}", (i + 1).ToString(), rows[i].Name, () => Apply(index, +1, wrap: true),
                    withValue: true);
                slip.Prev.onClick.AddListener(() => Step(index, -1));
                slip.Next.onClick.AddListener(() => Step(index, +1));
            }
            deck.Add("Reset", (ResetRow + 1).ToString(), "Reset to defaults", ResetToDefaults);
        }

        public override void Opened() => deck.SelectFirst();
        public override System.Collections.Generic.IReadOnlyList<RectTransform> DealInItems() => deck.SlipRects();
        public override void Navigate(int delta) => deck.Navigate(delta);

        /// <summary>A/D or Left/Right: step the selected row, stopping at the ends.</summary>
        public override void Adjust(int delta)
        {
            if (deck.Selected >= 0 && deck.Selected < rows.Count) Step(deck.Selected, Math.Sign(delta));
        }

        /// <summary>Enter or Space: the selected slip, as its number key would.</summary>
        public override void Confirm() => deck.Activate();

        public override void Refresh()
        {
            for (int i = 0; i < rows.Count; i++)
            {
                deck.Slips[i].Value.text = rows[i].Value();
                deck.SetEnabled(i, rows[i].Enabled());
            }
        }

        /// <summary>Number key <paramref name="index"/> + 1: step that row forward, wrapping; the last key resets.</summary>
        public override void Select(int index)
        {
            if (index < 0 || index > ResetRow) return;
            deck.Select(index);
            if (index == ResetRow) ResetToDefaults();
            else Apply(index, +1, wrap: true);
        }

        /// <summary>A row's ◀ (-1) or ▶ (+1) button: stops at the ends.</summary>
        public void Step(int row, int direction) => Apply(row, direction, wrap: false);

        public string ValueOf(int row) => rows[row].Value();
        public bool RowEnabled(int row) => rows[row].Enabled();

        public void ResetToDefaults()
        {
            RetroSettings.ResetToDefaults();
            SoundSettings.ResetToDefaults();
            Refresh();
        }

        /// <summary>The volume one step in <paramref name="direction"/>: clamped, or wrapping past the ends.</summary>
        public static int StepVolume(int volume, int direction, bool wrap)
        {
            int next = volume + Math.Sign(direction);
            if (!wrap) return SoundSettings.ClampVolume(next);
            int n = SoundSettings.MaxVolume + 1;
            return (next % n + n) % n;
        }

        private void Apply(int index, int direction, bool wrap)
        {
            if (index < 0 || index >= rows.Count || !rows[index].Enabled()) return;
            rows[index].Step(direction, wrap);
            Refresh();
        }

        private static string OnOff(bool on) => on ? "On" : "Off";
    }
}
