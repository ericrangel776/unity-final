using UnityEditor;
using UnityEngine;

namespace DeckArpg.Editor
{
    /// <summary>
    /// Import rules for Blender art (docs/design/art-direction.md).
    /// <list type="bullet">
    /// <item>Textures under <c>Art/Textures</c> are point-sampled with no mipmaps, so texels stay crisp at about 240
    /// lines. They are capped at 128 px, and prop textures (<c>Art/Textures/Props</c>) at 64 px.</item>
    /// <item>Models under <c>Art/Models</c> skip cameras and lights. Their materials are remapped to committed
    /// <c>.mat</c> assets by <see cref="ArtMaterialBinder"/>.</item>
    /// </list>
    /// </summary>
    public class ArtImportRules : AssetPostprocessor
    {
        public const string TextureRoot = "Assets/_Project/Art/Textures/";
        public const string ModelRoot = "Assets/_Project/Art/Models/";
        public const string MaterialRoot = "Assets/_Project/Art/Materials/";
        public const string PropRoot = ModelRoot + "Props/";
        public const string PropTextureRoot = TextureRoot + "Props/";
        public const int MaxTextureSize = 128;
        public const int MaxPropTextureSize = 64;

        // Bump to reimport after changing a rule. Unity then reimports every texture and model in the project,
        // packages included (about 15 s), so bump it rarely.
        public override uint GetVersion() => 4;

        private void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(TextureRoot)) return;
            var importer = (TextureImporter)assetImporter;
            importer.filterMode = FilterMode.Point;
            importer.mipmapEnabled = false;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.maxTextureSize = assetPath.StartsWith(PropTextureRoot) ? MaxPropTextureSize : MaxTextureSize;
        }

        private void OnPreprocessModel()
        {
            if (!assetPath.StartsWith(ModelRoot)) return;
            var importer = (ModelImporter)assetImporter;
            importer.importCameras = false;
            importer.importLights = false;
            importer.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
            if (assetPath.StartsWith(PropRoot))
            {
                importer.animationType = ModelImporterAnimationType.None;
                importer.importAnimation = false;
            }
        }
    }
}
