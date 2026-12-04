using UnityEngine;

namespace DeckArpg.Core
{
    /// <summary>
    /// Each room's mood: the place it stands for and its linear fog (docs/specs/m5.2-ds-lookdev.md, "Fog per room";
    /// colours from docs/design/art-direction.md). The far arena edge fades into the fog colour, and the camera clears to
    /// it. Rows the art direction doesn't cover (VEND-O, the Elite trial, Belfry) are proposals to tune from screenshots.
    /// </summary>
    public readonly struct RoomPalette
    {
        /// <summary>
        /// Fog starts at the player (the camera sits 22 m away) and reaches about 35% at the top of the frame, so an enemy
        /// up there still reads. The iso camera (pitch 50, FOV 30) sees the floor between about 18 m and 28 m of view
        /// depth, so a longer range would be invisible.
        /// </summary>
        public const float DefaultFogStart = 22f;
        public const float DefaultFogEnd = 40f;

        public readonly string Place;
        public readonly Color Fog;
        public readonly float FogStart;
        public readonly float FogEnd;

        public RoomPalette(string place, Color fog, float fogStart = DefaultFogStart, float fogEnd = DefaultFogEnd)
        {
            Place = place;
            Fog = fog;
            FogStart = fogStart;
            FogEnd = fogEnd;
        }

        /// <summary>Before the first door of a run: the Lobby, the white hub.</summary>
        public static RoomPalette RunStart => new RoomPalette("The Lobby", Hex(0xF4F1EA));

        /// <summary>No room yet (the M1 arena, the scene as saved).</summary>
        public static RoomPalette Default => new RoomPalette("Greybox", Hex(0x141419));

        public static RoomPalette For(MapCardKind kind)
        {
            switch (kind)
            {
                case MapCardKind.Vanguard: return new RoomPalette("Rush Hour Platform", Hex(0x2F2F38));
                case MapCardKind.Hexfire: return new RoomPalette("Static Arcade", Hex(0x241D3A));
                case MapCardKind.KindledGround: return new RoomPalette("Summer Rooftop", Hex(0xD9CDB0));
                case MapCardKind.BountyWind: return new RoomPalette("Lost & Found", Hex(0x4E4236));
                case MapCardKind.Shop: return new RoomPalette("VEND-O", Hex(0x2E2A2C));
                case MapCardKind.Forge: return new RoomPalette("The Copy Shop", Hex(0x5C6660));
                case MapCardKind.Rest: return new RoomPalette("The Laundromat", Hex(0x44514F));
                case MapCardKind.EliteTrial: return new RoomPalette("House Trial", Hex(0x3B2431));
                case MapCardKind.Boss: return new RoomPalette("Belfry", Hex(0x333A4A));
                default: return Default;
            }
        }

        /// <summary>0xRRGGBB as an sRGB colour, the way the art direction writes it.</summary>
        public static Color Hex(int rgb) =>
            new Color(((rgb >> 16) & 0xFF) / 255f, ((rgb >> 8) & 0xFF) / 255f, (rgb & 0xFF) / 255f, 1f);
    }
}
