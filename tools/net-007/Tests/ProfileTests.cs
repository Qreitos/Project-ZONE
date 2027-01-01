#if UNITY_EDITOR
using System;
using System.Linq;
using Net003;
using NUnit.Framework;

namespace Net007.Tests
{
    public sealed class ProfileTests
    {
        [Test]
        public void FrameLimitIsOptInAndOnlyForClients()
        {
            Assert.AreEqual(0, ProfileProbe.ClientFrameLimit(Fusion.GameMode.Server, null));
            Assert.AreEqual(0, ProfileProbe.ClientFrameLimit(Fusion.GameMode.Client, null));
            Assert.AreEqual(30, ProfileProbe.ClientFrameLimit(Fusion.GameMode.Client, "30"));
            Assert.AreEqual(60, ProfileProbe.ClientFrameLimit(Fusion.GameMode.Client, "60"));
            foreach (string value in new[] { "30", "60" })
                Assert.Throws<ArgumentException>(() => ProfileProbe.ClientFrameLimit(Fusion.GameMode.Server, value));
            foreach (string value in new[] { "", "0", "-1", "30 ", "120" })
                Assert.Throws<ArgumentException>(() => ProfileProbe.ClientFrameLimit(Fusion.GameMode.Client, value));
        }

        [Test]
        public void ClientCpuUsesWindowDeltasAndAllowsMultipleCores()
        {
            var start = new ClientCpuSample(10, TimeSpan.FromSeconds(4), 500, 33, 75);
            var end = new ClientCpuSample(18.125, TimeSpan.FromSeconds(17), 910, 278, 75);
            Assert.AreEqual("cpuSlot=1 elapsedUs=8125000 cpuUs=13000000 frames=410 createdCount=245 replayCount=0",
                end.Report(1, start));
        }

        [TestCase(17.99, 9, 910, 278, 80)]
        [TestCase(18, 4, 910, 278, 80)]
        [TestCase(18, 9, 500, 278, 80)]
        [TestCase(18, 9, 910, 33, 80)]
        [TestCase(18, 9, 910, 278, 74)]
        public void ClientCpuRejectsIncompleteOrReversedCounters(double time, int seconds, int frames,
            int commands, int replays)
        {
            var start = new ClientCpuSample(10, TimeSpan.FromSeconds(4), 500, 33, 75);
            var end = new ClientCpuSample(time, TimeSpan.FromSeconds(seconds), frames, commands, replays);
            Assert.Throws<InvalidOperationException>(() => end.Report(0, start));
        }

        [TestCase(0)]
        [TestCase(1)]
        public void BufferExperimentPreservesOtherTimeSyncSettings(int ticks)
        {
            var defaults = new Fusion.NetworkProjectConfig().TimeSync;
            var sync = new Fusion.NetworkProjectConfig().TimeSync;
            ProfileProbe.ConfigureBuffer(sync, ticks);
            sync.SanityCheck();
            Assert.AreEqual(ticks, ProfileProbe.ObservedBuffer(sync));
            if (ticks == 1)
            {
                Assert.AreEqual(Fusion.TimeSyncConfiguration.Selection.Custom, sync.InputReceiveBufferSettings);
                Assert.AreEqual(Fusion.TimeSyncConfiguration.Unit.Ticks, sync.InputReceiveBufferDelayAddedUnit);
            }
            foreach (var field in typeof(Fusion.TimeSyncConfiguration).GetFields())
            {
                if (ticks == 1 && (field.Name == nameof(sync.InputReceiveBufferSettings) ||
                    field.Name == nameof(sync.InputReceiveBufferDelayAddedUnit) ||
                    field.Name == nameof(sync.InputReceiveBufferDelayAdded))) continue;
                Assert.AreEqual(field.GetValue(defaults), field.GetValue(sync), field.Name);
            }
        }

        [TestCase(0)]
        [TestCase(1)]
        public void BufferExperimentRejectsAdditionalInputDelayAfterConfiguration(int ticks)
        {
            var sync = new Fusion.NetworkProjectConfig().TimeSync;
            ProfileProbe.ConfigureBuffer(sync, ticks);
            sync.InputDelaySettings = Fusion.TimeSyncConfiguration.Selection.Custom;
            sync.MinimumInputDelay = 1;
            Assert.Throws<InvalidOperationException>(() => ProfileProbe.ObservedBuffer(sync));
        }

