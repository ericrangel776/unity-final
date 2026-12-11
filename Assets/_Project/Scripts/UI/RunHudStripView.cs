using DeckArpg.Gameplay;
using UnityEngine;
using UnityEngine.UI;

namespace DeckArpg.UI
{
    /// <summary>
    /// Always-on strip along the top edge during a run (docs/specs/m5.9-ui-brand.md, "In-run HUD"), as felt plates:
    /// Room (six tiny card backs: cleared rooms ivory, the current one lifted), Pips (the number in gold), Momentum (three
    /// pip icons, empty or gold) and the relics (with Ashen stacks). The relic row reads in the body font; when it doesn't
    /// fit it steps down to the caption size, and past that it ends in "+N". BURN / CHILL hang under the left end as small
    /// element-coloured plates. Polls in LateUpdate: the values change from many places (rewards, shop, relic effects)
    /// and the strip is tiny. Drawn above the run screens' dim (higher sorting order) so currency stays readable while
    /// shopping; it has no raycast targets, so it never blocks a click.
    /// </summary>
    public sealed class RunHudStripView : MonoBehaviour
    {
        public const int SortingOrder = RunScreens.SortingOrder + 10;
        /// <summary>The relic row's size: the body font at n = 1.</summary>
        public const int FieldFontSize = UiType.Body;
        /// <summary>The relic row steps down to the caption (display font) and no further; then it ends in "+N".</summary>
        public const int MinRelicsFontSize = UiType.Caption;
        /// <summary>Where the strip sits, in reference pixels (1920x1080) down from the top of the screen.</summary>
        public const float TopOffset = 84f, Height = 54f;
        /// <summary>The strip's bottom edge, down from the top: on-screen labels stay below it.</summary>
        public const float BottomFromTop = TopOffset + Height;
        /// <summary>Plate widths in UI px, left to right; the relics plate takes the rest of <see cref="WidthPx"/>.</summary>
        public const int WidthPx = 624, RoomPx = 56, PipsPx = 58, MomentumPx = 92, GapPx = 3;
        private const int BackW = 6, BackH = 9, BackPitch = 8, LiftPx = 2;
        private static int K => PixelGrid.RefUnitsPerUiPixel;
        private static readonly Color Momentum = new Color(1f, 0.55f, 0.25f);

        [Tooltip("Found in the scene if empty.")]
        [SerializeField] private RunDirector director;

        private GameObject strip;
        private Text currency, momentum, relics;
        private readonly Image[] roomBacks = new Image[Core.RunState.BossRoom];
        private readonly Image[] momentumPips = new Image[Core.Momentum.MaxStacks];
        private string roomLabel = "", momentumLabel = "";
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
        /// <summary>"Room 2/6": what the six card backs show.</summary>
        public string RoomText => roomLabel;
        public string CurrencyText => currency.text;
        /// <summary>"Momentum ●○○": the label and what the pip icons show (the fonts have no pip glyphs).</summary>
        public string MomentumText => momentumLabel;
        public string RelicsText => relics.text;
        public int RelicsFontSize => relics.fontSize;
        /// <summary>How far the relic row runs past its cell, in pixels (0 or less = it fits).</summary>
        public float RelicsOverflow => relics.preferredWidth - relics.rectTransform.rect.width;
        /// <summary>A room back's state for tests and captures: ivory once cleared, lifted while current.</summary>
        public bool IsRoomCleared(int index) => roomBacks[index].color == UiPalette.Ivory;
        public bool IsRoomLifted(int index) => roomBacks[index].transform.parent.localPosition.y > 0.5f;
        public bool IsMomentumPipFull(int index) => momentumPips[index].color == UiPalette.Gold;

        private void Awake()
        {
            if (director == null) director = FindAnyObjectByType<RunDirector>();
            Build();
        }

        private void Build()
        {
            var canvas = UiFactory.CreateOverlayCanvas(transform, "RunHudCanvas", SortingOrder);
            var rect = UiFactory.CreateRect(canvas.transform, "Strip", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -TopOffset), new Vector2(WidthPx * K, Height));
            strip = rect.gameObject;
            var skin = UiSkin.Active;

            int x = 0;
            var room = Plate(rect, "Room", ref x, RoomPx);
            int backsX = (RoomPx - (roomBacks.Length - 1) * BackPitch - BackW) / 2;
            for (int i = 0; i < roomBacks.Length; i++)
            {
                // A 1-px ink edge around the back's colour; the slot moves up while it's the current room.
                var slot = UiFactory.CreateRect(room, $"Room{i + 1}", new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                    new Vector2((backsX + i * BackPitch) * K, 0f), new Vector2(BackW * K, BackH * K));
                UiFactory.CreateImage(slot, "Edge", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero,
                    new Vector2(BackW * K, BackH * K), UiPalette.Ink);
                roomBacks[i] = UiFactory.CreateImage(slot, "Back", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                    Vector2.zero, new Vector2((BackW - 2) * K, (BackH - 2) * K), UiPalette.CardBack);
            }

            currency = Field(Plate(rect, "Currency", ref x, PipsPx), "Currency", TextAnchor.MiddleCenter, RunWidgets.Gold);

