#if UNITY_EDITOR || (UNITY_SERVER && ZONE_DEVELOPMENT_SMOKE)
using System;
using System.Collections.Generic;
using Fusion;
using Net003;

namespace Net007
{
    // Observe Fusion without providing a replacement for a missing input.
    public sealed class FusionInputAudit
    {
        private readonly HashSet<(PlayerRef player, int tick)> missing = new();
        private readonly char[][] observed = { new char[ProfileMeter.Window], new char[ProfileMeter.Window] };
        private int firstTick, count;

        public void Missing(PlayerRef player, int tick) => missing.Add((player, tick));

        public void Capture(NetworkRunner runner, MotorAvatar[] players)
        {
            int tick = runner.Tick.Raw;
            char Read(PlayerRef player)
            {
                if (!runner.TryGetInputForPlayer<Intent>(player, out var intent)) return '0';
                return intent.Valid(tick) ? '1' : '2';
            }
            Record(tick, Read(players[0].Object.InputAuthority), Read(players[1].Object.InputAuthority));
        }

        public void Record(int tick, char first, char second)
        {
            if (count == 0) firstTick = tick;
            if (count >= ProfileMeter.Window || unchecked(tick - firstTick) != count)
                throw new InvalidOperationException();
            observed[0][count] = first;
            observed[1][count] = second;
            count++;
        }

        public string Report(int slot, PlayerRef player)
        {
            if (count != ProfileMeter.Window) throw new InvalidOperationException();
            var notified = new char[count];
            for (int i = 0; i < count; i++)
                notified[i] = missing.Contains((player, unchecked(firstTick + i))) ? '1' : '0';
            return $"fusion={slot} first={unchecked((uint)firstTick)} observed={new string(observed[slot])} missing={new string(notified)}";
        }
    }
}
#endif
