using System.Linq;
using DeckArpg.Gameplay;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Rendering;
using UnityEngine;
using UnityEngine.Rendering;

namespace DeckArpg.Tests.EditMode
{
    /// <summary>The DS-era shaders (docs/specs/m5.2-ds-lookdev.md) compile and keep the contract the game relies on.</summary>
    public class DsShaderTests
    {
        private static readonly string[] Names = { DsShaders.LitName, DsShaders.UnlitName };

        private static Shader Load(string name)
        {
            var shader = Shader.Find(name);
            Assert.IsNotNull(shader, $"'{name}' not found");
            return shader;
        }

        [TestCaseSource(nameof(Names))]
        public void Shader_ExistsAndCompilesWithoutErrors(string name)
        {
            var shader = Load(name);
            var errors = ShaderUtil.GetShaderMessages(shader)
                .Where(m => m.severity == ShaderCompilerMessageSeverity.Error)
                .Select(m => $"{m.message} ({m.file}:{m.line})");
            CollectionAssert.IsEmpty(errors);
            Assert.IsFalse(ShaderUtil.ShaderHasError(shader), $"'{name}' has errors");
            Assert.IsTrue(shader.isSupported, $"'{name}' is not supported");
        }

        // BodyTint drives _BaseColor; material.color and mainTexture must keep mapping onto _BaseColor/_BaseMap.
        [TestCaseSource(nameof(Names))]
        public void Shader_ExposesBaseColorAndBaseMapAsMain(string name)
        {
            var shader = Load(name);
            int color = shader.FindPropertyIndex("_BaseColor");
            int map = shader.FindPropertyIndex("_BaseMap");
            Assert.GreaterOrEqual(color, 0, "no _BaseColor");
            Assert.GreaterOrEqual(map, 0, "no _BaseMap");
            Assert.IsTrue((shader.GetPropertyFlags(color) & ShaderPropertyFlags.MainColor) != 0, "_BaseColor not [MainColor]");
            Assert.IsTrue((shader.GetPropertyFlags(map) & ShaderPropertyFlags.MainTexture) != 0, "_BaseMap not [MainTexture]");

            var material = new Material(shader);
            try
            {
                material.color = Color.red;
                Assert.AreEqual(Color.red, material.GetColor(DsShaders.BaseColorId));
            }
            finally { Object.DestroyImmediate(material); }
        }

        // BodyTint covers a painted body with _TintMix (flash, Elite and status cues); 0 by default = plain texture.
        [Test]
        public void DsLit_ExposesTintMix_DefaultingToTheTexture()
        {
            var shader = Load(DsShaders.LitName);
            int index = shader.FindPropertyIndex("_TintMix");
            Assert.GreaterOrEqual(index, 0, "no _TintMix");
            Assert.AreEqual(0f, shader.GetPropertyDefaultFloatValue(index));
        }

        [Test]
        public void DsLit_HasAnOutlinePassThatUrpDrawsWithTheForwardPass()
        {
            var shader = Load(DsShaders.LitName);
            var lightMode = new ShaderTagId("LightMode");
            var modes = Enumerable.Range(0, shader.passCount)
                .Select(i => shader.FindPassTagValue(i, lightMode).name).ToArray();
            // Unity interns tag names case-insensitively (this one reads back as "SRPDEFAULTUNLIT").
            Assert.That(modes, Has.Some.EqualTo(DsShaders.OutlinePass).IgnoreCase, string.Join(", ", modes));
            Assert.That(modes, Has.Some.EqualTo("UniversalForward").IgnoreCase, string.Join(", ", modes));
        }

        [Test]
        public void ConfigureOutline_EnablesThePassOnlyWithAWidth()
        {
            var material = new Material(Load(DsShaders.LitName));
            try
            {
                DsShaders.ConfigureOutline(material, 1f, Color.black);
                Assert.IsTrue(material.GetShaderPassEnabled(DsShaders.OutlinePass));
                Assert.AreEqual(1f, material.GetFloat(DsShaders.OutlineWidthId));
                Assert.AreEqual(Color.black, material.GetColor(DsShaders.OutlineColorId));

                DsShaders.ConfigureOutline(material, 0f, Color.black);
                Assert.IsFalse(material.GetShaderPassEnabled(DsShaders.OutlinePass));

                DsShaders.ConfigureOutline(material, -3f, Color.black);
                Assert.AreEqual(0f, material.GetFloat(DsShaders.OutlineWidthId), "negative widths clamp to 0");
                Assert.IsFalse(material.GetShaderPassEnabled(DsShaders.OutlinePass));
            }
            finally { Object.DestroyImmediate(material); }
        }

        [Test]
        public void ConfigureTransparent_BlendsWithoutDepthWriteInTheTransparentQueue()
        {
            var material = new Material(Load(DsShaders.UnlitName));
            try
            {
                DsShaders.ConfigureTransparent(material);
                Assert.AreEqual((float)BlendMode.SrcAlpha, material.GetFloat("_SrcBlend"));
                Assert.AreEqual((float)BlendMode.OneMinusSrcAlpha, material.GetFloat("_DstBlend"));
                Assert.AreEqual(0f, material.GetFloat("_ZWrite"));
                Assert.AreEqual((int)RenderQueue.Transparent, material.renderQueue);
            }
            finally { Object.DestroyImmediate(material); }
        }
    }
}