        [Test]
        public void BufferExperimentRejectsOtherUnitsAmountsAndRedundancy()
        {
            var sync = new Fusion.NetworkProjectConfig().TimeSync;
            Assert.Throws<ArgumentOutOfRangeException>(() => ProfileProbe.ConfigureBuffer(sync, -1));
            Assert.Throws<ArgumentOutOfRangeException>(() => ProfileProbe.ConfigureBuffer(sync, 2));
            ProfileProbe.ConfigureBuffer(sync, 1);
            sync.InputReceiveBufferDelayAddedUnit = Fusion.TimeSyncConfiguration.Unit.Milliseconds;
            Assert.Throws<InvalidOperationException>(() => ProfileProbe.ObservedBuffer(sync));
            ProfileProbe.ConfigureBuffer(sync, 1);
            sync.RedundantInputs++;
            Assert.Throws<InvalidOperationException>(() => ProfileProbe.ObservedBuffer(sync));
        }

        [Test]
        public void FusionNotificationsMatchPlayerAndTickAcrossRollover()
        {
            var audit = new FusionInputAudit();
            var a = Fusion.PlayerRef.FromIndex(0);
            var b = Fusion.PlayerRef.FromIndex(1);
            audit.Missing(a, int.MaxValue - 1);
            audit.Missing(a, int.MaxValue);
            audit.Missing(a, int.MaxValue);
            audit.Missing(b, int.MinValue);
            for (int i = 0; i < ProfileMeter.Window; i++)
                audit.Record(unchecked(int.MaxValue + i), i == 0 ? '0' : '1', i == 1 ? '2' : '1');
            string rest = new string('1', ProfileMeter.Window - 2);
            string zeros = new string('0', ProfileMeter.Window - 2);
            Assert.AreEqual($"fusion=0 first=2147483647 observed=01{rest} missing=10{zeros}", audit.Report(0, a));
            Assert.AreEqual($"fusion=1 first=2147483647 observed=12{rest} missing=01{zeros}", audit.Report(1, b));
        }

        [Test]
        public void FusionAuditRejectsIncompleteAndNonContiguousEvidence()
        {
            var audit = new FusionInputAudit();
            audit.Record(20, '1', '1');
            Assert.Throws<InvalidOperationException>(() => audit.Record(20, '1', '1'));
            Assert.Throws<InvalidOperationException>(() => audit.Record(22, '1', '1'));
            Assert.Throws<InvalidOperationException>(() => audit.Report(0, Fusion.PlayerRef.FromIndex(0)));
        }

        [Test]
        public void InputTimelineKeepsTickOrderAndSplitsLongRunsWithoutTruncation()
        {
            var source = new InputTimeline();
            for (int i = 0; i < 513; i++) source.Created(i - 1, 1000 + i, 3 - i);
            var lines = source.Lines(0).ToArray();
            Assert.AreEqual(33, lines.Length);
            Assert.AreEqual(513, lines.Sum(line => line.Split(';').Length));
            StringAssert.StartsWith("created=4294967295,1000,3;0,1001,2;", lines[0]);
            Assert.AreEqual("created=511,1512,-509", lines[32]);
        }

        [Test]
        public void ServerTimelineSeparatesNeutralAndRepeatedInputForEachSlot()
        {
            var server = new InputTimeline();
            server.Simulated(int.MaxValue, 123, 123, 1, 2);
            server.Simulated(int.MinValue, 155, 156, 0, 1);
            Assert.AreEqual("simulated=2147483647,123,123,1,2;2147483648,155,156,0,1",
                server.Lines(0).Single());
        }

        [Test]
        public void InputLogsUseSharedOffsetsAndRejectInvalidEpochs()
        {
            const long epoch = 1700000000000;
            var client = new InputTimeline();
            var server = new InputTimeline();
            client.Created(12, epoch + 10, 4);
            server.Simulated(12, epoch + 80, epoch + 81, 2, 0);
            Assert.AreEqual("created=12,10,4", client.Lines(epoch).Single());
            Assert.AreEqual("simulated=12,80,81,2,0", server.Lines(epoch).Single());
            Assert.Throws<InvalidOperationException>(() => client.Lines(0).ToArray());
            Assert.Throws<InvalidOperationException>(() => server.Lines(epoch + 100).ToArray());
        }

        [Test]
        public void LateCorrectionHasNoMatchAtCutoffEvenIfNextTickMatches()
        {
            var d = new MotionDiagnostics();
            d.Observe(40, 35, 0, false);
            d.Observe(42, 35, 47, false);
            using var window = new ConvergenceWindow(d);
            d.Observe(43, 36, 1, false);
            d.Observe(43, 36, 1, false);
            d.Observe(44, 37, 5, false);
            d.Observe(71, 64, 0, false);
            Assert.IsFalse(window.Complete);
            d.Observe(72, 65, 0, false);
            Assert.IsTrue(window.Complete);
            d.Observe(73, 66, 104, false);
            Assert.AreEqual("lastMm=47 ageTicks=0 acrossGap=1 historyMisses=0 lastOffset=30 " +
                "matches=3 furtherCorrections=1 misses=0 firstMatch=1 trailingMatches=2", window.Report);
        }

