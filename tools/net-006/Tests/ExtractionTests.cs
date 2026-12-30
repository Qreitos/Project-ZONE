#if UNITY_EDITOR
using Fusion;
using NUnit.Framework;
using UnityEngine;
using Assert = NUnit.Framework.Assert;

namespace Net006.Tests
{
    public sealed class ExtractionTests
    {
        private ExtractionTrial trial;

        [SetUp]
        public void SetUp() => trial = new ExtractionTrial();

        [TestCase(1f, 0f, true)]
        [TestCase(1.001f, 0f, false)]
        [TestCase(0f, .4f, true)]
        [TestCase(0f, -.401f, false)]
        [TestCase(float.NaN, 0f, false)]
        [TestCase(0f, float.PositiveInfinity, false)]
        public void ServerChecksRadiusAndHeight(float x, float y, bool inside)
        {
            trial.Step(1, Zones.Exit + new Vector3(x, y, 0));
            Assert.AreEqual(inside ? Decision.Extracted : Decision.OutOfRange, trial.Request(1, 1, out _));
            Assert.AreEqual(inside ? Life.Extracted : Life.Active, trial.State);
        }

        [Test]
        public void RejectionRemainsRejectedInsideAndSuccessfulRetryKeepsOriginalTick()
        {
            trial.Step(100, Zones.Exit + Vector3.left * 3);
            Assert.AreEqual(Decision.OutOfRange, trial.Request(1, 100, out _));
            trial.Step(101, Zones.Exit);
            Assert.AreEqual(Decision.OutOfRange, trial.Request(1, 101, out int first));
            Assert.AreEqual(100, first);
            Assert.AreEqual(Life.Active, trial.State);
            Assert.AreEqual(Decision.Extracted, trial.Request(2, 101, out _));
            trial.Step(102, Zones.Hazard);
            Assert.AreEqual(Decision.Extracted, trial.Request(2, 102, out int second));
            Assert.AreEqual(101, second);
            Assert.AreEqual(101, trial.EndTick);
            Assert.AreEqual(Life.Extracted, trial.State);
        }

        [Test]
        public void DeathPrecedesSameTickRequestAndCannotBeReversed()
        {
            trial.Step(20, Zones.Exit);
            trial.Step(21, Zones.Hazard);
            Assert.AreEqual(Decision.Dead, trial.Request(1, 21, out _));
            trial.Step(22, Zones.Exit);
            Assert.AreEqual(Decision.Dead, trial.Request(1, 22, out int tick));
            Assert.AreEqual(21, tick);
            Assert.AreEqual(Decision.Dead, trial.Request(2, 22, out _));
            Assert.AreEqual(21, trial.EndTick);
            Assert.AreEqual(Life.Dead, trial.State);
        }

        [Test]
        public void SecondOperationDoesNotExtractTwice()
        {
            trial.Step(0, Zones.Exit);
            Assert.AreEqual(Decision.Extracted, trial.Request(1, 0, out _));
            Assert.AreEqual(Decision.Finished, trial.Request(2, 1, out _));
            Assert.AreEqual(0, trial.EndTick);
        }

        [Test]
        public void ArrivalAloneNeverExtractsAndLeavingInvalidatesRange()
        {
            trial.Step(20, Zones.Exit);
            Assert.AreEqual(Life.Active, trial.State);
            trial.Step(21, Zones.Exit + Vector3.back * 2);
            Assert.AreEqual(Decision.OutOfRange, trial.Request(1, 21, out _));
            Assert.AreEqual(Life.Active, trial.State);
        }

        [TestCase(-1)]
        [TestCase(0)]
        [TestCase(2)]
        [TestCase(int.MaxValue)]
        public void InvalidOperationCannotFinishParticipant(int operation)
        {
            trial.Step(1, Zones.Exit);
            Assert.AreEqual(Decision.Invalid, trial.Request(operation, 1, out _));
            Assert.AreEqual(Life.Active, trial.State);
        }

