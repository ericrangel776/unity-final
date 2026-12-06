using DeckArpg.Core;
using UnityEngine;

namespace DeckArpg.Gameplay
{
    /// <summary>
    /// The authored character models the run puts on its enemies (docs/specs/m5.3-pipeline-pilot.md). An empty slot
    /// means the greybox capsule. Filled by DeckArpg/Art/Build Character Animators once a model's FBX is imported.
    /// </summary>
    [CreateAssetMenu(menuName = "DeckArpg/Character Model Set", fileName = "CharacterModels")]
    public sealed class CharacterModelSet : ScriptableObject
    {
        [Tooltip("The Blot (code: Brute), also worn by Elites. Empty = greybox.")]
        [SerializeField] private GameObject brute;

        public GameObject Brute { get => brute; set => brute = value; }

        /// <summary>The model an enemy of <paramref name="variant"/> wears in a <paramref name="kind"/> room, or null.</summary>
        public GameObject For(EnemyVariant variant, MapCardKind kind) =>
            CharacterModelRules.UsesBruteModel(variant, kind) ? brute : null;
    }
}
