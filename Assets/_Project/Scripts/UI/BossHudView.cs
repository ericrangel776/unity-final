using System.Collections.Generic;
using DeckArpg.Core;
using DeckArpg.Gameplay;
using UnityEngine;
using UnityEngine.UI;

namespace DeckArpg.UI
{
    /// <summary>
    /// Boss-only top bar (docs/specs/m4-overview.md): name, HP, posture, the 3 hand cards face-up, a 15-pip deck counter
    /// (left / stocked / spent / deleted / burned) and the SLEIGHT / RELOADING / EXHAUSTED label. The queue order stays
    /// hidden. Binds on <see cref="RunDirector.BossSpawned"/>, hides when there's no live boss. Polls in LateUpdate
    /// (HP, posture and timers change every frame). Sorted below the run screens, so they hide it like the rest.
    /// M5.9 look: "BELFRY" in display text on a card-back tab with a Clubs seal pip, an ivory HP bar with a gold posture
    /// line, the hand as Chip faces, and the 15-card deck as a row of Chip faces: card backs while still to play, flipped
    /// to their state's colour once milled (stocked, spent, deleted, burned).
    /// </summary>
    public sealed class BossHudView : MonoBehaviour
    {
        public const int SortingOrder = 2;
        public const string BossName = "BELFRY";
        /// <summary>Layout in UI px; the bar hangs just under the run strip.</summary>
        private const int WidthPx = 300, HeightPx = 66, BarX = 104, DeckX = 62, DeckPitch = 15;
        private const float Width = WidthPx * 3f;
        private static int K => PixelGrid.RefUnitsPerUiPixel;
        private const int PipCount = RunContent.BossDeckSize;

        // See-through: the boss often stands right under the bar with the isometric camera.
        private const float BackAlpha = 0.55f;
        private static readonly Color HpColor = UiPalette.Ivory;
        private static readonly Color PostureColor = UiPalette.Gold;
        private static readonly Color BarBack = UiPalette.FeltLine;
        public static readonly Color SleightColor = new Color(0.75f, 0.35f, 1f);
        public static readonly Color ReloadColor = new Color(0.4f, 0.85f, 1f);
        public static readonly Color ExhaustedColor = new Color(1f, 0.45f, 0.2f);

        [Tooltip("Found in the scene if empty.")]
        [SerializeField] private RunDirector director;

        private BossEnemy boss;
        private GameObject panel;
        private Image hpFill, postureFill;
        private Text nameText, stateText, counterText;
        private readonly CardFaceView[] handCards = new CardFaceView[DeckCycle.HandSize];
        private readonly CardFaceView[] pips = new CardFaceView[PipCount];
        private readonly RuntimeCardInstance[] shownHand = new RuntimeCardInstance[DeckCycle.HandSize];
        private readonly string[] shownHandValues = { "-", "-", "-" }; // never a real value: the first refresh draws
        private readonly List<BossPip> pipState = new List<BossPip>();
        private (BossState state, int tenths, int sleight) shownState = ((BossState)(-1), -1, -1);
        private (int left, int stocked, int spent, int deleted, int burned, bool midCycle) shownCounter = (-1, -1, -1, -1, -1, false);

        public BossEnemy Boss => boss;
        public bool IsVisible => panel != null && panel.activeSelf;
        public string NameText => nameText.text;
        public string StateText => stateText.text;
        public string CounterText => counterText.text;
        public string HandValue(int slot) => handCards[slot].Value.text;
        /// <summary>The boss deck's chip for pip <paramref name="index"/>: a card back while that card is still to play.</summary>
        public CardFaceView DeckChip(int index) => pips[index];
        public float HpFill01 => hpFill.rectTransform.localScale.x;
        public float PostureFill01 => postureFill.rectTransform.localScale.x;
        public IReadOnlyList<BossPip> Pips => pipState;

        private void Awake()
        {
            if (director == null) director = FindAnyObjectByType<RunDirector>();
            Build();
            if (director != null)
            {
                director.BossSpawned += Bind;
                if (director.Boss != null) Bind(director.Boss);
            }
        }

