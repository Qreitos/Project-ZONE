#if UNITY_EDITOR || ZONE_DEVELOPMENT_SMOKE
using System;
using System.Linq;
using System.Threading.Tasks;
using Fusion;
using Net003;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Net007
{
    public readonly struct ClientCpuSample
    {
        public const int Seconds = ProfileMeter.Window / 30;
        public readonly double TimeSeconds;
        private readonly TimeSpan cpu;
        private readonly int frames, commands, replays;

        public ClientCpuSample(double timeSeconds, TimeSpan processorTime, int frameCount, int created, int replayed)
        {
            TimeSeconds = timeSeconds;
            cpu = processorTime;
            frames = frameCount;
            commands = created;
            replays = replayed;
        }

        public string Report(int slot, ClientCpuSample start)
        {
            long elapsedUs = checked((long)((TimeSeconds - start.TimeSeconds) * 1000000));
            long cpuUs = (cpu - start.cpu).Ticks / 10;
            if (elapsedUs < Seconds * 1000000 || cpuUs <= 0 || frames <= start.frames ||
                commands <= start.commands || replays < start.replays) throw new InvalidOperationException();
            return $"cpuSlot={slot} elapsedUs={elapsedUs} cpuUs={cpuUs} frames={frames - start.frames} " +
                $"createdCount={commands - start.commands} replayCount={replays - start.replays}";
        }
    }

    public sealed class ProfileProbe : MonoBehaviour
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
        private double deadline;
        private MotorAvatar owner;
        private InputTimeline inputs;
        private int readbackFailures;

#if !UNITY_EDITOR
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Install()
        {
            var flags = Environment.GetCommandLineArgs();
            if (!Debug.isDebugBuild || !flags.Contains("-net007")) return;
            if (flags.Any(f => f.StartsWith("-net00", StringComparison.Ordinal) && f != "-net007") ||
                flags.Contains("-zoneSmoke"))
            {
                Application.Quit(2);
                return;
            }
            Application.runInBackground = true;
            var root = new GameObject(nameof(ProfileProbe));
            DontDestroyOnLoad(root);
            root.AddComponent<ProfileProbe>();
        }
#endif
        public static NetworkSimulationConfiguration Conditions(int delay, int jitter, int loss)
        {
            if (delay < 0 || delay > 200 || delay % 50 != 0 ||
                (jitter != 0 && jitter != 10 && jitter != 30) ||
                (loss != 0 && loss != 1 && loss != 3 && loss != 5)) throw new ArgumentException();
            return new NetworkSimulationConfiguration
            {
                Enabled = delay + jitter + loss > 0,
                DelayMin = delay / 1000d, DelayMax = delay / 1000d, AdditionalJitter = jitter / 1000d,
                LossChanceMin = loss / 100d, LossChanceMax = loss / 100d, AdditionalLoss = 0, ReorderChance = 0
            };
        }

        public static int ClientFrameLimit(GameMode role, string value)
        {
            if (value == null) return 0;
            if (role != GameMode.Client || (value != "30" && value != "60"))
                throw new ArgumentException();
            return int.Parse(value);
        }

        private static void CheckFrameLimit(int limit)
        {
            if (limit != 0 && (QualitySettings.vSyncCount != 0 || Application.targetFrameRate != limit))
                throw new InvalidOperationException();
        }

        public static void ConfigureBuffer(TimeSyncConfiguration sync, int ticks)
        {
            if (ticks == 0) return;
            if (ticks != 1) throw new ArgumentOutOfRangeException(nameof(ticks));
            sync.InputReceiveBufferSettings = TimeSyncConfiguration.Selection.Custom;
            sync.InputReceiveBufferDelayAddedUnit = TimeSyncConfiguration.Unit.Ticks;
            sync.InputReceiveBufferDelayAdded = ticks;
        }

        public static int ObservedBuffer(TimeSyncConfiguration sync)
        {
            int ticks = sync.InputReceiveBufferDelayAdded;
            var expected = new NetworkProjectConfig().TimeSync;
            ConfigureBuffer(expected, ticks);
            foreach (var field in typeof(TimeSyncConfiguration).GetFields())
                if (!Equals(field.GetValue(expected), field.GetValue(sync)))
                    throw new InvalidOperationException();
            return ticks;
        }

        private void Collect(NetworkRunner runner, NetworkInput destination)
        {
            if (!owner) return;
            int tick = runner.InputTick.Raw;
            var command = Intent.Scripted(tick, owner.Slot);
            destination.Set(command);
            inputs?.Created(tick, InputTimeline.NowMs, unchecked(tick - runner.LatestServerTick.Raw));
            if (!destination.TryGet<Intent>(out var saved) || saved.Tick != tick || saved.Keys != command.Keys ||
                saved.Posture != command.Posture || saved.Yaw != command.Yaw || saved.Pitch != command.Pitch)
                readbackFailures++;
            owner.Diagnostics.Created.Add(tick);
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
                deadline = Time.realtimeSinceStartupAsDouble + 150;
                await WaitFor(() => SceneManager.GetActiveScene().name == Initial);
                var runner = gameObject.AddComponent<NetworkRunner>();
                var args = Net001.Session.Configure(runner, Role, Environment.GetEnvironmentVariable);
                args.CustomPhotonAppSettings.AppVersion = "zone-net007";
                int Read(string key) => int.Parse(Environment.GetEnvironmentVariable("NET007_" + key));
                int delay = Read("DELAY"), jitter = Read("JITTER"), loss = Read("LOSS");
                long origin = long.Parse(Environment.GetEnvironmentVariable("NET007_ORIGIN_MS"));
                args.Config.NetworkConditions = Conditions(delay, jitter, loss);
                int buffer = Read("BUFFER");
                ConfigureBuffer(args.Config.TimeSync, buffer);
                int fps = ClientFrameLimit(Role, Environment.GetEnvironmentVariable("NET007_FPS"));
                if (fps != 0) Application.targetFrameRate = fps;
                if (args.GameMode == GameMode.Client)
                {
                    var callbacks = gameObject.AddComponent<NetworkEvents>();
                    callbacks.OnInput = new NetworkEvents.InputEvent();
                    callbacks.OnInput.AddListener(Collect);
                    runner.ProvideInput = true;
                }
#if UNITY_SERVER
                var serverEvents = gameObject.GetComponent<NetworkEvents>();
                serverEvents.OnInputMissing ??= new NetworkEvents.InputPlayerEvent();
#endif
                var start = runner.StartGame(args);
                await WaitFor(() => start.IsCompleted);
                var result = await start;
                if (!result.Ok || runner.GameMode != Role || runner.TickRate != 30)
                    throw new InvalidOperationException();
                await WaitFor(() => SceneManager.GetActiveScene().path == Net001.Session.Map &&
                    !runner.IsSceneManagerBusy);
                var meter = FindObjectsByType<ProfileMeter>(FindObjectsInactive.Include).Single();
                var players = meter.Players;
                if (players.Length != 2 || players.Any(p => p.gameObject.scene.buildIndex != MapIndex))
                    throw new InvalidOperationException();
                await WaitFor(() => meter.Object && meter.Object.IsValid && meter.Runner == runner &&
                    meter.HasStateAuthority == runner.IsServer && players.All(p => p.SpawnObserved &&
                    p.Object && p.Object.IsValid && p.Runner == runner && p.HasStateAuthority == runner.IsServer));
#if UNITY_SERVER
                void Missing(NetworkRunner source, PlayerRef player, NetworkInput unused)
                {
                    if (source == runner) meter.Audit.Missing(player, source.Tick.Raw);
                }
                serverEvents.OnInputMissing.AddListener(Missing);
#endif
                int observed = ObservedBuffer(runner.Config.TimeSync);
                if (observed != buffer) throw new InvalidOperationException();
                CheckFrameLimit(fps);
                string limit = fps == 0 ? "" : $" fps={Application.targetFrameRate}";
                Debug.Log($"ZONE NET007 ready={Role} rate=30 delay={delay} jitter={jitter} loss={loss} buffer={observed}{limit}");
                await WaitFor(() => players.All(p => p.Assigned));
                if (runner.IsClient)
                {
                    inputs = meter.Inputs;
                    owner = players.Single(p => p.HasInputAuthority);
                    owner.BindOpponent(players.Single(p => p != owner));
                }
                deadline = Time.realtimeSinceStartupAsDouble + 50;
                string cpuReport = null;
                if (runner.IsClient)
                {
                    using var process = System.Diagnostics.Process.GetCurrentProcess();
                    ClientCpuSample Sample() => new ClientCpuSample(Time.realtimeSinceStartupAsDouble,
                        process.TotalProcessorTime, Time.frameCount, owner.Diagnostics.Created.Count, owner.Replayed);
                    await WaitFor(() => !runner.IsRunning || meter.Finished || meter.Pulses.Received > 0);
                    if (!runner.IsRunning || meter.Finished) throw new InvalidOperationException();
                    CheckFrameLimit(fps);
                    var first = Sample();
                    await WaitFor(() => !runner.IsRunning || meter.Finished ||
                        Time.realtimeSinceStartupAsDouble - first.TimeSeconds >= ClientCpuSample.Seconds);
                    if (!runner.IsRunning || meter.Finished) throw new InvalidOperationException();
                    cpuReport = Sample().Report(owner.Slot, first);
                    CheckFrameLimit(fps);
                }
                await WaitFor(() => !runner.IsRunning || meter.Finished ||
                    (runner.IsServer && runner.CommittedPlayers.Count() != 2));
                if (!runner.IsRunning || !meter.Finished || players.Any(p => p.Accepted < ProfileMeter.Window))
                    throw new InvalidOperationException();
                if (runner.IsServer)
                {
                    foreach (var p in players)
                    {
                        var d = p.Diagnostics;
                        Debug.Log($"ZONE NET007 slot={p.Slot} accepted={p.Accepted} blocked={p.Blocked} invalid={p.Invalid} missing={p.Missing} beforeFirst={d.BeforeFirst} gaps={d.Gaps.Count} reused={d.Repeated.Count} longestReuse={d.Repeated.Longest}");
                    }
#if UNITY_SERVER
                    serverEvents.OnInputMissing.RemoveListener(Missing);
                    foreach (var p in players)
                        Debug.Log("ZONE NET007 " + meter.Audit.Report(p.Slot, p.Object.InputAuthority));
#endif
                    await WaitFor(() => !runner.CommittedPlayers.Any());
                }
                else
                {
                    inputs = null;
                    var remote = players.Single(p => p != owner);
                    var d = owner.Diagnostics;
                    var a = meter.Pulses;
                    Debug.Log($"ZONE NET007 client={owner.Slot} received={a.Received} duplicates={a.Duplicates} reordered={a.Reordered} pairs={a.Pairs} jitterUs={a.JitterUs}");
                    Debug.Log($"ZONE NET007 commands={d.Created.Count} readbackFailures={readbackFailures} predicted={owner.Predicted} presented={owner.Presented} replayed={owner.Replayed} corrections={owner.Corrections} maxMm={owner.MaxErrorMm} converged={owner.Converged} smooth={owner.Smoothed} delayErrors={remote.DelayErrors} blended={remote.Blended}");
                    Debug.Log($"ZONE NET007 adjusted={d.Adjustments.Count} startup={d.Startup} gap={d.Gap} stop={d.Stop} mixed={d.Mixed} clean={d.Clean} unknown={d.Unknown}");
                    using var followUp = new ConvergenceWindow(d);
                    await WaitFor(() => !runner.IsRunning || followUp.Complete);
                    if (!runner.IsRunning) throw new InvalidOperationException();
                    Debug.Log($"ZONE NET007 {followUp.Report}");
                    Debug.Log($"ZONE NET007 {cpuReport}");
                }
                foreach (string line in meter.Inputs.Lines(origin)) Debug.Log("ZONE NET007 " + line);
                await runner.Shutdown(destroyGameObject: false);
                Debug.Log($"ZONE NET007 passed={Role}");
                Application.Quit(0);
            }
            catch (Exception ex)
            {
                Debug.Log($"ZONE NET007 failed={ex.GetType().Name}");
                Application.Quit(1);
            }
        }
    }
}
#endif
