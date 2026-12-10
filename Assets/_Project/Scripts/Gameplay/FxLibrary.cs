using System;
using System.Collections.Generic;
using UnityEngine;

namespace DeckArpg.Gameplay
{
    /// <summary>The clip ids in the FX atlas (<c>ArtSource/tools/build_fx_atlas.py</c>, docs/specs/m5.6-vfx-restyle.md).</summary>
    public static class FxClipIds
    {
        public const string Slash = "slash";
        public const string CardThrow = "card_throw";
        public const string Fireball = "fireball";
        public const string Sigil = "sigil";
        public const string FrostNova = "frost_nova";
        public const string Orb = "orb";
        public const string ChainHit = "chain_hit";
        public const string Gust = "gust";
        public const string HitSpark = "hit_spark";
        public const string ClashFlash = "clash_flash";
        public const string ClashRing = "clash_ring";
        public const string DeathPoof = "death_poof";
        public const string StatusBurn = "status_burn";
        public const string StatusChill = "status_chill";
        public const string StatusShock = "status_shock";
        public const string StatusSlow = "status_slow";
        public const string StatusStun = "status_stun";
        public const string Heal = "heal";
        public const string Telegraph = "telegraph";
        public const string ChimeGlint = "chime_glint";
        public const string SpeedLines = "speed_lines";

        public static readonly string[] All =
        {
            Slash, CardThrow, Fireball, Sigil, FrostNova, Orb, ChainHit, Gust, HitSpark, ClashFlash, ClashRing,
            DeathPoof, StatusBurn, StatusChill, StatusShock, StatusSlow, StatusStun, Heal, Telegraph, ChimeGlint,
            SpeedLines
        };
    }

    /// <summary>One flipbook in the atlas: same-sized frames, a pivot, and a frame time.</summary>
    [Serializable]
    public sealed class FxClip
    {
        public string id;
        public string source;
        public bool loop;
        [Tooltip("Milliseconds per frame at the pack's own speed.")]
        public int frameMs;
        [Tooltip("Frame size in atlas pixels.")]
        public int width;
        public int height;
        [Tooltip("Pivot in the frame, 0..1 from the bottom-left.")]
        public Vector2 pivot;
        [Tooltip("Frames in atlas pixels, y from the bottom.")]
        public Rect[] frames = Array.Empty<Rect>();

        public int FrameCount => frames.Length;
        public float FrameSeconds => frameMs / 1000f;
        public float Seconds => FrameCount * FrameSeconds;
    }

    /// <summary>
    /// The M5.6 FX atlas and its clips (docs/specs/m5.6-vfx-restyle.md). Filled from <c>fx_atlas.json</c> by
    /// DeckArpg/Art/Build FX Library and loaded from Resources, so no scene needs rewiring. While there is no library
    /// (<see cref="Active"/> is null: tests, or the asset is missing) every FX component keeps its pre-M5.6 look.
    /// </summary>
    [CreateAssetMenu(menuName = "DeckArpg/FX Library", fileName = "FxLibrary")]
    public sealed class FxLibrary : ScriptableObject
    {
        public const string ResourcePath = "FxLibrary";
        /// <summary>FX sprites are this many atlas pixels per world metre, before a component's own scale.</summary>
        public const float PixelsPerUnit = 32f;

        /// <summary>World metres per dash-and-gap of <see cref="LineDash"/> along a line.</summary>
        public const float DashPeriodMeters = 0.4f;

        [SerializeField] private Texture2D atlas;
        [Tooltip("One tiling dash (fx_line_dash.png, cut from the telegraph ring) for line FX. Optional.")]
        [SerializeField] private Texture2D lineDash;
        [SerializeField] private List<FxClip> clips = new List<FxClip>();

        [NonSerialized] private Dictionary<string, FxClip> byId;
        [NonSerialized] private Dictionary<string, Sprite[]> sprites;
        [NonSerialized] private Material material;
        [NonSerialized] private Material lineMaterial;

        public Texture2D Atlas { get => atlas; set { atlas = value; Invalidate(); } }
        public Texture2D LineDash { get => lineDash; set { lineDash = value; Invalidate(); } }
        public IReadOnlyList<FxClip> Clips => clips;

        public void SetClips(IEnumerable<FxClip> value)
        {
            clips = new List<FxClip>(value);
            Invalidate();
        }

