using Game.Application;
using Game.Unity.Shared;
using System;
using System.Threading.Tasks;
using UnityEngine;

namespace Game.Client
{
    public sealed class ClientBootstrap : MonoBehaviour
    {
        private readonly UnitySceneLoader loader = new UnitySceneLoader();

        private void Awake()
        {
            foreach (var existing in FindObjectsByType<ClientBootstrap>())
            {
                if (existing == this || existing.gameObject.scene == gameObject.scene) continue;
                gameObject.SetActive(false);
                Destroy(gameObject);
                UnitySceneLoader.Launch(existing.OpenLobbyAsync);
                return;
            }
            DontDestroyOnLoad(gameObject);
        }

        private void Start() => UnitySceneLoader.Launch(OpenLobbyAsync);

        private async Task OpenLobbyAsync()
        {
            await new ApplicationStartup(loader).StartClientAsync();
            var view = FindAnyObjectByType<LobbyView>();
            if (!view) throw new InvalidOperationException("LobbyView missing");
            view.Bind(loader);
        }
    }
}
