#if UNITY_EDITOR
using System;
using Fusion;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Net001
{
    public static class PrepareScene
    {
        // Check the imported MonoScript after a profile change, before packaging the scene.
        public static void ValidateBinding()
        {
            const string path = "Assets/Net001/SessionCounter.cs";
            var script = AssetDatabase.LoadAssetAtPath<MonoScript>(path);
            var scene = EditorSceneManager.OpenScene(Session.Map);
            var counter = SessionCounter.FindInScene();
            if (!script || script.GetClass() != typeof(SessionCounter) ||
                !counter || counter.gameObject.scene != scene || MonoScript.FromMonoBehaviour(counter) != script ||
                !counter.GetComponent<NetworkObject>() ||
                GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(counter.gameObject) != 0)
                throw new InvalidOperationException("NET001 scene script binding invalid");
            Debug.Log("ZONE NET001 scene binding verified");
        }

        public static void Install()
        {
            var scene = EditorSceneManager.OpenScene(Session.Map);
            if (UnityEngine.Object.FindAnyObjectByType<SessionCounter>())
                throw new InvalidOperationException("Unexpected existing probe");
            var probe = new GameObject("NET001 counter");
            probe.AddComponent<NetworkObject>();
            probe.AddComponent<SessionCounter>();
            // Fusion bakes the scene object on save. Only run in the disposable project.
            if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Save failed");
            Debug.Log("ZONE NET001 scene prepared");
        }
    }
}
#endif
