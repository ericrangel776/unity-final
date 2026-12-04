using DeckArpg.Core;
using DeckArpg.Gameplay;
using NUnit.Framework;
using UnityEngine;

namespace DeckArpg.Tests.PlayMode
{
    /// <summary>Each room sets its place's linear fog and the camera's clear colour (docs/specs/m5.2-ds-lookdev.md).</summary>
    public class RoomAtmosphereTests : RunSceneTest
    {
        private RoomAtmosphere atmosphere;

        protected override void OnRunLoaded()
        {
            atmosphere = director.GetComponent<RoomAtmosphere>();
            if (atmosphere == null) atmosphere = director.gameObject.AddComponent<RoomAtmosphere>();
        }

        private static void AssertShows(RoomPalette palette)
        {
            Assert.IsTrue(RenderSettings.fog, "fog on");
            Assert.AreEqual(FogMode.Linear, RenderSettings.fogMode);
            Assert.AreEqual(palette.Fog, RenderSettings.fogColor, palette.Place);
            Assert.AreEqual(palette.FogStart, RenderSettings.fogStartDistance);
            Assert.AreEqual(palette.FogEnd, RenderSettings.fogEndDistance);
            Assert.AreEqual(palette.Fog, Camera.main.backgroundColor, "the camera clears to the fog");
        }

        [Test]
        public void RunStart_ShowsTheLobby()
        {
            director.RestartRun(5);
            Assert.AreEqual(RoomPalette.RunStart.Place, atmosphere.Current.Place);
            AssertShows(RoomPalette.RunStart);
        }

        [TestCase(MapCardKind.Vanguard)]
        [TestCase(MapCardKind.Hexfire)]
        [TestCase(MapCardKind.KindledGround)]
        [TestCase(MapCardKind.BountyWind)]
        [TestCase(MapCardKind.Shop)]
        [TestCase(MapCardKind.Forge)]
        [TestCase(MapCardKind.Rest)]
        [TestCase(MapCardKind.EliteTrial)]
        [TestCase(MapCardKind.Boss)]
        public void EnteringARoom_ShowsItsPalette(MapCardKind kind)
        {
            director.RestartRun(5);
            director.DebugEnterRoom(Card(kind));
            AssertShows(RoomPalette.For(kind));
        }

        [Test]
        public void RestartingAfterARoom_ReturnsToTheLobby()
        {
            director.RestartRun(5);
            director.DebugEnterRoom(Card(MapCardKind.Hexfire));
            director.RestartRun(6);
            AssertShows(RoomPalette.RunStart);
        }

        private static MapCard Card(MapCardKind kind)
        {
            switch (kind)
            {
                case MapCardKind.EliteTrial: return new MapCard(kind, 4, EliteTrial.Hexer);
                case MapCardKind.Boss: return new MapCard(kind, RunState.BossIntensity);
                case MapCardKind.KindledGround: return new MapCard(kind, 3, buffElement: Element.Fire);
                default: return new MapCard(kind, 3);
            }
        }
    }
}
