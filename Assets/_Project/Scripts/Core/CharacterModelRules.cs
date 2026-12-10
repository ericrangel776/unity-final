namespace DeckArpg.Core
{
    /// <summary>
    /// The authored bodies an enemy can wear (docs/specs/m5.4a-misprints.md, docs/specs/m5.4c-belfry.md). None = the
    /// greybox capsule.
    /// </summary>
    public enum CharacterModel { None, Blot, Ghosting, Bleed, Belfry }

    /// <summary>
    /// Which enemy wears which model, and where an Elite trial's accessory goes (docs/specs/m5.4a-misprints.md).
    /// Elites and the boss are always Brutes, so the boss is told apart by room kind: it wears Belfry (M5.4c).
    /// </summary>
    public static class CharacterModelRules
    {
        public static CharacterModel ModelFor(EnemyVariant variant, MapCardKind kind)
        {
            if (kind == MapCardKind.Boss) return CharacterModel.Belfry;
            switch (variant)
            {
                case EnemyVariant.Brute: return CharacterModel.Blot;
                case EnemyVariant.Caster: return CharacterModel.Ghosting;
                case EnemyVariant.Rusher: return CharacterModel.Bleed;
                default: return CharacterModel.None;
            }
        }

        /// <summary>The Blot's bone an Elite trial's accessory is parented to, or null for no trial.</summary>
        public static string AccessoryBone(EliteTrial trial)
        {
            switch (trial)
            {
                case EliteTrial.Veiled: return "chest"; // Face Down: the face (texel (32, 78)) is skinned to the chest band
                case EliteTrial.Counterpuncher: return "hand.R"; // Blank Hand: the gauntlet
                case EliteTrial.Hexer: return "chest"; // House Edge: trim band and brooch
                default: return null;
            }
        }

        /// <summary>
        /// The pose family an attack plays (docs/specs/m5.4b-nico.md): what the player sees travel, not the printed
        /// shape. A Fire Strike card flies as a fireball, so Nico throws it.
        /// </summary>
        public static CardShape PoseFor(Delivery delivery)
        {
            switch (delivery)
            {
                case Delivery.Strike: return CardShape.Strike;
                case Delivery.Projectile:
                case Delivery.ChainArc: return CardShape.Throw;
                case Delivery.Burst:
                case Delivery.FrostBlast:
                case Delivery.Gust: return CardShape.Arcana;
                default: throw new System.ArgumentOutOfRangeException(nameof(delivery), delivery, "Delivery has no pose");
            }
        }
    }
}
