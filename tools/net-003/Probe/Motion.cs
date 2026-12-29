#if UNITY_EDITOR || ZONE_DEVELOPMENT_SMOKE
using Fusion;
using Game.Domain;
using Game.Unity.Shared;
using UnityEngine;

namespace Net003
{
    // One absolute intent per Fusion input tick. No edge-triggered actions during replay.
    public struct Intent : INetworkInput
    {
        public const int WalkForward = 1, Back = 2, Left = 4, Right = 8, Sprint = 16,
            Run = 32, LeanLeft = 64, LeanRight = 128;
        public int Tick, Keys, Posture;
        public float Yaw, Pitch;

        public bool Valid(int tick) => Tick == tick && (Keys & ~255) == 0 &&
            Posture >= 0 && Posture <= (int)Stance.Prone &&
            Yaw >= 0 && Yaw < 360 && Pitch >= -85 && Pitch <= 85;

        private bool Held(int mask) => (Keys & mask) != 0;

        public void Apply(CharacterMotor motor)
        {
            var state = motor.State;
            if (state.RunningSelected != Held(Run)) state.ToggleRun();
            if ((int)state.Posture != Posture) motor.TogglePosture((Stance)Posture);
            state.SetHeld(Held(WalkForward), Held(Back), Held(Left), Held(Right),
                Held(Sprint), Held(LeanLeft), Held(LeanRight));
        }

        public static Intent Scripted(int tick, int slot)
        {
            int phase = (int)((uint)tick % 180);
            int keys = phase % 30 < 15 ? Right : Left;
            if (phase < 30) keys |= Run;
            if (phase >= 60 && phase < 90) keys |= LeanLeft;
            if (phase >= 90 && phase < 120) keys |= LeanRight;
            return new Intent
            {
                Tick = tick, Keys = keys, Posture = phase < 60 ? 0 : phase < 120 ? 1 : 2,
                Yaw = 90 + 180 * slot + 3 * Mathf.Sin(phase * 0.1f), Pitch = 6
            };
        }
    }

    public struct Frame : INetworkStruct
    {
        public int Tick, Posture, Lean;
        public Vector3 Feet;
        public float Fall, Yaw, Pitch;
        public NetworkBool Grounded;
    }

    public sealed class History
    {
        private const int Size = 64;
        private readonly Frame[] frames = new Frame[Size];
        private readonly bool[] filled = new bool[Size];
        public int Latest { get; private set; }
        public bool Ready { get; private set; }

        public void Reset()
        {
            System.Array.Clear(filled, 0, Size);
            Ready = false;
        }

        public void Store(Frame frame)
        {
            int index = frame.Tick & (Size - 1);
            frames[index] = frame;
            filled[index] = true;
            Latest = frame.Tick;
            Ready = true;
        }

        public bool Read(int tick, out Frame frame)
        {
            int index = tick & (Size - 1);
            frame = frames[index];
            return filled[index] && frame.Tick == tick;
        }

        // Bracket a missing snapshot with real samples. Never extrapolate.
        public bool Sample(float alpha, out Frame result, out float age, out bool between)
        {
            result = default;
            age = 0;
            between = false;
            if (!Ready) return false;
            int target = unchecked(Latest - 2);
            for (int gap = 0; gap < Size - 2; gap++)
            {
                if (!Read(unchecked(target - gap), out var a)) continue;
                if (!Read(unchecked(target + 1), out var b)) Read(Latest, out b);
                int span = unchecked(b.Tick - a.Tick);
                float t = (gap + Mathf.Clamp01(alpha)) / span;
                result = a;
                result.Feet = Vector3.Lerp(a.Feet, b.Feet, t);
                age = unchecked(Latest - a.Tick) - t * span;
                between = result.Feet != a.Feet && result.Feet != b.Feet;
                result.Yaw = Mathf.LerpAngle(a.Yaw, b.Yaw, t);
                result.Pitch = Mathf.Lerp(a.Pitch, b.Pitch, t);
                return true;
            }
            return false;
        }
    }
}
#endif
