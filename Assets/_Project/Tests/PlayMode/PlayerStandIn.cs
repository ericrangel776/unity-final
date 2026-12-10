#if UNITY_EDITOR
using System.Collections.Generic;
using DeckArpg.Core;
using DeckArpg.Gameplay;
using UnityEditor.Animations;
using UnityEngine;
using P = DeckArpg.Gameplay.CharacterAnimatorParams;

namespace DeckArpg.Tests.PlayMode
{
    /// <summary>
    /// A player rig wearing a stand-in model (docs/specs/m5.4b-nico.md), so the player's animation and facing are tested
    /// without art. The model's Animator runs an in-memory controller with the player's parameters and two layers, and
    /// no transitions: a trigger stays set until a test resets it, so tests can read exactly what the bridge wrote.
    /// The rig has no <see cref="PlayerCombatInput"/> (it would overwrite the move input from the real devices); tests
    /// drive the motor, the combat controller, the heal channel and the reload directly.
    /// </summary>
    public sealed class PlayerStandIn
    {
        public GameObject Root;
        public CombatantStatus Status;
        public PlayerMotor Motor;
        public CombatActionController Combat;
        public DeckRuntimeManager Deck;
        public HealChannel Heal;
        public CharacterModelSlot Slot;
        public GameObject Nose;
        public Animator Animator;
        public CharacterAnimatorBridge Bridge;
        public PlayerModelFacing Facing;
        private List<Object> spawned;

        public GameObject Model => Slot.Model;

        /// <summary>The player's parameters on a base layer and an override "UpperBody" layer at weight 0.</summary>
        public static AnimatorController Controller(List<Object> spawned)
        {
            var c = new AnimatorController { name = "PlayerStandIn" };
            spawned.Add(c);
            c.AddLayer("Base Layer");
            c.AddLayer("UpperBody");
            var layers = c.layers;
            layers[P.UpperBodyLayer].defaultWeight = 0f;
            layers[P.UpperBodyLayer].blendingMode = AnimatorLayerBlendingMode.Override;
            c.layers = layers;
            c.layers[0].stateMachine.AddState(P.IdleState);
            c.layers[P.UpperBodyLayer].stateMachine.AddState(P.ReloadState);

            c.AddParameter(P.Speed, AnimatorControllerParameterType.Float);
            c.AddParameter(P.Attack, AnimatorControllerParameterType.Trigger);
            c.AddParameter(P.Shape, AnimatorControllerParameterType.Int);
            c.AddParameter(P.Sleight, AnimatorControllerParameterType.Trigger);
            c.AddParameter(P.Hit, AnimatorControllerParameterType.Trigger);
            c.AddParameter(P.Stun, AnimatorControllerParameterType.Bool);
            c.AddParameter(P.Death, AnimatorControllerParameterType.Trigger);
            c.AddParameter(P.Dead, AnimatorControllerParameterType.Bool);
            c.AddParameter(P.Dashing, AnimatorControllerParameterType.Bool);
            c.AddParameter(P.Healing, AnimatorControllerParameterType.Bool);
            c.AddParameter(P.Reloading, AnimatorControllerParameterType.Bool);
            c.AddParameter(P.Victory, AnimatorControllerParameterType.Bool);
            return c;
        }

        /// <summary>An inactive model template: one named mesh and, unless <paramref name="animated"/> is false, an Animator.</summary>
        public static GameObject Template(List<Object> spawned, string meshName = "PlayerMesh", bool animated = true)
        {
            var template = new GameObject(meshName + "StandIn");
            spawned.Add(template);
            FxShapes.CreateVisual(PrimitiveType.Capsule, meshName, template.transform, Color.blue).transform.localPosition =
                Vector3.up;
            if (animated) template.AddComponent<Animator>().runtimeAnimatorController = Controller(spawned);
            template.SetActive(false);
            return template;
        }

