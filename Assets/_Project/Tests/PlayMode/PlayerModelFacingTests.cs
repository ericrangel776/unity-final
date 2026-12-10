#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using DeckArpg.Gameplay;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace DeckArpg.Tests.PlayMode
{
    /// <summary>
    /// The player's model turns to its movement while the root keeps the aim, and snaps back to the aim for any action
    /// (docs/specs/m5.4b-nico.md). Uses the stand-in player, so no art is needed. With no camera, a move input maps
    /// straight to world X/Z.
    /// </summary>
    public class PlayerModelFacingTests
    {
        private readonly List<Object> spawned = new List<Object>();

        [SetUp]
        public void SetUp()
        {
            Time.timeScale = 1f;
            var ground = FxShapes.CreateVisual(PrimitiveType.Cube, "Ground", null, Color.grey);
            ground.transform.localScale = new Vector3(60f, 0.2f, 60f);
            ground.transform.position = new Vector3(0f, -0.1f, 0f);
            ground.AddComponent<BoxCollider>();
            spawned.Add(ground);
        }

        [TearDown]
        public void TearDown()
        {
            Time.timeScale = 1f;
            foreach (var o in spawned) if (o != null) Object.Destroy(o);
            spawned.Clear();
        }

        /// <summary>Back and to the left of the +Z aim (135 degrees off it).</summary>
        private static readonly Vector2 AwayFromAim = new Vector2(-1f, -1f).normalized;
        private static readonly Vector3 AwayDirection = new Vector3(-1f, 0f, -1f).normalized;

        private PlayerStandIn Player()
        {
            var rig = PlayerStandIn.Make(spawned, PlayerStandIn.Template(spawned), Vector3.zero);
            Assert.IsNotNull(rig.Facing, "Equip adds the facing to a player");
            return rig;
        }

        private static float ModelAngleTo(PlayerStandIn rig, Vector3 direction)
        {
            var forward = rig.Model.transform.forward;
            forward.y = 0f;
            return Vector3.Angle(forward, direction);
        }

        private static void AssertRootOnAim(PlayerStandIn rig)
        {
            Assert.Less(Vector3.Angle(rig.Root.transform.forward, Vector3.forward), 0.01f, "the root keeps the aim");
        }

        private static void AssertModelOnAim(PlayerStandIn rig, string because)
        {
            Assert.Less(Quaternion.Angle(rig.Model.transform.localRotation, Quaternion.identity), 0.01f, because);
        }

        /// <summary>Moves away from the aim until the model has turned to the movement (or 0.2 s passed).</summary>
        private static IEnumerator TurnAway(PlayerStandIn rig)
        {
            rig.Motor.SetMoveInput(AwayFromAim);
            float end = Time.time + 0.2f;
            while (Time.time < end && ModelAngleTo(rig, AwayDirection) > 1f) yield return null;
            yield return null; // last frame's LateUpdate has run
        }

        [Test]
        public void Equip_OnAnEnemy_AddsNoFacing()
        {
            var enemy = new GameObject("FacingEnemy");
            spawned.Add(enemy);
            enemy.AddComponent<CharacterModelSlot>().Equip(PlayerStandIn.Template(spawned));

            Assert.IsNull(enemy.GetComponent<PlayerModelFacing>());
        }

        [UnityTest]
        public IEnumerator MovingAwayFromTheAim_TurnsTheModelWithin02s_AndTheRootKeepsTheAim()
        {
            var rig = Player();
            yield return null;
            AssertModelOnAim(rig, "standing still faces the aim");

            yield return TurnAway(rig);

            Assert.Less(ModelAngleTo(rig, AwayDirection), 1f, "the model faces the movement");
            AssertRootOnAim(rig);
            Assert.Less(Vector3.Angle(rig.Motor.AimDirection, Vector3.forward), 0.01f, "the aim is unchanged");
        }

        [UnityTest]
        public IEnumerator StoppingAgain_SnapsTheModelBackToTheAim()
        {
            var rig = Player();
            yield return null;
            yield return TurnAway(rig);

            rig.Motor.SetMoveInput(Vector2.zero);
            yield return null;
            yield return null;

            AssertModelOnAim(rig, "standing still faces the aim");
        }

        [UnityTest]
        public IEnumerator AnAttack_SnapsTheModelToTheAim_WhileStillMoving()
        {
            var rig = Player();
            yield return null;
            yield return TurnAway(rig);
            Assert.Greater(ModelAngleTo(rig, Vector3.forward), 90f, "Setup: the model faces away");

            rig.Combat.Spawn(rig.Card(), rig.Motor.AimDirection);
            yield return null;

            AssertModelOnAim(rig, "an attack faces the aim");
            AssertRootOnAim(rig);
        }

        [UnityTest]
        public IEnumerator ASleight_SnapsTheModelToTheAim()
        {
            var rig = Player();
            yield return null;
            yield return TurnAway(rig);

            rig.Combat.SpawnSleight(rig.StrikeSleight(), rig.Motor.AimDirection);
            yield return null;

            AssertModelOnAim(rig, "a Sleight faces the aim");
        }

        [UnityTest]
        public IEnumerator Healing_HoldsTheAim_WhileMoving()
        {
            var rig = Player();
            yield return null;
            yield return TurnAway(rig);

            Assert.IsTrue(rig.BeginHeal());
            for (int i = 0; i < 10; i++)
            {
                yield return null;
                if (!rig.Heal.IsChannelling) break;
                AssertModelOnAim(rig, "healing faces the aim");
            }
            Assert.Greater(rig.Bridge.LastSpeed, 1f, "Setup: still moving");
        }

        [UnityTest]
        public IEnumerator Reloading_HoldsTheAim_WhileMoving()
        {
            var rig = Player();
            yield return null;
            yield return TurnAway(rig);

            Assert.IsTrue(rig.BeginReload());
            for (int i = 0; i < 10; i++)
            {
                yield return null;
                AssertModelOnAim(rig, "reloading faces the aim");
            }
            Assert.Greater(rig.Bridge.LastSpeed, 1f, "Setup: still moving");
        }

        [UnityTest]
        public IEnumerator ADashDuringAReload_FacesTheDash_ThenTheAimAgain()
        {
            var rig = Player();
            yield return null;
            Assert.IsTrue(rig.BeginReload());
            rig.Motor.SetMoveInput(AwayFromAim);
            yield return null;
            yield return null;
            AssertModelOnAim(rig, "Setup: reloading faces the aim");

            Assert.IsTrue(rig.Motor.TryDash());
            float closest = 180f;
            float end = Time.realtimeSinceStartup + 2f;
            while (rig.Motor.IsDashing && Time.realtimeSinceStartup < end)
            {
                yield return null; // the previous frame's LateUpdate has run; the dash was still on then
                closest = Mathf.Min(closest, ModelAngleTo(rig, AwayDirection));
            }
            Assert.Less(closest, 60f, "the model turned toward the dash while it ran");

            yield return null;
            yield return null;
            AssertModelOnAim(rig, "the reload faces the aim again after the dash");
        }

        [UnityTest]
        public IEnumerator Paused_FreezesTheModel_EvenWhenTheRootTurns()
        {
            var rig = Player();
            yield return null;
            rig.Motor.SetMoveInput(AwayFromAim);
            yield return null;
            yield return null; // partway through the turn

            Time.timeScale = 0f;
            yield return null; // this frame's delta was taken before the freeze
            var frozen = rig.Model.transform.rotation;
            rig.Motor.SetAimDirection(Vector3.right); // the motor still turns the root while paused
            for (int i = 0; i < 5; i++) yield return null;

            Assert.Less(Vector3.Angle(rig.Root.transform.forward, Vector3.right), 0.01f, "Setup: the root turned");
            Assert.Less(Quaternion.Angle(frozen, rig.Model.transform.rotation), 0.01f, "the model's facing is frozen");
        }

        [UnityTest]
        public IEnumerator WithNoModel_DoesNothing_AndTheGreyboxNoseKeepsTheAim()
        {
            var rig = PlayerStandIn.Make(spawned, null, Vector3.zero);
            Assert.IsNull(rig.Facing, "no model, no facing");
            var facing = rig.Root.AddComponent<PlayerModelFacing>(); // even if one were there, it changes nothing
            var noseLocal = rig.Nose.transform.localRotation;

            rig.Motor.SetMoveInput(AwayFromAim);
            for (int i = 0; i < 10; i++) yield return null;

            Assert.IsTrue(facing.enabled);
            AssertRootOnAim(rig);
            Assert.AreEqual(noseLocal, rig.Nose.transform.localRotation);
            Assert.Less(Vector3.Angle(rig.Nose.transform.position - rig.Root.transform.position - Vector3.up * 1.4f,
                Vector3.forward), 0.5f, "the nose points along the aim");
            LogAssert.NoUnexpectedReceived();
        }
    }
}
#endif
