using System.Collections.Generic;
using System.Linq;
using DeckArpg.Core;
using DeckArpg.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using P = DeckArpg.Gameplay.CharacterAnimatorParams;

namespace DeckArpg.Tests.EditMode
{
    /// <summary>
    /// The generated player controller (docs/specs/m5.4b-nico.md): the player's states and parameters, the Any State
    /// priority, and the upper-body layer for Heal and Reload. Reads the committed asset; regenerate it with
    /// DeckArpg/Art/Build Player Animator.
    /// </summary>
    public class PlayerAnimatorControllerTests
    {
        private AnimatorController controller;
        private AnimatorStateMachine sm;
        private AnimatorStateMachine upper;

        [SetUp]
        public void SetUp()
        {
            controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(CharacterAnimatorBuilder.PlayerControllerPath);
            Assert.IsNotNull(controller, "Player.controller missing: run DeckArpg/Art/Build Player Animator.");
            Assert.AreEqual(2, controller.layers.Length, "a base layer and the upper-body layer");
            sm = controller.layers[0].stateMachine;
            upper = controller.layers[P.UpperBodyLayer].stateMachine;
        }

        private IEnumerable<AnimatorState> AllStates() =>
            sm.states.Concat(upper.states).Select(s => s.state);

        private AnimatorState State(string name) => AllStates().Single(s => s.name == name);

        private IEnumerable<AnimatorStateTransition> AllTransitions() =>
            sm.anyStateTransitions.Concat(AllStates().SelectMany(s => s.transitions));

        private static bool Has(AnimatorTransitionBase t, string parameter, AnimatorConditionMode mode) =>
            t.conditions.Any(c => c.parameter == parameter && c.mode == mode);

        private static AnimatorStateTransition To(AnimatorState from, string to) =>
            from.transitions.Single(t => t.destinationState.name == to);

        [Test]
        public void Parameters_AreThePlayersOwn()
        {
            var expected = new Dictionary<string, AnimatorControllerParameterType>
            {
                [P.Speed] = AnimatorControllerParameterType.Float,
                [P.Attack] = AnimatorControllerParameterType.Trigger,
                [P.Shape] = AnimatorControllerParameterType.Int,
                [P.Sleight] = AnimatorControllerParameterType.Trigger,
                [P.Hit] = AnimatorControllerParameterType.Trigger,
                [P.Stun] = AnimatorControllerParameterType.Bool,
                [P.Death] = AnimatorControllerParameterType.Trigger,
                [P.Dead] = AnimatorControllerParameterType.Bool,
                [P.Dashing] = AnimatorControllerParameterType.Bool,
                [P.Healing] = AnimatorControllerParameterType.Bool,
                [P.Reloading] = AnimatorControllerParameterType.Bool,
                [P.Victory] = AnimatorControllerParameterType.Bool,
            };
            var actual = controller.parameters.ToDictionary(p => p.name, p => p.type);
            CollectionAssert.AreEquivalent(expected, actual);
        }

        [Test]
        public void States_AreTheFifteenClips()
        {
            var expected = new List<string> { "Idle", "Run", "Dash", "Hit", "Stun", "Death", "Victory", "Heal", "Reload" };
            foreach (CardShape shape in System.Enum.GetValues(typeof(CardShape)))
            {
                expected.Add("Attack_" + shape);
                expected.Add("Sleight_" + shape);
            }
            Assert.AreEqual(15, expected.Count);
            CollectionAssert.AreEquivalent(expected, CharacterAnimatorBuilder.PlayerStates);
            CollectionAssert.AreEquivalent(expected, AllStates().Select(s => s.name));
        }

        [Test]
        public void HealAndReload_AreOnTheUpperLayer_EverythingElseOnTheBase()
        {
            CollectionAssert.AreEquivalent(new[] { P.HealState, P.ReloadState }, upper.states.Select(s => s.state.name));
            Assert.AreEqual(13, sm.states.Length);
        }

        [Test]
        public void EveryState_PlaysItsOwnPlaceholder()
        {
            foreach (var name in CharacterAnimatorBuilder.PlayerStates)
            {
                var placeholder =
                    AssetDatabase.LoadAssetAtPath<AnimationClip>(CharacterAnimatorBuilder.PlayerPlaceholderPath(name));
                Assert.IsNotNull(placeholder, $"{name} has no placeholder");
                Assert.AreSame(placeholder, State(name).motion, name);
                Assert.AreEqual(CharacterAnimatorBuilder.PlaceholderSeconds, placeholder.averageDuration, 1e-4f, name);
            }
            Assert.AreEqual(15, AllStates().Select(s => s.motion).Distinct().Count(),
                "an override controller maps clips one to one, so no two states may share one");
        }

