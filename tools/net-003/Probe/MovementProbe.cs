#if UNITY_EDITOR || ZONE_DEVELOPMENT_SMOKE
using System;
using System.Linq;
using System.Threading.Tasks;
using Fusion;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace Net003
{
    public sealed class MovementProbe : MonoBehaviour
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
        private Intent controls;
        private bool capturing;

#if !UNITY_EDITOR
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Install()
        {
            var flags = Environment.GetCommandLineArgs();
            if (!Debug.isDebugBuild || !flags.Contains("-net003")) return;
            if (flags.Any(f => f.StartsWith("-net00", StringComparison.Ordinal) && f != "-net003") ||
                flags.Contains("-zoneSmoke"))
            {
                Application.Quit(2);
                return;
            }
            MotorAvatar.Manual = flags.Contains("-manualMovement");
            MotorAvatar.Controlled = flags.Contains("-controlledMovement");
            if (MotorAvatar.Manual && MotorAvatar.Controlled)
            {
                Application.Quit(2);
                return;
            }
            Application.runInBackground = true;
            var root = new GameObject(nameof(MovementProbe));
            DontDestroyOnLoad(root);
            root.AddComponent<MovementProbe>();
        }
#endif
        private void Update()
        {
            if (!MotorAvatar.Manual || !owner) return;
            var keys = Keyboard.current;
            var mouse = Mouse.current;
            controls.Keys &= Intent.Run;
            if (!Application.isFocused || keys == null || keys.escapeKey.wasPressedThisFrame)
                capturing = false;
            else if (mouse != null && mouse.leftButton.wasPressedThisFrame) capturing = true;
            Cursor.lockState = capturing ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !capturing;
            if (!capturing) return;
            if (mouse != null)
            {
                var delta = mouse.delta.ReadValue() * 0.1f;
                controls.Yaw = Mathf.Repeat(controls.Yaw + delta.x, 360);
                controls.Pitch = Mathf.Clamp(controls.Pitch - delta.y, -85, 85);
            }
            if (keys.capsLockKey.wasPressedThisFrame) controls.Keys ^= Intent.Run;
            if (keys.cKey.wasPressedThisFrame) controls.Posture = controls.Posture == 1 ? 0 : 1;
            if (keys.zKey.wasPressedThisFrame) controls.Posture = controls.Posture == 2 ? 0 : 2;
            if (keys.wKey.isPressed) controls.Keys |= Intent.WalkForward;
            if (keys.sKey.isPressed) controls.Keys |= Intent.Back;
            if (keys.aKey.isPressed) controls.Keys |= Intent.Left;
            if (keys.dKey.isPressed) controls.Keys |= Intent.Right;
            if (keys.shiftKey.isPressed) controls.Keys |= Intent.Sprint;
            if (keys.qKey.isPressed) controls.Keys |= Intent.LeanLeft;
            if (keys.eKey.isPressed) controls.Keys |= Intent.LeanRight;
        }

        private void Collect(NetworkRunner runner, NetworkInput destination)
        {
            if (!owner) return;
            controls.Tick = runner.InputTick.Raw;
            destination.Set(MotorAvatar.Manual ? controls : MotorAvatar.Controlled
                ? ControlledTrial.Command(controls.Tick, owner.Slot, owner.Accepted)
                : Intent.Scripted(controls.Tick, owner.Slot));
            owner.Diagnostics.Created.Add(controls.Tick);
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
                deadline = Time.realtimeSinceStartupAsDouble + 180;
                await WaitFor(() => SceneManager.GetActiveScene().name == Initial);
                var runner = gameObject.AddComponent<NetworkRunner>();
                var args = Net001.Session.Configure(runner, Role, Environment.GetEnvironmentVariable);
                args.CustomPhotonAppSettings.AppVersion = MotorAvatar.Controlled
                    ? "zone-net003-controlled" : "zone-net003-stability";
                if (args.GameMode == GameMode.Client)
                {
                    var callbacks = gameObject.AddComponent<NetworkEvents>();
                    callbacks.OnInput = new NetworkEvents.InputEvent();
                    callbacks.OnInput.AddListener(Collect);
                    runner.ProvideInput = true;
                }
                var start = runner.StartGame(args);
                await WaitFor(() => start.IsCompleted);
                var result = await start;
                if (!result.Ok || runner.GameMode != Role || runner.TickRate != 30)
                    throw new InvalidOperationException();
                await WaitFor(() => SceneManager.GetActiveScene().path == Net001.Session.Map &&
                    !runner.IsSceneManagerBusy);
                var players = FindObjectsByType<MotorAvatar>(FindObjectsInactive.Include);
                if (players.Length != 2 || players.Any(p => p.gameObject.scene.buildIndex != MapIndex))
                    throw new InvalidOperationException();
                await WaitFor(() => players.All(p => p.SpawnObserved && p.Object && p.Object.IsValid &&
                    p.Runner == runner && p.HasStateAuthority == runner.IsServer));
                Debug.Log($"ZONE NET003 ready={Role} rate={runner.TickRate}");
                await WaitFor(() => players.All(p => p.Assigned));
                if (runner.IsClient)
                {
                    owner = players.Single(p => p.HasInputAuthority);
                    owner.BindOpponent(players.Single(p => p != owner));
                    controls.Yaw = owner.State.Yaw;
                }
                int duration = MotorAvatar.Manual ? 2700 : 240;
                deadline = Time.realtimeSinceStartupAsDouble + duration / 30 + 35;
                await WaitFor(() => players.All(p => p.Accepted >= duration) ||
                    !runner.IsRunning || (runner.IsServer && runner.CommittedPlayers.Count() != 2));
                if (!runner.IsRunning || players.Any(p => p.Accepted < duration))
                    throw new InvalidOperationException();
                if (runner.IsServer)
                {
                    foreach (var p in players)
                    {
                        Debug.Log($"ZONE NET003 slot={p.Slot} accepted={p.Accepted} blocked={p.Blocked} invalid={p.Invalid} missing={p.Missing}");
                        Debug.Log($"ZONE NET003 trace={p.Slot} {p.Diagnostics.ServerReport}");
                        Debug.Log($"ZONE NET003 input={p.Slot} firstAccepted={p.Diagnostics.FirstAccepted} reused={p.Diagnostics.Repeated.Count} repeated={p.Diagnostics.Repeated}");
                        if (MotorAvatar.Controlled)
                        {
                            Debug.Log($"ZONE NET003 trial={p.Slot} {p.Trial.Report}");
                            var other = players.Single(player => player != p);
                            float separation = (other.State.Feet.x - p.State.Feet.x) * (p.Slot == 0 ? 1 : -1);
                            if (!p.Trial.Passed || separation < 1f) throw new InvalidOperationException();
                        }
                        if (p.Invalid > 0 || p.Blocked != (MotorAvatar.Manual ? 0 : 5) ||
                            p.Diagnostics.Repeated.Longest > 2 || p.Diagnostics.Repeated.Count > p.Diagnostics.Gaps.Count ||
                            p.Missing != p.Diagnostics.BeforeFirst + p.Diagnostics.Gaps.Count)
                            throw new InvalidOperationException();
                    }
                    await WaitFor(() => !runner.CommittedPlayers.Any());
                }
                else
                {
                    var remote = players.Single(p => p != owner);
                    Debug.Log($"ZONE NET003 slot={owner.Slot} predicted={owner.Predicted} presented={owner.Presented} lead={owner.Lead} replayed={owner.Replayed} corrections={owner.Corrections} maxMm={owner.MaxErrorMm} converged={owner.Converged} smooth={owner.Smoothed} samples={remote.Samples} minMs={remote.MinAge} maxMs={remote.MaxAge} delayErrors={remote.DelayErrors} visible={remote.VisibleMoves} blended={remote.Blended}");
                    Debug.Log($"ZONE NET003 trace={owner.Slot} {owner.Diagnostics.ClientReport}");
                    Debug.Log($"ZONE NET003 input={owner.Slot} commands={owner.Diagnostics.Created.Count} created={owner.Diagnostics.Created}");
                    if (MotorAvatar.Controlled)
                    {
                        Debug.Log($"ZONE NET003 proxy={owner.Slot} forwardHits={owner.ForwardHits} replayHits={owner.ReplayHits}");
                        if (owner.ForwardHits + owner.ReplayHits == 0) throw new InvalidOperationException();
                    }
                    if (owner.Diagnostics.Created.Count == 0) throw new InvalidOperationException();
                    if (owner.Corrections != owner.Diagnostics.Adjustments.Count) throw new InvalidOperationException();
                    if (!MotorAvatar.Manual && (owner.Predicted == 0 || owner.Presented == 0 || owner.Replayed == 0 ||
                        owner.Corrections == 0 || owner.Converged == 0 || owner.Smoothed == 0 ||
                        remote.DelayErrors != 0 || remote.Blended < 2)) throw new InvalidOperationException();
                }
                await runner.Shutdown(destroyGameObject: false);
                Debug.Log($"ZONE NET003 passed={Role}");
                Application.Quit(0);
            }
            catch (Exception ex)
            {
                Debug.Log($"ZONE NET003 failed={ex.GetType().Name}");
                Application.Quit(1);
            }
        }
    }
}
#endif
