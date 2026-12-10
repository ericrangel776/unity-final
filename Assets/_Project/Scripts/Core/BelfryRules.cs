namespace DeckArpg.Core
{
    /// <summary>
    /// Belfry's look rules (docs/specs/m5.4c-belfry.md). Presentation only: nothing in gameplay reads them.
    /// </summary>
    public static class BelfryRules
    {
        /// <summary>The lowest card value that is a heavy attack: the Bell cards (8-9), which Belfry chimes before.</summary>
        public const int HeavyValue = 8;

        /// <summary>Whether a wind-up for a card of <paramref name="value"/> is a heavy one (it chimes).</summary>
        public static bool IsHeavy(int value) => value >= HeavyValue;

        /// <summary>
        /// Whether a wind-up for <paramref name="card"/> chimes: a numbered card of value 8 or more. A 0 (the Blank) never
        /// does: it is a flag, not a value.
        /// </summary>
        public static bool IsHeavy(RuntimeCardInstance card) =>
            card != null && !card.IsZeroBreaker && IsHeavy(card.GetEffectiveValue());
    }
}
