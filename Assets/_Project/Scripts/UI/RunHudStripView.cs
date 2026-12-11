using DeckArpg.Gameplay;
using UnityEngine;
using UnityEngine.UI;

namespace DeckArpg.UI
{
    /// <summary>
    /// Always-on strip along the top edge during a run: room, currency, Momentum pips and relics (with Ashen stacks).
    /// Polls in LateUpdate: the values change from many places (rewards, shop, relic effects) and the strip is tiny.
    /// Drawn above the run screens' dim (higher sorting order) so currency stays readable while shopping; it has no
    /// raycast targets, so it never blocks a click.
    /// </summary>
    public sealed class RunHudStripView : MonoBehaviour
    {
        public const int SortingOrder = RunScreens.SortingOrder + 10;
        public const int FieldFontSize = 26;
        /// <summary>The relic row shrinks to fit its cell, but never below 70% of the field size.</summary>
        public const int MinRelicsFontSize = 18;
        /// <summary>Where the strip sits, in reference pixels (1920x1080) down from the top of the screen.</summary>
        public const float TopOffset = 84f, Height = 56f;
        /// <summary>The strip's bottom edge, down from the top: on-screen labels stay below it.</summary>
        public const float BottomFromTop = TopOffset + Height;
        private static readonly Color Back = new Color(0.05f, 0.06f, 0.08f, 0.75f);
        private static readonly Color Momentum = new Color(1f, 0.55f, 0.25f);

        [Tooltip("Found in the scene if empty.")]
        [SerializeField] private RunDirector director;

        private GameObject strip;
        private Text room, currency, momentum, relics;
        private GameObject burnChip, chillChip;
        private Text burnText, chillText;
        private ElementStatusEffects playerEffects;
        // Last inputs drawn; text is rebuilt only when these change (LateUpdate runs every frame).
        private (int room, int currency, int stacks, int relicCount, int ashen) shown = (-1, -1, -1, -1, -1);
        private int shownBurnTenths = -1, shownChillTenths = -1;

        public bool IsVisible => strip != null && strip.activeSelf;
        /// <summary>The player's BURN / CHILL chips, shown only while the status lasts.</summary>
        public bool IsBurnChipVisible => burnChip != null && burnChip.activeInHierarchy;
        public bool IsChillChipVisible => chillChip != null && chillChip.activeInHierarchy;
        public string BurnChipText => burnText.text;
        public string ChillChipText => chillText.text;
        public string RoomText => room.text;
        public string CurrencyText => currency.text;
        public string MomentumText => momentum.text;
        public string RelicsText => relics.text;
        public int RelicsFontSize => relics.fontSize;
        /// <summary>How far the relic row runs past its cell, in pixels (0 or less = it fits).</summary>
        public float RelicsOverflow => relics.preferredWidth - relics.rectTransform.rect.width;

        private void Awake()
        {
            if (director == null) director = FindAnyObjectByType<RunDirector>();
            Build();
        }

        private void Build()
        {
            var canvas = UiFactory.CreateOverlayCanvas(transform, "RunHudCanvas", SortingOrder);
            var rect = UiFactory.CreateImage(canvas.transform, "Strip", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -TopOffset), new Vector2(1400f, Height), Back).rectTransform;
            strip = rect.gameObject;

            room = Field(rect, "Room", 0f, 220f, Color.white);
            currency = Field(rect, "Currency", 220f, 200f, RunWidgets.Gold);
            momentum = Field(rect, "Momentum", 420f, 300f, Momentum);
            relics = Field(rect, "Relics", 720f, 680f, Color.white);
            // M5.9 step 2: the relic row keeps the built-in font and its shrink-to-fit until step 6 lays the strip out
            // again. The pixel fonts are too wide for seven relics in this cell, even at the minimum size, and they
            // must not shrink to sizes that aren't whole multiples (docs/specs/m5.9-ui-brand.md, Edge cases).
            UiFactory.UseBuiltinFont(relics, FieldFontSize);
            burnChip = Chip(rect, "BurnChip", 0f, ElementColors.For(Core.Element.Fire), out burnText);
            chillChip = Chip(rect, "ChillChip", 170f, ElementColors.For(Core.Element.Ice), out chillText);
            strip.SetActive(false);
        }

