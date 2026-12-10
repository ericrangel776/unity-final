using UnityEngine;

namespace DeckArpg.Gameplay
{
    /// <summary>
    /// Turns the player's visual model to face where it moves, while the root keeps facing the aim (docs/specs/m5.4b-nico.md).
    /// The root's rotation is gameplay (<see cref="PlayerMotor"/> sets it to the aim, and hitboxes spawn from it), so only
    /// the <see cref="CharacterModelSlot.Model"/> child turns. For any action (<see cref="CharacterAnimatorBridge.ActionFacingAim"/>)
    /// and when standing still, the model snaps back to the aim. Movement comes from the root's position delta, as the
    /// bridge's Speed does. Runs in LateUpdate, after the motor rotated the root; the turn uses scaled time, so hit-stop
    /// and pause freeze it. With no model it does nothing.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PlayerModelFacing : MonoBehaviour
    {
        /// <summary>How fast the model turns toward its movement, in degrees per scaled second.</summary>
        public const float TurnDegreesPerSecond = 900f;

        private CharacterModelSlot slot;
        private CharacterAnimatorBridge bridge;
        private Vector3 lastPosition;
        private Quaternion facing;
        private bool started;

        private void Awake()
        {
            slot = GetComponent<CharacterModelSlot>();
            bridge = GetComponent<CharacterAnimatorBridge>();
        }

        private void OnEnable() => started = false;

        private void LateUpdate()
        {
            var model = slot != null ? slot.Model : null;
            if (model == null) return;
            if (bridge == null) bridge = GetComponent<CharacterAnimatorBridge>();
            var t = model.transform;
            var position = transform.position;
            if (!started)
            {
                started = true;
                lastPosition = position;
                facing = t.rotation;
                return;
            }

            float dt = Time.deltaTime;
            if (dt <= 0f)
            {
                t.rotation = facing; // hit-stop or pause: the model holds its world facing
                return;
            }

            var delta = position - lastPosition;
            delta.y = 0f;
            lastPosition = position;
            bool aiming = bridge != null && bridge.ActionFacingAim;
            if (aiming || delta.magnitude / dt < CharacterAnimatorParams.WalkThreshold)
            {
                t.localRotation = Quaternion.identity;
            }
            else
            {
                var target = Quaternion.LookRotation(delta.normalized, Vector3.up);
                t.rotation = Quaternion.RotateTowards(facing, target, TurnDegreesPerSecond * dt);
            }
            facing = t.rotation;
        }
    }
}
