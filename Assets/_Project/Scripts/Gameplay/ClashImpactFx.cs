using DeckArpg.Core;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace DeckArpg.Gameplay
{
    /// <summary>
    /// World-space clash juice: camera shake, a spark burst, a shockwave ring of streaks, and a
    /// chromatic-aberration/vignette pulse. Everything runs on unscaled time so it keeps moving while
    /// <see cref="HitStop"/> has the world frozen - that contrast is what sells the impact.
    /// </summary>
    [RequireComponent(typeof(CinemachineImpulseSource))]
    public sealed class ClashImpactFx : MonoBehaviour
    {
        /// <summary>Per-outcome intensity. Index 0 = neutral, 1 = card break, 2 = zero break.</summary>
        private struct Tier
        {
            public float Shake;
            public int Sparks;
            public int RingStreaks;
            public float Pulse;
            /// <summary>M5.6: the clash-flash sprite's size (one per clash).</summary>
            public float FlashSize;
            /// <summary>M5.6: the ground shockwave sprite's size; 0 = none (a neutral bounce has no ring).</summary>
            public float RingSize;
        }

        private static readonly Tier[] Tiers =
        {
            new Tier { Shake = 0.15f, Sparks = 12, RingStreaks = 0, Pulse = 0f, FlashSize = 0.8f, RingSize = 0f },
            new Tier { Shake = 0.45f, Sparks = 30, RingStreaks = 24, Pulse = 0.6f, FlashSize = 1.3f, RingSize = 3f },
            new Tier { Shake = 0.8f, Sparks = 45, RingStreaks = 40, Pulse = 1f, FlashSize = 1.8f, RingSize = 4.5f },
        };

        private static readonly Color ZeroBreakColor = new Color(0.75f, 0.9f, 1f, 1f);

        [Tooltip("Additive particle material. Created at runtime if left empty.")]
        [SerializeField] private Material particleMaterial;
        [SerializeField] private float pulseDecaySeconds = 0.35f;

        private CinemachineImpulseSource impulse;
        private ParticleSystem sparks;
        private ParticleSystem ring;
        // M5.6: one clash-flash sprite per clash; with it the ring is one flat shockwave sprite instead of streaks.
        private ParticleSystem flash;
        private Volume volume;

        /// <summary>Current post-FX pulse weight (0..1), for tests and debugging.</summary>
        public float PulseWeight => volume != null ? volume.weight : 0f;
        public int LastSparkCount { get; private set; }
        /// <summary>True when the clash draws M5.6 sprites (a flash, a ground ring) instead of streaks.</summary>
        public bool IsRestyled => flash != null;

        public Material ParticleMaterial { get => particleMaterial; set => particleMaterial = value; }

        private void Awake()
        {
            impulse = GetComponent<CinemachineImpulseSource>();
            ParticleFx.ConfigureImpulse(impulse, CinemachineImpulseDefinition.ImpulseShapes.Recoil, 0.25f);

            var material = particleMaterial != null ? particleMaterial : ParticleFx.SharedParticleMaterial;
            sparks = BuildSparks(material);
            ring = BuildRing(material);
            Restyle();
            volume = BuildVolume();
        }

        // The profile is built at runtime, so nothing else frees it.
        private void OnDestroy()
        {
            if (volume != null && volume.sharedProfile != null) Destroy(volume.sharedProfile);
        }

        private void Start()
        {
            ParticleFx.ShakeDuringHitStop();
            var cam = Camera.main;
            if (cam != null) cam.GetUniversalAdditionalCameraData().renderPostProcessing = true;
        }

        private void OnEnable() => ClashSystem.ClashOccurred += HandleClash;
        private void OnDisable() => ClashSystem.ClashOccurred -= HandleClash;

        private void Update()
        {
            if (volume.weight > 0f)
                volume.weight = Mathf.Max(0f, volume.weight - Time.unscaledDeltaTime / pulseDecaySeconds);
        }

        private void HandleClash(ClashEvent e)
        {
            int tierIndex;
            Color color;
            switch (e.Result.Outcome)
            {
                case ClashOutcome.Neutral:
                    tierIndex = 0;
                    color = Color.white;
                    break;
                case ClashOutcome.AWins:
                case ClashOutcome.BWins:
                    tierIndex = e.Result.BrokeByZero ? 2 : 1;
                    var winner = e.Result.Outcome == ClashOutcome.AWins ? e.A : e.B;
                    color = e.Result.BrokeByZero ? ZeroBreakColor : ElementColors.Fx(winner);
                    break;
                default:
                    return;
            }

            var tier = Tiers[tierIndex];
            impulse.GenerateImpulseAtPositionWithVelocity(e.Position, Random.onUnitSphere * tier.Shake);
            if (flash != null)
            {
                var front = ParticleFx.TowardCamera(e.Position);
                ParticleFx.Emit(sparks, front, color, tier.Sparks);
                ParticleFx.Emit(flash, front, color, 1, tier.FlashSize);
                if (tier.RingSize > 0f)
                    ParticleFx.Emit(ring, e.Position + Vector3.down * (CombatantStatus.BodyCenterHeight - 0.05f), color, 1, tier.RingSize);
            }
            else
            {
                ParticleFx.Emit(sparks, e.Position, color, tier.Sparks);
                ParticleFx.Emit(ring, e.Position, color, tier.RingStreaks);
            }
            LastSparkCount = tier.Sparks;
            if (tier.Pulse > volume.weight) volume.weight = tier.Pulse;
        }

        private ParticleSystem BuildSparks(Material material)
        {
            var ps = ParticleFx.CreateSystem(transform, "Sparks", material, maxParticles: 256);
            var main = ps.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.2f, 0.45f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(7f, 16f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.06f, 0.16f);
            main.gravityModifier = 1.5f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.15f;
            return ps;
        }

        private ParticleSystem BuildRing(Material material)
        {
            var ps = ParticleFx.CreateSystem(transform, "ShockwaveRing", material, maxParticles: 128);
            var main = ps.main;
            main.startLifetime = 0.22f;
            main.startSpeed = 18f;
            main.startSize = 0.22f;

            // Flat ring on the ground plane: streaks fly radially outward from the clash point.
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = 0.3f;
            shape.radiusThickness = 0f;
            shape.rotation = new Vector3(90f, 0f, 0f);
            return ps;
        }

        /// <summary>
        /// M5.6 (docs/specs/m5.6-vfx-restyle.md): sparks become hit-spark flipbooks, the streak ring one flat shockwave
        /// sprite on the ground, plus a clash flash. Without an FX library everything stays as before.
        /// </summary>
        private void Restyle()
        {
            if (!ParticleFx.ApplyFlipbook(sparks, FxClipIds.HitSpark)) return;
            var main = sparks.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.3f, 0.5f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(2f, 5f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.25f, 0.45f);
            main.gravityModifier = 0.5f;

            ParticleFx.ApplyFlipbook(ring, FxClipIds.ClashRing, ParticleSystemRenderMode.HorizontalBillboard);
            var ringMain = ring.main;
            ringMain.startSpeed = 0f;
            ringMain.startLifetime = 0.5f;
            var ringShape = ring.shape;
            ringShape.enabled = false;

            var material = FxLibrary.Active.Material;
            flash = ParticleFx.CreateSystem(transform, "ClashFlash", material, maxParticles: 16);
            ParticleFx.ApplyFlipbook(flash, FxClipIds.ClashFlash);
            var flashMain = flash.main;
            flashMain.startSpeed = 0f;
            flashMain.startLifetime = 0.4f;
            var flashShape = flash.shape;
            flashShape.enabled = false;
        }

        private Volume BuildVolume()
        {
            var go = new GameObject("ImpactPulseVolume");
            go.transform.SetParent(transform, false);
            var v = go.AddComponent<Volume>();
            v.isGlobal = true;
            v.priority = 10f;
            v.weight = 0f;

            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            var chroma = profile.Add<ChromaticAberration>(true);
            chroma.intensity.Override(1f);
            var vignette = profile.Add<Vignette>(true);
            vignette.intensity.Override(0.45f);
            vignette.smoothness.Override(0.6f);
            vignette.color.Override(new Color(0.15f, 0f, 0.05f));
            v.sharedProfile = profile;
            return v;
        }
    }
}
