using DeckArpg.Core;
using UnityEngine;

namespace DeckArpg.Gameplay
{
    /// <summary>
    /// Greybox readability for element statuses: afflicted bodies pulse in the element colour, and one small pip per
    /// active status floats above the head. The tint is the lowest <see cref="BodyTint"/> layer, so a hit flash or the
    /// boss's state tint shows over it. Runs on unscaled time.
    /// </summary>
    [RequireComponent(typeof(ElementStatusEffects))]
    public sealed class ElementStatusFx : MonoBehaviour
    {
        /// <summary>
        /// Pip height above the root (the feet). The greybox body is 2 u tall, so this floats them just over the head
        /// (the spec's HitFeedbackHeight + 0.6 = 1.6 sat inside the body).
        /// </summary>
        public const float PipHeight = 2.35f;
        public const float PipSize = 0.22f;
        public const float PipSpacing = 0.3f;
        public const float PulseHz = 3f;
        public const float MaxTint = 0.65f;
        /// <summary>M5.6: a status icon's width (a looping flame or frost flipbook in place of the sphere pip).</summary>
        public const float IconWidth = 0.7f;
        public const float IconSpacing = 0.75f;

        private ElementStatusEffects effects;
        private BodyTint tint;
        private Transform burnPip, chillPip;
        private bool tinted;
        private bool icons;

        public bool HasBurnPip => burnPip != null && burnPip.gameObject.activeSelf;
        public bool HasChillPip => chillPip != null && chillPip.gameObject.activeSelf;
        public int PipCount => (HasBurnPip ? 1 : 0) + (HasChillPip ? 1 : 0);
        /// <summary>True when the pips are M5.6 flipbook icons rather than spheres.</summary>
        public bool UsesIcons => icons;
        /// <summary>The tint applied last frame (clear when untinted).</summary>
        public Color CurrentTint { get; private set; }

        private void Awake()
        {
            effects = GetComponent<ElementStatusEffects>();
            // Before the pips exist, so they are never tinted.
            tint = BodyTint.For(gameObject);
            icons = FxLibrary.Active != null;
            burnPip = CreatePip("BurnPip", Element.Fire, FxClipIds.StatusBurn);
            chillPip = CreatePip("ChillPip", Element.Ice, FxClipIds.StatusChill);
        }

        private void OnDisable() => ClearTint();

        private void LateUpdate()
        {
            bool burning = effects.IsBurning, chilled = effects.IsChilled;
            burnPip.gameObject.SetActive(burning);
            chillPip.gameObject.SetActive(chilled);
            if (burning || chilled) PlacePips(burning, chilled);

            if (!burning && !chilled)
            {
                ClearTint();
                return;
            }
            var element = burning && (!chilled || Mathf.Repeat(Time.unscaledTime, 1f) < 0.5f) ? Element.Fire : Element.Ice;
            var color = ParticleFx.Opaque(ElementColors.For(element));
            float pulse = (0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * PulseHz * Mathf.PI * 2f)) * MaxTint;
            tint.Set(BodyTint.Layer.Status, color, pulse);
            CurrentTint = color;
            tinted = true;
        }

        private void PlacePips(bool burning, bool chilled)
        {
            var head = transform.position + Vector3.up * PipHeight * Mathf.Max(0.01f, transform.lossyScale.y);
            var cam = Camera.main;
            var right = cam != null ? cam.transform.right : Vector3.right;
            int count = (burning ? 1 : 0) + (chilled ? 1 : 0);
            float spacing = icons ? IconSpacing : PipSpacing;
            float x = -(count - 1) * 0.5f * spacing;
            if (burning) { Place(burnPip, head + right * x); x += spacing; }
            if (chilled) Place(chillPip, head + right * x);
        }

        private void Place(Transform pip, Vector3 position)
        {
            pip.position = position;
            // World size stays constant on scaled bodies (Elites, the boss).
            float s = Mathf.Max(0.01f, transform.lossyScale.x);
            pip.localScale = Vector3.one * ((icons ? 1f : PipSize) / s);
        }

        private void ClearTint()
        {
            if (!tinted) return;
            tinted = false;
            CurrentTint = Color.clear;
            tint.Clear(BodyTint.Layer.Status);
        }

        private Transform CreatePip(string name, Element element, string iconClip)
        {
            if (icons)
            {
                // M5.6: an icon anchored at its foot on the pip's spot; the icon faces the camera and loops.
                var holder = new GameObject(name);
                holder.transform.SetParent(transform, false);
                var icon = FxSprite.Create(holder.transform, iconClip, ElementColors.Fx(element), FxSprite.Facing.Billboard,
                    IconWidth);
                if (icon != null) icon.UnscaledTime = true;
                holder.SetActive(false);
                return holder.transform;
            }
            var pip = FxShapes.CreateVisual(PrimitiveType.Sphere, name, transform, ParticleFx.Opaque(ElementColors.For(element)));
            pip.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            pip.SetActive(false);
            return pip.transform;
        }
    }
}
