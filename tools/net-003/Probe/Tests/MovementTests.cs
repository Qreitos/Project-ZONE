#if UNITY_EDITOR
using Fusion;
using Game.Domain;
using Game.Unity.Shared;
using NUnit.Framework;
using UnityEngine;
using Assert = NUnit.Framework.Assert;

namespace Net003.Tests
{
    public sealed class MovementTests
    {
        [Test]
        public void MissingInputRepeatsOnlyTwoTicksAcrossWrap()
        {
            var held = new HeldMovement();
            var input = new Intent { Yaw = 30, Pitch = 5, Posture = 1 };
            Assert.IsFalse(held.TryRepeat(1, ref input));
            int movement = Intent.WalkForward | Intent.Sprint | Intent.Run;
            held.Record(new Intent { Tick = int.MaxValue, Keys = movement | Intent.LeanLeft });
            Assert.IsFalse(held.TryRepeat(int.MaxValue, ref input));
            Assert.IsTrue(held.TryRepeat(int.MinValue, ref input));
            Assert.AreEqual(movement, input.Keys);
            Assert.AreEqual(30, input.Yaw);
            Assert.AreEqual(5, input.Pitch);
            Assert.AreEqual(1, input.Posture);
            Assert.IsTrue(held.TryRepeat(int.MinValue + 1, ref input));
            input = default;
            Assert.IsFalse(held.TryRepeat(int.MinValue + 2, ref input));
            Assert.AreEqual(0, input.Keys);
        }

        [Test]
        public void ReleaseDirectionChangeAndInvalidationReplaceHeldMovement()
        {
            var held = new HeldMovement();
            Intent neutral = default;
            held.Record(new Intent { Tick = 1, Keys = Intent.Left });
            held.Record(new Intent { Tick = 2, Keys = Intent.Right });
            Assert.IsTrue(held.TryRepeat(3, ref neutral));
            Assert.AreEqual(Intent.Right, neutral.Keys);
            held.Record(new Intent { Tick = 4, Keys = Intent.Run });
            neutral = default;
            Assert.IsFalse(held.TryRepeat(5, ref neutral));
            held.Record(new Intent { Tick = 6, Keys = Intent.Back });
            held.Clear();
            Assert.IsFalse(held.TryRepeat(7, ref neutral));
            held.Record(new Intent { Tick = 8, Keys = Intent.Right });
            held.Record(new Intent { Tick = 9, Keys = 0 });
            Assert.IsFalse(held.TryRepeat(10, ref neutral));
        }

        [Test]
        public void ReplaysMeasuredGapsWithoutExtendingTheLimit()
        {
            // NET-003, Windows joined second on 28 December.
            int[] starts = { 1083,1087,1092,1102,1111,1116,1119,1121,1123,1128,1131,1139,1141,1150,1221,1253,1283 };
            int[] lengths = { 3,1,5,7,4,1,1,1,1,1,1,1,3,4,1,1,1 };
            var held = new HeldMovement();
            var repeated = new TickRanges();
            int missing = 0;
            for (int i = 0; i < starts.Length; i++)
            {
                held.Record(Intent.Scripted(starts[i] - 1, 1));
                for (int n = 0; n < lengths[i]; n++)
                {
                    missing++;
                    int tick = starts[i] + n;
                    Intent neutral = default;
                    if (held.TryRepeat(tick, ref neutral)) repeated.Add(tick);
                    Assert.AreEqual(n < 2, neutral.Keys != 0);
                }
            }
            Assert.AreEqual(37, missing);
            Assert.AreEqual(23, repeated.Count);
            Assert.AreEqual(2, repeated.Longest);
        }

        [Test]
        public void SeparatesStartupAndLaterGapsAcrossTickWrap()
        {
            var trace = new MotionDiagnostics();
            trace.Missing(100, 0);
            trace.Missing(int.MaxValue, 1);
            trace.Missing(int.MinValue, 1);
            trace.Missing(int.MinValue + 2, 2);
            Assert.AreEqual(1, trace.BeforeFirst);
            Assert.AreEqual(3, trace.Gaps.Count);
            Assert.AreEqual(2, trace.Gaps.Longest);
            Assert.AreEqual("2147483647..-2147483648,-2147483646", trace.Gaps.ToString());
            Assert.AreEqual("none", trace.Stops.ToString());
        }

        [Test]
        public void RangeLimitPreservesTotalsAndFlagsTruncation()
        {
            var ranges = new TickRanges();
            for (int i = 0; i < 40; i++) ranges.Add(i * 2);
            ranges.Add(79);
            Assert.AreEqual(41, ranges.Count);
            Assert.AreEqual(2, ranges.Longest);
            StringAssert.EndsWith(",more", ranges.ToString());
        }

        [TestCase(0, 0, 1, false, "startup")]
        [TestCase(0, 1, 2, false, "mixed")]
        [TestCase(1, 1, 1, false, "gap")]
        [TestCase(68, 70, 2, false, "stop")]
        [TestCase(69, 75, 7, false, "mixed")]
        [TestCase(73, 75, 2, false, "stop")]
        [TestCase(74, 75, 1, false, "clean")]
        [TestCase(69, 70, 1, true, "clean")]
        [TestCase(69, 69, 0, false, "unknown")]
        [TestCase(69, 71, 1, false, "unknown")]
        public void UsesConfirmedIntervalsForCorrections(int prior, int accepted, int span, bool manual, string expected)
        {
            var trace = new MotionDiagnostics();
            trace.Observe(int.MaxValue, prior, 1, manual);
            trace.Observe(unchecked(int.MaxValue + span), accepted, 2, manual);
            Assert.AreEqual(1, trace.Adjustments.Count);
            StringAssert.Contains(expected + "=1", trace.ClientReport);
            Assert.AreEqual(1, trace.Startup + trace.Gap + trace.Stop + trace.Mixed + trace.Clean + trace.Unknown);
        }

