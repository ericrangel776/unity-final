using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace DeckArpg.Gameplay
{
    /// <summary>
    /// Dresses the arena for the current place (docs/specs/m5.5-environment.md): the shared kit's floor, wall ring and
    /// corners in the place's materials, plus its props. The kit and the ledge decor are look only; props children named
    /// <see cref="ArenaObstacle.NamePrefix"/>* become solid obstacles. It hides the greybox floor and walls by switching
    /// their renderers off, so their colliders, the spawns, door and camera never move.
    /// With no <see cref="RoomSet.Active"/> it does nothing and the greybox stays. Owned by <see cref="RoomAtmosphere"/>.
    /// </summary>
    public sealed class RoomDressing
    {
        /// <summary>The greybox arena (GreyboxArenaBuilder): walls centred 12 m out, 1 m thick, 2 m tall.</summary>
        public const float ArenaHalfSize = 12f;
        public const float WallThickness = 1f;
        /// <summary>Where the play area ends: the walls' inner faces. The kit's inner faces sit exactly here.</summary>
        public const float InnerFace = ArenaHalfSize - WallThickness * 0.5f;
        /// <summary>Kit wall segments are 2 m wide; 12 of them span a 24 m side.</summary>
        public const float SegmentWidth = 2f;
        public const int SegmentsPerSide = 12;
        public const string RootName = "RoomDressing";
        /// <summary>Not "Floor": that name is the greybox floor's, which the dressing hides.</summary>
        public const string FloorPieceName = "KitFloor";
        public const string GreyboxFloorName = "Floor";
        public const string GreyboxWallsName = "Walls";

        private readonly Scene scene;
        private GameObject root;
        private GameObject props;
        private readonly List<MeshRenderer> walls = new List<MeshRenderer>();
        private readonly List<MeshRenderer> corners = new List<MeshRenderer>();
        private MeshRenderer floor;
        private RoomSet builtFrom;

        public RoomDressing(Scene scene) => this.scene = scene;

        /// <summary>The dressing root while a set is applied, else null.</summary>
        public GameObject Root => root;
        /// <summary>The place dressed last, or null while the greybox shows.</summary>
        public string CurrentPlace { get; private set; }
        public GameObject Props => props;
        /// <summary>The current place's solid obstacles (empty while the greybox shows or the place has none).</summary>
        public IReadOnlyList<ArenaObstacle> Obstacles => obstacles;
        private readonly List<ArenaObstacle> obstacles = new List<ArenaObstacle>();

        /// <summary>Dresses the arena as <paramref name="place"/>, or restores the greybox when there is no active set.</summary>
        public void Apply(string place)
        {
            var set = RoomSet.Active;
            if (set == null)
            {
                Clear();
                return;
            }
            if (root == null || builtFrom != set) Build(set);

            var look = set.LookFor(place);
            foreach (var r in walls) r.sharedMaterials = RoomSet.MaterialsFor(set.WallSegment, look);
            foreach (var r in corners) r.sharedMaterials = RoomSet.MaterialsFor(set.WallCorner, look);
            floor.sharedMaterials = RoomSet.MaterialsFor(set.Floor, look);

            Discard(props); // a room change hides the old props this frame (Destroy itself waits for the frame's end)
            props = null;
            obstacles.Clear();
            if (look != null && look.props != null)
            {
                props = Object.Instantiate(look.props, root.transform, false);
                props.name = "Props";
                props.SetActive(true);
                foreach (var r in props.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = ShadowCastingMode.Off;
                foreach (var t in props.GetComponentsInChildren<Transform>())
                {
                    if (!t.name.StartsWith(ArenaObstacle.NamePrefix)) continue;
                    var obstacle = ArenaObstacle.MakeSolid(t.gameObject);
                    if (obstacle != null) obstacles.Add(obstacle);
                }
                Physics.SyncTransforms(); // solid this frame: spawns and steering query them right away
            }
            SetGreyboxVisible(false);
            CurrentPlace = place;
        }

        /// <summary>Removes the dressing and shows the greybox again.</summary>
        public void Clear()
        {
            Discard(root);
            root = null;
            props = null;
            obstacles.Clear();
            builtFrom = null;
            walls.Clear();
            corners.Clear();
            floor = null;
            SetGreyboxVisible(true);
            CurrentPlace = null;
        }

        private void Build(RoomSet set)
        {
            Clear();
            builtFrom = set;
            root = new GameObject(RootName);
            if (scene.IsValid() && root.scene != scene) SceneManager.MoveGameObjectToScene(root, scene);

            floor = AddPiece(FloorPieceName, set.Floor, Vector3.zero, Quaternion.identity);

            // Each side: the segment's inner face (its +Z face, the Blender -Y front) on the play area's edge, its depth
            // outward. Placed from the mesh bounds, so the export's axis mapping can't shift a wall into the arena.
            var seg = set.WallSegment.mesh.bounds;
            var segOffset = new Vector3(-seg.center.x, -seg.min.y, -seg.max.z);
            var outward = new[] { Vector3.forward, Vector3.right, Vector3.back, Vector3.left };
            for (int s = 0; s < outward.Length; s++)
            {
                var rot = Quaternion.LookRotation(-outward[s]);
                var along = rot * Vector3.right;
                for (int i = 0; i < SegmentsPerSide; i++)
                {
                    float offset = -ArenaHalfSize + SegmentWidth * (i + 0.5f);
                    var pos = outward[s] * InnerFace + along * offset + rot * segOffset;
                    walls.Add(AddPiece($"Wall_{s}_{i}", set.WallSegment, pos, rot));
                }
            }

            // Corners fill the squares the four runs leave between ArenaHalfSize and the walls' outer faces.
            float outer = InnerFace + SegmentWidth;
            var c = set.WallCorner.mesh.bounds;
            Vector3 CornerAt(float minX, float minZ) => new Vector3(minX - c.min.x, -c.min.y, minZ - c.min.z);
            corners.Add(AddPiece("Corner_NE", set.WallCorner, CornerAt(ArenaHalfSize, ArenaHalfSize), Quaternion.identity));
            corners.Add(AddPiece("Corner_NW", set.WallCorner, CornerAt(-outer, ArenaHalfSize), Quaternion.identity));
            corners.Add(AddPiece("Corner_SW", set.WallCorner, CornerAt(-outer, -outer), Quaternion.identity));
            corners.Add(AddPiece("Corner_SE", set.WallCorner, CornerAt(ArenaHalfSize, -outer), Quaternion.identity));
        }

        private MeshRenderer AddPiece(string name, RoomKitPiece piece, Vector3 position, Quaternion rotation)
        {
            var go = new GameObject(name);
            go.transform.SetParent(root.transform, false);
            go.transform.SetPositionAndRotation(position, rotation);
            go.AddComponent<MeshFilter>().sharedMesh = piece.mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterials = piece.materials;
            r.shadowCastingMode = ShadowCastingMode.Off; // DS look: blob shadows only (docs/specs/m5.2-ds-lookdev.md)
            return r;
        }

        private static void Discard(GameObject go)
        {
            if (go == null) return;
            go.SetActive(false);
            Object.Destroy(go);
        }

        private void SetGreyboxVisible(bool visible)
        {
            if (!scene.IsValid() || !scene.isLoaded) return;
            foreach (var go in scene.GetRootGameObjects())
            {
                if (go.name != GreyboxFloorName && go.name != GreyboxWallsName) continue;
                foreach (var r in go.GetComponentsInChildren<Renderer>(true)) r.enabled = visible;
            }
        }
    }
}
