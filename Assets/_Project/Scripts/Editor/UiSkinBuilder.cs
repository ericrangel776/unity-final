using DeckArpg.UI;
using UnityEditor;
using UnityEngine;

namespace DeckArpg.Editor
{
    /// <summary>
    /// Fills <see cref="UiSkin"/> (<see cref="SkinPath"/>, under Resources) with the UI fonts
    /// and the frame-kit sprites that <c>ArtSource/tools/build_ui_atlas.py</c> draws (docs/specs/m5.9-ui-brand.md).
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

        /// <summary>The path of a UI sprite drawn by build_ui_atlas.py.</summary>
        public static string SpritePath(string name) => ArtImportRules.UiTextureRoot + name + ".png";

        private static Sprite LoadSprite(string name, ref bool ok)
        {
            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(SpritePath(name));
            if (sprite == null)
            {
                Debug.LogError($"Missing UI sprite {SpritePath(name)}: run ArtSource/tools/build_ui_atlas.py first.");
                ok = false;
            }
            return sprite;
        }

        /// <summary>Creates or refreshes the skin asset. Returns null if a font or sprite is missing.</summary>
        public static UiSkin Build()
        {
            var display = AssetDatabase.LoadAssetAtPath<Font>(DisplayFontPath);
            var body = AssetDatabase.LoadAssetAtPath<Font>(BodyFontPath);
            if (display == null || body == null)
            {
                Debug.LogError($"Missing {DisplayFontPath} or {BodyFontPath}.");
                return null;
            }

            bool ok = true;
            var panelFelt = LoadSprite("panel_felt", ref ok);
            var pageIvory = LoadSprite("page_ivory", ref ok);
            var slipFelt = LoadSprite("slip_felt", ref ok);
            var slipIvory = LoadSprite("slip_ivory", ref ok);
            var tabCardBack = LoadSprite("tab_cardback", ref ok);
            var chipKey = LoadSprite("chip_key", ref ok);
            var plateTint = LoadSprite("plate_tint", ref ok);
            var cursor0 = LoadSprite("cursor_club_0", ref ok);
            var cursor1 = LoadSprite("cursor_club_1", ref ok);
            var arrowRight = LoadSprite("icon_arrow_right", ref ok);
            var triLeft = LoadSprite("icon_tri_left", ref ok);
            var triRight = LoadSprite("icon_tri_right", ref ok);
            var pipFull = LoadSprite("icon_pip_full", ref ok);
            var pipEmpty = LoadSprite("icon_pip_empty", ref ok);
            var ellipsisV = LoadSprite("icon_ellipsis_v", ref ok);
            var times = LoadSprite("icon_times", ref ok);
            var wordmark = LoadSprite("wordmark", ref ok);
            var cardBell = LoadSprite("title_card_bell", ref ok);
            var cardBelfry = LoadSprite("title_card_belfry", ref ok);
            var cardZero = LoadSprite("title_card_zero", ref ok);
            var cardFull = LoadSprite("card_full", ref ok);
            var cardHand = LoadSprite("card_hand", ref ok);
            var cardChip = LoadSprite("card_chip", ref ok);
            var cardBack = LoadSprite("card_back", ref ok);
            var foil = new Sprite[UiSkin.FoilFrameCount];
            for (int i = 0; i < foil.Length; i++) foil[i] = LoadSprite($"foil_band_{i}", ref ok);
            string[] shapes = { "strike", "throw", "arcana" }; // CardShape order
            var glyphs = new Sprite[UiSkin.ShapeCount];
            var marks = new Sprite[UiSkin.ShapeCount];
            for (int i = 0; i < shapes.Length; i++)
            {
                glyphs[i] = LoadSprite($"glyph_{shapes[i]}", ref ok);
                marks[i] = LoadSprite($"mark_{shapes[i]}", ref ok);
            }
            var suitRarity = LoadSprite("suit_rarity", ref ok);
            if (!ok) return null;

            var skin = AssetDatabase.LoadAssetAtPath<UiSkin>(SkinPath);
            if (skin == null)
            {
                StarterContentBuilder.EnsureFolder(SkinPath.Substring(0, SkinPath.LastIndexOf('/')));
                skin = ScriptableObject.CreateInstance<UiSkin>();
                AssetDatabase.CreateAsset(skin, SkinPath);
            }

            skin.DisplayFont = display;
            skin.BodyFont = body;
            skin.PanelFelt = panelFelt;
            skin.PageIvory = pageIvory;
            skin.SlipFelt = slipFelt;
            skin.SlipIvory = slipIvory;
            skin.TabCardBack = tabCardBack;
            skin.ChipKey = chipKey;
            skin.PlateTint = plateTint;
            skin.CursorClub = new[] { cursor0, cursor1 };
            skin.IconArrowRight = arrowRight;
            skin.IconTriLeft = triLeft;
            skin.IconTriRight = triRight;
            skin.IconPipFull = pipFull;
            skin.IconPipEmpty = pipEmpty;
            skin.IconEllipsisV = ellipsisV;
            skin.IconTimes = times;
            skin.Wordmark = wordmark;
            skin.TitleCards = new[] { cardBell, cardBelfry, cardZero };
            skin.CardFull = cardFull;
            skin.CardHand = cardHand;
            skin.CardChip = cardChip;
            skin.CardBack = cardBack;
            skin.FoilBand = foil;
            skin.ShapeGlyphs = glyphs;
            skin.ShapeMarks = marks;
            skin.SuitRarity = suitRarity;
            EditorUtility.SetDirty(skin);
            AssetDatabase.SaveAssets();
            return skin;
        }
    }
}
