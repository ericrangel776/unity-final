using System.Collections.Generic;
using UnityEngine;

namespace DeckArpg.UI
{
    /// <summary>
    /// The UI's fonts (and, from step 2 of docs/specs/m5.9-ui-brand.md, its sprites). Filled by DeckArpg/Art/Build UI
    /// Skin and loaded from Resources, so no scene needs rewiring. While there is no skin (<see cref="Active"/> is
    /// null: the asset is missing) the UI keeps the built-in font.
    /// </summary>
    [CreateAssetMenu(menuName = "DeckArpg/UI Skin", fileName = "UiSkin")]
    public sealed class UiSkin : ScriptableObject
    {
        public const string ResourcePath = "UiSkin";

        [Tooltip("Headings, card values, HUD numbers, buttons (Silkscreen, 8 px grid).")]
        [SerializeField] private Font displayFont;
        [Tooltip("Rules text, How to Play, Credits, story text, hints (Pixel Operator, 16 px grid).")]
        [SerializeField] private Font bodyFont;

        private static UiSkin loaded;
        private static bool triedLoad;

        public Font DisplayFont { get => displayFont; set => displayFont = value; }
        public Font BodyFont { get => bodyFont; set => bodyFont = value; }

        /// <summary>The names of the slots that are still empty (the asset guard wants none).</summary>
        public List<string> MissingSlots()
        {
            var missing = new List<string>();
            if (displayFont == null) missing.Add(nameof(displayFont));
            if (bodyFont == null) missing.Add(nameof(bodyFont));
            return missing;
        }

        /// <summary>Tests: replace the skin. Reset each play session.</summary>
        public static UiSkin Override { get; set; }

        /// <summary>The skin the UI uses, or null when there is none.</summary>
        public static UiSkin Active
        {
            get
            {
                if (Override != null) return Override;
                if (!triedLoad)
                {
                    triedLoad = true;
                    loaded = Resources.Load<UiSkin>(ResourcePath);
                }
                return loaded;
            }
        }

        // Domain reload may be disabled: don't keep a destroyed skin or test override across play sessions.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Override = null;
            loaded = null;
            triedLoad = false;
        }
    }
}
