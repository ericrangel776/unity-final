using DeckArpg.Core;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace DeckArpg.Gameplay
{
    /// <summary>
    /// The single owner of the retro look (docs/specs/m5.2-ds-lookdev.md), on the main camera. Applies
    /// <see cref="RetroSettings"/>: the pipeline's render scale (a whole-number factor from the camera's pixel height),
    /// Point upscaling, the vertex snap and outline grid globals, and the quantize pass. Re-applies when the settings or
    /// the camera's height change.
    /// <para>
    /// renderScale lives on the pipeline asset, so writing it at runtime would edit the project asset in the Editor. The
    /// first enabled owner saves the asset's values and the last one to disable restores them (one owner, like the
    /// time-scale lesson in CLAUDE.md). Point upscaling only happens on URP's FinalPost path, so this also turns camera
    /// post-processing on; without it the upscale is silently bilinear.
    /// </para>
    /// </summary>
    [RequireComponent(typeof(Camera))]
    [DisallowMultipleComponent]
    public sealed class RetroLook : MonoBehaviour
    {
        public static readonly int SnapId = Shader.PropertyToID("_DsSnap");
        public static readonly int GridHeightId = Shader.PropertyToID("_DsGridHeight");

        private static int owners;
        private static UniversalRenderPipelineAsset savedAsset;
        private static float savedScale = 1f;
        private static UpscalingFilterSelection savedFilter;

        private Camera cam;
        private int appliedHeight = -1;

        /// <summary>Screen pixels per DS pixel (1 when retro is off).</summary>
        public int ScaleFactor { get; private set; } = 1;

        /// <summary>Lines of the DS grid: drawn lines with retro on, the target lines with it off (outline width unit).</summary>
        public int GridLines { get; private set; } = RetroSettings.DefaultLines;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            owners = 0;
            savedAsset = null;
        }

        private static UniversalRenderPipelineAsset Pipeline =>
            GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;

        private void Awake() => cam = GetComponent<Camera>();

        private void OnEnable()
        {
            var asset = Pipeline;
            if (owners++ == 0 && asset != null)
            {
                savedAsset = asset;
                savedScale = asset.renderScale;
                savedFilter = asset.upscalingFilter;
            }
            RetroSettings.Changed += Apply;
            Apply();
        }

        private void OnDisable()
        {
            RetroSettings.Changed -= Apply;
            if (--owners > 0) return;
            owners = 0;
            Restore();
        }

        private void LateUpdate()
        {
            if (cam.pixelHeight != appliedHeight) Apply();
        }

        /// <summary>Applies the current settings now.</summary>
        public void Apply()
        {
            if (cam == null) cam = GetComponent<Camera>();
            appliedHeight = cam.pixelHeight;
            bool on = RetroSettings.Enabled;
            int lines = RetroSettings.Lines;

            ScaleFactor = on ? RetroMath.ScaleFactor(appliedHeight, lines) : 1;
            GridLines = on ? RetroMath.EffectiveLines(appliedHeight, lines) : lines;

            var asset = Pipeline;
            if (asset != null)
            {
                asset.renderScale = 1f / ScaleFactor;
                asset.upscalingFilter = on ? UpscalingFilterSelection.Point : savedFilter;
            }
            Shader.SetGlobalFloat(SnapId, on ? 1f : 0f);
            Shader.SetGlobalFloat(GridHeightId, GridLines);
            RetroQuantizeFeature.Active = on;
            RetroQuantizeFeature.Dither = RetroSettings.Dither ? 1f : 0f;
            cam.GetUniversalAdditionalCameraData().renderPostProcessing = true;
        }

        private static void Restore()
        {
            if (savedAsset != null)
            {
                savedAsset.renderScale = savedScale;
                savedAsset.upscalingFilter = savedFilter;
            }
            savedAsset = null;
            Shader.SetGlobalFloat(SnapId, 0f);
            Shader.SetGlobalFloat(GridHeightId, 0f);
            RetroQuantizeFeature.Active = false;
        }
    }
}
