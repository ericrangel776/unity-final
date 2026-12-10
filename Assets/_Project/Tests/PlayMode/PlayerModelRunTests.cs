#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using DeckArpg.Core;
using DeckArpg.Gameplay;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using P = DeckArpg.Gameplay.CharacterAnimatorParams;

namespace DeckArpg.Tests.PlayMode
{
    /// <summary>
    /// The run puts Nico on the player (docs/specs/m5.4b-nico.md). The player's model is equipped once, when the scene
    /// starts, so the stand-in set goes in before Start. Uses the stand-in player model, so no art is needed.
    /// </summary>
    public class PlayerModelRunTests : RunSceneTest
    {
        private readonly List<Object> templates = new List<Object>();

        protected override void BeforeRunStart(RunDirector runDirector)
        {
            var set = ScriptableObject.CreateInstance<CharacterModelSet>();
            templates.Add(set);
            set.Player = PlayerStandIn.Template(templates);
            runDirector.Models = set;
        }

        [TearDown]
        public void DestroyStandIns()
        {
            foreach (var t in templates) if (t != null) Object.Destroy(t);
            templates.Clear();
        }

        private CharacterModelSlot Slot => director.Player.GetComponent<CharacterModelSlot>();
        private CharacterAnimatorBridge Bridge => director.Player.GetComponent<CharacterAnimatorBridge>();

        private static int CountModels(Component root)
        {
            int n = 0;
            foreach (Transform child in root.transform) if (child.name == CharacterModelSlot.ModelName) n++;
            return n;
        }

        [Test]
        public void ThePlayerWearsTheModel_InPlaceOfTheGreybox()
        {
            Assert.IsTrue(Slot.HasModel);
            Assert.AreEqual("PlayerMesh", Slot.Model.transform.GetChild(0).name);
            Assert.AreEqual(Vector3.one, Slot.Model.transform.localScale);
            Assert.IsNotNull(director.Player.GetComponent<PlayerModelFacing>());
            Assert.IsNotNull(Bridge);
            foreach (var part in Slot.Greybox) Assert.IsTrue(part == null || !part.activeSelf, "the greybox is gone");
        }

        [Test]
        public void ANewRun_EquipsNothingNew()
        {
            director.RestartRun(5);
            director.RestartRun(6);

            Assert.AreEqual(1, CountModels(director.Player));
        }

        [UnityTest]
        public IEnumerator BossKill_SetsVictory_AndANewRunClearsIt()
        {
            director.RestartRun(5);
            var animator = Slot.Model.GetComponent<Animator>();
            yield return null;
            Assert.IsFalse(animator.GetBool(P.VictoryId));

            director.DebugEnterRoom(new MapCard(MapCardKind.Boss, 5));
            Assert.IsNotNull(director.Boss, "Setup: in the boss room");
            director.DebugDefeatAllEnemies();
            yield return TestWait.UntilRealtime(() => director.State == RunDirectorState.Victory, 5f);
            Assert.AreEqual(RunDirectorState.Victory, director.State, "Setup: the run is won");

            Assert.IsTrue(Bridge.Won);
            Assert.IsTrue(animator.GetBool(P.VictoryId));

            director.RestartRun(6);
            yield return null;
            Assert.IsFalse(Bridge.Won);
            Assert.IsFalse(animator.GetBool(P.VictoryId));
        }

        [Test]
        public void ARoomClear_SetsNoVictory()
        {
            director.RestartRun(5);
            director.DebugEnterRoom(new MapCard(MapCardKind.Vanguard, 1));
            director.DebugDefeatAllEnemies();

            Assert.AreEqual(RunDirectorState.Reward, director.State, "Setup: the room is cleared");
            Assert.IsFalse(Bridge.Won);
        }
    }

    /// <summary>An empty model set, or none, keeps the player's greybox (docs/specs/m5.4b-nico.md).</summary>
    public class GreyboxPlayerRunTests : RunSceneTest
    {
        private CharacterModelSet empty;

        protected override void BeforeRunStart(RunDirector runDirector)
        {
            empty = ScriptableObject.CreateInstance<CharacterModelSet>();
            runDirector.Models = empty;
        }

        [TearDown]
        public void DestroySet()
        {
            if (empty != null) Object.Destroy(empty);
        }

        private CharacterModelSlot Slot => director.Player.GetComponent<CharacterModelSlot>();

        [Test]
        public void EmptyModelSet_ThePlayerStaysGreybox()
        {
            director.RestartRun(5);

            Assert.IsFalse(Slot.HasModel);
            Assert.IsNull(director.Player.GetComponent<PlayerModelFacing>());
            Assert.IsNull(director.Player.GetComponent<CharacterAnimatorBridge>());
            foreach (var part in Slot.Greybox) Assert.IsTrue(part != null && part.activeSelf, "the greybox stays");
        }

        [Test]
        public void NoModelSet_ThePlayerStaysGreybox()
        {
            director.Models = null;
            director.RestartRun(5);

            Assert.IsFalse(Slot.HasModel);
        }

        [Test]
        public void TheBossKill_WithAGreyboxPlayer_StillEndsTheRun()
        {
            director.RestartRun(5);
            director.DebugEnterRoom(new MapCard(MapCardKind.Boss, 5));
            director.DebugDefeatAllEnemies();

            Assert.AreEqual(RunDirectorState.Victory, director.State);
        }
    }
}
#endif