        /// <summary>The clip with this id, or null.</summary>
        public FxClip Find(string id)
        {
            if (byId == null)
            {
                byId = new Dictionary<string, FxClip>();
                foreach (var c in clips)
                    if (c != null && !string.IsNullOrEmpty(c.id)) byId[c.id] = c;
            }
            return id != null && byId.TryGetValue(id, out var clip) ? clip : null;
        }

        /// <summary>The clip's frames as sprites on the atlas (made once, for particle Texture Sheet Animation).</summary>
        public Sprite[] SpritesFor(string id)
        {
            var clip = Find(id);
            if (clip == null || atlas == null) return Array.Empty<Sprite>();
            sprites ??= new Dictionary<string, Sprite[]>();
            if (sprites.TryGetValue(id, out var cached) && cached.Length > 0 && cached[0] != null) return cached;
            var made = new Sprite[clip.FrameCount];
            for (int i = 0; i < made.Length; i++)
            {
                made[i] = Sprite.Create(atlas, clip.frames[i], clip.pivot, PixelsPerUnit, 0, SpriteMeshType.FullRect);
                made[i].name = $"{id}_{i}";
            }
            sprites[id] = made;
            return made;
        }

        /// <summary>The frame's UV scale and offset on the atlas, for a material's <c>_BaseMap_ST</c>.</summary>
        public Vector4 UvFor(FxClip clip, int frame)
        {
            if (clip == null || clip.FrameCount == 0 || atlas == null) return new Vector4(1f, 1f, 0f, 0f);
            var r = clip.frames[Mathf.Clamp(frame, 0, clip.FrameCount - 1)];
            float w = atlas.width, h = atlas.height;
            return new Vector4(r.width / w, r.height / h, r.x / w, r.y / h);
        }

        /// <summary>DS Unlit, alpha-blended, on the atlas: every sprite FX shares it and tints by vertex colour.</summary>
        public Material Material
        {
            get
            {
                if (material != null) return material;
                material = new Material(DsShaders.Unlit) { name = "FxSprite" };
                DsShaders.ConfigureTransparent(material);
                material.SetFloat(DsShaders.VertexColorWeightId, 1f);
                material.SetFloat("_Cull", 0f); // ground decals and billboards are seen from either side
                if (atlas != null) material.SetTexture("_BaseMap", atlas);
                return material;
            }
        }

        /// <summary>
        /// DS Unlit, alpha-blended, on <see cref="LineDash"/> tiled every <see cref="DashPeriodMeters"/>: every FX line
        /// (rings, chain bolt, boss rings) shares it and tints by vertex colour. Null without a dash texture.
        /// </summary>
        public Material LineMaterial
        {
            get
            {
                if (lineDash == null) return null;
                if (lineMaterial != null) return lineMaterial;
                lineMaterial = new Material(DsShaders.Unlit) { name = "FxLineDash" };
                DsShaders.ConfigureTransparent(lineMaterial);
                lineMaterial.SetFloat(DsShaders.VertexColorWeightId, 1f);
                lineMaterial.SetFloat("_Cull", 0f);
                SetLineTexture();
                return lineMaterial;
            }
        }

        private void SetLineTexture()
        {
            if (lineMaterial == null || lineDash == null) return;
            lineMaterial.SetTexture("_BaseMap", lineDash);
            // LineTextureMode.Tile runs u at one per world metre: scale it to one dash period.
            lineMaterial.SetTextureScale("_BaseMap", new Vector2(1f / DashPeriodMeters, 1f));
        }

        private void Invalidate()
        {
            byId = null;
            sprites = null;
            if (material != null && atlas != null) material.SetTexture("_BaseMap", atlas);
            SetLineTexture();
        }

        // ---- The active library ----

        private static FxLibrary loaded;
        private static bool triedLoad;

        /// <summary>
        /// Tests: replace the library (<c>null</c> plus <see cref="ForceNone"/> = the pre-M5.6 look). Reset each play
        /// session.
        /// </summary>
        public static FxLibrary Override { get; set; }
        public static bool ForceNone { get; set; }

        /// <summary>The library FX components use, or null for the pre-M5.6 look.</summary>
        public static FxLibrary Active
        {
            get
            {
                if (ForceNone) return null;
                if (Override != null) return Override;
                if (!triedLoad)
                {
                    triedLoad = true;
                    loaded = Resources.Load<FxLibrary>(ResourcePath);
                }
                return loaded != null && loaded.atlas != null ? loaded : null;
            }
        }

        // Domain reload may be disabled: don't keep a destroyed library or test override across play sessions.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            loaded = null;
            triedLoad = false;
            Override = null;
            ForceNone = false;
        }
    }
}
