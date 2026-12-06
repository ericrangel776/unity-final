using System.Linq;
using DeckArpg.Gameplay;
using NUnit.Framework;
using UnityEditor;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace DeckArpg.Tests.EditMode
{
    /// <summary>Guards the project configuration the rest of the codebase assumes.</summary>
    public class ProjectSetupTests
    {
        [Test]
        public void UniversalRenderPipeline_IsTheActivePipeline()
        {
            Assert.IsInstanceOf<UniversalRenderPipelineAsset>(GraphicsSettings.currentRenderPipeline);
        }

        // --- DS look (docs/specs/m5.2-ds-lookdev.md), applied by DeckArpg.Editor.DsRenderSetup ---

        private static UniversalRenderPipelineAsset PcPipeline =>
            AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>("Assets/Settings/PC_RPAsset.asset");

        [Test]
        public void PcPipeline_UpscalesWithPointFilter()
        {
            Assert.AreEqual(UpscalingFilterSelection.Point, PcPipeline.upscalingFilter);
        }

        // RetroLook lowers the scale at runtime and must restore it; a saved scale below 1 means it leaked into the asset.
        [Test]
        public void PcPipeline_IsSavedAtNativeRenderScale()
        {
            Assert.AreEqual(1f, PcPipeline.renderScale);
        }

        [Test]
        public void PcPipeline_HasNoRealtimeShadows()
        {
            Assert.IsFalse(PcPipeline.supportsMainLightShadows, "main light shadows");
            Assert.IsFalse(PcPipeline.supportsAdditionalLightShadows, "additional light shadows");
        }

        [Test]
        public void PcPipeline_HasHdrOff()
        {
            Assert.IsFalse(PcPipeline.supportsHDR);
        }

        [Test]
        public void PcRenderer_HasTheRetroQuantizeFeatureWithItsShader_AndNoSsao()
        {
            var data = AssetDatabase.LoadAssetAtPath<UniversalRendererData>("Assets/Settings/PC_Renderer.asset");
            var features = data.rendererFeatures;
            CollectionAssert.DoesNotContain(features.Select(f => f.GetType().Name), "ScreenSpaceAmbientOcclusion");
            var quantize = features.OfType<RetroQuantizeFeature>().SingleOrDefault();
            Assert.IsNotNull(quantize, "no RetroQuantizeFeature");
            Assert.IsNotNull(quantize.Shader, "the feature's shader is not assigned, so it would not ship in builds");
            Assert.AreEqual(RetroQuantizeFeature.ShaderName, quantize.Shader.name);
        }

        [Test]
        public void FogStripping_KeepsLinearFogInBuilds()
        {
            var so = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/GraphicsSettings.asset")[0]);
            Assert.AreEqual(1, so.FindProperty("m_FogStripping").intValue, "stripping must be Custom, not Automatic");
            Assert.IsTrue(so.FindProperty("m_FogKeepLinear").boolValue, "linear fog variants");
        }

        [Test]
        public void InputSystem_HasProjectWideActionsAssigned()
        {
            Assert.IsNotNull(InputSystem.actions, "Project-wide input actions are not assigned.");
        }

        [Test]
        public void InputSystem_DefinesThePlayerActionMap()
        {
            Assert.IsNotNull(InputSystem.actions.FindActionMap("Player"), "Missing 'Player' action map.");
        }

        [TestCase("Move")]
        [TestCase("Dash")]
        [TestCase("PlaySlot1")]
        [TestCase("PlaySlot2")]
        [TestCase("PlaySlot3")]
        [TestCase("Parry")]
        [TestCase("Poke")]
        [TestCase("Reload")]
        [TestCase("Stock")]
        [TestCase("Aim")]
        public void PlayerMap_DefinesCombatAction(string actionName)
        {
            var action = InputSystem.actions.FindActionMap("Player").FindAction(actionName);
            Assert.IsNotNull(action, $"Missing Player action '{actionName}'.");
            Assert.IsNotEmpty(action.bindings, $"Action '{actionName}' has no bindings.");
        }

        [TestCase("DeckArpg.Core")]
        [TestCase("DeckArpg.Gameplay")]
        public void GameAssembly_IsCompiledAndLoaded(string assemblyName)
        {
            var loaded = System.AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetName().Name);
            CollectionAssert.Contains(loaded, assemblyName);
        }

        [Test]
        public void CoreAssembly_DoesNotDependOnHigherLayers()
        {
            var core = System.AppDomain.CurrentDomain.GetAssemblies()
                .Single(a => a.GetName().Name == "DeckArpg.Core");
            var refs = core.GetReferencedAssemblies().Select(r => r.Name).ToArray();

            CollectionAssert.DoesNotContain(refs, "DeckArpg.Gameplay");
            CollectionAssert.DoesNotContain(refs, "DeckArpg.UI");
        }
    }
}