            var momentumPlate = Plate(rect, "Momentum", ref x, MomentumPx);
            momentum = Field(momentumPlate, "Momentum", TextAnchor.MiddleLeft, Momentum);
            momentum.text = "Momentum";
            for (int i = 0; i < momentumPips.Length; i++)
            {
                momentumPips[i] = UiFactory.CreateImage(momentumPlate, $"Pip{i + 1}", new Vector2(0f, 0.5f),
                    new Vector2(0f, 0.5f), new Vector2((MomentumPx - 4 - (momentumPips.Length - i) * 9) * K, 0f),
                    new Vector2(7 * K, 7 * K), UiPalette.MutedOnFelt);
                if (skin != null) momentumPips[i].sprite = skin.IconPipFull;
            }

            relics = Field(Plate(rect, "Relics", ref x, WidthPx - x), "Relics", TextAnchor.MiddleLeft, UiPalette.Ivory);

            burnChip = Chip(rect, "BurnChip", 0, ElementColors.For(Core.Element.Fire), out burnText);
            chillChip = Chip(rect, "ChillChip", 64, ElementColors.For(Core.Element.Ice), out chillText);
            strip.SetActive(false);
        }

        /// <summary>The next felt plate along the strip, <paramref name="width"/> UI px wide.</summary>
        private static RectTransform Plate(RectTransform strip, string name, ref int x, int width)
        {
            var plate = RunWidgets.HudPlate(strip, name, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                new Vector2(x * K, 0f), new Vector2(width * K, Height)).rectTransform;
            x += width + GapPx;
            return plate;
        }

        /// <summary>A small element-coloured status plate (ink edge) hanging under the strip's left end.</summary>
        private static GameObject Chip(RectTransform parent, string name, int x, Color color, out Text label)
        {
            var skin = UiSkin.Active;
            var image = UiFactory.CreateFrame(parent, name, new Vector2(0f, 0f), new Vector2(0f, 1f),
                new Vector2(x * K, -2 * K), new Vector2(60 * K, 13 * K), skin != null ? skin.PlateTint : null,
                new Color(color.r, color.g, color.b, 1f));
            label = UiFactory.CreateText(image.transform, name + "Text", UiType.Caption, TextAnchor.MiddleCenter,
                CardFaceView.TextOn(color));
            UiFactory.NoShadow(label);
            image.gameObject.SetActive(false);
            return image.gameObject;
        }

        private static Text Field(RectTransform plate, string name, TextAnchor alignment, Color color)
        {
            var text = UiFactory.CreateText(plate, name + "Text", UiType.Caption, alignment, color);
            text.rectTransform.offsetMin = new Vector2(6 * K, 0f);
            text.rectTransform.offsetMax = new Vector2(-6 * K, 0f);
            return text;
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
                if (now.RoomNumber != shown.room) ShowRoom(run.RoomNumber);
                if (now.Currency != shown.currency) currency.text = $"Pips {run.Currency}";
                if (now.Stacks != shown.stacks) ShowMomentum(run.Momentum.Stacks);
                if (now.Count != shown.relicCount || ashen != shown.ashen) FitRelics(run.Relics, ashen);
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

        private void ShowRoom(int roomNumber)
        {
            roomLabel = RunUiText.Room(roomNumber);
            for (int i = 0; i < roomBacks.Length; i++)
            {
                int number = i + 1;
                roomBacks[i].color = number < roomNumber ? UiPalette.Ivory : UiPalette.CardBack;
                roomBacks[i].transform.parent.localPosition = new Vector3(roomBacks[i].transform.parent.localPosition.x,
                    number == roomNumber ? LiftPx * K : 0f, 0f);
            }
        }

        private void ShowMomentum(int stacks)
        {
            momentumLabel = RunUiText.Momentum(stacks);
            for (int i = 0; i < momentumPips.Length; i++)
            {
                bool full = i < stacks;
                momentumPips[i].color = full ? UiPalette.Gold : UiPalette.MutedOnFelt;
                var skin = UiSkin.Active;
                if (skin != null) momentumPips[i].sprite = full ? skin.IconPipFull : skin.IconPipEmpty;
            }
        }

        /// <summary>
        /// The relic row in the body font; if it runs past its cell, the caption size; if it still does, as many names
        /// as fit followed by "+N" for the rest.
        /// </summary>
        private void FitRelics(System.Collections.Generic.IEnumerable<Core.RelicId> owned, int ashen)
        {
            relics.text = RunUiText.Relics(owned, ashen);
            relics.font = UiFactory.BodyFont;
            relics.fontSize = FieldFontSize;
            if (RelicsOverflow <= 0f) return;
            relics.font = UiFactory.Font;
            relics.fontSize = MinRelicsFontSize;
            if (RelicsOverflow <= 0f) return;
            var names = new System.Collections.Generic.List<string>(relics.text.Split(new[] { " · " },
                System.StringSplitOptions.None));
            for (int keep = names.Count - 1; keep >= 0; keep--)
            {
                string head = string.Join(" · ", names.GetRange(0, keep));
                relics.text = (keep > 0 ? head + " · " : "") + $"+{names.Count - keep}";
                if (RelicsOverflow <= 0f) return;
            }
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