        [Test]
        public void MissingHistoryIsNotEvidenceOfConvergence()
        {
            var d = new MotionDiagnostics();
            d.Observe(40, 35, 8, false);
            d.Observe(41, 36, 0, false, hasHistory: false);
            using var window = new ConvergenceWindow(d);
            d.Observe(42, 37, 0, false, hasHistory: false);
            d.Observe(43, 38, 4, false);
            d.Observe(72, 67, 0, false);
            Assert.IsTrue(window.Complete);
            Assert.AreEqual("lastMm=8 ageTicks=1 acrossGap=0 historyMisses=1 lastOffset=2 " +
                "matches=0 furtherCorrections=1 misses=1 firstMatch=0 trailingMatches=0", window.Report);
        }

        [Test]
        public void FollowUpCountsOnlyFreshSnapshotsAcrossTickRollover()
        {
            var d = new MotionDiagnostics();
            d.Observe(int.MaxValue - 1, 150, 6, false);
            d.Observe(int.MaxValue, 151, 0, false);
            using var window = new ConvergenceWindow(d);
            d.Observe(int.MaxValue - 1, 150, 0, false);
            d.Observe(int.MinValue, 152, 0, false);
            d.Observe(int.MinValue + 29, 181, 9, false);
            Assert.IsTrue(window.Complete);
            Assert.AreEqual("lastMm=6 ageTicks=1 acrossGap=0 historyMisses=0 lastOffset=30 " +
                "matches=1 furtherCorrections=1 misses=0 firstMatch=1 trailingMatches=0", window.Report);
        }

        [Test]
        public void BaselineDisablesSimulationAndClearsDefaults()
        {
            var c = ProfileProbe.Conditions(0, 0, 0);
            Assert.IsFalse(c.Enabled);
            Assert.AreEqual(0, c.DelayMin + c.DelayMax + c.AdditionalJitter +
                c.LossChanceMin + c.LossChanceMax + c.AdditionalLoss + c.ReorderChance);
        }

        [Test]
        public void ConvertsMillisecondsAndPercentToFusionUnits()
        {
            var c = ProfileProbe.Conditions(100, 30, 3);
            Assert.IsTrue(c.Enabled);
            Assert.AreEqual(0.1, c.DelayMin);
            Assert.AreEqual(c.DelayMin, c.DelayMax);
            Assert.AreEqual(0.03, c.AdditionalJitter);
            Assert.AreEqual(0.03, c.LossChanceMin);
            Assert.AreEqual(c.LossChanceMin, c.LossChanceMax);
            Assert.AreEqual(0, c.AdditionalLoss + c.ReorderChance);
        }

        [TestCase(-50, 0, 0)]
        [TestCase(250, 0, 0)]
        [TestCase(50, 20, 0)]
        [TestCase(0, 0, 100)]
        public void RejectsUnknownConditions(int delay, int jitter, int loss)
        {
            Assert.Throws<ArgumentException>(() => ProfileProbe.Conditions(delay, jitter, loss));
        }

        [Test]
        public void UsesNearestRanksOnlyForCompleteWindows()
        {
            Assert.AreEqual("p50Us=120 p95Us=228 p99Us=238 maxUs=240",
                ServerProfile.Distribution(Enumerable.Range(1, 240).Reverse().ToArray()));
            Assert.Throws<ArgumentException>(() => ServerProfile.Distribution(new int[239]));
        }

        [Test]
        public void GapsReorderingAndDuplicatesDoNotInflateJitterOrDelivery()
        {
            var a = new Arrivals();
            a.Add(0, 0);
            a.Add(1, 34333);
            a.Add(1, 36000);
            a.Add(3, 100000);
            a.Add(2, 101000);
            a.Add(4, 130333);
            Assert.AreEqual(5, a.Received);
            Assert.AreEqual(1, a.Duplicates);
            Assert.AreEqual(1, a.Reordered);
            Assert.AreEqual(2, a.Pairs);
            Assert.AreEqual(2000, a.JitterUs);
            Assert.Throws<ArgumentOutOfRangeException>(() => a.Add(-1, 0));
            Assert.Throws<ArgumentOutOfRangeException>(() => a.Add(240, 0));
        }
    }
}
#endif
