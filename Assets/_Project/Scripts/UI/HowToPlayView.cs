using UnityEngine;
using UnityEngine.UI;

namespace DeckArpg.UI
{
    /// <summary>How to Play (docs/specs/m5.7-front-end.md): the rules beside the controls. Opened from the title or pause.</summary>
    public sealed class HowToPlayView : FrontEndPanel
    {
        private Text rules, controls;

        public string RulesText => rules.text;
        public string ControlsText => controls.text;

        protected override void Build(RectTransform root)
        {
            BuildFrame(root, "How to Play");
            var centre = new Vector2(0.5f, 0.5f);
            var top = new Vector2(0.5f, 1f);
            RunWidgets.Label(root, "RulesHeading", centre, top, new Vector2(-450f, 250f), new Vector2(840f, 50f), 32,
                TextAnchor.MiddleLeft, RunWidgets.Gold).text = "Rules";
            rules = RunWidgets.Label(root, "Rules", centre, top, new Vector2(-450f, 190f), new Vector2(840f, 560f), 25,
                TextAnchor.UpperLeft, Color.white, wrap: true);
            rules.text = string.Join("\n\n", FrontEndText.Rules);
            RunWidgets.Label(root, "ControlsHeading", centre, top, new Vector2(450f, 250f), new Vector2(840f, 50f), 32,
                TextAnchor.MiddleLeft, RunWidgets.Gold).text = "Controls";
            controls = RunWidgets.Label(root, "Controls", centre, top, new Vector2(450f, 190f), new Vector2(840f, 560f), 23,
                TextAnchor.UpperLeft, Color.white, wrap: true);
            controls.text = FrontEndText.ControlsText.Replace("\n", "\n\n");
        }

        public override void Refresh() { }
    }
}
