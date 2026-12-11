using System.Collections.Generic;
using UnityEngine;

namespace DeckArpg.UI
{
    /// <summary>
    /// The stepped deal-in when a screen opens (docs/specs/m5.9-step7-ship.md, Motion): each item starts
    /// <see cref="UiMotion.DealInRisePx"/> UI px low and slides up over <see cref="UiMotion.DealInSeconds"/> with
    /// <see cref="UiFactory.EaseOutCubic"/>, each one <see cref="UiMotion.DealInStaggerSeconds"/> after the one before,
    /// squeezed so the whole open ends within <see cref="UiMotion.MaxOpenSeconds"/>. The offset is drawn through
    /// <see cref="UiMotionOffset"/> and snapped to the 3-unit grid every frame; item positions never change. Input is
    /// never locked: <see cref="RunScreens"/> calls <see cref="Finish"/> before it routes a key or click.
    /// </summary>
    public sealed class UiDealIn : MonoBehaviour
    {
        public const float RiseRef = UiMotion.DealInRisePx * PixelGrid.RefUnitsPerUiPixel;

        private readonly List<UiMotionOffset> items = new List<UiMotionOffset>();
        private float startedAt;
        private float stagger;

        public bool IsPlaying { get; private set; }
        /// <summary>How long the current (or last) deal-in takes from first item to last.</summary>
        public float TotalSeconds => UiMotion.DealInSeconds + stagger * Mathf.Max(0, items.Count - 1);
        public IReadOnlyList<UiMotionOffset> Items => items;

        /// <summary>The stagger for <paramref name="count"/> items: the usual step, squeezed to fit the open budget.</summary>
        public static float StaggerFor(int count) => count <= 1
            ? 0f
            : Mathf.Min(UiMotion.DealInStaggerSeconds, (UiMotion.MaxOpenSeconds - UiMotion.DealInSeconds) / (count - 1));

        /// <summary>Deals <paramref name="rects"/> in (inactive ones are skipped). With motion off it finishes at once.</summary>
        public void Play(IReadOnlyList<RectTransform> rects)
        {
            Finish();
            items.Clear();
            if (rects != null)
                foreach (var rect in rects)
                    if (rect != null && rect.gameObject.activeInHierarchy) items.Add(UiMotionOffset.For(rect));
            stagger = StaggerFor(items.Count);
            if (!UiMotion.Enabled || items.Count == 0) return;
            startedAt = Time.unscaledTime;
            IsPlaying = true;
            Step();
        }

        /// <summary>Snaps every item to its place.</summary>
        public void Finish()
        {
            IsPlaying = false;
            foreach (var item in items) if (item != null) item.SetDeal(0f);
        }

        private void Update()
        {
            if (IsPlaying) Step();
        }

        private void OnDisable() => Finish();

        private void Step()
        {
            if (!UiMotion.Enabled)
            {
                Finish();
                return;
            }
            float t = Time.unscaledTime - startedAt;
            for (int i = 0; i < items.Count; i++)
            {
                float p = Mathf.Clamp01((t - i * stagger) / UiMotion.DealInSeconds);
                if (items[i] != null) items[i].SetDeal(PixelGrid.Snap(RiseRef * (1f - UiFactory.EaseOutCubic(p))));
            }
            if (t >= TotalSeconds) Finish();
        }
    }
}
