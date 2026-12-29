#if UNITY_EDITOR
using System;
using System.Linq;
using Fusion;
using Net003;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Net004
{
    public static class PreparePickup
    {
        public static void Install()
        {
            PrepareScene.Install();
            var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            var root = new GameObject("NET004 pickup");
            root.transform.position = new Vector3(0, 0, -9);
            root.AddComponent<NetworkObject>();
            var pickup = root.AddComponent<PickupItem>();
            pickup.Players = UnityEngine.Object.FindObjectsByType<MotorAvatar>(FindObjectsInactive.Include)
                .OrderBy(p => p.Slot).ToArray();
            pickup.Model = GameObject.CreatePrimitive(PrimitiveType.Cube);
            UnityEngine.Object.DestroyImmediate(pickup.Model.GetComponent<Collider>());
            pickup.Model.transform.SetParent(root.transform, false);
            pickup.Model.transform.localPosition = Vector3.up * .15f;
            pickup.Model.transform.localScale = Vector3.one * .3f;
            pickup.Model.SetActive(false);
            if (scene.path != Net001.Session.Map || pickup.Players.Length != 2 ||
                !EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException();
            Debug.Log("ZONE NET004 scene prepared");
        }
    }
}
#endif
