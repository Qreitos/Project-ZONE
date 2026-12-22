#if UNITY_EDITOR
using System;
using System.Reflection;
using Fusion;
using Fusion.Photon.Realtime;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Assert = NUnit.Framework.Assert;

namespace Net000.Tests
{
    public sealed class InspectorTests
    {
        [Test]
        public void FusionMenusSelectImportedSettings()
        {
            const string root = "Assets/Photon/Fusion/Resources/";
            var previous = Selection.objects;
            try
            {
                Selection.activeObject = null;
                Assert.IsTrue(EditorApplication.ExecuteMenuItem("Tools/Fusion/Network Project Config"));
                var config = Selection.activeObject as NetworkProjectConfigAsset;
                Assert.IsTrue(config != null);
                Assert.AreEqual(AssetDatabase.LoadAssetAtPath<NetworkProjectConfigAsset>(
                    root + "NetworkProjectConfig.fusion"), config);
                CollectionAssert.Contains(config.Config.AssembliesToWeave, "PhotonVoice.Fusion");
                Assert.IsTrue(EditorApplication.ExecuteMenuItem("Tools/Fusion/Realtime Settings"));
                Assert.IsInstanceOf<PhotonAppSettings>(Selection.activeObject);
                Assert.AreEqual(AssetDatabase.LoadAssetAtPath<PhotonAppSettings>(
                    root + "PhotonAppSettings.asset"), Selection.activeObject);
            }
            finally
            {
                Selection.objects = previous;
            }
        }

        private sealed class MatrixWindow : EditorWindow
        {
            public SerializedObject Data;
            public int Repaints;
            public Action DrawBinding;

            private void OnGUI()
            {
                if (DrawBinding != null) DrawBinding();
                else if (Data != null)
                {
                    Data.Update();
                    EditorGUI.PropertyField(new Rect(0, 0, 400, 250), Data.FindProperty("Matrix"));
                    Data.ApplyModifiedProperties();
                }
                else return;
                if (Event.current.type == EventType.Repaint) Repaints++;
            }

            public void Draw()
            {
                ShowUtility();
                SendEvent(new Event { type = EventType.Layout });
                SendEvent(new Event { type = EventType.Repaint });
                Assert.Positive(Repaints);
            }

            public void ClickPair()
            {
                // In build 2500 the first cell pairs row A with the last column B.
                var center = new Vector2(118, EditorGUIUtility.singleLineHeight + 118);
                foreach (var type in new[] { EventType.MouseDown, EventType.MouseUp })
                    SendEvent(new Event { type = type, mousePosition = center, button = 0, clickCount = 1 });
            }
        }

        [Test]
        public void FusionMatrixDrawerTogglesAndRestoresPair()
        {
            var data = ScriptableObject.CreateInstance<InspectorMatrixData>();
            var window = ScriptableObject.CreateInstance<MatrixWindow>();
            try
            {
                using var serialized = new SerializedObject(data);
                window.Data = serialized;
                window.Draw();
                CollectionAssert.AreEqual(new[] { 0, 0 }, data.Matrix);
                window.ClickPair();
                CollectionAssert.AreEqual(new[] { 2, 1 }, data.Matrix);
                window.ClickPair();
                CollectionAssert.AreEqual(new[] { 0, 0 }, data.Matrix);
            }
            finally
            {
                window.Data = null;
                window.Close();
                UnityEngine.Object.DestroyImmediate(data);
            }
        }

        [Test]
        public void FusionUnityInternalMatrixDrawCompletesRepaint()
        {
            // Fusion's own property drawer uses a different matrix implementation.
            var type = Type.GetType("Fusion.Editor.UnityInternal+LayerMatrixGUI, Fusion.Unity.Editor", true);
            var draw = type.GetMethod("Draw", BindingFlags.Public | BindingFlags.Static);
            var parameters = draw.GetParameters();
            int readsOnRepaint = 0;
            Func<int, int, bool> get = (a, b) =>
            {
                if (Event.current.type == EventType.Repaint) readsOnRepaint++;
                return false;
            };
            Action<int, int, bool> set = (a, b, value) => { };
            var args = new object[]
            {
                new GUIContent("NET-000"),
                Delegate.CreateDelegate(parameters[1].ParameterType, get.Target, get.Method),
                Delegate.CreateDelegate(parameters[2].ParameterType, set.Target, set.Method)
            };
            var window = ScriptableObject.CreateInstance<MatrixWindow>();
            try
            {
                window.DrawBinding = () => draw.Invoke(null, args);
                window.Draw();
                Assert.Positive(readsOnRepaint, "Expected Unity to read cells during Repaint");
            }
            finally
            {
                window.Close();
            }
        }
    }
}
#endif
