using System.IO;
using System.Linq;
using DeckArpg.Core;
using DeckArpg.Gameplay;
using UnityEditor;
using UnityEngine;

namespace DeckArpg.Editor
{
    /// <summary>
    /// Fills <see cref="RoomSet"/> (<see cref="SetPath"/>, under Resources) from the exported room kit
    /// (<c>ArtSource/environment/kit_shared.blend</c> -> <see cref="KitPath"/>) and the place recipes below
    /// (docs/specs/m5.5-environment.md). Each recipe copies its Kenney tiles (CC0, <c>ArtSource/environment/kenney/</c>)
    /// into <see cref="PlaceTextureRoot"/> and makes DS Lit materials from the kit's own, so a rebuild is reproducible.
    /// </summary>
    public static class RoomSetBuilder
    {
        public const string KitPath = ArtImportRules.EnvironmentRoot + "kit_shared.fbx";
        public const string SetPath = "Assets/_Project/Resources/" + RoomSet.ResourcePath + ".asset";
        public const string PlaceTextureRoot = ArtImportRules.EnvironmentTextureRoot + "Places/";
        public const string PlaceMaterialRoot = ArtImportRules.MaterialRoot + "Environment/Places/";
        public const string KenneyRoot = "ArtSource/environment/kenney/";
        public const string WallSegmentMesh = "SM_Wall_Seg";
        public const string WallCornerMesh = "SM_Wall_Corner";
        public const string FloorMesh = "SM_Floor";

        /// <summary>One slot of a place: a Kenney tile (path under <see cref="KenneyRoot"/>) and a multiply tint.</summary>
        public readonly struct Slot
        {
            public readonly string Tile;
            public readonly Color Tint;
            public Slot(string tile, Color tint) { Tile = tile; Tint = tint; }
            public Slot(string tile) : this(tile, Color.white) { }
        }

        public readonly struct Recipe
        {
            public readonly string Place;
            public readonly Slot Side, Cap, Floor;
            public Recipe(string place, Slot side, Slot cap, Slot floor) { Place = place; Side = side; Cap = cap; Floor = floor; }
        }

        private const string Liminal = "retro-textures-liminal/textures/";
        private const string Urban = "retro-urban-kit/models/Textures/";

        /// <summary>The places dressed so far (step 6 adds the rest). Tints keep surfaces muted (palette rule 1).</summary>
        public static readonly Recipe[] Recipes =
        {
            new Recipe(RoomPalette.For(MapCardKind.Vanguard).Place,
                side: new Slot(Liminal + "wall_concrete_dirt.png"),
                cap: new Slot(Urban + "concrete.png", new Color(0.30f, 0.31f, 0.30f)),
                floor: new Slot(Urban + "tiles.png", new Color(0.62f, 0.85f, 0.72f))),
        };

        [MenuItem("DeckArpg/Art/Build Room Set")]
        public static void BuildMenu()
        {
            var set = Build();
            Debug.Log(set != null ? $"Room set: {set.Places.Count} place(s) -> {SetPath}" : "Room set not built (see errors).");
        }

        /// <summary>Creates or refreshes the set asset. Returns null if the kit is missing or incomplete.</summary>
        public static RoomSet Build()
        {
            var kit = AssetDatabase.LoadAssetAtPath<GameObject>(KitPath);
            if (kit == null)
            {
                Debug.LogError($"Missing {KitPath}: export ArtSource/environment/kit_shared.blend first.");
                return null;
            }
            var seg = PieceFrom(kit, WallSegmentMesh);
            var corner = PieceFrom(kit, WallCornerMesh);
            var floor = PieceFrom(kit, FloorMesh);
            if (seg == null || corner == null || floor == null) return null;

            var set = AssetDatabase.LoadAssetAtPath<RoomSet>(SetPath);
            if (set == null)
            {
                StarterContentBuilder.EnsureFolder(SetPath.Substring(0, SetPath.LastIndexOf('/')));
                set = ScriptableObject.CreateInstance<RoomSet>();
                AssetDatabase.CreateAsset(set, SetPath);
            }
            set.WallSegment = seg;
            set.WallCorner = corner;
            set.Floor = floor;
            set.Places.Clear();
            foreach (var recipe in Recipes)
            {
                set.Places.Add(new RoomPlaceLook
                {
                    place = recipe.Place,
                    side = PlaceMaterial(recipe.Place, "Side", recipe.Side, MaterialNamed(seg, RoomSet.SideMaterial)),
                    cap = PlaceMaterial(recipe.Place, "Cap", recipe.Cap, MaterialNamed(seg, RoomSet.CapMaterial)),
                    floor = PlaceMaterial(recipe.Place, "Floor", recipe.Floor, MaterialNamed(floor, RoomSet.FloorMaterial)),
                });
            }
            EditorUtility.SetDirty(set);
            AssetDatabase.SaveAssets();
            return set;
        }

        private static RoomKitPiece PieceFrom(GameObject kit, string meshName)
        {
            var filter = kit.GetComponentsInChildren<MeshFilter>(true).FirstOrDefault(f => f.sharedMesh != null && f.sharedMesh.name == meshName);
            var renderer = filter != null ? filter.GetComponent<MeshRenderer>() : null;
            if (renderer == null)
            {
                Debug.LogError($"{KitPath} has no mesh {meshName}.");
                return null;
            }
            return new RoomKitPiece { mesh = filter.sharedMesh, materials = renderer.sharedMaterials };
        }

        private static Material MaterialNamed(RoomKitPiece piece, string name) => piece.materials.FirstOrDefault(m => m != null && m.name == name);

        /// <summary>A DS Lit material for one place slot: a copy of the kit material with the place's tile and tint.</summary>
        private static Material PlaceMaterial(string place, string slot, Slot recipe, Material kitMaterial)
        {
            if (kitMaterial == null) return null;
            string file = FileSafe(place) + "_" + slot;
            var texture = CopyTile(recipe.Tile, file + ".png");
            if (texture == null) return null;

            StarterContentBuilder.EnsureFolder(PlaceMaterialRoot.TrimEnd('/'));
            string path = PlaceMaterialRoot + file + ".mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(kitMaterial) { name = file };
                AssetDatabase.CreateAsset(mat, path);
            }
            else
            {
                mat.shader = kitMaterial.shader;
                mat.CopyPropertiesFromMaterial(kitMaterial);
            }
            mat.SetTexture("_BaseMap", texture);
            mat.SetColor("_BaseColor", recipe.Tint);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Texture2D CopyTile(string tile, string fileName)
        {
            string source = Path.Combine(Directory.GetCurrentDirectory(), KenneyRoot + tile);
            if (!File.Exists(source))
            {
                Debug.LogError($"Missing tile {KenneyRoot + tile}.");
                return null;
            }
            StarterContentBuilder.EnsureFolder(PlaceTextureRoot.TrimEnd('/'));
            string dest = PlaceTextureRoot + fileName;
            File.Copy(source, dest, true);
            AssetDatabase.ImportAsset(dest, ImportAssetOptions.ForceUpdate);
            return AssetDatabase.LoadAssetAtPath<Texture2D>(dest);
        }

        /// <summary>"Rush Hour Platform" -> "rush_hour_platform"; "Lost &amp; Found" -> "lost_found".</summary>
        public static string FileSafe(string place) =>
            string.Join("_", new string(place.ToLowerInvariant().Select(ch => char.IsLetterOrDigit(ch) ? ch : ' ').ToArray())
                .Split(new[] { ' ' }, System.StringSplitOptions.RemoveEmptyEntries));
    }
}
