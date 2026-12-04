using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.RenderGraphModule.Util;
using UnityEngine.Rendering.Universal;

namespace DeckArpg.Gameplay
{
    /// <summary>
    /// The retro look's 6-bit colour + ordered dither (docs/specs/m5.2-ds-lookdev.md). Lives on PC_Renderer; switched by
    /// <see cref="RetroLook"/> through <see cref="Active"/>, so toggling it never edits the renderer asset. When off it
    /// enqueues nothing and costs nothing. Runs after post-processing, while the colour buffer is still at render scale,
    /// so the dither lands on DS pixels before the Point upscale.
    /// </summary>
    public sealed class RetroQuantizeFeature : ScriptableRendererFeature
    {
        public const string ShaderName = "Hidden/DeckArpg/RetroQuantize";
        private static readonly int DitherId = Shader.PropertyToID("_DsDither");

        /// <summary>Serialized so the shader ships in player builds.</summary>
        [SerializeField] private Shader shader;

        /// <summary>Set by <see cref="RetroLook"/>. Off until a retro owner turns it on.</summary>
        public static bool Active { get; set; }

        /// <summary>0 = plain 6-bit rounding, 1 = full ordered dither.</summary>
        public static float Dither { get; set; } = 1f;

        private Material material;
        private QuantizePass pass;

        public Shader Shader
        {
            get => shader;
            set => shader = value;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Active = false;
            Dither = 1f;
        }

        public override void Create()
        {
            pass = new QuantizePass { renderPassEvent = RenderPassEvent.AfterRenderingPostProcessing };
        }

        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
        {
            if (!Active || shader == null) return;
            if (renderingData.cameraData.cameraType != CameraType.Game) return; // never the Scene view or previews
            if (material == null) material = CoreUtils.CreateEngineMaterial(shader);
            material.SetFloat(DitherId, Mathf.Clamp01(Dither));
            pass.Material = material;
            pass.requiresIntermediateTexture = true;
            renderer.EnqueuePass(pass);
        }

        protected override void Dispose(bool disposing)
        {
            CoreUtils.Destroy(material);
            material = null;
        }

        private sealed class QuantizePass : ScriptableRenderPass
        {
            public Material Material;

            public QuantizePass()
            {
                profilingSampler = new ProfilingSampler("Retro Quantize");
            }

            public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
            {
                var resources = frameData.Get<UniversalResourceData>();
                if (resources.isActiveTargetBackBuffer || Material == null) return;

                var source = resources.activeColorTexture;
                var desc = renderGraph.GetTextureDesc(source);
                desc.name = "_RetroQuantizeColor";
                desc.clearBuffer = false;
                var destination = renderGraph.CreateTexture(desc);

                renderGraph.AddBlitPass(new RenderGraphUtils.BlitMaterialParameters(source, destination, Material, 0),
                    passName: "Retro Quantize");
                resources.cameraColor = destination; // later passes (the Point upscale) read the quantised image
            }
        }
    }
}
