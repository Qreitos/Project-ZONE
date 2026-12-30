#if UNITY_EDITOR
using Fusion;
using Net003;
using NUnit.Framework;
using UnityEngine;
using Assert = NUnit.Framework.Assert;

namespace Net005.Tests
{
    public sealed class ShotTests
    {
        private ShotTrial trial;
        private const float Delta = 1f / 30;

        [SetUp]
        public void SetUp() => trial = new ShotTrial();

        private static Shot Command(int id, int tick) => new Shot { Id = id, Tick = tick, Yaw = 90 };
        private static Frame Player(int tick) => new Frame { Tick = tick, Yaw = 90 };

        private Receipt Fire(int id, int tick) => trial.Fire(0, Command(id, tick), tick, Player(tick));

        [Test]
        public void ReplayBeforeAndAfterImpactConsumesOneRoundAndDealsOneHit()
        {
            var initial = Fire(1, 100);
            Assert.AreEqual(Outcome.Flying, initial.Result);
            Assert.AreEqual(initial, Fire(1, 100));
            Assert.IsNull(trial.Advance(100, Delta, (_, __) => Outcome.Hit));
            Assert.AreEqual(2, trial.Health);
            var hit = trial.Advance(101, Delta, (_, __) => Outcome.Hit).Value;
            Assert.AreEqual(Outcome.Hit, hit.Result);
            Assert.AreEqual(hit, trial.Fire(0, Command(1, 100), 200, Player(200)));
            Assert.IsNull(trial.Advance(102, Delta, (_, __) => Outcome.Hit));
            Assert.AreEqual(Outcome.Conflict, Fire(1, 102).Result);
            Assert.AreEqual(3, trial.Ammo);
            Assert.AreEqual(1, trial.Health);
        }

        [Test]
        public void ShotIdCannotBeReusedWithDifferentAim()
        {
            Fire(1, 100);
            var changed = Command(1, 100);
            changed.Pitch = .1f;
            Assert.AreEqual(Outcome.Conflict, trial.Fire(0, changed, 100, Player(100)).Result);
            Assert.AreEqual(3, trial.Ammo);
        }

        [Test]
        public void DeathIsFinalAndReplayingLethalShotDoesNotKillTwice()
        {
            Fire(1, 100);
            trial.Advance(101, Delta, (_, __) => Outcome.Hit);
            Fire(2, 110);
            var lethal = trial.Advance(111, Delta, (_, __) => Outcome.Hit).Value;
            Assert.AreEqual(Outcome.Killed, lethal.Result);
            Assert.AreEqual(lethal, Fire(2, 110));
            Assert.AreEqual(Outcome.Dead, trial.Fire(1, Command(1, 112), 112, Player(112)).Result);
            Assert.AreEqual(Outcome.Invalid, Fire(3, 125).Result);
            Assert.AreEqual(2, trial.Ammo);
            Assert.AreEqual(0, trial.Health);
            Assert.AreEqual(1, trial.Deaths);
        }

        [Test]
        public void GravityAndFlightAreIntegratedAcrossTicksUntilExpiry()
        {
            Fire(1, 50);
            var previous = Vector3.up * 1.35f;
            for (int i = 1; i <= 8; i++)
            {
                var reply = trial.Advance(50 + i, Delta, (from, to) =>
                {
                    Assert.AreEqual(previous, from);
                    Assert.AreEqual(i, to.x, .00001f);
                    Assert.Less(to.y, from.y);
                    previous = to;
                    return Outcome.Flying;
                });
                if (i < 8) Assert.IsNull(reply);
                else Assert.AreEqual(Outcome.Miss, reply.Value.Result);
            }
            Assert.AreEqual(2, trial.Health);
            Assert.IsFalse(trial.Flying);
        }

        [Test]
        public void FifthShotCannotConsumeNonexistentAmmo()
        {
            for (int i = 1; i <= 4; i++)
            {
                Assert.AreEqual(Outcome.Flying, Fire(i, 10 * i).Result);
                Assert.AreEqual(Outcome.Blocked, trial.Advance(10 * i + 1, Delta, (_, __) => Outcome.Blocked).Value.Result);
            }
            Assert.AreEqual(Outcome.Empty, Fire(5, 50).Result);
            Assert.AreEqual(0, trial.Ammo);
            Assert.AreEqual(2, trial.Health);
        }

