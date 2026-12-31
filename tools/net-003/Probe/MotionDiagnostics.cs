#if UNITY_EDITOR || ZONE_DEVELOPMENT_SMOKE
using System.Text;

namespace Net003
{
    // Local to the probe. No extra replicated state or per-tick logging.
    public sealed class TickRanges
    {
        private readonly int[] starts = new int[32], ends = new int[32];
        private int runs, length, last;
        public int Count { get; private set; }
        public int Longest { get; private set; }

        public void Add(int tick)
        {
            Count++;
            if (runs > 0 && unchecked(tick - last) == 1) length++;
            else
            {
                length = 1;
                if (runs < starts.Length) starts[runs] = tick;
                runs++;
            }
            last = tick;
            if (runs <= ends.Length) ends[runs - 1] = tick;
            if (length > Longest) Longest = length;
        }

        public override string ToString()
        {
            if (runs == 0) return "none";
            var result = new StringBuilder();
            for (int i = 0; i < runs && i < starts.Length; i++)
            {
                if (i > 0) result.Append(',');
                result.Append(starts[i]);
                if (starts[i] != ends[i]) result.Append("..").Append(ends[i]);
            }
            if (runs > starts.Length) result.Append(",more");
            return result.ToString();
        }
    }

    public sealed class MotionDiagnostics
    {
        public int BeforeFirst { get; private set; }
        public readonly TickRanges Gaps = new TickRanges(), Stops = new TickRanges();
        public readonly TickRanges Adjustments = new TickRanges();
        public readonly TickRanges Created = new TickRanges(), Repeated = new TickRanges();
        public int FirstAccepted;
        private int previousTick, previousAccepted, peakMm, peakTick;
        private bool observed;
        public int Startup, Gap, Stop, Mixed, Clean, Unknown;
        public int LatestTick => previousTick;
        public int LastCorrectionTick { get; private set; }
        public int LastCorrectionMm { get; private set; }
        public bool LastCorrectionAcrossGap { get; private set; }
        public int HistoryMissesSinceCorrection { get; private set; }
        public event System.Action<int, int?> FreshSnapshot;

        public void Missing(int tick, int accepted)
        {
            if (accepted == 0) BeforeFirst++;
            else Gaps.Add(tick);
        }

        private const int FirstStop = 70, LastStop = 74;
        public static bool Forced(int accepted) => accepted >= FirstStop && accepted <= LastStop;

        // Compare successive authoritative snapshots, including skipped ticks.
        // In a passing run Invalid == 0, so unaccepted ticks had no input.
        public void Observe(int tick, int accepted, int mm, bool manual, bool hasHistory = true)
        {
            int span = unchecked(tick - previousTick);
            int inputs = accepted - previousAccepted;
            if (!hasHistory && Adjustments.Count > 0) HistoryMissesSinceCorrection++;
            if (mm > 1)
            {
                Adjustments.Add(tick);
                if (mm > peakMm) { peakMm = mm; peakTick = tick; }
                bool gap = inputs < span;
                LastCorrectionTick = tick;
                LastCorrectionMm = mm;
                LastCorrectionAcrossGap = observed && span > 0 && inputs >= 0 && gap;
                HistoryMissesSinceCorrection = 0;
                bool stop = !manual && inputs > 0 && previousAccepted < LastStop && accepted >= FirstStop;
                if (!observed || span <= 0 || inputs < 0 || inputs > span) Unknown++;
                else if (accepted == 0) Startup++;
                else if (gap && (previousAccepted == 0 || stop)) Mixed++;
                else if (gap) Gap++;
                else if (stop) Stop++;
                else Clean++;
            }
            if (observed && span <= 0) return;
            previousTick = tick;
            previousAccepted = accepted;
            FreshSnapshot?.Invoke(tick, hasHistory ? mm : (int?)null);
            observed = true;
        }

        public string ServerReport => $"beforeFirst={BeforeFirst} gaps={Gaps.Count} longest={Gaps.Longest} absent={Gaps} stops={Stops}";
        public string ClientReport => $"startup={Startup} gap={Gap} stop={Stop} mixed={Mixed} clean={Clean} unknown={Unknown} peakTick={peakTick} adjusted={Adjustments}";
    }
}
#endif
