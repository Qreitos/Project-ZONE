#if UNITY_EDITOR
using System;
using System.Linq;
using Fusion;
using Net003;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Net007
{
    public static class PrepareProfile
    {
        public static void Install()
        {
            PrepareScene.Install();
            var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            var root = new GameObject("NET007 profiling");
            root.AddComponent<NetworkObject>();
            var meter = root.AddComponent<ProfileMeter>();
            meter.Players = UnityEngine.Object.FindObjectsByType<MotorAvatar>(FindObjectsInactive.Include)
                .OrderBy(player => player.Slot).ToArray();
            if (scene.path != Net001.Session.Map || meter.Players.Length != 2 ||
                !EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException();
            Debug.Log("ZONE NET007 scene prepared");
        }
    }
}
#endif
