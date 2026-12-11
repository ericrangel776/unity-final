using System.Collections;
using System.Collections.Generic;
using System.Linq;
using DeckArpg.Core;
using DeckArpg.Gameplay;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace DeckArpg.Tests.PlayMode
{
    /// <summary>
    /// M5.5 (docs/specs/m5.5-environment.md): room dressing is look only. With a <see cref="RoomSet"/> on or off, every
    /// room has the same colliders, door and camera; the dressing carries no colliders, stays out of the play area,
    /// swaps per place, and falls back to the greybox without a set.
    /// </summary>
    public class EnvironmentLayoutTests : RunSceneTest
    {
        private RoomAtmosphere atmosphere;
        private readonly List<Object> created = new List<Object>();

        protected override void OnRunLoaded()
        {
            atmosphere = director.GetComponent<RoomAtmosphere>();
            Assert.IsNotNull(atmosphere, "M3_Run's RunDirector has a RoomAtmosphere");
        }

        [TearDown]
        public void ResetSet()
        {
            RoomSet.Override = null;
            RoomSet.ForceNone = false;
            foreach (var o in created) if (o != null) Object.Destroy(o);
            created.Clear();
        }

        // ---- A small set built in code: the kit's shapes and slot names, without the art asset ----

        private Material Mat(string name)
        {
            var m = new Material(Shader.Find("DeckArpg/DS Lit")) { name = name };
            created.Add(m);
            return m;
        }

        /// <summary>A box from <paramref name="min"/> to <paramref name="max"/>: sub-mesh 0 the sides, 1 the top.</summary>
        private Mesh Box(Vector3 min, Vector3 max)
        {
            var v = new List<Vector3>();
            var sides = new List<int>();
            var top = new List<int>();
            void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, List<int> into)
            {
                int i = v.Count;
                v.AddRange(new[] { a, b, c, d });
                into.AddRange(new[] { i, i + 1, i + 2, i, i + 2, i + 3 });
            }
            float x0 = min.x, y0 = min.y, z0 = min.z, x1 = max.x, y1 = max.y, z1 = max.z;
            Quad(new Vector3(x0, y1, z0), new Vector3(x0, y1, z1), new Vector3(x1, y1, z1), new Vector3(x1, y1, z0), top);
            Quad(new Vector3(x0, y0, z1), new Vector3(x0, y1, z1), new Vector3(x0, y1, z0), new Vector3(x0, y0, z0), sides);
            Quad(new Vector3(x1, y0, z0), new Vector3(x1, y1, z0), new Vector3(x1, y1, z1), new Vector3(x1, y0, z1), sides);
            Quad(new Vector3(x0, y0, z0), new Vector3(x0, y1, z0), new Vector3(x1, y1, z0), new Vector3(x1, y0, z0), sides);
            Quad(new Vector3(x1, y0, z1), new Vector3(x1, y1, z1), new Vector3(x0, y1, z1), new Vector3(x0, y0, z1), sides);
            var mesh = new Mesh { name = "TestBox" };
            mesh.SetVertices(v);
            mesh.subMeshCount = 2;
            mesh.SetTriangles(sides, 0);
            mesh.SetTriangles(top, 1);
            mesh.RecalculateBounds();
            created.Add(mesh);
            return mesh;
        }

        private RoomSet MakeSet(out RoomPlaceLook platform)
        {
            var side = Mat(RoomSet.SideMaterial);
            var cap = Mat(RoomSet.CapMaterial);
            var floorMat = Mat(RoomSet.FloorMaterial);
            var set = ScriptableObject.CreateInstance<RoomSet>();
            created.Add(set);
            // Deliberately off-centre: the dressing must place pieces from their bounds, whatever the export did.
            set.WallSegment = new RoomKitPiece { mesh = Box(new Vector3(-1f, 0f, -2f), new Vector3(1f, 2f, 0f)), materials = new[] { side, cap } };
            set.WallCorner = new RoomKitPiece { mesh = Box(new Vector3(-1.5f, 0f, 0f), new Vector3(0f, 2f, 1.5f)), materials = new[] { side, cap } };
            var floorMesh = Box(new Vector3(-12f, -0.01f, -12f), new Vector3(12f, 0f, 12f));
            set.Floor = new RoomKitPiece { mesh = floorMesh, materials = new[] { floorMat, floorMat } };
            platform = new RoomPlaceLook
            {
                place = RoomPalette.For(MapCardKind.Vanguard).Place,
                side = Mat("platform_side"),
                cap = Mat("platform_cap"),
                floor = Mat("platform_floor"),
                props = new GameObject("TestProps"),
            };
            created.Add(platform.props);
            platform.props.SetActive(false); // a prefab stand-in: only its instance shows
            var lamp = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.DestroyImmediate(lamp.GetComponent<Collider>());
            lamp.GetComponent<Renderer>().sharedMaterial = Mat("platform_lamp");
            lamp.transform.SetParent(platform.props.transform, false);
            lamp.transform.localPosition = new Vector3(0f, 1f, 13f);
            set.Places.Add(platform);
            return set;
        }

        // ---- Snapshots ----

        private static string Path(Transform t) => t.parent == null ? t.name : Path(t.parent) + "/" + t.name;

        /// <summary>
        /// Every enabled static collider in the scene (moving bodies, the player's and enemies' capsules, settle by
        /// frame timing), the door and the camera's angle and lens, as text so a diff reads well. The camera follows
        /// the player, so its position is the player's, not the layout's.
        /// </summary>
        private List<string> Layout()
        {
            var lines = Object.FindObjectsByType<Collider>(FindObjectsSortMode.None)
                .Where(c => c.enabled && c.gameObject.activeInHierarchy && !(c is CharacterController) && c.attachedRigidbody == null)
                .Select(c => $"{Path(c.transform)} {c.GetType().Name} {c.bounds.center:F3} {c.bounds.size:F3} " +
                             $"layer {c.gameObject.layer} trigger {c.isTrigger}")
                .OrderBy(s => s)
                .ToList();
            lines.Add($"door {director.Door.transform.position:F3}");
            var cam = Camera.main.transform;
            lines.Add($"camera {cam.rotation.eulerAngles:F3} fov {Camera.main.fieldOfView:F2} ortho {Camera.main.orthographic}");
            return lines;
        }

        private static MapCard Card(MapCardKind kind)
        {
            switch (kind)
            {
                case MapCardKind.EliteTrial: return new MapCard(kind, 4, EliteTrial.Hexer);
                case MapCardKind.Boss: return new MapCard(kind, RunState.BossIntensity);
                case MapCardKind.KindledGround: return new MapCard(kind, 3, buffElement: Element.Fire);
                default: return new MapCard(kind, 3);
            }
        }

        private void EnterFresh(MapCardKind kind)
        {
            director.RestartRun(5);
            director.DebugEnterRoom(Card(kind));
        }

        // ---- Tests ----

        [UnityTest]
        public IEnumerator Dressing_ChangesNoCollider_Vanguard() => Dressing_ChangesNoCollider_DoorOrCamera(MapCardKind.Vanguard);
        [UnityTest]
        public IEnumerator Dressing_ChangesNoCollider_Hexfire() => Dressing_ChangesNoCollider_DoorOrCamera(MapCardKind.Hexfire);
        [UnityTest]
        public IEnumerator Dressing_ChangesNoCollider_Shop() => Dressing_ChangesNoCollider_DoorOrCamera(MapCardKind.Shop);
        [UnityTest]
        public IEnumerator Dressing_ChangesNoCollider_Boss() => Dressing_ChangesNoCollider_DoorOrCamera(MapCardKind.Boss);

        private IEnumerator Dressing_ChangesNoCollider_DoorOrCamera(MapCardKind kind)
        {
            RoomSet.ForceNone = true;
            EnterFresh(kind);
            yield return null; // the last room's objects are destroyed at the frame's end
            var greybox = Layout();

            RoomSet.ForceNone = false;
            RoomSet.Override = MakeSet(out _);
            EnterFresh(kind);
            yield return null;
            Assert.IsNotNull(atmosphere.Dressing.Root, "Setup: the room is dressed");
            CollectionAssert.AreEqual(greybox, Layout());
        }

        [Test]
        public void Dressing_HasNoColliders_AndOnlyDsShaders()
        {
            RoomSet.Override = MakeSet(out _);
            EnterFresh(MapCardKind.Vanguard);
            var root = atmosphere.Dressing.Root;
            Assert.IsEmpty(root.GetComponentsInChildren<Collider>(true), "look only: no colliders");
            Assert.IsEmpty(root.GetComponentsInChildren<Rigidbody>(true));
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            foreach (var m in r.sharedMaterials)
            {
                Assert.IsNotNull(m, r.name);
                StringAssert.StartsWith("DeckArpg/DS", m.shader.name, $"{r.name}: DS shaders only (the magenta lesson)");
                Assert.IsTrue(m.HasProperty("_BaseColor"), $"{r.name}: BodyTint/HitFlash drive _BaseColor");
            }
        }

        [Test]
        public void Walls_SitOnTheColliderFaces_OutsideThePlayArea()
        {
            RoomSet.Override = MakeSet(out _);
            EnterFresh(MapCardKind.Vanguard);
            AssertOutsidePlayArea(atmosphere.Dressing.Root);
        }

        /// <summary>The committed set (DeckArpg/Art/Build Room Set) with the real kit meshes, whatever axes they exported with.</summary>
        [Test]
        public void TheBuiltSet_StaysOutsideThePlayArea()
        {
            var set = Resources.Load<RoomSet>(RoomSet.ResourcePath);
            Assert.IsNotNull(set, "Resources/RoomSet.asset is committed (DeckArpg/Art/Build Room Set)");
            Assert.IsTrue(set.IsValid, "every kit piece has a mesh and one material per sub-mesh");
            RoomSet.Override = set;
            EnterFresh(MapCardKind.Vanguard);
            AssertOutsidePlayArea(atmosphere.Dressing.Root);
        }

        /// <summary>
        /// Every place's committed props: only <c>OB_</c> pieces are solid (one box each, an <see cref="ArenaObstacle"/>);
        /// every other piece is decor that stands on the 2 m wall top outside the play area, lies flat on the floor (a rug)
        /// or sits on an obstacle (books on a desk).
        /// </summary>
        [Test]
        public void TheBuiltSetsProps_AreSolidObstacles_OrDecorOutOfTheWay()
        {
            var set = Resources.Load<RoomSet>(RoomSet.ResourcePath);
            Assert.IsNotNull(set, "Resources/RoomSet.asset is committed");
            RoomSet.Override = set;
            director.RestartRun(5);
            const float eps = 0.03f;
            float inner = RoomDressing.InnerFace;
            int checkedPlaces = 0;
            foreach (var look in set.Places)
            {
                if (look.props == null) continue;
                atmosphere.Dressing.Apply(look.place);
                var props = atmosphere.Dressing.Props;
                Assert.IsNotNull(props, look.place);
                foreach (var c in props.GetComponentsInChildren<Collider>(true))
                {
                    Assert.IsTrue(c.name.StartsWith(ArenaObstacle.NamePrefix), $"{look.place} {c.name}: only obstacles are solid");
                    Assert.IsInstanceOf<BoxCollider>(c, $"{look.place} {c.name}");
                    Assert.IsTrue(ArenaObstacle.Is(c), $"{look.place} {c.name}: marked as an obstacle");
                }
                var obstacleBounds = atmosphere.Dressing.Obstacles.Select(o => o.Box.bounds).ToList();
                var renderers = props.GetComponentsInChildren<Renderer>();
                Assert.IsNotEmpty(renderers, look.place);
                foreach (var r in renderers.Where(r => !r.name.StartsWith(ArenaObstacle.NamePrefix)))
                {
                    var b = r.bounds;
                    bool onLedge = b.min.y >= 2f - eps &&
                        (b.min.x >= inner - eps || b.max.x <= -inner + eps || b.min.z >= inner - eps || b.max.z <= -inner + eps);
                    bool flat = b.size.y <= 0.05f;
                    bool onObstacle = obstacleBounds.Any(o => b.min.x >= o.min.x - eps && b.max.x <= o.max.x + eps &&
                                                              b.min.z >= o.min.z - eps && b.max.z <= o.max.z + eps);
                    Assert.IsTrue(onLedge || flat || onObstacle,
                        $"{look.place} {r.name} {b.min:F2}..{b.max:F2} is decor in the play area");
                }
                checkedPlaces++;
            }
            Assert.Greater(checkedPlaces, 0, "at least one place has props");
        }

        private static void AssertOutsidePlayArea(GameObject root)
        {
            const float eps = 0.01f;
            float inner = RoomDressing.InnerFace;
            var pieces = root.GetComponentsInChildren<MeshRenderer>()
                .Where(r => r.transform.parent == root.transform && (r.name.StartsWith("Wall_") || r.name.StartsWith("Corner_"))).ToList();
            Assert.AreEqual(RoomDressing.SegmentsPerSide * 4 + 4, pieces.Count, "48 wall segments and 4 corners");
            foreach (var r in pieces)
            {
                var b = r.bounds;
                bool clear = b.min.x >= inner - eps || b.max.x <= -inner + eps || b.min.z >= inner - eps || b.max.z <= -inner + eps;
                Assert.IsTrue(clear, $"{r.name} {b.min:F2}..{b.max:F2} reaches into the play area (|x|,|z| < {inner})");
                Assert.AreEqual(0f, b.min.y, eps, $"{r.name} stands on the floor");
                Assert.AreEqual(2f, b.max.y, eps, $"{r.name} is as tall as the 2 m walls");
            }
            // Each wall run's inner face lies exactly on the collider's inner face. Wall_<side>_<i>: sides 0 and 2 face
            // along Z (north, south), 1 and 3 along X (east, west). Segments are square, so the name says which.
            foreach (var r in pieces.Where(p => p.name.StartsWith("Wall_")))
            {
                var b = r.bounds;
                int side = int.Parse(r.name.Split('_')[1]);
                float innerEdge = side % 2 == 0
                    ? Mathf.Min(Mathf.Abs(b.min.z), Mathf.Abs(b.max.z))
                    : Mathf.Min(Mathf.Abs(b.min.x), Mathf.Abs(b.max.x));
                Assert.AreEqual(inner, innerEdge, eps, $"{r.name}: inner face on the collider's");
            }
        }

        [Test]
        public void RunStart_DressesTheLobby_AndHidesOnlyTheGreyboxRenderers()
        {
            RoomSet.Override = MakeSet(out _);
            director.RestartRun(5);
            Assert.AreEqual(RoomPalette.RunStart.Place, atmosphere.Dressing.CurrentPlace);
            var floor = GameObject.Find(RoomDressing.GreyboxFloorName);
            var walls = GameObject.Find(RoomDressing.GreyboxWallsName);
            Assert.IsNotNull(floor, "Setup: greybox floor");
            Assert.IsNotNull(walls, "Setup: greybox walls");
            foreach (var r in walls.GetComponentsInChildren<Renderer>(true).Append(floor.GetComponent<Renderer>()))
                Assert.IsFalse(r.enabled, $"{r.name}: hidden under the dressing");
            foreach (var c in walls.GetComponentsInChildren<Collider>(true).Append(floor.GetComponent<Collider>()))
                Assert.IsTrue(c.enabled, $"{c.name}: its collider still works");
        }

        [Test]
        public void ARoomChange_SwapsThePlaceLook_AndKeepsOneDressing()
        {
            RoomSet.Override = MakeSet(out var platform);
            director.RestartRun(5);
            var wall = atmosphere.Dressing.Root.transform.Find("Wall_0_0").GetComponent<MeshRenderer>();
            CollectionAssert.AreEqual(new[] { RoomSet.SideMaterial, RoomSet.CapMaterial }, wall.sharedMaterials.Select(m => m.name),
                "the Lobby has no look yet: the kit's own materials");
            Assert.IsNull(atmosphere.Dressing.Props, "no props without a look");

            director.DebugEnterRoom(Card(MapCardKind.Vanguard));
            CollectionAssert.AreEqual(new[] { platform.side, platform.cap }, wall.sharedMaterials, "the platform's side and cap");
            var floor = atmosphere.Dressing.Root.transform.Find(RoomDressing.FloorPieceName).GetComponent<MeshRenderer>();
            Assert.AreSame(platform.floor, floor.sharedMaterials[0]);
            Assert.IsNotNull(atmosphere.Dressing.Props, "the platform's props");
            Assert.IsTrue(atmosphere.Dressing.Props.activeInHierarchy);
            var firstProps = atmosphere.Dressing.Props;

            director.DebugEnterRoom(Card(MapCardKind.Hexfire));
            Assert.IsFalse(firstProps != null && firstProps.activeInHierarchy, "the old props are gone this frame");
            var roots = Object.FindObjectsByType<Transform>(FindObjectsSortMode.None)
                .Count(t => t.name == RoomDressing.RootName && t.gameObject.activeInHierarchy);
            Assert.AreEqual(1, roots, "one dressing, rebuilt never stacked");
        }

        [Test]
        public void WithoutASet_TheGreyboxStays()
        {
            RoomSet.ForceNone = true;
            director.RestartRun(5);
            director.DebugEnterRoom(Card(MapCardKind.Vanguard));
            Assert.IsNull(atmosphere.Dressing.Root);
            Assert.IsNull(atmosphere.Dressing.CurrentPlace);
            foreach (var r in GameObject.Find(RoomDressing.GreyboxWallsName).GetComponentsInChildren<Renderer>(true))
                Assert.IsTrue(r.enabled, r.name);
        }

        [Test]
        public void TurningTheSetOff_RestoresTheGreybox()
        {
            RoomSet.Override = MakeSet(out _);
            director.RestartRun(5);
            RoomSet.Override = null;
            RoomSet.ForceNone = true;
            director.DebugEnterRoom(Card(MapCardKind.Vanguard));
            Assert.IsNull(atmosphere.Dressing.Root);
            Assert.IsTrue(GameObject.Find(RoomDressing.GreyboxFloorName).GetComponent<Renderer>().enabled);
        }
    }
}
