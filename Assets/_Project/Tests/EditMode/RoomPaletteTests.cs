using System;
using System.Linq;
using DeckArpg.Core;
using NUnit.Framework;
using UnityEngine;

namespace DeckArpg.Tests.EditMode
{
    /// <summary>The room fog table (docs/specs/m5.2-ds-lookdev.md, colours from docs/design/art-direction.md).</summary>
    public class RoomPaletteTests
    {
        private static readonly MapCardKind[] AllKinds = (MapCardKind[])Enum.GetValues(typeof(MapCardKind));

        private static readonly MapCardKind[] CombatKinds =
        {
            MapCardKind.Vanguard, MapCardKind.Hexfire, MapCardKind.KindledGround, MapCardKind.BountyWind,
            MapCardKind.EliteTrial, MapCardKind.Boss
        };

        [TestCaseSource(nameof(AllKinds))]
        public void EveryRoomKind_HasItsOwnPalette(MapCardKind kind)
        {
            var palette = RoomPalette.For(kind);
            Assert.AreNotEqual(RoomPalette.Default.Place, palette.Place, "falls back to the greybox default");
            Assert.IsFalse(string.IsNullOrEmpty(palette.Place));
            Assert.Greater(palette.FogEnd, palette.FogStart);
            Assert.AreEqual(1f, palette.Fog.a);
        }

        [TestCase(MapCardKind.Vanguard, 0x2F2F38, "Rush Hour Platform")]
        [TestCase(MapCardKind.Hexfire, 0x241D3A, "Static Arcade")]
        [TestCase(MapCardKind.KindledGround, 0xD9CDB0, "Summer Rooftop")]
        [TestCase(MapCardKind.BountyWind, 0x4E4236, "Lost & Found")]
        [TestCase(MapCardKind.Forge, 0x5C6660, "The Copy Shop")]
        [TestCase(MapCardKind.Rest, 0x44514F, "The Laundromat")]
        public void CanonPlaces_UseTheArtDirectionFog(MapCardKind kind, int hex, string place)
        {
            var palette = RoomPalette.For(kind);
            Assert.AreEqual(place, palette.Place);
            Assert.AreEqual(RoomPalette.Hex(hex), palette.Fog);
        }

        [Test]
        public void RunStart_IsTheWhiteLobby()
        {
            Assert.AreEqual("The Lobby", RoomPalette.RunStart.Place);
            Assert.AreEqual(RoomPalette.Hex(0xF4F1EA), RoomPalette.RunStart.Fog);
        }

        // Art direction rule 2: near-white means the Blank (#F2F2FF, the 0 card); combat rooms keep off it.
        [TestCaseSource(nameof(CombatKinds))]
        public void CombatFog_IsNotTheBlanksNearWhite(MapCardKind kind)
        {
            var fog = RoomPalette.For(kind).Fog;
            var blank = RoomPalette.Hex(0xF2F2FF);
            float distance = Vector3.Distance(new Vector3(fog.r, fog.g, fog.b), new Vector3(blank.r, blank.g, blank.b));
            Assert.Greater(distance, 0.2f, $"{kind} fog {fog} is too close to the Blank's white");
        }

        [Test]
        public void EveryPalette_HasADistinctFog()
        {
            var fogs = AllKinds.Select(k => RoomPalette.For(k).Fog)
                .Append(RoomPalette.RunStart.Fog).Append(RoomPalette.Default.Fog).ToList();
            CollectionAssert.AllItemsAreUnique(fogs);
        }

        [Test]
        public void Hex_ReadsRrGgBb()
        {
            Assert.AreEqual(new Color(1f, 0f, 128f / 255f, 1f), RoomPalette.Hex(0xFF0080));
        }
    }
}
