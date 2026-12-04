using System.Collections;
using DeckArpg.Core;
using DeckArpg.Gameplay;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.TestTools;

namespace DeckArpg.Tests.PlayMode
{
    /// <summary>
    /// <see cref="RetroLook"/> applies the saved retro settings to the pipeline and restores the asset when it goes away
    /// (docs/specs/m5.2-ds-lookdev.md). Headless runs can't create RenderTextures, so the tests work from whatever pixel
    /// height the camera has; <c>RetroSettingsTests</c> pins the exact factors (1080 -> x4 and so on).
    /// </summary>
    public class RetroLookTests : RunSceneTest
    {
        private ISettingsStore savedStore;
        private Camera cam;
        private RetroLook look;
        private Rect rect;
        private float assetScaleBefore;
        private UpscalingFilterSelection assetFilterBefore;

        private static UniversalRenderPipelineAsset Pipeline =>
            (UniversalRenderPipelineAsset)GraphicsSettings.currentRenderPipeline;

        protected override void OnRunLoaded()
        {
            savedStore = RetroSettings.Store;
            RetroSettings.Store = new MemorySettingsStore();
            cam = Camera.main;
            Assert.IsNotNull(cam, "no main camera");
            rect = cam.rect;
            look = cam.GetComponent<RetroLook>();
            if (look != null) look.enabled = false; // restore the asset first, then measure it untouched
            assetScaleBefore = Pipeline.renderScale;
            assetFilterBefore = Pipeline.upscalingFilter;
            if (look == null) look = cam.gameObject.AddComponent<RetroLook>();
            else look.enabled = true;
        }

        [TearDown]
        public void RestoreStoreAndCamera()
        {
            if (look != null) look.enabled = false;
            if (cam != null) cam.rect = rect;
            RetroSettings.Store = savedStore;
        }

        private int Expected(int lines) => RetroMath.ScaleFactor(cam.pixelHeight, lines);

        [Test]
        public void RetroOn_ScalesByTheWholeFactor_WithPointSnapAndQuantize()
        {
            int k = Expected(RetroSettings.DefaultLines);
            Assert.AreEqual(k, look.ScaleFactor, $"camera height {cam.pixelHeight}");
            Assert.AreEqual(1f / k, Pipeline.renderScale, 1e-6f);
            Assert.AreEqual(UpscalingFilterSelection.Point, Pipeline.upscalingFilter);
            Assert.AreEqual(1f, Shader.GetGlobalFloat(RetroLook.SnapId));
            Assert.AreEqual(RetroMath.EffectiveLines(cam.pixelHeight, RetroSettings.DefaultLines),
                Shader.GetGlobalFloat(RetroLook.GridHeightId));
            Assert.IsTrue(RetroQuantizeFeature.Active);
        }

        [Test]
        public void RetroOff_RendersAtNativeScale_WithoutSnapOrQuantize()
        {
            RetroSettings.Enabled = false;
            Assert.AreEqual(1, look.ScaleFactor);
            Assert.AreEqual(1f, Pipeline.renderScale);
            Assert.AreEqual(0f, Shader.GetGlobalFloat(RetroLook.SnapId));
            Assert.IsFalse(RetroQuantizeFeature.Active);
            Assert.AreEqual(240f, Shader.GetGlobalFloat(RetroLook.GridHeightId), "outline unit = the target lines");
        }

        [Test]
        public void DitherSetting_ReachesTheQuantizePass()
        {
            RetroSettings.Dither = false;
            Assert.AreEqual(0f, RetroQuantizeFeature.Dither);
            RetroSettings.Dither = true;
            Assert.AreEqual(1f, RetroQuantizeFeature.Dither);
        }

        [Test]
        public void LinesSetting_ChangesTheScale()
        {
            RetroSettings.Lines = 192;
            Assert.AreEqual(Expected(192), look.ScaleFactor);
            Assert.AreEqual(1f / Expected(192), Pipeline.renderScale, 1e-6f);
        }

        [UnityTest]
        public IEnumerator TargetHeightChange_ReappliesTheScale()
        {
            int fullHeight = cam.pixelHeight;
            Assume.That(fullHeight, Is.GreaterThanOrEqualTo(480), "the headless screen is too small to halve meaningfully");
            cam.rect = new Rect(0f, 0f, 1f, 0.5f); // half the viewport: half the pixel height
            int height = cam.pixelHeight;
            Assert.Less(height, fullHeight);
            yield return null;
            yield return null; // LateUpdate notices the new height
            int expected = RetroMath.ScaleFactor(height, RetroSettings.DefaultLines);
            Assert.AreEqual(expected, look.ScaleFactor, $"heights {fullHeight} -> {height}");
            Assert.AreEqual(1f / expected, Pipeline.renderScale, 1e-6f);
        }

        // Point upscaling only happens on URP's FinalPost path, which needs camera post-processing.
        [Test]
        public void TurnsCameraPostProcessingOn()
        {
            Assert.IsTrue(cam.GetUniversalAdditionalCameraData().renderPostProcessing);
        }

        [Test]
        public void Disabling_RestoresTheAssetsOwnScaleAndFilter()
        {
            look.enabled = false;
            Assert.AreEqual(assetScaleBefore, Pipeline.renderScale);
            Assert.AreEqual(assetFilterBefore, Pipeline.upscalingFilter);
            Assert.IsFalse(RetroQuantizeFeature.Active);
            Assert.AreEqual(0f, Shader.GetGlobalFloat(RetroLook.SnapId));
        }
    }
}