        [Test]
        public void CooldownAndRejectedRetriesCannotSpawnASecondProjectile()
        {
            Fire(1, 90);
            trial.Advance(91, Delta, (_, __) => Outcome.Blocked);
            var rejected = Fire(2, 99);
            Assert.AreEqual(Outcome.Cooldown, rejected.Result);
            Assert.AreEqual(rejected, trial.Fire(0, Command(2, 99), 101, Player(101)));
            Assert.AreEqual(3, trial.Ammo);
            Assert.IsFalse(trial.Flying);
        }

        [TestCase(101, 90f, 0f)]
        [TestCase(84, 90f, 0f)]
        [TestCase(100, float.NaN, 0f)]
        [TestCase(100, 92f, 0f)]
        [TestCase(100, 90f, float.PositiveInfinity)]
        [TestCase(100, 90f, -5f)]
        public void RejectsRetimedAndInvalidAim(int tick, float yaw, float pitch)
        {
            var shot = new Shot { Id = 1, Tick = tick, Yaw = yaw, Pitch = pitch };
            Assert.AreEqual(Outcome.Invalid, trial.Fire(0, shot, 100, Player(100)).Result);
            Assert.AreEqual(4, trial.Ammo);
            Assert.IsFalse(trial.Flying);
        }

        [Test]
        public void TickWrapPreservesAgeAndFlight()
        {
            var shot = Command(1, int.MaxValue - 1);
            Assert.AreEqual(Outcome.Flying, trial.Fire(0, shot, int.MinValue, Player(int.MinValue)).Result);
            Assert.AreEqual(Outcome.Hit, trial.Advance(int.MinValue + 1, Delta, (_, __) => Outcome.Hit).Value.Result);
        }

        [TestCase(-1, 1)]
        [TestCase(2, 1)]
        [TestCase(1, 1)]
        [TestCase(0, 0)]
        [TestCase(0, 2)]
        [TestCase(0, int.MaxValue)]
        public void UnboundPeerUnarmedTargetAndInvalidIdsCannotFire(int slot, int id)
        {
            Assert.AreEqual(Outcome.Invalid, trial.Fire(slot, Command(id, 10), 10, Player(10)).Result);
            Assert.AreEqual(4, trial.Ammo);
            Assert.IsFalse(trial.Flying);
        }

        [Test]
        public void SegmentStopsAtThinBarrierBeforeTargetAndIgnoresShooter()
        {
            var start = Vector3.up * 100;
            var shooter = new GameObject("Shooter").AddComponent<BoxCollider>();
            var wall = new GameObject("Barrier").AddComponent<BoxCollider>();
            var target = new GameObject("Target").AddComponent<BoxCollider>();
            try
            {
                var hits = new RaycastHit[8];
                shooter.transform.position = start + Vector3.right * .15f;
                wall.transform.position = start + Vector3.right * .48f;
                target.transform.position = start + Vector3.right * .8f;
                shooter.size = wall.size = target.size = new Vector3(.02f, 1, 1);
                target.gameObject.layer = LayerMask.NameToLayer("Ignore Raycast");
                Physics.SyncTransforms();
                Outcome Trace() => CombatRange.Trace(start, start + Vector3.right, shooter, target, hits);
                Assert.AreEqual(Outcome.Blocked, Trace());
                wall.enabled = false;
                Assert.AreEqual(Outcome.Hit, Trace());
                target.enabled = false;
                Assert.AreEqual(Outcome.Flying, Trace());
            }
            finally
            {
                Object.DestroyImmediate(shooter.gameObject);
                Object.DestroyImmediate(wall.gameObject);
                Object.DestroyImmediate(target.gameObject);
            }
        }

        [Test]
        public void RejectedOutOfOrderIdCannotLaterFireWhenItBecomesNext()
        {
            var early = Fire(2, 100);
            Assert.AreEqual(Outcome.Invalid, early.Result);
            Assert.AreEqual(Outcome.Flying, Fire(1, 101).Result);
            trial.Advance(102, Delta, (_, __) => Outcome.Blocked);
            Assert.AreEqual(early, trial.Fire(0, Command(2, 100), 111, Player(111)));
            Assert.AreEqual(Outcome.Conflict, Fire(2, 111).Result);
            Assert.AreEqual(3, trial.Ammo);
            Assert.IsFalse(trial.Flying);
        }

