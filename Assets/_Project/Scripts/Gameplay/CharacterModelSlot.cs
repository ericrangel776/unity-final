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
    /// with an Animator gets a <see cref="CharacterAnimatorBridge"/>, and a player (a root with a <see cref="PlayerMotor"/>)
    /// gets a <see cref="PlayerModelFacing"/>.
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
        public GameObject Equip(GameObject modelPrefab) => Equip(modelPrefab, Vector3.one);

        /// <summary>
        /// <see cref="Equip(GameObject)"/> with the model at <paramref name="modelScale"/>: the counter-scale for a
        /// variant whose root is scaled (docs/specs/m5.4a-misprints.md). It is set before the death pop caches the
        /// model's rest scale, so a squash and revive keep it.
        /// </summary>
        public GameObject Equip(GameObject modelPrefab, Vector3 modelScale)
        {
            if (modelPrefab == null || Model != null) return Model;

            var model = Instantiate(modelPrefab, transform, false);
            model.name = ModelName;
            model.transform.localPosition = Vector3.zero;
            model.transform.localRotation = Quaternion.identity;
            model.transform.localScale = modelScale;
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
            // The player's model turns to its movement; the root keeps the aim (docs/specs/m5.4b-nico.md).
            if (GetComponent<PlayerMotor>() != null && GetComponent<PlayerModelFacing>() == null)
                gameObject.AddComponent<PlayerModelFacing>();

            Model = model;
            return model;
        }

        /// <summary>
        /// Puts <paramref name="accessoryPrefab"/> (authored in the model's space) on the model's bone
        /// <paramref name="boneName"/>, keeping its authored offset from that bone's rest pose, and returns it
        /// (docs/specs/m5.4a-misprints.md). Null, and nothing changes, with no model, no prefab or no such bone. The
        /// offset comes from the skin's bind pose, because an imported model's bones start in whatever pose it was
        /// exported in, not at rest; a bone no skin uses keeps its current pose as the rest. The accessory is flashed and
        /// tinted with the body; it needs no death pop of its own because it sits under the squashed model. Colliders
        /// are removed.
        /// </summary>
        public GameObject Attach(GameObject accessoryPrefab, string boneName)
        {
            if (Model == null || accessoryPrefab == null || string.IsNullOrEmpty(boneName)) return null;
            var bone = FindDeep(Model.transform, boneName);
            if (bone == null) return null;

            var accessory = Instantiate(accessoryPrefab, Model.transform, false);
            accessory.name = accessoryPrefab.name;
            accessory.transform.localPosition = Vector3.zero;
            accessory.transform.localRotation = Quaternion.identity;
            accessory.transform.localScale = Vector3.one;
            if (TryRestFromBone(bone, out var fromBone))
            {
                accessory.transform.SetParent(bone, false);
                accessory.transform.localPosition = fromBone.GetColumn(3);
                accessory.transform.localRotation = fromBone.rotation;
                accessory.transform.localScale = fromBone.lossyScale;
            }
            else accessory.transform.SetParent(bone, true);
            if (!accessory.activeSelf) accessory.SetActive(true);

            foreach (var c in accessory.GetComponentsInChildren<Collider>(true))
            {
                c.enabled = false; // out of physics this frame; destroyed at the end of it
                Destroy(c);
            }

            var tint = GetComponent<BodyTint>();
            if (tint != null) tint.AddRenderers(accessory.GetComponentsInChildren<Renderer>(true));
            return accessory;
        }

        /// <summary>
        /// The model's space seen from <paramref name="bone"/> at its rest pose: the skin's bind pose of the bone, carried
        /// from the skin's space to the model's (a skin does not move inside its model). False if no skin uses the bone.
        /// </summary>
        private bool TryRestFromBone(Transform bone, out Matrix4x4 fromBone)
        {
            foreach (var skin in Model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (skin.sharedMesh == null) continue;
                var bindposes = skin.sharedMesh.bindposes;
                int i = System.Array.IndexOf(skin.bones, bone);
                if (i < 0 || i >= bindposes.Length) continue;
                fromBone = bindposes[i] * skin.transform.worldToLocalMatrix * Model.transform.localToWorldMatrix;
                return true;
            }
            fromBone = Matrix4x4.identity;
            return false;
        }

        private static Transform FindDeep(Transform root, string name)
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
                if (t != root && t.name == name) return t;
            return null;
        }
    }
}
