using DeckArpg.Gameplay;
using NUnit.Framework;
using UnityEngine;

namespace DeckArpg.Tests.EditMode
{
    /// <summary>The way round an arena obstacle's face (docs/specs/m5.5-environment.md, "Obstacles").</summary>
    public class ObstacleSteeringTests
    {
        private const float Eps = 1e-4f;

        [Test]
        public void AngledApproach_SlidesAlongTheFace_OnTheSideItWasHeading()
        {
            // Walking north-east into a face that looks south: slide east, pushed slightly back off the face.
            var way = ObstacleSteering.AroundFace(new Vector3(1f, 0f, 1f).normalized, Vector3.back);
            Assert.Greater(way.x, 0.9f, "along the face, eastwards");
            Assert.Less(way.z, 0f, "pushed off the face (south)");
            Assert.AreEqual(1f, way.magnitude, Eps);
        }

        [Test]
        public void TheOtherSide_SlidesTheOtherWay()
        {
            var way = ObstacleSteering.AroundFace(new Vector3(-1f, 0f, 1f).normalized, Vector3.back);
            Assert.Less(way.x, -0.9f);
        }

        [Test]
        public void HeadOn_StillPicksASide_AndNeverWalksIntoTheFace()
        {
            var way = ObstacleSteering.AroundFace(Vector3.forward, Vector3.back);
            Assert.AreEqual(1f, Mathf.Abs(way.x), 0.05f, "a side along the face");
            Assert.LessOrEqual(Vector3.Dot(way, Vector3.forward), 0f, "not into the obstacle");
        }

        [Test]
        public void ARememberedSide_IsKept_EvenWhenTheTargetDriftsToTheOtherSide()
        {
            int side = 0;
            var first = ObstacleSteering.AroundFace(new Vector3(0.1f, 0f, 1f), Vector3.back, ref side);
            Assert.Greater(first.x, 0.9f, "Setup: picked east");
            Assert.AreNotEqual(0, side, "the side is remembered");
            var next = ObstacleSteering.AroundFace(new Vector3(-0.1f, 0f, 1f), Vector3.back, ref side);
            Assert.Greater(next.x, 0.9f, "still east: no flip-flop on a head-on approach");
        }

        [Test]
        public void TheResult_IsFlat_EvenFromASlopedNormal()
        {
            var way = ObstacleSteering.AroundFace(new Vector3(1f, 0.3f, 1f), new Vector3(0f, 0.5f, -1f));
            Assert.AreEqual(0f, way.y, Eps);
            Assert.AreEqual(1f, way.magnitude, Eps);
        }

        [Test]
        public void ADegenerateNormal_KeepsTheDesiredDirection()
        {
            var way = ObstacleSteering.AroundFace(new Vector3(0f, 0f, 2f), Vector3.up);
            Assert.AreEqual(Vector3.forward, way);
        }
    }
}
