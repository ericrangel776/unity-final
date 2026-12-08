using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace DeckArpg.Gameplay
{
    /// <summary>
    /// The Ghosting's lagging echo (docs/specs/m5.4a-misprints.md): a pale, see-through copy of the model that plays the
    /// same pose <see cref="Delay"/> late and trails <see cref="TrailDistance"/> behind. Pure visuals: the copy has no
    /// Animator, no collider and is not in <see cref="BodyTint"/>, so flashes never reach it. It lives at the scene root
    /// (so the death squash and the root scale don't touch it) and is destroyed with the model.
    /// Samples are stamped with scaled time, so hit-stop and pause freeze the echo with the world.
    /// </summary>
    [DefaultExecutionOrder(1100)] // after every other LateUpdate that poses or moves the body
    [DisallowMultipleComponent]
    public sealed class GhostEcho : MonoBehaviour
    {
        /// <summary>How far behind the model the echo's pose is, in seconds of scaled time.</summary>
        public const float Delay = 0.1f;
        /// <summary>How far behind the model the echo stands, in metres along its flat facing.</summary>
        public const float TrailDistance = 0.3f;
        public const int Capacity = 32;
        /// <summary>Samples closer together than this are skipped, so the buffer always spans at least 2 x Delay.</summary>
        private const float MinSampleInterval = 2f * Delay / Capacity;

        [Tooltip("DS Unlit, transparent: the echo's look (Art/Materials/Characters/ghosting_echo.mat).")]
        [SerializeField] private Material echoMaterial;

        private sealed class Sample
        {
            public float Time;
            public Vector3 Position;
            public Quaternion Rotation;
            public Vector3[] LocalPositions;
            public Quaternion[] LocalRotations;
        }

        private readonly Sample[] samples = new Sample[Capacity];
        private int newest = -1;
        private int count;
        private Transform[] sources = new Transform[0];
        private Transform[] copies = new Transform[0];
        private CombatantStatus status;
        private bool dead;

        public Material EchoMaterial { get => echoMaterial; set => echoMaterial = value; }
        /// <summary>The echo copy, built in Start (null before, and after the model is destroyed).</summary>
        public GameObject Echo { get; private set; }

        private void Start()
        {
            status = GetComponentInParent<CombatantStatus>();
            BuildEcho();
            if (status != null)
            {
                status.Died += HandleDied;
                status.Revived += HandleRevived;
                dead = status.IsDead;
            }
            Echo.SetActive(!dead && isActiveAndEnabled);
        }

        private void BuildEcho()
        {
            var copy = Instantiate(gameObject); // at the scene root
            copy.name = $"{(status != null ? status.name : name)} Echo";
            // Before the copy's Start: it must never build an echo of its own, animate, collide or be driven.
            DestroyImmediate(copy.GetComponent<GhostEcho>());
            foreach (var bridge in copy.GetComponentsInChildren<CharacterAnimatorBridge>(true)) DestroyImmediate(bridge);
            foreach (var animator in copy.GetComponentsInChildren<Animator>(true)) DestroyImmediate(animator);
            foreach (var collider in copy.GetComponentsInChildren<Collider>(true)) DestroyImmediate(collider);

            foreach (var r in copy.GetComponentsInChildren<Renderer>(true))
            {
                if (echoMaterial != null)
                {
                    var materials = new Material[r.sharedMaterials.Length];
                    for (int i = 0; i < materials.Length; i++) materials[i] = echoMaterial;
                    r.sharedMaterials = materials;
                }
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.SetPropertyBlock(null);
            }
            copy.transform.localScale = transform.lossyScale;

            // Map the copy's transforms to ours by relative path.
            var from = new List<Transform>();
            var to = new List<Transform>();
            foreach (var t in copy.GetComponentsInChildren<Transform>(true))
            {
                if (t == copy.transform) continue;
                var source = transform.Find(PathOf(t, copy.transform));
                if (source == null) continue;
                from.Add(source);
                to.Add(t);
            }
            sources = from.ToArray();
            copies = to.ToArray();
            for (int i = 0; i < Capacity; i++)
                samples[i] = new Sample
                {
                    LocalPositions = new Vector3[sources.Length],
                    LocalRotations = new Quaternion[sources.Length],
                };
            Echo = copy;
        }

        private static string PathOf(Transform t, Transform root)
        {
            var path = t.name;
            for (var p = t.parent; p != null && p != root; p = p.parent) path = p.name + "/" + path;
            return path;
        }

        private void LateUpdate()
        {
            if (Echo == null || dead) return;
            float now = Time.time;
            if (count == 0 || now - samples[newest].Time >= MinSampleInterval) Push(now);
            Show(Pick(now));
        }

        private void Push(float now)
        {
            newest = (newest + 1) % Capacity;
            if (count < Capacity) count++;
            var s = samples[newest];
            s.Time = now;
            s.Position = transform.position;
            s.Rotation = transform.rotation;
            for (int i = 0; i < sources.Length; i++)
            {
                s.LocalPositions[i] = sources[i].localPosition;
                s.LocalRotations[i] = sources[i].localRotation;
            }
        }

        /// <summary>The newest sample at least <see cref="Delay"/> old, or the oldest one if none is yet.</summary>
        private Sample Pick(float now)
        {
            for (int k = 0; k < count; k++)
            {
                var s = samples[(newest - k + Capacity) % Capacity];
                if (now - s.Time >= Delay) return s;
            }
            return samples[(newest - count + 1 + Capacity) % Capacity];
        }

        private void Show(Sample s)
        {
            var forward = s.Rotation * Vector3.forward;
            forward.y = 0f;
            var behind = forward.sqrMagnitude > 1e-6f ? forward.normalized * TrailDistance : Vector3.zero;
            Echo.transform.SetPositionAndRotation(s.Position - behind, s.Rotation);
            for (int i = 0; i < copies.Length; i++)
                copies[i].SetLocalPositionAndRotation(s.LocalPositions[i], s.LocalRotations[i]);
        }

        private void HandleDied()
        {
            dead = true;
            if (Echo != null) Echo.SetActive(false);
        }

        private void HandleRevived()
        {
            dead = false;
            count = 0;
            newest = -1;
            if (Echo != null && isActiveAndEnabled) Echo.SetActive(true);
        }

        private void OnEnable()
        {
            if (Echo != null && !dead) Echo.SetActive(true);
        }

        private void OnDisable()
        {
            if (Echo != null) Echo.SetActive(false);
        }

        private void OnDestroy()
        {
            if (status != null)
            {
                status.Died -= HandleDied;
                status.Revived -= HandleRevived;
            }
            if (Echo != null) Destroy(Echo);
        }
    }
}
