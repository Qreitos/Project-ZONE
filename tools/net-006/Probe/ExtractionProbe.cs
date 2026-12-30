#if ZONE_DEVELOPMENT_SMOKE && !UNITY_EDITOR
using System;
using System.Linq;
using System.Threading.Tasks;
using Fusion;
using Net003;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Net006
{
    public sealed class ExtractionProbe : MonoBehaviour
    {
#if UNITY_SERVER
        private const GameMode Role = GameMode.Server;
        private const string Initial = "Expedition_City";
#else
        private const GameMode Role = GameMode.Client;
        private const string Initial = "Lobby";
#endif
        private double deadline;
        private NetworkRunner runner;
        private ExtractionGate gate;
#if !UNITY_SERVER
        private MotorAvatar owner;
        private string phase = "Setup";
#endif

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Install()
        {
            var flags = Environment.GetCommandLineArgs();
            if (!Debug.isDebugBuild || !flags.Contains("-net006")) return;
            if (flags.Any(f => f.StartsWith("-net00", StringComparison.Ordinal) && f != "-net006") ||
                flags.Contains("-zoneSmoke"))
            {
                Application.Quit(2);
                return;
            }
            Application.runInBackground = true;
            var root = new GameObject(nameof(ExtractionProbe));
            DontDestroyOnLoad(root);
            root.AddComponent<ExtractionProbe>();
        }

        private async Task WaitFor(Func<bool> done)
        {
            while (!done())
            {
                if (gate && gate.Failed) throw new InvalidOperationException();
                if (Time.realtimeSinceStartupAsDouble >= deadline) throw new TimeoutException();
                await Task.Yield();
            }
        }

#if !UNITY_SERVER
        private void Collect(NetworkRunner source, NetworkInput input)
        {
            if (!owner || !gate || !gate.Ready) return;
            bool approach = owner.Slot == 1
                ? gate.Approach && gate.Second == Life.Active
                : gate.Second == Life.Dead && gate.First == Life.Active && owner.State.Feet.x < -.3f;
            input.Set(new Intent { Tick = source.InputTick.Raw, Yaw = 90 + owner.Slot * 180,
                Keys = approach ? Intent.WalkForward : 0 });
        }

        private async Task<int> Request(int operation, Decision expected)
        {
            phase = expected.ToString();
            int before = gate.Replies;
            gate.RPC_Extract(operation);
            await WaitFor(() => gate.Replies > before);
            if (gate.Replies != before + 1 || gate.Operation != operation || gate.Result != expected)
                throw new InvalidOperationException();
            Debug.Log($"ZONE NET006 reply={owner.Slot} op={operation} result={gate.Result} tick={gate.DecisionTick}");
            return gate.DecisionTick;
        }

        private async Task RunClient()
        {
            owner = gate.Players.Single(p => p.HasInputAuthority);
            if (owner.Slot == 0)
            {
                int outside = await Request(1, Decision.OutOfRange);
                phase = "Approach";
                await WaitFor(() => gate.Second == Life.Dead && gate.Inside);
                if (await Request(1, Decision.OutOfRange) != outside) throw new InvalidOperationException();
                int extracted = await Request(2, Decision.Extracted);
                await WaitFor(() => gate.First == Life.Extracted);
                if (gate.ExitTick != extracted || await Request(2, Decision.Extracted) != extracted)
                    throw new InvalidOperationException();
            }
            else
            {
                phase = "Hazard";
                await WaitFor(() => gate.Second == Life.Dead);
                int denied = await Request(1, Decision.Dead);
                if (await Request(1, Decision.Dead) != denied) throw new InvalidOperationException();
            }
            phase = "Confirm";
            await WaitFor(() => gate.First == Life.Extracted && gate.Second == Life.Dead);
            int death = gate.DeathTick, exit = gate.ExitTick;
            gate.RPC_Confirm(death, exit);
            await WaitFor(() => gate.Complete);
            if (gate.First != Life.Extracted || gate.Second != Life.Dead || gate.DeathTick != death ||
                gate.ExitTick != exit || gate.Replies != (owner.Slot == 0 ? 4 : 2))
                throw new InvalidOperationException();
            Debug.Log($"ZONE NET006 confirmed={owner.Slot} death={death} exit={exit} replies={gate.Replies}");
        }
#endif

        private async void Start()
        {
            try
            {
                deadline = Time.realtimeSinceStartupAsDouble + 180;
                await WaitFor(() => SceneManager.GetActiveScene().name == Initial);
                runner = gameObject.AddComponent<NetworkRunner>();
                var args = Net001.Session.Configure(runner, Role, Environment.GetEnvironmentVariable);
                args.CustomPhotonAppSettings.AppVersion = "zone-net006-extraction-v1";
#if !UNITY_SERVER
                if (args.GameMode == GameMode.Client)
                {
                    var callbacks = gameObject.AddComponent<NetworkEvents>();
                    callbacks.OnInput = new NetworkEvents.InputEvent();
                    callbacks.OnInput.AddListener(Collect);
                    runner.ProvideInput = true;
                }
#endif
                var start = runner.StartGame(args);
                await WaitFor(() => start.IsCompleted);
                if (!(await start).Ok || runner.GameMode != Role || runner.TickRate != 30)
                    throw new InvalidOperationException();
                await WaitFor(() => SceneManager.GetActiveScene().path == Net001.Session.Map &&
                    !runner.IsSceneManagerBusy);
                gate = FindObjectsByType<ExtractionGate>(FindObjectsInactive.Include).Single();
                await WaitFor(() => gate.Ready && gate.Runner == runner && gate.Object.IsValid);
                Debug.Log($"ZONE NET006 ready={Role} rate={runner.TickRate}");
                await WaitFor(() => gate.Armed && gate.Players.All(p => p.SpawnObserved && p.Assigned));
                deadline = Time.realtimeSinceStartupAsDouble + 35;
#if UNITY_SERVER
                await WaitFor(() => gate.Complete);
                if (gate.Failed || gate.First != Life.Extracted || gate.Second != Life.Dead)
                    throw new InvalidOperationException();
                int death = gate.DeathTick, exit = gate.ExitTick;
                await WaitFor(() => !runner.CommittedPlayers.Any());
                if (!runner.IsRunning) throw new InvalidOperationException();
                Debug.Log($"ZONE NET006 closed=2 death={death} exit={exit} connected=0");
#else
                await RunClient();
                phase = "Shutdown";
#endif
                await runner.Shutdown(destroyGameObject: false);
                Debug.Log($"ZONE NET006 passed={Role}");
                Application.Quit(0);
            }
            catch (Exception ex)
            {
#if !UNITY_SERVER
                Debug.Log($"ZONE NET006 phase={phase}");
#endif
                Debug.Log($"ZONE NET006 failed={ex.GetType().Name}");
                Application.Quit(1);
            }
        }
    }
}
#endif
