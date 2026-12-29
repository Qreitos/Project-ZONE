#if UNITY_EDITOR
using System.Collections.Generic;
using Fusion;
using NUnit.Framework;
using Assert = NUnit.Framework.Assert;

namespace Net004.Tests
{
    public sealed class PickupTests
    {
        private PickupTrial trial;
        private List<(int slot, int operation, Result result, int tick)> replies;

        [SetUp]
        public void SetUp()
        {
            trial = new PickupTrial();
            replies = new List<(int, int, Result, int)>();
        }

        private Result Send(int slot, int operation = Fixture.Contest, string item = Fixture.Item, int version = 0)
            => trial.Submit(slot, operation, item, version, out _);

        private void Step(int tick, float first, float second)
            => trial.Step(tick, first, second, (s, op, result, t) => replies.Add((s, op, result, t)));

        private void BeginContest()
        {
            Assert.AreEqual(Result.Pending, Send(0, Fixture.Distant));
            Step(11, 9, 9);
            Assert.AreEqual((0, Fixture.Distant, Result.OutOfRange, 11), replies[0]);
            Assert.AreEqual(-1, trial.Owner);
            Assert.AreEqual(0, trial.Version);
            Step(12, 4, 4.01f);
            Assert.AreEqual(Phase.Approach, trial.Stage);
            Step(13, 4, 4);
            Assert.AreEqual(Phase.Contest, trial.Stage);
        }

        [Test]
        public void DistantProbeCannotAwardEvenIfPlayerMovesIntoRange()
        {
            Assert.AreEqual(Result.Pending, Send(0, Fixture.Distant));
            Step(11, 4, 9);
            Assert.AreEqual((0, Fixture.Distant, Result.Denied, 11), replies[0]);
            Assert.AreEqual(-1, trial.Owner);
            Assert.AreEqual(0, trial.Version);
            Assert.AreEqual(Phase.Failed, trial.Stage);
            Assert.AreEqual(Result.Denied, Send(1));
        }

        [Test]
        public void BothMovingOutOfReachCannotConsumeItem()
        {
            BeginContest();
            Send(0);
            Send(1);
            Step(14, 4.1f, 4.2f);
            Assert.AreEqual(Phase.Failed, trial.Stage);
            Assert.AreEqual(-1, trial.Owner);
            Assert.AreEqual(0, trial.Version);
        }

        [TestCase(0)]
        [TestCase(1)]
        public void WaitsForDistinctPeersThenResolvesOnceInArrivalOrder(int first)
        {
            BeginContest();
            Assert.AreEqual(Result.Pending, Send(first));
            Assert.AreEqual(Result.Pending, Send(first));
            Assert.AreEqual(Result.Conflict, Send(first, version: 1));
            Step(14, 1, 1);
            Assert.IsTrue(trial.WaitingForSecond);
            Assert.AreEqual(1, replies.Count);
            Assert.AreEqual(-1, trial.Owner);
            Assert.AreEqual(Result.Pending, Send(1 - first));
            Step(15, 4, 4);
            Step(16, 1, 1);
            Assert.IsFalse(trial.WaitingForSecond);
            Assert.AreEqual(3, replies.Count);
            Assert.AreEqual((first, Fixture.Contest, Result.Granted, 15), replies[1]);
            Assert.AreEqual((1 - first, Fixture.Contest, Result.Stale, 15), replies[2]);
            Assert.AreEqual(first, trial.Owner);
            Assert.AreEqual(1, trial.Version);
            Assert.AreEqual(Phase.Taken, trial.Stage);
            Assert.AreEqual(Result.Granted, trial.Submit(first, 2, Fixture.Item, 0, out int tick));
            Assert.AreEqual(15, tick);
            Assert.AreEqual(Result.Stale, Send(1 - first));
            Assert.AreEqual(Result.OutOfRange, Send(0, Fixture.Distant));
            Assert.AreEqual(Result.Conflict, Send(first, item: "changed"));
            Assert.AreEqual(Result.Conflict, Send(first, version: 1));
            Assert.AreEqual(first, trial.Owner);
            Assert.AreEqual(1, trial.Version);
        }

        [TestCase(3.9999f, Result.Granted)]
        [TestCase(4f, Result.Granted)]
        [TestCase(4.0001f, Result.OutOfRange)]
        [TestCase(float.NaN, Result.OutOfRange)]
        [TestCase(float.PositiveInfinity, Result.OutOfRange)]
        [TestCase(-1f, Result.OutOfRange)]
        public void RechecksDistanceAtResolution(float squared, Result expected)
        {
            BeginContest();
            Send(0);
            Send(1);
            Step(14, squared, 1);
            Assert.AreEqual(expected, replies[1].result);
            Assert.AreEqual(expected == Result.Granted ? 0 : 1, trial.Owner);
        }

        [TestCase("unknown", 0, Result.Unknown)]
        [TestCase(Fixture.Item, -1, Result.Stale)]
        [TestCase(Fixture.Item, 1, Result.Stale)]
        public void InvalidFirstRequestDoesNotConsumeItem(string id, int version, Result expected)
        {
            BeginContest();
            Send(1, item: id, version: version);
            Send(0);
            Step(14, 1, 1);
            Assert.AreEqual(expected, replies[1].result);
            Assert.AreEqual(0, trial.Owner);
        }

        [Test]
        public void RejectsUnboundSlotsInvalidOperationsAndEarlyRequests()
        {
            Assert.AreEqual(Result.Denied, Send(-1, 1));
            Assert.AreEqual(Result.Denied, Send(2, 1));
            Assert.AreEqual(Result.Denied, Send(1, 1));
            Assert.AreEqual(Result.Denied, Send(0, 0));
            Assert.AreEqual(Result.Denied, Send(0, int.MaxValue));
            Assert.AreEqual(Result.Denied, Send(0));
            Step(7, 0, 0);
            Assert.AreEqual(0, replies.Count);
            Assert.AreEqual(-1, trial.Owner);
        }

        [Test]
        public void SceneBehaviourIsWeaved()
        {
            Assert.IsTrue(typeof(PickupItem).IsDefined(typeof(NetworkBehaviourWeavedAttribute), false));
        }
    }
}
#endif
