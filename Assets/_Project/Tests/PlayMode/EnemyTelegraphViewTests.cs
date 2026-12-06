using System.Collections;
using System.Collections.Generic;
using DeckArpg.Core;
using DeckArpg.Gameplay;
using DeckArpg.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace DeckArpg.Tests.PlayMode
{
    /// <summary>
    /// Enemy numbers (telegraphed value, HP, boss Sleight) draw on a screen-space overlay above the DS image and stay
    /// inside the screen, so fog, dither, the low-res upscale and scenery never hide them.
    /// </summary>
    public class EnemyTelegraphViewTests
    {
        private readonly List<Object> spawned = new List<Object>();

        [SetUp]
        public void SetUp()
        {
            Time.timeScale = 1f;
            var camGo = new GameObject("TelegraphTestCamera") { tag = "MainCamera" };
            spawned.Add(camGo);
            camGo.AddComponent<Camera>();
            camGo.transform.position = new Vector3(0f, 14f, -14f);
            camGo.transform.LookAt(Vector3.zero);
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var o in spawned) if (o != null) Object.Destroy(o);
            spawned.Clear();
            Time.timeScale = 1f;
        }

        private TrainingDummyEnemy Enemy(string name, int cardValue, out EnemyTelegraphView view, bool boss = false)
        {
            var go = new GameObject(name);
            spawned.Add(go);
            go.AddComponent<CharacterController>();
            var body = go.AddComponent<TrainingDummyEnemy>();
            body.RespawnOnDeath = false;
            view = go.AddComponent<EnemyTelegraphView>();
            if (boss)
            {
                go.AddComponent<BossEnemy>();
                go.AddComponent<BossTelegraphFx>();
            }
            var cards = new List<CardData>();
            for (int i = 0; i < 15; i++)
            {
                var data = CardData.Create($"{name}_{i}", cardValue, CardShape.Arcana, Element.Physical);
                cards.Add(data);
                spawned.Add(data);
            }
            body.Deck.SetStartingDeck(cards, newSeed: 4);
            return body;
        }

        /// <summary>A yield resumes before LateUpdate: freeze time and wait two frames so the view has redrawn.</summary>
        private static IEnumerator Redrawn()
        {
            Time.timeScale = 0f;
            yield return null;
            yield return null;
        }

        [UnityTest]
        public IEnumerator Telegraph_ShowsValueAndHp_OnTheScreenOverlay_NotInTheWorld()
        {
            var enemy = Enemy("OverlayDummy", 7, out var view);
            yield return null;
            enemy.ForceTelegraph();
            yield return Redrawn();

            var canvas = EnemyTelegraphView.SharedCanvas;
            Assert.IsNotNull(canvas);
            Assert.AreEqual(RenderMode.ScreenSpaceOverlay, canvas.renderMode);
            Assert.AreSame(canvas, view.Widget.GetComponentInParent<Canvas>().rootCanvas);
            Assert.AreEqual(0, enemy.GetComponentsInChildren<Canvas>(true).Length, "no world-space canvas on the enemy");
            Assert.IsTrue(view.IsShowing);
            Assert.AreEqual("7", view.ValueText);
            StringAssert.StartsWith("HP ", view.HpText);
        }

        [UnityTest]
        public IEnumerator EnemyOutsideTheView_LabelIsKeptInsideTheScreen()
        {
            var enemy = Enemy("FarDummy", 4, out var view);
            enemy.transform.position = new Vector3(300f, 0f, 0f);
            yield return null;
            enemy.ForceTelegraph();
            yield return Redrawn();

            Assert.IsTrue(view.IsShowing);
            var bounds = ((RectTransform)EnemyTelegraphView.SharedCanvas.transform).rect;
            var p = view.Widget.anchoredPosition;
            float half = view.Widget.rect.width * 0.5f;
            Assert.LessOrEqual(p.x + half, bounds.xMax, "the label is pushed back inside the right edge");
            Assert.GreaterOrEqual(p.x - half, bounds.xMin);
            Assert.LessOrEqual(p.y, bounds.yMax);
            Assert.GreaterOrEqual(p.y, bounds.yMin);
        }

        [UnityTest]
        public IEnumerator EnemyAboveTheView_LabelStaysBelowTheRunHudStrip()
        {
            var enemy = Enemy("HighDummy", 4, out var view);
            enemy.transform.position = new Vector3(0f, 0f, 300f); // far up-screen, past the top edge
            yield return null;
            enemy.ForceTelegraph();
            yield return Redrawn();

            Assert.IsTrue(view.IsShowing);
            var bounds = ((RectTransform)EnemyTelegraphView.SharedCanvas.transform).rect;
            float top = view.Widget.anchoredPosition.y + view.Widget.rect.height * 0.5f;
            Assert.LessOrEqual(top, bounds.yMax - RunHudStripView.BottomFromTop, "the strip would cover the value");
        }

        [UnityTest]
        public IEnumerator BossSleight_ShowsOnTheOverlay_AndTheWorldTextIsHidden()
        {
            var enemy = Enemy("OverlayBoss", 5, out var view, boss: true);
            var boss = enemy.GetComponent<BossEnemy>();
            var fx = enemy.GetComponent<BossTelegraphFx>();
            yield return null;
            Assert.IsTrue(boss.ForceSleight());
            yield return Redrawn();

            Assert.AreEqual("SLEIGHT 15", fx.LabelText);
            Assert.AreEqual("SLEIGHT 15", view.SleightText);
            Assert.IsFalse(fx.DrawLabelInWorld);
            var worldText = fx.Root.GetComponentInChildren<TextMesh>(true);
            Assert.IsFalse(worldText.GetComponent<MeshRenderer>().enabled, "the low-res world copy is not rendered");
            Assert.AreSame(EnemyTelegraphView.SharedCanvas, view.SleightLabel.GetComponentInParent<Canvas>().rootCanvas);
        }

        [UnityTest]
        public IEnumerator NoSleight_ShowsNoSleightLabel()
        {
            var enemy = Enemy("QuietBoss", 5, out var view, boss: true);
            yield return null;
            enemy.ForceTelegraph();
            yield return Redrawn();

            Assert.AreEqual("", view.SleightText);
            Assert.IsFalse(view.SleightLabel.gameObject.activeSelf);
        }

        [UnityTest]
        public IEnumerator DestroyingTheLastEnemy_RemovesTheOverlay()
        {
            var a = Enemy("DummyA", 3, out _);
            var b = Enemy("DummyB", 3, out _);
            yield return null;
            var canvas = EnemyTelegraphView.SharedCanvas;
            Assert.IsNotNull(canvas);

            Object.Destroy(a.gameObject);
            yield return null;
            Assert.IsTrue(canvas != null, "still in use by the other enemy");

            Object.Destroy(b.gameObject);
            yield return null;
            Assert.IsTrue(canvas == null, "the shared overlay goes with the last enemy");
        }

        [Test]
        public void ClampInside_KeepsTheBoxInsideTheBounds()
        {
            var bounds = new Rect(-960f, -540f, 1920f, 1080f);
            Assert.AreEqual(new Vector2(0f, 0f),
                EnemyTelegraphView.ClampInside(Vector2.zero, bounds, 100f, 80f, 50f, 10f), "inside: unchanged");
            Assert.AreEqual(new Vector2(850f, 480f),
                EnemyTelegraphView.ClampInside(new Vector2(5000f, 5000f), bounds, 100f, 80f, 50f, 10f));
            Assert.AreEqual(new Vector2(-850f, -450f),
                EnemyTelegraphView.ClampInside(new Vector2(-5000f, -5000f), bounds, 100f, 80f, 50f, 10f));
        }

        [Test]
        public void ClampInside_BoxWiderThanTheBounds_IsCentred()
        {
            var bounds = new Rect(0f, 0f, 100f, 100f);
            Assert.AreEqual(new Vector2(50f, 20f),
                EnemyTelegraphView.ClampInside(new Vector2(90f, 20f), bounds, 80f, 5f, 5f, 0f));
        }
    }
}