        [Test]
        public void NewIdCannotReuseAcceptedClientTick()
        {
            Fire(1, 100);
            trial.Advance(101, Delta, (_, __) => Outcome.Blocked);
            Assert.AreEqual(Outcome.Invalid, trial.Fire(0, Command(2, 100), 110, Player(110)).Result);
            Assert.AreEqual(3, trial.Ammo);
        }

        [Test]
        public void ReassignedOrDisconnectedPeerFailsAtProcessingTime()
        {
            var first = PlayerRef.FromIndex(0);
            var second = PlayerRef.FromIndex(1);
            Assert.IsTrue(CombatRange.Authorized(first, first, new[] { first, second }));
            Assert.IsFalse(CombatRange.Authorized(first, second, new[] { first, second }));
            Assert.IsFalse(CombatRange.Authorized(first, first, new[] { second }));
            Assert.IsFalse(CombatRange.Authorized(PlayerRef.None, PlayerRef.None, new[] { first }));
        }

        [Test]
        public void InvalidOrRepeatedResponsesCannotStandInForDeadTarget()
        {
            var proof = new TrialEvidence();
            var invalid = new Receipt { Id = 1, Result = Outcome.Invalid };
            Assert.IsFalse(proof.Record(1, invalid));
            Assert.IsFalse(proof.Record(1, invalid));
            Assert.IsFalse(proof.Complete);
            var dead = new Receipt { Id = 1, Result = Outcome.Dead };
            Assert.IsTrue(proof.Record(1, dead));
            Assert.IsTrue(proof.Record(1, dead));
            Assert.IsFalse(proof.Record(1, dead));
            Assert.IsFalse(proof.Complete);
        }

        [Test]
        public void RejectionCancelsActivePredictionBeforeNaturalExpiry()
        {
            var effect = new ShotEffect(null);
            try
            {
                effect.Predict(Vector3.zero, Command(1, 1));
                Assert.IsTrue(effect.Visible);
                Assert.IsTrue(effect.Stop());
                Assert.IsFalse(effect.Visible);
                Assert.IsFalse(effect.Stop());
                Assert.AreEqual(1, effect.Predictions);
            }
            finally { effect.Dispose(); }
        }

        [TestCase(1, Outcome.Empty, 5, false, 1, false, "NotCancelled")]
        [TestCase(1, Outcome.Empty, 5, false, 0, true, "NoFrame")]
        [TestCase(1, Outcome.Empty, 5, false, 1, true, "OK")]
        [TestCase(2, Outcome.Empty, 5, false, 1, true, "Count")]
        [TestCase(1, Outcome.Invalid, 5, false, 1, true, "Result")]
        [TestCase(1, Outcome.Empty, 4, false, 1, true, "Id")]
        [TestCase(1, Outcome.Empty, 5, true, 1, true, "StillActive")]
        public void FirstReplyIdentifiesExactFailedCheck(int count, Outcome result, int id,
            bool visible, int frames, bool cancelled, string expected)
        {
            var reply = new Receipt { Id = id, Result = result };
            Assert.AreEqual(expected, ShotDiagnostics.Check(count, reply, 5, Outcome.Empty, visible, frames, cancelled));
        }

        [Test]
        public void OnlyRejectedShotsRequireCancellation()
        {
            foreach (Outcome result in new[] { Outcome.Miss, Outcome.Blocked, Outcome.Hit, Outcome.Killed, Outcome.Dead })
            {
                var reply = new Receipt { Id = 1, Result = result };
                Assert.AreEqual(result == Outcome.Dead ? "NotCancelled" : "OK",
                    ShotDiagnostics.Check(1, reply, 1, result, false, 1, false));
            }
        }

        [Test]
        public void CombatRangeIsWeaved() =>
            Assert.IsTrue(typeof(CombatRange).IsDefined(typeof(NetworkBehaviourWeavedAttribute), false));
    }
}
#endif
