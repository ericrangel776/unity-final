using System.Collections.Generic;
using DeckArpg.Core;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using P = DeckArpg.Gameplay.CharacterAnimatorParams;

namespace DeckArpg.Editor
{
    /// <summary>
    /// Generates the shared humanoid Animator controller (docs/specs/m5.3-pipeline-pilot.md). Every state plays its own
    /// empty placeholder clip, so a character's <see cref="AnimatorOverrideController"/> can give each state a real
    /// clip. Transitions are instant (stepped poses don't blend). The controller is rebuilt in place, so its GUID and
    /// every override pointing at it survive. Batchmode: <c>-executeMethod DeckArpg.Editor.CharacterAnimatorBuilder.BuildAll</c>.
    /// </summary>
    public static class CharacterAnimatorBuilder
    {
        public const string AnimationFolder = "Assets/_Project/Art/Animation";
        public const string PlaceholderFolder = AnimationFolder + "/Placeholders";
        public const string ControllerPath = AnimationFolder + "/Humanoid.controller";
        public const string PlaceholderPrefix = "Placeholder_";
        public const float PlaceholderSeconds = 1f;
        public const string PlaceholderCurvePath = "__placeholder";

        private static readonly EditorCurveBinding PlaceholderBinding =
            EditorCurveBinding.FloatCurve(PlaceholderCurvePath, typeof(Transform), "m_LocalPosition.x");

        private static readonly string[] states = BuildStateList();

        /// <summary>Every state of the controller, in graph order.</summary>
        public static IReadOnlyList<string> States => states;

        private static string[] BuildStateList()
        {
            var list = new List<string>
            {
                P.IdleState, P.WalkState, P.WindUpState, P.SwingState, P.HitState, P.StunState, P.DeathState
            };
            foreach (CardShape shape in System.Enum.GetValues(typeof(CardShape))) list.Add(P.AttackState(shape));
            return list.ToArray();
        }

        public static bool IsLooping(string state) => state == P.IdleState || state == P.WalkState;

        public static string PlaceholderPath(string state) => $"{PlaceholderFolder}/{PlaceholderPrefix}{state}.anim";

        /// <summary>
        /// Which of a character's clips plays in <paramref name="state"/>: its own, or a stand-in (Stun uses Hit, every
        /// Attack uses Swing). Null when the character has neither, so the state keeps its empty placeholder.
        /// </summary>
        public static string ClipFor(string state, ICollection<string> available)
        {
            if (available.Contains(state)) return state;
            if (state == P.StunState && available.Contains(P.HitState)) return P.HitState;
            if (state.StartsWith("Attack_") && available.Contains(P.SwingState)) return P.SwingState;
            return null;
        }

        [MenuItem("DeckArpg/Art/Build Character Animators")]
        public static void BuildAll()
        {
            BuildController(BuildPlaceholders());
            AssetDatabase.SaveAssets();
            Debug.Log($"Character animators built: {ControllerPath}");
        }

        /// <summary>One empty clip per state, created once and then reused (so their GUIDs stay put).</summary>
        public static Dictionary<string, AnimationClip> BuildPlaceholders()
        {
            StarterContentBuilder.EnsureFolder(PlaceholderFolder);
            var clips = new Dictionary<string, AnimationClip>();
            foreach (var state in states)
            {
                string path = PlaceholderPath(state);
                var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
                if (clip == null)
                {
                    clip = new AnimationClip { name = PlaceholderPrefix + state };
                    AssetDatabase.CreateAsset(clip, path);
                }
                // An empty clip is 0 s long, which makes exit-time transitions fire at once. A constant curve on a path no
                // model has gives it a length without animating anything.
                AnimationUtility.SetEditorCurve(clip, PlaceholderBinding, AnimationCurve.Constant(0f, PlaceholderSeconds, 0f));
                var settings = AnimationUtility.GetAnimationClipSettings(clip);
                settings.loopTime = IsLooping(state);
                AnimationUtility.SetAnimationClipSettings(clip, settings);
                EditorUtility.SetDirty(clip);
                clips[state] = clip;
            }
            return clips;
        }

        // --- Characters -------------------------------------------------------------------------------------------

        public const string ModelFolder = ArtImportRules.CharacterRoot;
        public const string ModelPrefabFolder = GreyboxArenaBuilder.PrefabFolder + "/Models";

