#if UNITY_EDITOR
using System;
using System.Linq;
using Fusion;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Net003
{
    public static class CheckBindings
    {
        // Check scene references after switching target in the isolated copy.
        public static void ValidateBinding()
        {
            var scene = EditorSceneManager.OpenScene(Net001.Session.Map);
            var script = AssetDatabase.LoadAssetAtPath<MonoScript>("Assets/Net003/MotorAvatar.cs");
            var players = UnityEngine.Object.FindObjectsByType<MotorAvatar>(FindObjectsInactive.Include);
            if (!script || script.GetClass() != typeof(MotorAvatar) ||
                !players.Select(p => p.Slot).OrderBy(i => i).SequenceEqual(new[] { 0, 1 }) ||
                players.Any(p => p.gameObject.scene != scene || !p.GetComponent<NetworkObject>() ||
                    MonoScript.FromMonoBehaviour(p) != script || !p.Boundary || p.Boundary.activeSelf ||
                    GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(p.gameObject) != 0) ||
                players[0].Boundary != players[1].Boundary ||
                players[0].Boundary.GetComponents<BoxCollider>().Length != 4)
                throw new InvalidOperationException("NET003 scene bindings invalid");
            Debug.Log("ZONE NET003 both avatars verified");
        }
    }
}
#endif
