#if ZONE_DEVELOPMENT_SMOKE && !UNITY_EDITOR
using Game.Application;
using System;
using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using App = UnityEngine.Application;

namespace Game.Unity.Shared
{
    internal sealed class DevelopmentSmoke : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Install()
        {
            if (!Debug.isDebugBuild || Array.IndexOf(Environment.GetCommandLineArgs(), "-zoneSmoke") < 0) return;
            var probe = new GameObject("DevelopmentSmoke");
            DontDestroyOnLoad(probe);
            probe.AddComponent<DevelopmentSmoke>();
        }

        private IEnumerator Start()
        {
#if UNITY_SERVER
            const bool server = true;
#else
            const bool server = false;
#endif
#if ENABLE_MONO
            const bool mono = true;
#else
            const bool mono = false;
#endif
            Debug.Log($"ZONE runtime server={server} mono={mono} quality={QualitySettings.names[QualitySettings.GetQualityLevel()]} pipeline={UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline?.name} api={SystemInfo.graphicsDeviceType} gpu={SystemInfo.graphicsDeviceName}");
            double deadline = Time.realtimeSinceStartupAsDouble + 40;
            while (true)
            {
                if (Time.realtimeSinceStartupAsDouble >= deadline)
                {
                    Debug.LogError("ZONE smoke=False reason=MapTimeout");
                    App.Quit(1);
                    yield break;
                }
                var active = SceneManager.GetActiveScene();
                if (active.isLoaded && active.name == ApplicationStartup.City) break;
                yield return null;
            }
            Debug.Log("ZONE map loaded, stabilizing for 20 seconds");
            yield return new WaitForSecondsRealtime(20);
            int listeners = 0;
            foreach (var listener in FindObjectsByType<AudioListener>())
                if (listener.isActiveAndEnabled) listeners++;
            bool ui = false;
            foreach (var component in FindObjectsByType<Component>())
                if (component is Canvas || component.GetType().FullName == "UnityEngine.EventSystems.EventSystem")
                    ui = true;
            int expected = server ? 0 : 1;
            var scene = SceneManager.GetActiveScene().name;
            bool ok = mono && scene == ApplicationStartup.City && Camera.allCamerasCount == expected &&
                      listeners == expected && !ui && App.isBatchMode == server;
            Debug.Log($"ZONE smoke={ok} scene={scene} cameras={Camera.allCamerasCount} listeners={listeners} ui={ui}");
            App.Quit(ok ? 0 : 1);
        }
    }
}
#endif
