using UnityEngine;
using UnityEngine.Rendering;

namespace DeckArpg.Gameplay
{
    /// <summary>
    /// A soft dark disc on the ground under a character, in place of real-time shadows (docs/design/art-direction.md:
    /// "no real-time shadows on characters, a blob shadow instead"). A direct child of the character root, so
    /// <see cref="DeathPop"/> squashes and hides it with the body; <see cref="BodyTint"/> skips it, so hit flashes and
    /// variant colours never reach it. It has no collider and plays no part in gameplay.
    /// </summary>
    public sealed class BlobShadow : MonoBehaviour
    {
        public const string ObjectName = "BlobShadow";
        /// <summary>Just above the floor, so it never z-fights with it.</summary>
        public const float Height = 0.02f;
        public const float DefaultRadius = 0.6f;
        public static readonly Color ShadowColor = new Color(0f, 0f, 0f, 0.55f);

        /// <summary>Adds the disc as the last child of <paramref name="root"/> (feet at the root's origin).</summary>
        public static BlobShadow Create(Transform root, Material material, float radius = DefaultRadius)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.name = ObjectName;
            go.transform.SetParent(root, false);
            go.transform.localPosition = new Vector3(0f, Height, 0f);
            go.transform.localRotation = Quaternion.Euler(90f, 0f, 0f); // the quad faces up
            go.transform.localScale = new Vector3(radius * 2f, radius * 2f, 1f);
            go.transform.SetAsLastSibling();

            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            return go.AddComponent<BlobShadow>();
        }

        /// <summary>
        /// The disc texture: white with alpha in a few hard steps (a DS-style blob, not a smooth gradient). The colour
        /// and overall strength come from the material's <c>_BaseColor</c>.
        /// </summary>
        public static Texture2D CreateTexture(int size = 32)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "BlobShadowDisc",
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };
            var pixels = new Color32[size * size];
            float c = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float d = Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c)) / (size * 0.5f);
                byte a = d < 0.6f ? (byte)255 : d < 0.8f ? (byte)170 : d < 1f ? (byte)85 : (byte)0;
                pixels[y * size + x] = new Color32(255, 255, 255, a);
            }
            tex.SetPixels32(pixels);
            tex.Apply(false);
            return tex;
        }

        /// <summary>DS Unlit, alpha-blended, black at <see cref="ShadowColor"/>'s strength.</summary>
        public static Material CreateMaterial(Texture2D texture)
        {
            var material = new Material(DsShaders.Unlit) { name = "BlobShadow", mainTexture = texture };
            material.color = ShadowColor;
            DsShaders.ConfigureTransparent(material);
            return material;
        }
    }
}
