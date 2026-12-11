using System.Collections.Generic;
using System.Linq;
using DeckArpg.Core;
using UnityEditor;
using UnityEngine;

namespace DeckArpg.Editor
{
    /// <summary>
    /// Creates the placeholder card assets, decks and run content. Idempotent: existing assets are
    /// reused, never overwritten, so hand-tuned values survive a rebuild.
    /// </summary>
    public static class StarterContentBuilder
    {
        public const string CardsFolder = "Assets/_Project/ScriptableObjects/Cards";
        public const string RunContentPath = "Assets/_Project/ScriptableObjects/RunContent.asset";

        [MenuItem("DeckArpg/Build Starter Cards")]
        public static void BuildMenu()
        {
            BuildPlayerStarterDeck();
            BuildDummyDeck();
            AssetDatabase.SaveAssets();
            Debug.Log($"Starter cards ready in {CardsFolder}");
        }

        /// <summary>
        /// Builds every M3 card (create-if-missing) and rewrites the <see cref="RunContent"/> manifest that lists them.
        /// See docs/specs/m3-card-pool.md.
        /// </summary>
        [MenuItem("DeckArpg/Build Run Content")]
        public static void BuildRunContentMenu() => BuildRunContent();

        public static RunContent BuildRunContent()
        {
            var starter = BuildPlayerStarterDeck();
            var pool = BuildDraftPool();
            AssignCollectorNumbers(starter, pool);
            var built = RunContent.Create(starter, pool, BuildDummyDeck(),
                BuildHexfireDeck(), BuildEliteDeck(), BuildBossDeck(), BuildCasterDeck(), BuildRusherDeck(),
                GetOrCreate("enemy_counter_0", 1, CardShape.Strike, Element.Physical, "Mousetrap", zero: true));

            var existing = AssetDatabase.LoadAssetAtPath<RunContent>(RunContentPath);
            RunContent result;
            if (existing != null)
            {
                EditorUtility.CopySerialized(built, existing);
                existing.name = "RunContent";
                Object.DestroyImmediate(built);
                EditorUtility.SetDirty(existing);
                result = existing;
            }
            else
            {
                AssetDatabase.CreateAsset(built, RunContentPath);
                result = built;
            }
            AssetDatabase.SaveAssets();

            var problems = result.Validate();
            if (problems.Count > 0) Debug.LogError("RunContent problems:\n" + string.Join("\n", problems));
            else Debug.Log($"Run content ready at {RunContentPath}");
            return result;
        }

        /// <summary>
        /// 23 draftable cards: 9 Common, 8 Uncommon, 6 Rare (incl. the Blank 0-card and First Aid Kit 3/5/7 heals). Each element's cards author the
        /// shape that matches its delivery (Fire/Lightning Throw, Ice Arcana, Wind Strike; docs/specs/element-mechanics.md).
        /// </summary>
        public static List<CardData> BuildDraftPool()
        {
            const Rarity C = Rarity.Common, U = Rarity.Uncommon, R = Rarity.Rare;
            return new List<CardData>
            {
                GetOrCreate("cleave_4", 4, CardShape.Strike, Element.Physical, "Baseball Bat 4", rarity: C),
                GetOrCreate("cleave_6", 6, CardShape.Strike, Element.Physical, "Baseball Bat 6", rarity: C),
                GetOrCreate("ember_4", 4, CardShape.Throw, Element.Fire, "Matchbook 4", rarity: C),
                GetOrCreate("frost_5", 5, CardShape.Arcana, Element.Ice, "Ice Pop 5", rarity: C),
                GetOrCreate("spark_3", 3, CardShape.Throw, Element.Lightning, "Jumper Cables 3", rarity: C),
                GetOrCreate("spark_5", 5, CardShape.Throw, Element.Lightning, "Jumper Cables 5", rarity: C),
                GetOrCreate("volt_burst_4", 4, CardShape.Throw, Element.Lightning, "Plasma Ball 4", rarity: C),
                GetOrCreate("gust_4", 4, CardShape.Strike, Element.Wind, "Box Fan 4", rarity: C),
                GetOrCreate("mend_3", 3, CardShape.Strike, Element.Physical, "First Aid Kit 3", heal: true, rarity: C),

                GetOrCreate("cleave_8", 8, CardShape.Strike, Element.Physical, "Baseball Bat 8", rarity: U),
                GetOrCreate("ember_7", 7, CardShape.Throw, Element.Fire, "Matchbook 7", rarity: U),
                GetOrCreate("frost_7", 7, CardShape.Arcana, Element.Ice, "Ice Pop 7", rarity: U),
                GetOrCreate("spark_7", 7, CardShape.Throw, Element.Lightning, "Jumper Cables 7", rarity: U),
                GetOrCreate("cinder_nova_6", 6, CardShape.Throw, Element.Fire, "Bottle Rocket 6", rarity: U),
                GetOrCreate("rime_lance_6", 6, CardShape.Arcana, Element.Ice, "Snow Globe 6", rarity: U),
                GetOrCreate("gust_6", 6, CardShape.Strike, Element.Wind, "Box Fan 6", rarity: U),
                GetOrCreate("mend_5", 5, CardShape.Strike, Element.Physical, "First Aid Kit 5", heal: true, rarity: U),

                GetOrCreate("cleave_9", 9, CardShape.Strike, Element.Physical, "Baseball Bat 9", rarity: R),
                GetOrCreate("thunderhead_9", 9, CardShape.Throw, Element.Lightning, "Bug Zapper 9", rarity: R),
                GetOrCreate("inferno_8", 8, CardShape.Throw, Element.Fire, "Roman Candle 8", rarity: R),
                GetOrCreate("tempest_8", 8, CardShape.Strike, Element.Wind, "Leaf Blower 8", rarity: R),
                GetOrCreate("mend_7", 7, CardShape.Strike, Element.Physical, "First Aid Kit 7", heal: true, rarity: R),
                GetOrCreate("null_ward_0", 1, CardShape.Strike, Element.Physical, "Blank", zero: true, rarity: R),
            };
        }

