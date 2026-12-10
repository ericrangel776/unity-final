using System.Collections.Generic;
using UnityEngine;

namespace DeckArpg.Gameplay
{
    /// <summary>
    /// One flipbook from the <see cref="FxLibrary"/> atlas on a quad (docs/specs/m5.6-vfx-restyle.md): point-sampled,
    /// tinted, alpha-blended. It only draws: no collider, no gameplay. A one-shot either plays at the pack's speed or
    /// is stretched over <see cref="Duration"/> and holds its last frame; a loop repeats at the pack's speed.
    /// </summary>
    public sealed class FxSprite : MonoBehaviour
    {
        public enum Facing
        {
            /// <summary>Turns to face the camera every frame.</summary>
            Billboard,
            /// <summary>Lies flat in the parent's XZ plane: the sprite's right is the parent's right, its up is the parent's forward.</summary>
            Flat
        }

        private static readonly int BaseMapStId = Shader.PropertyToID("_BaseMap_ST");
        private static readonly Dictionary<string, Mesh> meshes = new Dictionary<string, Mesh>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => meshes.Clear();

        private FxLibrary library;
        private FxClip clip;
        private MeshRenderer meshRenderer;
        private MaterialPropertyBlock block;
        private Camera cachedCamera;
        private float elapsed;
        private int shownFrame = -1;

        public string ClipId => clip?.id;
        public Facing Face { get; private set; }
        public Color Color { get; private set; }
        /// <summary>Seconds a one-shot is stretched over; 0 = the pack's own speed.</summary>
        public float Duration { get; set; }
        /// <summary>Unscaled time keeps playing through hit-stop (sparks); scaled time freezes with the attack (marks).</summary>
        public bool UnscaledTime { get; set; }
        public int Frame { get; private set; }
        /// <summary>A one-shot that has shown its last frame for its full time.</summary>
        public bool Finished => clip != null && !clip.loop && elapsed >= PlaySeconds;
        private float PlaySeconds => Duration > 0f ? Duration : clip.Seconds;

        /// <summary>
        /// A sprite of <paramref name="clipId"/> under <paramref name="parent"/>, <paramref name="worldWidth"/> metres
        /// wide. Returns null when there is no library or no such clip (the caller keeps its old look).
        /// </summary>
        public static FxSprite Create(Transform parent, string clipId, Color color, Facing facing, float worldWidth,
            bool flipX = false)
        {
            var lib = FxLibrary.Active;
            var c = lib != null ? lib.Find(clipId) : null;
            if (c == null || c.FrameCount == 0) return null;

            var go = new GameObject($"Fx_{clipId}");
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = MeshFor(c);
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = lib.Material;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;

            var fx = go.AddComponent<FxSprite>();
            fx.library = lib;
            fx.clip = c;
            fx.meshRenderer = r;
            fx.Face = facing;
            fx.Color = color;
            fx.block = new MaterialPropertyBlock();
            if (facing == Facing.Flat) go.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            fx.SetWidth(worldWidth, flipX);
            fx.Show(0);
            return fx;
        }

        /// <summary>Scales the sprite so its frame is <paramref name="worldWidth"/> metres wide (height keeps the frame's aspect).</summary>
        public void SetWidth(float worldWidth, bool flipX = false)
        {
            float natural = clip.width / FxLibrary.PixelsPerUnit;
            float s = Mathf.Max(0.0001f, worldWidth) / natural;
            transform.localScale = new Vector3(flipX ? -s : s, s, s);
        }

        public float WorldWidth => Mathf.Abs(transform.localScale.x) * clip.width / FxLibrary.PixelsPerUnit;

        public void SetColor(Color color)
        {
            Color = color;
            shownFrame = -1;
            Show(Frame);
        }

        private void Update()
        {
            elapsed += UnscaledTime ? Time.unscaledDeltaTime : Time.deltaTime;
            int n = clip.FrameCount;
            int f;
            if (clip.loop) f = (int)(elapsed / Mathf.Max(0.001f, clip.FrameSeconds)) % n;
            else f = Mathf.Min(n - 1, (int)(elapsed / Mathf.Max(0.001f, PlaySeconds) * n));
            Show(f);
        }

        private void LateUpdate()
        {
            if (Face != Facing.Billboard) return;
            if (cachedCamera == null) cachedCamera = Camera.main;
            if (cachedCamera != null) transform.rotation = cachedCamera.transform.rotation;
        }

        private void Show(int frame)
        {
            Frame = frame;
            if (frame == shownFrame) return;
            shownFrame = frame;
            meshRenderer.GetPropertyBlock(block);
            block.SetVector(BaseMapStId, library.UvFor(clip, frame));
            block.SetColor(DsShaders.BaseColorId, Color);
            meshRenderer.SetPropertyBlock(block);
        }

        /// <summary>A quad the frame's size at <see cref="FxLibrary.PixelsPerUnit"/>, with the clip's pivot at the origin.</summary>
        private static Mesh MeshFor(FxClip c)
        {
            if (meshes.TryGetValue(c.id, out var m) && m != null) return m;
            float w = c.width / FxLibrary.PixelsPerUnit, h = c.height / FxLibrary.PixelsPerUnit;
            float x0 = -c.pivot.x * w, y0 = -c.pivot.y * h;
            m = new Mesh
            {
                name = $"FxQuad_{c.id}",
                vertices = new[]
                {
                    new Vector3(x0, y0, 0f), new Vector3(x0 + w, y0, 0f),
                    new Vector3(x0, y0 + h, 0f), new Vector3(x0 + w, y0 + h, 0f)
                },
                uv = new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f) },
                colors = new[] { Color.white, Color.white, Color.white, Color.white },
                triangles = new[] { 0, 2, 1, 2, 3, 1 }
            };
            m.RecalculateBounds();
            meshes[c.id] = m;
            return m;
        }
    }
}