        /// <summary>A character model the run can wear: its FBX, and where it goes in the <see cref="CharacterModelSet"/>.</summary>
        public sealed class Character
        {
            public string Name;
            public string Fbx;
            public System.Action<Gameplay.CharacterModelSet, GameObject> Assign;
            /// <summary>Optional: adds components to the prefab contents before they are saved (the Ghosting's echo).</summary>
            public System.Action<GameObject> Decorate;

            public string FbxPath => ModelFolder + Fbx;
            public string OverridePath => $"{AnimationFolder}/{Name}.overrideController";
            public string PrefabPath => $"{ModelPrefabFolder}/{Name}.prefab";
        }

        public static readonly Character[] Characters =
        {
            new Character { Name = "Blot", Fbx = "blot.fbx", Assign = (set, prefab) => set.Brute = prefab },
            new Character
            {
                Name = "Ghosting", Fbx = "ghosting.fbx", Assign = (set, prefab) => set.Caster = prefab,
                Decorate = AddGhostEcho,
            },
            new Character { Name = "Bleed", Fbx = "bleed.fbx", Assign = (set, prefab) => set.Rusher = prefab },
        };

        // --- Elite accessories (docs/specs/m5.4a-misprints.md) -------------------------------------------------------

        public const string AccessoryFolder = ArtImportRules.AccessoryRoot;

        /// <summary>A static model one Elite trial's Blot wears, and where it goes in the model set.</summary>
        public sealed class Accessory
        {
            public EliteTrial Trial;
            public string Fbx;
            public System.Action<Gameplay.CharacterModelSet, GameObject> Assign;

            public string FbxPath => AccessoryFolder + Fbx;
        }

        public static readonly Accessory[] Accessories =
        {
            new Accessory { Trial = EliteTrial.Veiled, Fbx = "elite_face_down.fbx", Assign = (set, a) => set.FaceDown = a },
            new Accessory { Trial = EliteTrial.Counterpuncher, Fbx = "elite_blank_hand.fbx", Assign = (set, a) => set.BlankHand = a },
            new Accessory { Trial = EliteTrial.Hexer, Fbx = "elite_house_edge.fbx", Assign = (set, a) => set.HouseEdge = a },
        };

        // --- The Ghosting's echo ----------------------------------------------------------------------------------

        public const string EchoMaterialPath = ArtImportRules.MaterialRoot + "Characters/ghosting_echo.mat";
        public const string GhostingTexturePath = ArtImportRules.TextureRoot + "Characters/ghosting.png";
        public static readonly Color EchoColor = new Color(0.75f, 0.95f, 1f, 0.35f);

        /// <summary>
        /// The echo's look: DS Unlit, transparent, the Ghosting texture tinted pale cyan at 35 % (no outline: DS Unlit has
        /// none). Created once, then kept in step with these values.
        /// </summary>
        public static Material GetOrCreateEchoMaterial()
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>(EchoMaterialPath);
            if (mat == null)
            {
                StarterContentBuilder.EnsureFolder(ArtImportRules.MaterialRoot + "Characters");
                mat = new Material(Gameplay.DsShaders.Unlit) { name = "ghosting_echo" };
                AssetDatabase.CreateAsset(mat, EchoMaterialPath);
            }
            if (mat.shader != Gameplay.DsShaders.Unlit) mat.shader = Gameplay.DsShaders.Unlit;
            mat.mainTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(GhostingTexturePath);
            mat.color = EchoColor;
            Gameplay.DsShaders.ConfigureTransparent(mat);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static void AddGhostEcho(GameObject model)
        {
            var echo = model.GetComponent<Gameplay.GhostEcho>();
            if (echo == null) echo = model.AddComponent<Gameplay.GhostEcho>();
            echo.EchoMaterial = GetOrCreateEchoMaterial();
        }