        /// <summary>Hexfire room enemies: elemental mid cards.</summary>
        public static List<CardData> BuildHexfireDeck()
        {
            return new List<CardData>
            {
                GetOrCreate("hex_bolt_3", 3, CardShape.Throw, Element.Fire, "Static Coal 3"),
                GetOrCreate("hex_frost_4", 4, CardShape.Arcana, Element.Ice, "Static Frost 4"),
                GetOrCreate("hex_spark_5", 5, CardShape.Throw, Element.Lightning, "Static Shock 5"),
                GetOrCreate("hex_flare_6", 6, CardShape.Throw, Element.Fire, "Static Flare 6"),
                GetOrCreate("hex_arc_7", 7, CardShape.Throw, Element.Lightning, "Static Arc 7"),
            };
        }

        /// <summary>
        /// Caster variant: projectile cards only (Hot Coal = Fire Throw, Yo-Yo = Physical Throw). No Lightning/Ice: their
        /// deliveries don't reach from the Caster's 4-9 u (docs/specs/enemy-variants.md).
        /// </summary>
        public static List<CardData> BuildCasterDeck()
        {
            return new List<CardData>
            {
                GetOrCreate("caster_bolt_3", 3, CardShape.Throw, Element.Fire, "Hot Coal 3"),
                GetOrCreate("caster_shard_4", 4, CardShape.Throw, Element.Physical, "Yo-Yo 4"),
                GetOrCreate("caster_bolt_5", 5, CardShape.Throw, Element.Fire, "Hot Coal 5"),
                GetOrCreate("caster_shard_6", 6, CardShape.Throw, Element.Physical, "Yo-Yo 6"),
            };
        }

        /// <summary>Rusher variant: low Physical Strikes.</summary>
        public static List<CardData> BuildRusherDeck()
        {
            var deck = new List<CardData>();
            int[] values = { 1, 2, 2, 3, 3, 4 };
            for (int i = 0; i < values.Length; i++)
                deck.Add(GetOrCreate($"rusher_jab_{i + 1}_{values[i]}", values[i], CardShape.Strike, Element.Physical, $"Smudge {values[i]}"));
            return deck;
        }

        /// <summary>Purple Elite: heavy hitters.</summary>
        public static List<CardData> BuildEliteDeck()
        {
            var deck = new List<CardData>();
            int[] values = { 5, 6, 7, 7, 8, 9 };
            for (int i = 0; i < values.Length; i++)
                deck.Add(GetOrCreate($"brute_{i + 1}_{values[i]}", values[i], CardShape.Strike, Element.Physical, $"Ink Blot {values[i]}"));
            return deck;
        }

        /// <summary>
        /// Belfry: the 15-card visible boss deck (Gear 4-5, Clock Hand 6-7, Bell 8-9). Three 9s (about 1 in 5); the boss ignores the Intensity bonus and
        /// spaces its 9s so they never come back to back (docs/specs/m4-overview.md).
        /// </summary>
        public static List<CardData> BuildBossDeck()
        {
            var deck = new List<CardData>();
            int[] values = { 4, 4, 5, 5, 6, 6, 6, 7, 7, 7, 8, 8, 9, 9, 9 };
            for (int i = 0; i < values.Length; i++)
                deck.Add(GetOrCreate($"warden_{i + 1:00}_{values[i]}", values[i], CardShape.Strike, Element.Physical, $"{BossCardName(values[i])} {values[i]}"));
            return deck;
        }

