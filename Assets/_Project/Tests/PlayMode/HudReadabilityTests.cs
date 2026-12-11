using System.Collections;
using System.Collections.Generic;
using DeckArpg.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace DeckArpg.Tests.PlayMode
{
    /// <summary>
    /// Readability rule 1 (docs/specs/m5.9-ui-brand.md, "Readability over light rooms"; docs/specs/m5.9-step7-ship.md,
    /// part 3): in the warm-white Lobby with the combat HUD up, no HUD text sits loose on the world. Every active,
    /// non-empty text on a HUD canvas sits on a felt plate at least 85% opaque, on ivory card stock (a card face), or is a
    /// damage number with the hard felt outline.
    /// </summary>
    public class HudReadabilityTests : RunSceneTest
    {
        private static readonly Color[] FeltFamily = { UiPalette.Felt, UiPalette.FeltRaised, UiPalette.FeltLine, UiPalette.CardBack };

        private static bool SameRgb(Color a, Color b) =>
            Mathf.Abs(a.r - b.r) < 0.02f && Mathf.Abs(a.g - b.g) < 0.02f && Mathf.Abs(a.b - b.b) < 0.02f;

        /// <summary>A dark backing: a felt-family colour, or a white-tinted dark skin sprite, at ≥ 85% opacity.</summary>
        private static bool IsFeltPlate(Image image)
        {
            if (image == null || !image.enabled || !image.gameObject.activeInHierarchy) return false;
            if (image.color.a < UiPalette.ReadablePlateAlpha - 0.001f) return false;
            foreach (var felt in FeltFamily) if (SameRgb(image.color, felt)) return true;
            var skin = UiSkin.Active;
            if (skin == null || image.sprite == null || !SameRgb(image.color, Color.white)) return false;
            return image.sprite == skin.PanelFelt || image.sprite == skin.SlipFelt || image.sprite == skin.TabCardBack
                   || image.sprite == skin.ChipKey;
        }

        private static bool OnFeltPlate(Text text)
        {
            for (var t = text.transform.parent; t != null; t = t.parent)
            {
                if (t.GetComponent<Canvas>() != null && t.GetComponent<Canvas>().isRootCanvas) return false;
                if (IsFeltPlate(t.GetComponent<Image>())) return true;
            }
            return false;
        }

        /// <summary>
        /// Whether a <see cref="CardFaceView"/> sits between the text and its root canvas. (GetComponentInParent would
        /// also search above the canvas, where the HUD views share one scene object.)
        /// </summary>
        private static bool OnCardStock(Text text)
        {
            var root = text.canvas != null ? text.canvas.rootCanvas.transform : null;
            for (var t = text.transform; t != null && t != root; t = t.parent)
                if (t.GetComponent<CardFaceView>() != null) return true;
            return false;
        }

        private static bool IsOutlinedDamageNumber(Text text)
        {
            // By canvas only: every HUD text has the felt drop shadow, so the outline alone proves nothing.
            if (text.canvas == null || text.canvas.rootCanvas.name != "DamageNumberCanvas") return false;
            foreach (var effect in text.GetComponents<Shadow>())
                if (effect.enabled && SameRgb(effect.effectColor, UiPalette.Felt)) return true;
            return false;
        }

        /// <summary>Every screen-space root canvas but the run screens' and the debug menu's (those aren't the HUD).</summary>
        private static List<Canvas> HudCanvases()
        {
            var list = new List<Canvas>();
            foreach (var canvas in Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None))
            {
                if (!canvas.isRootCanvas || canvas.renderMode == RenderMode.WorldSpace) continue;
                if (canvas.name == "RunScreensCanvas" || canvas.name == "DebugMenuCanvas") continue;
                list.Add(canvas);
            }
            return list;
        }

        [UnityTest]
        public IEnumerator Lobby_EveryHudText_SitsOnFeltOrCardStock()
        {
            director.RestartRun(3); // the Lobby, with the combat HUD up and no screen open
            yield return null;
            yield return null;
            var screens = Object.FindAnyObjectByType<RunScreens>();
            Assert.IsNull(screens.Current, "a screen is open over the Lobby");
            Assert.IsFalse(screens.CombatHudHidden);

            var loose = new List<string>();
            int checkedTexts = 0;
            foreach (var canvas in HudCanvases())
            {
                foreach (var text in canvas.GetComponentsInChildren<Text>(false))
                {
                    if (!text.enabled || string.IsNullOrWhiteSpace(text.text) || text.color.a <= 0f) continue;
                    checkedTexts++;
                    if (OnFeltPlate(text) || OnCardStock(text) || IsOutlinedDamageNumber(text)) continue;
                    loose.Add($"{canvas.name}/{Path(text.transform, canvas.transform)} \"{text.text.Replace("\n", " | ")}\"");
                }
            }
            Assert.Greater(checkedTexts, 10, "the HUD should be up (hand, piles, HP, strip, help)");
            Assert.IsEmpty(loose, "Text loose on the world (rule 1):\n" + string.Join("\n", loose));
        }

        private static string Path(Transform t, Transform root)
        {
            var parts = new List<string>();
            for (; t != null && t != root; t = t.parent) parts.Insert(0, t.name);
            return string.Join("/", parts);
        }
    }
}
