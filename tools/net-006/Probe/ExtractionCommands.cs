#if UNITY_EDITOR || (ZONE_DEVELOPMENT_SMOKE && UNITY_SERVER)
using Fusion;
using System.Collections.Generic;
using System.Linq;

namespace Net006
{
    // One bounded queue per admitted peer. Extra retries do not advance the scripted trial.
    public sealed class ExtractionCommands
    {
        public readonly ExtractionTrial Trial = new ExtractionTrial();
        public readonly PlayerRef Peer;
        private readonly int slot;
        private int pending, progress;
        public bool Confirmed { get; private set; }

        public ExtractionCommands(int slot, PlayerRef peer)
        {
            this.slot = slot;
            Peer = peer;
        }

        public bool Authorized(PlayerRef owner, IEnumerable<PlayerRef> connected) =>
            Peer.IsRealPlayer && Peer == owner && connected.Contains(Peer);

        public bool ValidateStep(PlayerRef owner, IEnumerable<PlayerRef> connected)
        {
            if (Authorized(owner, connected)) return true;
            pending = 0;
            return false;
        }

        public void Queue(int operation)
        {
            if (Confirmed || pending != 0) return;
            // The second participant's only operation tests extraction after death.
            if (slot == 1 && Trial.State != Life.Dead) return;
            if (operation == 1 || (operation == 2 && slot == 0 && progress >= 2))
                pending = operation;
        }

        public bool Resolve(int tick, bool targetDead, out int operation, out Decision result, out int decided)
        {
            operation = pending;
            pending = 0;
            decided = tick;
            result = Decision.Invalid;
            if (operation == 0) return false;
            result = Trial.Request(operation, tick, out decided);
            if (slot == 1)
            {
                if (result == Decision.Dead && progress < 2) progress++;
            }
            else if (operation == 1 && result == Decision.OutOfRange)
            {
                if (progress == 0) progress++;
                else if (progress == 1 && Trial.Inside && targetDead) progress++;
            }
            else if (operation == 2 && result == Decision.Extracted && progress < 4)
                progress++;
            return true;
        }

        public void Confirm()
        {
            if (pending == 0 && progress == (slot == 0 ? 4 : 2)) Confirmed = true;
        }
    }
}
#endif
