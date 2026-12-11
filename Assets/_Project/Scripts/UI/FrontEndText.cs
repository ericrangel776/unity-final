namespace DeckArpg.UI
{
    /// <summary>
    /// Every line of player-facing front-end text (docs/specs/m5.7-front-end.md), in one place so it can be edited
    /// without touching the screens. The story lines are the user-approved drafts in docs/design/story.md ("Text the
    /// game needs"); keep the two in step. ASCII plus the middle dot only: the legacy UI font has every glyph.
    /// </summary>
    public static class FrontEndText
    {
        public const string GameTitle = "THE WORLD THAT ONCE STOOD";

        /// <summary>The one line under the title.</summary>
        public const string TitleHook = "The world was dealt into a deck. Climb the tower and win it back.";

        /// <summary>Shown after Start, one line per row.</summary>
        public static readonly string[] IntroLines =
        {
            "On an ordinary night, the whole world fell asleep.",
            "Everyone woke at the foot of a tower, inside the same dream.",
            "While they slept, The House took the world apart and dealt it into one big deck.",
            "Nico's friends are somewhere in that deck. So is everything else.",
            "Climb the tower. Play the hand you're dealt.",
        };

        public static readonly string[] VictoryOutro =
        {
            "Belfry's last chime fades, and its cards scatter like loose pages.",
            "Somewhere far below, a piece of the world shuffles back into place.",
            "Ante tips his visor. \"Not bad, kiddo. But the house always wins... eventually.\"",
        };

        public static readonly string[] DefeatLines =
        {
            "Nico nearly wakes into the void, then falls back asleep in the Lobby.",
            "A desk bell dings. In the guest book, someone has added another mark beside his name.",
        };

        /// <summary>The defeat screen's guest-book heading (the tally is drawn under it).</summary>
        public const string GuestBookHeader = "Guest book  ·  Nico";

        /// <summary>The tally line under <see cref="GuestBookHeader"/>: the marks in groups of five, then the count.</summary>
        public static string GuestBookLine(int attempts)
        {
            if (attempts < 0) attempts = 0;
            string count = attempts + (attempts == 1 ? " attempt" : " attempts");
            return attempts == 0 ? count : Core.GuestBook.Tally(attempts) + "   " + count;
        }

        /// <summary>How to Play, the rules column.</summary>
        public static readonly string[] Rules =
        {
            "Every attack is a card. You hold 3; play one and the next is drawn.",
            "The higher number wins a clash: it breaks the other card and stuns its owner. Equal numbers start a Deadlock.",
            "The 0 is a Blank. It breaks anything, but only if you play it after the enemy swings.",
            "Stock 3 cards to fire a Sleight. Their numbers add up, and the first one burns for the room.",
            "When your deck runs dry, reload. Press R again in the sweet spot to reload instantly.",
            "At each door, pick a Map Card. Red: harder fights. Green: room buffs. Blue: shop, forge or rest. " +
            "Five rooms, then the boss.",
        };

        /// <summary>How to Play, the controls column (the README's controls table).</summary>
        public const string ControlsText =
            "WASD / mouse   Move / aim\n" +
            "1, 2, 3   Play that hand card\n" +
            "Q   Parry with the 0 card (play it after the enemy swings)\n" +
            "Left mouse   Value-1 poke (always available)\n" +
            "Space   Dash (i-frames)\n" +
            "Shift + 1/2/3/Q   Stock a card into the Sleight (the 3rd card fires it)\n" +
            "R, then R in the sweet spot   Reload (sweet spot = instant + speed boost)\n" +
            "Shift + R   Overdraw reload: pay HP to get burned cards back\n" +
            "Esc   Pause\n" +
            "Equal cards clash: DEADLOCK! Left click or 1/2/3 once, when the ring meets the circle";

        /// <summary>Credits: who made the game. Left blank (and hidden) by the user's choice.</summary>
        public const string MadeBy = "";

        /// <summary>
        /// Third-party credits on the Credits page. CC BY 4.0 asks for the title, author, source, licence (with a link)
        /// and whether it was changed. Keep in step with the Credits section of ArtSource/README.md.
        /// </summary>
        public const string CreditsText =
            "Nico's model is based on \"Anime male character - PSX style\" by Wandergeist, licensed under CC BY 4.0, " +
            "modified (refitted, reshaped, recoloured and repainted).\n" +
            "sketchfab.com/3d-models/anime-male-character-psx-style-2481e2e3fb094b4183bdd87fd00a9cba   ·   " +
            "creativecommons.org/licenses/by/4.0\n\n" +
            "Belfry's model is based on \"Bell Tower\" by Quaternius (CC0, public domain), " +
            "modified (reshaped, rigged, animated and repainted).\n" +
            "poly.pizza/m/ux44tbeQvj\n\n" +
            "Combat effects are cut from \"PVFX Foundry\" by Pixel VFX Studio (CC0, public domain), " +
            "modified (recoloured, outlined and repacked).\n" +
            "nerijs.itch.io/pvfx-foundry\n\n" +
            "Rooms and props are built from Retro Urban Kit, Retro Textures Liminal, Furniture Kit, Mini Arcade and " +
            "Retro Fantasy Kit by Kenney (CC0, public domain), modified (rescaled, recoloured and rearranged).\n" +
            "kenney.nl\n\n" +
            "The display font is \"Silkscreen\" by Jason Kottke, licensed under the SIL Open Font License 1.1, unmodified.\n" +
            "The body font is \"Pixel Operator\" by Jayvee Enaguas (CC0, public domain), unmodified.\n" +
            "fonts.google.com/specimen/Silkscreen   ·   scripts.sil.org/OFL   ·   dafont.com/pixel-operator.font";

        /// <summary>The intro and outro texts as shown: one line per row.</summary>
        public static string Lines(string[] lines) => string.Join("\n", lines);
    }
}
