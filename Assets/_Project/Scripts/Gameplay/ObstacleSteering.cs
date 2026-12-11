using UnityEngine;

namespace DeckArpg.Gameplay
{
    /// <summary>
    /// Keeps enemies from walking into arena obstacles (docs/specs/m5.5-environment.md, "Obstacles"). There is no
    /// navmesh: an enemy walks straight at its target, and when an <see cref="ArenaObstacle"/> is in the way, closer
    /// than the target, it walks along the obstacle's face instead, on one side, kept until the way is clear.
    /// Obstacles are convex boxes kept 2.5 m apart, so sliding along a face always comes round the corner.
    /// </summary>
    public static class ObstacleSteering
    {
        /// <summary>How far ahead an enemy looks for an obstacle.</summary>
        public const float LookAhead = 1.5f;
        /// <summary>How much of the steered direction pushes away from the face, so the body doesn't scrape it.</summary>
        public const float PushOff = 0.25f;

        private static readonly RaycastHit[] Hits = new RaycastHit[8];

        /// <summary>How far a line to the target is checked for an obstacle in the way (a retreat has no target).</summary>
        public const float MaxCheck = 30f;

        /// <summary>
        /// The direction to walk: <paramref name="desired"/> (flat, normalised), or, when an obstacle closer than
        /// <paramref name="targetDistance"/> is within <see cref="LookAhead"/>, the way along its face. <paramref name="side"/>
        /// is the body's remembered way round (0 = none yet): kept while any obstacle is between it and the target, so a
        /// head-on approach doesn't flip sides every frame, and reset once the way is clear.
        /// </summary>
        public static Vector3 Steer(CharacterController body, Vector3 desired, float targetDistance, ref int side)
        {
            desired.y = 0f;
            if (desired.sqrMagnitude < 1e-6f || body == null) return desired;
            desired.Normalize();

            float radius = body.radius * Mathf.Max(body.transform.lossyScale.x, body.transform.lossyScale.z);
            var origin = body.transform.position + Vector3.up * Mathf.Max(radius, 0.5f);
            float reach = Mathf.Min(MaxCheck, targetDistance - radius);
            if (reach <= 0f)
            {
                side = 0;
                return desired;
            }

            int n = Physics.SphereCastNonAlloc(origin, radius * 0.9f, desired, Hits, reach, ~0, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue;
            Vector3 normal = Vector3.zero;
            for (int i = 0; i < n; i++)
            {
                var hit = Hits[i];
                if (hit.distance <= 0f || hit.distance >= best || !ArenaObstacle.Is(hit.collider)) continue;
                best = hit.distance;
                normal = hit.normal;
            }
            if (best == float.MaxValue)
            {
                side = 0; // the way to the target is clear
                return desired;
            }
            return best > LookAhead ? desired : AroundFace(desired, normal, ref side);
        }

        /// <summary>
        /// The way along a face with outward <paramref name="normal"/>: its tangent on the side closer to
        /// <paramref name="desired"/>, pushed slightly off the face. Flat and normalised.
        /// </summary>
        public static Vector3 AroundFace(Vector3 desired, Vector3 normal)
        {
            int side = 0;
            return AroundFace(desired, normal, ref side);
        }

        /// <summary>
        /// As <see cref="AroundFace(Vector3, Vector3)"/>, but a non-zero <paramref name="side"/> (+1 = the tangent
        /// up x normal, -1 = the other) is kept; 0 picks the side closer to <paramref name="desired"/> and stores it.
        /// </summary>
        public static Vector3 AroundFace(Vector3 desired, Vector3 normal, ref int side)
        {
            desired.y = 0f;
            normal.y = 0f;
            if (normal.sqrMagnitude < 1e-6f) return desired.normalized;
            normal.Normalize();
            var tangent = Vector3.Cross(Vector3.up, normal);
            if (side == 0) side = Vector3.Dot(tangent, desired) < 0f ? -1 : 1;
            return (tangent * side + normal * PushOff).normalized;
        }
    }
}
