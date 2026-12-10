using System;
using System.Collections.Generic;
using DeckArpg.Core;
using UnityEngine;
using UnityEngine.UI;

namespace DeckArpg.UI
{
    /// <summary>
    /// Options (docs/specs/m5.7-front-end.md), opened from the title or pause. Each row has ◀ ▶ buttons; its number
    /// key steps it forward, wrapping. Changes apply at once and are saved (<see cref="RetroSettings"/>,
    /// <see cref="SoundSettings"/>; Unity saves the window mode). Row 6 resets the retro look and the volume, not the window.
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
            public Text NameText, ValueText;
            public Button Prev, Next;
        }

        private readonly List<Row> rows = new List<Row>();
        private Button reset;

        public int RowCount => rows.Count + 1; // + Reset

        protected override void Build(RectTransform root)
        {
            BuildFrame(root, "Options");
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
            for (int i = 0; i < rows.Count; i++)
            {
                int index = i;
                var row = rows[i];
                float y = 230f - i * 85f;
                row.NameText = RunWidgets.Label(root, $"Row{i}Name", centre, centre, new Vector2(-330f, y),
                    new Vector2(520f, 60f), 32, TextAnchor.MiddleLeft, Color.white);
                row.NameText.text = $"{i + 1}  {row.Name}";
                row.Prev = RunWidgets.TextButton(root, $"Row{i}Prev", centre, centre, new Vector2(110f, y),
                    new Vector2(64f, 60f), "<", () => Step(index, -1), out _);
                row.ValueText = RunWidgets.Label(root, $"Row{i}Value", centre, centre, new Vector2(300f, y),
                    new Vector2(300f, 60f), 30, TextAnchor.MiddleCenter, RunWidgets.Gold);
                row.Next = RunWidgets.TextButton(root, $"Row{i}Next", centre, centre, new Vector2(490f, y),
                    new Vector2(64f, 60f), ">", () => Step(index, +1), out _);
            }
            reset = RunWidgets.TextButton(root, "Reset", centre, centre, new Vector2(0f, 230f - rows.Count * 85f - 20f),
                new Vector2(420f, 64f), $"{ResetRow + 1}  Reset to defaults", ResetToDefaults, out _);
        }

        public override void Refresh()
        {
            foreach (var row in rows)
            {
                bool enabled = row.Enabled();
                row.ValueText.text = row.Value();
                row.NameText.color = enabled ? Color.white : RunWidgets.Muted * 0.7f;
                row.ValueText.color = enabled ? RunWidgets.Gold : RunWidgets.Muted * 0.7f;
                row.Prev.interactable = enabled;
                row.Next.interactable = enabled;
            }
        }

        /// <summary>Number key <paramref name="index"/> + 1: step that row forward, wrapping; the last key resets.</summary>
        public override void Select(int index)
        {
            if (index == ResetRow) ResetToDefaults();
            else if (index >= 0 && index < rows.Count) Apply(index, +1, wrap: true);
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
