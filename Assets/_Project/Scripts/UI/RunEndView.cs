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
    public sealed class RunEndView : RunScreen
    {
        private static readonly Color VictoryColor = RunWidgets.Gold;
        private static readonly Color DefeatColor = new Color(0.95f, 0.4f, 0.35f);

        private Text title, story, guestBook, stats, path;

        public bool Won { get; private set; }
        public string TitleText => title.text;
        /// <summary>The victory outro or the defeat line, one line per row.</summary>
        public string StoryText => story.text;
        /// <summary>The guest-book heading and tally; empty on a victory.</summary>
        public string GuestBookText => guestBook.gameObject.activeSelf ? guestBook.text : string.Empty;
        public string StatsText => stats.text;
        public string PathText => path.text;

        protected override void Build(RectTransform root)
        {
            var centre = new Vector2(0.5f, 0.5f);
            title = RunWidgets.Label(root, "Title", centre, centre, new Vector2(0f, 330f), new Vector2(1200f, 110f), 96,
                TextAnchor.MiddleCenter, Color.white);
            story = RunWidgets.Label(root, "Story", centre, centre, new Vector2(0f, 195f), new Vector2(1600f, 150f), 28,
                TextAnchor.MiddleCenter, Color.white, wrap: true);
            story.lineSpacing = 1.3f;
            guestBook = RunWidgets.Label(root, "GuestBook", centre, centre, new Vector2(0f, 75f), new Vector2(1600f, 90f), 30,
                TextAnchor.MiddleCenter, RunWidgets.Gold, wrap: true);
            stats = RunWidgets.Label(root, "Stats", centre, centre, new Vector2(0f, -80f), new Vector2(1000f, 200f), 30,
                TextAnchor.MiddleCenter, Color.white);
            path = RunWidgets.Label(root, "Path", centre, centre, new Vector2(0f, -215f), new Vector2(1600f, 70f), 24,
                TextAnchor.MiddleCenter, RunWidgets.Muted, wrap: true);
            RunWidgets.TextButton(root, "Restart", centre, centre, new Vector2(-400f, -320f), new Vector2(360f, 70f),
                "New run", Confirm, out _);
            RunWidgets.TextButton(root, "ReturnToTitle", centre, centre, new Vector2(0f, -320f), new Vector2(360f, 70f),
                "Return to title", ReturnToTitle, out _);
            // Click only: the number keys are also card keys, and a player mashing them as they die must not quit.
            RunWidgets.TextButton(root, "Quit", centre, centre, new Vector2(400f, -320f), new Vector2(360f, 70f),
                "Quit", GameQuit.Quit, out _);
            RunWidgets.Hint(root).text = "Enter: new run   ·   click Return to title or Quit";
            if (Director != null) Director.RunEnded += Open;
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

        public override bool ValidIn(RunDirectorState state) =>
            state == RunDirectorState.Victory || state == RunDirectorState.Defeat;

        public override void Refresh()
        {
            var run = Director != null ? Director.Run : null;
            if (run == null) return;
            title.text = Won ? "VICTORY" : "DEFEAT";
            title.color = Won ? VictoryColor : DefeatColor;
            story.text = FrontEndText.Lines(Won ? FrontEndText.VictoryOutro : FrontEndText.DefeatLines);
            // The defeat already added its mark (RunDirector), so the tally shown includes this run.
            guestBook.gameObject.SetActive(!Won);
            guestBook.text = FrontEndText.GuestBookHeader + "\n" + FrontEndText.GuestBookLine(GuestBook.Attempts);
            stats.text =
                $"Rooms cleared  {RunUiText.RoomsCleared(run)}/{RunState.BossRoom}\n" +
                $"Average Intensity  {RunUiText.AverageIntensity(run)}\n" +
                $"Pips  {run.Currency}   ·   Deck  {run.Deck.Count} cards\n" +
                RunUiText.Relics(run.Relics, 0);
            path.text = RunUiText.Path(run);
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
