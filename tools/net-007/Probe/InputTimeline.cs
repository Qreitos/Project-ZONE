#if UNITY_EDITOR || ZONE_DEVELOPMENT_SMOKE
using System;
using System.Collections.Generic;
using System.Text;

namespace Net007
{
    // All three processes run on the same Fedora host. Never send these clocks over Fusion.
    public sealed class InputTimeline
    {
        private const int ChunkSize = 16;
        private readonly List<(uint tick, long ms, long value, int a, int b)> samples = new(512);

        public static long NowMs => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

        public void Created(int tick, long ms, int lead) =>
            samples.Add((unchecked((uint)tick), ms, lead, -1, -1));

        public void Simulated(int tick, long start, long end, int a, int b) =>
            samples.Add((unchecked((uint)tick), start, end, a, b));

        private static long Relative(long timeMs, long originMs)
        {
            long delta = checked(timeMs - originMs);
            if (delta < 0 || delta > 300000) throw new InvalidOperationException();
            return delta;
        }

        // Emit only offsets from the shared launcher epoch, including when Unity writes a file log.
        public IEnumerable<string> Lines(long originMs)
        {
            var line = new StringBuilder();
            for (int i = 0; i < samples.Count; i++)
            {
                var s = samples[i];
                if (line.Length == 0) line.Append(s.a < 0 ? "created=" : "simulated=");
                else line.Append(';');
                line.Append(s.tick).Append(',').Append(Relative(s.ms, originMs)).Append(',')
                    .Append(s.a < 0 ? s.value : Relative(s.value, originMs));
                if (s.a >= 0) line.Append(',').Append(s.a).Append(',').Append(s.b);
                if ((i + 1) % ChunkSize == 0 || i + 1 == samples.Count)
                {
                    yield return line.ToString();
                    line.Clear();
                }
            }
        }
    }
}
#endif
