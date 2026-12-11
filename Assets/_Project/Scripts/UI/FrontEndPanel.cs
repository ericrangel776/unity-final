using System.Collections.Generic;
using DeckArpg.Gameplay;
using UnityEngine;
using UnityEngine.UI;

namespace DeckArpg.UI
{
    /// <summary>
    /// A page opened from the title or the pause menu (How to Play, Options, Credits; docs/specs/m5.7-front-end.md).
    /// It remembers the screen that opened it, goes back there on Esc, Enter or its Back button, and stays valid only
    /// as long as that screen would be.
    /// </summary>
    /// <remarks>
    /// M5.9 (docs/specs/m5.9-ui-brand.md): text pages sit on one ivory page with a card-back heading tab. At the 16 px
    /// body size a page holds about 12 lines, so longer content is split into pages turned with A/D or Left/Right (or the
    /// number keys); the indicator shows "1 / 2".
    /// </remarks>
    public abstract class FrontEndPanel : RunScreen
    {
        /// <summary>The ivory page: centred under the HUD strip, above the Back button.</summary>
        public static readonly Vector2 PageSize = new Vector2(1680f, 660f);
        public static readonly Vector2 PageCentre = new Vector2(0f, 0f);
        /// <summary>The page's inner margin (15 UI px).</summary>
        public const float PageMargin = 45f;

        private readonly List<GameObject> pages = new List<GameObject>();
        /// <summary>The ivory page built by <see cref="BuildPage"/>, dealt in as one item (null: none).</summary>
        protected RectTransform IvoryPage { get; private set; }
        private Text pageIndicator;

        /// <summary>The screen Back returns to (null: Back just closes).</summary>
        public RunScreen ReturnTo { get; private set; }
        public int PageCount => pages.Count;
        public int PageIndex { get; private set; }

        /// <summary>Opens <typeparamref name="T"/> over <paramref name="screens"/>, returning to <paramref name="opener"/>.</summary>
        public static T Open<T>(RunScreens screens, RunScreen opener) where T : FrontEndPanel
        {
            var panel = screens.Get<T>();
            panel.ReturnTo = opener;
            screens.Show(panel);
            return panel;
        }

        public override bool ValidIn(RunDirectorState state) => ReturnTo == null || ReturnTo.ValidIn(state);

        public override void Back() => Close();
        public override void Confirm() => Close();

        /// <summary>The ivory page deals in as one item.</summary>
        public override IReadOnlyList<RectTransform> DealInItems() =>
            IvoryPage != null ? new[] { IvoryPage } : null;

        /// <summary>A page opens on its first page.</summary>
        public override void Opened()
        {
            if (pages.Count > 0) ShowPage(0);
        }

        /// <summary>A/D or Left/Right turn the page (no wrap).</summary>
        public override void Adjust(int delta)
        {
            if (pages.Count > 1) ShowPage(Mathf.Clamp(PageIndex + System.Math.Sign(delta), 0, pages.Count - 1));
        }

        /// <summary>Number key n opens page n.</summary>
        public override void Select(int index)
        {
            if (index >= 0 && index < pages.Count) ShowPage(index);
        }

        private void Close()
        {
            if (!IsOpen) return;
            if (ReturnTo != null) Screens.Show(ReturnTo);
            else Screens.Hide();
        }

        /// <summary>
        /// The page title, its Back button and key hint, the same on every page. Pages built on the ivory page
        /// (<see cref="BuildPage"/>) pass no header: their card-back tab carries it.
        /// </summary>
        /// <returns>The key hint, for pages with their own keys.</returns>
        protected Text BuildFrame(RectTransform root, string header)
        {
            if (header != null) RunWidgets.Header(root, "Header").text = header;
            var bottom = new Vector2(0.5f, 0f);
            RunWidgets.TextButton(root, "Back", bottom, bottom, new Vector2(0f, RunWidgets.ButtonY),
                new Vector2(320f, 70f), "Back", Back, out _);
            var hint = RunWidgets.Hint(root);
            hint.text = "Esc or Enter: back";
            return hint;
        }

