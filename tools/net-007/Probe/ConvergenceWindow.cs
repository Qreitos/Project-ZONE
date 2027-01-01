#if UNITY_EDITOR || ZONE_DEVELOPMENT_SMOKE
using System;
using Net003;

namespace Net007
{
    // Observe the next second without changing the original NET-003 verdict.
    public sealed class ConvergenceWindow : IDisposable
    {
        public const int Duration = 30;
        private readonly MotionDiagnostics trace;
        private readonly int cutoff;
        private readonly string atFinish;
        private int matches, corrections, misses, firstMatch, trailingMatches, lastOffset;

        public ConvergenceWindow(MotionDiagnostics trace)
        {
            this.trace = trace;
            cutoff = trace.LatestTick;
            int age = trace.LastCorrectionMm > 1 ? unchecked(cutoff - trace.LastCorrectionTick) : 0;
            int gap = trace.LastCorrectionAcrossGap ? 1 : 0;
            atFinish = $"lastMm={trace.LastCorrectionMm} ageTicks={age} acrossGap={gap} historyMisses={trace.HistoryMissesSinceCorrection}";
            trace.FreshSnapshot += Record;
        }

        public bool Complete => unchecked(trace.LatestTick - cutoff) >= Duration;

        private void Record(int tick, int? mm)
        {
            int offset = unchecked(tick - cutoff);
            if (offset <= 0 || offset > Duration) return;
            lastOffset = offset;
            if (!mm.HasValue)
            {
                misses++;
                trailingMatches = 0;
            }
            else if (mm.Value > 1)
            {
                corrections++;
                trailingMatches = 0;
            }
            else
            {
                if (matches == 0) firstMatch = offset;
                matches++;
                trailingMatches++;
            }
        }

        public string Report => $"{atFinish} lastOffset={lastOffset} matches={matches} furtherCorrections={corrections} misses={misses} firstMatch={firstMatch} trailingMatches={trailingMatches}";

        public void Dispose() => trace.FreshSnapshot -= Record;
    }
}
#endif
