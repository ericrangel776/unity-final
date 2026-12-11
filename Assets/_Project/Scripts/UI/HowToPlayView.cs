using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.UI;

namespace DeckArpg.UI
{
    /// <summary>
    /// How to Play (docs/specs/m5.7-front-end.md), opened from the title or pause. M5.9: one ivory page with two pages,
    /// the rules (one line each) and the controls as a key / action grid; A/D, Left/Right or 1/2 turn the page.
    /// </summary>
    public sealed class HowToPlayView : FrontEndPanel
    {
        public const int RulesPage = 0, ControlsPage = 1;
        /// <summary>The controls grid's key column width and row pitch.</summary>
        public const float KeyColumn = 540f, RowPitch = 54f;
        private const string KeySeparator = "   ";

        private Text rules;
        private readonly List<Text> keys = new List<Text>(), actions = new List<Text>();

        public string RulesText => rules.text;
        /// <summary>Every control as shown: "key   action" per row.</summary>
        public string ControlsText
        {
            get
            {
                var sb = new StringBuilder();
                for (int i = 0; i < keys.Count; i++)
                {
                    if (i > 0) sb.Append('\n');
                    if (keys[i].text.Length > 0) sb.Append(keys[i].text).Append(KeySeparator);
                    sb.Append(actions[i].text);
                }
                return sb.ToString();
            }
        }

        protected override void Build(RectTransform root)
        {
            BuildFrame(root, null).text = "A/D or 1/2: turn the page   ·   Esc or Enter: back";
            var content = BuildPage(root, "How to Play");

            var rulesPage = AddPage(content, "Rules");
            rules = PageText(rulesPage, "RulesText");
            rules.text = "·  " + string.Join("\n·  ", FrontEndText.Rules);

            var controlsPage = AddPage(content, "Controls");
            var topLeft = new Vector2(0f, 1f);
            string[] lines = FrontEndText.ControlsText.Split('\n');
            for (int i = 0; i < lines.Length; i++)
            {
                int split = lines[i].IndexOf(KeySeparator, System.StringComparison.Ordinal);
                string key = split < 0 ? "" : lines[i].Substring(0, split).Trim();
                string action = split < 0 ? lines[i] : lines[i].Substring(split).Trim();
                float y = -i * RowPitch;
                var keyRect = UiFactory.CreateRect(controlsPage, $"Key{i}", topLeft, topLeft, new Vector2(0f, y),
                    new Vector2(KeyColumn, RowPitch));
                var keyText = PageText(keyRect, "Text", TextAnchor.MiddleLeft);
                keyText.color = UiPalette.Oxblood;
                keyText.horizontalOverflow = HorizontalWrapMode.Overflow;
                keyText.text = key;
                float actionX = key.Length > 0 ? KeyColumn : 0f;
                var actionRect = UiFactory.CreateRect(controlsPage, $"Action{i}", topLeft, topLeft, new Vector2(actionX, y),
                    new Vector2(PageSize.x - 2f * PageMargin - actionX, RowPitch));
                var actionText = PageText(actionRect, "Text", TextAnchor.MiddleLeft);
                actionText.horizontalOverflow = HorizontalWrapMode.Overflow;
                actionText.text = action;
                keys.Add(keyText);
                actions.Add(actionText);
            }
        }

        public override void Refresh() { }
    }
}