        [Test]
        public void PlayerPlaceholders_AreNotTheEnemies()
        {
            foreach (var name in CharacterAnimatorBuilder.PlayerStates)
                Assert.AreNotEqual(CharacterAnimatorBuilder.PlaceholderPath(name),
                    CharacterAnimatorBuilder.PlayerPlaceholderPath(name), name);
        }

        [Test]
        public void IdleRunStunAndReload_Loop()
        {
            var looping = new[] { P.IdleState, P.RunState, P.StunState, P.ReloadState };
            foreach (var name in CharacterAnimatorBuilder.PlayerStates)
            {
                bool loops = AnimationUtility.GetAnimationClipSettings((AnimationClip)State(name).motion).loopTime;
                Assert.AreEqual(looping.Contains(name), loops, name);
            }
        }

        [Test]
        public void DefaultStates_AreIdleAndReload()
        {
            Assert.AreEqual(P.IdleState, sm.defaultState.name);
            Assert.AreEqual(P.ReloadState, upper.defaultState.name);
        }

        [Test]
        public void EveryTransition_IsInstant()
        {
            foreach (var t in AllTransitions())
            {
                Assert.AreEqual(0f, t.duration, $"-> {t.destinationState.name}");
                Assert.IsTrue(t.hasFixedDuration, $"-> {t.destinationState.name}");
            }
        }

        [Test]
        public void AnyState_Priority_DeathVictoryHitDashSleightAttack()
        {
            var order = sm.anyStateTransitions.Select(t => t.destinationState.name).ToList();
            var expected = new List<string> { P.DeathState, P.VictoryState, P.HitState, P.DashState };
            foreach (CardShape shape in System.Enum.GetValues(typeof(CardShape))) expected.Add(P.SleightState(shape));
            foreach (CardShape shape in System.Enum.GetValues(typeof(CardShape))) expected.Add(P.AttackState(shape));
            CollectionAssert.AreEqual(expected, order);
        }

        [Test]
        public void NothingStartsWhileDead_AndDeathAndVictoryHaveNoWayOut()
        {
            var any = sm.anyStateTransitions;
            Assert.IsTrue(Has(any[0], P.Death, AnimatorConditionMode.If));
            foreach (var t in any.Skip(1))
                Assert.IsTrue(Has(t, P.Dead, AnimatorConditionMode.IfNot), $"-> {t.destinationState.name} must not fire while dead");
            Assert.AreEqual(0, State(P.DeathState).transitions.Length, "death holds; revive rebinds");
            Assert.AreEqual(0, State(P.VictoryState).transitions.Length, "victory holds until the run resets");
        }

        [Test]
        public void VictoryAndDash_FollowTheirBools_AndDontRestartThemselves()
        {
            var victory = sm.anyStateTransitions.Single(t => t.destinationState.name == P.VictoryState);
            Assert.IsTrue(Has(victory, P.Victory, AnimatorConditionMode.If));
            Assert.IsFalse(victory.canTransitionToSelf);
            var dash = sm.anyStateTransitions.Single(t => t.destinationState.name == P.DashState);
            Assert.IsTrue(Has(dash, P.Dashing, AnimatorConditionMode.If));
            Assert.IsFalse(dash.canTransitionToSelf);
            Assert.IsTrue(Has(To(State(P.DashState), P.IdleState), P.Dashing, AnimatorConditionMode.IfNot));
        }

        [Test]
        public void EachShape_HasAnAttackAndASleight_ThatRestartOnARepeat()
        {
            foreach (CardShape shape in System.Enum.GetValues(typeof(CardShape)))
            {
                foreach (var (state, trigger) in new[] { (P.AttackState(shape), P.Attack), (P.SleightState(shape), P.Sleight) })
                {
                    var t = sm.anyStateTransitions.Single(x => x.destinationState.name == state);
                    Assert.IsTrue(Has(t, trigger, AnimatorConditionMode.If), state);
                    Assert.IsTrue(t.conditions.Any(c =>
                        c.parameter == P.Shape && c.mode == AnimatorConditionMode.Equals && (int)c.threshold == (int)shape), state);
                    Assert.IsTrue(t.canTransitionToSelf, $"{state} restarts on a repeat");
                    var back = To(State(state), P.IdleState);
                    Assert.IsTrue(back.hasExitTime, $"{state} returns to Idle when its clip ends");
                }
            }
        }

