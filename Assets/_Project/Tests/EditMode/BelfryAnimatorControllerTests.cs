using System.Collections.Generic;
using System.Linq;
using DeckArpg.Editor;
using DeckArpg.Gameplay;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using P = DeckArpg.Gameplay.CharacterAnimatorParams;

namespace DeckArpg.Tests.EditMode
{
    /// <summary>
    /// Belfry's generated controller (docs/specs/m5.4c-belfry.md): its 11 states and parameters, the Any State priority,
    /// the boss states entered on BossState, and the cut-line clip fallbacks. Reads the committed asset; regenerate it
    /// with DeckArpg/Art/Build Belfry Animator.
    /// </summary>
    public class BelfryAnimatorControllerTests
    {
        private AnimatorController controller;
        private AnimatorStateMachine sm;

        [SetUp]
        public void SetUp()
        {
            controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(CharacterAnimatorBuilder.BelfryControllerPath);
            Assert.IsNotNull(controller, "Belfry.controller missing: run DeckArpg/Art/Build Belfry Animator.");
            Assert.AreEqual(1, controller.layers.Length);
            sm = controller.layers[0].stateMachine;
        }

        private AnimatorState State(string name) => sm.states.Select(s => s.state).Single(s => s.name == name);

        private IEnumerable<AnimatorStateTransition> AllTransitions() =>
            sm.anyStateTransitions.Concat(sm.states.SelectMany(s => s.state.transitions));

        private static bool Has(AnimatorTransitionBase t, string parameter, AnimatorConditionMode mode, float threshold = 0f) =>
            t.conditions.Any(c => c.parameter == parameter && c.mode == mode && Mathf.Approximately(c.threshold, threshold));

        private AnimatorStateTransition To(string from, string to) =>
            State(from).transitions.Single(t => t.destinationState.name == to);

        [Test]
        public void Parameters_AreBelfrysOwn()
        {
            var expected = new Dictionary<string, AnimatorControllerParameterType>
            {
                [P.Speed] = AnimatorControllerParameterType.Float,
                [P.WindUp] = AnimatorControllerParameterType.Trigger,
                [P.WindingUp] = AnimatorControllerParameterType.Bool,
                [P.WindUpTime] = AnimatorControllerParameterType.Float,
                [P.Heavy] = AnimatorControllerParameterType.Bool,
                [P.Swing] = AnimatorControllerParameterType.Trigger,
                [P.Sleight] = AnimatorControllerParameterType.Trigger,
                [P.Hit] = AnimatorControllerParameterType.Trigger,
                [P.Stun] = AnimatorControllerParameterType.Bool,
                [P.Death] = AnimatorControllerParameterType.Trigger,
                [P.Dead] = AnimatorControllerParameterType.Bool,
                [P.BossState] = AnimatorControllerParameterType.Int,
                [P.BossStateTime] = AnimatorControllerParameterType.Float,
            };
            var actual = controller.parameters.ToDictionary(p => p.name, p => p.type);
            CollectionAssert.AreEquivalent(expected, actual);
        }

        [Test]
        public void States_AreTheElevenClips_EachWithItsOwnPlaceholder()
        {
            var expected = new[]
            {
                "Idle", "Walk", "WindUp", "Chime", "Swing", "SleightWindup", "Sleight", "Hit", "Slump", "Rewind", "Death",
            };
            CollectionAssert.AreEquivalent(expected, CharacterAnimatorBuilder.BelfryStates);
            Assert.AreEqual(expected.Length, sm.states.Length);
            foreach (var name in expected)
            {
                var placeholder = AssetDatabase.LoadAssetAtPath<AnimationClip>(CharacterAnimatorBuilder.BelfryPlaceholderPath(name));
                Assert.IsNotNull(placeholder, name);
                Assert.AreSame(placeholder, State(name).motion, name);
                Assert.AreEqual(CharacterAnimatorBuilder.PlaceholderSeconds, placeholder.averageDuration, 1e-4f, name);
            }
            Assert.AreEqual(P.IdleState, sm.defaultState.name);
        }

        [Test]
        public void IdleWalkSlumpAndRewind_Loop()
        {
            var looping = new[] { P.IdleState, P.WalkState, P.SlumpState, P.RewindState };
            foreach (var name in CharacterAnimatorBuilder.BelfryStates)
            {
                bool loops = AnimationUtility.GetAnimationClipSettings((AnimationClip)State(name).motion).loopTime;
                Assert.AreEqual(looping.Contains(name), loops, name);
            }
        }

