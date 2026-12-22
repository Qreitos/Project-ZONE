#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using System.Linq;
using System.Threading.Tasks;
using Fusion;
using Photon.Voice;
using POpusCodec;
using POpusCodec.Enums;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Net000
{
    public sealed class Net000Probe : MonoBehaviour
    {
        public const string Map = "Assets/_Game/Scenes/Expedition_City.unity";

        // A generated tone exercises the bundled native codec without microphone access.
        public static int CodecLoopback()
        {
            const int frames = 100;
            int packets = 0, samples = 0, bytes = 0;
            double energy = 0;
            using var encoder = new OpusEncoder(SamplingRate.Sampling48000, Channels.Mono,
                24000, OpusApplicationType.Voip, Delay.Delay20ms);
            using var decoder = new OpusDecoder<float>(frame =>
            {
                samples += frame.Buf.Length;
                foreach (float sample in frame.Buf) energy += sample * sample;
            }, SamplingRate.Sampling48000, Channels.Mono, encoder.FrameSizePerChannel);
            encoder.Output = (packet, flags) =>
            {
                bytes += packet.Count;
                var input = new FrameBuffer(packet.Array, packet.Offset, packet.Count, flags, (byte)packets++, null);
                try { decoder.DecodePacket(ref input, false); }
                finally { input.Release(); }
            };
            var tone = new float[encoder.FrameSizePerChannel];
            for (int i = 0; i < tone.Length; i++)
                tone[i] = 0.1f * Mathf.Sin(2 * Mathf.PI * 500 * i / 48000);
            for (int i = 0; i < frames; i++) encoder.Encode(tone);
            if (packets != frames || samples != 960 * frames || !(energy > 0) || double.IsInfinity(energy))
                throw new InvalidOperationException("Codec round trip failed");
            return bytes;
        }

        public static StartGameArgs Settings(NetworkRunner runner)
        {
            var config = new NetworkProjectConfig();
            config.Simulation.TickRateSelection = new TickRate.Selection
            {
                Client = 30, ClientSendInterval = 1, ServerTickInterval = 1, ServerSendInterval = 1
            };
            config.Simulation.PlayerCount = 12;
            return new StartGameArgs
            {
                GameMode = GameMode.Single, Config = config,
                SceneManager = runner.gameObject.AddComponent<NetworkSceneManagerDefault>(),
                ObjectProvider = runner.gameObject.AddComponent<NetworkObjectProviderDefault>()
            };
        }

#if DEVELOPMENT_BUILD && !UNITY_EDITOR
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Install()
        {
            if (!Debug.isDebugBuild || !Environment.GetCommandLineArgs().Contains("-net000")) return;
            var probe = new GameObject(nameof(Net000Probe));
            DontDestroyOnLoad(probe);
            probe.AddComponent<Net000Probe>();
        }

        private async void Start()
        {
            try
            {
                await Run();
                Debug.Log("ZONE NET000 passed");
                Application.Quit(0);
            }
            catch (Exception ex)
            {
                Debug.LogError($"ZONE NET000 failed={ex.GetType().Name}");
                Application.Quit(1);
            }
        }

        private async Task Run()
        {
#if UNITY_SERVER
            const string initial = "Expedition_City";
#else
            const string initial = "Lobby";
            Debug.Log($"ZONE NET000 codecBytes={CodecLoopback()} frames=100");
#endif
            await WaitFor(() => SceneManager.GetActiveScene().name == initial);
            var runner = new GameObject("Net000Runner").AddComponent<NetworkRunner>();
            DontDestroyOnLoad(runner.gameObject);
            var args = Settings(runner);
            var scenes = new NetworkSceneInfo();
            scenes.AddSceneRef(SceneRef.FromPath(Map), LoadSceneMode.Single);
            args.Scene = scenes;
            var result = await runner.StartGame(args);
            if (!result.Ok) throw new InvalidOperationException("Runner start failed");
            Debug.Log($"ZONE NET000 started={runner.GameMode} rate={runner.TickRate}");
            await WaitFor(() => SceneManager.GetActiveScene().path == Map);
            int first = runner.Tick.Raw;
            await WaitFor(() => runner.Tick.Raw - first >= 90);
            if (!runner.IsRunning || runner.TickRate != 30 || runner.GameMode != GameMode.Single
                || runner.IsCloudReady || runner.IsConnectedToServer)
                throw new InvalidOperationException("Runner state mismatch");
            Debug.Log($"ZONE NET000 mapIndex={SceneManager.GetActiveScene().buildIndex} ticks={runner.Tick.Raw-first}");
            await runner.Shutdown();
        }

        private static async Task WaitFor(Func<bool> ready)
        {
            double end = Time.realtimeSinceStartupAsDouble + 90;
            while (!ready())
            {
                if (Time.realtimeSinceStartupAsDouble >= end) throw new TimeoutException();
                await Task.Yield();
            }
        }
#endif
    }
}
#endif
