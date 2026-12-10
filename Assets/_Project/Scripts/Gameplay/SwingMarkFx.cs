using DeckArpg.Core;
using UnityEngine;

namespace DeckArpg.Gameplay
{
    /// <summary>
    /// The look of an attack (docs/specs/m5.6-vfx-restyle.md): one flipbook per delivery, a child of its hitbox, so
    /// it lives and dies with the attack and can never change it. Strike = a slash arc, Throw = a spinning card (Fire:
    /// a fireball), Arcana = a ground sigil, Ice = a frost burst, Lightning = a crackling orb, Wind = a gust.
    /// </summary>
    public sealed class SwingMarkFx : MonoBehaviour
    {
        /// <summary>The slash is this much wider than the Strike box, so its tips read past the box.</summary>
        public const float SlashWidthScale = 1.25f;
        /// <summary>The thrown card's width over the projectile's diameter.</summary>
        public const float CardWidthScale = 1.6f;
        /// <summary>The Lightning orb's width over the bolt's diameter (the bolt is thin; its orb is not).</summary>
        public const float OrbWidthScale = 4f;
        /// <summary>The fireball's length over the projectile's diameter (its tail trails behind the hitbox).</summary>
        public const float FireballWidthScale = 2.5f;
        /// <summary>Ground marks sit this far above the floor so they don't z-fight it.</summary>
        public const float GroundLift = 0.03f;

        private AttackHitbox hitbox;
        private bool followRadius;
        private float radiusToWidth;

        public FxSprite Sprite { get; private set; }
        public Delivery Delivery { get; private set; }

        /// <summary>The clip a payload's mark plays.</summary>
        public static string ClipFor(in AttackPayload payload)
        {
            switch (payload.Delivery)
            {
                case Delivery.Projectile: return payload.Element == Element.Fire ? FxClipIds.Fireball : FxClipIds.CardThrow;
                case Delivery.Burst: return FxClipIds.Sigil;
                case Delivery.FrostBlast: return FxClipIds.FrostNova;
                case Delivery.ChainArc: return FxClipIds.Orb;
                case Delivery.Gust: return FxClipIds.Gust;
                default: return FxClipIds.Slash;
            }
        }

        /// <summary>Adds the mark to <paramref name="hb"/>; null when there is no FX library (the solid shape shows instead).</summary>
        public static SwingMarkFx Attach(AttackHitbox hb, bool flip)
        {
            if (hb == null || FxLibrary.Active == null) return null;
            var payload = hb.Payload;
            var color = ParticleFx.Opaque(ElementColors.For(payload));
            string clip = ClipFor(payload);

            var root = new GameObject("SwingMark");
            root.transform.SetParent(hb.transform, false);
            var mark = root.AddComponent<SwingMarkFx>();
            mark.hitbox = hb;
            mark.Delivery = payload.Delivery;

            var facing = FxSprite.Facing.Flat;
            float width;
            switch (payload.Delivery)
            {
                case Delivery.Projectile:
                    if (clip == FxClipIds.Fireball)
                    {
                        root.transform.localRotation = Quaternion.Euler(0f, -90f, 0f); // sprite's right = flight direction
                        width = hb.Radius * 2f * FireballWidthScale;
                    }
                    else
                    {
                        facing = FxSprite.Facing.Billboard;
                        width = hb.Radius * 2f * CardWidthScale;
                    }
                    break;
                case Delivery.Burst:
                    root.transform.localPosition = Vector3.down * (CombatantStatus.BodyCenterHeight - GroundLift);
                    mark.FollowRadius(2f);
                    width = hb.Radius * 2f;
                    break;
                case Delivery.FrostBlast:
                    facing = FxSprite.Facing.Billboard;
                    root.transform.localPosition = Vector3.down * CombatantStatus.BodyCenterHeight;
                    mark.FollowRadius(2f);
                    width = hb.Radius * 2f;
                    break;
                case Delivery.ChainArc:
                    facing = FxSprite.Facing.Billboard;
                    width = hb.Radius * 2f * OrbWidthScale;
                    break;
                case Delivery.Gust:
                    root.transform.localRotation = Quaternion.Euler(0f, -90f, 0f); // the gust blows along the box
                    width = hb.BoxSize.z;
                    break;
                default:
                    width = hb.BoxSize.x * SlashWidthScale;
                    break;
            }

            mark.Sprite = FxSprite.Create(root.transform, clip, color, facing, width, flip);
            if (mark.Sprite == null)
            {
                Destroy(root);
                return null;
            }
            return mark;
        }

        private void FollowRadius(float toWidth)
        {
            followRadius = true;
            radiusToWidth = toWidth;
        }

        // Start runs after the spawner's MakeGrowing / MakeBoomerang, so the planned lifetime is final.
        private void Start()
        {
            if (Sprite != null && hitbox != null) Sprite.Duration = hitbox.PlannedSeconds;
        }

        private void LateUpdate()
        {
            if (followRadius && Sprite != null && hitbox != null) Sprite.SetWidth(hitbox.Radius * radiusToWidth);
        }
    }
}
