#if UNITY_EDITOR || ZONE_DEVELOPMENT_SMOKE
using UnityEngine;

namespace Net006
{
    public enum Life { Active, Dead, Extracted }
    public enum Decision { Invalid, OutOfRange, Dead, Extracted, Finished }

    public static class Zones
    {
        public static readonly Vector3 Exit = new Vector3(0, 0, -9);
        public static readonly Vector3 Hazard = new Vector3(2, 0, -9);
        public const float ExitRadius = 1, HazardRadius = .5f;

        public static bool Contains(Vector3 point, Vector3 center, float radius)
        {
            var offset = point - center;
            return Mathf.Abs(offset.y) <= .4f && offset.x * offset.x + offset.z * offset.z <= radius * radius;
        }
    }

#if UNITY_EDITOR || UNITY_SERVER
    // One instance per admitted participant. The client supplies only the operation number.
    public sealed class ExtractionTrial
    {
        private readonly Decision[] decisions = new Decision[2];
        private readonly int[] ticks = new int[2];
        private int issued;
        public Life State { get; private set; }
        public int EndTick { get; private set; }
        public bool Inside { get; private set; }

        public void Step(int tick, Vector3 feet)
        {
            if (State != Life.Active) return;
            Inside = Zones.Contains(feet, Zones.Exit, Zones.ExitRadius);
            if (Zones.Contains(feet, Zones.Hazard, Zones.HazardRadius))
            {
                State = Life.Dead;
                EndTick = tick;
            }
        }

        public Decision Request(int operation, int tick, out int decided)
        {
            decided = tick;
            if (operation < 1 || operation > decisions.Length) return Decision.Invalid;
            int index = operation - 1;
            if (decisions[index] != Decision.Invalid)
            {
                decided = ticks[index];
                return decisions[index];
            }
            if (index != issued) return Decision.Invalid;
            issued++;
            Decision result;
            if (State == Life.Dead) result = Decision.Dead;
            else if (State == Life.Extracted) result = Decision.Finished;
            else if (!Inside) result = Decision.OutOfRange;
            else
            {
                State = Life.Extracted;
                EndTick = tick;
                result = Decision.Extracted;
            }
            ticks[index] = tick;
            return decisions[index] = result;
        }
    }
#endif
}
#endif
