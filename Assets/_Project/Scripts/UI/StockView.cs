using System.Collections.Generic;
using DeckArpg.Core;
using DeckArpg.Gameplay;
using UnityEngine;
using UnityEngine.UI;

namespace DeckArpg.UI
{
    /// <summary>
    /// Sleight stock row above the hand (docs/specs/m5.9-ui-brand.md, "Stock"): three small card slots labelled
    /// DELIVERY / ELEMENT / MULTIPLIER, each a step higher than the last (a 0 shows "0", an arrow and what it mirrors),
    /// and a felt plate with the live partial preview ("SLEIGHT 12+ · Throw · Fire") over a bar draining toward the stock
    /// timeout. Hidden while nothing is stocked. Polls every frame because the timeout changes continuously.
    /// </summary>
    public sealed class StockView : MonoBehaviour
    {
        [SerializeField] private DeckRuntimeManager deck;

        public static readonly string[] SlotLabels = { "DELIVERY", "ELEMENT", "MULTIPLIER" };
        /// <summary>Layout in UI px from the row's bottom left.</summary>
        private const int SlotPitch = 60, SlotCentre0 = 30, SlotBottom = 12, PlateX = 186, PlateW = 214, RowH = 62;
        private const int TimeoutW = PlateW - 12;
        private static int K => PixelGrid.RefUnitsPerUiPixel;
        private static readonly Color TimeoutColor = UiPalette.Gold;

        private readonly CardFaceView[] slots = new CardFaceView[SleightRules.StockSize];
        private readonly GameObject[] mirrors = new GameObject[SleightRules.StockSize];
        private readonly Text[] mirrorTexts = new Text[SleightRules.StockSize];
        private RectTransform row;
        private Text preview;
        private Image timeoutFill;
        // What the slots/preview currently show; text is rebuilt only when a card or a shown value changes.
        private readonly RuntimeCardInstance[] shownCards = new RuntimeCardInstance[SleightRules.StockSize];
        private readonly int[] shownValues = new int[SleightRules.StockSize];
        private int shownCount = -1;

        public bool IsVisible => row != null && row.gameObject.activeSelf;
        /// <summary>What a slot reads: its value, "0→N" for a 0 mirroring N (drawn with the arrow sprite), or "".</summary>
        public string SlotText(int i) =>
            mirrors[i].activeSelf ? $"{slots[i].Value.text}→{mirrorTexts[i].text}" : slots[i].Value.text;
        public CardFaceView SlotFace(int i) => slots[i];
        public string PreviewText => preview.text;
        public float TimeoutFill01 => timeoutFill.rectTransform.localScale.x;

