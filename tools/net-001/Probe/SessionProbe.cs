#if ZONE_DEVELOPMENT_SMOKE && !UNITY_EDITOR
using System;
using System.Linq;
using System.Threading.Tasks;
using Fusion;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Net001
{
    public sealed class SessionProbe : MonoBehaviour
    {
#if UNITY_SERVER
        private const GameMode Role = GameMode.Server;
        private const string Initial = "Expedition_City";
        private const int MapIndex = 1;
#else
        private const GameMode Role = GameMode.Client;
        private const string Initial = "Lobby";
        private const int MapIndex = 2;
#endif
        private bool offline;
        private double deadline;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Install()
        {
            var flags = Environment.GetCommandLineArgs();
            bool live = flags.Contains("-net001");
            bool local = flags.Contains("-net001-offline");
            if (!Debug.isDebugBuild || !(live || local)) return;
            if (live == local || flags.Contains("-zoneSmoke") || flags.Contains("-net000"))
            {
                Application.Quit(2);
                return;
            }
            var root = new GameObject(nameof(SessionProbe));
            DontDestroyOnLoad(root);
            root.AddComponent<SessionProbe>().offline = local;
        }

        private async Task WaitFor(Func<bool> ready)
        {
            while (!ready())
            {
                if (Time.realtimeSinceStartupAsDouble >= deadline) throw new TimeoutException();
                await Task.Yield();
            }
        }

        private async void Start()
        {
            try
            {
                Application.runInBackground = true;
                deadline = Time.realtimeSinceStartupAsDouble + (offline ? 90 : 360);
                await WaitFor(() => SceneManager.GetActiveScene().name == Initial);
                var runner = gameObject.AddComponent<NetworkRunner>();
                var mode = offline ? GameMode.Single : Role;
                var args = Session.Configure(runner, mode, Environment.GetEnvironmentVariable);
                // Observe the entire attempt, including a refusal before StartGame returns.
                int acquired = 0;
                int unresolved = 0;
                runner.ObjectAcquired += (_, obj) => acquired++;
                runner.FailedToResolveNetworkObject += (_, id) => unresolved++;
                var start = runner.StartGame(args);
                await WaitFor(() => start.IsCompleted);
                var result = await start;
                if (!result.Ok)
                {
                    Debug.Log($"ZONE NET001 startFailed={result.ShutdownReason} acquired={acquired} unresolved={unresolved}");
                    Application.Quit(1);
                    return;
                }
                if (runner.GameMode != mode || runner.TickRate != 30)
                    throw new InvalidOperationException();
                await WaitFor(() => SceneManager.GetActiveScene().path == Session.Map && !runner.IsSceneManagerBusy);
                var counter = SessionCounter.FindInScene();
                if (!counter || counter.gameObject.scene.buildIndex != MapIndex)
                    throw new InvalidOperationException();
                await WaitFor(() => counter.SpawnObserved && counter.Object &&
                    counter.Object.IsValid && counter.Runner == runner);
                if (counter.HasStateAuthority != (mode != GameMode.Client))
                    throw new InvalidOperationException();
                Debug.Log($"ZONE NET001 ready={mode} rate={runner.TickRate} mapIndex={MapIndex} acquired={acquired} unresolved={unresolved}");
                int firstTick = runner.Tick.Raw;
                double startTime = Time.realtimeSinceStartupAsDouble;
                if (offline)
                {
                    await WaitFor(() => runner.Tick.Raw - firstTick >= 90 && counter.Steps >= 90);
                    if (runner.IsCloudReady || runner.IsConnectedToServer)
                        throw new InvalidOperationException();
                }
                else
                {
                    if (mode == GameMode.Client)
                    {
                        await WaitFor(() => counter.Complete);
                        if (!counter.ObservedProgress) throw new InvalidOperationException();
                        counter.RPC_ReceivedComplete();
                    }
                    await WaitFor(() =>
                    {
                        if (counter.ExitAllowed) return true;
                        // Steps start only once both one-use tickets have been consumed.
                        if (mode == GameMode.Server && counter.Steps > 0 && runner.CommittedPlayers.Count() != 2)
                        {
                            Debug.Log("ZONE NET001 disconnectedBeforeConfirmation");
                            throw new InvalidOperationException();
                        }
                        return false;
                    });
                }
                if (!runner.IsRunning) throw new InvalidOperationException();
                double elapsed = Time.realtimeSinceStartupAsDouble - startTime;
                int ticks = runner.Tick.Raw - firstTick;
                Debug.Log(FormattableString.Invariant(
                    $"ZONE NET001 mode={mode} steps={counter.Steps} ticks={ticks} seconds={elapsed:F3}"));
                // Keep the authoritative copy alive until both clients can exit.
                if (mode == GameMode.Server) await WaitFor(() => !runner.CommittedPlayers.Any());
                await runner.Shutdown(destroyGameObject: false);
                Debug.Log($"ZONE NET001 passed={mode}");
                Application.Quit(0);
            }
            catch (Exception ex)
            {
                Debug.Log($"ZONE NET001 failed={ex.GetType().Name}");
                Application.Quit(1);
            }
        }
    }
}
#endif
