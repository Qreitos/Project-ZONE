#if ZONE_DEVELOPMENT_SMOKE && !UNITY_EDITOR
using System;
using System.Linq;
using System.Threading.Tasks;
using Fusion;
using Net003;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Rendering;

namespace Net005
{
    public sealed class CombatProbe : MonoBehaviour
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
        private CombatRange range;
        private MotorAvatar owner = null;
        private float yaw = 90;
#if !UNITY_SERVER
        private ShotEffect effect;
        private int renders;
        private int currentShot;
        private string phase = "Setup";
#endif

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Install()
        {
            var flags = Environment.GetCommandLineArgs();
            if (!Debug.isDebugBuild || !flags.Contains("-net005")) return;
            if (flags.Any(f => f.StartsWith("-net00", StringComparison.Ordinal) && f != "-net005") ||
                flags.Contains("-zoneSmoke"))
            {
                Application.Quit(2);
                return;
            }
            Application.runInBackground = true;
            var root = new GameObject(nameof(CombatProbe));
            DontDestroyOnLoad(root);
            root.AddComponent<CombatProbe>();
        }

        private async Task WaitFor(Func<bool> done)
        {
            while (!done())
            {
                if (range && range.Failed) throw new InvalidOperationException();
                if (Time.realtimeSinceStartupAsDouble >= deadline) throw new TimeoutException();
                await Task.Yield();
            }
        }

        private void Collect(NetworkRunner source, NetworkInput input)
        {
            if (!owner || !range || !range.Ready) return;
            input.Set(new Intent { Tick = source.InputTick.Raw, Yaw = yaw });
        }

#if !UNITY_SERVER
        private void Update() => effect?.Animate();

        private void ObserveFrame(ScriptableRenderContext context, Camera camera)
        {
            if (effect != null && camera == Camera.main && effect.InView(camera) && range.Replies == (effect.Predictions - 1) * 2)
                renders++;
        }

        private async Task Shoot(int id, float angle, Outcome expected)
        {
            currentShot = id;
            phase = "Aim";
            yaw = angle;
            int baseline = owner.Accepted;
            // Keep the new heading through multiple confirmed motor steps before requesting fire.
            await WaitFor(() => owner.Accepted >= baseline + 12 && Mathf.Abs(owner.State.Yaw - angle) < .1f);
            var shot = new Shot { Id = id, Tick = runner.LatestServerTick.Raw, Yaw = angle };
            int before = range.Replies;
            int frames = renders;
            phase = "Predict";
            effect.Predict(owner.State.Feet, shot);
            if (!effect.Visible) throw new InvalidOperationException();
            phase = "First";
            double sent = Time.realtimeSinceStartupAsDouble;
            range.RPC_Fire(shot);
            await WaitFor(() => range.Replies > before);
            var reply = range.Last;
            double checkedAt = Time.realtimeSinceStartupAsDouble;
            bool active = effect.Visible;
            int ageMs = Mathf.RoundToInt(effect.Age * 1000);
            bool cancelled = effect.Stop();
            int rendered = renders - frames;
            int count = range.Replies - before;
            var check = ShotDiagnostics.Check(count, reply, id, expected, effect.Visible, rendered, cancelled);
            int responseMs = (int)Math.Round((range.ReceivedAt - sent) * 1000);
            int resumeMs = (int)Math.Round((checkedAt - range.ReceivedAt) * 1000);
            Debug.Log($"ZONE NET005 check={check} slot={owner.Slot} id={id} actualId={reply.Id} expected={expected} actual={reply.Result} count={count} responseMs={responseMs} resumeMs={resumeMs} ageMs={ageMs} frames={rendered} active={(active ? 1 : 0)} cancelled={(cancelled ? 1 : 0)}");
            if (check != "OK") throw new InvalidOperationException();
            phase = "Retry";
            range.RPC_Fire(shot);
            await WaitFor(() => range.Replies > before + 1);
            if (range.Replies != before + 2 || !range.Last.Equals(reply) || effect.Predictions != id)
            {
                Debug.Log($"ZONE NET005 retry={id} count={range.Replies - before} same={(range.Last.Equals(reply) ? 1 : 0)} effects={effect.Predictions}");
                throw new InvalidOperationException();
            }
            Debug.Log($"ZONE NET005 client={owner.Slot} id={id} result={reply.Result} start={reply.Start} end={reply.End} effects={effect.Predictions} frame=1 cleared=1 cancelled={(cancelled ? 1 : 0)}");
        }

        private async Task RunClient()
        {
            owner = range.Players.Single(p => p.HasInputAuthority);
            yaw = owner.Slot == 0 ? 90 : 270;
            effect = new ShotEffect(GameObject.Find("Ground").GetComponent<Renderer>().sharedMaterial);
            if (owner.Slot == 0)
            {
                await Shoot(1, 70, Outcome.Miss);
                await Shoot(2, 110, Outcome.Blocked);
                await Shoot(3, 90, Outcome.Hit);
                await Shoot(4, 90, Outcome.Killed);
                await Shoot(5, 90, Outcome.Empty);
            }
            else
            {
                phase = "Death";
                await WaitFor(() => range.TargetDead);
                await Shoot(1, 270, Outcome.Dead);
            }
            phase = "Complete";
            await WaitFor(() => range.Complete && range.TargetDead);
            Debug.Log($"ZONE NET005 confirmed={owner.Slot} dead=1 replies={range.Replies}");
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
                args.CustomPhotonAppSettings.AppVersion = "zone-net005-combat-v1";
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
                range = FindObjectsByType<CombatRange>(FindObjectsInactive.Include).Single();
                await WaitFor(() => range.Ready && range.Runner == runner && range.Object.IsValid);
                Debug.Log($"ZONE NET005 ready={Role} rate={runner.TickRate}");
                await WaitFor(() => range.Armed && range.Players.All(p => p.SpawnObserved && p.Assigned));
                deadline = Time.realtimeSinceStartupAsDouble + 35;
#if UNITY_SERVER
                await WaitFor(() => range.Complete && range.TargetDead);
                if (range.Failed) throw new InvalidOperationException();
                await WaitFor(() => !runner.CommittedPlayers.Any());
#else
                RenderPipelineManager.endCameraRendering += ObserveFrame;
                try { await RunClient(); }
                finally
                {
                    RenderPipelineManager.endCameraRendering -= ObserveFrame;
                    effect?.Dispose();
                    effect = null;
                }
#endif
#if !UNITY_SERVER
                phase = "Shutdown";
#endif
                await runner.Shutdown(destroyGameObject: false);
                Debug.Log($"ZONE NET005 passed={Role}");
                Application.Quit(0);
            }
            catch (Exception ex)
            {
#if !UNITY_SERVER
                Debug.Log($"ZONE NET005 phase={phase} id={currentShot}");
#endif
                Debug.Log($"ZONE NET005 failed={ex.GetType().Name}");
                Application.Quit(1);
            }
        }
    }
}
#endif