        private void OnDestroy()
        {
            if (director != null) director.BossSpawned -= Bind;
        }

        /// <summary>Shows <paramref name="target"/> (null hides the bar).</summary>
        public void Bind(BossEnemy target)
        {
            boss = target;
            Refresh();
        }

        private void Build()
        {
            var canvas = UiFactory.CreateOverlayCanvas(transform, "BossHudCanvas", SortingOrder);
            var skin = UiSkin.Active;
            var top = new Vector2(0.5f, 1f);
            var rect = RunWidgets.HudPlate(canvas.transform, "BossBar", top, top,
                new Vector2(0f, -(RunHudStripView.BottomFromTop + 2 * K)), new Vector2(Width, HeightPx * K), BackAlpha)
                .rectTransform;
            panel = rect.gameObject;

            // Name on a card-back tab, with the Clubs seal pip.
            var tab = UiFactory.CreateFrame(rect, "NameTab", new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(4 * K, -3 * K), new Vector2(96 * K, 18 * K), skin != null ? skin.TabCardBack : null,
                skin != null ? Color.white : UiPalette.CardBack);
            nameText = Label(tab.rectTransform, "Name", new Vector2(4 * K, 0f), new Vector2(78 * K, 18 * K),
                UiType.Heading, TextAnchor.MiddleLeft, UiPalette.GoldLight);
            nameText.text = BossName;
            var seal = UiFactory.CreateImage(tab.rectTransform, "Seal", new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
                new Vector2(-4 * K, 0f), new Vector2(7 * K, 7 * K), UiPalette.Clubs);
            if (skin != null) seal.sprite = skin.IconPipFull;
            stateText = Label(rect, "State", new Vector2(BarX * K, -3 * K), new Vector2((WidthPx - BarX - 4) * K, 9 * K),
                UiType.Caption, TextAnchor.MiddleRight, Color.white);

            hpFill = Bar(rect, "Hp", BarX, 14, WidthPx - BarX - 4, 6, HpColor);
            postureFill = Bar(rect, "Posture", 4, 23, WidthPx - 8, 2, PostureColor);

            // Hand: 3 face-up Chip faces on the left.
            for (int i = 0; i < DeckCycle.HandSize; i++)
                handCards[i] = CardFaceView.Create(rect, $"BossCard{i + 1}", CardFaceView.FaceSize.Chip,
                    new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2((4 + i * 18) * K, -28 * K));

            // Deck: 15 Chip faces, overlapping by a pixel, and a line of text.
            for (int i = 0; i < PipCount; i++)
                pips[i] = CardFaceView.Create(rect, $"Pip{i + 1}", CardFaceView.FaceSize.Chip, new Vector2(0f, 1f),
                    new Vector2(0f, 1f), new Vector2((DeckX + i * DeckPitch) * K, -28 * K));
            counterText = Label(rect, "Counter", new Vector2(DeckX * K, -53 * K), new Vector2((WidthPx - DeckX - 4) * K, 9 * K),
                UiType.Caption, TextAnchor.MiddleLeft, UiPalette.MutedOnFelt);
            panel.SetActive(false);
        }

        private static Text Label(RectTransform parent, string name, Vector2 pos, Vector2 size, int fontSize,
            TextAnchor anchor, Color color)
        {
            var r = UiFactory.CreateRect(parent, name, new Vector2(0f, 1f), new Vector2(0f, 1f), pos, size);
            return UiFactory.CreateText(r, name + "Text", fontSize, anchor, color);
        }

        /// <summary>A bar in UI px: a 1-px ink edge, the felt-line track and the fill (scaled from the left).</summary>
        private static Image Bar(RectTransform parent, string name, int x, int y, int width, int height, Color color)
        {
            UiFactory.CreateImage(parent, name + "Edge", new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2((x - 1) * K, -(y - 1) * K), new Vector2((width + 2) * K, (height + 2) * K), UiPalette.Ink);
            UiFactory.CreateImage(parent, name + "Back", new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(x * K, -y * K), new Vector2(width * K, height * K), BarBack);
            var fill = UiFactory.CreateImage(parent, name + "Fill", new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(x * K, -y * K), new Vector2(width * K, height * K), color);
            fill.rectTransform.pivot = new Vector2(0f, 1f); // scale from the left edge
            fill.rectTransform.anchoredPosition = new Vector2(x * K, -y * K);
            return fill;
        }

