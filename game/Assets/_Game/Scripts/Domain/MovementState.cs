namespace Game.Domain
{
    public enum Stance { Standing, Crouched, Prone }

    public sealed class MovementState
    {
        public Stance Posture { get; private set; }
        public bool RunningSelected { get; private set; }
        public float Strafe { get; private set; }
        public float Forward { get; private set; }
        public int Lean { get; private set; }
        private bool sprintHeld;

        // Prototype speeds in metres per second.
        public float Speed
        {
            get
            {
                if (Strafe == 0 && Forward == 0) return 0;
                if (Posture == Stance.Prone) return 0.8f;
                if (Posture == Stance.Crouched) return 1.4f;
                if (sprintHeld) return 6f;
                return RunningSelected ? 4f : 2f;
            }
        }

        public void ToggleRun() => RunningSelected = !RunningSelected;

        public void TogglePosture(Stance requested, System.Func<Stance, bool> hasClearance)
        {
            var next = Posture == requested ? Stance.Standing : requested;
            if (hasClearance(next)) Posture = next;
        }

        public void SetHeld(bool forward = false, bool back = false, bool left = false, bool right = false,
            bool sprint = false, bool leanLeft = false, bool leanRight = false)
        {
            int x = Axis(left, right);
            int z = Axis(back, forward);
            float scale = x != 0 && z != 0 ? 0.70710678f : 1f;
            Strafe = x * scale;
            Forward = z * scale;
            Lean = Axis(leanLeft, leanRight);
            sprintHeld = sprint;
        }

        private static int Axis(bool negative, bool positive) => (positive ? 1 : 0) - (negative ? 1 : 0);
    }
}
