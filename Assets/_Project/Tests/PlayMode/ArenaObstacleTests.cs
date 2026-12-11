using System.Collections;
using System.Collections.Generic;
using DeckArpg.Core;
using DeckArpg.Gameplay;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace DeckArpg.Tests.PlayMode
{
    /// <summary>
    /// Arena obstacles are tangible (docs/specs/m5.5-environment.md, "Obstacles"): solid, cover against travelling shots
    /// (not against swings), and enemies walk round them to reach the player.
    /// </summary>
    public class ArenaObstacleCoverTests
    {
        // Far from other fixtures' leftovers.
        private static readonly Vector3 Origin = new Vector3(-300f, 0f, 0f);
        private readonly List<Object> spawned = new List<Object>();

        [SetUp]
        public void SetUp() => Time.timeScale = 1f;

        [TearDown]
        public void TearDown()
        {
            foreach (var o in spawned) if (o != null) Object.Destroy(o);
            spawned.Clear();
        }

        private CombatActionController MakeAttacker()
        {
            var go = new GameObject("Attacker");
            spawned.Add(go);
            go.transform.position = Origin;
            go.AddComponent<CombatantStatus>().Team = Team.Player;
            return go.AddComponent<CombatActionController>();
        }

        private ArenaObstacle MakeObstacle(Vector3 position, Vector3 size)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            spawned.Add(go);
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.name = ArenaObstacle.NamePrefix + "TestBox";
            go.transform.position = position;
            go.transform.localScale = size;
            return ArenaObstacle.MakeSolid(go);
        }

        private CombatantStatus MakeTarget(Vector3 position)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            spawned.Add(go);
            go.transform.position = position;
            var status = go.AddComponent<CombatantStatus>();
            status.Team = Team.Enemy;
            return status;
        }

        private static IEnumerator Physics(int steps)
        {
            for (int i = 0; i < steps; i++) yield return new WaitForFixedUpdate();
        }

        [Test]
        public void MakeSolid_FitsABoxToTheMesh_AndMarksIt()
        {
            var obstacle = MakeObstacle(Origin, new Vector3(2f, 1f, 3f));
            Assert.IsNotNull(obstacle);
            Assert.IsFalse(obstacle.Box.isTrigger, "solid, not a trigger");
            Assert.AreEqual(new Vector3(2f, 1f, 3f), obstacle.Box.bounds.size);
            Assert.IsTrue(ArenaObstacle.Is(obstacle.Box));
            Assert.IsNull(ArenaObstacle.MakeSolid(new GameObject("NoMesh")), "no mesh, no obstacle");
        }

        [UnityTest]
        public IEnumerator ATravellingShot_StopsOnAnObstacle_AndTheTargetBehindItIsSafe()
        {
            var c = MakeAttacker();
            MakeObstacle(Origin + new Vector3(0f, 1f, 2.5f), new Vector3(3f, 2f, 0.5f));
            var target = MakeTarget(Origin + new Vector3(0f, 1f, 6f));
            int hp = target.Hp;
            // Fire Arcana flies as a fireball (ElementDeliveryTests).
            var shot = c.Spawn(new AttackPayload(c.Status.OwnerId, Team.Player, 5, false, false, 1, CardShape.Arcana, Element.Fire),
                Vector3.forward);
            Assert.AreEqual(Delivery.Projectile, shot.Payload.Delivery, "Setup: a travelling shot");
            yield return Physics(90);
            Assert.IsTrue(shot == null || !shot.IsLive, "the shot stopped on the obstacle");
            Assert.AreEqual(hp, target.Hp, "the obstacle was cover");
        }

        [UnityTest]
        public IEnumerator WithoutTheObstacle_TheSameShotHits()
        {
            var c = MakeAttacker();
            var target = MakeTarget(Origin + new Vector3(0f, 1f, 6f));
            int hp = target.Hp;
            c.Spawn(new AttackPayload(c.Status.OwnerId, Team.Player, 5, false, false, 1, CardShape.Arcana, Element.Fire),
                Vector3.forward);
            yield return Physics(90);
            Assert.Less(target.Hp, hp, "control: the shot reaches an open target");
        }
    }

    /// <summary>Enemies steer round obstacles; the built places keep spawns, the door and the player start clear.</summary>
    public class ArenaObstacleRunTests : RunSceneTest
    {
        private RoomAtmosphere atmosphere;
        private readonly List<Object> spawned = new List<Object>();

        protected override void OnRunLoaded() => atmosphere = director.GetComponent<RoomAtmosphere>();

        [TearDown]
        public void Cleanup()
        {
            RoomSet.Override = null;
            RoomSet.ForceNone = false;
            TrainingDummyEnemy.DebugFreezeAI = false;
            foreach (var o in spawned) if (o != null) Object.Destroy(o);
            spawned.Clear();
        }

        [UnityTest]
        public IEnumerator AnEnemyBehindAnObstacle_WalksRoundIt_ToReachThePlayer()
        {
            RoomSet.ForceNone = true; // only the test's box
            director.RestartRun(5);
            director.DebugEnterRoom(new MapCard(MapCardKind.Vanguard, 3));
            yield return null;
            // Keep the room open (a cleared room refuses debug spawns) but take its own enemies out of the way.
            foreach (var other in director.Enemies) other.gameObject.SetActive(false);
            var player = director.Player;
            player.GetComponent<CombatantStatus>().GodMode = true;
            player.GetComponent<PlayerCombatInput>().enabled = false;
            RunTestHelpers.Place(player, new Vector3(-8f, 0f, -6f));

            // A wall of a box squarely between them: walking straight would stall against its face.
            var box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            spawned.Add(box);
            Object.DestroyImmediate(box.GetComponent<Collider>());
            box.transform.position = new Vector3(-8f, 1f, -2f);
            box.transform.localScale = new Vector3(3f, 2f, 1f);
            ArenaObstacle.MakeSolid(box);
            Physics.SyncTransforms();

            var enemy = director.DebugSpawnEnemy(EnemyVariant.Brute, new Vector3(-8f, 0f, 1.5f));
            Assert.IsNotNull(enemy, "Setup: a lone enemy");
            float start = Time.realtimeSinceStartup;
            float closest = float.MaxValue;
            while (Time.realtimeSinceStartup - start < 8f)
            {
                var d = enemy.transform.position - player.transform.position;
                d.y = 0f;
                closest = Mathf.Min(closest, d.magnitude);
                if (closest < 2.2f) break;
                yield return null;
            }
            Assert.Less(closest, 2.2f, "the enemy came round the obstacle to the player");
        }

        private static readonly MapCardKind[] Fights =
        {
            MapCardKind.Vanguard, MapCardKind.Hexfire, MapCardKind.KindledGround, MapCardKind.BountyWind,
            MapCardKind.EliteTrial, MapCardKind.Boss
        };

        [Test]
        public void InEveryBuiltPlace_EnemiesSpawn_AndThePlayerStarts_ClearOfObstacles()
        {
            var set = Resources.Load<RoomSet>(RoomSet.ResourcePath);
            Assert.IsNotNull(set, "Resources/RoomSet.asset is committed");
            RoomSet.Override = set;
            foreach (var kind in Fights)
            {
                director.RestartRun(5);
                var card = kind == MapCardKind.EliteTrial ? new MapCard(kind, 4, EliteTrial.Hexer)
                    : kind == MapCardKind.Boss ? new MapCard(kind, RunState.BossIntensity)
                    : kind == MapCardKind.KindledGround ? new MapCard(kind, 3, buffElement: Element.Fire)
                    : new MapCard(kind, 3);
                director.DebugEnterRoom(card);
                var obstacles = atmosphere.Dressing.Obstacles;
                Assert.IsNotEmpty(obstacles, $"{kind}: the place has obstacles");
                var bodies = new List<Collider> { director.Player.GetComponent<CharacterController>() };
                foreach (var e in director.Enemies) bodies.Add(e.GetComponent<CharacterController>());
                foreach (var o in obstacles)
                {
                    var b = o.Box.bounds;
                    foreach (var body in bodies)
                        Assert.IsFalse(b.Intersects(body.bounds), $"{kind}: {body.name} starts inside {o.name}");
                    var door = director.Door.transform.position;
                    Assert.IsFalse(b.Contains(new Vector3(door.x, b.center.y, door.z)), $"{kind}: {o.name} covers the door");
                }
            }
        }

        [Test]
        public void EveryBuiltPlace_HasSolidObstacles_OutsideTheCentralLane_InsideTheArena()
        {
            var set = Resources.Load<RoomSet>(RoomSet.ResourcePath);
            RoomSet.Override = set;
            director.RestartRun(5);
            const float lane = 4.5f, eps = 0.03f;
            float inner = RoomDressing.InnerFace;
            int places = 0;
            foreach (var look in set.Places)
            {
                atmosphere.Dressing.Apply(look.place);
                foreach (var o in atmosphere.Dressing.Obstacles)
                {
                    var b = o.Box.bounds;
                    Assert.IsFalse(o.Box.isTrigger, $"{look.place} {o.name}: solid");
                    Assert.IsTrue(b.min.x >= lane - eps || b.max.x <= -lane + eps,
                        $"{look.place} {o.name} x {b.min.x:F2}..{b.max.x:F2} blocks the central lane");
                    Assert.IsTrue(b.min.x >= -inner - eps && b.max.x <= inner + eps && b.min.z >= -inner - eps && b.max.z <= inner + eps,
                        $"{look.place} {o.name} leaves the arena");
                    Assert.LessOrEqual(b.max.y, 2.2f + eps, $"{look.place} {o.name}: low enough for the camera");
                }
                if (atmosphere.Dressing.Obstacles.Count > 0) places++;
            }
            Assert.AreEqual(set.Places.Count, places, "every place has obstacles");
        }
    }
}