        [Test]
        public void IdleAndRun_FollowSpeed_AndBothCanBeStunned()
        {
            var idle = State(P.IdleState);
            var run = State(P.RunState);
            Assert.IsTrue(Has(To(idle, P.RunState), P.Speed, AnimatorConditionMode.Greater));
            Assert.IsTrue(Has(To(run, P.IdleState), P.Speed, AnimatorConditionMode.Less));
            Assert.IsTrue(Has(To(idle, P.StunState), P.Stun, AnimatorConditionMode.If), "a Lightning jolt has no Hit trigger");
            Assert.IsTrue(Has(To(run, P.StunState), P.Stun, AnimatorConditionMode.If));
            Assert.IsTrue(Has(To(State(P.StunState), P.IdleState), P.Stun, AnimatorConditionMode.IfNot));
            Assert.IsTrue(Has(To(State(P.HitState), P.StunState), P.Stun, AnimatorConditionMode.If));
            Assert.IsTrue(Has(To(State(P.HitState), P.IdleState), P.Stun, AnimatorConditionMode.IfNot));
        }

        [Test]
        public void UpperLayer_OverridesAtWeightZero_AndHealsWhileHealing()
        {
            var layer = controller.layers[P.UpperBodyLayer];
            Assert.AreEqual(CharacterAnimatorBuilder.UpperBodyLayerName, layer.name);
            Assert.AreEqual(AnimatorLayerBlendingMode.Override, layer.blendingMode);
            Assert.AreEqual(0f, layer.defaultWeight, "the bridge drives the weight");
            var toHeal = To(State(P.ReloadState), P.HealState);
            Assert.IsTrue(Has(toHeal, P.Healing, AnimatorConditionMode.If));
            var toReload = To(State(P.HealState), P.ReloadState);
            Assert.IsTrue(Has(toReload, P.Healing, AnimatorConditionMode.IfNot));
            Assert.IsFalse(toReload.hasExitTime, "a heal ends the moment the channel does");
        }

        [Test]
        public void UpperLayerMask_IsTheCommittedMask_OrNoneYet()
        {
            var mask = AssetDatabase.LoadAssetAtPath<AvatarMask>(CharacterAnimatorBuilder.UpperBodyMaskPath);
            Assert.AreSame(mask, controller.layers[P.UpperBodyLayer].avatarMask);
        }

        // ---- the humanoid controller stays as it was ----

        [Test]
        public void HumanoidController_KeepsItsStates()
        {
            CollectionAssert.AreEqual(
                new[] { "Idle", "Walk", "WindUp", "Swing", "Hit", "Stun", "Death", "Attack_Strike", "Attack_Throw", "Attack_Arcana" },
                CharacterAnimatorBuilder.States);
            var humanoid = AssetDatabase.LoadAssetAtPath<AnimatorController>(CharacterAnimatorBuilder.ControllerPath);
            Assert.AreEqual(1, humanoid.layers.Length);
            CollectionAssert.AreEquivalent(CharacterAnimatorBuilder.States,
                humanoid.layers[0].stateMachine.states.Select(s => s.state.name));
        }

        [Test]
        public void EnemyCharacters_UseTheHumanoid_NicoThePlayer_AndBelfryItsOwn()
        {
            foreach (var character in CharacterAnimatorBuilder.Characters)
                Assert.AreSame(
                    character.Name == "Nico" ? CharacterAnimatorBuilder.Player
                    : character.Name == "Belfry" ? CharacterAnimatorBuilder.Belfry
                    : CharacterAnimatorBuilder.Humanoid,
                    character.Controller, character.Name);
            Assert.AreEqual("nico.fbx", CharacterAnimatorBuilder.Characters.Single(c => c.Name == "Nico").Fbx);
            Assert.AreEqual("belfry.fbx", CharacterAnimatorBuilder.Characters.Single(c => c.Name == "Belfry").Fbx);
        }

        // ---- clip fallbacks ----

        [Test]
        public void ClipFor_VictoryFallsBackToIdle_DashToRun()
        {
            var clips = new[] { P.IdleState, P.RunState };
            Assert.AreEqual(P.IdleState, CharacterAnimatorBuilder.ClipFor(P.VictoryState, clips));
            Assert.AreEqual(P.RunState, CharacterAnimatorBuilder.ClipFor(P.DashState, clips));
        }

        [Test]
        public void ClipFor_ASleightFallsBackToItsShapesAttack()
        {
            var clips = new[] { P.AttackState(CardShape.Strike), P.AttackState(CardShape.Throw) };
            Assert.AreEqual(P.AttackState(CardShape.Throw), CharacterAnimatorBuilder.ClipFor(P.SleightState(CardShape.Throw), clips));
            Assert.IsNull(CharacterAnimatorBuilder.ClipFor(P.SleightState(CardShape.Arcana), clips));
        }