        private void LateUpdate() => Refresh();

        private void Refresh()
        {
            if (panel == null) return;
            bool show = boss != null && boss.Status != null && !boss.Status.IsDead;
            if (panel.activeSelf != show) panel.SetActive(show);
            if (!show) return;

            var status = boss.Status;
            hpFill.rectTransform.localScale = new Vector3(status.MaxHp > 0 ? Mathf.Clamp01(status.Hp / (float)status.MaxHp) : 0f, 1f, 1f);
            postureFill.rectTransform.localScale = new Vector3(status.MaxPosture > 0f ? Mathf.Clamp01(status.Posture / status.MaxPosture) : 0f, 1f, 1f);

            int sleight = boss.PendingSleight.HasValue ? boss.PendingSleight.Value.Value : 0;
            // The state line shows tenths of a second: rebuild it only when the state, the tenth or the value changes.
            var nowState = (boss.State, (int)System.Math.Round(Mathf.Max(0f, boss.StateRemaining) * 10f, System.MidpointRounding.AwayFromZero), sleight);
            if (nowState != shownState)
            {
                shownState = nowState;
                stateText.text = RunUiText.BossState(boss.State, boss.StateRemaining, sleight);
            }
            stateText.color = boss.State == BossState.SleightWindup ? SleightColor
                : boss.State == BossState.ReloadWindow ? ReloadColor
                : boss.State == BossState.Exhausted ? ExhaustedColor : new Color(0.7f, 0.7f, 0.75f);

            var cycle = boss.Deck.Cycle;
            int inHand = 0;
            for (int i = 0; i < DeckCycle.HandSize; i++)
            {
                var card = cycle.Hand[i];
                if (card != null) inHand++;
                var face = handCards[i];
                string value = card != null ? RunUiText.Number(card.GetEffectiveValue()) : "";
                if (card == shownHand[i] && value == shownHandValues[i]) continue; // unchanged
                shownHand[i] = card;
                shownHandValues[i] = value;
                if (card == null)
                {
                    face.Clear();
                    face.SetFrame(UiPalette.FeltRaised);
                    face.SetDimmed(true);
                }
                else
                {
                    face.ShowCard(card.Data, value);
                    face.Value.text = value;
                }
            }

            int left = cycle.DrawCount + inHand;
            bool midCycle = boss.State == BossState.Idle || boss.State == BossState.SleightWindup;
            var nowCounter = (left, cycle.StockCount, cycle.DiscardCount, cycle.DeletedThisCycleCount, cycle.BurnedCount, midCycle);
            if (nowCounter == shownCounter) return;
            shownCounter = nowCounter;
            pipState.Clear();
            pipState.AddRange(RunUiText.BossPips(left, cycle.StockCount, cycle.DiscardCount,
                cycle.DeletedThisCycleCount, cycle.BurnedCount));
            for (int i = 0; i < PipCount; i++)
            {
                // Still to play: a card back. Milled: flipped face-up in its state's colour.
                bool toPlay = i < pipState.Count && pipState[i] == BossPip.Left;
                pips[i].SetBurned(toPlay);
                if (!toPlay) pips[i].SetFrame(i < pipState.Count ? PipColor(pipState[i]) : BarBack);
            }
            counterText.text = RunUiText.BossCounter(left, cycle.StockCount, cycle.DiscardCount,
                cycle.DeletedThisCycleCount, cycle.BurnedCount, BossRules.ExhaustDeleteThreshold, midCycle);
        }


        private static Color PipColor(BossPip pip)
        {
            switch (pip)
            {
                case BossPip.Left: return UiPalette.Ivory;
                case BossPip.Stocked: return SleightColor;
                case BossPip.Spent: return UiPalette.FeltRaised;
                case BossPip.Deleted: return UiPalette.Oxblood;
                default: return new Color(0.55f, 0.3f, 0.1f);
            }
        }
    }
}