        /// <summary>A small status chip hanging under the strip's left edge.</summary>
        private static GameObject Chip(RectTransform parent, string name, float x, Color color, out Text label)
        {
            var image = UiFactory.CreateImage(parent, name, new Vector2(0f, 0f), new Vector2(0f, 1f),
                new Vector2(x + 20f, -6f), new Vector2(150f, 40f), new Color(color.r, color.g, color.b, 0.85f));
            label = UiFactory.CreateText(image.transform, name + "Text", 22, TextAnchor.MiddleCenter, Color.black);
            image.gameObject.SetActive(false);
            return image.gameObject;
        }

        private static Text Field(RectTransform parent, string name, float x, float width, Color color)
        {
            var cell = UiFactory.CreateRect(parent, name, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                new Vector2(x + 20f, 0f), new Vector2(width - 20f, 56f));
            return UiFactory.CreateText(cell, name + "Text", FieldFontSize, TextAnchor.MiddleLeft, color);
        }

        private void LateUpdate() => Refresh();

        public void Refresh()
        {
            var run = director != null ? director.Run : null;
            bool visible = run != null;
            if (strip.activeSelf != visible) strip.SetActive(visible);
            if (!visible) return;

            int ashen = director.PlayerRelics != null ? director.PlayerRelics.AshenStacks : 0;
            var now = (run.RoomNumber, run.Currency, run.Momentum.Stacks, run.Relics.Count, ashen);
            if (now != shown)
            {
                // Relics are only ever added, so the count stands in for the set.
                if (now.RoomNumber != shown.room) room.text = RunUiText.Room(run.RoomNumber);
                if (now.Currency != shown.currency) currency.text = $"Pips {run.Currency}";
                if (now.Stacks != shown.stacks) momentum.text = RunUiText.Momentum(run.Momentum.Stacks);
                if (now.Count != shown.relicCount || ashen != shown.ashen)
                {
                    relics.text = RunUiText.Relics(run.Relics, ashen);
                    FitOneLine(relics, FieldFontSize, MinRelicsFontSize);
                }
                shown = now;
            }

            if (playerEffects == null && director.Player != null)
                playerEffects = director.Player.GetComponent<ElementStatusEffects>();
            bool burning = playerEffects != null && playerEffects.IsBurning;
            bool chilled = playerEffects != null && playerEffects.IsChilled;
            if (burnChip.activeSelf != burning) burnChip.SetActive(burning);
            if (chillChip.activeSelf != chilled) chillChip.SetActive(chilled);
            if (burning) SetChip(burnText, "BURN", playerEffects.BurnRemaining, ref shownBurnTenths);
            if (chilled) SetChip(chillText, "CHILL", playerEffects.ChillRemaining, ref shownChillTenths);
        }

        /// <summary>Shrinks a one-line text until it fits its cell, but not below <paramref name="minSize"/>.</summary>
        private static void FitOneLine(Text text, int maxSize, int minSize)
        {
            float width = text.rectTransform.rect.width;
            int size = maxSize;
            text.fontSize = size;
            while (size > minSize && text.preferredWidth > width) text.fontSize = --size;
        }

        private static void SetChip(Text text, string label, float secondsLeft, ref int shownTenths)
        {
            // The chip shows tenths of a second, so only a new tenth needs a new string.
            int tenths = Mathf.CeilToInt(Mathf.Max(0f, secondsLeft) * 10f - 1e-4f);
            if (tenths == shownTenths) return;
            shownTenths = tenths;
            text.text = RunUiText.StatusChip(label, secondsLeft);
        }
    }
}
