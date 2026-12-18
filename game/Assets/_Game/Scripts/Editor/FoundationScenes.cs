using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace Game.Editor
{
    public static partial class FoundationSetup
    {
        public const string Scenes = "Assets/_Game/Scenes/";

        public static void GenerateScenes()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating)
                throw new InvalidOperationException("Import or reload in progress");
            if (!AssetDatabase.IsValidFolder("Assets/_Game/Scenes"))
                AssetDatabase.CreateFolder("Assets/_Game", "Scenes");
#if UNITY_SERVER
            Create("ServerBootstrap", () => Root("Server", "ServerBootstrap"));
#else
            Create("ClientBootstrap", () =>
            {
                var root = Root("Client", "ClientBootstrap");
                var camera = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener));
                camera.tag = "MainCamera";
                camera.transform.SetParent(root.transform);
                camera.transform.position = new Vector3(0, 6, -16);
                camera.transform.LookAt(new Vector3(0, 1, 2));
            });
            Create("Lobby", Lobby);
            Create("Expedition_City", City);
#endif
            AssetDatabase.SaveAssets();
        }

        // Resolve only the assembly compiled for this target.
        private static GameObject Root(string role, string component)
        {
            var type = Type.GetType($"Game.{role}.{component}, Game.{role}", true);
            return new GameObject(role + "Root", type);
        }

        private static void Create(string name, Action populate)
        {
            string path = Scenes + name + ".unity";
            if (System.IO.File.Exists(path)) return;
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            populate();
            if (!EditorSceneManager.SaveScene(scene, path)) throw new InvalidOperationException(path);
        }

        private static void Lobby()
        {
            new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
            var canvas = new GameObject("Lobby", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvas.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvas.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280, 720);
            var background = Panel(canvas.transform, "Background", new Color(.05f, .07f, .08f));
            Label(background, "PROJECT ZONE", 90, 38);
            Label(background, "Development  /  Unity " + UnityEngine.Application.unityVersion, 38, 17);
            Label(background, "Ready", -102, 16);
            var button = Panel(background, "OpenTestSceneButton", new Color(.12f, .34f, .32f));
            button.anchorMin = button.anchorMax = Vector2.one * .5f;
            button.sizeDelta = new Vector2(300, 58);
            button.anchoredPosition = new Vector2(0, -38);
            button.gameObject.AddComponent<Button>().targetGraphic = button.GetComponent<Image>();
            button.gameObject.AddComponent(Type.GetType("Game.Client.LobbyView, Game.Client", true));
            Label(button, "Open Test Scene", 0, 21);
        }

        private static RectTransform Panel(Transform parent, string name, Color color)
        {
            var image = new GameObject(name, typeof(Image)).GetComponent<Image>();
            image.color = color;
            var rect = image.rectTransform;
            rect.SetParent(parent, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            return rect;
        }

        private static void Label(Transform parent, string value, float y, int size)
        {
            var label = new GameObject("Label", typeof(Text)).GetComponent<Text>();
            label.rectTransform.SetParent(parent, false);
            label.rectTransform.sizeDelta = new Vector2(640, 60);
            label.rectTransform.anchoredPosition = new Vector2(0, y);
            label.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            label.fontSize = size;
            label.alignment = TextAnchor.MiddleCenter;
            label.raycastTarget = false;
            label.text = value;
        }

        private static void City()
        {
            var world = new GameObject("Environment").transform;
            void Box(string name, Vector3 position, Vector3 scale, float angle = 0)
            {
                var box = GameObject.CreatePrimitive(PrimitiveType.Cube);
                box.name = name;
                box.transform.SetParent(world);
                box.transform.position = position;
                box.transform.localScale = scale;
                box.transform.rotation = Quaternion.Euler(angle, 0, 0);
            }
            Box("Ground", new Vector3(0,-.5f,0), new Vector3(40,1,40));
            Box("Wall", new Vector3(1,1,1), new Vector3(7,2,.4f));
            Box("Block A", new Vector3(-6,1,-4), new Vector3(3,2,3));
            Box("Block B", new Vector3(7,1.5f,8), new Vector3(4,3,4));
            Box("Ramp", new Vector3(6,1,-4), new Vector3(3,.25f,7), -17);
            Box("Interior Left", new Vector3(-10,2,9), new Vector3(.4f,4,8));
            Box("Interior Right", new Vector3(-3,2,9), new Vector3(.4f,4,8));
            Box("Interior Back", new Vector3(-6.5f,2,13), new Vector3(7,4,.4f));
            Box("Ceiling", new Vector3(-6.5f,4,9), new Vector3(7.4f,.3f,8));
            var sun = new GameObject("Sun", typeof(Light)).GetComponent<Light>();
            sun.type = LightType.Directional;
            sun.shadows = LightShadows.Hard;
            sun.transform.rotation = Quaternion.Euler(48,-34,0);
        }
    }
}
