#if UNITY_EDITOR || ZONE_DEVELOPMENT_SMOKE
namespace Net003
{
    // Server only. Remember held movement after validation and any forced stop.
    public sealed class HeldMovement
    {
        private const int Directions = Intent.WalkForward | Intent.Back | Intent.Left | Intent.Right;
        private int keys, sourceTick;

        public void Record(Intent command)
        {
            sourceTick = command.Tick;
            keys = command.Keys & (Directions | Intent.Run | Intent.Sprint);
        }

        public void Clear() => keys = 0;

        public bool TryRepeat(int tick, ref Intent neutral)
        {
            int age = unchecked(tick - sourceTick);
            if (age < 1 || age > 2 || (keys & Directions) == 0) return false;
            neutral.Keys = keys;
            return true;
        }
    }
}
#endif
