using System.Collections.Generic;
using UnityEngine;

namespace DeckArpg.Gameplay
{
    /// <summary>
    /// Where a character's authored model goes (docs/specs/m5.3-pipeline-pilot.md). The prefab keeps its greybox parts
    /// (capsule body and facing nose); <see cref="Equip"/> swaps them for a model when the character spawns. With no
    /// model the greybox stays, so tests and scenes never depend on art.
    /// The model goes in as the first child, so the first renderer is the model's and the blob shadow stays last. The
    /// tint owner and the death pop cached their renderers in Awake, so the model is handed to them explicitly. A model
    /// with an Animator gets a <see cref="CharacterAnimatorBridge"/>.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CharacterModelSlot : MonoBehaviour
    {
        public const string ModelName = "Model";

        [Tooltip("The greybox parts the model replaces (body capsule and facing nose).")]
        [SerializeField] private GameObject[] greybox = new GameObject[0];

        /// <summary>The equipped model, or null while the greybox shows.</summary>
        public GameObject Model { get; private set; }
        public bool HasModel => Model != null;
        public IReadOnlyList<GameObject> Greybox => greybox;

        /// <summary>Editor builders: the parts to hide once a model is equipped.</summary>
        public void SetGreybox(params GameObject[] parts) => greybox = parts ?? new GameObject[0];

        /// <summary>
        /// Puts <paramref name="modelPrefab"/> on this character in place of the greybox and returns the instance.
        /// Null, or a second call, changes nothing and returns the current model (null = greybox).
        /// </summary>
        public GameObject Equip(GameObject modelPrefab)
        {
            if (modelPrefab == null || Model != null) return Model;

            var model = Instantiate(modelPrefab, transform, false);
            model.name = ModelName;
            model.transform.localPosition = Vector3.zero;
            model.transform.localRotation = Quaternion.identity;
            model.transform.SetSiblingIndex(0);
            if (!model.activeSelf) model.SetActive(true);

            foreach (var part in greybox)
            {
                if (part == null) continue;
                part.SetActive(false); // out of every renderer search now; destroyed at the end of the frame
                Destroy(part);
            }

            var renderers = model.GetComponentsInChildren<Renderer>(true);
            var tint = GetComponent<BodyTint>();
            if (tint != null) tint.AddRenderers(renderers);
            var pop = GetComponent<DeathPop>();
            if (pop != null) pop.AddVisual(model.transform);

            var animator = model.GetComponentInChildren<Animator>(true);
            if (animator != null)
            {
                var bridge = GetComponent<CharacterAnimatorBridge>();
                if (bridge == null) bridge = gameObject.AddComponent<CharacterAnimatorBridge>();
                bridge.Bind(animator);
            }

            Model = model;
            return model;
        }
    }
}
