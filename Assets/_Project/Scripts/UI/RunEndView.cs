using System.Collections.Generic;
using DeckArpg.Core;
using DeckArpg.Gameplay;
using UnityEngine;
using UnityEngine.UI;

namespace DeckArpg.UI
{
    /// <summary>
    /// The ending (docs/specs/m3-ui.md, docs/specs/m5.7-front-end.md): VICTORY with the victory outro, or DEFEAT with the
    /// defeat line and the guest book's tally, then the run summary: rooms cleared, average Intensity ("how hard did you
    /// play it"), currency, relics, deck size and the path taken. `Enter`/New run starts a new run straight away;
    /// Return to title (click) deals a fresh run and shows the title over it; Quit is click only.
    /// </summary>
    /// <remarks>
    /// M5.9 (docs/specs/m5.9-step7-ship.md, part 1): both endings are one ivory page (no tab), laid out top-down on the
    /// 3-unit grid each time the screen opens. Victory: "VICTORY" in gold with a Clubs shadow, the outro, a ruled
    /// ledger of stats and the path. Defeat: "DEFEAT" in oxblood, the defeat lines, the guest-book register in oxblood
    /// rules, then the same ledger and path. The page sits centred in the band above the felt buttons.
    /// </remarks>
    public sealed class RunEndView : RunScreen
    {
        public const float PageWidth = 1740f;
        /// <summary>The ledger and the register span the page's content width.</summary>
        public const float LedgerWidth = PageWidth - 2f * FrontEndPanel.PageMargin;
        public const float LabelWidth = 360f;
        /// <summary>The gap between blocks (5 UI px).</summary>
        public const float Gap = 15f;
        /// <summary>A ledger or register row's height around one body line (18 UI px).</summary>
        public const float RowHeight = 54f;
        /// <summary>A rule's thickness (1 UI px).</summary>
        public const float Rule = 3f;
        public const float ButtonWidth = 360f, ButtonHeight = 72f, ButtonSpacing = 405f;
        /// <summary>The buttons' centre, high enough that the key hint under them doesn't touch them.</summary>
        public const float ButtonY = 150f;
        /// <summary>The band the page is centred in: from just above the buttons to just under the run HUD strip.</summary>
        public const float BandBottom = ButtonY + ButtonHeight * 0.5f + Gap;

        /// <summary>The band's distance from the root's top: the run HUD strip stays visible above it.</summary>
        public const float BandTopInset = RunHudStripView.BottomFromTop + Gap;

        private static readonly string[] LedgerLabels = { "Rooms cleared", "Average Intensity", "Pips", "Deck", "Relics" };

        private RectTransform band, page, content, ledger, register;
        private Text title, story, guestBookHeader, guestBookTally, path;
        private Shadow titleShadow;
        private readonly List<Text> ledgerLabels = new List<Text>();
        private readonly List<Text> ledgerValues = new List<Text>();
        private readonly List<RectTransform> ledgerRows = new List<RectTransform>();
        private string statsText = string.Empty;

        public bool Won { get; private set; }
        public string TitleText => title.text;
        /// <summary>The victory outro or the defeat line, one line per row.</summary>
        public string StoryText => story.text;
        /// <summary>The guest-book heading and tally; empty on a victory.</summary>
        public string GuestBookText => register.gameObject.activeSelf
            ? guestBookHeader.text + "\n" + guestBookTally.text
            : string.Empty;
        public string StatsText => statsText;
        public string PathText => path.text;

        /// <summary>The ivory page (its rect is laid out by <see cref="Refresh"/>).</summary>
        public RectTransform Page => page;
        /// <summary>The band the page is centred in (stretched between the buttons and the HUD strip).</summary>
        public RectTransform Band => band;
        /// <summary>Whether the guest-book register shows (defeat only).</summary>
        public bool RegisterShown => register.gameObject.activeSelf;
        /// <summary>The ledger's rows, top to bottom.</summary>
        public IReadOnlyList<RectTransform> LedgerRows => ledgerRows;
        /// <summary>Each ledger row as "label|value".</summary>
        public IEnumerable<string> LedgerEntries
        {
            get
            {
                for (int i = 0; i < ledgerLabels.Count; i++) yield return ledgerLabels[i].text + "|" + ledgerValues[i].text;
            }
        }

