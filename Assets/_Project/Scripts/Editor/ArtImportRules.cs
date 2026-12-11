using System.IO;
using UnityEditor;
using UnityEngine;

namespace DeckArpg.Editor
{
    /// <summary>
    /// Import rules for Blender art (docs/design/art-direction.md).
    /// <list type="bullet">
    /// <item>Textures under <c>Art/Textures</c> are point-sampled with no mipmaps, so texels stay crisp at about 240
    /// lines. They are capped at 128 px, prop and accessory textures (<c>Art/Textures/Props</c>,
    /// <c>Art/Textures/Accessories</c>) at 64 px, and the player's and the boss's atlases
    /// (<c>Art/Textures/Characters/nico.png</c>, docs/specs/m5.4b-nico.md; <c>belfry.png</c>,
    /// docs/specs/m5.4c-belfry.md) at 256 px, and the FX atlas (<c>Art/Textures/FX</c>, docs/specs/m5.6-vfx-restyle.md)
    /// at 512 px, clamped.</item>
    /// <item>Models under <c>Art/Models</c> skip cameras and lights. Their materials are remapped to committed
    /// <c>.mat</c> assets by <see cref="ArtMaterialBinder"/>.</item>
    /// <item>Characters (<c>Art/Models/Characters</c>, docs/specs/m5.3-pipeline-pilot.md) import as a Generic rig with
    /// their own avatar, no root motion and no animation compression. Clips are named after the Blender action and
    /// only Idle and Walk loop (plus the player's and Belfry's own looping clips). Every key gets constant tangents, so the stepped poses hold exactly until the next key.
    /// Front is -Y in Blender and +Z in Unity, as for props. Unity's axis bake stays off: on an armature it turns the
    /// character to face -Z (found with a 2-bone probe, docs/specs/m5.3-pipeline-pilot.md).</item>
    /// <item>Fonts under <c>Art/Fonts</c> (docs/specs/m5.9-ui-brand.md) are pixel fonts: dynamic, rendered as Hinted
    /// Raster (no anti-aliasing), so each font pixel stays a hard square at the integer UI scale.</item>
    /// <item>UI sprites under <c>Art/Textures/UI</c> (docs/specs/m5.9-ui-brand.md) import as single sprites, clamped, with
    /// the 9-slice border that <c>ArtSource/tools/build_ui_atlas.py</c> writes to <c>ui_sprites.json</c> next to
    /// them.</item>
    /// <item>Elite accessories (<c>Art/Models/Accessories</c>, docs/specs/m5.4a-misprints.md) are static models, imported
    /// like props: no rig, no animation. They are attached to a character's bone at runtime.</item>
    /// </list>
    /// </summary>
    public class ArtImportRules : AssetPostprocessor
    {
        public const string TextureRoot = "Assets/_Project/Art/Textures/";
        public const string ModelRoot = "Assets/_Project/Art/Models/";
        public const string MaterialRoot = "Assets/_Project/Art/Materials/";
        public const string PropRoot = ModelRoot + "Props/";
        /// <summary>The M5.5 room kit and dressing (docs/specs/m5.5-environment.md): static, textures at 128 px.</summary>
        public const string EnvironmentRoot = ModelRoot + "Environment/";
        public const string EnvironmentTextureRoot = TextureRoot + "Environment/";
        public const string PropTextureRoot = TextureRoot + "Props/";
        public const string CharacterRoot = ModelRoot + "Characters/";
        public const string AccessoryRoot = ModelRoot + "Accessories/";
        public const string AccessoryTextureRoot = TextureRoot + "Accessories/";
        public const int MaxTextureSize = 128;
        public const int MaxPropTextureSize = 64;
        /// <summary>UI sprites import at their authored size: the wordmark is 199 px wide, and a capped import would
        /// smooth it down (M5.9).</summary>
        public const int MaxUiTextureSize = 512;
        public const string PlayerTexturePath = TextureRoot + "Characters/nico.png";
        public const int MaxPlayerTextureSize = 256;
        public const string BossTexturePath = TextureRoot + "Characters/belfry.png";
        /// <summary>The M5.6 FX atlas (docs/specs/m5.6-vfx-restyle.md): one 512 px sheet, clamped.</summary>
        public const string FxTextureRoot = TextureRoot + "FX/";
        public const int MaxFxTextureSize = 512;
        /// <summary>The M5.9 UI fonts (docs/specs/m5.9-ui-brand.md), one folder per font with its licence.</summary>
        public const string FontRoot = "Assets/_Project/Art/Fonts/";
        /// <summary>The M5.9 UI frame kit and icons, drawn at 1x by build_ui_atlas.py.</summary>
        public const string UiTextureRoot = TextureRoot + "UI/";
        public const string UiSpriteIndexFile = "ui_sprites.json";
        /// <summary>Sprite pixels per unit; with the canvas's 100 reference pixels per unit, an image's
        /// pixelsPerUnitMultiplier of 1/3 draws one sprite pixel as one UI pixel (3 reference units).</summary>
        public const float UiSpritePixelsPerUnit = 100f;