        [Test]
        public void UnpairedSnapshotsCannotExplainCorrectionsOrRewindBaseline()
        {
            var trace = new MotionDiagnostics();
            trace.Observe(30, 60, 5, false);
            trace.Observe(29, 55, 9, false);
            trace.Observe(31, 61, 2, false);
            Assert.AreEqual(2, trace.Unknown);
            Assert.AreEqual(1, trace.Clean);
            StringAssert.Contains("peakTick=29 adjusted=30,29,31", trace.ClientReport);
        }

        [Test]
        public void AvatarUsesWovenState() =>
            Assert.IsTrue(typeof(MotorAvatar).IsDefined(typeof(NetworkBehaviourWeavedAttribute), false));

        [Test]
        public void InputBelongsToExactlyOneTick()
        {
            var command = Intent.Scripted(500, 0);
            Assert.IsTrue(command.Valid(500));
            Assert.IsFalse(command.Valid(499));
            Assert.IsFalse(command.Valid(501));
        }

        [TestCase(256, 0, 0f, 0f)]
        [TestCase(-1, 0, 0f, 0f)]
        [TestCase(0, -1, 0f, 0f)]
        [TestCase(0, 3, 0f, 0f)]
        [TestCase(0, 0, float.NaN, 0f)]
        [TestCase(0, 0, 360f, 0f)]
        [TestCase(0, 0, 0f, float.PositiveInfinity)]
        [TestCase(0, 0, 0f, -86f)]
        public void RejectsInvalidInput(int keys, int posture, float yaw, float pitch)
        {
            var command = new Intent { Keys = keys, Posture = posture, Yaw = yaw, Pitch = pitch };
            Assert.IsFalse(command.Valid(0));
        }

        [Test]
        public void RestoreAndReplayReproduceControllerAndDoNotRepeatToggles()
        {
            var root = new GameObject();
            try
            {
                var body = root.AddComponent<CharacterController>();
                var motor = new CharacterMotor(body);
                var input = new Intent { Posture = 1, Keys = Intent.Run | Intent.Left | Intent.WalkForward };
                for (int attempt = 0; attempt < 2; attempt++)
                {
                    motor.Restore(Vector3.up * 100, Stance.Standing, -3, false);
                    Assert.AreEqual(1.8f, body.height);
                    input.Apply(motor);
                    input.Apply(motor);
                    motor.Step(0, 1f / 30);
                    Assert.IsTrue(motor.State.RunningSelected);
                    Assert.AreEqual(Stance.Crouched, motor.State.Posture);
                    Assert.AreEqual(1.2f, body.height);
                    Assert.AreEqual(-3 + Physics.gravity.y / 30, motor.FallSpeed, 0.0001f);
                    var p = root.transform.position;
                    Assert.AreEqual(1.4f / 30, new Vector2(p.x, p.z).magnitude, 0.0001f);
                }
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void RemoteDelaySurvivesDroppedSnapshotAndYawWrap()
        {
            var buffer = new History();
            buffer.Store(new Frame { Tick = 10, Yaw = 359 });
            Assert.IsFalse(buffer.Sample(0, out _, out _, out _));
            buffer.Store(new Frame { Tick = 13, Feet = Vector3.right * 3, Yaw = 1 });
            Assert.IsTrue(buffer.Sample(.5f, out var sample, out var age, out var between));
            Assert.AreEqual(1.5f, age);
            Assert.IsTrue(between);
            Assert.AreEqual(1.5f, sample.Feet.x);
            Assert.AreEqual(0, Mathf.DeltaAngle(0, sample.Yaw), .001f);
            Assert.IsTrue(buffer.Sample(9, out sample, out age, out _));
            Assert.AreEqual(1f, age, 0.000001f);
            Assert.AreEqual(2f, sample.Feet.x, 0.000001f);
        }

        [TestCase(0f, 2f, false)]
        [TestCase(.25f, 1.75f, true)]
        [TestCase(1f, 1f, false)]
        public void MeasuresActualSampleAgeAndIntermediatePositions(float phase, float age, bool blended)
        {
            var buffer = new History();
            for (int i = 0; i < 3; i++)
                buffer.Store(new Frame { Tick = i, Feet = Vector3.left * i });
            Assert.IsTrue(buffer.Sample(phase, out var frame, out var actual, out var between));
            Assert.AreEqual(age, actual);
            Assert.AreEqual(-phase, frame.Feet.x);
            Assert.AreEqual(blended, between);
        }

        [Test]
        public void HistoryWrapsAndDiscardsOldPredictions()
        {
            var buffer = new History();
            for (int i = 0; i <= 64; i++)
                buffer.Store(new Frame { Tick = unchecked(int.MaxValue - 63 + i) });
            Assert.IsFalse(buffer.Read(int.MaxValue - 63, out _));
            Assert.IsTrue(buffer.Sample(.5f, out var sample, out _, out _));
            Assert.AreEqual(int.MaxValue - 1, sample.Tick);
            buffer.Reset();
            Assert.IsFalse(buffer.Read(int.MinValue, out _));
            Assert.IsFalse(buffer.Sample(0, out _, out _, out _));
        }
    }
}
#endif
