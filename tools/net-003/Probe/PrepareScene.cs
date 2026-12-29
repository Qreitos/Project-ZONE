#if UNITY_EDITOR
using System;
using Fusion;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Net003
{
    public static class PrepareScene
    {
        public static void Install()
        {
            var scene = EditorSceneManager.OpenScene(Net001.Session.Map);
            var counter = Net001.SessionCounter.FindInScene();
            if (!counter || counter.gameObject.scene != scene)
                throw new InvalidOperationException("Expected a fresh NET-001 map copy");
            UnityEngine.Object.DestroyImmediate(counter.gameObject);
            var boundary = new GameObject("NET003 boundary");
            boundary.SetActive(false);
            foreach (int side in new[] { -1, 1 })
            {
                var x = boundary.AddComponent<BoxCollider>();
                x.center = new Vector3(side * 20, 2, 0);
                x.size = new Vector3(1, 4, 40);
                var z = boundary.AddComponent<BoxCollider>();
                z.center = new Vector3(0, 2, side * 20);
                z.size = new Vector3(40, 4, 1);
            }
            for (int slot = 0; slot < 2; slot++)
            {
                var root = new GameObject("NET003 player " + slot);
                root.transform.position = new Vector3(slot * 6 - 3, 0.02f, -9);
                root.AddComponent<NetworkObject>();
                var avatar = root.AddComponent<MotorAvatar>();
                avatar.Slot = slot;
                avatar.Boundary = boundary;
            }
            if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Save failed");
            Debug.Log("ZONE NET003 scene prepared");
        }
    }
}
#endif