        /// <summary>
        /// For every character whose FBX is imported: bind its materials, map the controller's placeholders to its clips
        /// in an override controller, save a model prefab (FBX + Animator, no root motion) and put it in the run's
        /// <see cref="Gameplay.CharacterModelSet"/>, with each Elite accessory's FBX. Leaves the controller graph alone (rebuilding it churns sub-asset
        /// ids). Batchmode: <c>-executeMethod DeckArpg.Editor.CharacterAnimatorBuilder.BuildCharacterModels</c>.
        /// </summary>
        [MenuItem("DeckArpg/Art/Build Character Models")]
        public static void BuildCharacterModels()
        {
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
            if (controller == null)
            {
                BuildAll();
                controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
            }
            ArtMaterialBinder.BindAll();
            var set = GreyboxArenaBuilder.GetOrCreateCharacterModels();
            foreach (var character in Characters)
            {
                if (AssetDatabase.LoadAssetAtPath<GameObject>(character.FbxPath) == null)
                {
                    Debug.Log($"[CharacterAnimatorBuilder] {character.Name}: no model at {character.FbxPath}, stays greybox");
                    continue;
                }
                var overrides = BuildOverride(character, controller);
                var prefab = BuildModelPrefab(character, overrides);
                character.Assign(set, prefab);
                Debug.Log($"[CharacterAnimatorBuilder] {character.Name}: {character.PrefabPath}");
            }
            foreach (var accessory in Accessories)
            {
                var model = AssetDatabase.LoadAssetAtPath<GameObject>(accessory.FbxPath);
                if (model == null) Debug.Log($"[CharacterAnimatorBuilder] {accessory.Trial}: no accessory at {accessory.FbxPath}");
                else Debug.Log($"[CharacterAnimatorBuilder] {accessory.Trial}: {accessory.FbxPath}");
                accessory.Assign(set, model); // a static model needs no prefab
            }
            EditorUtility.SetDirty(set);
            AssetDatabase.SaveAssets();
        }

        /// <summary>The clips imported from an FBX, by name (Unity's internal preview clips skipped).</summary>
        public static Dictionary<string, AnimationClip> ModelClips(string fbxPath)
        {
            var clips = new Dictionary<string, AnimationClip>();
            foreach (var asset in AssetDatabase.LoadAllAssetsAtPath(fbxPath))
                if (asset is AnimationClip clip && !clip.name.StartsWith("__preview__")) clips[clip.name] = clip;
            return clips;
        }

        public static AnimatorOverrideController BuildOverride(Character character, RuntimeAnimatorController controller)
        {
            var clips = ModelClips(character.FbxPath);
            var overrides = AssetDatabase.LoadAssetAtPath<AnimatorOverrideController>(character.OverridePath);
            if (overrides == null)
            {
                overrides = new AnimatorOverrideController(controller) { name = character.Name };
                AssetDatabase.CreateAsset(overrides, character.OverridePath);
            }
            overrides.runtimeAnimatorController = controller;
            var pairs = new List<KeyValuePair<AnimationClip, AnimationClip>>();
            foreach (var state in states)
            {
                var placeholder = AssetDatabase.LoadAssetAtPath<AnimationClip>(PlaceholderPath(state));
                string clip = ClipFor(state, clips.Keys);
                pairs.Add(new KeyValuePair<AnimationClip, AnimationClip>(placeholder, clip != null ? clips[clip] : null));
            }
            overrides.ApplyOverrides(pairs);
            EditorUtility.SetDirty(overrides);
            return overrides;
        }

        /// <summary>A prefab variant of the FBX with the character's override controller and root motion off.</summary>
        public static GameObject BuildModelPrefab(Character character, RuntimeAnimatorController overrides)
        {
            StarterContentBuilder.EnsureFolder(ModelPrefabFolder);
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(character.FbxPath);
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(model);
            try
            {
                instance.name = character.Name;
                var animator = instance.GetComponent<Animator>();
                if (animator == null) animator = instance.AddComponent<Animator>();
                animator.runtimeAnimatorController = overrides;
                animator.applyRootMotion = false;
                animator.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
                character.Decorate?.Invoke(instance);
                return PrefabUtility.SaveAsPrefabAsset(instance, character.PrefabPath);
            }
            finally
            {
                Object.DestroyImmediate(instance);
            }
        }