        public static bool IsUiTexture(string path) => path.StartsWith(UiTextureRoot);

        [System.Serializable] private sealed class UiSpriteEntry { public string name; public int[] border; public bool tiled; }
        [System.Serializable] private sealed class UiSpriteIndex { public UiSpriteEntry[] sprites; }

        /// <summary>
        /// The 9-slice border (left, bottom, right, top) of the UI sprite named <paramref name="spriteName"/> in a
        /// ui_sprites.json text, or zero when it isn't listed.
        /// </summary>
        public static Vector4 UiSpriteBorder(string indexJson, string spriteName)
        {
            var index = string.IsNullOrEmpty(indexJson) ? null : JsonUtility.FromJson<UiSpriteIndex>(indexJson);
            if (index?.sprites == null) return Vector4.zero;
            foreach (var s in index.sprites)
                if (s != null && s.name == spriteName && s.border != null && s.border.Length == 4)
                    return new Vector4(s.border[0], s.border[1], s.border[2], s.border[3]);
            return Vector4.zero;
        }

        // Bump to reimport after changing a rule. Unity then reimports every texture and model in the project,
        // packages included (about 15 s), so bump it rarely.
        public override uint GetVersion() => 11;

        public static bool IsFxTexture(string path) => path.StartsWith(FxTextureRoot);
        /// <summary>The tiling line dash next to the FX atlas: it repeats along lines, so it wraps instead of clamping.</summary>
        public const string FxLineDashFile = "fx_line_dash.png";

        public static bool IsCharacter(string path) => path.StartsWith(CharacterRoot);
        public static bool IsAccessory(string path) => path.StartsWith(AccessoryRoot);

        /// <summary>A model imported without a rig or animation: props, the room kit and Elite accessories.</summary>
        public static bool IsStaticModel(string path) =>
            path.StartsWith(PropRoot) || path.StartsWith(EnvironmentRoot) || IsAccessory(path);

        /// <summary>The import size cap of a texture under <see cref="TextureRoot"/>.</summary>
        public static int MaxTextureSizeFor(string path)
        {
            if (path == PlayerTexturePath || path == BossTexturePath) return MaxPlayerTextureSize;
            if (IsFxTexture(path)) return MaxFxTextureSize;
            if (IsUiTexture(path)) return MaxUiTextureSize;
            return path.StartsWith(PropTextureRoot) || path.StartsWith(AccessoryTextureRoot) ? MaxPropTextureSize : MaxTextureSize;
        }

        /// <summary>Blender names FBX takes "Armature|Action"; the clip keeps the action's name.</summary>
        public static string ClipName(string takeName)
        {
            if (string.IsNullOrEmpty(takeName)) return takeName;
            int bar = takeName.LastIndexOf('|');
            return bar < 0 ? takeName : takeName.Substring(bar + 1);
        }

        /// <summary>An enemy's Idle and Walk, the player's Idle, Run, Stun and Reload (docs/specs/m5.4b-nico.md) and
        /// Belfry's Slump and Rewind (docs/specs/m5.4c-belfry.md).</summary>
        public static bool IsLoopingClip(string clipName) =>
            CharacterAnimatorBuilder.IsLooping(clipName) || CharacterAnimatorBuilder.IsPlayerLooping(clipName)
            || CharacterAnimatorBuilder.IsBelfryLooping(clipName);

