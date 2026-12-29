#if UNITY_EDITOR || ZONE_DEVELOPMENT_SMOKE
using UnityEngine;

namespace Net003
{
    // Test only. Walk towards the other player, then back away after contact.
    public sealed class ControlledTrial
    {
        public static Intent Command(int tick, int slot, int accepted) => new Intent
        {
            Tick = tick, Keys = accepted < 95 ? Intent.WalkForward : Intent.Back,
            Yaw = slot == 0 ? 90 : 270
        };

        private readonly int[] distance = new int[5];
        private int anchor, samples;
        private bool armed, interrupted;
        public readonly TickRanges Injected = new TickRanges();
        public readonly TickRanges Contacts = new TickRanges();
        private bool touched;

        public bool Withhold(int tick, int accepted, bool valid)
        {
            if (!armed)
            {
                if (accepted >= 10 && valid)
                {
                    anchor = tick;
                    armed = true;
                }
                return false;
            }
            int age = unchecked(tick - anchor);
            if (age < 1 || age > 5) return false;
            if (!valid) interrupted = true;
            if (!valid || age == 5) return false;
            Injected.Add(tick);
            return true;
        }

        public void TouchPlayer() => touched = true;

        public void Step(int tick, Vector3 displacement, int slot, bool repeated)
        {
            if (touched) Contacts.Add(tick);
            touched = false;
            int age = unchecked(tick - anchor);
            if (!armed || age < 1 || age > 5) return;
            if (age != ++samples || repeated != (age <= 2)) interrupted = true;
            if (Mathf.Abs(displacement.z) > .001f) interrupted = true;
            distance[age - 1] = Mathf.RoundToInt(displacement.x * (slot == 0 ? 1000 : -1000));
        }

        // At 30 Hz a 2 m/s walk advances 66.7 mm per tick.
        private static bool Advanced(int mm) => mm >= 65 && mm <= 68;
        public bool Passed => !interrupted && samples == 5 && Injected.Count == 4 &&
            Advanced(distance[0]) && Advanced(distance[1]) &&
            Mathf.Abs(distance[2]) <= 1 && Mathf.Abs(distance[3]) <= 1 &&
            Advanced(distance[4]) && Contacts.Count > 0;

        public string Report => $"injected={Injected} stepMm={string.Join(",", distance)} contacts={Contacts}";
    }
}
#endif
