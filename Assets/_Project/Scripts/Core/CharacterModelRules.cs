namespace DeckArpg.Core
{
    /// <summary>
    /// Which enemies wear an authored model (docs/specs/m5.3-pipeline-pilot.md). The M5.3 pilot has only the Blot
    /// (code: Brute): Brutes and Elites wear it. Elites and the boss are always Brutes, so the boss is excluded by room
    /// kind; it keeps the greybox until its own model arrives in M5.4, as do Caster and Rusher.
    /// </summary>
    public static class CharacterModelRules
    {
        public static bool UsesBruteModel(EnemyVariant variant, MapCardKind kind) =>
            variant == EnemyVariant.Brute && kind != MapCardKind.Boss;
    }
}
