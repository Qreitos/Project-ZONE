#if UNITY_EDITOR
using System;
using System.Linq;
using Fusion;
using Net003;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Net005
{
    public static class PrepareCombat
    {
        public static void Install()
        {
            PrepareScene.Install();
            var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            var root = new GameObject("NET005 combat");
            root.AddComponent<NetworkObject>();
            var combat = root.AddComponent<CombatRange>();
            combat.Players = UnityEngine.Object.FindObjectsByType<MotorAvatar>(FindObjectsInactive.Include)
                .OrderBy(p => p.Slot).ToArray();
            var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            wall.name = "NET005 thin barrier";
            wall.transform.position = new Vector3(-.5f, 1, -9.91f);
            wall.transform.localScale = new Vector3(.02f, 2, .5f);
            wall.GetComponent<Renderer>().sharedMaterial = GameObject.Find("Ground").GetComponent<Renderer>().sharedMaterial;
            if (scene.path != Net001.Session.Map || combat.Players.Length != 2 ||
                !EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException();
            Debug.Log("ZONE NET005 scene prepared");
        }
    }
}
#endif
