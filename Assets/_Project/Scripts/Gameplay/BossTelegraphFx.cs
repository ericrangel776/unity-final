using DeckArpg.Core;
using UnityEngine;

namespace DeckArpg.Gameplay
{
    /// <summary>
    /// Boss wind-up readability (docs/specs/m4-overview.md): a ground warning ring with an inner ring that grows to meet
    /// it as the swing comes, and for Sleights a distinct purple style plus a big overhead "SLEIGHT 15" label (the normal
    /// card value already shows overhead via the telegraph view), drawn on the ring's near edge so it stays on screen. The FX root is unparented so the boss's scale doesn't
    /// distort it, and is destroyed with the boss.
    /// </summary>
    [RequireComponent(typeof(BossEnemy))]
    public sealed class BossTelegraphFx : MonoBehaviour
    {
        public const float Radius = 3.2f;
        private const int Segments = 64;
        private const float LabelHeight = 0.6f;
        public static readonly Color SwingColor = new Color(1f, 0.3f, 0.2f, 0.9f);
        public static readonly Color SleightColor = new Color(0.75f, 0.35f, 1f, 1f);
        /// <summary>The Belfry's brass hands (art-direction.md): its chime flash is brass, not an element colour.</summary>
        public static readonly Color ChimeColor = new Color32(0xB8, 0x91, 0x3A, 0xFF);
        public const float ChimeWidth = 2.2f;
        public const float ChimeSeconds = 0.4f;
        /// <summary>Metres the chime floats over the top of the boss (its model is tall: a fixed height sat inside it).</summary>
        public const float ChimeAboveTop = 0.5f;
        private const float FallbackBodyHeight = 2f; // the greybox body, when there is no renderer to measure

        private BossEnemy boss;
        private Transform root;
        private LineRenderer outer, inner;
        private TextMesh label;
        private MeshRenderer labelRenderer;
        private int shownLabelValue = int.MinValue;
        private FxSprite chime;
        private object chimeFor; // the wind-up the current chime belongs to: one flash per heavy telegraph or Sleight
        private static readonly object SleightKey = new object();

        public bool IsShowing => root != null && root.gameObject.activeSelf;
        public bool IsSleightStyle { get; private set; }
        public string LabelText => label != null && label.gameObject.activeSelf ? label.text : "";
        /// <summary>0..1: how far the inner ring has grown toward the outer one.</summary>
        public float Progress { get; private set; }
        public GameObject Root => root != null ? root.gameObject : null;
        /// <summary>
        /// The brass glint that flashes once as a heavy wind-up starts (M5.6): a Heavy swing (<see cref="BelfryRules.IsHeavy"/>,
        /// the one the Belfry chimes for) or a Sleight. Null without the FX library.
        /// </summary>
        public FxSprite Chime => chime;
        /// <summary>
        /// False once a screen-space view draws the label instead (UI's EnemyTelegraphView): the world text is then kept
        /// up to date but not rendered, so fog and the low-res DS image can't hide it.
        /// </summary>
        public bool DrawLabelInWorld { get; set; } = true;
        /// <summary>Where the "SLEIGHT N" label sits: on the ring's near edge, toward the camera.</summary>
        public Vector3 LabelWorldPosition => label != null ? label.transform.position : transform.position;

        private void Awake()
        {
            boss = GetComponent<BossEnemy>();
            root = new GameObject("BossTelegraphFx").transform;
            outer = FxShapes.CreateLine(root, "Outer", Segments, 0.12f);
            inner = FxShapes.CreateLine(root, "Inner", Segments, 0.06f);

            var labelGo = new GameObject("SleightLabel");
            labelGo.transform.SetParent(root, false);
            label = labelGo.AddComponent<TextMesh>();
            label.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            labelRenderer = labelGo.GetComponent<MeshRenderer>();
            labelRenderer.sharedMaterial = label.font.material;
            label.anchor = TextAnchor.MiddleCenter;
            label.alignment = TextAlignment.Center;
            label.fontSize = 64;
            label.characterSize = 0.08f;
            label.fontStyle = FontStyle.Bold;
            label.color = SleightColor;
            root.gameObject.SetActive(false);
        }

        private void OnDestroy()
        {
            if (root != null) Destroy(root.gameObject);
            if (chime != null) Destroy(chime.gameObject);
        }

