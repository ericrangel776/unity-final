using DeckArpg.Core;
using UnityEngine;

namespace DeckArpg.Gameplay
{
    /// <summary>
    /// The authored character models and Elite accessories the run puts on its enemies (docs/specs/m5.4a-misprints.md),
    /// the player's model (docs/specs/m5.4b-nico.md) and the boss's (docs/specs/m5.4c-belfry.md).
    /// An empty field means the greybox capsule, or no accessory. Filled by DeckArpg/Art/Build Character Models once a
    /// model's FBX is imported.
    /// </summary>
    [CreateAssetMenu(menuName = "DeckArpg/Character Model Set", fileName = "CharacterModels")]
    public sealed class CharacterModelSet : ScriptableObject
    {
        [Tooltip("The Blot (code: Brute), also worn by Elites. Empty = greybox.")]
        [SerializeField] private GameObject brute;
        [Tooltip("The Ghosting (code: Caster). Empty = greybox.")]
        [SerializeField] private GameObject caster;
        [Tooltip("The Bleed (code: Rusher). Empty = greybox.")]
        [SerializeField] private GameObject rusher;
        [Tooltip("Nico, the player. Empty = greybox.")]
        [SerializeField] private GameObject player;
        [Tooltip("Belfry, the boss (code: the boss room's Brute). Empty = greybox.")]
        [SerializeField] private GameObject boss;

        [Header("Elite accessories (authored in Blot model space)")]
        [Tooltip("Face Down (code: Veiled): card-back mask.")]
        [SerializeField] private GameObject faceDown;
        [Tooltip("Blank Hand (code: Counterpuncher): blank-card gauntlet.")]
        [SerializeField] private GameObject blankHand;
        [Tooltip("House Edge (code: Hexer): gold trim and wax seal.")]
        [SerializeField] private GameObject houseEdge;

        public GameObject Brute { get => brute; set => brute = value; }
        public GameObject Caster { get => caster; set => caster = value; }
        public GameObject Rusher { get => rusher; set => rusher = value; }
        public GameObject Player { get => player; set => player = value; }
        public GameObject Boss { get => boss; set => boss = value; }
        public GameObject FaceDown { get => faceDown; set => faceDown = value; }
        public GameObject BlankHand { get => blankHand; set => blankHand = value; }
        public GameObject HouseEdge { get => houseEdge; set => houseEdge = value; }

        /// <summary>The model an enemy of <paramref name="variant"/> wears in a <paramref name="kind"/> room, or null.</summary>
        public GameObject For(EnemyVariant variant, MapCardKind kind)
        {
            switch (CharacterModelRules.ModelFor(variant, kind))
            {
                case CharacterModel.Blot: return brute;
                case CharacterModel.Ghosting: return caster;
                case CharacterModel.Bleed: return rusher;
                case CharacterModel.Belfry: return boss;
                default: return null;
            }
        }

        /// <summary>The accessory an Elite of <paramref name="trial"/> wears, or null.</summary>
        public GameObject AccessoryFor(EliteTrial trial)
        {
            switch (trial)
            {
                case EliteTrial.Veiled: return faceDown;
                case EliteTrial.Counterpuncher: return blankHand;
                case EliteTrial.Hexer: return houseEdge;
                default: return null;
            }
        }
    }
}
