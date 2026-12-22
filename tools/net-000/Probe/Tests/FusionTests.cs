using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Fusion;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Assert = NUnit.Framework.Assert;

namespace Net000.Tests
{
    public sealed class FusionTests
    {
        [Test]
        public void MapIdentityDoesNotDependOnBuildIndex()
        {
            var map = SceneRef.FromPath(Net000Probe.Map);
            Assert.IsTrue(map.IsPath(Net000Probe.Map));
            Assert.AreNotEqual(SceneRef.FromIndex(1), map);
            Assert.AreNotEqual(SceneRef.FromIndex(2), map);
            Assert.IsFalse(map.IsPath("Assets/_Game/Scenes/Lobby.unity"));
        }

        [UnityTest]
        public IEnumerator SinglePlayerRunnerActuallyAdvancesAtConfiguredRate()
        {
            var runner = new GameObject("OfflineRunner").AddComponent<NetworkRunner>();
            try
            {
                var args = Net000Probe.Settings(runner);
                args.Config.Simulation.ReplicationFeatures = NetworkProjectConfig.ReplicationFeatures.InterestManagement;
                args.Config.LagCompensation.Enabled = true;
                args.Config.LagCompensation.HitboxBufferLengthInMs = 150;
                Assert.AreEqual(GameMode.Single, args.GameMode);
                var start = runner.StartGame(args);
                double deadline = Time.realtimeSinceStartupAsDouble + 30;
                while (!start.IsCompleted && Time.realtimeSinceStartupAsDouble < deadline)
                    yield return null;
                Assert.IsTrue(start.IsCompletedSuccessfully);
                Assert.IsTrue(start.Result.Ok);
                Assert.AreEqual(30, runner.TickRate);
                Assert.That(runner.DeltaTime, Is.EqualTo(1f / 30).Within(0.00001f));
                Assert.IsTrue(runner.IsServer);
                Assert.IsFalse(runner.IsConnectedToServer);
                Assert.IsFalse(runner.IsCloudReady);
                var cells = new HashSet<int>();
                runner.AreaOfInterest.SphereToCells(Vector3.zero, 25f, cells);
                Assert.Contains(runner.AreaOfInterest.ToCell(Vector3.zero), cells.ToList());
                Assert.IsFalse(cells.Contains(runner.AreaOfInterest.ToCell(Vector3.right * 200)));
                var first = runner.Tick.Raw;
                while (runner.Tick.Raw - first < 90 && Time.realtimeSinceStartupAsDouble < deadline)
                    yield return null;
                Assert.GreaterOrEqual(runner.Tick.Raw - first, 90);
                CheckStaticProjectileSegment(runner);
                var stop = runner.Shutdown();
                while (!stop.IsCompleted && Time.realtimeSinceStartupAsDouble < deadline)
                    yield return null;
                Assert.IsTrue(stop.IsCompletedSuccessfully);
            }
            finally
            {
                if (runner) UnityEngine.Object.Destroy(runner.gameObject);
            }
        }

        private static void CheckStaticProjectileSegment(NetworkRunner runner)
        {
            var target = new GameObject("SyntheticTarget");
            try
            {
                var start = Vector3.up * 100;
                target.transform.position = start + Vector3.forward * 2;
                var collider = target.AddComponent<BoxCollider>();
                collider.size = new Vector3(1, 1, 0.1f);
                Physics.SyncTransforms();
                float step = 90 * runner.DeltaTime;
                Assert.NotNull(runner.LagCompensation);
                Assert.IsTrue(runner.LagCompensation.Raycast(start, Vector3.forward, step,
                    runner.Tick.Raw, null, null, out var hit, ~0, HitOptions.IncludePhysX));
                Assert.AreSame(collider, hit.Collider);
                Assert.IsFalse(runner.LagCompensation.Raycast(start, Vector3.right, step,
                    runner.Tick.Raw, null, null, out _, ~0, HitOptions.IncludePhysX));
            }
            finally
            {
                UnityEngine.Object.Destroy(target);
            }
        }

        // In-memory stand-in for a single participant. No real tickets, identity or database.
        private sealed class Admission
        {
            private readonly object gate = new object();
            private readonly object loadout = new object();
            private int epoch;
            private int acceptedAttempt;
            private int acceptedConnection;

            public object Redeem(int participant, int expedition, int server, int generation,
                                 int attempt, bool reconnect, int now, int connection = 1)
            {
                lock (gate)
                {
                    if (participant != 1 || expedition != 2 || server != 3 || now >= 10 ||
                        attempt <= 0 || connection <= 0 || generation != (reconnect ? 2 : 1)) return null;
                    if (epoch == generation)
                        return acceptedAttempt == attempt && acceptedConnection == connection ? loadout : null;
                    if (generation != epoch + 1 || connection == acceptedConnection) return null;
                    epoch = generation;
                    acceptedAttempt = attempt;
                    acceptedConnection = connection;
                    return loadout;
                }
            }
        }

        [Test]
        public void SyntheticAdmissionRejectsWrongBindingsAndExpiry()
        {
            var gate = new Admission();
            Assert.IsNull(gate.Redeem(9, 2, 3, 1, 1, false, 1));
            Assert.IsNull(gate.Redeem(1, 9, 3, 1, 1, false, 1));
            Assert.IsNull(gate.Redeem(1, 2, 9, 1, 1, false, 1));
            Assert.IsNull(gate.Redeem(1, 2, 3, 2, 1, false, 1));
            Assert.IsNull(gate.Redeem(1, 2, 3, 1, 1, false, 10));
            Assert.IsNull(gate.Redeem(1, 2, 3, 2, 2, true, 1));
            Assert.IsNotNull(gate.Redeem(1, 2, 3, 1, 1, false, 9));
        }

        [Test]
        public void SyntheticConcurrentAttemptsAndReconnectKeepOneLoadout()
        {
            var gate = new Admission();
            var results = new object[8];
            Parallel.For(0, results.Length, i => results[i] = gate.Redeem(1, 2, 3, 1, i + 1, false, 1));
            Assert.AreEqual(1, results.Count(value => value != null));
            int winner = Array.FindIndex(results, value => value != null);
            var loadout = results[winner];
            Assert.AreSame(loadout, gate.Redeem(1, 2, 3, 1, winner + 1, false, 2));
            Assert.IsNull(gate.Redeem(1, 2, 3, 1, winner + 1, false, 2, connection: 2));
            Assert.IsNull(gate.Redeem(1, 2, 3, 2, 20, true, 3, connection: 1));
            Assert.AreSame(loadout, gate.Redeem(1, 2, 3, 2, 20, true, 3, connection: 2));
            Assert.IsNull(gate.Redeem(1, 2, 3, 2, 20, true, 3, connection: 3));
            Assert.IsNull(gate.Redeem(1, 2, 3, 1, winner + 1, false, 4));
            Assert.IsNull(gate.Redeem(1, 2, 3, 2, 21, true, 5, connection: 2));
        }
    }
}