        /// <summary>
        /// A player like the prefab at <paramref name="position"/>, aiming +Z, with a deck of seven Physical Strike 4s and
        /// one Mend (heal) card. Wears <paramref name="model"/> (null = greybox).
        /// </summary>
        public static PlayerStandIn Make(List<Object> spawned, GameObject model, Vector3 position, string name = "StandInPlayer")
        {
            var root = new GameObject(name);
            spawned.Add(root);
            root.transform.position = position;
            var cc = root.AddComponent<CharacterController>();
            cc.center = Vector3.up;
            cc.height = 2f;
            cc.radius = 0.45f;
            cc.minMoveDistance = 0f;
            var body = FxShapes.CreateVisual(PrimitiveType.Capsule, "Body", root.transform, Color.red);
            body.transform.localPosition = Vector3.up;
            var nose = FxShapes.CreateVisual(PrimitiveType.Cube, "Facing", root.transform, Color.yellow);
            nose.transform.localPosition = new Vector3(0f, 1.4f, 0.45f);
            nose.transform.localScale = new Vector3(0.3f, 0.2f, 0.3f);

            var rig = new PlayerStandIn { Root = root, Nose = nose, spawned = spawned };
            rig.Status = root.AddComponent<CombatantStatus>();
            rig.Status.Team = Team.Player;
            rig.Combat = root.AddComponent<CombatActionController>();
            rig.Deck = root.AddComponent<DeckRuntimeManager>();
            rig.Motor = root.AddComponent<PlayerMotor>();
            rig.Heal = root.AddComponent<HealChannel>();
            var cards = new List<CardData>();
            for (int i = 0; i < 7; i++)
            {
                var data = CardData.Create($"{name}_{i}", 4, CardShape.Strike, Element.Physical);
                cards.Add(data);
                spawned.Add(data);
            }
            var mend = CardData.Create($"{name}_mend", 3, heal: true);
            cards.Add(mend);
            spawned.Add(mend);
            rig.Deck.SetStartingDeck(cards, newSeed: 42);
            rig.Motor.SetAimDirection(Vector3.forward);

            rig.Slot = root.AddComponent<CharacterModelSlot>();
            rig.Slot.SetGreybox(body, nose);
            if (model != null) rig.Slot.Equip(model, Vector3.one);
            rig.Animator = rig.Model != null ? rig.Model.GetComponentInChildren<Animator>() : null;
            rig.Bridge = root.GetComponent<CharacterAnimatorBridge>();
            rig.Facing = root.GetComponent<PlayerModelFacing>();
            return rig;
        }

        /// <summary>A card play's payload (Physical Strike unless given), aimed along the root.</summary>
        public AttackPayload Card(Element element = Element.Physical, CardShape shape = CardShape.Strike, int value = 4) =>
            new AttackPayload(Status.OwnerId, Team.Player, value, false, false, Time.frameCount, shape, element);

        /// <summary>A three-hit Strike Sleight's payload, as <see cref="PlayerCombatInput"/> composes it.</summary>
        public AttackPayload StrikeSleight() =>
            new AttackPayload(Status.OwnerId, Team.Player, 12, false, true, Time.frameCount, CardShape.Strike,
                Element.Physical, hitCount: SleightRules.HitCount(Delivery.Strike), delivery: Delivery.Strike);

        /// <summary>Hurts the player and starts channelling a heal card (not from the hand: the channel only needs the card).</summary>
        public bool BeginHeal()
        {
            Status.SetHp(Status.MaxHp / 2);
            var mend = CardData.Create("standin_mend", 3, heal: true);
            spawned.Add(mend);
            return Heal.Begin(new RuntimeCardInstance(mend));
        }

        /// <summary>Plays the draw queue out so the deck can reload, then starts the Active Reload bar.</summary>
        public bool BeginReload()
        {
            while (Deck.Cycle.DrawCount > 0) Deck.Cycle.TryPlay(0, out _);
            return Deck.Reload.Begin();
        }

        public AttackPayload Lethal() =>
            new AttackPayload(99999, Team.Enemy, 999, false, true, Time.frameCount, CardShape.Strike, Element.Physical);
    }
}
#endif