        [Test]
        public void ClipFor_TheirOwnClipWins()
        {
            var clips = new[] { P.IdleState, P.VictoryState, P.SleightState(CardShape.Strike), P.AttackState(CardShape.Strike) };
            Assert.AreEqual(P.VictoryState, CharacterAnimatorBuilder.ClipFor(P.VictoryState, clips));
            Assert.AreEqual(P.SleightState(CardShape.Strike), CharacterAnimatorBuilder.ClipFor(P.SleightState(CardShape.Strike), clips));
        }

        // ---- the upper-body mask ----

        [Test]
        public void FillMask_EnablesTheSpineAndBelowIt_Only()
        {
            var root = new GameObject("NicoStandIn");
            var mask = new AvatarMask();
            try
            {
                Transform Bone(string name, Transform parent)
                {
                    var t = new GameObject(name).transform;
                    t.SetParent(parent, false);
                    return t;
                }
                var armature = Bone("Armature", root.transform);
                var rootBone = Bone("root", armature);
                var hips = Bone("hips", rootBone);
                var spine = Bone("spine", hips);
                var chest = Bone("chest", spine);
                Bone("hand.R", Bone("forearm.R", Bone("upper_arm.R", chest)));
                Bone("head", Bone("neck", chest));
                Bone("foot.L", Bone("shin.L", Bone("thigh.L", hips)));
                Bone("Body", root.transform);

                CharacterAnimatorBuilder.FillMask(mask, root.transform, spine);

                var on = new HashSet<string>();
                var off = new HashSet<string>();
                for (int i = 0; i < mask.transformCount; i++)
                    (mask.GetTransformActive(i) ? on : off).Add(mask.GetTransformPath(i));
                CollectionAssert.AreEquivalent(new[]
                {
                    "Armature/root/hips/spine", "Armature/root/hips/spine/chest",
                    "Armature/root/hips/spine/chest/upper_arm.R", "Armature/root/hips/spine/chest/upper_arm.R/forearm.R",
                    "Armature/root/hips/spine/chest/upper_arm.R/forearm.R/hand.R",
                    "Armature/root/hips/spine/chest/neck", "Armature/root/hips/spine/chest/neck/head",
                }, on);
                CollectionAssert.IsSupersetOf(off, new[]
                {
                    "", "Armature", "Armature/root", "Armature/root/hips", "Armature/root/hips/thigh.L",
                    "Armature/root/hips/thigh.L/shin.L/foot.L", "Body",
                });
            }
            finally
            {
                Object.DestroyImmediate(root);
                Object.DestroyImmediate(mask);
            }
        }

        [Test]
        public void CommittedMask_FromNicosModel_EnablesTheSpineAndBelowIt_Only()
        {
            var mask = AssetDatabase.LoadAssetAtPath<AvatarMask>(CharacterAnimatorBuilder.UpperBodyMaskPath);
            Assert.IsNotNull(mask, "run DeckArpg/Art/Build Character Models (it fills the mask from nico.fbx)");
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(
                CharacterAnimatorBuilder.Characters.Single(c => c.Name == "Nico").FbxPath);
            Assert.IsNotNull(model, "nico.fbx missing");
            Assert.AreEqual(model.GetComponentsInChildren<Transform>(true).Length, mask.transformCount,
                "one entry per transform of the model");

            var on = new List<string>();
            for (int i = 0; i < mask.transformCount; i++)
            {
                string path = mask.GetTransformPath(i);
                bool underSpine = path.Split('/').Contains(CharacterAnimatorBuilder.UpperBodyRootBone);
                Assert.AreEqual(underSpine, mask.GetTransformActive(i), path);
                if (underSpine) on.Add(path.Substring(path.LastIndexOf('/') + 1));
            }
            CollectionAssert.AreEquivalent(new[]
            {
                "spine", "chest", "neck", "head",
                "upper_arm.L", "forearm.L", "hand.L", "upper_arm.R", "forearm.R", "hand.R",
            }, on, "the upper body: the spine and its children, never the hips or legs");
        }

        [Test]
        public void BuildUpperBodyMask_WithNoModelOrNoSpine_IsNull()
        {
            Assert.IsNull(CharacterAnimatorBuilder.BuildUpperBodyMask(null));
            var plain = new GameObject("NoSpine");
            try
            {
                Assert.IsNull(CharacterAnimatorBuilder.BuildUpperBodyMask(plain));
            }
            finally
            {
                Object.DestroyImmediate(plain);
            }
        }
    }
}
