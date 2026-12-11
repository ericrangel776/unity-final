using UnityEngine;
using UnityEngine.UI;

namespace DeckArpg.UI
{
    /// <summary>
    /// Credits (docs/specs/m5.7-front-end.md): who made the game (hidden while <see cref="FrontEndText.MadeBy"/> is
    /// blank) and the third-party credits, which CC BY asks us to show. One keypress from the title at every boot.
    /// </summary>
    public sealed class CreditsView : FrontEndPanel
    {
        private Text madeBy, credits;

        public bool MadeByShown => madeBy.gameObject.activeInHierarchy;
        public string CreditsText => credits.text;

        protected override void Build(RectTransform root)
        {
            BuildFrame(root, "Credits");
            var centre = new Vector2(0.5f, 0.5f);
            madeBy = RunWidgets.Label(root, "MadeBy", centre, centre, new Vector2(0f, 160f), new Vector2(1400f, 60f), 34,
                TextAnchor.MiddleCenter, RunWidgets.Gold);
            madeBy.text = FrontEndText.MadeBy;
            madeBy.transform.parent.gameObject.SetActive(!string.IsNullOrWhiteSpace(FrontEndText.MadeBy));
            credits = RunWidgets.Label(root, "ThirdParty", centre, centre, new Vector2(0f, -30f), new Vector2(1500f, 420f), 24,
                TextAnchor.MiddleCenter, Color.white, wrap: true);
            credits.text = FrontEndText.CreditsText;
        }

        public override void Refresh() { }
    }
}
