using System.Collections;
using System.Linq;
using DeckArpg.Core;
using DeckArpg.Gameplay;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace DeckArpg.Tests.PlayMode
{
    /// <summary>Blob shadows on the real prefabs in the run scene (docs/specs/m5.2-ds-lookdev.md).</summary>
    public class BlobShadowRunTests : RunSceneTest
    {
        [Test]
        public void PlayerAndEnemies_StandOnABlob()
        {
            director.RestartRun(5);
            director.DebugEnterRoom(new MapCard(MapCardKind.Vanguard, 3));
            Assert.IsNotNull(director.Player.GetComponentInChildren<BlobShadow>(), "player");
            var enemies = Object.FindObjectsByType<TrainingDummyEnemy>(FindObjectsSortMode.None);
            Assert.IsNotEmpty(enemies);
            foreach (var e in enemies) Assert.IsNotNull(e.GetComponentInChildren<BlobShadow>(), e.name);
        }

        [UnityTest]
        public IEnumerator EnemyDeath_HidesItsBlobWithTheBody()
        {
            director.RestartRun(5);
            director.DebugEnterRoom(new MapCard(MapCardKind.Vanguard, 3));
            var enemy = Object.FindObjectsByType<TrainingDummyEnemy>(FindObjectsSortMode.None).First();
            var blob = enemy.GetComponentInChildren<BlobShadow>().GetComponent<Renderer>();
            Assert.IsTrue(blob.enabled);

            var status = enemy.GetComponent<CombatantStatus>();
            var lethal = new AttackPayload(1, Team.Player, 9, false, false, Time.frameCount, CardShape.Strike, Element.Physical);
            for (int hit = 0; hit < 20 && !status.IsDead; hit++) status.TakeHit(lethal);
            Assert.IsTrue(status.IsDead, "the enemy should die");

            yield return TestWait.UntilRealtime(() => !blob.enabled, DeathPop.SquashSeconds + 1f);
            Assert.IsFalse(blob.enabled, "the blob stays on the floor after the body popped");
        }
    }
}
