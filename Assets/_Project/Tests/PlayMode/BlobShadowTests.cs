using System.Collections;
using DeckArpg.Gameplay;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.TestTools;

namespace DeckArpg.Tests.PlayMode
{
    /// <summary>The blob shadow under characters (docs/specs/m5.2-ds-lookdev.md).</summary>
    public class BlobShadowTests
    {
        private GameObject root;
        private Texture2D texture;
        private Material material;
        private BlobShadow blob;

        [SetUp]
        public void SetUp()
        {
            root = new GameObject("Character");
            FxShapes.CreateVisual(PrimitiveType.Capsule, "Body", root.transform, Color.gray);
            texture = BlobShadow.CreateTexture();
            material = BlobShadow.CreateMaterial(texture);
            blob = BlobShadow.Create(root.transform, material);
        }

        [TearDown]
        public void TearDown()
        {
            Object.Destroy(root);
            Object.Destroy(material);
            Object.Destroy(texture);
        }

        [Test]
        public void Create_LiesFlatJustAboveTheFeet_AsTheLastChild()
        {
            var t = blob.transform;
            Assert.AreSame(root.transform, t.parent);
            Assert.AreEqual(root.transform.childCount - 1, t.GetSiblingIndex(), "after the body (EnemyVariantTests reads the first renderer)");
            Assert.AreEqual(BlobShadow.Height, t.localPosition.y, 1e-6f);
            Assert.That(Vector3.Dot(t.forward, Vector3.down), Is.GreaterThan(0.999f), "the quad's face points up");
        }

        [Test]
        public void Create_HasNoColliderAndCastsNoShadow()
        {
            Assert.IsNull(blob.GetComponent<Collider>(), "a collider would block movement and hitboxes");
            var r = blob.GetComponent<Renderer>();
            Assert.AreEqual(ShadowCastingMode.Off, r.shadowCastingMode);
            Assert.IsFalse(r.receiveShadows);
        }

        [Test]
        public void Material_IsTransparentDsUnlit()
        {
            Assert.AreEqual(DsShaders.UnlitName, material.shader.name);
            Assert.AreEqual((int)RenderQueue.Transparent, material.renderQueue);
            Assert.AreEqual(BlobShadow.ShadowColor, material.color);
        }

        [Test]
        public void Texture_IsAPointFilteredDiscWithClearCorners()
        {
            Assert.AreEqual(FilterMode.Point, texture.filterMode);
            Assert.AreEqual(255, ((Color32)texture.GetPixel(16, 16)).a, "solid centre");
            Assert.AreEqual(0, ((Color32)texture.GetPixel(0, 0)).a, "clear corner");
        }

        [UnityTest]
        public IEnumerator BodyTint_FlashesTheBodyButNeverTheBlob()
        {
            var tint = BodyTint.For(root);
            tint.Set(BodyTint.Layer.Flash, Color.white);
            yield return null;
            yield return null; // LateUpdate applies the layer

            var block = new MaterialPropertyBlock();
            root.transform.Find("Body").GetComponent<Renderer>().GetPropertyBlock(block);
            Assert.IsFalse(block.isEmpty, "the body is flashed");
            blob.GetComponent<Renderer>().GetPropertyBlock(block);
            Assert.IsTrue(block.isEmpty, "the blob keeps its own colour");
        }
    }
}
