#if UNITY_EDITOR
using System;
using System.Linq;
using Fusion;
using Net003;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Net006
{
    public static class PrepareExtraction
    {
        public static void Install()
        {
            PrepareScene.Install();
            var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            var root = new GameObject("NET006 extraction");
            root.AddComponent<NetworkObject>();
            var gate = root.AddComponent<ExtractionGate>();
            gate.Players = UnityEngine.Object.FindObjectsByType<MotorAvatar>(FindObjectsInactive.Include)
                .OrderBy(p => p.Slot).ToArray();
            Marker("NET006 exit", Zones.Exit, Zones.ExitRadius);
            Marker("NET006 hazard", Zones.Hazard, Zones.HazardRadius);
            if (scene.path != Net001.Session.Map || gate.Players.Length != 2 ||
                !EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException();
            Debug.Log("ZONE NET006 scene prepared");
        }

        private static void Marker(string name, Vector3 center, float radius)
        {
            var marker = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            marker.name = name;
            UnityEngine.Object.DestroyImmediate(marker.GetComponent<Collider>());
            marker.transform.position = center;
            marker.transform.localScale = new Vector3(2 * radius, .015f, 2 * radius);
            marker.GetComponent<Renderer>().sharedMaterial = GameObject.Find("Ground").GetComponent<Renderer>().sharedMaterial;
        }
    }
}
#endif
