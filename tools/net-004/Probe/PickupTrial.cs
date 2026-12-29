#if UNITY_EDITOR || ZONE_DEVELOPMENT_SMOKE
namespace Net004
{
    public enum Phase { Waiting, Distant, Approach, Contest, Taken, Failed }
    public enum Result { Pending, Denied, Conflict, Unknown, Stale, OutOfRange, Granted }

    public static class Fixture
    {
        public const string Item = "9fa18f12-2258-4ed1-ab4c-9a4c18c7b0c1";
        public const int Distant = 1, Contest = 2;
    }

#if UNITY_EDITOR || UNITY_SERVER
    // One instance per server session. Slots are bound to two admitted peers for its lifetime.
    public sealed class PickupTrial
    {
        private sealed class Request
        {
            public int Slot, Operation, Version, Tick;
            public string Item;
            public Result Result;
        }

        // Two operations per peer. Never allocate a queue indexed by arbitrary client IDs.
        private readonly Request[,] requests = new Request[2, 2];
        private readonly Request[] pending = new Request[2];
        private int count;
        public Phase Stage { get; private set; } = Phase.Distant;
        public bool WaitingForSecond => Stage == Phase.Contest && count == 1;
        public int Owner { get; private set; } = -1;
        public int Version => Owner < 0 ? 0 : 1;

        public Result Submit(int slot, int operation, string item, int version, out int tick)
        {
            tick = 0;
            if ((uint)slot >= 2 || (operation != Fixture.Distant && operation != Fixture.Contest))
                return Result.Denied;
            var saved = requests[slot, operation - 1];
            if (saved != null)
            {
                if (saved.Item != item || saved.Version != version) return Result.Conflict;
                tick = saved.Tick;
                return saved.Result;
            }
            if (operation == Fixture.Distant ? Stage != Phase.Distant || slot != 0 : Stage != Phase.Contest)
                return Result.Denied;
            var request = new Request { Slot = slot, Operation = operation, Item = item, Version = version };
            requests[slot, operation - 1] = request;
            pending[count++] = request;
            return Result.Pending;
        }

        private static bool InRange(float squared) => squared >= 0 && squared <= 4;

        // Both distances are read from the same authoritative step, never from an RPC.
        public void Step(int tick, float firstSquared, float secondSquared,
            System.Action<int, int, Result, int> reply)
        {
            if (Stage == Phase.Approach && InRange(firstSquared) && InRange(secondSquared))
                Stage = Phase.Contest;
            if (count == 0 || (Stage == Phase.Contest && count < 2)) return;
            // Resolve in arrival order. Only the first valid transition can consume version zero.
            for (int i = 0; i < count; i++)
            {
                var request = pending[i];
                request.Tick = tick;
                if (request.Item != Fixture.Item) request.Result = Result.Unknown;
                else if (request.Version != Version || Owner >= 0) request.Result = Result.Stale;
                else if (!InRange(request.Slot == 0 ? firstSquared : secondSquared))
                    request.Result = Result.OutOfRange;
                else if (Stage != Phase.Contest) request.Result = Result.Denied;
                else
                {
                    Owner = request.Slot;
                    request.Result = Result.Granted;
                }
            }
            Stage = Owner >= 0 ? Phase.Taken :
                Stage == Phase.Distant && pending[0].Result == Result.OutOfRange ? Phase.Approach : Phase.Failed;
            int resolved = count;
            count = 0;
            for (int i = 0; i < resolved; i++)
            {
                var request = pending[i];
                reply(request.Slot, request.Operation, request.Result, request.Tick);
            }
        }
    }
#endif
}
#endif
