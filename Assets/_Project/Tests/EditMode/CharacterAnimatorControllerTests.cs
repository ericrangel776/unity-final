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
    /// The generated humanoid controller (docs/specs/m5.3-pipeline-pilot.md) matches the animation contract. Reads the
    /// committed asset; regenerate it with DeckArpg/Art/Build Character Animators.
    /// </summary>
    public class CharacterAnimatorControllerTests
    {
        private AnimatorController controller;
        private AnimatorStateMachine sm;

        [SetUp]
        public void SetUp()
        {
            controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(CharacterAnimatorBuilder.ControllerPath);
            Assert.IsNotNull(controller, "Humanoid.controller missing: run DeckArpg/Art/Build Character Animators.");
            sm = controller.layers[0].stateMachine;
        }

        private AnimatorState State(string name) => sm.states.Select(s => s.state).Single(s => s.name == name);

        private IEnumerable<AnimatorStateTransition> AllTransitions() =>
            sm.anyStateTransitions.Concat(sm.states.SelectMany(s => s.state.transitions));

        [Test]
        public void Parameters_MatchTheContract()
        {
            var expected = new Dictionary<string, AnimatorControllerParameterType>
            {
                [P.Speed] = AnimatorControllerParameterType.Float,
                [P.WindUp] = AnimatorControllerParameterType.Trigger,
                [P.WindingUp] = AnimatorControllerParameterType.Bool,
                [P.WindUpTime] = AnimatorControllerParameterType.Float,
                [P.Swing] = AnimatorControllerParameterType.Trigger,
                [P.Attack] = AnimatorControllerParameterType.Trigger,
                [P.Shape] = AnimatorControllerParameterType.Int,
                [P.Hit] = AnimatorControllerParameterType.Trigger,
                [P.Stun] = AnimatorControllerParameterType.Bool,
                [P.Death] = AnimatorControllerParameterType.Trigger,
                [P.Dead] = AnimatorControllerParameterType.Bool,
                [P.BossState] = AnimatorControllerParameterType.Int,
            };
            var actual = controller.parameters.ToDictionary(p => p.name, p => p.type);
            CollectionAssert.AreEquivalent(expected, actual);
        }

        [Test]
        public void EveryState_PlaysItsOwnPlaceholder()
        {
            Assert.AreEqual(CharacterAnimatorBuilder.States.Count, sm.states.Length);
            foreach (var name in CharacterAnimatorBuilder.States)
            {
                var placeholder = AssetDatabase.LoadAssetAtPath<AnimationClip>(CharacterAnimatorBuilder.PlaceholderPath(name));
                Assert.IsNotNull(placeholder, name);
                Assert.AreSame(placeholder, State(name).motion, name);
            }
            Assert.AreEqual(sm.states.Length, sm.states.Select(s => s.state.motion).Distinct().Count(),
                "an override controller maps clips one to one, so no two states may share one");
        }

        [Test]
        public void OnlyIdleAndWalk_Loop()
        {
            foreach (var name in CharacterAnimatorBuilder.States)
            {
                var clip = (AnimationClip)State(name).motion;
                bool loops = AnimationUtility.GetAnimationClipSettings(clip).loopTime;
                Assert.AreEqual(name == P.IdleState || name == P.WalkState, loops, name);
            }
        }

        [Test]
        public void Placeholders_HaveALength_SoExitTimesWork()
        {
            foreach (var name in CharacterAnimatorBuilder.States)
                Assert.AreEqual(CharacterAnimatorBuilder.PlaceholderSeconds, State(name).motion.averageDuration, 1e-4f, name);
        }

        [Test]
        public void DefaultState_IsIdle()
        {
            Assert.AreEqual(P.IdleState, sm.defaultState.name);
        }

        [Test]
        public void WindUp_FollowsTheTelegraphProgress()
        {
            var windUp = State(P.WindUpState);
            Assert.IsTrue(windUp.timeParameterActive);
            Assert.AreEqual(P.WindUpTime, windUp.timeParameter);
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
        public void Death_HasPriority_AndNothingElseStartsWhileDead()
        {
            var any = sm.anyStateTransitions;
            Assert.AreEqual(P.DeathState, any[0].destinationState.name, "first Any State transition wins ties");
            foreach (var t in any.Skip(1))
                Assert.IsTrue(t.conditions.Any(c => c.parameter == P.Dead && c.mode == AnimatorConditionMode.IfNot),
                    $"-> {t.destinationState.name} must not fire while dead");
            Assert.AreEqual(0, State(P.DeathState).transitions.Length, "death has no way out; revive rebinds");
        }

        [Test]
        public void EachCardShape_HasItsAttackState()
        {
            foreach (CardShape shape in System.Enum.GetValues(typeof(CardShape)))
            {
                var t = sm.anyStateTransitions.Single(x => x.destinationState.name == P.AttackState(shape));
                Assert.IsTrue(t.conditions.Any(c => c.parameter == P.Attack && c.mode == AnimatorConditionMode.If));
                Assert.IsTrue(t.conditions.Any(c =>
                    c.parameter == P.Shape && c.mode == AnimatorConditionMode.Equals && (int)c.threshold == (int)shape));
            }
        }

        [Test]
        public void ClipFor_UsesTheCharactersOwnClip()
        {
            var clips = new[] { P.HitState, P.StunState, P.SwingState };
            Assert.AreEqual(P.StunState, CharacterAnimatorBuilder.ClipFor(P.StunState, clips));
        }

        [Test]
        public void ClipFor_StunFallsBackToHit_AttacksToSwing()
        {
            var clips = new[] { P.IdleState, P.HitState, P.SwingState };
            Assert.AreEqual(P.HitState, CharacterAnimatorBuilder.ClipFor(P.StunState, clips));
            Assert.AreEqual(P.SwingState, CharacterAnimatorBuilder.ClipFor(P.AttackState(CardShape.Throw), clips));
        }

        [Test]
        public void ClipFor_NothingToUse_IsNull()
        {
            Assert.IsNull(CharacterAnimatorBuilder.ClipFor(P.WalkState, new[] { P.IdleState }));
            Assert.IsNull(CharacterAnimatorBuilder.ClipFor(P.StunState, new string[0]));
        }
    }
}
