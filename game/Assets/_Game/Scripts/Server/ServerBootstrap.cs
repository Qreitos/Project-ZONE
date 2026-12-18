using Game.Application;
using Game.Unity.Shared;
using UnityEngine;

namespace Game.Server
{
    public sealed class ServerBootstrap : MonoBehaviour
    {
        private void Start()
        {
            var startup = new ApplicationStartup(new UnitySceneLoader());
            UnitySceneLoader.Launch(startup.StartServerAsync);
        }
    }
}
