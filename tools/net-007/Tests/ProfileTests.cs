#if UNITY_EDITOR
using System;
using System.Linq;
using NUnit.Framework;

namespace Net007.Tests
{
    public sealed class ProfileTests
    {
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