        private void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(TextureRoot)) return;
            var importer = (TextureImporter)assetImporter;
            importer.filterMode = FilterMode.Point;
            importer.mipmapEnabled = false;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.maxTextureSize = MaxTextureSizeFor(assetPath);
            if (IsFxTexture(assetPath))
            {
                // Frames sit 1 px apart: clamp so no frame samples its neighbour, and keep the alpha as authored.
                importer.wrapMode = assetPath.EndsWith(FxLineDashFile) ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
                importer.alphaIsTransparency = true;
                importer.npotScale = TextureImporterNPOTScale.None;
            }
            if (IsUiTexture(assetPath)) PreprocessUiSprite(importer);
        }

        private void PreprocessUiSprite(TextureImporter importer)
        {
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = UiSpritePixelsPerUnit;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.alphaIsTransparency = true;
            importer.npotScale = TextureImporterNPOTScale.None;
            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.spriteMeshType = SpriteMeshType.FullRect; // sliced and tiled images need the full rect
            settings.spriteGenerateFallbackPhysicsShape = false;
            importer.SetTextureSettings(settings);
            string index = Path.Combine(Path.GetDirectoryName(assetPath) ?? "", UiSpriteIndexFile);
            string json = File.Exists(index) ? File.ReadAllText(index) : null;
            importer.spriteBorder = UiSpriteBorder(json, Path.GetFileNameWithoutExtension(assetPath));
        }

        private void OnPreprocessAsset()
        {
            if (!assetPath.StartsWith(FontRoot) || !(assetImporter is TrueTypeFontImporter font)) return;
            font.fontTextureCase = FontTextureCase.Dynamic;
            font.fontRenderingMode = FontRenderingMode.HintedRaster;
            font.includeFontData = true;
        }

        private void OnPreprocessModel()
        {
            if (!assetPath.StartsWith(ModelRoot)) return;
            var importer = (ModelImporter)assetImporter;
            importer.importCameras = false;
            importer.importLights = false;
            importer.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
            if (IsStaticModel(assetPath))
            {
                importer.animationType = ModelImporterAnimationType.None;
                importer.importAnimation = false;
            }
            else if (IsCharacter(assetPath))
            {
                importer.animationType = ModelImporterAnimationType.Generic;
                importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                importer.importAnimation = true;
                importer.animationCompression = ModelImporterAnimationCompression.Off;
                importer.importBlendShapes = false;
                importer.importVisibility = false;
                importer.importConstraints = false;
                importer.addCollider = false;
                importer.optimizeGameObjects = false; // M5.4 hangs weapons off the hand bones
                // Unity's own axis bake turns a Blender armature to face -Z. Without it the FBX root stays identity
                // (the axis change sits on the Armature node, undone by the root bone) and -Y in Blender faces +Z.
                importer.bakeAxisConversion = false;
                importer.motionNodeName = "";
            }
        }

        private void OnPreprocessAnimation()
        {
            if (!IsCharacter(assetPath)) return;
            var importer = (ModelImporter)assetImporter;
            var clips = importer.defaultClipAnimations;
            foreach (var clip in clips)
            {
                clip.name = ClipName(clip.takeName);
                clip.loopTime = IsLoopingClip(clip.name);
                // In-place clips: keep the root where the code puts it.
                clip.lockRootRotation = true;
                clip.lockRootHeightY = false;
                clip.lockRootPositionXZ = true;
                clip.keepOriginalOrientation = true;
                clip.keepOriginalPositionY = true;
                clip.keepOriginalPositionXZ = true;
            }
            importer.clipAnimations = clips;
        }

        /// <summary>Stepped keys (docs/design/art-direction.md): every key holds its value until the next one.</summary>
        private void OnPostprocessAnimation(GameObject root, AnimationClip clip)
        {
            if (!IsCharacter(assetPath)) return;
            MakeStepped(clip);
        }

        public static void MakeStepped(AnimationClip clip)
        {
            foreach (var binding in AnimationUtility.GetCurveBindings(clip))
            {
                var curve = AnimationUtility.GetEditorCurve(clip, binding);
                if (curve == null) continue;
                for (int i = 0; i < curve.length; i++)
                {
                    AnimationUtility.SetKeyLeftTangentMode(curve, i, AnimationUtility.TangentMode.Constant);
                    AnimationUtility.SetKeyRightTangentMode(curve, i, AnimationUtility.TangentMode.Constant);
                }
                AnimationUtility.SetEditorCurve(clip, binding, curve);
            }
        }
    }
}
