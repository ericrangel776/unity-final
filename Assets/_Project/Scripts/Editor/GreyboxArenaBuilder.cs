using System.Collections.Generic;
using System.Linq;
using DeckArpg.Core;
using DeckArpg.Gameplay;
using DeckArpg.UI;
using Unity.Cinemachine;
using Unity.Cinemachine.TargetTracking;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace DeckArpg.Editor
{
    /// <summary>
    /// Generates the M1 greybox arena (scene, prefabs, materials) from code so it is reproducible
    /// and can run in batchmode: -executeMethod DeckArpg.Editor.GreyboxArenaBuilder.Build
    /// Rebuilding overwrites the scene, prefabs and materials it owns (not the card assets).
    /// </summary>
    public static class GreyboxArenaBuilder
    {
        public const string ScenePath = "Assets/_Project/Scenes/M1_Arena.unity";
        public const string RunScenePath = "Assets/_Project/Scenes/M3_Run.unity";
        public const string PrefabFolder = "Assets/_Project/Prefabs";
        public const string MaterialFolder = "Assets/_Project/Art/Materials";
        public const string PlayerPrefabPath = PrefabFolder + "/Player.prefab";
        public const string DummyPrefabPath = PrefabFolder + "/TrainingDummy.prefab";
        public const string CharacterModelsPath = "Assets/_Project/ScriptableObjects/CharacterModels.asset";

        private const float ArenaHalfSize = 12f;
        private static readonly Quaternion IsoRotation = Quaternion.Euler(50f, 45f, 0f);
        private const float CameraDistance = 22f;
        public const float DummyParryWindow = 0.3f;
        /// <summary>Player flinch is shorter than the dummy's default so getting hit stays fair.</summary>
        public const float PlayerHitFlinch = 0.15f;

        private static readonly Color FloorColor = new Color(0.32f, 0.34f, 0.38f);
        private static readonly Color WallColor = new Color(0.2f, 0.21f, 0.25f);
        /// <summary>Character outline: the Misprints' ink (docs/design/art-direction.md), 1 DS pixel wide.</summary>
        public static readonly Color OutlineColor = RoomPalette.Hex(0x2A2238);
        public const float OutlinePixels = 1f;
        public const string BlobMaterialName = "BlobShadow";

        [MenuItem("DeckArpg/Build M1 Arena")]
        public static void Build()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var playerDeck = StarterContentBuilder.BuildPlayerStarterDeck();
            var dummyDeck = StarterContentBuilder.BuildDummyDeck();

            StarterContentBuilder.EnsureFolder(PrefabFolder);
            StarterContentBuilder.EnsureFolder(MaterialFolder);
            StarterContentBuilder.EnsureFolder("Assets/_Project/Scenes");

            var floorMat = GetOrCreateMaterial("Floor", FloorColor);
            var wallMat = GetOrCreateMaterial("Wall", WallColor);
            var playerMat = GetOrCreateMaterial("Player", new Color(0.25f, 0.55f, 0.95f), OutlinePixels);
            var enemyMat = GetOrCreateMaterial("Enemy", new Color(0.85f, 0.3f, 0.25f), OutlinePixels);
            var accentMat = GetOrCreateMaterial("Accent", new Color(0.95f, 0.95f, 0.95f), OutlinePixels);

            var playerPrefab = BuildPlayerPrefab(playerDeck, playerMat, accentMat);
            var dummyPrefab = BuildDummyPrefab(dummyDeck, enemyMat, accentMat);

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            BuildEnvironment(floorMat, wallMat);

            var player = (GameObject)PrefabUtility.InstantiatePrefab(playerPrefab, scene);
            player.transform.position = new Vector3(0f, 0f, -4f);
            var dummy = (GameObject)PrefabUtility.InstantiatePrefab(dummyPrefab, scene);
            dummy.transform.position = new Vector3(0f, 0f, 4f);
            dummy.transform.rotation = Quaternion.Euler(0f, 180f, 0f);

            BuildCameras(player.transform);
            BuildClashFx();

            BuildHud();

            EditorSceneManager.SaveScene(scene, ScenePath);
            ApplyBuildOrder();
            AssetDatabase.SaveAssets();
            Debug.Log($"M1 arena built: {ScenePath}");
        }

        /// <summary>
        /// The M3 run scene: same arena, cameras, FX and HUD, no fixed dummy; a <see cref="RunDirector"/> spawns
        /// each room's enemies from <see cref="RunContent"/>. Reuses the M1 prefabs (builds them if missing).
        /// </summary>
        [MenuItem("DeckArpg/Build M3 Run Scene")]
        public static void BuildRunScene()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            if (AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefabPath) == null ||
                AssetDatabase.LoadAssetAtPath<GameObject>(DummyPrefabPath) == null)
                Build();
            var playerPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefabPath);
            var dummyPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(DummyPrefabPath);
            StarterContentBuilder.BuildRunContent();

            var floorMat = GetOrCreateMaterial("Floor", FloorColor);
            var wallMat = GetOrCreateMaterial("Wall", WallColor);

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            BuildEnvironment(floorMat, wallMat);

            var player = (GameObject)PrefabUtility.InstantiatePrefab(playerPrefab, scene);
            player.transform.position = new Vector3(0f, 0f, -6f);

            BuildCameras(player.transform);
            BuildClashFx();
            BuildHud();

            // Load after NewScene: switching scenes unloads assets loaded earlier, leaving a dead reference.
            var content = AssetDatabase.LoadAssetAtPath<RunContent>(StarterContentBuilder.RunContentPath);
            var director = new GameObject("RunDirector").AddComponent<RunDirector>();
            director.gameObject.AddComponent<RoomAtmosphere>(); // per-room fog (docs/specs/m5.2-ds-lookdev.md)
            var so = new SerializedObject(director);
            so.FindProperty("content").objectReferenceValue = content;
            so.FindProperty("enemyPrefab").objectReferenceValue = dummyPrefab.GetComponent<TrainingDummyEnemy>();
            so.FindProperty("player").objectReferenceValue = player.GetComponent<PlayerCombatInput>();
            so.FindProperty("models").objectReferenceValue = GetOrCreateCharacterModels();
            so.ApplyModifiedPropertiesWithoutUndo();
            BuildRunUi(director);

            EditorSceneManager.SaveScene(scene, RunScenePath);
            ApplyBuildOrder();
            AssetDatabase.SaveAssets();
            Debug.Log($"M3 run scene built: {RunScenePath}");
        }

        /// <summary>Run screens + HUD strip (docs/specs/m3-ui.md). The EventSystem is created at runtime by RunScreens.</summary>
        private static void BuildRunUi(RunDirector director)
        {
            var ui = new GameObject("RunUI");
            var screens = ui.AddComponent<RunScreens>();
            var strip = ui.AddComponent<RunHudStripView>();
            var bossHud = ui.AddComponent<BossHudView>();
            // Screens on the RunUI object are attached by RunScreens.Awake.
            ui.AddComponent<DoorChoiceView>();
            ui.AddComponent<RewardView>();
            ui.AddComponent<ShopView>();
            ui.AddComponent<ForgeView>();
            ui.AddComponent<RestView>();
            ui.AddComponent<RunEndView>();
            foreach (Object view in new Object[] { screens, strip, bossHud })
            {
                var so = new SerializedObject(view);
                so.FindProperty("director").objectReferenceValue = director;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        private static void BuildHud()
        {
            var hud = new GameObject("HUD");
            hud.AddComponent<HandHudView>();
            hud.AddComponent<DrawQueueStripView>();
            hud.AddComponent<ClashFeedbackView>();
            hud.AddComponent<CardShatterView>();
            hud.AddComponent<DeadlockView>();
            hud.AddComponent<StockView>();
            hud.AddComponent<ReloadBarView>();
            hud.AddComponent<SpeedLinesView>();
            hud.AddComponent<DamageNumberView>();
            new GameObject("Audio").AddComponent<AudioService>();
        }

        private static void BuildEnvironment(Material floorMat, Material wallMat)
        {
            var lightGo = new GameObject("Directional Light");
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.2f;
            light.shadows = LightShadows.None; // DS look: blob shadows instead (docs/specs/m5.2-ds-lookdev.md)
            lightGo.transform.rotation = Quaternion.Euler(55f, -30f, 0f);
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.55f, 0.6f, 0.7f);
            RenderSettings.ambientEquatorColor = new Color(0.35f, 0.37f, 0.42f);
            RenderSettings.ambientGroundColor = new Color(0.2f, 0.2f, 0.22f);
            // Saved with linear fog on: the scene shows it before a room sets its own, and builds keep the variants.
            RoomAtmosphere.ApplyToScene(RoomPalette.Default, null);

            var floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
            floor.name = "Floor";
            floor.transform.localScale = new Vector3(ArenaHalfSize * 0.2f, 1f, ArenaHalfSize * 0.2f);
            floor.GetComponent<Renderer>().sharedMaterial = floorMat;
            floor.isStatic = true;

            var walls = new GameObject("Walls").transform;
            float len = ArenaHalfSize * 2f + 1f;
            CreateWall(walls, "North", new Vector3(0f, 1f, ArenaHalfSize), new Vector3(len, 2f, 1f), wallMat);
            CreateWall(walls, "South", new Vector3(0f, 1f, -ArenaHalfSize), new Vector3(len, 2f, 1f), wallMat);
            CreateWall(walls, "East", new Vector3(ArenaHalfSize, 1f, 0f), new Vector3(1f, 2f, len), wallMat);
            CreateWall(walls, "West", new Vector3(-ArenaHalfSize, 1f, 0f), new Vector3(1f, 2f, len), wallMat);
        }

        private static void CreateWall(Transform parent, string name, Vector3 position, Vector3 scale, Material mat)
        {
            var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            wall.name = name;
            wall.transform.SetParent(parent, false);
            wall.transform.position = position;
            wall.transform.localScale = scale;
            wall.GetComponent<Renderer>().sharedMaterial = mat;
            wall.isStatic = true;
        }

        private static void BuildCameras(Transform followTarget)
        {
            var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = RoomPalette.Default.Fog;
            cam.fieldOfView = 30f;
            camGo.AddComponent<RetroLook>(); // low-res render, snap and 6-bit colour (docs/specs/m5.2-ds-lookdev.md)
            camGo.AddComponent<AudioListener>();
            camGo.AddComponent<CinemachineBrain>();
            var offset = IsoRotation * (Vector3.back * CameraDistance);
            camGo.transform.SetPositionAndRotation(followTarget.position + offset, IsoRotation);

            // Fixed isometric angle: world-space follow offset and no aim component, so rotation never changes.
            var vcamGo = new GameObject("CM Iso Camera");
            vcamGo.transform.SetPositionAndRotation(camGo.transform.position, IsoRotation);
            var vcam = vcamGo.AddComponent<CinemachineCamera>();
            vcam.Follow = followTarget;
            var lens = vcam.Lens;
            lens.FieldOfView = 30f;
            vcam.Lens = lens;
            var follow = vcamGo.AddComponent<CinemachineFollow>();
            follow.FollowOffset = offset;
            var tracker = follow.TrackerSettings;
            tracker.BindingMode = BindingMode.WorldSpace;
            tracker.PositionDamping = new Vector3(0.4f, 0.4f, 0.4f);
            follow.TrackerSettings = tracker;
            // Receives clash camera shake from ClashImpactFx's impulse source.
            vcamGo.AddComponent<CinemachineImpulseListener>();
            // Zooms in on Card Breaks and eases back out after the freeze.
            vcamGo.AddComponent<CameraPunch>();
        }

        private static GameObject BuildPlayerPrefab(List<CardData> deck, Material bodyMat, Material accentMat)
        {
            var root = CreateCharacterRoot("Player", bodyMat, accentMat);
            root.tag = "Player";
            var status = root.AddComponent<CombatantStatus>();
            status.Team = Team.Player;
            status.HitFlinchSeconds = PlayerHitFlinch;
            root.AddComponent<HitFlash>();
            root.AddComponent<CombatActionController>();
            var deckManager = root.AddComponent<DeckRuntimeManager>();
            AssignDeck(deckManager, deck);
            root.AddComponent<PlayerMotor>();
            root.AddComponent<PlayerCombatInput>();
            root.AddComponent<ElementStatusEffects>();
            root.AddComponent<ElementStatusFx>();
            root.AddComponent<HealChannel>();
            root.AddComponent<HealChannelFx>();
            return SavePrefab(root, PlayerPrefabPath);
        }

        private static GameObject BuildDummyPrefab(List<CardData> deck, Material bodyMat, Material accentMat)
        {
            var root = CreateCharacterRoot("TrainingDummy", bodyMat, accentMat);
            var status = root.AddComponent<CombatantStatus>();
            status.Team = Team.Enemy;
            SetInt(status, "maxHp", 60);
            root.AddComponent<HitFlash>();
            // Windup between the swing activating and it hurting: the window to answer with a 0-Parry.
            root.AddComponent<CombatActionController>().BodyHitDelay = DummyParryWindow;
            var deckManager = root.AddComponent<DeckRuntimeManager>();
            AssignDeck(deckManager, deck);
            root.AddComponent<TrainingDummyEnemy>();
            root.AddComponent<EnemyTelegraphView>();
            root.AddComponent<DeathPop>().ParticleMaterial = GetOrCreateSparkMaterial();
            root.AddComponent<ElementStatusEffects>();
            root.AddComponent<ElementStatusFx>();
            return SavePrefab(root, DummyPrefabPath);
        }

        private static GameObject CreateCharacterRoot(string name, Material bodyMat, Material accentMat)
        {
            var root = new GameObject(name);
            var cc = root.AddComponent<CharacterController>();
            cc.center = new Vector3(0f, 1f, 0f);
            cc.height = 2f;
            cc.radius = 0.45f;
            // Default 0.001 silently drops small per-frame moves at high frame rates (slow walkers stall).
            cc.minMoveDistance = 0f;

            var body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            body.name = "Body";
            Object.DestroyImmediate(body.GetComponent<Collider>());
            body.transform.SetParent(root.transform, false);
            body.transform.localPosition = new Vector3(0f, 1f, 0f);
            body.GetComponent<Renderer>().sharedMaterial = bodyMat;

            // "Nose" shows facing direction in the greybox.
            var nose = GameObject.CreatePrimitive(PrimitiveType.Cube);
            nose.name = "Facing";
            Object.DestroyImmediate(nose.GetComponent<Collider>());
            nose.transform.SetParent(root.transform, false);
            nose.transform.localPosition = new Vector3(0f, 1.4f, 0.45f);
            nose.transform.localScale = new Vector3(0.3f, 0.2f, 0.3f);
            nose.GetComponent<Renderer>().sharedMaterial = accentMat;

            // An authored model replaces these two when the character spawns (docs/specs/m5.3-pipeline-pilot.md).
            root.AddComponent<CharacterModelSlot>().SetGreybox(body, nose);

            // Last child: tests and lookups that read the first renderer still find the body.
            BlobShadow.Create(root.transform, GetOrCreateBlobMaterial());
            return root;
        }

        /// <summary>
        /// The run's enemy model set (docs/specs/m5.3-pipeline-pilot.md). Created empty (all greybox); the character
        /// animator builder fills it once a model is imported. An existing asset is kept as it is.
        /// </summary>
        public static CharacterModelSet GetOrCreateCharacterModels()
        {
            var set = AssetDatabase.LoadAssetAtPath<CharacterModelSet>(CharacterModelsPath);
            if (set != null) return set;
            StarterContentBuilder.EnsureFolder(CharacterModelsPath.Substring(0, CharacterModelsPath.LastIndexOf('/')));
            set = ScriptableObject.CreateInstance<CharacterModelSet>();
            AssetDatabase.CreateAsset(set, CharacterModelsPath);
            return set;
        }

        private static void AssignDeck(DeckRuntimeManager manager, List<CardData> deck)
        {
            var so = new SerializedObject(manager);
            var list = so.FindProperty("startingDeck");
            list.arraySize = deck.Count;
            for (int i = 0; i < deck.Count; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = deck[i];
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetInt(Object target, string field, int value)
        {
            var so = new SerializedObject(target);
            so.FindProperty(field).intValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static GameObject SavePrefab(GameObject root, string path)
        {
            var prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
            return prefab;
        }

        /// <summary>
        /// A DS Lit material (docs/specs/m5.2-ds-lookdev.md). An existing .mat on another shader is switched in place, so
        /// its GUID and every reference to it survive; its old keywords are cleared.
        /// </summary>
        private static Material GetOrCreateMaterial(string name, Color color, float outlinePixels = 0f)
        {
            string path = $"{MaterialFolder}/{name}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(DsShaders.Lit);
                AssetDatabase.CreateAsset(mat, path);
            }
            else if (mat.shader.name != DsShaders.LitName)
            {
                mat.shader = DsShaders.Lit;
                mat.shaderKeywords = new string[0];
            }
            mat.SetColor(DsShaders.BaseColorId, color);
            mat.SetFloat(DsShaders.VertexColorWeightId, 0f); // primitives carry no vertex colours
            DsShaders.ConfigureOutline(mat, outlinePixels, OutlineColor);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        /// <summary>The blob shadow's disc texture and DS Unlit material, saved as assets so builds keep them.</summary>
        private static Material GetOrCreateBlobMaterial()
        {
            string texPath = $"{MaterialFolder}/BlobShadowDisc.asset";
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
            if (tex == null)
            {
                tex = BlobShadow.CreateTexture();
                AssetDatabase.CreateAsset(tex, texPath);
            }

            string path = $"{MaterialFolder}/{BlobMaterialName}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = BlobShadow.CreateMaterial(tex);
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.mainTexture = tex;
            mat.color = BlobShadow.ShadowColor;
            DsShaders.ConfigureTransparent(mat);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        /// <summary>Additive particle material + soft-dot texture saved as assets so builds keep them.</summary>
        private static Material GetOrCreateSparkMaterial()
        {
            string texPath = $"{MaterialFolder}/ClashSparkDot.asset";
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
            if (tex == null)
            {
                tex = ParticleFx.CreateSoftDotTexture();
                AssetDatabase.CreateAsset(tex, texPath);
            }

            string path = $"{MaterialFolder}/ClashSpark.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
                AssetDatabase.CreateAsset(mat, path);
            }
            ParticleFx.ConfigureAdditive(mat, tex);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static void BuildClashFx()
        {
            var fx = new GameObject("ClashFx");
            fx.AddComponent<HitStop>();
            fx.AddComponent<DeadlockController>(); // equal-value clashes become the timing-ring tie-break
            fx.AddComponent<ClashImpactFx>().ParticleMaterial = GetOrCreateSparkMaterial();
            // Own child: a second impulse source on ClashFx would be ambiguous for ClashImpactFx's GetComponent.
            var hitFx = new GameObject("HitFx");
            hitFx.transform.SetParent(fx.transform, false);
            hitFx.AddComponent<HitImpactFx>().ParticleMaterial = GetOrCreateSparkMaterial();
            // Burn/chill/chain on hits and the same-element finisher (docs/specs/element-mechanics.md).
            new GameObject("ElementSystem").AddComponent<ElementSystem>();
        }

        /// <summary>Build scene order (docs/specs/m3-smoke-test.md): the run first, then the M1 arena. Only scenes that exist are listed.</summary>
        public static readonly string[] BuildOrder = { RunScenePath, ScenePath };

        /// <summary>Rewrites Build Settings to <see cref="BuildOrder"/>, so rebuilding either scene keeps the order.</summary>
        [MenuItem("DeckArpg/Apply Build Scene Order")]
        public static void ApplyBuildOrder()
        {
            EditorBuildSettings.scenes = BuildOrder
                .Where(path => AssetDatabase.LoadAssetAtPath<SceneAsset>(path) != null)
                .Select(path => new EditorBuildSettingsScene(path, true))
                .ToArray();
        }
    }
}