        /// <summary>
        /// The ivory page with a card-back heading tab on its top edge (How to Play, Credits, the intro). Returns the
        /// content area inside the margin, stretched over the page; <paramref name="page"/> is the page itself.
        /// A null <paramref name="heading"/> builds the page with no tab (the endings carry their heading on the page).
        /// </summary>
        internal static RectTransform BuildIvoryPage(RectTransform root, string heading, Vector2 size, Vector2 centre,
            out RectTransform page)
        {
            var skin = UiSkin.Active;
            var mid = new Vector2(0.5f, 0.5f);
            page = UiFactory.CreateFrame(root, "Page", mid, mid, centre, size,
                skin != null ? skin.PageIvory : null, skin != null ? Color.white : UiPalette.Ivory).rectTransform;
            if (heading != null)
            {
                float tabWidth = PixelGrid.Snap(Mathf.Max(240f, heading.Length * 36f + 72f));
                var tab = UiFactory.CreateFrame(page, "Tab", new Vector2(0f, 1f), new Vector2(0f, 0.5f),
                    new Vector2(PageMargin, 0f), new Vector2(tabWidth, CommandDeck.TabHeight),
                    skin != null ? skin.TabCardBack : null, skin != null ? Color.white : UiPalette.CardBack, tiled: true);
                UiFactory.CreateText(tab.transform, "Heading", UiType.Heading, TextAnchor.MiddleCenter, UiPalette.GoldLight)
                    .text = heading.ToUpperInvariant();
            }
            var content = UiFactory.CreateRect(page, "Content", mid, mid, Vector2.zero, Vector2.zero);
            content.anchorMin = Vector2.zero;
            content.anchorMax = Vector2.one;
            content.offsetMin = new Vector2(PageMargin, PageMargin);
            content.offsetMax = new Vector2(-PageMargin,
                -PageMargin - (heading != null ? CommandDeck.TabHeight * 0.5f : 0f));
            return content;
        }

        /// <summary>The ivory page (see <see cref="BuildIvoryPage"/>), with the page indicator in its corner.</summary>
        protected RectTransform BuildPage(RectTransform root, string heading, Vector2 size, Vector2 centre)
        {
            var content = BuildIvoryPage(root, heading, size, centre, out var page);
            IvoryPage = page;
            pageIndicator = UiFactory.CreateText(UiFactory.CreateRect(page, "PageIndicator", new Vector2(1f, 0f),
                new Vector2(1f, 0f), new Vector2(-PageMargin, 12f), new Vector2(300f, 42f)), "Text", UiType.Caption,
                TextAnchor.MiddleRight, UiPalette.Ink);
            UiFactory.NoShadow(pageIndicator);
            pageIndicator.gameObject.SetActive(false);
            return content;
        }

        /// <summary>The ivory page at its usual size and place.</summary>
        protected RectTransform BuildPage(RectTransform root, string heading) => BuildPage(root, heading, PageSize, PageCentre);

        /// <summary>Ink body text filling <paramref name="parent"/>, wrapping, with no shadow (ink on ivory).</summary>
        internal static Text PageText(RectTransform parent, string name, TextAnchor alignment = TextAnchor.UpperLeft)
        {
            var text = UiFactory.CreateText(parent, name, UiType.Body, alignment, UiPalette.Ink);
            UiFactory.UseBody(text, UiType.Body);
            UiFactory.NoShadow(text);
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.lineSpacing = 1f;
            return text;
        }

        /// <summary>Adds a page (a child of <paramref name="content"/>, stretched over it) and returns it.</summary>
        protected RectTransform AddPage(RectTransform content, string name)
        {
            var page = UiFactory.CreateRect(content, name, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            RunScreens.Stretch(page);
            page.gameObject.SetActive(pages.Count == 0);
            pages.Add(page.gameObject);
            UpdateIndicator();
            return page;
        }

        /// <summary>Shows page <paramref name="index"/> and hides the others.</summary>
        public void ShowPage(int index)
        {
            if (pages.Count == 0) return;
            PageIndex = Mathf.Clamp(index, 0, pages.Count - 1);
            for (int i = 0; i < pages.Count; i++) pages[i].SetActive(i == PageIndex);
            UpdateIndicator();
        }

        private void UpdateIndicator()
        {
            if (pageIndicator == null) return;
            bool show = pages.Count > 1;
            pageIndicator.gameObject.SetActive(show);
            if (show) pageIndicator.text = $"< {PageIndex + 1} / {pages.Count} >";
        }

        /// <summary>
        /// Groups <paramref name="paragraphs"/> into pages that fit <paramref name="probe"/>'s rect at its font and
        /// size, joined by <paramref name="joiner"/>. A paragraph taller than a page gets a page of its own.
        /// </summary>
        protected static List<string> Paginate(Text probe, IReadOnlyList<string> paragraphs, string joiner)
        {
            var result = new List<string>();
            var size = probe.rectTransform.rect.size;
            var settings = probe.GetGenerationSettings(new Vector2(size.x, 0f));
            var generator = new TextGenerator();
            string current = null;
            foreach (var paragraph in paragraphs)
            {
                string candidate = current == null ? paragraph : current + joiner + paragraph;
                float height = generator.GetPreferredHeight(candidate, settings) / probe.pixelsPerUnit;
                if (current != null && height > size.y)
                {
                    result.Add(current);
                    current = paragraph;
                }
                else current = candidate;
            }
            if (current != null) result.Add(current);
            return result;
        }
    }
}
