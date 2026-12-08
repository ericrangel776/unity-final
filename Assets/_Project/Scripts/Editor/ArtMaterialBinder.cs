using System.Collections.Generic;
using System.IO;
using System.Linq;
using DeckArpg.Gameplay;
using UnityEditor;
using UnityEngine;

namespace DeckArpg.Editor
{
    /// <summary>
    /// Gives every Blender model under <c>Art/Models</c> committed materials. Each FBX material <c>m</c> in
    /// <c>Art/Models/&lt;sub&gt;/</c> is remapped (saved in the .fbx.meta) to <c>Art/Materials/&lt;sub&gt;/m.mat</c>. If that
    /// material is missing, it is created as DS Lit (no outline) with <c>Art/Textures/&lt;sub&gt;/m.png</c> as its base
    /// map. Existing materials are never overwritten, so tuning made by hand stays; <see cref="MigrateToDsLit"/> moves
    /// materials made before M5.2 from URP Lit to DS Lit.
    /// Run it after adding a model:
    /// <c>Unity -batchmode -executeMethod DeckArpg.Editor.ArtMaterialBinder.BindAll -quit</c>.
    /// Re-exporting an FBX under the same name keeps the remap.
    /// </summary>
    public static class ArtMaterialBinder
    {
        private const string UrpLitShader = "Universal Render Pipeline/Lit";

        [MenuItem("DeckArpg/Art/Bind Model Materials")]
        public static void BindAll()
        {
            string root = ArtImportRules.ModelRoot.TrimEnd('/');
            if (!AssetDatabase.IsValidFolder(root)) return;
            int changed = AssetDatabase.FindAssets("t:Model", new[] { root })
                .Select(AssetDatabase.GUIDToAssetPath)
                .Count(Bind);
            Debug.Log($"[ArtMaterialBinder] rebound {changed} model(s)");
        }

        /// <summary>Path of the committed material for an FBX material name.</summary>
        public static string MaterialPathFor(string modelPath, string materialName) =>
            ArtImportRules.MaterialRoot + SubFolder(modelPath) + materialName + ".mat";

        /// <summary>Path of the texture a new material gets as its base map.</summary>
        public static string TexturePathFor(string modelPath, string materialName) =>
            ArtImportRules.TextureRoot + SubFolder(modelPath) + materialName + ".png";

        /// <summary>Binds one model. Returns true if its remaps changed (the model was reimported).</summary>
        public static bool Bind(string modelPath)
        {
            if (!(AssetImporter.GetAtPath(modelPath) is ModelImporter importer)) return false;

            var existing = importer.GetExternalObjectMap();
            var names = new HashSet<string>(AssetDatabase.LoadAllAssetsAtPath(modelPath).OfType<Material>()
                .Select(m => m.name));
            names.UnionWith(existing.Keys.Where(k => k.type == typeof(Material)).Select(k => k.name));

            bool changed = false;
            foreach (string name in names.OrderBy(n => n))
            {
                var mat = GetOrCreateMaterial(modelPath, name);
                var id = new AssetImporter.SourceAssetIdentifier(typeof(Material), name);
                if (existing.TryGetValue(id, out var current) && current == mat) continue;
                importer.AddRemap(id, mat);
                changed = true;
            }
            if (changed) importer.SaveAndReimport();
            return changed;
        }

        private static Material GetOrCreateMaterial(string modelPath, string name)
        {
            string path = MaterialPathFor(modelPath, name);
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat != null) return mat;

            Directory.CreateDirectory(Path.GetDirectoryName(path));
            AssetDatabase.Refresh();
            mat = new Material(DsShaders.Lit) { name = name };
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(TexturePathFor(modelPath, name));
            if (tex != null) mat.mainTexture = tex; // _BaseMap
            else Debug.LogWarning($"[ArtMaterialBinder] no texture at {TexturePathFor(modelPath, name)}");
            ConfigureDsLit(mat, OutlinePixelsFor(modelPath));
            AssetDatabase.CreateAsset(mat, path);
            return mat;
        }

        /// <summary>
        /// The ink outline width of a model's material: characters and the accessories worn on them get the greybox
        /// characters' outline (docs/specs/m5.4a-misprints.md); props get none.
        /// </summary>
        public static float OutlinePixelsFor(string modelPath) =>
            ArtImportRules.IsCharacter(modelPath) || ArtImportRules.IsAccessory(modelPath) ? GreyboxArenaBuilder.OutlinePixels : 0f;

        /// <summary>
        /// White base colour (BodyTint drives it at runtime), no vertex colours. Characters get the ink outline the
        /// greybox characters have (docs/specs/m5.3-pipeline-pilot.md); props get none.
        /// </summary>
        private static void ConfigureDsLit(Material mat, float outlinePixels = 0f)
        {
            mat.color = Color.white;
            mat.SetFloat(DsShaders.VertexColorWeightId, 0f);
            DsShaders.ConfigureOutline(mat, outlinePixels,
                outlinePixels > 0f ? GreyboxArenaBuilder.OutlineColor : Color.black);
        }

        /// <summary>
        /// Switches every URP Lit material under <c>Art/Materials</c> to DS Lit in place (GUIDs and references kept;
        /// <c>_BaseMap</c> and <c>_BaseColor</c> carry over by name). Particle materials are left alone. Returns the count.
        /// </summary>
        [MenuItem("DeckArpg/Art/Migrate Materials To DS Lit")]
        public static int MigrateToDsLit()
        {
            int count = 0;
            foreach (string guid in AssetDatabase.FindAssets("t:Material", new[] { ArtImportRules.MaterialRoot.TrimEnd('/') }))
            {
                var mat = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(guid));
                if (mat == null || mat.shader == null || mat.shader.name != UrpLitShader) continue;
                var color = mat.color;
                mat.shader = DsShaders.Lit;
                mat.shaderKeywords = new string[0];
                ConfigureDsLit(mat);
                mat.color = color;
                EditorUtility.SetDirty(mat);
                count++;
            }
            AssetDatabase.SaveAssets();
            Debug.Log($"[ArtMaterialBinder] migrated {count} material(s) to {DsShaders.LitName}");
            return count;
        }

        // "Assets/_Project/Art/Models/Props/x.fbx" -> "Props/"; a model directly in Models/ -> "".
        private static string SubFolder(string modelPath)
        {
            string rel = modelPath.Substring(ArtImportRules.ModelRoot.Length);
            int slash = rel.LastIndexOf('/');
            return slash < 0 ? "" : rel.Substring(0, slash + 1);
        }
    }
}