        /// <summary>Boss card names by value: Gear (4-5), Clock Hand (6-7), Bell (8-9, the heavies).</summary>
        private static string BossCardName(int value) => value <= 5 ? "Gear" : value <= 7 ? "Clock Hand" : "Bell";

        /// <summary>11 cards: Umbrella 2-7, Matchbook (Fire Throw) 3 and 5, Ice Pop (Ice Arcana) 4, First Aid Kit 3 (heal), one 0-card (Trash Can Lid).</summary>
        public static List<CardData> BuildPlayerStarterDeck()
        {
            var deck = new List<CardData>();
            for (int v = 2; v <= 7; v++)
                deck.Add(GetOrCreate($"strike_{v}", v, CardShape.Strike, Element.Physical, $"Umbrella {v}"));
            deck.Add(GetOrCreate("ember_3", 3, CardShape.Throw, Element.Fire, "Matchbook 3"));
            deck.Add(GetOrCreate("ember_5", 5, CardShape.Throw, Element.Fire, "Matchbook 5"));
            deck.Add(GetOrCreate("frost_4", 4, CardShape.Arcana, Element.Ice, "Ice Pop 4"));
            deck.Add(GetOrCreate("mend_3", 3, CardShape.Strike, Element.Physical, "First Aid Kit 3", heal: true));
            deck.Add(GetOrCreate("parry_0", 1, CardShape.Strike, Element.Physical, "Trash Can Lid", zero: true));
            return deck;
        }

        /// <summary>Training dummy: mostly mid cards plus one 9 to practise 0-parries on.</summary>
        public static List<CardData> BuildDummyDeck()
        {
            return new List<CardData>
            {
                GetOrCreate("dummy_slam_3", 3, CardShape.Strike, Element.Physical, "Skateboard 3"),
                GetOrCreate("dummy_slam_4", 4, CardShape.Strike, Element.Physical, "Skateboard 4"),
                GetOrCreate("dummy_slam_5", 5, CardShape.Strike, Element.Physical, "Skateboard 5"),
                GetOrCreate("dummy_slam_6", 6, CardShape.Strike, Element.Physical, "Skateboard 6"),
                GetOrCreate("dummy_slam_9", 9, CardShape.Strike, Element.Physical, "Skateboard 9"),
            };
        }

        private static CardData GetOrCreate(string id, int value, CardShape shape, Element element, string displayName,
            bool zero = false, Rarity rarity = Rarity.Common, bool heal = false)
        {
            EnsureFolder(CardsFolder);
            string path = $"{CardsFolder}/{id}.asset";
            var existing = AssetDatabase.LoadAssetAtPath<CardData>(path);
            if (existing != null)
            {
                SyncAuthoredFields(existing, shape, displayName);
                return existing;
            }

            var card = CardData.Create(id, value, shape, element, zero, heal, displayName: displayName, rarity: rarity);
            AssetDatabase.CreateAsset(card, path);
            return card;
        }

        /// <summary>
        /// Keeps an existing asset's shape and display name in step with the builder (its id, value and element never
        /// change), so a rebuild applies renames like "Cinder Nova" -> "Cinder Bolt" without new GUIDs.
        /// </summary>
        private static void SyncAuthoredFields(CardData card, CardShape shape, string displayName)
        {
            var so = new SerializedObject(card);
            var shapeProp = so.FindProperty("shape");
            var nameProp = so.FindProperty("displayName");
            if (shapeProp.enumValueIndex == (int)shape && nameProp.stringValue == displayName) return;
            shapeProp.enumValueIndex = (int)shape;
            nameProp.stringValue = displayName;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(card);
        }

        /// <summary>
        /// Numbers the player's set on the card faces: the starter deck in order, then the draft pool, each card once
        /// (First Aid Kit 3 is in both). Enemy cards keep 0.
        /// </summary>
        public static void AssignCollectorNumbers(IEnumerable<CardData> starter, IEnumerable<CardData> pool)
        {
            var seen = new HashSet<CardData>();
            int next = 1;
            foreach (var card in starter.Concat(pool))
            {
                if (card == null || !seen.Add(card)) continue;
                var so = new SerializedObject(card);
                var number = so.FindProperty("collectorNumber");
                if (number.intValue != next)
                {
                    number.intValue = next;
                    so.ApplyModifiedPropertiesWithoutUndo();
                    EditorUtility.SetDirty(card);
                }
                next++;
            }
            if (next - 1 != CardData.CollectorSetSize)
                Debug.LogError($"The player's set has {next - 1} cards but CardData.CollectorSetSize is {CardData.CollectorSetSize}.");
        }

        internal static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            int slash = path.LastIndexOf('/');
            string parent = path.Substring(0, slash);
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, path.Substring(slash + 1));
        }
    }
}
