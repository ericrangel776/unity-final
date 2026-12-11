using System.Collections.Generic;
using DeckArpg.Core;
using DeckArpg.Gameplay;
using UnityEngine;
using UnityEngine.UI;

namespace DeckArpg.UI
{
    /// <summary>
    /// The player's full draw order as a row of Chip card faces along the bottom edge, next card leftmost
    /// (docs/specs/m4-overview.md, restyled in m5.9-ui-brand.md). Redrawn on every deck change (play, draw, reload,
    /// shuffle). A chip is always 16x22 UI px: as the queue grows the chips overlap like a fanned stack (each later chip
    /// on top, its value centred in the part that shows) down to a minimum visible width; past that the tail collapses
    /// into a <c>+N</c> chip. An empty queue shows <c>Reload</c>.
    /// </summary>
    public sealed class DrawQueueStripView : MonoBehaviour
    {
        [SerializeField] private DeckRuntimeManager deck;

        /// <summary>The row's width for the chips' visible parts (reference units); the last chip shows whole past it.</summary>
        public const float StripWidth = 615f;
        /// <summary>A chip's visible width (reference units): the whole chip, down to a sliver that still shows its value.</summary>
        public const float MaxChipWidth = 48f;
        public const float MinChipWidth = 27f;
        public const float Gap = 3f;
        private const float ChipHeight = 66f;
        private const float LabelWidth = 72f;
        private static int K => PixelGrid.RefUnitsPerUiPixel;

        private static readonly Color EmptyColor = UiPalette.MutedOnFelt;

        private readonly List<CardFaceView> chips = new List<CardFaceView>();
        private readonly List<string> shown = new List<string>();
        private RectTransform row;
        private Text emptyText;

        /// <summary>Visible chip labels, left to right (a trailing <c>+N</c> chip included). Empty when the queue is.</summary>
        public IReadOnlyList<string> ChipLabels => shown;
        public bool ShowsReload => emptyText != null && emptyText.transform.parent.gameObject.activeSelf;
        /// <summary>The chip faces in use, left to right.</summary>
        public CardFaceView ChipFace(int index) => chips[index];

        public void Bind(DeckRuntimeManager deckManager)
        {
            Unsubscribe();
            deck = deckManager;
            Subscribe();
            Refresh();
        }

        /// <summary>How many chips fit at the minimum width.</summary>
        public static int Capacity => Mathf.FloorToInt((StripWidth + Gap) / (MinChipWidth + Gap));

        /// <summary>
        /// Visible chip width for <paramref name="count"/> chips, clamped to [min, max] and floored to whole UI px.
        /// </summary>
        public static float ChipWidth(int count)
        {
            if (count <= 0) return MaxChipWidth;
            float w = Mathf.Clamp((StripWidth + Gap) / count - Gap, MinChipWidth, MaxChipWidth);
            return Mathf.Max(MinChipWidth, Mathf.Floor(w / K) * K);
        }

        private void Awake()
        {
            if (deck == null)
            {
                var player = FindAnyObjectByType<PlayerCombatInput>();
                if (player != null) deck = player.GetComponent<DeckRuntimeManager>();
            }
            Build();
        }

        private void OnEnable()
        {
            Subscribe();
            Refresh();
        }

        private void OnDisable() => Unsubscribe();

        private void Subscribe()
        {
            if (deck != null && isActiveAndEnabled) deck.Changed += Refresh;
        }

        private void Unsubscribe()
        {
            if (deck != null) deck.Changed -= Refresh;
        }

        private void Build()
        {
            var canvas = UiFactory.CreateOverlayCanvas(transform, "DrawQueueCanvas", sortingOrder: 1);
            float rowWidth = StripWidth + MaxChipWidth - MinChipWidth; // the last chip shows whole
            var root = UiFactory.CreateRect(canvas.transform, "DrawQueue", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 6f), new Vector2(LabelWidth + rowWidth, ChipHeight));

            var label = RunWidgets.HudPlate(root, "Label", new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), Vector2.zero,
                new Vector2(LabelWidth - 6f, 33f));
            UiFactory.CreateText(label.transform, "LabelText", UiType.Caption, TextAnchor.MiddleCenter, UiPalette.Ivory)
                .text = "NEXT";

            row = UiFactory.CreateRect(root, "Chips", new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                new Vector2(LabelWidth, 0f), new Vector2(rowWidth, ChipHeight));
            var empty = RunWidgets.HudPlate(row, "Empty", new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), Vector2.zero,
                new Vector2(120f, 33f));
            emptyText = UiFactory.CreateText(empty.transform, "EmptyText", UiType.Caption, TextAnchor.MiddleCenter,
                EmptyColor);
            emptyText.text = "Reload";
        }

        private CardFaceView Chip(int i)
        {
            while (chips.Count <= i)
                chips.Add(CardFaceView.Create(row, $"Chip{chips.Count + 1}", CardFaceView.FaceSize.Chip,
                    new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), Vector2.zero));
            return chips[i];
        }

        /// <summary>Centres a chip's value in the <paramref name="visiblePx"/> UI px that show of it.</summary>
        private static void FitValue(CardFaceView chip, int visiblePx)
        {
            var box = (RectTransform)chip.Value.rectTransform.parent;
            box.sizeDelta = new Vector2(Mathf.Min(visiblePx, CardFaceView.ChipPx.x) * K, box.sizeDelta.y);
        }

        private void Refresh()
        {
            if (row == null) return;
            shown.Clear();
            var cards = new List<RuntimeCardInstance>();
            if (deck != null) cards.AddRange(deck.Cycle.DrawOrder);

            // Over capacity: the last chip becomes "+N" for everything that doesn't fit.
            bool overflow = cards.Count > Capacity;
            int cardChips = overflow ? Capacity - 1 : cards.Count;
            int total = overflow ? Capacity : cards.Count;
            float width = ChipWidth(total);
            int visiblePx = Mathf.RoundToInt((width + Gap) / K) - 1; // what the next chip leaves showing

            for (int i = 0; i < total; i++)
            {
                var chip = Chip(i);
                chip.gameObject.SetActive(true);
                chip.Rect.anchoredPosition = new Vector2(i * (width + Gap), 0f);
                if (i < cardChips)
                {
                    var card = cards[i];
                    string value = card.GetEffectiveValue().ToString();
                    chip.ShowCard(card.Data, value);
                    chip.Value.text = value;
                    chip.SetPremium(card.IsPremium);
                }
                else
                {
                    chip.Clear();
                    chip.SetFrame(UiPalette.FeltRaised);
                    chip.Value.text = $"+{cards.Count - cardChips}";
                }
                FitValue(chip, i == total - 1 ? CardFaceView.ChipPx.x : visiblePx); // the last chip shows whole
                shown.Add(chip.Value.text);
            }
            for (int i = total; i < chips.Count; i++) chips[i].gameObject.SetActive(false);
            emptyText.transform.parent.gameObject.SetActive(cards.Count == 0);
        }
    }
}
