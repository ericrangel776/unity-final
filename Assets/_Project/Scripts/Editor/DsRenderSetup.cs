using DeckArpg.Gameplay;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace DeckArpg.Editor
{
    /// <summary>
    /// Puts the project's render settings into the DS-era state (docs/specs/m5.2-ds-lookdev.md). Idempotent; edits the
    /// assets through SerializedObject so the diff stays reviewable. Batch mode:
    /// <c>-executeMethod DeckArpg.Editor.DsRenderSetup.Apply</c>. Run it with the Editor closed, then review
    /// <c>git diff Assets/Settings ProjectSettings</c>.
    /// </summary>
    public static class DsRenderSetup
    {
        public const string PipelinePath = "Assets/Settings/PC_RPAsset.asset";
        public const string RendererPath = "Assets/Settings/PC_Renderer.asset";
        private const string GraphicsSettingsPath = "ProjectSettings/GraphicsSettings.asset";
        private const string SsaoTypeName = "ScreenSpaceAmbientOcclusion";

        [MenuItem("DeckArpg/Art/Apply DS Render Settings")]
        public static void Apply()
        {
            ApplyPipeline();
            ApplyRenderer();
            ApplyFogStripping();
            AssetDatabase.SaveAssets();
            Debug.Log("DS render settings applied.");
        }

        /// <summary>Point upscaling at native scale (RetroLook lowers it at runtime), no real-time shadows, no HDR.</summary>
        private static void ApplyPipeline()
        {
            var asset = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(PipelinePath);
            var so = new SerializedObject(asset);
            so.FindProperty("m_UpscalingFilter").intValue = (int)UpscalingFilterSelection.Point;
            so.FindProperty("m_RenderScale").floatValue = 1f;
            so.FindProperty("m_MainLightShadowsSupported").boolValue = false;
            so.FindProperty("m_AdditionalLightShadowsSupported").boolValue = false;
            so.FindProperty("m_SoftShadowsSupported").boolValue = false;
            // HDR's B10G11R11 buffer has 5-bit blue, which would re-quantise the 6-bit levels; nothing uses HDR.
            so.FindProperty("m_SupportsHDR").boolValue = false;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(asset);
        }

        /// <summary>Removes SSAO (it softens the hard-pixel look) and adds the retro quantize feature once.</summary>
        private static void ApplyRenderer()
        {
            var data = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(RendererPath);
            var so = new SerializedObject(data);
            var features = so.FindProperty("m_RendererFeatures");
            var map = so.FindProperty("m_RendererFeatureMap");

            RetroQuantizeFeature quantize = null;
            for (int i = features.arraySize - 1; i >= 0; i--)
            {
                var feature = features.GetArrayElementAtIndex(i).objectReferenceValue;
                if (feature is RetroQuantizeFeature existing)
                {
                    quantize = existing;
                    continue;
                }
                if (feature == null || feature.GetType().Name != SsaoTypeName) continue;

                features.GetArrayElementAtIndex(i).objectReferenceValue = null;
                features.DeleteArrayElementAtIndex(i);
                map.DeleteArrayElementAtIndex(i);
                so.ApplyModifiedPropertiesWithoutUndo();
                AssetDatabase.RemoveObjectFromAsset(feature);
                Object.DestroyImmediate(feature, true);
            }

            if (quantize == null)
            {
                quantize = ScriptableObject.CreateInstance<RetroQuantizeFeature>();
                quantize.name = "RetroQuantize";
                AssetDatabase.AddObjectToAsset(quantize, data);
                AssetDatabase.TryGetGUIDAndLocalFileIdentifier(quantize, out _, out long localId);

                int index = features.arraySize;
                features.arraySize = index + 1;
                features.GetArrayElementAtIndex(index).objectReferenceValue = quantize;
                map.arraySize = index + 1;
                map.GetArrayElementAtIndex(index).longValue = localId;
            }
            quantize.Shader = Shader.Find(RetroQuantizeFeature.ShaderName);
            EditorUtility.SetDirty(quantize);

            so.ApplyModifiedPropertiesWithoutUndo();
            data.SetDirty();
            EditorUtility.SetDirty(data);
        }

        /// <summary>
        /// Keep the linear-fog variants in builds no matter what the scenes say (Automatic stripping only keeps the fog
        /// modes the built scenes use), and drop the exponential ones nothing uses.
        /// </summary>
        private static void ApplyFogStripping()
        {
            var settings = AssetDatabase.LoadAllAssetsAtPath(GraphicsSettingsPath)[0];
            var so = new SerializedObject(settings);
            so.FindProperty("m_FogStripping").intValue = 1; // Custom
            so.FindProperty("m_FogKeepLinear").boolValue = true;
            so.FindProperty("m_FogKeepExp").boolValue = false;
            so.FindProperty("m_FogKeepExp2").boolValue = false;
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
