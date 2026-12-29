using Game.Application;
using Game.Unity.Shared;
using UnityEngine;
using UnityEngine.UI;

namespace Game.Client
{
    [RequireComponent(typeof(Button))]
    public sealed class LobbyView : MonoBehaviour
    {
        private void Awake() => GetComponent<Button>().interactable = false;

        internal void Bind(UnitySceneLoader loader)
        {
#if UNITY_EDITOR || ZONE_DEVELOPMENT_SMOKE
            if (!Debug.isDebugBuild) { gameObject.SetActive(false); return; }
            var button = GetComponent<Button>();
            button.onClick.AddListener(() =>
            {
                if (!button.interactable) return;
                button.interactable = false;
                UnitySceneLoader.Launch(async () =>
                {
                    await loader.LoadAsync(ApplicationStartup.City);
                    LocalPlayer.Spawn(Camera.main);
                });
            });
            button.interactable = true;
#if ZONE_DEVELOPMENT_SMOKE && !UNITY_EDITOR
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-zoneSmoke") >= 0)
                button.onClick.Invoke();
#endif
#else
            gameObject.SetActive(false);
#endif
        }
    }
}
