using UnityEngine;
using UnityEngine.Rendering;

namespace DeckArpg.Gameplay
{
    /// <summary>
    /// The one place that names the DS-era shaders (docs/specs/m5.2-ds-lookdev.md) and sets up their materials. Both expose
    /// <c>_BaseColor</c> and <c>_BaseMap</c> as the main colour and texture, so <see cref="BodyTint"/>, <c>material.color</c>
    /// and <c>mainTexture</c> work unchanged. They ship in player builds because the scene and prefab materials use them.
    /// </summary>
    public static class DsShaders
    {
        public const string LitName = "DeckArpg/DS Lit";
        public const string UnlitName = "DeckArpg/DS Unlit";

        /// <summary>Used only if a DS shader is missing: URP Lit still draws (magenta would hide the bug less well).</summary>
        public const string FallbackName = "Universal Render Pipeline/Lit";

        /// <summary>DS Lit's outline pass. URP draws this LightMode next to UniversalForward.</summary>
        public const string OutlinePass = "SRPDefaultUnlit";

        public static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        public static readonly int VertexColorWeightId = Shader.PropertyToID("_VertexColorWeight");
        public static readonly int OutlineColorId = Shader.PropertyToID("_OutlineColor");
        public static readonly int OutlineWidthId = Shader.PropertyToID("_OutlineWidth");
        /// <summary>DS Lit: how far a painted body's texture gives way to <c>_BaseColor</c> (BodyTint, 0 = texture).</summary>
        public static readonly int TintMixId = Shader.PropertyToID("_TintMix");
        private static readonly int SrcBlendId = Shader.PropertyToID("_SrcBlend");
        private static readonly int DstBlendId = Shader.PropertyToID("_DstBlend");
        private static readonly int ZWriteId = Shader.PropertyToID("_ZWrite");

        public static Shader Lit => Find(LitName);
        public static Shader Unlit => Find(UnlitName);

        private static Shader Find(string name)
        {
            var shader = Shader.Find(name);
            if (shader != null) return shader;
            Debug.LogError($"Shader '{name}' is missing from this build; falling back to {FallbackName}.");
            return Shader.Find(FallbackName);
        }

        /// <summary>Alpha-blended, no depth write, drawn in the transparent queue. For DS Unlit (the blob shadow).</summary>
        public static void ConfigureTransparent(Material material)
        {
            material.SetFloat(SrcBlendId, (float)BlendMode.SrcAlpha);
            material.SetFloat(DstBlendId, (float)BlendMode.OneMinusSrcAlpha);
            material.SetFloat(ZWriteId, 0f);
            material.SetOverrideTag("RenderType", "Transparent");
            material.renderQueue = (int)RenderQueue.Transparent;
        }

        /// <summary>
        /// DS Lit's inverted-hull outline, <paramref name="widthPixels"/> DS pixels wide. 0 turns the pass off, so a
        /// material without an outline costs no extra draw.
        /// </summary>
        public static void ConfigureOutline(Material material, float widthPixels, Color color)
        {
            material.SetFloat(OutlineWidthId, Mathf.Max(0f, widthPixels));
            material.SetColor(OutlineColorId, color);
            material.SetShaderPassEnabled(OutlinePass, widthPixels > 0f);
        }
    }
}