        [Test]
        public void WindUps_FollowTheirTimers()
        {
            Assert.AreEqual(P.WindUpTime, State(P.WindUpState).timeParameter);
            Assert.IsTrue(State(P.WindUpState).timeParameterActive);
            Assert.AreEqual(P.WindUpTime, State(P.ChimeState).timeParameter);
            Assert.IsTrue(State(P.ChimeState).timeParameterActive);
            Assert.AreEqual(P.BossStateTime, State(P.SleightWindupState).timeParameter);
            Assert.IsTrue(State(P.SleightWindupState).timeParameterActive);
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
        public void AnyState_Priority_DeathHitSleightSwingThenTheWindUps()
        {
            var order = sm.anyStateTransitions.Select(t => t.destinationState.name).ToArray();
            CollectionAssert.AreEqual(
                new[] { P.DeathState, P.HitState, P.BossSleightState, P.SwingState, P.ChimeState, P.WindUpState }, order);
            foreach (var t in sm.anyStateTransitions.Skip(1))
                Assert.IsTrue(Has(t, P.Dead, AnimatorConditionMode.IfNot), $"-> {t.destinationState.name} must not fire while dead");
            Assert.AreEqual(0, State(P.DeathState).transitions.Length, "death has no way out; revive rebinds");
        }

        [Test]
        public void HeavyWindUp_Chimes_AnyOtherWindsUp()
        {
            var chime = sm.anyStateTransitions.Single(t => t.destinationState.name == P.ChimeState);
            Assert.IsTrue(Has(chime, P.WindUp, AnimatorConditionMode.If));
            Assert.IsTrue(Has(chime, P.Heavy, AnimatorConditionMode.If));
            var windUp = sm.anyStateTransitions.Single(t => t.destinationState.name == P.WindUpState);
            Assert.IsTrue(Has(windUp, P.WindUp, AnimatorConditionMode.If));
            Assert.IsTrue(Has(windUp, P.Heavy, AnimatorConditionMode.IfNot));
        }

        [TestCase(BossState.SleightWindup, P.SleightWindupState)]
        [TestCase(BossState.ReloadWindow, P.RewindState)]
        [TestCase(BossState.Exhausted, P.SlumpState)]
        public void BossStates_AreEnteredFromIdleAndWalk_AndLeftWhenTheStateChanges(BossState boss, string state)
        {
            foreach (var from in new[] { P.IdleState, P.WalkState })
            {
                var enter = State(from).transitions.Where(t => t.destinationState.name == state);
                Assert.IsTrue(enter.Any(t => Has(t, P.BossState, AnimatorConditionMode.Equals, (int)boss)), $"{from} -> {state}");
            }
            Assert.IsTrue(Has(To(state, P.IdleState), P.BossState, AnimatorConditionMode.NotEqual, (int)boss));
        }

        [Test]
        public void Stun_Slumps_UntilItEnds()
        {
            foreach (var from in new[] { P.IdleState, P.WalkState })
                Assert.IsTrue(State(from).transitions.Any(t =>
                    t.destinationState.name == P.SlumpState && Has(t, P.Stun, AnimatorConditionMode.If)), from);
            Assert.IsTrue(Has(To(P.SlumpState, P.IdleState), P.Stun, AnimatorConditionMode.IfNot));
        }

        [Test]
        public void OneShots_ReturnToIdle_AtTheirEnd()
        {
            foreach (var name in new[] { P.SwingState, P.BossSleightState, P.HitState })
                Assert.IsTrue(To(name, P.IdleState).hasExitTime, name);
            foreach (var name in new[] { P.WindUpState, P.ChimeState })
                Assert.IsTrue(Has(To(name, P.IdleState), P.WindingUp, AnimatorConditionMode.IfNot), $"{name} drops when cancelled");
        }

        [Test]
        public void ClipFor_CutLineFallbacks()
        {
            var clips = new[] { P.IdleState, P.WindUpState, P.SwingState, P.HitState };
            Assert.AreEqual(P.WindUpState, CharacterAnimatorBuilder.ClipFor(P.ChimeState, clips));
            Assert.AreEqual(P.WindUpState, CharacterAnimatorBuilder.ClipFor(P.SleightWindupState, clips));
            Assert.AreEqual(P.SwingState, CharacterAnimatorBuilder.ClipFor(P.BossSleightState, clips));
            Assert.AreEqual(P.HitState, CharacterAnimatorBuilder.ClipFor(P.SlumpState, clips));
            Assert.AreEqual(P.IdleState, CharacterAnimatorBuilder.ClipFor(P.RewindState, clips));
        }

        [Test]
        public void ClipFor_BelfrysOwnClipWins()
        {
            var clips = new[] { P.ChimeState, P.WindUpState, P.SlumpState, P.HitState };
            Assert.AreEqual(P.ChimeState, CharacterAnimatorBuilder.ClipFor(P.ChimeState, clips));
            Assert.AreEqual(P.SlumpState, CharacterAnimatorBuilder.ClipFor(P.SlumpState, clips));
            Assert.IsNull(CharacterAnimatorBuilder.ClipFor(P.RewindState, new[] { P.HitState }));
        }
    }
}