        [Test]
        public void DisconnectedOrReassignedPeerHasNoAuthority()
        {
            var a = PlayerRef.FromIndex(0);
            var b = PlayerRef.FromIndex(1);
            var stream = new ExtractionCommands(0, a);
            Assert.IsTrue(stream.Authorized(a, new[] { a, b }));
            stream.Queue(1);
            Assert.IsFalse(stream.ValidateStep(b, new[] { a, b }));
            Assert.IsFalse(stream.Resolve(1, false, out _, out _, out _));
            stream.Queue(1);
            Assert.IsFalse(stream.ValidateStep(a, new[] { b }));
            Assert.IsFalse(stream.Resolve(2, false, out _, out _, out _));
            Assert.IsFalse(new ExtractionCommands(0, PlayerRef.None).Authorized(PlayerRef.None, new[] { a }));
            Assert.AreEqual(Life.Active, stream.Trial.State);
        }

        [Test]
        public void DuplicateRequestsCannotAbortOrSkipTheInsideReplay()
        {
            var stream = new ExtractionCommands(0, PlayerRef.FromIndex(0));
            void Check(int operation, int now, Decision expected, int tick)
            {
                stream.Queue(operation);
                stream.Queue(operation);
                Assert.IsTrue(stream.Resolve(now, true, out int op, out var result, out int decided));
                Assert.AreEqual(operation, op);
                Assert.AreEqual(expected, result);
                Assert.AreEqual(tick, decided);
                Assert.IsFalse(stream.Resolve(now, true, out _, out _, out _));
            }
            stream.Trial.Step(1, Zones.Exit + Vector3.left * 3);
            Check(1, 1, Decision.OutOfRange, 1);
            Check(1, 2, Decision.OutOfRange, 1);
            stream.Trial.Step(3, Zones.Exit);
            stream.Queue(2);
            Assert.IsFalse(stream.Resolve(3, true, out _, out _, out _));
            stream.Confirm();
            Assert.IsFalse(stream.Confirmed);
            Check(1, 4, Decision.OutOfRange, 1);
            Check(2, 5, Decision.Extracted, 5);
            Check(1, 6, Decision.OutOfRange, 1);
            stream.Confirm();
            Assert.IsFalse(stream.Confirmed);
            Check(2, 7, Decision.Extracted, 5);
            Check(2, 8, Decision.Extracted, 5);
            stream.Confirm();
            stream.Confirm();
            Assert.IsTrue(stream.Confirmed);
            Assert.AreEqual(5, stream.Trial.EndTick);
        }

        [Test]
        public void PrematureRequestCannotConsumeTheDeadPlayersOperation()
        {
            var stream = new ExtractionCommands(1, PlayerRef.FromIndex(1));
            stream.Trial.Step(1, Zones.Hazard + Vector3.right);
            stream.Queue(1);
            Assert.IsFalse(stream.Resolve(1, false, out _, out _, out _));
            stream.Trial.Step(2, Zones.Hazard);
            stream.Queue(1);
            Assert.IsTrue(stream.Resolve(3, true, out _, out var result, out int tick));
            Assert.AreEqual(Decision.Dead, result);
            Assert.AreEqual(3, tick);
        }

        [Test]
        public void DeadPeerCannotConfirmBeforeBothRejections()
        {
            var stream = new ExtractionCommands(1, PlayerRef.FromIndex(1));
            stream.Trial.Step(1, Zones.Hazard);
            for (int i = 1; i <= 2; i++)
            {
                stream.Queue(1);
                stream.Confirm();
                Assert.IsFalse(stream.Confirmed);
                Assert.IsTrue(stream.Resolve(i, true, out _, out var result, out int tick));
                Assert.AreEqual(Decision.Dead, result);
                Assert.AreEqual(1, tick);
            }
            stream.Confirm();
            Assert.IsTrue(stream.Confirmed);
        }

        [Test]
        public void GateIsWoven() =>
            Assert.IsTrue(typeof(ExtractionGate).IsDefined(typeof(NetworkBehaviourWeavedAttribute), false));
    }
}
#endif
