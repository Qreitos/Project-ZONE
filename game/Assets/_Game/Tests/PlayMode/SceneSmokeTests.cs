using Game.Client;
using Game.Unity.Shared;
using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Game.Tests.PlayMode
{
    public sealed class SceneSmokeTests
    {
        private static void CheckPresentation()
        {
            Assert.AreEqual(1, Object.FindObjectsByType<ClientBootstrap>().Length);
            Assert.AreEqual(1, Camera.allCamerasCount);
            Assert.AreEqual(1, Object.FindObjectsByType<AudioListener>()
                .Count(l => l.isActiveAndEnabled));
        }

        [UnityTearDown]
        public IEnumerator Cleanup()
        {
            foreach (var root in Object.FindObjectsByType<ClientBootstrap>())
                Object.Destroy(root.gameObject);
            yield return null;
            var scene = SceneManager.GetActiveScene();
            if (scene.name == "Lobby" || scene.name == "ClientBootstrap" || scene.name == "Expedition_City")
            {
                SceneManager.CreateScene("SmokeCleanup");
                yield return SceneManager.UnloadSceneAsync(scene);
            }
        }

        private static IEnumerator LoadClient()
        {
            yield return SceneManager.LoadSceneAsync("ClientBootstrap");
            double deadline = Time.realtimeSinceStartupAsDouble + 15;
            while (Time.realtimeSinceStartupAsDouble < deadline)
            {
                if (SceneManager.GetActiveScene().name == "Lobby" &&
                    Object.FindAnyObjectByType<Button>()?.IsInteractable() == true) break;
                yield return null;
            }
            Assert.AreEqual("Lobby", SceneManager.GetActiveScene().name);
            Assert.IsTrue(Object.FindAnyObjectByType<Button>().IsInteractable());
            CheckPresentation();
        }

        [UnityTest]
        public IEnumerator ReloadKeepsOriginalClientAndPresentation()
        {
            yield return LoadClient();
            var root = Object.FindAnyObjectByType<ClientBootstrap>();
            var camera = Camera.main;
            var listener = Object.FindAnyObjectByType<AudioListener>();
            yield return LoadClient();
            Assert.AreSame(root, Object.FindAnyObjectByType<ClientBootstrap>());
            Assert.AreSame(camera, Camera.main);
            Assert.AreSame(listener, Object.FindAnyObjectByType<AudioListener>());
        }

        [UnityTest]
        public IEnumerator LoaderRejectsConcurrentTransition()
        {
            var loader = new UnitySceneLoader();
            var first = loader.LoadAsync("Lobby");
            var second = loader.LoadAsync("Expedition_City");
            yield return new WaitUntil(() => first.IsCompleted);
            Assert.IsFalse(first.IsFaulted);
            Assert.IsTrue(second.IsFaulted);
            Assert.IsInstanceOf<System.InvalidOperationException>(second.Exception.InnerException);
            Assert.AreEqual("Lobby", SceneManager.GetActiveScene().name);
        }

        [UnityTest]
        public IEnumerator ClientLoadsLobbyAndOpensSharedCity()
        {
            yield return LoadClient();
            Assert.IsTrue(Object.FindAnyObjectByType<Canvas>().isActiveAndEnabled);
            Assert.AreEqual(1, Object.FindObjectsByType<EventSystem>().Length);
            Assert.IsInstanceOf<InputSystemUIInputModule>(EventSystem.current.currentInputModule);
            var button = Object.FindAnyObjectByType<Button>();
            Assert.IsTrue(button.IsInteractable());
            ExecuteEvents.Execute(button.gameObject, new BaseEventData(EventSystem.current), ExecuteEvents.submitHandler);
            float deadline = Time.realtimeSinceStartup + 15;
            while (SceneManager.GetActiveScene().name != "Expedition_City" && Time.realtimeSinceStartup < deadline)
                yield return null;
            yield return null;
            var scene = SceneManager.GetActiveScene();
            Assert.AreEqual("Expedition_City", scene.name);
            CheckPresentation();
            Assert.IsTrue(GameObject.Find("Ground").GetComponent<Collider>().enabled);
            foreach (var root in scene.GetRootGameObjects())
                foreach (var component in root.GetComponentsInChildren<Component>(true))
                    Assert.IsTrue(component != null);
        }
    }
}
