#if UNITY_EDITOR
using Game.Domain;
using Game.Unity.Shared;
using NUnit.Framework;
using UnityEngine;

namespace Net003.Tests
{
    public sealed class PredictionBodyTests
    {
        private GameObject world, remote;
        private PredictionBody obstacle;
        private CharacterMotor local;
        private Transform walker;
        private Vector3 origin;

        [SetUp]
        public void SetUp()
        {
            world = new GameObject("Prediction test");
            origin = world.transform.position = Vector3.up * 100;
            var floor = world.AddComponent<BoxCollider>();
            floor.center = Vector3.down * .5f;
            floor.size = new Vector3(12, 1, 12);
            remote = new GameObject("Remote");
            remote.transform.SetParent(world.transform, false);
            remote.transform.localPosition = Vector3.right * 4;
            obstacle = new PredictionBody(remote.transform);
            walker = new GameObject("Owner").transform;
            walker.SetParent(world.transform, false);
            walker.gameObject.layer = LayerMask.NameToLayer("Ignore Raycast");
            local = new CharacterMotor(walker.gameObject.AddComponent<CharacterController>());
            Physics.SyncTransforms();
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(world);

        private float Advance(int tick, Frame confirmed, int keys = Intent.WalkForward)
        {
            obstacle.Prepare(tick, confirmed, walker.position);
            var before = walker.position;
            new Intent { Tick = tick, Keys = keys }.Apply(local);
            local.Step(90, 1f / 30);
            obstacle.Disable();
            return walker.position.x - before.x;
        }

        [Test]
        public void RestoredContactBlocksReplayButAllowsImmediateRetreat()
        {
            var other = new Frame { Tick = 100, Feet = origin + Vector3.right * .8f };
            for (int attempt = 0; attempt < 2; attempt++)
            {
                local.Restore(origin, Stance.Standing, 0, true);
                for (int tick = 101; tick <= 104; tick++) Advance(tick, other);
                Assert.That(walker.localPosition.x, Is.InRange(.12f, .26f));
                Assert.AreEqual(0, Advance(105, other), .002f);
                Assert.AreEqual(-2f / 30, Advance(106, other, Intent.Back), .002f);
            }
            Assert.AreEqual(Vector3.right * 4, remote.transform.localPosition);
        }

        [Test]
        public void NewSnapshotReleasesBlockedPathDuringReplay()
        {
            var other = new Frame { Tick = 100, Feet = origin + Vector3.right * .8f };
            for (int tick = 101; tick <= 104; tick++) Advance(tick, other);
            var blocked = walker.position;
            Assert.AreEqual(0, Advance(105, other), .002f);
            local.Restore(blocked, Stance.Standing, 0, true);
            other.Tick = 104;
            other.Feet += Vector3.forward;
            Assert.AreEqual(2f / 30, Advance(105, other), .002f);
        }

        [Test]
        public void FollowerCanAdvanceAsTheLeadingWalkerMovesAway()
        {
            var other = new Frame { Tick = 100, Feet = origin + Vector3.right * .8f };
            for (int tick = 101; tick <= 104; tick++) Advance(tick, other);
            var contact = walker.position;
            // After one confirmed step both walkers are still at contact distance.
            other.Tick = 101;
            other.Feet += Vector3.right * (2f / 30);
            local.Restore(contact + Vector3.right * (2f / 30), Stance.Standing, 0, true);
            Assert.AreEqual(2f / 30, Advance(102, other), .002f);
        }

        [Test]
        public void ProjectionIsBoundedAndDoesNotAccumulateOrSurviveAStop()
        {
            var body = remote.GetComponentInChildren<CharacterController>(true);
            var other = new Frame { Tick = 50, Feet = origin + Vector3.right * .6f };
            obstacle.Prepare(51, other, origin);
            other.Tick++;
            other.Feet += Vector3.right * .19f;
            for (int tick = 52; tick <= 57; tick++)
            {
                obstacle.Prepare(tick, other, origin);
                Assert.AreEqual(.79f + 2f / 30, body.transform.position.x, .001f);
            }
            other.Tick++;
            obstacle.Prepare(53, other, origin);
            Assert.Less(Vector3.Distance(other.Feet, body.transform.position), .000001f);
        }

        [TestCase(-.06f, 0, 1)]
        [TestCase(.06f, 0, 2)]
        [TestCase(.25f, 0, 1)]
        [TestCase(0, .06f, 1)]
        public void NoProjectionForApproachGapTeleportOrSideStep(float x, float z, int span)
        {
            var body = remote.GetComponentInChildren<CharacterController>(true);
            var other = new Frame { Tick = 50, Feet = origin + Vector3.right * .6f };
            obstacle.Prepare(51, other, origin);
            other.Tick += span;
            other.Feet += new Vector3(x, 0, z);
            obstacle.Prepare(other.Tick + 1, other, origin);
            Assert.Less(Vector3.Distance(other.Feet, body.transform.position), .000001f);
        }

        [TestCase(1, 0f)]
        [TestCase(0, .05f)]
        public void NoProjectionAcrossPostureOrHeightChange(int posture, float rise)
        {
            var body = remote.GetComponentInChildren<CharacterController>(true);
            var other = new Frame { Tick = 50, Feet = origin + Vector3.right * .6f };
            obstacle.Prepare(51, other, origin);
            other.Tick++;
            other.Posture = posture;
            other.Feet += new Vector3(.06f, rise, 0);
            obstacle.Prepare(52, other, origin);
            Assert.Less(Vector3.Distance(other.Feet, body.transform.position), .000001f);
        }

        [Test]
        public void AdjacentWalkerPassesWithoutPhantomContact()
        {
            var other = new Frame { Feet = origin + new Vector3(.5f, 0, .8f) };
            for (int i = 0; i < 18; i++)
            {
                other.Tick = i;
                Assert.AreEqual(2f / 30, Advance(i + 1, other), .002f);
            }
        }

        [Test]
        public void UsesConfirmedPostureAndRejectsFutureAndStaleTicksAcrossWrap()
        {
            var body = remote.GetComponentInChildren<CharacterController>(true);
            var other = new Frame { Feet = origin + Vector3.right, Tick = int.MaxValue, Posture = (int)Stance.Prone };
            obstacle.Prepare(int.MinValue, other, origin);
            Assert.IsTrue(body.enabled);
            Assert.AreEqual(.66f, body.height, .001f);
            Assert.AreEqual(other.Feet, body.transform.position);
            other.Posture = (int)Stance.Standing;
            obstacle.Prepare(int.MinValue + 5, other, origin);
            Assert.IsTrue(body.enabled);
            Assert.AreEqual(1.8f, body.height, .001f);
            obstacle.Prepare(int.MinValue + 6, other, origin);
            Assert.IsFalse(body.enabled);
            obstacle.Prepare(int.MaxValue - 1, other, origin);
            Assert.IsFalse(body.enabled);
            obstacle.Prepare(int.MinValue, other, origin);
            obstacle.Disable();
            Assert.IsFalse(body.enabled);
        }
    }
}
#endif