        public static AnimatorController BuildController(IReadOnlyDictionary<string, AnimationClip> clips)
        {
            StarterContentBuilder.EnsureFolder(AnimationFolder);
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
            if (controller == null) controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
            var sm = controller.layers[0].stateMachine;
            Clear(controller, sm);

            controller.AddParameter(P.Speed, AnimatorControllerParameterType.Float);
            controller.AddParameter(P.WindUp, AnimatorControllerParameterType.Trigger);
            controller.AddParameter(P.WindingUp, AnimatorControllerParameterType.Bool);
            controller.AddParameter(P.WindUpTime, AnimatorControllerParameterType.Float);
            controller.AddParameter(P.Swing, AnimatorControllerParameterType.Trigger);
            controller.AddParameter(P.Attack, AnimatorControllerParameterType.Trigger);
            controller.AddParameter(P.Shape, AnimatorControllerParameterType.Int);
            controller.AddParameter(P.Hit, AnimatorControllerParameterType.Trigger);
            controller.AddParameter(P.Stun, AnimatorControllerParameterType.Bool);
            controller.AddParameter(P.Death, AnimatorControllerParameterType.Trigger);
            controller.AddParameter(P.Dead, AnimatorControllerParameterType.Bool);
            controller.AddParameter(P.BossState, AnimatorControllerParameterType.Int);

            var map = new Dictionary<string, AnimatorState>();
            for (int i = 0; i < states.Length; i++)
            {
                var state = sm.AddState(states[i], new Vector3(300f + 220f * (i % 4), 60f + 90f * (i / 4), 0f));
                state.motion = clips[states[i]];
                map[states[i]] = state;
            }
            sm.defaultState = map[P.IdleState];

            // The wind-up pose follows the real telegraph (tempo, Elite extension, Chill), not a fixed clip speed.
            var windUp = map[P.WindUpState];
            windUp.timeParameterActive = true;
            windUp.timeParameter = P.WindUpTime;

            // Any State, in priority order: death beats everything, a hit beats a swing, a swing beats a wind-up.
            FromAny(sm, map[P.DeathState], blockWhenDead: false).AddCondition(AnimatorConditionMode.If, 0f, P.Death);
            FromAny(sm, map[P.HitState]).AddCondition(AnimatorConditionMode.If, 0f, P.Hit);
            FromAny(sm, map[P.SwingState]).AddCondition(AnimatorConditionMode.If, 0f, P.Swing);
            FromAny(sm, windUp).AddCondition(AnimatorConditionMode.If, 0f, P.WindUp);
            foreach (CardShape shape in System.Enum.GetValues(typeof(CardShape)))
            {
                var t = FromAny(sm, map[P.AttackState(shape)]);
                t.AddCondition(AnimatorConditionMode.If, 0f, P.Attack);
                t.AddCondition(AnimatorConditionMode.Equals, (int)shape, P.Shape);
                Link(map[P.AttackState(shape)], map[P.IdleState], exitTime: true);
            }

            Link(map[P.IdleState], map[P.WalkState], exitTime: false)
                .AddCondition(AnimatorConditionMode.Greater, P.WalkThreshold, P.Speed);
            Link(map[P.WalkState], map[P.IdleState], exitTime: false)
                .AddCondition(AnimatorConditionMode.Less, P.WalkThreshold, P.Speed);
            // A cancelled telegraph (stun, death) drops the held pose.
            Link(windUp, map[P.IdleState], exitTime: false).AddCondition(AnimatorConditionMode.IfNot, 0f, P.WindingUp);
            Link(map[P.SwingState], map[P.IdleState], exitTime: true);
            Link(map[P.HitState], map[P.StunState], exitTime: true).AddCondition(AnimatorConditionMode.If, 0f, P.Stun);
            Link(map[P.HitState], map[P.IdleState], exitTime: true).AddCondition(AnimatorConditionMode.IfNot, 0f, P.Stun);
            Link(map[P.StunState], map[P.IdleState], exitTime: false).AddCondition(AnimatorConditionMode.IfNot, 0f, P.Stun);
            // Death has no way out: Revived rebinds the Animator.

            EditorUtility.SetDirty(controller);
            return controller;
        }

        private static void Clear(AnimatorController controller, AnimatorStateMachine sm)
        {
            foreach (var p in controller.parameters) controller.RemoveParameter(p);
            foreach (var t in sm.anyStateTransitions) sm.RemoveAnyStateTransition(t);
            foreach (var t in sm.entryTransitions) sm.RemoveEntryTransition(t);
            foreach (var s in sm.states) sm.RemoveState(s.state);
            foreach (var m in sm.stateMachines) sm.RemoveStateMachine(m.stateMachine);
        }

        private static AnimatorStateTransition FromAny(AnimatorStateMachine sm, AnimatorState to, bool blockWhenDead = true)
        {
            var t = sm.AddAnyStateTransition(to);
            t.hasExitTime = false;
            t.duration = 0f;
            t.hasFixedDuration = true;
            t.canTransitionToSelf = false;
            if (blockWhenDead) t.AddCondition(AnimatorConditionMode.IfNot, 0f, P.Dead);
            return t;
        }

        private static AnimatorStateTransition Link(AnimatorState from, AnimatorState to, bool exitTime)
        {
            var t = from.AddTransition(to);
            t.hasExitTime = exitTime;
            t.exitTime = 1f;
            t.duration = 0f;
            t.hasFixedDuration = true;
            return t;
        }
    }
}
