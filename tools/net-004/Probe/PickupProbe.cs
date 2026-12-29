#if ZONE_DEVELOPMENT_SMOKE && !UNITY_EDITOR
using System;
using System.Linq;
using System.Threading.Tasks;
using Fusion;
using Net003;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Rendering;

namespace Net004
{
    public sealed class PickupProbe : MonoBehaviour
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
        private PickupItem item;
        private MotorAvatar owner;
        private bool seen, hidden;
        private int firstSlot;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Install()
        {
            var flags = Environment.GetCommandLineArgs();
            if (!Debug.isDebugBuild || !flags.Contains("-net004")) return;
            if (flags.Any(f => f.StartsWith("-net00", StringComparison.Ordinal) && f != "-net004") ||
                flags.Contains("-zoneSmoke"))
            {
                Application.Quit(2);
                return;
            }
            Application.runInBackground = true;
            var root = new GameObject(nameof(PickupProbe));
            DontDestroyOnLoad(root);
            root.AddComponent<PickupProbe>().firstSlot = flags.Contains("-reversePickup") ? 1 : 0;
        }

        private async Task WaitFor(Func<bool> done)
        {
            while (!done())
            {
                if (item && item.Failed) throw new InvalidOperationException();
                if (Time.realtimeSinceStartupAsDouble >= deadline) throw new TimeoutException();
                await Task.Yield();
            }
        }

        private void Collect(NetworkRunner source, NetworkInput input)
        {
            if (!owner || !item || !item.Ready) return;
            bool approach = item.Stage == Phase.Approach && Mathf.Abs(owner.State.Feet.x) > 1.3f;
            input.Set(new Intent { Tick = source.InputTick.Raw, Yaw = 90 + owner.Slot * 180,
                Pitch = 42, Keys = approach ? Intent.WalkForward : 0 });
        }

        private void ObserveFrame(ScriptableRenderContext context, Camera camera)
        {
            if (!item || !item.Ready || camera != Camera.main) return;
            if (item.Stage == Phase.Taken && !item.Model.activeInHierarchy) hidden = true;
            if (item.Stage != Phase.Contest || !item.Model.activeInHierarchy) return;
            var model = item.Model.GetComponent<Renderer>();
            var center = model.bounds.center;
            var point = camera.WorldToViewportPoint(center);
            if (model.enabled && model.isVisible && point.z > 0 && point.x > 0 && point.x < 1 &&
                point.y > 0 && point.y < 1 && !Physics.Linecast(camera.transform.position, center,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) seen = true;
        }

        private async Task RunClient()
        {
            owner = item.Players.Single(p => p.HasInputAuthority);
            if (!item.Model.activeSelf || item.Version != 0) throw new InvalidOperationException();
            if (owner.Slot == 0)
            {
                item.RPC_Take(Fixture.Distant, Fixture.Item, 0);
                await WaitFor(() => item.DistantReply != Result.Pending);
                if (item.DistantReply != Result.OutOfRange) throw new InvalidOperationException();
            }
            await WaitFor(() => seen && item.Stage == Phase.Contest &&
                (owner.Slot == firstSlot || item.FirstArrived));
            if (!item.Model.activeSelf || item.Version != 0) throw new InvalidOperationException();
            item.RPC_Take(Fixture.Contest, Fixture.Item, item.Version);
            await WaitFor(() => item.Replies == 1 && item.Stage == Phase.Taken &&
                item.Version == 1 && hidden && !item.Model.activeInHierarchy);
            // Retry the identical command with its original expected version after replication.
            item.RPC_Take(Fixture.Contest, Fixture.Item, 0);
            await WaitFor(() => item.Replies == 2);
            if (item.Failed || item.Model.activeInHierarchy || (item.ContestReply != Result.Granted && item.ContestReply != Result.Stale))
                throw new InvalidOperationException();
            Debug.Log($"ZONE NET004 slot={owner.Slot} result={item.ContestReply} tick={item.DecisionTick} version={item.Version} seen=1 hidden=1 replies={item.Replies}");
        }

        private async void Start()
        {
            try
            {
                deadline = Time.realtimeSinceStartupAsDouble + 180;
                await WaitFor(() => SceneManager.GetActiveScene().name == Initial);
                runner = gameObject.AddComponent<NetworkRunner>();
                var args = Net001.Session.Configure(runner, Role, Environment.GetEnvironmentVariable);
                args.CustomPhotonAppSettings.AppVersion = "zone-net004-pickup-v1";
                if (args.GameMode == GameMode.Client)
                {
                    var callbacks = gameObject.AddComponent<NetworkEvents>();
                    callbacks.OnInput = new NetworkEvents.InputEvent();
                    callbacks.OnInput.AddListener(Collect);
                    runner.ProvideInput = true;
                }
                var start = runner.StartGame(args);
                await WaitFor(() => start.IsCompleted);
                if (!(await start).Ok || runner.GameMode != Role || runner.TickRate != 30)
                    throw new InvalidOperationException();
                await WaitFor(() => SceneManager.GetActiveScene().path == Net001.Session.Map &&
                    !runner.IsSceneManagerBusy);
                item = FindObjectsByType<PickupItem>(FindObjectsInactive.Include).Single();
                await WaitFor(() => item.Ready && item.Runner == runner && item.Object.IsValid);
                Debug.Log($"ZONE NET004 ready={Role} rate={runner.TickRate}");
                await WaitFor(() => item.Stage != Phase.Waiting && item.Players.All(p => p.Assigned));
                deadline = Time.realtimeSinceStartupAsDouble + 35;
                if (runner.IsClient)
                {
                    RenderPipelineManager.endCameraRendering += ObserveFrame;
                    try { await RunClient(); }
                    finally { RenderPipelineManager.endCameraRendering -= ObserveFrame; }
                }
                else
                {
                    await WaitFor(() => item.Stage == Phase.Taken);
                    if (item.Version != 1 || item.Failed) throw new InvalidOperationException();
                    await WaitFor(() => !runner.CommittedPlayers.Any());
                }
                await runner.Shutdown(destroyGameObject: false);
                Debug.Log($"ZONE NET004 passed={Role}");
                Application.Quit(0);
            }
            catch (Exception ex)
            {
                Debug.Log($"ZONE NET004 failed={ex.GetType().Name}");
                Application.Quit(1);
            }
        }
    }
}
#endif