        public void Bind(DeckRuntimeManager deckManager)
        {
            deck = deckManager;
            Refresh();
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

        private void LateUpdate() => Refresh();

        private void Build()
        {
            var canvas = UiFactory.CreateOverlayCanvas(transform, "StockCanvas", sortingOrder: 1);
            var bottom = new Vector2(0.5f, 0f);
            var bottomLeft = Vector2.zero;
            row = UiFactory.CreateRect(canvas.transform, "Stock", bottom, bottom,
                new Vector2(0f, 351f), new Vector2((PlateX + PlateW) * K, RowH * K)); // above the hand's prompt plate
            var skin = UiSkin.Active;

            for (int i = 0; i < SleightRules.StockSize; i++)
            {
                int x = SlotCentre0 + i * SlotPitch;
                // Stepped 1 UI px higher per slot: a fan without rotating pixel art.
                slots[i] = CardFaceView.Create(row, $"StockSlot{i + 1}", CardFaceView.FaceSize.Parry, bottomLeft,
                    new Vector2(0.5f, 0f), new Vector2(x * K, (SlotBottom + i) * K));
                var labelPlate = RunWidgets.HudPlate(row, $"Label{i + 1}", bottomLeft, new Vector2(0.5f, 0f),
                    new Vector2(x * K, 0f), new Vector2((SlotPitch - 2) * K, 11 * K));
                UiFactory.CreateText(labelPlate.transform, "LabelText", UiType.Caption, TextAnchor.MiddleCenter,
                    UiPalette.MutedOnFelt).text = SlotLabels[i];

                // "→N" under a 0's value: the fonts have no arrow, so it is the skin's icon.
                var mirror = UiFactory.CreateRect(slots[i].Rect, "Mirror", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                    new Vector2(0f, 4 * K), new Vector2(26 * K, 9 * K));
                var arrow = UiFactory.CreateImage(mirror, "Arrow", new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                    new Vector2(0f, 0f), new Vector2(8 * K, 7 * K), skin != null ? UiPalette.Ivory : Color.clear);
                if (skin != null) arrow.sprite = skin.IconArrowRight;
                var number = UiFactory.CreateRect(mirror, "Number", new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                    new Vector2(10 * K, 0f), new Vector2(16 * K, 9 * K));
                mirrorTexts[i] = UiFactory.CreateText(number, "NumberText", UiType.Caption, TextAnchor.MiddleLeft,
                    UiPalette.Ivory);
                UiFactory.ReadableOutline(mirrorTexts[i], 0f);
                mirrorTexts[i].GetComponent<Outline>().effectColor = UiPalette.Ink;
                mirrors[i] = mirror.gameObject;
                mirrors[i].SetActive(false);
            }

            var plate = RunWidgets.HudPlate(row, "Summary", bottomLeft, bottomLeft, new Vector2(PlateX * K, SlotBottom * K),
                new Vector2(PlateW * K, (RowH - SlotBottom) * K));
            var title = UiFactory.CreateRect(plate.transform, "Label", new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(6 * K, -4 * K), new Vector2(60 * K, 9 * K));
            UiFactory.CreateText(title, "LabelText", UiType.Caption, TextAnchor.MiddleLeft, UiPalette.Gold).text = "STOCK";
            var previewRect = UiFactory.CreateRect(plate.transform, "Preview", new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(6 * K, -15 * K), new Vector2((PlateW - 12) * K, 22 * K));
            preview = UiFactory.CreateText(previewRect, "PreviewText", UiType.Caption, TextAnchor.UpperLeft, UiPalette.Ivory);
            preview.lineSpacing = 9f / 11f;

            UiFactory.CreateImage(plate.transform, "TimeoutBack", bottomLeft, bottomLeft, new Vector2(6 * K, 4 * K),
                new Vector2(TimeoutW * K, 2 * K), UiPalette.FeltLine);
            timeoutFill = UiFactory.CreateImage(plate.transform, "TimeoutFill", bottomLeft, bottomLeft,
                new Vector2(6 * K, 4 * K), new Vector2(TimeoutW * K, 2 * K), TimeoutColor);
            row.gameObject.SetActive(false);
        }

        private void Refresh()
        {
            if (row == null) return;
            var stock = deck != null ? deck.Cycle.Stock : null;
            bool visible = stock != null && stock.Count > 0;
            if (row.gameObject.activeSelf != visible) row.gameObject.SetActive(visible);
            if (!visible) return;

            if (StockChanged(stock))
            {
                for (int i = 0; i < SleightRules.StockSize; i++)
                {
                    var face = slots[i];
                    if (i >= stock.Count)
                    {
                        face.Clear();
                        face.SetFrame(UiPalette.FeltRaised);
                        face.SetDimmed(true);
                        mirrors[i].SetActive(false);
                        continue;
                    }
                    var card = stock[i];
                    int shown = shownValues[i];
                    face.ShowCard(card.Data, card.IsZeroBreaker ? "0" : RunUiText.Number(shown));
                    face.Value.text = card.IsZeroBreaker ? "0" : RunUiText.Number(shown);
                    face.Title.text = ""; // the label under the slot says what it does
                    face.SetPremium(card.IsPremium);
                    mirrors[i].SetActive(card.IsZeroBreaker);
                    mirrorTexts[i].text = card.IsZeroBreaker ? shown.ToString() : "";
                }
                preview.text = PreviewLine(stock);
            }

            // Only the timeout bar changes every frame. Scaling (not resizing) avoids a layout rebuild.
            float remaining = 1f - Mathf.Clamp01(deck.Cycle.StockIdleSeconds / SleightRules.StockTimeoutSeconds);
            timeoutFill.rectTransform.localScale = new Vector3(remaining, 1f, 1f);
        }

        /// <summary>Records the stocked cards and their shown values; true if anything differs from last frame.</summary>
        private bool StockChanged(IReadOnlyList<RuntimeCardInstance> stock)
        {
            bool changed = stock.Count != shownCount;
            shownCount = stock.Count;
            for (int i = 0; i < SleightRules.StockSize; i++)
            {
                var card = i < stock.Count ? stock[i] : null;
                int value = card != null ? SleightRules.PreviewSlotValue(stock, i) : 0;
                if (card != shownCards[i] || value != shownValues[i]) changed = true;
                shownCards[i] = card;
                shownValues[i] = value;
            }
            return changed;
        }

        /// <summary>"SLEIGHT 12+ · Throw · Fire" (+ = partial; the 3rd card fires it and sets the finisher multiplier).</summary>
        private static string PreviewLine(IReadOnlyList<RuntimeCardInstance> stock)
        {
            int total = SleightRules.PreviewTotal(stock);
            string plus = stock.Count < SleightRules.StockSize ? "+" : "";
            string line = $"SLEIGHT {total}{plus} · {RunUiText.DeliveryName(Resolve(stock, 0).Data)}";
            if (stock.Count > 1) line += $" · {Resolve(stock, 1).Data.Element}";
            if (stock.Count == SleightRules.StockSize - 1) line += "\n3rd card = finisher x(1 + v/10)";
            return line;
        }

        /// <summary>The card whose shape/element a slot shows: itself, or the best numbered card for a 0.</summary>
        private static RuntimeCardInstance Resolve(IReadOnlyList<RuntimeCardInstance> stock, int slot)
        {
            var card = stock[slot];
            if (!card.IsZeroBreaker) return card;
            RuntimeCardInstance best = null;
            foreach (var c in stock)
                if (!c.IsZeroBreaker && (best == null || c.GetEffectiveValue() > best.GetEffectiveValue())) best = c;
            return best ?? card;
        }
    }
}
