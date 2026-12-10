using System;
using System.Collections;
using DeckArpg.Gameplay;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace DeckArpg.Tests.PlayMode
{
    /// <summary>
    /// Base fixture for tests that drive the M3 run scene: loads <c>M3_Run</c> before each test (after its Start ran)
    /// and finds the <see cref="RunDirector"/>. Afterwards it unloads the scene into a fresh empty one, so live enemies
    /// can't affect later fixtures. Derived fixtures grab their extra objects in <see cref="OnRunLoaded"/>.
    /// </summary>
    public abstract class RunSceneTest
    {
        protected const string SceneName = "M3_Run";
        protected RunDirector director;

        [UnitySetUp]
        public IEnumerator LoadRunScene()
        {
            Time.timeScale = 1f;
            SceneManager.sceneLoaded += HandleSceneLoaded;
            try
            {
                yield return SceneManager.LoadSceneAsync(SceneName);
            }
            finally
            {
                SceneManager.sceneLoaded -= HandleSceneLoaded;
            }
            yield return null; // let Start run
            director = Object.FindAnyObjectByType<RunDirector>();
            Assert.IsNotNull(director, "RunDirector missing from M3_Run.");
            OnRunLoaded();
        }

        /// <summary>Runs right after the scene loaded and <see cref="director"/> was found.</summary>
        protected virtual void OnRunLoaded() { }

        /// <summary>
        /// Runs after the scene's Awake and before its Start, so a fixture can change what the first run starts with (the
        /// player's model is equipped once, in Start). <see cref="director"/> is not set yet.
        /// </summary>
        protected virtual void BeforeRunStart(RunDirector runDirector) { }

        private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (scene.name != SceneName) return;
            var found = Object.FindAnyObjectByType<RunDirector>();
            if (found != null) BeforeRunStart(found);
        }

        [UnityTearDown]
        public IEnumerator UnloadRunScene()
        {
            Time.timeScale = 1f;
            var scene = SceneManager.GetSceneByName(SceneName);
            if (!scene.IsValid() || !scene.isLoaded) yield break;
            var empty = SceneManager.CreateScene("Empty_" + Guid.NewGuid().ToString("N"));
            SceneManager.SetActiveScene(empty);
            yield return SceneManager.UnloadSceneAsync(scene);
        }
    }
}
