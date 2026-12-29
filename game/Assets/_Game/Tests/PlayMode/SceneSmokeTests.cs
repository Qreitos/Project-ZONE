using Game.Client;
using Game.Unity.Shared;
using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Game.Tests.PlayMode
{
    public sealed class SceneSmokeTests
    {
        private Keyboard keyboard;
        private Mouse mouse;
        private InputSettings originalSettings;

        private void AddKeyboard()
        {
#if UNITY_EDITOR
            // Batchmode has no focused Game view. Route synthetic events to the player loop.
            originalSettings = InputSystem.settings;
            var settings = Object.Instantiate(originalSettings);
            settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            settings.editorInputBehaviorInPlayMode =
                InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            InputSystem.settings = settings;
#endif
            keyboard = InputSystem.AddDevice<Keyboard>();
        }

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
            if (keyboard != null) InputSystem.RemoveDevice(keyboard);
            if (mouse != null) InputSystem.RemoveDevice(mouse);
            keyboard = null;
            mouse = null;
            if (originalSettings)
            {
                var temporary = InputSystem.settings;
                InputSystem.settings = originalSettings;
                originalSettings = null;
                Object.Destroy(temporary);
            }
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

        private static IEnumerator OpenCity()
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
            Assert.AreEqual(1, Object.FindObjectsByType<LocalPlayer>().Length);
        }

        [UnityTest]
        public IEnumerator ClientLoadsLobbyAndOpensSharedCity()
        {
            yield return OpenCity();
            var scene = SceneManager.GetActiveScene();
            Assert.IsTrue(GameObject.Find("Ground").GetComponent<Collider>().enabled);
            foreach (var root in scene.GetRootGameObjects())
                foreach (var component in root.GetComponentsInChildren<Component>(true))
                    Assert.IsTrue(component != null);
        }

        private IEnumerator Press(params Key[] keys)
        {
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(keys));
            yield return null;
            yield return null;
        }

        [UnityTest]
        public IEnumerator CapsLockSelectsRunAndShiftOnlyOverridesWhileHeld()
        {
            yield return OpenCity();
            AddKeyboard();
            var player = Object.FindAnyObjectByType<LocalPlayer>().transform;
            IEnumerator CheckSpeed(float expected, params Key[] keys)
            {
                yield return Press(keys);
                float start = player.position.x;
                double time = Time.timeAsDouble;
                yield return new WaitForSeconds(0.45f);
                double seconds = Time.timeAsDouble - time;
                Assert.AreEqual(expected * seconds, player.position.x - start, expected / 30f + 0.02f);
            }
            yield return CheckSpeed(2f, Key.D);
            yield return CheckSpeed(4f, Key.D, Key.CapsLock);
            yield return CheckSpeed(6f, Key.D, Key.RightShift);
            yield return CheckSpeed(4f, Key.D);
            yield return CheckSpeed(2f, Key.D, Key.CapsLock);
        }

        [UnityTest]
        public IEnumerator RapidPressesKeepTheirOrderBetweenFrames()
        {
            yield return OpenCity();
            AddKeyboard();
            var body = Object.FindAnyObjectByType<LocalPlayer>().GetComponent<CharacterController>();
            foreach (var key in new[] { Key.Z, Key.C, Key.CapsLock, Key.CapsLock })
            {
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(key));
                InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            }
            yield return null;
            yield return null;
            Assert.AreEqual(1.2f, body.height, 0.001f);
            yield return Press(Key.C);
            yield return Press(Key.D);
            float start = body.transform.position.x;
            double time = Time.timeAsDouble;
            yield return new WaitForSeconds(0.3f);
            Assert.AreEqual(2 * (Time.timeAsDouble - time), body.transform.position.x - start, 0.09);
        }

        [UnityTest]
        public IEnumerator FallingOffGreyboxReturnsToStart()
        {
            yield return OpenCity();
            var body = Object.FindAnyObjectByType<LocalPlayer>().GetComponent<CharacterController>();
            body.Move(Vector3.back * 15);
            Assert.Less(body.transform.position.z, -20);
            yield return new WaitForSeconds(2);
            Assert.AreEqual(-8, body.transform.position.z, 0.01f);
            Assert.AreEqual(0, body.transform.position.y, 0.05f);
        }

        [UnityTest]
        public IEnumerator CameraEasesThroughEveryPostureAndReversesFromCurrentHeight()
        {
            yield return OpenCity();
            AddKeyboard();
            var view = Camera.main.transform;
            var body = Object.FindAnyObjectByType<LocalPlayer>().GetComponent<CharacterController>();
            float EyeHeight() => view.position.y - body.transform.position.y;
            float savedDelta = Time.captureDeltaTime;
            try
            {
                Time.captureDeltaTime = 1f / 60f;
                yield return new WaitForSeconds(0.1f);
                IEnumerator Change(Key key, float target)
                {
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState(key));
                    yield return null;
                    // This is the last rendered view before LateUpdate processes the new posture.
                    float start = EyeHeight();
                    float direction = Mathf.Sign(target - start);
                    yield return null;
                    float previous = EyeHeight();
                    Assert.Greater((previous - start) * direction, 0);
                    Assert.Less(Mathf.Abs(previous - start), 0.1f, "First frame jumped");
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                    for (int i = 0; i < 36; i++)
                    {
                        yield return null;
                        float current = EyeHeight();
                        Assert.That((current - previous) * direction, Is.InRange(-0.001f, 0.08f));
                        Assert.GreaterOrEqual((target - current) * direction, -0.001f);
                        previous = current;
                    }
                    Assert.AreEqual(target, EyeHeight(), 0.002f);
                }

                yield return Change(Key.C, 1.04f);
                yield return Change(Key.Z, 0.5f);
                yield return Change(Key.C, 1.04f);
                yield return Change(Key.C, 1.64f);
                yield return Change(Key.Z, 0.5f);
                yield return Change(Key.Z, 1.64f);
                yield return Press(Key.Z);
                yield return Press();
                yield return new WaitForSeconds(0.1f);
                Assert.That(EyeHeight(), Is.InRange(0.6f, 1.55f));
                yield return Change(Key.Z, 1.64f);
            }
            finally
            {
                Time.captureDeltaTime = savedDelta;
            }
        }

        [UnityTest]
        public IEnumerator MovingIntoLowCoverDoesNotSnapTheView() => MoveUnderCover(2f);

        [UnityTest]
        public IEnumerator MovingUnderThinBeamDoesNotSnapTheView() => MoveUnderCover(0.04f);

        private IEnumerator MoveUnderCover(float depth)
        {
            yield return OpenCity();
            AddKeyboard();
            var view = Camera.main.transform;
            var body = Object.FindAnyObjectByType<LocalPlayer>().GetComponent<CharacterController>();
            var ceiling = GameObject.CreatePrimitive(PrimitiveType.Cube);
            float edge = body.transform.position.z + 0.31f;
            ceiling.transform.position = new Vector3(body.transform.position.x,
                body.transform.position.y + 0.77f, edge + depth * 0.5f);
            ceiling.transform.localScale = new Vector3(3, 0.1f, depth);
            Physics.SyncTransforms();
            float savedDelta = Time.captureDeltaTime;
            try
            {
                Time.captureDeltaTime = 1f / 60f;
                yield return new WaitForSeconds(0.1f);
                float previous = view.position.y;
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.W, Key.Z));
                for (int i = 0; i < 45; i++)
                {
                    yield return null;
                    Assert.Less(Mathf.Abs(view.position.y - previous), 0.16f);
                    if (view.position.z >= edge && view.position.z <= edge + depth)
                        Assert.Less(view.position.y, ceiling.transform.position.y - 0.17f);
                    previous = view.position.y;
                }
                Assert.Greater(view.position.z, edge);
                Assert.Less(view.position.y, ceiling.transform.position.y - 0.17f);
            }
            finally
            {
                Time.captureDeltaTime = savedDelta;
            }
        }

        [UnityTest]
        public IEnumerator DescendingViewStaysBelowLowCoverAndBlockedRiseDoesNotLiftIt()
        {
            yield return OpenCity();
            AddKeyboard();
            var view = Camera.main.transform;
            var body = Object.FindAnyObjectByType<LocalPlayer>().GetComponent<CharacterController>();
            float savedDelta = Time.captureDeltaTime;
            try
            {
                Time.captureDeltaTime = 1f / 30f;
                yield return new WaitForSeconds(0.1f);
                yield return Press(Key.Z);
                Assert.Greater(view.position.y, 1.4f);
                // Simulate entering a low opening before the camera reaches prone height.
                var ceiling = GameObject.CreatePrimitive(PrimitiveType.Cube);
                ceiling.transform.position = body.transform.position + Vector3.up;
                ceiling.transform.localScale = new Vector3(3, 0.1f, 3);
                Physics.SyncTransforms();
                yield return Press();
                Assert.Less(view.position.y, body.transform.position.y + 0.85f);
                yield return new WaitForSeconds(0.5f);
                yield return Press(Key.Z);
                yield return new WaitForSeconds(0.25f);
                Assert.AreEqual(0.66f, body.height, 0.001f);
                Assert.AreEqual(0.5f, view.position.y - body.transform.position.y, 0.002f);
            }
            finally
            {
                Time.captureDeltaTime = savedDelta;
            }
        }

        [UnityTest]
        public IEnumerator PostureKeysOnlyToggleOnceAndRespectCeiling()
        {
            yield return OpenCity();
            AddKeyboard();
            var body = Object.FindAnyObjectByType<LocalPlayer>().GetComponent<CharacterController>();
            float standing = body.height;
            yield return Press(Key.C);
            float crouching = body.height;
            Assert.Less(crouching, standing);
            yield return Press(Key.Z);
            Assert.Less(body.height, crouching);
            Assert.AreEqual(0, body.center.y - body.height / 2, 0.001f);
            yield return new WaitForSeconds(0.55f);
            Assert.Less(Camera.main.transform.position.y, body.height);

            var ceiling = GameObject.CreatePrimitive(PrimitiveType.Cube);
            ceiling.transform.position = body.transform.position + Vector3.up * 1.5f;
            ceiling.transform.localScale = new Vector3(3, 0.1f, 3);
            Physics.SyncTransforms();
            yield return Press(Key.C);
            Assert.AreEqual(crouching, body.height);
            yield return Press();
            yield return Press(Key.C);
            Assert.AreEqual(crouching, body.height);
            Object.Destroy(ceiling);
            yield return Press();
            yield return Press(Key.C);
            Assert.AreEqual(standing, body.height);
        }

        [UnityTest]
        public IEnumerator LeanStopsAtCoverAndMouseControlsView()
        {
            yield return OpenCity();
            AddKeyboard();
            mouse = InputSystem.AddDevice<Mouse>();
            var view = Camera.main.transform;
            var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            wall.transform.position = view.position + Vector3.right * 0.4f;
            wall.transform.localScale = new Vector3(0.1f, 3, 3);
            Physics.SyncTransforms();
            yield return Press(Key.Q);
            yield return new WaitForSeconds(0.3f);
            Assert.Less(view.position.x, -0.3f);
            yield return Press(Key.Q, Key.E);
            yield return new WaitForSeconds(0.3f);
            Assert.AreEqual(0, view.position.x, 0.01f);
            yield return Press(Key.E);
            yield return new WaitForSeconds(0.3f);
            Assert.Greater(view.position.x, 0.05f);
            Assert.Less(view.position.x, 0.3f);
            yield return Press();
            yield return new WaitForSeconds(0.3f);
            Assert.AreEqual(0, view.position.x, 0.01f);
            InputSystem.QueueDeltaStateEvent(mouse.delta, new Vector2(150, 100));
            yield return null;
            yield return null;
            Assert.Greater(view.forward.x, 0.1f);
            Assert.Greater(view.forward.y, 0.05f);
        }

        [UnityTest]
        public IEnumerator FocusLossStopsHeldInputAndLobbyRestoresCamera()
        {
            yield return OpenCity();
            AddKeyboard();
            mouse = InputSystem.AddDevice<Mouse>();
            var player = Object.FindAnyObjectByType<LocalPlayer>();
            var view = Camera.main;
            var start = player.transform.position;
            yield return Press(Key.W, Key.LeftShift, Key.Q);
            yield return new WaitForSeconds(0.2f);
            Assert.Greater(player.transform.position.z, start.z);
            player.SendMessage("OnApplicationFocus", false);
            player.SendMessage("OnApplicationFocus", true);
            float stopped = player.transform.position.z;
            yield return new WaitForSeconds(0.2f);
            Assert.AreEqual(stopped, player.transform.position.z, 0.001f);
            Assert.AreEqual(0, view.transform.position.x, 0.01f);
            InputSystem.QueueStateEvent(mouse, new MouseState().WithButton(MouseButton.Left));
            yield return new WaitForSeconds(0.2f);
            Assert.Greater(player.transform.position.z, stopped);
            yield return LoadClient();
            Assert.IsFalse(player);
            Assert.AreSame(view, Camera.main);
            Assert.AreEqual(0.3f, view.nearClipPlane, 0.001f);
            Assert.AreEqual(new Vector3(0, 6, -16), view.transform.localPosition);
            Assert.Less(Vector3.Angle(view.transform.forward, new Vector3(0, -5, 18)), 0.1f);
        }

        [UnityTest]
        public IEnumerator MotorStopsAtWallAndMovesAlongYaw()
        {
            yield return OpenCity();
            var root = new GameObject("Motor test");
            root.transform.position = new Vector3(1, 0.02f, -2);
            var motor = new CharacterMotor(root.AddComponent<CharacterController>());
            motor.State.SetHeld(forward: true);
            for (int i = 0; i < 90; i++) motor.Step(0, 1f / 30f);
            Assert.That(root.transform.position.z, Is.InRange(0.45f, 0.6f));
            for (int i = 0; i < 30; i++) motor.Step(90, 1f / 30f);
            Assert.AreEqual(3f, root.transform.position.x, 0.05f);
            Assert.AreEqual(0, root.transform.position.y, 0.05f);
        }
    }
}
