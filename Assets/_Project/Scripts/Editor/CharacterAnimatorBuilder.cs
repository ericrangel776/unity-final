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
    /// The player has its own controller (docs/specs/m5.4b-nico.md): the same parameter names, its own states, and an
    /// upper-body layer for Heal and Reload. <c>BuildPlayerAnimator</c> builds only that one. Belfry, the boss, has its
    /// own too (docs/specs/m5.4c-belfry.md): its rig is not the humanoid one, and its states follow the boss's state.
    /// <c>BuildBelfryAnimator</c> builds only that one.
    /// </summary>
    public static class CharacterAnimatorBuilder
    {
        public const string AnimationFolder = "Assets/_Project/Art/Animation";
        public const string PlaceholderFolder = AnimationFolder + "/Placeholders";
        public const string ControllerPath = AnimationFolder + "/Humanoid.controller";
        public const string PlayerControllerPath = AnimationFolder + "/Player.controller";
        public const string PlayerPlaceholderFolder = PlaceholderFolder + "/Player";
        public const string BelfryControllerPath = AnimationFolder + "/Belfry.controller";
        public const string BelfryPlaceholderFolder = PlaceholderFolder + "/Belfry";
        public const string UpperBodyMaskPath = AnimationFolder + "/PlayerUpperBody.mask";
        public const string UpperBodyLayerName = "UpperBody";
        /// <summary>The bone whose subtree the upper-body layer animates.</summary>
        public const string UpperBodyRootBone = "spine";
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

        private static readonly string[] playerStates = BuildPlayerStateList();

        /// <summary>Every state of the player's controller: the base layer's, then Heal and Reload (the upper-body layer).</summary>
        public static IReadOnlyList<string> PlayerStates => playerStates;

        private static string[] BuildPlayerStateList()
        {
            var list = new List<string> { P.IdleState, P.RunState, P.DashState };
            foreach (CardShape shape in System.Enum.GetValues(typeof(CardShape))) list.Add(P.AttackState(shape));
            foreach (CardShape shape in System.Enum.GetValues(typeof(CardShape))) list.Add(P.SleightState(shape));
            list.AddRange(new[] { P.HitState, P.StunState, P.DeathState, P.VictoryState, P.HealState, P.ReloadState });
            return list.ToArray();
        }

        /// <summary>The player's looping clips. Dash, Death and Victory hold their last pose instead (no exit).</summary>
        public static bool IsPlayerLooping(string state) =>
            state == P.IdleState || state == P.RunState || state == P.StunState || state == P.ReloadState;

        /// <summary>Heal and Reload play on the player's upper-body layer.</summary>
        public static bool IsUpperBody(string state) => state == P.HealState || state == P.ReloadState;

        public static string PlayerPlaceholderPath(string state) =>
            $"{PlayerPlaceholderFolder}/{PlaceholderPrefix}{state}.anim";

        private static readonly string[] belfryStates =
        {
            P.IdleState, P.WalkState, P.WindUpState, P.ChimeState, P.SwingState, P.SleightWindupState, P.BossSleightState,
            P.HitState, P.SlumpState, P.RewindState, P.DeathState,
        };

        /// <summary>Belfry's states (docs/specs/m5.4c-belfry.md), one clip each.</summary>
        public static IReadOnlyList<string> BelfryStates => belfryStates;

        /// <summary>Belfry's looping clips. The wind-ups are posed by motion time; the rest play once.</summary>
        public static bool IsBelfryLooping(string state) =>
            state == P.IdleState || state == P.WalkState || state == P.SlumpState || state == P.RewindState;

        public static string BelfryPlaceholderPath(string state) =>
            $"{BelfryPlaceholderFolder}/{PlaceholderPrefix}{state}.anim";

        /// <summary>A generated controller: where it lives, its states, and their placeholder clips.</summary>
        public sealed class ControllerKind
        {
            public string Name;
            public string Path;
            public string PlaceholderFolder;
            public IReadOnlyList<string> States;
            public System.Func<string, string> PlaceholderPathOf;
            public System.Func<string, bool> Loops;

            public string PlaceholderPath(string state) => PlaceholderPathOf(state);
        }

        public static readonly ControllerKind Humanoid = new ControllerKind
        {
            Name = "Humanoid", Path = ControllerPath, PlaceholderFolder = PlaceholderFolder, States = states,
            PlaceholderPathOf = PlaceholderPath, Loops = IsLooping,
        };

        public static readonly ControllerKind Player = new ControllerKind
        {
            Name = "Player", Path = PlayerControllerPath, PlaceholderFolder = PlayerPlaceholderFolder, States = playerStates,
            PlaceholderPathOf = PlayerPlaceholderPath, Loops = IsPlayerLooping,
        };

        public static readonly ControllerKind Belfry = new ControllerKind
        {
            Name = "Belfry", Path = BelfryControllerPath, PlaceholderFolder = BelfryPlaceholderFolder, States = belfryStates,
            PlaceholderPathOf = BelfryPlaceholderPath, Loops = IsBelfryLooping,
        };

        /// <summary>
        /// Which of a character's clips plays in <paramref name="state"/>: its own, or a stand-in (Stun uses Hit, every
        /// Attack uses Swing; the player's Victory uses Idle, Dash uses Run and each Sleight its shape's Attack; Belfry's
        /// cut-line clips fall back as its spec says: Chime and SleightWindup use WindUp, Sleight uses Swing, Slump uses
        /// Hit and Rewind uses Idle). Null when the character has neither, so the state keeps its empty placeholder.
        /// </summary>
        public static string ClipFor(string state, ICollection<string> available)
        {
            if (available.Contains(state)) return state;
            if (state == P.StunState && available.Contains(P.HitState)) return P.HitState;
            if (state.StartsWith("Attack_") && available.Contains(P.SwingState)) return P.SwingState;
            if (state == P.VictoryState && available.Contains(P.IdleState)) return P.IdleState;
            if (state == P.DashState && available.Contains(P.RunState)) return P.RunState;
            if ((state == P.ChimeState || state == P.SleightWindupState) && available.Contains(P.WindUpState))
                return P.WindUpState;
            if (state == P.BossSleightState && available.Contains(P.SwingState)) return P.SwingState;
            if (state == P.SlumpState && available.Contains(P.HitState)) return P.HitState;
            if (state == P.RewindState && available.Contains(P.IdleState)) return P.IdleState;
            if (state.StartsWith("Sleight_"))
            {
                string attack = "Attack_" + state.Substring("Sleight_".Length);
                if (available.Contains(attack)) return attack;
            }
            return null;
        }

        [MenuItem("DeckArpg/Art/Build Character Animators")]
        public static void BuildAll()
        {
            BuildController(BuildPlaceholders());
            BuildPlayerController(BuildPlaceholders(Player));
            BuildBelfryController(BuildPlaceholders(Belfry));
            AssetDatabase.SaveAssets();
            Debug.Log($"Character animators built: {ControllerPath}, {PlayerControllerPath}, {BelfryControllerPath}");
        }

        /// <summary>
        /// Builds only Belfry's controller (every other controller and override stays untouched). Batchmode:
        /// <c>-executeMethod DeckArpg.Editor.CharacterAnimatorBuilder.BuildBelfryAnimator</c>.
        /// </summary>
        [MenuItem("DeckArpg/Art/Build Belfry Animator")]
        public static void BuildBelfryAnimator()
        {
            BuildBelfryController(BuildPlaceholders(Belfry));
            AssetDatabase.SaveAssets();
            Debug.Log($"Belfry animator built: {BelfryControllerPath}");
        }

        /// <summary>Builds only the player's controller (the humanoid one, and every enemy override, stay untouched).</summary>
        [MenuItem("DeckArpg/Art/Build Player Animator")]
        public static void BuildPlayerAnimator()
        {
            BuildPlayerController(BuildPlaceholders(Player));
            AssetDatabase.SaveAssets();
            Debug.Log($"Player animator built: {PlayerControllerPath}");
        }

        /// <summary>One empty clip per state, created once and then reused (so their GUIDs stay put).</summary>
        public static Dictionary<string, AnimationClip> BuildPlaceholders() => BuildPlaceholders(Humanoid);

        public static Dictionary<string, AnimationClip> BuildPlaceholders(ControllerKind kind)
        {
            StarterContentBuilder.EnsureFolder(kind.PlaceholderFolder);
            var clips = new Dictionary<string, AnimationClip>();
            foreach (var state in kind.States)
            {
                string path = kind.PlaceholderPath(state);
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
                settings.loopTime = kind.Loops(state);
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
            /// <summary>The controller its override maps; its states are the clips the character can have.</summary>
            public ControllerKind Controller = Humanoid;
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
            new Character { Name = "Nico", Fbx = "nico.fbx", Controller = Player, Assign = (set, prefab) => set.Player = prefab },
            new Character { Name = "Belfry", Fbx = "belfry.fbx", Controller = Belfry, Assign = (set, prefab) => set.Boss = prefab },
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
        /// <see cref="Gameplay.CharacterModelSet"/>, with each Elite accessory's FBX. Leaves the controller graphs alone (rebuilding one churns
        /// sub-asset ids), except that the player's upper-body mask is filled from Nico's FBX. A missing controller is
        /// built, and only that one. Batchmode: <c>-executeMethod DeckArpg.Editor.CharacterAnimatorBuilder.BuildCharacterModels</c>.
        /// </summary>
        [MenuItem("DeckArpg/Art/Build Character Models")]
        public static void BuildCharacterModels()
        {
            ArtMaterialBinder.BindAll();
            var set = GreyboxArenaBuilder.GetOrCreateCharacterModels();
            foreach (var character in Characters)
            {
                if (AssetDatabase.LoadAssetAtPath<GameObject>(character.FbxPath) == null)
                {
                    Debug.Log($"[CharacterAnimatorBuilder] {character.Name}: no model at {character.FbxPath}, stays greybox");
                    continue;
                }
                var controller = LoadOrBuild(character.Controller);
                var overrides = BuildOverride(character, controller);
                var prefab = BuildModelPrefab(character, overrides);
                if (character.Controller == Player)
                    SetUpperBodyMask(controller, BuildUpperBodyMask(AssetDatabase.LoadAssetAtPath<GameObject>(character.FbxPath)));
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

        private static AnimatorController LoadOrBuild(ControllerKind kind)
        {
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(kind.Path);
            if (controller != null) return controller;
            if (kind == Player) return BuildPlayerController(BuildPlaceholders(Player));
            if (kind == Belfry) return BuildBelfryController(BuildPlaceholders(Belfry));
            return BuildController(BuildPlaceholders(Humanoid));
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
            foreach (var state in character.Controller.States)
            {
                var placeholder = AssetDatabase.LoadAssetAtPath<AnimationClip>(character.Controller.PlaceholderPath(state));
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

        /// <summary>
        /// The player's controller (docs/specs/m5.4b-nico.md), rebuilt in place. Base layer: Idle/Run on Speed, then
        /// Any State in priority order Death, Victory, Hit, Dash, Sleight by Shape, Attack by Shape (an attack or a
        /// Sleight restarts its own clip). Layer 1 "UpperBody" overrides the spine and up at weight 0 (the bridge drives
        /// it) and plays Reload, or Heal while healing.
        /// </summary>
        public static AnimatorController BuildPlayerController(IReadOnlyDictionary<string, AnimationClip> clips)
        {
            StarterContentBuilder.EnsureFolder(AnimationFolder);
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(PlayerControllerPath);
            if (controller == null) controller = AnimatorController.CreateAnimatorControllerAtPath(PlayerControllerPath);
            var sm = controller.layers[0].stateMachine;
            Clear(controller, sm);
            if (controller.layers.Length < 2) controller.AddLayer(UpperBodyLayerName);
            var upper = controller.layers[P.UpperBodyLayer].stateMachine;
            ClearStates(upper);

            controller.AddParameter(P.Speed, AnimatorControllerParameterType.Float);
            controller.AddParameter(P.Attack, AnimatorControllerParameterType.Trigger);
            controller.AddParameter(P.Shape, AnimatorControllerParameterType.Int);
            controller.AddParameter(P.Sleight, AnimatorControllerParameterType.Trigger);
            controller.AddParameter(P.Hit, AnimatorControllerParameterType.Trigger);
            controller.AddParameter(P.Stun, AnimatorControllerParameterType.Bool);
            controller.AddParameter(P.Death, AnimatorControllerParameterType.Trigger);
            controller.AddParameter(P.Dead, AnimatorControllerParameterType.Bool);
            controller.AddParameter(P.Dashing, AnimatorControllerParameterType.Bool);
            controller.AddParameter(P.Healing, AnimatorControllerParameterType.Bool);
            controller.AddParameter(P.Reloading, AnimatorControllerParameterType.Bool);
            controller.AddParameter(P.Victory, AnimatorControllerParameterType.Bool);

            var map = new Dictionary<string, AnimatorState>();
            int baseIndex = 0, upperIndex = 0;
            foreach (var name in playerStates)
            {
                bool onUpper = IsUpperBody(name);
                int i = onUpper ? upperIndex++ : baseIndex++;
                var state = (onUpper ? upper : sm).AddState(name, new Vector3(300f + 220f * (i % 4), 60f + 90f * (i / 4), 0f));
                state.motion = clips[name];
                map[name] = state;
            }
            sm.defaultState = map[P.IdleState];
            upper.defaultState = map[P.ReloadState];

            // Any State, in priority order (the first that fires wins).
            FromAny(sm, map[P.DeathState], blockWhenDead: false).AddCondition(AnimatorConditionMode.If, 0f, P.Death);
            FromAny(sm, map[P.VictoryState]).AddCondition(AnimatorConditionMode.If, 0f, P.Victory);
            FromAny(sm, map[P.HitState]).AddCondition(AnimatorConditionMode.If, 0f, P.Hit);
            FromAny(sm, map[P.DashState]).AddCondition(AnimatorConditionMode.If, 0f, P.Dashing);
            foreach (CardShape shape in System.Enum.GetValues(typeof(CardShape)))
            {
                var t = FromAny(sm, map[P.SleightState(shape)]);
                t.canTransitionToSelf = true;
                t.AddCondition(AnimatorConditionMode.If, 0f, P.Sleight);
                t.AddCondition(AnimatorConditionMode.Equals, (int)shape, P.Shape);
                Link(map[P.SleightState(shape)], map[P.IdleState], exitTime: true);
            }
            foreach (CardShape shape in System.Enum.GetValues(typeof(CardShape)))
            {
                var t = FromAny(sm, map[P.AttackState(shape)]);
                t.canTransitionToSelf = true; // a card played during the last one's clip restarts it
                t.AddCondition(AnimatorConditionMode.If, 0f, P.Attack);
                t.AddCondition(AnimatorConditionMode.Equals, (int)shape, P.Shape);
                Link(map[P.AttackState(shape)], map[P.IdleState], exitTime: true);
            }

            Link(map[P.IdleState], map[P.RunState], exitTime: false)
                .AddCondition(AnimatorConditionMode.Greater, P.WalkThreshold, P.Speed);
            Link(map[P.RunState], map[P.IdleState], exitTime: false)
                .AddCondition(AnimatorConditionMode.Less, P.WalkThreshold, P.Speed);
            // A Lightning jolt stuns with no Hit trigger: the polled Stun bool starts the pose from Idle or Run.
            Link(map[P.IdleState], map[P.StunState], exitTime: false).AddCondition(AnimatorConditionMode.If, 0f, P.Stun);
            Link(map[P.RunState], map[P.StunState], exitTime: false).AddCondition(AnimatorConditionMode.If, 0f, P.Stun);
            Link(map[P.DashState], map[P.IdleState], exitTime: false).AddCondition(AnimatorConditionMode.IfNot, 0f, P.Dashing);
            Link(map[P.HitState], map[P.StunState], exitTime: true).AddCondition(AnimatorConditionMode.If, 0f, P.Stun);
            Link(map[P.HitState], map[P.IdleState], exitTime: true).AddCondition(AnimatorConditionMode.IfNot, 0f, P.Stun);
            Link(map[P.StunState], map[P.IdleState], exitTime: false).AddCondition(AnimatorConditionMode.IfNot, 0f, P.Stun);
            // Death and Victory have no way out: a new run's Revive rebinds the Animator (and clears Victory).

            Link(map[P.ReloadState], map[P.HealState], exitTime: false).AddCondition(AnimatorConditionMode.If, 0f, P.Healing);
            Link(map[P.HealState], map[P.ReloadState], exitTime: false).AddCondition(AnimatorConditionMode.IfNot, 0f, P.Healing);

            var layers = controller.layers;
            layers[P.UpperBodyLayer].name = UpperBodyLayerName;
            layers[P.UpperBodyLayer].blendingMode = AnimatorLayerBlendingMode.Override;
            layers[P.UpperBodyLayer].defaultWeight = 0f; // the bridge turns it on while healing or reloading
            layers[P.UpperBodyLayer].avatarMask = AssetDatabase.LoadAssetAtPath<AvatarMask>(UpperBodyMaskPath);
            controller.layers = layers;

            EditorUtility.SetDirty(controller);
            return controller;
        }

        /// <summary>
        /// Belfry's controller (docs/specs/m5.4c-belfry.md), rebuilt in place. Any State, in priority order: Death, Hit,
        /// Sleight, Swing, then the wind-up (Chime when Heavy, else WindUp, both posed by WindUpTime). The boss's own
        /// states are entered from Idle or Walk on BossState and left when it changes: SleightWindup (posed by
        /// BossStateTime), Rewind (the reload window) and Slump (Exhausted, or stunned). Entering them from Idle rather
        /// than Any State lets a Hit, Swing or Sleight clip finish first.
        /// </summary>
        public static AnimatorController BuildBelfryController(IReadOnlyDictionary<string, AnimationClip> clips)
        {
            StarterContentBuilder.EnsureFolder(AnimationFolder);
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(BelfryControllerPath);
            if (controller == null) controller = AnimatorController.CreateAnimatorControllerAtPath(BelfryControllerPath);
            var sm = controller.layers[0].stateMachine;
            Clear(controller, sm);

            controller.AddParameter(P.Speed, AnimatorControllerParameterType.Float);
            controller.AddParameter(P.WindUp, AnimatorControllerParameterType.Trigger);
            controller.AddParameter(P.WindingUp, AnimatorControllerParameterType.Bool);
            controller.AddParameter(P.WindUpTime, AnimatorControllerParameterType.Float);
            controller.AddParameter(P.Heavy, AnimatorControllerParameterType.Bool);
            controller.AddParameter(P.Swing, AnimatorControllerParameterType.Trigger);
            controller.AddParameter(P.Sleight, AnimatorControllerParameterType.Trigger);
            controller.AddParameter(P.Hit, AnimatorControllerParameterType.Trigger);
            controller.AddParameter(P.Stun, AnimatorControllerParameterType.Bool);
            controller.AddParameter(P.Death, AnimatorControllerParameterType.Trigger);
            controller.AddParameter(P.Dead, AnimatorControllerParameterType.Bool);
            controller.AddParameter(P.BossState, AnimatorControllerParameterType.Int);
            controller.AddParameter(P.BossStateTime, AnimatorControllerParameterType.Float);

            var map = new Dictionary<string, AnimatorState>();
            for (int i = 0; i < belfryStates.Length; i++)
            {
                var state = sm.AddState(belfryStates[i], new Vector3(300f + 220f * (i % 4), 60f + 90f * (i / 4), 0f));
                state.motion = clips[belfryStates[i]];
                map[belfryStates[i]] = state;
            }
            sm.defaultState = map[P.IdleState];

            foreach (var held in new[] { P.WindUpState, P.ChimeState })
            {
                map[held].timeParameterActive = true;
                map[held].timeParameter = P.WindUpTime;
            }
            map[P.SleightWindupState].timeParameterActive = true;
            map[P.SleightWindupState].timeParameter = P.BossStateTime;

            FromAny(sm, map[P.DeathState], blockWhenDead: false).AddCondition(AnimatorConditionMode.If, 0f, P.Death);
            FromAny(sm, map[P.HitState]).AddCondition(AnimatorConditionMode.If, 0f, P.Hit);
            FromAny(sm, map[P.BossSleightState]).AddCondition(AnimatorConditionMode.If, 0f, P.Sleight);
            FromAny(sm, map[P.SwingState]).AddCondition(AnimatorConditionMode.If, 0f, P.Swing);
            var chime = FromAny(sm, map[P.ChimeState]);
            chime.AddCondition(AnimatorConditionMode.If, 0f, P.WindUp);
            chime.AddCondition(AnimatorConditionMode.If, 0f, P.Heavy);
            var windUp = FromAny(sm, map[P.WindUpState]);
            windUp.AddCondition(AnimatorConditionMode.If, 0f, P.WindUp);
            windUp.AddCondition(AnimatorConditionMode.IfNot, 0f, P.Heavy);

            foreach (var from in new[] { map[P.IdleState], map[P.WalkState] })
            {
                Link(from, map[P.SleightWindupState], exitTime: false)
                    .AddCondition(AnimatorConditionMode.Equals, (int)Gameplay.BossState.SleightWindup, P.BossState);
                Link(from, map[P.RewindState], exitTime: false)
                    .AddCondition(AnimatorConditionMode.Equals, (int)Gameplay.BossState.ReloadWindow, P.BossState);
                Link(from, map[P.SlumpState], exitTime: false)
                    .AddCondition(AnimatorConditionMode.Equals, (int)Gameplay.BossState.Exhausted, P.BossState);
                Link(from, map[P.SlumpState], exitTime: false).AddCondition(AnimatorConditionMode.If, 0f, P.Stun);
            }
            Link(map[P.IdleState], map[P.WalkState], exitTime: false)
                .AddCondition(AnimatorConditionMode.Greater, P.WalkThreshold, P.Speed);
            Link(map[P.WalkState], map[P.IdleState], exitTime: false)
                .AddCondition(AnimatorConditionMode.Less, P.WalkThreshold, P.Speed);

            Link(map[P.SleightWindupState], map[P.IdleState], exitTime: false)
                .AddCondition(AnimatorConditionMode.NotEqual, (int)Gameplay.BossState.SleightWindup, P.BossState);
            Link(map[P.RewindState], map[P.IdleState], exitTime: false)
                .AddCondition(AnimatorConditionMode.NotEqual, (int)Gameplay.BossState.ReloadWindow, P.BossState);
            var slumpEnds = Link(map[P.SlumpState], map[P.IdleState], exitTime: false);
            slumpEnds.AddCondition(AnimatorConditionMode.NotEqual, (int)Gameplay.BossState.Exhausted, P.BossState);
            slumpEnds.AddCondition(AnimatorConditionMode.IfNot, 0f, P.Stun);
            // A cancelled telegraph drops the held pose; the one-shot clips go back to Idle (and from there to a boss state).
            Link(map[P.WindUpState], map[P.IdleState], exitTime: false).AddCondition(AnimatorConditionMode.IfNot, 0f, P.WindingUp);
            Link(map[P.ChimeState], map[P.IdleState], exitTime: false).AddCondition(AnimatorConditionMode.IfNot, 0f, P.WindingUp);
            Link(map[P.SwingState], map[P.IdleState], exitTime: true);
            Link(map[P.BossSleightState], map[P.IdleState], exitTime: true);
            Link(map[P.HitState], map[P.IdleState], exitTime: true);
            // Death has no way out: Revived rebinds the Animator.

            EditorUtility.SetDirty(controller);
            return controller;
        }

        /// <summary>
        /// The upper-body mask from <paramref name="model"/>'s hierarchy: every transform at or under
        /// <see cref="UpperBodyRootBone"/> on, everything else off. Saved at <see cref="UpperBodyMaskPath"/> (refilled in
        /// place, so its GUID stays). Null with no model, or a model without that bone: the layer stays unmasked.
        /// </summary>
        public static AvatarMask BuildUpperBodyMask(GameObject model)
        {
            if (model == null) return null;
            Transform spine = null;
            foreach (var t in model.GetComponentsInChildren<Transform>(true))
                if (t.name == UpperBodyRootBone) { spine = t; break; }
            if (spine == null) return null;

            var mask = AssetDatabase.LoadAssetAtPath<AvatarMask>(UpperBodyMaskPath);
            if (mask == null)
            {
                mask = new AvatarMask { name = "PlayerUpperBody" };
                AssetDatabase.CreateAsset(mask, UpperBodyMaskPath);
            }
            FillMask(mask, model.transform, spine);
            EditorUtility.SetDirty(mask);
            return mask;
        }

        /// <summary>Every transform under <paramref name="root"/> by path; on if it is <paramref name="from"/> or below it.</summary>
        public static void FillMask(AvatarMask mask, Transform root, Transform from)
        {
            var all = root.GetComponentsInChildren<Transform>(true);
            mask.transformCount = all.Length;
            for (int i = 0; i < all.Length; i++)
            {
                mask.SetTransformPath(i, AnimationUtility.CalculateTransformPath(all[i], root));
                mask.SetTransformActive(i, all[i] == from || all[i].IsChildOf(from));
            }
        }

        private static void SetUpperBodyMask(AnimatorController controller, AvatarMask mask)
        {
            if (controller == null || controller.layers.Length <= P.UpperBodyLayer) return;
            var layers = controller.layers;
            layers[P.UpperBodyLayer].avatarMask = mask;
            controller.layers = layers;
            EditorUtility.SetDirty(controller);
        }

        private static void ClearStates(AnimatorStateMachine sm)
        {
            foreach (var t in sm.anyStateTransitions) sm.RemoveAnyStateTransition(t);
            foreach (var t in sm.entryTransitions) sm.RemoveEntryTransition(t);
            foreach (var s in sm.states) sm.RemoveState(s.state);
            foreach (var m in sm.stateMachines) sm.RemoveStateMachine(m.stateMachine);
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
