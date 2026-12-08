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
    /// The Ghosting's lagging echo (docs/specs/m5.4a-misprints.md): a pale copy at the scene root that plays the pose
    /// <see cref="GhostEcho.Delay"/> late, <see cref="GhostEcho.TrailDistance"/> behind, untouched by flashes, frozen with
    /// the world, hidden on death and destroyed with the enemy. Uses a stand-in model, so no art is needed.
    /// </summary>
    public class GhostEchoTests
    {
        private const string BoneName = "spine";
        private readonly List<Object> spawned = new List<Object>();
        private Material echoMaterial;

        [SetUp]
        public void SetUp()
        {
            Time.timeScale = 1f;
            echoMaterial = new Material(DsShaders.Unlit) { name = "TestEcho" };
            DsShaders.ConfigureTransparent(echoMaterial);
            spawned.Add(echoMaterial);
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var o in spawned) if (o != null) Object.Destroy(o);
            spawned.Clear();
            Time.timeScale = 1f;
        }

        private sealed class Ghost
        {
            public GameObject Root;
            public CombatantStatus Status;
            public GameObject Model;
            public GhostEcho Echo;
            public Transform Bone;
        }

        /// <summary>An enemy root wearing a stand-in Ghosting: Animator, collider and a bone, like the real prefab.</summary>
        private Ghost Make(string name = "Ghost")
        {
            var template = new GameObject("GhostStandIn");
            spawned.Add(template);
            template.AddComponent<Animator>();
            var armature = new GameObject("Armature").transform;
            armature.SetParent(template.transform, false);
            var bone = new GameObject(BoneName).transform;
            bone.SetParent(armature, false);
            bone.localPosition = Vector3.up;
            var mesh = FxShapes.CreateVisual(PrimitiveType.Capsule, "Mesh", bone, Color.white);
            mesh.AddComponent<CapsuleCollider>();
            template.AddComponent<GhostEcho>().EchoMaterial = echoMaterial;
            template.SetActive(false);

            var root = new GameObject(name);
            spawned.Add(root);
            root.AddComponent<CharacterController>();
            var status = root.AddComponent<CombatantStatus>();
            status.Team = Team.Enemy;
            status.SetMaxHp(5);
            root.AddComponent<HitFlash>();
            root.AddComponent<DeathPop>();
            var slot = root.AddComponent<CharacterModelSlot>();
            var model = slot.Equip(template);
            return new Ghost
            {
                Root = root, Status = status, Model = model, Echo = model.GetComponent<GhostEcho>(),
                Bone = FindIn(model.transform, BoneName),
            };
        }

        private static Transform FindIn(Transform root, string name)
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true)) if (t.name == name) return t;
            return null;
        }

        private static AttackPayload Lethal() =>
            new AttackPayload(1, Team.Player, 9, false, false, 0, CardShape.Strike, Element.Physical);

        private static IEnumerator ScaledSeconds(float seconds)
        {
            float end = Time.time + seconds;
            float timeout = Time.realtimeSinceStartup + seconds + 2f;
            while (Time.time < end && Time.realtimeSinceStartup < timeout) yield return null;
        }

        [UnityTest]
        public IEnumerator Echo_ExistsAfterOneFrame_AtTheSceneRoot_WithNoAnimatorOrCollider()
        {
            var g = Make();
            yield return null;

            var echo = g.Echo.Echo;
            Assert.IsNotNull(echo);
            Assert.IsNull(echo.transform.parent, "at the scene root");
            Assert.AreEqual("Ghost Echo", echo.name);
            Assert.IsTrue(echo.activeInHierarchy);
            Assert.IsEmpty(echo.GetComponentsInChildren<Animator>(true));
            Assert.IsEmpty(echo.GetComponentsInChildren<Collider>(true));
            Assert.IsEmpty(echo.GetComponentsInChildren<GhostEcho>(true));
            Assert.IsNotEmpty(echo.GetComponentsInChildren<Renderer>(true));
        }

        [UnityTest]
        public IEnumerator Echo_RenderersUseTheEchoMaterial()
        {
            var g = Make();
            yield return null;

            foreach (var r in g.Echo.Echo.GetComponentsInChildren<Renderer>(true))
                foreach (var m in r.sharedMaterials) Assert.AreSame(echoMaterial, m, r.name);
        }

        [UnityTest]
        public IEnumerator Flash_DoesNotReachTheEcho()
        {
            var g = Make();
            yield return null;

            g.Root.GetComponent<BodyTint>().Set(BodyTint.Layer.Flash, Color.cyan);
            yield return null;
            yield return null;

            var block = new MaterialPropertyBlock();
            foreach (var r in g.Echo.Echo.GetComponentsInChildren<Renderer>(true))
            {
                r.GetPropertyBlock(block);
                Assert.IsTrue(block.isEmpty, $"{r.name} keeps its pale look");
            }
            g.Model.GetComponentInChildren<Renderer>().GetPropertyBlock(block);
            Assert.IsFalse(block.isEmpty, "the body itself is flashed");
        }

        [UnityTest]
        public IEnumerator BonePose_ReachesTheEcho_OnlyAfterTheDelay()
        {
            var g = Make();
            yield return ScaledSeconds(0.3f); // a full buffer of the rest pose
            var echoBone = FindIn(g.Echo.Echo.transform, BoneName);
            var rest = echoBone.localRotation;
            var posed = Quaternion.Euler(0f, 0f, 60f);

            g.Bone.localRotation = posed;
            float posedAt = Time.time;
            yield return null;
            Assert.AreEqual(0f, Quaternion.Angle(rest, echoBone.localRotation), 0.01f, "not yet");

            float timeout = Time.realtimeSinceStartup + 2f;
            while (Quaternion.Angle(posed, echoBone.localRotation) > 0.01f && Time.realtimeSinceStartup < timeout)
                yield return null;
            Assert.AreEqual(0f, Quaternion.Angle(posed, echoBone.localRotation), 0.01f, "arrives");
            Assert.GreaterOrEqual(Time.time - posedAt, GhostEcho.Delay - 1e-4f, "no earlier than the delay");
        }

        [UnityTest]
        public IEnumerator Echo_Idle_SitsTrailDistanceBehind()
        {
            var g = Make();
            g.Root.transform.SetPositionAndRotation(new Vector3(2f, 0f, -1f), Quaternion.Euler(0f, 40f, 0f));
            yield return ScaledSeconds(0.3f);

            var model = g.Model.transform;
            var expected = model.position - model.forward * GhostEcho.TrailDistance;
            Assert.Less(Vector3.Distance(expected, g.Echo.Echo.transform.position), 1e-4f);
            Assert.AreEqual(0f, Quaternion.Angle(model.rotation, g.Echo.Echo.transform.rotation), 0.01f);
        }

        [UnityTest]
        public IEnumerator Echo_IsFrozen_WhileTimeScaleIsZero()
        {
            var g = Make();
            yield return ScaledSeconds(0.3f);
            var echoBone = FindIn(g.Echo.Echo.transform, BoneName);
            var position = g.Echo.Echo.transform.position;
            var rotation = echoBone.localRotation;

            Time.timeScale = 0f;
            g.Root.transform.position += Vector3.right * 2f;
            g.Bone.localRotation = Quaternion.Euler(45f, 0f, 0f);
            float end = Time.realtimeSinceStartup + 0.3f;
            while (Time.realtimeSinceStartup < end) yield return null;

            Assert.Less(Vector3.Distance(position, g.Echo.Echo.transform.position), 1e-5f, "no move");
            Assert.AreEqual(0f, Quaternion.Angle(rotation, echoBone.localRotation), 0.01f, "no pose");
        }

        [UnityTest]
        public IEnumerator Echo_HidesOnDeath_AndReturnsOnRevive()
        {
            var g = Make();
            yield return null;

            g.Status.TakeHit(Lethal());
            Assert.IsFalse(g.Echo.Echo.activeSelf, "hidden the same frame");
            yield return null;
            Assert.IsFalse(g.Echo.Echo.activeSelf);

            g.Status.Revive();
            Assert.IsTrue(g.Echo.Echo.activeSelf);
        }

        [UnityTest]
        public IEnumerator Echo_IsDestroyedWithTheEnemy()
        {
            var g = Make();
            yield return null;
            var echo = g.Echo.Echo;

            Object.Destroy(g.Root);
            yield return null;
            yield return null;

            Assert.IsTrue(echo == null, "no orphan echo");
        }

        [UnityTest]
        public IEnumerator EachGhosting_HasExactlyOneEcho()
        {
            Make("GhostA");
            Make("GhostB");
            for (int i = 0; i < 5; i++) yield return null;

            Assert.AreEqual(2, Object.FindObjectsByType<GhostEcho>(FindObjectsSortMode.None).Length, "only the models");
            foreach (var name in new[] { "GhostA Echo", "GhostB Echo" })
            {
                int n = 0;
                foreach (var go in Object.FindObjectsByType<Transform>(FindObjectsSortMode.None))
                    if (go.name == name) n++;
                Assert.AreEqual(1, n, name);
            }
        }
    }
}
