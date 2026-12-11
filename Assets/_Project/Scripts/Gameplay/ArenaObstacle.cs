using UnityEngine;

namespace DeckArpg.Gameplay
{
    /// <summary>
    /// A solid prop in the arena (docs/specs/m5.5-environment.md, "Obstacles"): it blocks the player and enemies,
    /// enemies steer around it (<see cref="ObstacleSteering"/>), and travelling shots stop on it (cover). Added with
    /// its box collider by <see cref="RoomDressing"/> to every props child named <see cref="NamePrefix"/>*.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ArenaObstacle : MonoBehaviour
    {
        /// <summary>A props child whose name starts with this is an obstacle; every other child is ledge decor.</summary>
        public const string NamePrefix = "OB_";

        public BoxCollider Box { get; private set; }

        /// <summary>True if <paramref name="c"/> belongs to an arena obstacle.</summary>
        public static bool Is(Collider c) => c != null && c.GetComponentInParent<ArenaObstacle>() != null;

        /// <summary>
        /// Makes <paramref name="go"/> solid: a box collider fitted to its mesh (local bounds) and this marker. Returns
        /// null if it has no mesh.
        /// </summary>
        public static ArenaObstacle MakeSolid(GameObject go)
        {
            var filter = go.GetComponent<MeshFilter>();
            if (filter == null || filter.sharedMesh == null) return null;
            var bounds = filter.sharedMesh.bounds;
            var box = go.GetComponent<BoxCollider>();
            if (box == null) box = go.AddComponent<BoxCollider>();
            box.center = bounds.center;
            box.size = bounds.size;
            box.isTrigger = false;
            var obstacle = go.GetComponent<ArenaObstacle>();
            if (obstacle == null) obstacle = go.AddComponent<ArenaObstacle>();
            obstacle.Box = box;
            return obstacle;
        }
    }
}
