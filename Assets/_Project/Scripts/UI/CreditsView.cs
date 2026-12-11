using UnityEngine;
using UnityEngine.UI;

namespace DeckArpg.UI
{
    /// <summary>
    /// Credits (docs/specs/m5.7-front-end.md): who made the game (hidden while <see cref="FrontEndText.MadeBy"/> is
    /// blank) and the third-party credits, which CC BY asks us to show. One keypress from the title at every boot.
    /// M5.9: on the ivory page, split by paragraph into as many pages as the body font needs (A/D or the number keys).
    /// </summary>
    public sealed class CreditsView : FrontEndPanel
    {
        private Text madeBy;

        public bool MadeByShown => madeBy.gameObject.activeInHierarchy;
        /// <summary>The third-party credits, across all pages.</summary>
        public string CreditsText { get; private set; }

        protected override void Build(RectTransform root)
        {
            var content = BuildPage(root, "Credits");
            bool hasMadeBy = !string.IsNullOrWhiteSpace(FrontEndText.MadeBy);
            BuildFrame(root, null).text = "A/D or 1-9: turn the page   ·   Esc or Enter: back";

            var probePage = AddPage(content, "Page1");
            madeBy = PageText(probePage, "MadeBy", TextAnchor.UpperCenter);
            madeBy.font = UiFactory.Font;
            madeBy.fontSize = UiType.Heading;
            madeBy.color = UiPalette.Oxblood;
            madeBy.text = FrontEndText.MadeBy;
            madeBy.gameObject.SetActive(hasMadeBy);

            CreditsText = FrontEndText.CreditsText;
            var first = PageText(probePage, "Credits");
            if (hasMadeBy) first.rectTransform.offsetMax = new Vector2(0f, -CommandDeck.SlipPitch);
            var pages = Paginate(first, CreditsText.Split(new[] { "\n\n" }, System.StringSplitOptions.None), "\n\n");
            first.text = pages.Count > 0 ? pages[0] : "";
            for (int i = 1; i < pages.Count; i++)
                PageText(AddPage(content, $"Page{i + 1}"), "Credits").text = pages[i];
        }

        public override void Refresh() { }
    }
}
