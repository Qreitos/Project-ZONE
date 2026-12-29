#if UNITY_EDITOR || ZONE_DEVELOPMENT_SMOKE
using System;
using System.Collections.Generic;
using Fusion;
using Fusion.Photon.Realtime;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Net001
{
    // One instance per short-lived, synthetic expedition. No production credentials.
#if UNITY_EDITOR || UNITY_SERVER
    public sealed class Admission
    {
        private readonly HashSet<Guid> remaining;
        private readonly double deadline;

        public Admission(Guid first, Guid second, double now)
        {
            if (first == Guid.Empty || second == Guid.Empty || first == second)
                throw new ArgumentException("Expected two distinct development tickets");
            remaining = new HashSet<Guid> { first, second };
            deadline = now + 300;
        }

        public bool Consume(byte[] token, double now)
        {
            if (token == null || token.Length != 16 || now >= deadline) return false;
            lock (remaining) return remaining.Remove(new Guid(token));
        }
    }
#endif

    public static class Session
    {
        public const string Map = "Assets/_Game/Scenes/Expedition_City.unity";

        private static Guid Read(Func<string, string> read, string key)
        {
            if (!Guid.TryParseExact(read(key), "D", out var value) || value == Guid.Empty)
                throw new ArgumentException("Missing or invalid " + key);
            return value;
        }

        public static StartGameArgs Configure(NetworkRunner runner, GameMode mode, Func<string, string> read)
        {
            var config = new NetworkProjectConfig();
            config.Simulation.TickRateSelection = new TickRate.Selection
            {
                Client = 30, ClientSendInterval = 1, ServerTickInterval = 1, ServerSendInterval = 1
            };
            config.Simulation.PlayerCount = 2;
            var args = new StartGameArgs
            {
                GameMode = mode, Config = config, PlayerCount = 2,
                SceneManager = runner.gameObject.AddComponent<NetworkSceneManagerDefault>(),
                ObjectProvider = runner.gameObject.AddComponent<NetworkObjectProviderDefault>()
            };
            if (mode == GameMode.Single || mode == GameMode.Server)
            {
                var scenes = new NetworkSceneInfo();
                scenes.AddSceneRef(SceneRef.FromPath(Map), LoadSceneMode.Single);
                args.Scene = scenes;
            }
            if (mode == GameMode.Single) return args;
            if (mode != GameMode.Client && mode != GameMode.Server)
                throw new ArgumentException("Unexpected network role");

            args.CustomPhotonAppSettings = new FusionAppSettings
            {
                AppIdFusion = Read(read, "PHOTON_FUSION_APP_ID").ToString("D"),
                FixedRegion = "eu", AppVersion = "zone-net001"
            };
            args.SessionName = "net001-" + Read(read, "NET001_ROOM").ToString("N");
            args.IsVisible = false;
            args.EnableClientSessionCreation = false;
            if (mode == GameMode.Client)
            {
                args.ConnectionToken = Read(read, "NET001_TICKET").ToByteArray();
                return args;
            }
#if UNITY_EDITOR || UNITY_SERVER
            var gate = new Admission(Read(read, "NET001_TICKET_A"), Read(read, "NET001_TICKET_B"),
                Time.realtimeSinceStartupAsDouble);
            // Fusion discovers callbacks on the runner GameObject during StartGame.
            var events = runner.gameObject.AddComponent<NetworkEvents>();
            events.OnConnectRequest = new NetworkEvents.ConnectRequestEvent();
            events.OnConnectRequest.AddListener((source, request, token) =>
            {
                if (source == runner && gate.Consume(token, Time.realtimeSinceStartupAsDouble))
                {
                    request.Accept();
                    Debug.Log("ZONE NET001 admission=accepted");
                }
                else
                {
                    request.Refuse();
                    Debug.Log("ZONE NET001 admission=refused");
                }
            });
            return args;
#else
            throw new InvalidOperationException("Client cannot start a server");
#endif
        }
    }
}
#endif
