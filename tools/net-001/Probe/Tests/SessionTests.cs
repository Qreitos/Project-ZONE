#if UNITY_EDITOR
using System;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using Fusion;
using Fusion.Sockets;
using NUnit.Framework;
using UnityEngine;
using Assert = NUnit.Framework.Assert;

namespace Net001.Tests
{
    public sealed class SessionTests
    {
        private NetworkRunner runner;

        [SetUp]
        public void SetUp() => runner = new GameObject("Session test").AddComponent<NetworkRunner>();

        [TearDown]
        public void TearDown() => UnityEngine.Object.DestroyImmediate(runner.gameObject);

        [Test]
        public void FindsInactiveSceneCounterBeforeClientSpawn()
        {
            var root = new GameObject("Registered scene object");
            try
            {
                root.SetActive(false);
                var counter = root.AddComponent<SessionCounter>();
                Assert.AreSame(counter, SessionCounter.FindInScene());
                Assert.IsFalse(counter.SpawnObserved);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void ServerUsesPathAndPrivateRoom()
        {
            var args = Session.Configure(runner, GameMode.Server, _ => Guid.NewGuid().ToString());
            Assert.AreEqual(GameMode.Server, args.GameMode);
            Assert.AreEqual(2, args.PlayerCount);
            Assert.AreEqual(30, args.Config.Simulation.TickRateSelection.Client);
            Assert.AreEqual(false, args.IsVisible);
            Assert.IsNull(args.ConnectionToken);
            Assert.IsTrue(args.Scene.Value.Scenes[0].IsPath(Session.Map));
            Assert.IsNotNull(runner.GetComponent<NetworkEvents>().OnConnectRequest);
        }

        [Test]
        public void FusionCallbackRefusesInvalidAndReplayedRequests()
        {
            var ticket = Guid.NewGuid();
            Session.Configure(runner, GameMode.Server,
                key => key == "NET001_TICKET_A" ? ticket.ToString() : Guid.NewGuid().ToString());
            INetworkRunnerCallbacks callbacks = runner.GetComponent<NetworkEvents>();
            // Fusion 2.1.4 has no public getter for the actual reply set by Accept/Refuse.
            var result = typeof(NetworkRunnerCallbackArgs.ConnectRequest)
                .GetField("Result", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(result);
            void Check(byte[] token, OnConnectionRequestReply expected)
            {
                var request = new NetworkRunnerCallbackArgs.ConnectRequest();
                callbacks.OnConnectRequest(runner, request, token);
                Assert.AreEqual(expected, result.GetValue(request));
            }
            Check(null, OnConnectionRequestReply.Refuse);
            Check(Guid.NewGuid().ToByteArray(), OnConnectionRequestReply.Refuse);
            Check(ticket.ToByteArray(), OnConnectionRequestReply.Ok);
            Check(ticket.ToByteArray(), OnConnectionRequestReply.Refuse);
        }

        [Test]
        public void ClientCanOnlyJoinAndCarriesOneTicket()
        {
            var ticket = Guid.NewGuid();
            var args = Session.Configure(runner, GameMode.Client,
                key => key == "NET001_TICKET" ? ticket.ToString() : Guid.NewGuid().ToString());
            Assert.AreEqual(GameMode.Client, args.GameMode);
            Assert.AreEqual(false, args.EnableClientSessionCreation);
            Assert.IsNull(args.Scene);
            CollectionAssert.AreEqual(ticket.ToByteArray(), args.ConnectionToken);
        }

        [Test]
        public void LiveStartRequiresConfiguration()
        {
            Assert.Throws<ArgumentException>(() => Session.Configure(runner, GameMode.Client, _ => null));
            Assert.Throws<ArgumentException>(() => new Admission(Guid.Empty, Guid.NewGuid(), 0));
            var id = Guid.NewGuid();
            Assert.Throws<ArgumentException>(() => new Admission(id, id, 0));
        }

        [Test]
        public void SingleDoesNotReadCredentialsAndCounterIsWeaved()
        {
            var args = Session.Configure(runner, GameMode.Single, _ => throw new InvalidOperationException());
            Assert.AreEqual(GameMode.Single, args.GameMode);
            Assert.IsNull(args.CustomPhotonAppSettings);
            Assert.IsTrue(typeof(SessionCounter).IsDefined(typeof(NetworkBehaviourWeavedAttribute), false));
        }

        [Test]
        public void RefusesInvalidExpiredAndReplayedTickets()
        {
            var a = Guid.NewGuid();
            var b = Guid.NewGuid();
            var gate = new Admission(a, b, 5);
            Assert.IsFalse(gate.Consume(null, 5));
            Assert.IsFalse(gate.Consume(new byte[15], 5));
            Assert.IsFalse(gate.Consume(new byte[17], 5));
            Assert.IsFalse(gate.Consume(Guid.NewGuid().ToByteArray(), 5));
            Assert.IsTrue(gate.Consume(a.ToByteArray(), 6));
            Assert.IsFalse(gate.Consume(a.ToByteArray(), 7));
            Assert.IsFalse(gate.Consume(b.ToByteArray(), 305));
        }

        [Test]
        public void ConcurrentAdmissionConsumesEachTicketOnce()
        {
            var a = Guid.NewGuid();
            var b = Guid.NewGuid();
            var gate = new Admission(a, b, 0);
            int accepted = 0;
            Parallel.For(0, 8, i =>
            {
                if (gate.Consume(a.ToByteArray(), 1)) Interlocked.Increment(ref accepted);
            });
            Assert.AreEqual(1, accepted);
            Assert.IsTrue(gate.Consume(b.ToByteArray(), 2));
        }
    }
}
#endif
