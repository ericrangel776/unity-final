using System;
using System.Collections.Generic;
using UnityEngine;

namespace DeckArpg.Gameplay
{
    /// <summary>One kit piece: its mesh and the materials its sub-meshes import with (named <c>MAT_Kit_*</c>).</summary>
    [Serializable]
    public sealed class RoomKitPiece
    {
        public Mesh mesh;
        public Material[] materials = Array.Empty<Material>();

        public bool IsValid => mesh != null && materials != null && materials.Length == mesh.subMeshCount;
    }

    /// <summary>
    /// How one place dresses the shared kit (docs/specs/m5.5-environment.md): its wall side, wall cap and floor
    /// materials (null keeps the kit's own) and an optional props prefab (renderers only, no colliders).
    /// </summary>
    [Serializable]
    public sealed class RoomPlaceLook
    {
        [Tooltip("RoomPalette.Place, e.g. \"Rush Hour Platform\" or \"The Lobby\".")]
        public string place;
        public Material side;
        public Material cap;
        public Material floor;
        public GameObject props;
    }

    /// <summary>
    /// The M5.5 room dressing (docs/specs/m5.5-environment.md): the shared kit's meshes and each place's look. Built by
    /// DeckArpg/Art/Build Room Set and loaded from Resources, so no scene needs rewiring. While there is no set
    /// (<see cref="Active"/> is null: tests, or the asset is missing) every room keeps the greybox floor and walls.
    /// </summary>
    [CreateAssetMenu(menuName = "DeckArpg/Room Set", fileName = "RoomSet")]
    public sealed class RoomSet : ScriptableObject
    {
        public const string ResourcePath = "RoomSet";
        /// <summary>The kit's material names; a place look replaces these slots and keeps every other one.</summary>
        public const string SideMaterial = "MAT_Kit_Side";
        public const string CapMaterial = "MAT_Kit_Cap";
        public const string FloorMaterial = "MAT_Kit_Floor";

        [SerializeField] private RoomKitPiece wallSegment = new RoomKitPiece();
        [SerializeField] private RoomKitPiece wallCorner = new RoomKitPiece();
        [SerializeField] private RoomKitPiece floor = new RoomKitPiece();
        [SerializeField] private List<RoomPlaceLook> places = new List<RoomPlaceLook>();

        public RoomKitPiece WallSegment { get => wallSegment; set => wallSegment = value; }
        public RoomKitPiece WallCorner { get => wallCorner; set => wallCorner = value; }
        public RoomKitPiece Floor { get => floor; set => floor = value; }
        public List<RoomPlaceLook> Places => places;

        public bool IsValid => wallSegment.IsValid && wallCorner.IsValid && floor.IsValid;

        /// <summary>The look for <paramref name="place"/>, or null: the kit's own materials and no props.</summary>
        public RoomPlaceLook LookFor(string place)
        {
            foreach (var look in places)
                if (look != null && look.place == place) return look;
            return null;
        }

        /// <summary>
        /// The materials <paramref name="piece"/> wears in <paramref name="look"/>: each <c>MAT_Kit_*</c> slot the look
        /// sets is replaced, every other slot keeps the kit material. A new array each call.
        /// </summary>
        public static Material[] MaterialsFor(RoomKitPiece piece, RoomPlaceLook look)
        {
            var result = (Material[])piece.materials.Clone();
            if (look == null) return result;
            for (int i = 0; i < result.Length; i++)
            {
                string name = result[i] != null ? result[i].name : null;
                if (name == SideMaterial && look.side != null) result[i] = look.side;
                else if (name == CapMaterial && look.cap != null) result[i] = look.cap;
                else if (name == FloorMaterial && look.floor != null) result[i] = look.floor;
            }
            return result;
        }

        // ---- The active set ----

        private static RoomSet loaded;
        private static bool triedLoad;

        /// <summary>Tests: replace the set (<c>null</c> plus <see cref="ForceNone"/> = greybox). Reset each play session.</summary>
        public static RoomSet Override { get; set; }
        public static bool ForceNone { get; set; }

        /// <summary>The set rooms dress with, or null for the greybox floor and walls.</summary>
        public static RoomSet Active
        {
            get
            {
                if (ForceNone) return null;
                if (Override != null) return Override;
                if (!triedLoad)
                {
                    triedLoad = true;
                    loaded = Resources.Load<RoomSet>(ResourcePath);
                }
                return loaded != null && loaded.IsValid ? loaded : null;
            }
        }

        // Domain reload may be disabled: don't keep a destroyed set or test override across play sessions.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            loaded = null;
            triedLoad = false;
            Override = null;
            ForceNone = false;
        }
    }
}