        /// <summary>
        /// The heavy wind-up's brass chime flash (M5.6): one glint over the boss when a heavy wind-up starts
        /// (<paramref name="windup"/> changes to a new one), gone when it has played. Lives outside the telegraph root
        /// so hiding the rings never cuts it short.
        /// </summary>
        private void UpdateChime(object windup)
        {
            if (windup != null && windup != chimeFor)
            {
                if (chime != null) Destroy(chime.gameObject);
                chime = FxSprite.Create(null, FxClipIds.ChimeGlint, ChimeColor, FxSprite.Facing.Billboard, ChimeWidth);
                if (chime != null)
                {
                    chime.UnscaledTime = true; // like the rings' pulse: alive during hit-stop
                    chime.Duration = ChimeSeconds;
                }
            }
            chimeFor = windup;
            if (chime == null) return;
            chime.transform.position = ParticleFx.TowardCamera(ChimeAnchor());
            if (chime.Finished)
            {
                Destroy(chime.gameObject);
                chime = null;
            }
        }

        /// <summary>Over the boss: <see cref="ChimeAboveTop"/> above the top of its renderers (model or greybox).</summary>
        public Vector3 ChimeAnchor()
        {
            float top = transform.position.y + FallbackBodyHeight;
            bool found = false;
            foreach (var r in GetComponentsInChildren<Renderer>())
            {
                // Only the body: FX on the boss (status icons, sparks, lines) would lift the chime with them.
                if (!r.enabled || r is ParticleSystemRenderer || r is LineRenderer || r.GetComponent<FxSprite>() != null) continue;
                top = found ? Mathf.Max(top, r.bounds.max.y) : r.bounds.max.y;
                found = true;
            }
            var p = transform.position;
            return new Vector3(p.x, top + ChimeAboveTop, p.z);
        }

        private void LateUpdate()
        {
            bool sleight = boss.State == BossState.SleightWindup && !boss.Status.IsDead;
            bool swing = !sleight && boss.Body.CurrentTelegraph != null && !boss.Status.IsDead;
            bool show = sleight || swing;
            object heavyWindup = sleight ? SleightKey
                : swing && BelfryRules.IsHeavy(boss.Body.CurrentTelegraph) ? boss.Body.CurrentTelegraph : null;
            UpdateChime(heavyWindup);
            if (root.gameObject.activeSelf != show) root.gameObject.SetActive(show);
            if (!show) return;

            IsSleightStyle = sleight;
            Progress = sleight
                ? 1f - Mathf.Clamp01(boss.StateRemaining / Mathf.Max(0.0001f, boss.StateDuration))
                : boss.Body.TelegraphProgress;

            var center = transform.position + Vector3.up * 0.05f;
            var color = sleight ? SleightColor : SwingColor;
            // Pulses faster as the swing approaches (unscaled: still alive during hit-stop).
            float pulse = 0.75f + 0.25f * Mathf.Sin(Time.unscaledTime * Mathf.Lerp(6f, 22f, Progress));
            FxShapes.SetColor(outer, color * new Color(1f, 1f, 1f, pulse));
            FxShapes.SetColor(inner, color);
            FxShapes.SetArc(outer, center, Radius, 1f);
            FxShapes.SetArc(inner, center, Radius * Mathf.Max(0.05f, Progress), 1f);
            outer.startWidth = outer.endWidth = sleight ? 0.2f : 0.12f;

            label.gameObject.SetActive(sleight);
            labelRenderer.enabled = DrawLabelInWorld;
            if (sleight)
            {
                int value = boss.PendingSleight.HasValue ? boss.PendingSleight.Value.Value : -1;
                if (value != shownLabelValue)
                {
                    shownLabelValue = value;
                    label.text = value >= 0 ? $"SLEIGHT {value}" : "SLEIGHT";
                }
                // On the ring's near edge (toward the camera): above the boss it would leave the top of the screen.
                var cam = Camera.main;
                var toward = FlatDirection.Of(cam != null ? -cam.transform.forward : Vector3.back, Vector3.back);
                label.transform.position = transform.position + toward * Radius + Vector3.up * LabelHeight;
                if (cam != null) label.transform.rotation = cam.transform.rotation;
                float pop = 1f + 0.15f * Mathf.Sin(Time.unscaledTime * 14f);
                label.transform.localScale = Vector3.one * pop;
            }
        }
    }
}
