using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace DeckArpg.Editor
{
    /// <summary>
    /// Gives every Blender model under <c>Art/Models</c> committed materials. Each FBX material <c>m</c> in
    /// <c>Art/Models/&lt;sub&gt;/</c> is remapped (saved in the .fbx.meta) to <c>Art/Materials/&lt;sub&gt;/m.mat</c>. If that
    /// material is missing, it is created as URP Lit with <c>Art/Textures/&lt;sub&gt;/m.png</c> as its base map.
    /// Existing materials are never overwritten, so shader or tuning changes made by hand (e.g. DS Lit in M5.2) stay.
    /// Run it after adding a model:
    /// <c>Unity -batchmode -executeMethod DeckArpg.Editor.ArtMaterialBinder.BindAll -quit</c>.
    /// Re-exporting an FBX under the same name keeps the remap.
    /// </summary>
    public static class ArtMaterialBinder
    {
        private const string LitShader = "Universal Render Pipeline/Lit";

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
            mat = new Material(Shader.Find(LitShader)) { name = name };
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(TexturePathFor(modelPath, name));
            if (tex != null) mat.mainTexture = tex; // _BaseMap
            else Debug.LogWarning($"[ArtMaterialBinder] no texture at {TexturePathFor(modelPath, name)}");
            mat.color = Color.white;               // _BaseColor (BodyTint drives it at runtime)
            mat.SetFloat("_Smoothness", 0f);       // matte, like per-vertex DS lighting
            AssetDatabase.CreateAsset(mat, path);
            return mat;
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