        protected override void Build(RectTransform root)
        {
            var top = new Vector2(0.5f, 1f);
            // The page is centred in a band stretched between the buttons and the HUD strip, so it follows the
            // canvas's size on its own (no root height is read at layout time).
            band = UiFactory.CreateRect(root, "Band", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            band.anchorMin = Vector2.zero;
            band.anchorMax = Vector2.one;
            band.offsetMin = new Vector2(0f, BandBottom);
            band.offsetMax = new Vector2(0f, -BandTopInset);
            content = FrontEndPanel.BuildIvoryPage(band, null, new Vector2(PageWidth, 600f), Vector2.zero, out page);
            float width = PageWidth - 2f * FrontEndPanel.PageMargin;

            title = UiFactory.CreateText(UiFactory.CreateRect(content, "Title", top, top, Vector2.zero,
                new Vector2(width, 0f)), "Text", UiType.TitleLine, TextAnchor.MiddleCenter, UiPalette.Gold);
            titleShadow = title.GetComponent<Shadow>();

            story = FrontEndPanel.PageText(UiFactory.CreateRect(content, "Story", top, top, Vector2.zero,
                new Vector2(width, 0f)), "Text", TextAnchor.UpperCenter);

            // One register row between two oxblood rules: the heading on the left, the tally on the right.
            register = UiFactory.CreateRect(content, "GuestBook", top, top, Vector2.zero,
                new Vector2(LedgerWidth, 2f * Rule + RowHeight));
            RuleLine(register, "Rule0", 0f, UiPalette.Oxblood);
            RuleLine(register, "Rule1", -(Rule + RowHeight), UiPalette.Oxblood);
            var topLeft = new Vector2(0f, 1f);
            var topRight = new Vector2(1f, 1f);
            guestBookHeader = FrontEndPanel.PageText(UiFactory.CreateRect(register, "Header", topLeft, topLeft,
                new Vector2(0f, -Rule), new Vector2(LedgerWidth * 0.5f, RowHeight)), "Text", TextAnchor.MiddleLeft);
            guestBookTally = FrontEndPanel.PageText(UiFactory.CreateRect(register, "Tally", topRight, topRight,
                new Vector2(0f, -Rule), new Vector2(LedgerWidth * 0.5f, RowHeight)), "Text", TextAnchor.MiddleRight);

            ledger = UiFactory.CreateRect(content, "Ledger", top, top, Vector2.zero, new Vector2(LedgerWidth, 0f));
            var left = new Vector2(0f, 1f);
            var right = new Vector2(1f, 1f);
            foreach (var label in LedgerLabels)
            {
                var row = UiFactory.CreateRect(ledger, label.Replace(" ", ""), top, top, Vector2.zero,
                    new Vector2(LedgerWidth, RowHeight));
                var labelText = FrontEndPanel.PageText(UiFactory.CreateRect(row, "Label", left, left, Vector2.zero,
                    new Vector2(LabelWidth, RowHeight)), "Text", TextAnchor.MiddleLeft);
                labelText.text = label;
                var valueText = FrontEndPanel.PageText(UiFactory.CreateRect(row, "Value", right, right, Vector2.zero,
                    new Vector2(LedgerWidth - LabelWidth, RowHeight)), "Text", TextAnchor.MiddleRight);
                var under = new Vector2(0.5f, 0f);
                UiFactory.CreateImage(row, "Rule", under, new Vector2(0.5f, 1f), Vector2.zero,
                    new Vector2(LedgerWidth, Rule), UiPalette.Ink); // hangs under the row, in the gap before the next
                ledgerRows.Add(row);
                ledgerLabels.Add(labelText);
                ledgerValues.Add(valueText);
            }

            path = UiFactory.CreateText(UiFactory.CreateRect(content, "Path", top, top, Vector2.zero,
                new Vector2(width, 0f)), "Text", UiType.Caption, TextAnchor.UpperCenter, UiPalette.Ink);
            UiFactory.NoShadow(path);
            path.horizontalOverflow = HorizontalWrapMode.Wrap;

            var bottom = new Vector2(0.5f, 0f);
            var mid = new Vector2(0.5f, 0.5f);
            var restart = RunWidgets.TextButton(root, "Restart", bottom, mid, new Vector2(-ButtonSpacing, ButtonY),
                new Vector2(ButtonWidth, ButtonHeight), "New run", Confirm, out var restartLabel);
            EnterChip(restart.transform, restartLabel);
            RunWidgets.TextButton(root, "ReturnToTitle", bottom, mid, new Vector2(0f, ButtonY),
                new Vector2(ButtonWidth, ButtonHeight), "Return to title", ReturnToTitle, out _);
            // Click only: the number keys are also card keys, and a player mashing them as they die must not quit.
            RunWidgets.TextButton(root, "Quit", bottom, mid, new Vector2(ButtonSpacing, ButtonY),
                new Vector2(ButtonWidth, ButtonHeight), "Quit", GameQuit.Quit, out _);
            RunWidgets.Hint(root).text = "Enter: new run   ·   click Return to title or Quit";
            if (Director != null) Director.RunEnded += Open;
        }

        /// <summary>A 1-UI-px rule across <paramref name="parent"/>, its top <paramref name="y"/> below the parent's top.</summary>
        private static Image RuleLine(RectTransform parent, string name, float y, Color color)
        {
            var top = new Vector2(0.5f, 1f);
            return UiFactory.CreateImage(parent, name, top, top, new Vector2(0f, y), new Vector2(parent.sizeDelta.x, Rule), color);
        }

        /// <summary>An "ENTER" key chip at the button's left, with the label moved over to make room.</summary>
        private static void EnterChip(Transform button, Text label)
        {
            var skin = UiSkin.Active;
            var left = new Vector2(0f, 0.5f);
            var chip = UiFactory.CreateFrame(button, "Chip", left, left, new Vector2(12f, 0f), new Vector2(108f, 48f),
                skin != null ? skin.ChipKey : null, skin != null ? Color.white : UiPalette.CardBack);
            UiFactory.CreateText(chip.transform, "Key", UiType.Caption, TextAnchor.MiddleCenter, UiPalette.Ivory).text = "ENTER";
            label.rectTransform.offsetMin = new Vector2(12f + 108f, 0f);
        }

        private void OnDestroy()
        {
            if (Director != null) Director.RunEnded -= Open;
        }

        private void Open(bool won)
        {
            Won = won;
            Screens.Show(this);
        }

        public override IReadOnlyList<RectTransform> DealInItems() => new[] { page };

        public override bool ValidIn(RunDirectorState state) =>
            state == RunDirectorState.Victory || state == RunDirectorState.Defeat;

        public override void Refresh()
        {
            var run = Director != null ? Director.Run : null;
            if (run == null) return;
            title.text = Won ? "VICTORY" : "DEFEAT";
            title.fontSize = UiFactory.DisplaySize(Won ? UiType.TitleLine : UiType.Heading);
            title.color = Won ? UiPalette.Gold : UiPalette.Oxblood;
            if (titleShadow != null)
            {
                titleShadow.enabled = Won; // the wordmark's Clubs shadow; ink-on-ivory DEFEAT gets none
                titleShadow.effectColor = UiPalette.Clubs;
            }
            story.text = FrontEndText.Lines(Won ? FrontEndText.VictoryOutro : FrontEndText.DefeatLines);
            // The defeat already added its mark (RunDirector), so the tally shown includes this run.
            register.gameObject.SetActive(!Won);
            guestBookHeader.text = FrontEndText.GuestBookHeader;
            guestBookTally.text = FrontEndText.GuestBookLine(GuestBook.Attempts);

            string rooms = $"{RunUiText.RoomsCleared(run)}/{RunState.BossRoom}";
            string intensity = RunUiText.AverageIntensity(run);
            string relics = RunUiText.Relics(run.Relics, 0);
            statsText =
                $"Rooms cleared  {rooms}\n" +
                $"Average Intensity  {intensity}\n" +
                $"Pips  {run.Currency}   ·   Deck  {run.Deck.Count} cards\n" +
                relics;
            ledgerValues[0].text = rooms;
            ledgerValues[1].text = intensity;
            ledgerValues[2].text = run.Currency.ToString();
            ledgerValues[3].text = $"{run.Deck.Count} cards";
            ledgerValues[4].text = run.Relics.Count == 0 ? "None" : relics;
            path.text = RunUiText.Path(run);
            Layout();
        }

        /// <summary>Stacks the blocks top-down on the 3-unit grid and centres the page in the band above the buttons.</summary>
        private void Layout()
        {
            float y = 0f;
            y = Place(title.rectTransform.parent as RectTransform, y, PixelGrid.Snap(title.fontSize * 1.125f));
            y = Place(story.rectTransform.parent as RectTransform, y + Gap, Measure(story));
            if (register.gameObject.activeSelf) y = Place(register, y + Gap, register.sizeDelta.y);

            float ledgerY = 0f;
            for (int i = 0; i < ledgerRows.Count; i++)
            {
                // A long relic list wraps inside its column and the row grows; every other row is one line.
                var value = ledgerValues[i];
                value.horizontalOverflow = HorizontalWrapMode.Wrap;
                float h = Mathf.Max(RowHeight, Measure(value) + 6f);
                ledgerRows[i].sizeDelta = new Vector2(LedgerWidth, h);
                (value.rectTransform.parent as RectTransform).sizeDelta = new Vector2(LedgerWidth - LabelWidth, h);
                (ledgerLabels[i].rectTransform.parent as RectTransform).sizeDelta = new Vector2(LabelWidth, h);
                ledgerRows[i].anchoredPosition = new Vector2(0f, -ledgerY);
                ledgerY += h + Rule;
            }
            y = Place(ledger, y + Gap, ledgerY);
            if (!string.IsNullOrEmpty(path.text)) y = Place(path.rectTransform.parent as RectTransform, y + Gap, Measure(path));
            else path.rectTransform.parent.gameObject.SetActive(false);

            // A whole number of 6-unit steps, so the page's edges stay on the 3-unit grid when centred in the band
            // (726 units tall at 1080).
            float height = Mathf.Ceil((y + 2f * FrontEndPanel.PageMargin) / 6f) * 6f;
            page.sizeDelta = new Vector2(PageWidth, height);
            page.anchoredPosition = Vector2.zero;
        }

        /// <summary>Puts <paramref name="block"/> at <paramref name="y"/> below the content's top; returns its bottom.</summary>
        private static float Place(RectTransform block, float y, float height)
        {
            block.gameObject.SetActive(true);
            block.anchoredPosition = new Vector2(0f, -PixelGrid.Snap(y));
            block.sizeDelta = new Vector2(block.sizeDelta.x, PixelGrid.Snap(height));
            return PixelGrid.Snap(y) + PixelGrid.Snap(height);
        }

        /// <summary>A text's wrapped height at its rect's width, rounded up to the grid.</summary>
        private static float Measure(Text text)
        {
            var rect = text.rectTransform.parent as RectTransform;
            // Measured at scale 1 in reference units, so the result doesn't depend on the canvas being laid out yet
            // (the first open can come on the frame the canvas is made, before its scale factor is set).
            var settings = text.GetGenerationSettings(new Vector2(rect.sizeDelta.x, 0f));
            settings.scaleFactor = 1f;
            settings.generationExtents = new Vector2(rect.sizeDelta.x, 0f);
            float h = new TextGenerator().GetPreferredHeight(text.text, settings);
            return Mathf.Ceil(h / PixelGrid.RefUnitsPerUiPixel) * PixelGrid.RefUnitsPerUiPixel;
        }

        /// <summary>Starts a new run (fresh seed) at the first door, skipping the title and the intro.</summary>
        public override void Confirm()
        {
            if (Director == null || !ValidIn(Director.State)) return;
            Screens.Hide();
            Director.RestartRun();
        }

        /// <summary>Deals a fresh run and shows the title over it (the same as boot). Click only.</summary>
        public void ReturnToTitle()
        {
            if (Director == null || !ValidIn(Director.State)) return;
            Screens.Hide();
            Director.RestartRun();
            TitleView.Open(Screens);
        }

        public override void Back() { } // no backing out of the summary
    }
}
