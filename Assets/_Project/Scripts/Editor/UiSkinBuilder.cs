using DeckArpg.UI;
using UnityEditor;
using UnityEngine;

namespace DeckArpg.Editor
{
    /// <summary>
    /// Fills <see cref="UiSkin"/> (<see cref="SkinPath"/>, under Resources) with the UI fonts
    /// (docs/specs/m5.9-ui-brand.md). Step 2 adds the UI atlas sprites.
    /// </summary>
    public static class UiSkinBuilder
    {
        public const string DisplayFontPath = ArtImportRules.FontRoot + "Silkscreen/Silkscreen-Regular.ttf";
        public const string BodyFontPath = ArtImportRules.FontRoot + "PixelOperator/PixelOperator.ttf";
        public const string SkinPath = "Assets/_Project/Resources/" + UiSkin.ResourcePath + ".asset";

        [MenuItem("DeckArpg/Art/Build UI Skin")]
        public static void BuildMenu()
        {
            var skin = Build();
            Debug.Log(skin != null ? $"UI skin -> {SkinPath}" : "UI skin not built (see errors).");
        }

        /// <summary>Creates or refreshes the skin asset. Returns null if a font is missing.</summary>
        public static UiSkin Build()
        {
            var display = AssetDatabase.LoadAssetAtPath<Font>(DisplayFontPath);
            var body = AssetDatabase.LoadAssetAtPath<Font>(BodyFontPath);
            if (display == null || body == null)
            {
                Debug.LogError($"Missing {DisplayFontPath} or {BodyFontPath}.");
                return null;
            }

            var skin = AssetDatabase.LoadAssetAtPath<UiSkin>(SkinPath);
            if (skin == null)
            {
                StarterContentBuilder.EnsureFolder(SkinPath.Substring(0, SkinPath.LastIndexOf('/')));
                skin = ScriptableObject.CreateInstance<UiSkin>();
                AssetDatabase.CreateAsset(skin, SkinPath);
            }

            skin.DisplayFont = display;
            skin.BodyFont = body;
            EditorUtility.SetDirty(skin);
            AssetDatabase.SaveAssets();
            return skin;
        }
    }
}
