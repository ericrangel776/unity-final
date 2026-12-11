using DeckArpg.Core;
using DeckArpg.Gameplay;
using UnityEngine;
using UnityEngine.UI;

namespace DeckArpg.UI
{
    /// <summary>
    /// Bottom-center HUD: the 3-card hand as Hand card faces, the reserved 0-Parry slot as a Parry face, the piles on a
    /// plate under the hand and the reload prompt on a plate above it. Top left: the HP / posture plate with pixel bars
    /// (HP ivory with an oxblood loss trail, posture gold). Top right: the controls help on a plate at 70%.
    /// Layout is in reference units on whole UI pixels (docs/specs/m5.9-ui-brand.md, "In-run HUD").
    /// </summary>
    public sealed class HandHudView : MonoBehaviour
    {
        [SerializeField] private DeckRuntimeManager deck;
        [SerializeField] private CombatantStatus status;
        [SerializeField] private PlayerMotor motor;

        private static readonly string[] SlotKeys = { "1", "2", "3" };
        private static int K => PixelGrid.RefUnitsPerUiPixel;

        /// <summary>
        /// Hand slot centres (reference units) and the Parry slot's. Bottom up: the draw queue (6-72), the piles plate
        /// (78-117), the faces (123-303), the reload prompt plate (309-345); the Stock row sits above at 351.
        /// </summary>
        public static readonly float[] SlotX = { -231f, -81f, 69f };
        public const float ParryX = 252f, FacesY = 123f;
        /// <summary>The HP / posture bars, in UI px.</summary>
        public const int BarWidthPx = 120, BarHeightPx = 5;
        /// <summary>The HP loss trail drains this fraction of the bar per second (unscaled), after a short hold.</summary>
        public const float TrailDrainPerSecond = 0.6f, TrailHoldSeconds = 0.3f;

        private readonly CardFaceView[] slots = new CardFaceView[DeckCycle.HandSize];
        private CardFaceView parry;
        private Text pilesText;
        private Image promptPlate;
        private Text reloadText;
        private Text statusText;
        private Text dashText;
        private Text hpText;
        private Text postureText;
        private RectTransform hpFill, hpTrail, postureFill;
        private float trailFraction = 1f, trailHoldUntil;
        private (int hp, int maxHp, int posture, int maxPosture, bool dead, bool stunned, bool dashReady) shownStatus =
            (-1, -1, -1, -1, false, false, false);
        private (bool idle, bool canReload, bool overburn, int burned, int cost, bool affordable) shownPrompt = (true, true, true, -1, -1, true);

        public void Bind(DeckRuntimeManager deckManager, CombatantStatus playerStatus, PlayerMotor playerMotor)
        {
            Unsubscribe();
            deck = deckManager;
            status = playerStatus;
            motor = playerMotor;
            Subscribe();
            Refresh();
        }

