using DeckArpg.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace DeckArpg.Tests.EditMode
{
    /// <summary>The character import helpers in <see cref="ArtImportRules"/> (docs/specs/m5.3-pipeline-pilot.md).</summary>
    public class CharacterImportRulesTests
    {
        [TestCase("Armature|Swing", "Swing")]
        [TestCase("Blot|Armature|Idle", "Idle")]
        [TestCase("Walk", "Walk")]
        [TestCase("", "")]
        [TestCase(null, null)]
        public void ClipName_IsTheActionNameAfterTheLastBar(string take, string expected) =>
            Assert.AreEqual(expected, ArtImportRules.ClipName(take));

        [TestCase("Idle", true)]
        [TestCase("Walk", true)]
        [TestCase("WindUp", false)]
        [TestCase("Swing", false)]
        [TestCase("Hit", false)]
        [TestCase("Death", false)]
        public void OnlyIdleAndWalk_Loop(string clip, bool loops) =>
            Assert.AreEqual(loops, ArtImportRules.IsLoopingClip(clip));

        // Nico's clips (docs/specs/m5.4b-nico.md): Dash, Death and Victory hold; the rest play once.
        [TestCase("Run", true)]
        [TestCase("Stun", true)]
        [TestCase("Reload", true)]
        [TestCase("Dash", false)]
        [TestCase("Heal", false)]
        [TestCase("Victory", false)]
        [TestCase("Attack_Strike", false)]
        [TestCase("Sleight_Throw", false)]
        public void PlayerClips_IdleRunStunAndReload_Loop(string clip, bool loops) =>
            Assert.AreEqual(loops, ArtImportRules.IsLoopingClip(clip));

        // Belfry's clips (docs/specs/m5.4c-belfry.md): Slump and Rewind hold a state, so they loop; the rest play once.
        [TestCase("Slump", true)]
        [TestCase("Rewind", true)]
        [TestCase("Chime", false)]
        [TestCase("SleightWindup", false)]
        [TestCase("Sleight", false)]
        public void BelfryClips_SlumpAndRewind_Loop(string clip, bool loops) =>
            Assert.AreEqual(loops, ArtImportRules.IsLoopingClip(clip));

        // Only the player's and the boss's atlases get 256 px (m5.4b-nico.md, m5.4c-belfry.md); every other character
        // texture stays 128.
        [TestCase("Assets/_Project/Art/Textures/Characters/nico.png", 256)]
        [TestCase("Assets/_Project/Art/Textures/Characters/belfry.png", 256)]
        [TestCase("Assets/_Project/Art/Textures/Characters/blot.png", 128)]
        [TestCase("Assets/_Project/Art/Textures/Characters/nico_extra.png", 128)]
        [TestCase("Assets/_Project/Art/Textures/nico.png", 128)]
        [TestCase("Assets/_Project/Art/Textures/Props/nico.png", 64)]
        public void PlayerAndBossAtlases_AreCappedAt256_OtherTexturesKeepTheirCaps(string path, int max) =>
            Assert.AreEqual(max, ArtImportRules.MaxTextureSizeFor(path));

        [TestCase("Assets/_Project/Art/Models/Characters/blot.fbx", true)]
        [TestCase("Assets/_Project/Art/Models/Props/prop_chest.fbx", false)]
        [TestCase("Assets/_Project/Art/Models/blot.fbx", false)]
        public void IsCharacter_OnlyUnderTheCharactersFolder(string path, bool expected) =>
            Assert.AreEqual(expected, ArtImportRules.IsCharacter(path));

        [Test]
        public void MakeStepped_HoldsEachKeyUntilTheNext()
        {
            var clip = new AnimationClip();
            var position = EditorCurveBinding.FloatCurve("hips", typeof(Transform), "m_LocalPosition.y");
            var rotation = EditorCurveBinding.FloatCurve("hips", typeof(Transform), "m_LocalRotation.z");
            AnimationUtility.SetEditorCurve(clip, position, AnimationCurve.Linear(0f, 0f, 1f, 1f));
            AnimationUtility.SetEditorCurve(clip, rotation, AnimationCurve.EaseInOut(0f, 0f, 0.5f, 0.7f));
            try
            {
                ArtImportRules.MakeStepped(clip);

                var y = AnimationUtility.GetEditorCurve(clip, position);
                Assert.AreEqual(0f, y.Evaluate(0.5f), 1e-6f, "between keys: the earlier key");
                Assert.AreEqual(0f, y.Evaluate(0.999f), 1e-6f, "just before the next key");
                Assert.AreEqual(1f, y.Evaluate(1f), 1e-6f, "on the next key");
                var z = AnimationUtility.GetEditorCurve(clip, rotation);
                Assert.AreEqual(0f, z.Evaluate(0.25f), 1e-6f, "quaternion components step too");
                Assert.AreEqual(0.7f, z.Evaluate(0.5f), 1e-6f);
            }
            finally
            {
                Object.DestroyImmediate(clip);
            }
        }

        [Test]
        public void MakeStepped_EmptyClip_DoesNothing()
        {
            var clip = new AnimationClip();
            try
            {
                Assert.DoesNotThrow(() => ArtImportRules.MakeStepped(clip));
                Assert.IsEmpty(AnimationUtility.GetCurveBindings(clip));
            }
            finally
            {
                Object.DestroyImmediate(clip);
            }
        }
    }
}
