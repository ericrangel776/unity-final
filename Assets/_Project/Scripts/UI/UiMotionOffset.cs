using UnityEngine;
using UnityEngine.UI;

namespace DeckArpg.UI
{
    /// <summary>
    /// The drawn offset of one UI item (a slip, a card face, a button, a page), made of three parts
    /// (docs/specs/m5.9-step7-ship.md, Motion): the deal-in rise (<see cref="UiDealIn"/>), the select lift
    /// (<see cref="SetLifted"/>, 2 UI px up over 0.06 s) and the press dip (<see cref="Press"/>, 1 UI px down for 0.05 s).
    /// The sum is snapped to the 3-unit grid and applied to every graphic under the item through
    /// <see cref="UiMotionMesh"/>, so the item's RectTransform never moves. Unscaled time throughout; with
    /// <see cref="UiMotion.Enabled"/> off, the lift jumps to its end and a press shows nothing.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class UiMotionOffset : MonoBehaviour
    {
        public const float LiftRef = UiMotion.SelectNudgePx * PixelGrid.RefUnitsPerUiPixel;
        public const float PressRef = UiMotion.PressPx * PixelGrid.RefUnitsPerUiPixel;

        private float deal;
        private bool lifted;
        private float liftFrom, liftTo, liftStartedAt = -1f;
        private float pressedAt = -1f;
        private Vector2 applied;

        /// <summary>The offset drawn now, in the item's units (always on the 3-unit grid).</summary>
        public Vector2 Offset => applied;
        public bool Lifted => lifted;
        /// <summary>True while the lift or the press is still moving.</summary>
        public bool IsMoving => liftStartedAt >= 0f || pressedAt >= 0f;

        /// <summary>The item's offset component, added the first time it's asked for.</summary>
        public static UiMotionOffset For(Component item)
        {
            var offset = item.GetComponent<UiMotionOffset>();
            return offset != null ? offset : item.gameObject.AddComponent<UiMotionOffset>();
        }

        /// <summary>The deal-in part: how far below its place the item is drawn (0 = in place). Set by <see cref="UiDealIn"/>.</summary>
        public void SetDeal(float below)
        {
            deal = below;
            Apply();
        }

        /// <summary>Lifts the item 2 UI px (select, hover, keyboard focus) or lowers it back.</summary>
        public void SetLifted(bool lift)
        {
            if (lift == lifted) return;
            lifted = lift;
            liftFrom = CurrentLift();
            liftTo = lift ? LiftRef : 0f;
            liftStartedAt = UiMotion.Enabled ? Time.unscaledTime : -1f;
            Apply();
        }

        /// <summary>Dips the item 1 UI px for <see cref="UiMotion.PressSeconds"/> (a click or confirm).</summary>
        public void Press()
        {
            if (!UiMotion.Enabled) return;
            pressedAt = Time.unscaledTime;
            Apply();
        }

        /// <summary>Ends every part: in place (plus the lift, if lifted), no dip.</summary>
        public void Finish()
        {
            deal = 0f;
            liftStartedAt = -1f;
            pressedAt = -1f;
            Apply();
        }

        private float CurrentLift()
        {
            if (liftStartedAt < 0f) return lifted ? LiftRef : 0f;
            float p = Mathf.Clamp01((Time.unscaledTime - liftStartedAt) / UiMotion.SelectSeconds);
            return Mathf.Lerp(liftFrom, liftTo, UiFactory.EaseOutCubic(p));
        }

        private void Update()
        {
            if (!IsMoving) return;
            if (liftStartedAt >= 0f && (!UiMotion.Enabled || Time.unscaledTime - liftStartedAt >= UiMotion.SelectSeconds))
                liftStartedAt = -1f;
            if (pressedAt >= 0f && (!UiMotion.Enabled || Time.unscaledTime - pressedAt >= UiMotion.PressSeconds))
                pressedAt = -1f;
            Apply();
        }

        private void OnDisable()
        {
            // A screen closed mid-motion opens in place next time.
            deal = 0f;
            liftStartedAt = -1f;
            pressedAt = -1f;
            Apply();
        }

        private void Apply()
        {
            float y = CurrentLift() - deal - (pressedAt >= 0f ? PressRef : 0f);
            var total = new Vector2(0f, PixelGrid.Snap(y));
            if (total == applied) return;
            applied = total;
            var world = transform.TransformVector(total);
            foreach (var graphic in GetComponentsInChildren<Graphic>(true))
            {
                var mesh = graphic.GetComponent<UiMotionMesh>();
                if (mesh == null)
                {
                    if (total == Vector2.zero) continue;
                    mesh = graphic.gameObject.AddComponent<UiMotionMesh>();
                }
                mesh.Offset = graphic.transform.InverseTransformVector(world);
            }
        }
    }
}