        private void Awake()
        {
            if (deck == null)
            {
                var player = FindAnyObjectByType<PlayerCombatInput>();
                if (player != null)
                {
                    deck = player.GetComponent<DeckRuntimeManager>();
                    status = player.GetComponent<CombatantStatus>();
                    motor = player.GetComponent<PlayerMotor>();
                }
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

        /// <summary>The hand slot faces (tests and captures read them).</summary>
        public CardFaceView Slot(int index) => slots[index];
        public CardFaceView ParryFace => parry;
        public string PilesText => pilesText != null ? pilesText.text : null;
        public string PromptText => reloadText != null ? reloadText.text : null;
        /// <summary>DOWN / STUNNED, or empty.</summary>
        public string StatusLine => statusText != null ? statusText.text : null;
        public string DashLine => dashText != null ? dashText.text : null;
        public string HpText => hpText != null ? hpText.text : null;
        /// <summary>The HP and trail bars' widths, in UI px.</summary>
        public int HpFillPx => hpFill != null ? Mathf.RoundToInt(hpFill.sizeDelta.x / K) : 0;
        public int HpTrailPx => hpTrail != null ? Mathf.RoundToInt(hpTrail.sizeDelta.x / K) : 0;

        private void Update()
        {
            // HP / stun / dash change every frame; the hand only changes via the Changed event.
            // The prompt depends on HP and the reload state, which change without a deck event.
            if (deck != null && reloadText != null) RefreshPrompt();
            if (status == null || statusText == null) return;
            StepTrail(Time.unscaledTime, Time.unscaledDeltaTime);
            bool dashReady = !(motor != null && motor.DashCooldownRemaining > 0f);
            // Posture rounds half away from zero; the key must round the same way or the text could go stale.
            int posture = (int)System.Math.Round(status.Posture, System.MidpointRounding.AwayFromZero);
            int maxPosture = (int)System.Math.Round(status.MaxPosture, System.MidpointRounding.AwayFromZero);
            var now = (status.Hp, status.MaxHp, posture, maxPosture, status.IsDead, status.IsStunned, dashReady);
            if (now == shownStatus) return;
            bool lostHp = status.Hp < shownStatus.hp && status.MaxHp == shownStatus.maxHp;
            shownStatus = now;

            float hp = status.MaxHp > 0 ? Mathf.Clamp01((float)status.Hp / status.MaxHp) : 0f;
            SetBar(hpFill, hp);
            if (lostHp) trailHoldUntil = Time.unscaledTime + TrailHoldSeconds; // the trail waits, then drains
            else trailFraction = hp; // healed or max changed: no loss to show
            trailFraction = Mathf.Max(trailFraction, hp);
            SetBar(hpTrail, trailFraction);
            SetBar(postureFill, status.MaxPosture > 0f ? Mathf.Clamp01(status.Posture / status.MaxPosture) : 0f);
            hpText.text = $"{status.Hp}/{status.MaxHp}";
            postureText.text = $"{posture}/{maxPosture}";

            statusText.text = status.IsDead ? "DOWN" : status.IsStunned ? "STUNNED" : "";
            dashText.text = dashReady ? "[Space] dash" : "dash...";
        }

        /// <summary>Drains the HP loss trail toward the HP bar (stepped to whole UI px by <see cref="SetBar"/>).</summary>
        private void StepTrail(float time, float deltaTime)
        {
            if (hpTrail == null || status == null || time < trailHoldUntil) return;
            float hp = status.MaxHp > 0 ? Mathf.Clamp01((float)status.Hp / status.MaxHp) : 0f;
            if (trailFraction <= hp) return;
            trailFraction = UiMotion.Enabled ? Mathf.Max(hp, trailFraction - TrailDrainPerSecond * deltaTime) : hp;
            SetBar(hpTrail, trailFraction);
        }

        private static void SetBar(RectTransform bar, float fraction)
        {
            if (bar == null) return;
            int px = Mathf.RoundToInt(Mathf.Clamp01(fraction) * BarWidthPx);
            bar.sizeDelta = new Vector2(px * K, BarHeightPx * K);
        }

        private void Build()
        {
            var canvas = UiFactory.CreateOverlayCanvas(transform, "HandHudCanvas");
            var bottom = new Vector2(0.5f, 0f);
            var root = UiFactory.CreateRect(canvas.transform, "Hand", bottom, bottom, Vector2.zero,
                new Vector2(780f, 300f)).transform;

            for (int i = 0; i < DeckCycle.HandSize; i++)
            {
                slots[i] = CardFaceView.Create(root, $"Slot{i + 1}", CardFaceView.FaceSize.Hand, bottom, bottom,
                    new Vector2(SlotX[i], FacesY));
                slots[i].Hotkey.text = SlotKeys[i];
            }
            parry = CardFaceView.Create(root, "ParrySlot", CardFaceView.FaceSize.Parry, bottom, bottom,
                new Vector2(ParryX, FacesY));
            parry.Hotkey.text = "Q";

            // Piles under the hand.
            var piles = RunWidgets.HudPlate(root, "Piles", bottom, bottom, new Vector2(0f, 78f), new Vector2(738f, 39f));
            pilesText = UiFactory.CreateText(piles.transform, "PilesText", UiType.Caption, TextAnchor.MiddleCenter,
                UiPalette.Ivory);

            // The reload prompt above the hand; its plate shows only while there is a prompt.
            promptPlate = RunWidgets.HudPlate(root, "Reload", bottom, bottom, new Vector2(0f, 309f), new Vector2(780f, 36f));
            reloadText = UiFactory.CreateText(promptPlate.transform, "ReloadPrompt", 24, TextAnchor.MiddleCenter,
                ReloadPromptColor);
            promptPlate.gameObject.SetActive(false);

            BuildStatusPlate(canvas.transform);

            // The controls help, bottom right: at 640x360 its two long lines fit neither the top band nor the body font,
            // so it reads in six caption lines (a deviation from the spec's top-right body text, flagged at checkpoint 5).
            // Its plate is at the readability minimum (85%), lighter than the other plates (docs/specs/m5.9-step7-ship.md).
            var bottomRight = new Vector2(1f, 0f);
            var help = RunWidgets.HudPlate(canvas.transform, "Help", bottomRight, bottomRight, new Vector2(-18f, 6f),
                new Vector2(176 * K, 60 * K), UiPalette.ReadablePlateAlpha);
            var helpText = UiFactory.CreateText(help.transform, "HelpText", UiType.Caption, TextAnchor.MiddleLeft,
                UiPalette.Ivory);
            helpText.rectTransform.offsetMin = new Vector2(5 * K, 0f);
            helpText.lineSpacing = 9f / 11f; // 9-px lines, as on the card faces
            helpText.text = HelpText;
        }

        /// <summary>The controls help, one idea per line.</summary>
        public const string HelpText =
            "WASD move · Mouse aim\n1/2/3 play · LMB poke · R reload\nQ parry (after enemy swings)\n" +
            "Shift+1/2/3/Q stock a Sleight\nR again = timing press\nShift+R overdraw";

        /// <summary>
        /// The HP / posture plate, top left above the run strip: a label, a bar and the numbers per row, with the dash
        /// state on the HP row and DOWN / STUNNED on the posture row.
        /// </summary>
        private void BuildStatusPlate(Transform canvas)
        {
            var topLeft = new Vector2(0f, 1f);
            var plate = RunWidgets.HudPlate(canvas, "Status", topLeft, topLeft, new Vector2(18f, -6f),
                new Vector2(266 * K, 24 * K));
            var t = plate.rectTransform;
            Label(t, "HpLabel", 5, 3, 18, "HP");
            BarBack(t, "HpBar", 3);
            hpTrail = BarFill(t, "HpTrail", 3, UiPalette.Oxblood);
            hpFill = BarFill(t, "HpFill", 3, UiPalette.Ivory);
            hpText = Label(t, "HpValue", 152, 3, 42, "");
            dashText = Label(t, "DashText", 196, 3, 66, "");
            dashText.color = UiPalette.MutedOnFelt;
            Label(t, "PostureLabel", 5, 13, 18, "POS");
            BarBack(t, "PostureBar", 13);
            postureFill = BarFill(t, "PostureFill", 13, UiPalette.Gold);
            postureText = Label(t, "PostureValue", 152, 13, 42, "");
            statusText = Label(t, "StatusText", 196, 13, 66, "");
            statusText.color = UiPalette.GoldLight;
        }

        private const int BarX = 28;

        private static Text Label(RectTransform plate, string name, int x, int y, int width, string text)
        {
            var box = UiFactory.CreateRect(plate, name, new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(x * K, -y * K), new Vector2(width * K, 9 * K));
            var label = UiFactory.CreateText(box, name + "Text", UiType.Caption, TextAnchor.MiddleLeft, UiPalette.Ivory);
            label.text = text;
            return label;
        }

        private static void BarBack(RectTransform plate, string name, int y)
        {
            // A 1-px ink edge around a felt-line track.
            UiFactory.CreateImage(plate, name + "Edge", new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2((BarX - 1) * K, -(y + 1) * K), new Vector2((BarWidthPx + 2) * K, (BarHeightPx + 2) * K),
                UiPalette.Ink);
            UiFactory.CreateImage(plate, name, new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(BarX * K, -(y + 2) * K), new Vector2(BarWidthPx * K, BarHeightPx * K), UiPalette.FeltLine);
        }

        private static RectTransform BarFill(RectTransform plate, string name, int y, Color color) =>
            UiFactory.CreateImage(plate, name, new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(BarX * K, -(y + 2) * K), new Vector2(BarWidthPx * K, BarHeightPx * K), color).rectTransform;

        private void Refresh()
        {
            if (deck == null || pilesText == null) return;
            var cycle = deck.Cycle;

            for (int i = 0; i < DeckCycle.HandSize; i++) ShowSlot(slots[i], cycle.Hand[i], RunUiText.HandValue(cycle.Hand[i]));
            ShowSlot(parry, cycle.ParrySlot, "0");

            string reserve = cycle.ZeroReserveCount > 0 ? $" (+{cycle.ZeroReserveCount})" : "";
            pilesText.text = $"Deck {cycle.DrawCount}   Discard {cycle.DiscardCount}   Burned {cycle.BurnedCount}   Parry{reserve}";
            RefreshPrompt();
        }

        /// <summary>A card on its face (the Parry face keeps its "0"), or an empty, dimmed felt slot.</summary>
        private static void ShowSlot(CardFaceView face, RuntimeCardInstance card, string value)
        {
            if (card == null)
            {
                face.Clear();
                face.SetFrame(UiPalette.FeltRaised);
                face.SetDimmed(true);
                return;
            }
            face.ShowCard(card.Data, value);
            face.Value.text = value; // ShowCard leaves a 0-card's corner empty (the Blank); the Parry slot shows its 0
            face.SetPremium(card.IsPremium);
        }

        private static readonly Color ReloadPromptColor = new Color(1f, 0.85f, 0.3f);
        private static readonly Color OverburnPromptColor = new Color(1f, 0.55f, 0.25f);
        private static readonly Color DisabledPromptColor = new Color(0.6f, 0.6f, 0.6f, 0.8f);

        /// <summary>
        /// RELOAD and/or OVERBURN (with its HP price and how many cards it restores) while the bar is idle.
        /// Overburn shows greyed when it's otherwise possible but would be lethal.
        /// </summary>
        private void RefreshPrompt()
        {
            var cycle = deck.Cycle;
            var reload = deck.Reload;
            bool idle = reload != null && reload.State == ReloadState.Idle;
            bool overburnShown = idle && cycle.DrawCount == 0 && cycle.BurnedCount > 0 && status != null;
            int cost = overburnShown ? reload.NextOverburnCost(status.MaxHp) : 0;
            bool affordable = overburnShown && OverburnRules.CanAfford(status.Hp, cost);
            // Runs every frame; rebuild the string only when something it shows changes.
            var now = (idle, cycle.CanReload, overburnShown, cycle.BurnedCount, cost, affordable);
            if (now == shownPrompt) return;
            shownPrompt = now;

            string line = "";
            reloadText.color = ReloadPromptColor;
            if (idle)
            {
                line = cycle.CanReload ? "[R] RELOAD" : "";
                if (overburnShown)
                {
                    string overburn = affordable
                        ? $"[Shift+R] OVERDRAW  -{cost} HP  (restores {cycle.BurnedCount})"
                        : $"OVERDRAW needs {cost + 1}+ HP";
                    line = line.Length > 0 ? $"{line}     {overburn}" : overburn;
                    if (!cycle.CanReload) reloadText.color = affordable ? OverburnPromptColor : DisabledPromptColor;
                }
            }
            reloadText.text = line;
            promptPlate.gameObject.SetActive(line.Length > 0);
        }
    }
}
