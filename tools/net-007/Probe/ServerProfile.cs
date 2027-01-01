#if UNITY_EDITOR || (UNITY_SERVER && ZONE_DEVELOPMENT_SMOKE)
using System;
using System.Diagnostics;
using Fusion;
using Fusion.Statistics;
using Net003;
using Debug = UnityEngine.Debug;

namespace Net007
{
    public sealed class ServerProfile
    {
        private const int Window = ProfileMeter.Window;
        private readonly int[] work = new int[Window];
        private readonly int[][] rtt = { new int[Window], new int[Window] };
        private readonly MotorAvatar[] players;
        private readonly int[] initialGaps = new int[2];
        private readonly int[] gaps = new int[2];
        private readonly int[] previousReuses = new int[2];
        private readonly InputTimeline timeline;
        private long tickStartMs;
        private readonly Process process = Process.GetCurrentProcess();
        private readonly TimeSpan cpu;
        private readonly int collections;
        private readonly long start;
        private long incoming, outgoing, packetsIn, packetsOut;
        private int updates, batch, maxBatch, gameQueue, reliableQueue;
        public int Count { get; private set; }
        public bool Reported { get; private set; }

        public ServerProfile(MotorAvatar[] players, InputTimeline timeline)
        {
            this.players = players;
            this.timeline = timeline;
            for (int i = 0; i < 2; i++) initialGaps[i] = players[i].Diagnostics.Gaps.Count;
            cpu = process.TotalProcessorTime;
            collections = GC.CollectionCount(0);
            start = Stopwatch.GetTimestamp();
        }

        public void BeginTick()
        {
            for (int i = 0; i < 2; i++) previousReuses[i] = players[i].Diagnostics.Repeated.Count;
            tickStartMs = InputTimeline.NowMs;
        }

        private int InputState(int slot)
        {
            var d = players[slot].Diagnostics;
            if (d.Gaps.Count == initialGaps[slot] + gaps[slot]) return 0;
            return d.Repeated.Count == previousReuses[slot] ? 1 : 2;
        }

        public void Tick(long duration, NetworkRunner runner)
        {
            timeline.Simulated(runner.Tick.Raw, tickStartMs, InputTimeline.NowMs, InputState(0), InputState(1));
            work[Count] = checked((int)Math.Round(duration * (1000000d / Stopwatch.Frequency)));
            for (int i = 0; i < 2; i++)
            {
                double seconds = runner.GetPlayerRtt(players[i].Object.InputAuthority);
                rtt[i][Count] = checked((int)Math.Round(seconds * 1000000));
                gaps[i] = players[i].Diagnostics.Gaps.Count - initialGaps[i];
            }
            batch++;
            Count++;
        }

        // Fusion publishes a single set of counters per update, even for catch-up ticks.
        public void Update(NetworkRunner runner)
        {
            if (!runner.TryGetFusionStatistics(out var statistics)) throw new InvalidOperationException();
            var stats = statistics.SimulationSnapshot.Stats;
            int Read(FusionStatType key) => stats.TryGetValue(key, out float value) ? checked((int)value) : 0;
            incoming += Read(FusionStatType.InBandwidth);
            outgoing += Read(FusionStatType.OutBandwidth);
            packetsIn += Read(FusionStatType.InPackets);
            packetsOut += Read(FusionStatType.OutPackets);
            gameQueue = Math.Max(gameQueue, Read(FusionStatType.GameQueueDepth));
            reliableQueue = Math.Max(reliableQueue, Read(FusionStatType.ReliableQueueDepth));
            maxBatch = Math.Max(batch, maxBatch);
            batch = 0;
            updates++;
            if (Count != Window) return;
            long elapsed = (long)((Stopwatch.GetTimestamp() - start) * (1000000d / Stopwatch.Frequency));
            long cpuMs = (long)(process.TotalProcessorTime - cpu).TotalMilliseconds;
            int gc = GC.CollectionCount(0) - collections;
            long allocated = UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong();
            process.Dispose();
            Debug.Log($"ZONE NET007 ticks={Count} elapsedUs={elapsed} updates={updates} maxBatch={maxBatch} cpuMs={cpuMs} allocated={allocated} gc={gc} {Distribution(work)}");
            Debug.Log($"ZONE NET007 bytesIn={incoming} bytesOut={outgoing} packetsIn={packetsIn} packetsOut={packetsOut} gameQueue={gameQueue} reliableQueue={reliableQueue}");
            for (int i = 0; i < 2; i++)
                Debug.Log($"ZONE NET007 rtt={i} windowGaps={gaps[i]} {Distribution(rtt[i])}");
            Reported = true;
        }

        public static string Distribution(int[] samples)
        {
            if (samples.Length != Window) throw new ArgumentException();
            Array.Sort(samples);
            int Rank(int percent) => samples[(percent * Window + 99) / 100 - 1];
            return $"p50Us={Rank(50)} p95Us={Rank(95)} p99Us={Rank(99)} maxUs={samples[Window - 1]}";
        }
    }
}
#endif
