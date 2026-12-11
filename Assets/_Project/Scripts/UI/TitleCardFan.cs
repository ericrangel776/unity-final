using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace DeckArpg.UI
{
    /// <summary>
    /// The title's fanned card spread (docs/specs/m5.9-ui-brand.md, Screens: Title): the 9 with the bell, the cracked
    /// Belfry and the red 0, laid out as in the marketing logo, with their feet behind the wordmark. The cards come
    /// pre-tilted in their sprites (rotating pixel art at runtime would smear it), so the fan never rotates anything.
    /// They sway 1 UI px up in turn, stepped, one cycle every <see cref="CycleSeconds"/> on unscaled time; with
    /// <see cref="UiMotion.Enabled"/> off they stay still.
    /// </summary>
    public sealed class TitleCardFan : MonoBehaviour
    {
        public const float CycleSeconds = 2f;
        /// <summary>How far the cards' feet tuck under the wordmark's top edge, in ref units.</summary>
        public const float Overlap = 36f;
        /// <summary>The side cards' distance from the middle one, in ref units (the logo's spacing at our scale).</summary>
        public const float Spread = 102f;
        /// <summary>The middle card sits this much higher than the side ones, as in the logo.</summary>
        public const float MiddleLift = 18f;

        private readonly List<Image> cards = new List<Image>();
        private readonly List<Vector2> rest = new List<Vector2>();

        public IReadOnlyList<Image> Cards => cards;
        /// <summary>The card raised this step (-1: none).</summary>
        public int Raised { get; private set; } = -1;

        /// <summary>
        /// Lays out <paramref name="sprites"/> (left, middle, right) with their bottom edges near <paramref name="feet"/>.
        /// The middle card is added last, so it overlaps the side ones.
        /// </summary>
        public void Build(Sprite[] sprites, Vector2 feet)
        {
            if (sprites == null || sprites.Length < 3) return;
            var centre = new Vector2(0.5f, 0.5f);
            var bottom = new Vector2(0.5f, 0f);
            int[] order = { 0, 2, 1 };
            float[] dx = { -Spread, 0f, Spread };
            float[] dy = { 0f, MiddleLift, 0f };
            var slots = new Image[3];
            foreach (int i in order)
            {
                var sprite = sprites[i];
                if (sprite == null) continue;
                var size = new Vector2(sprite.rect.width, sprite.rect.height) * PixelGrid.RefUnitsPerUiPixel;
                var image = UiFactory.CreateImage(transform, $"Card{i}", centre, bottom,
                    feet + new Vector2(dx[i], dy[i]), size, Color.white);
                image.sprite = sprite;
                image.raycastTarget = false;
                slots[i] = image;
            }
            foreach (var image in slots)
            {
                if (image == null) continue;
                cards.Add(image);
                rest.Add(image.rectTransform.anchoredPosition);
            }
            Step(Time.unscaledTime);
        }

        private void Update() => Step(Time.unscaledTime);

        /// <summary>Puts each card at its rest position, the one whose turn it is at <paramref name="time"/> 1 UI px up.</summary>
        public void Step(float time)
        {
            if (cards.Count == 0) return;
            Raised = UiMotion.Enabled ? Mathf.FloorToInt(time / (CycleSeconds / cards.Count)) % cards.Count : -1;
            for (int i = 0; i < cards.Count; i++)
                cards[i].rectTransform.anchoredPosition =
                    rest[i] + (i == Raised ? new Vector2(0f, PixelGrid.RefUnitsPerUiPixel) : Vector2.zero);
        }
    }
}
