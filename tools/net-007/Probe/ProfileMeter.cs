#if UNITY_EDITOR || ZONE_DEVELOPMENT_SMOKE
using System;
using System.Diagnostics;
using Fusion;
using Net003;

namespace Net007
{
    public sealed class Arrivals
    {
        private readonly bool[] seen = new bool[ProfileMeter.Window];
        private int highest = -1;
        private long previous, variation;
        public int Received { get; private set; }
        public int Duplicates { get; private set; }
        public int Reordered { get; private set; }
        public int Pairs { get; private set; }
        public long JitterUs => Pairs == 0 ? 0 : variation / Pairs;

        // Only consecutive sequence numbers advancing the high-water mark form a pair.
        public void Add(int sequence, long timeUs)
        {
            if ((uint)sequence >= seen.Length) throw new ArgumentOutOfRangeException();
            if (seen[sequence]) { Duplicates++; return; }
            seen[sequence] = true;
            Received++;
            if (sequence < highest) { Reordered++; return; }
            if (highest >= 0 && sequence == highest + 1)
            {
                variation += Math.Abs(timeUs - previous - 33333);
                Pairs++;
            }
            highest = sequence;
            previous = timeUs;
        }
    }

    public sealed class ProfileMeter : NetworkBehaviour, IBeforeTick, IAfterTick, IAfterUpdate
    {
        public const int Window = 240;
        public MotorAvatar[] Players;
        public readonly Arrivals Pulses = new Arrivals();
        public readonly InputTimeline Inputs = new InputTimeline();
        [Networked] public NetworkBool Finished { get; private set; }

        [Rpc(RpcSources.StateAuthority, RpcTargets.Proxies, Channel = RpcChannel.Unreliable, TickAligned = false)]
        private RpcInvokeInfo RPC_Pulse(int sequence)
        {
            Pulses.Add(sequence, (long)(Stopwatch.GetTimestamp() * (1000000d / Stopwatch.Frequency)));
            return default;
        }

#if UNITY_EDITOR || UNITY_SERVER
        public readonly FusionInputAudit Audit = new FusionInputAudit();
        private ServerProfile profile;
        private long started;
        private int tail;

        public void BeforeTick()
        {
            if (!HasStateAuthority) return;
            if (profile == null)
            {
                if (Players[0].Accepted < 30 || Players[1].Accepted < 30) return;
                profile = new ServerProfile(Players, Inputs);
            }
            if (profile.Count == Window) return;
            profile.BeginTick();
            started = Stopwatch.GetTimestamp();
        }

        public void AfterTick()
        {
            if (profile == null || Finished) return;
            if (profile.Count == Window)
            {
                // Leave time for the last unreliable messages and a fresh authoritative state.
                if (profile.Reported && ++tail >= 45 &&
                    Players[0].Accepted >= Window && Players[1].Accepted >= Window)
                    Finished = true;
                return;
            }
            int sequence = profile.Count;
            profile.Tick(Stopwatch.GetTimestamp() - started, Runner);
            Audit.Capture(Runner, Players);
            var info = RPC_Pulse(sequence);
            if ((info.SendMessageResult & RpcSendMessageResult.MaskNotSent) != 0)
                throw new InvalidOperationException();
        }

        public void AfterUpdate()
        {
            if (profile != null && !profile.Reported) profile.Update(Runner);
        }
#else
        public void BeforeTick() { }
        public void AfterTick() { }
        public void AfterUpdate() { }
#endif
    }
}
#endif
