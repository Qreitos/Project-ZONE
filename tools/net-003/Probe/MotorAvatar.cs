#if UNITY_EDITOR || ZONE_DEVELOPMENT_SMOKE
using System.Linq;
using Fusion;
using Game.Domain;
using Game.Unity.Shared;
using UnityEngine;

namespace Net003
{
    public sealed class MotorAvatar : NetworkBehaviour, IAfterClientPredictionReset
    {
        public int Slot;
        public GameObject Boundary;
        [Networked] public Frame State { get; private set; }
        [Networked] public NetworkBool Assigned { get; private set; }
        [Networked] public int Accepted { get; private set; }
        // The extraction probe retires a participant after its final authoritative motor step.
        public bool Retired { get; set; }
        public bool SpawnObserved { get; private set; }
        public int Invalid, Missing, Blocked;
        public readonly MotionDiagnostics Diagnostics = new MotionDiagnostics();
        private readonly HeldMovement held = new HeldMovement();
        public int Predicted, Lead, Replayed, Corrections, MaxErrorMm, Converged;
        public int Samples, VisibleMoves, Blended, Smoothed, Presented;
        public int MinAge = int.MaxValue, MaxAge, DelayErrors;
        public static bool Manual;
        public static bool Controlled;
        public ControlledTrial Trial { get; private set; }
        private CharacterMotor motor;
        private MotorAvatar opponent;
        private PredictionBody obstacle;
        private bool contacted;
        public int ForwardHits { get; private set; }
        public int ReplayHits { get; private set; }

        public void BindOpponent(MotorAvatar other)
        {
            if (HasStateAuthority || !HasInputAuthority || other == this ||
                other.HasInputAuthority || other.Runner != Runner || obstacle != null)
                throw new System.InvalidOperationException();
            opponent = other;
            obstacle = new PredictionBody(other.transform);
        }

        private readonly History history = new History();
        private Vector3 visualOffset;
        private double received;
        private float phase;
        private AvatarView view;

        public override void Spawned()
        {
            // NET-002 still needs the original open edge when running without Fusion.
            Boundary.SetActive(true);
            SpawnObserved = true;
            held.Clear();
            if (Controlled && HasStateAuthority) Trial = new ControlledTrial();
            if (HasStateAuthority)
                State = new Frame { Feet = transform.position, Yaw = 90 + Slot * 180 };
            else
                // Input authority is assigned after spawn. Only the owner runs the motor.
                Runner.SetIsSimulated(Object, true);
        }

        public void AfterClientPredictionReset()
        {
            if (!Assigned || !HasInputAuthority) return;
            if (!history.Read(State.Tick, out var saved))
            {
                Diagnostics.Observe(State.Tick, Accepted, 0, Manual, hasHistory: false);
                return;
            }
            Vector3 error = saved.Feet - State.Feet;
            int mm = Mathf.RoundToInt(error.magnitude * 1000);
            Diagnostics.Observe(State.Tick, Accepted, mm, Manual);
            if (mm <= 1)
            {
                if (Corrections > 0) Converged++;
                return;
            }
            Corrections++;
            Converged = 0;
            MaxErrorMm = Mathf.Max(MaxErrorMm, mm);
            if (mm >= 1000)
            {
                history.Reset();
                visualOffset = default;
            }
            else visualOffset = Vector3.ClampMagnitude(visualOffset + error, 0.4f);
        }

        private void OnControllerColliderHit(ControllerColliderHit hit)
        {
            if (obstacle != null && obstacle.Matches(hit.collider)) contacted = true;
            if (Trial != null && hit.collider.TryGetComponent<MotorAvatar>(out var other) && other != this)
                Trial.TouchPlayer();
        }

        public override void FixedUpdateNetwork()
        {
            if (Retired) return;
            if (!Assigned && HasStateAuthority)
            {
                if (Runner.CommittedPlayers.Count() != 2) return;
                var player = Runner.CommittedPlayers.OrderBy(p => p.RawEncoded).ElementAt(Slot);
                Object.AssignInputAuthority(player);
                Assigned = true;
            }
            if (!Assigned || (!HasStateAuthority && !HasInputAuthority)) return;
            if (motor == null)
            {
                gameObject.layer = LayerMask.NameToLayer("Ignore Raycast");
                motor = new CharacterMotor(gameObject.AddComponent<CharacterController>());
            }
            var previous = State;
            motor.Restore(previous.Feet, (Stance)previous.Posture, previous.Fall, previous.Grounded);
            int tick = Runner.Tick.Raw;
            bool available = GetInput(out Intent input);
            bool valid = available && input.Valid(tick);
            bool repeated = false;
            if (HasStateAuthority)
            {
                if (Trial != null && Trial.Withhold(tick, Accepted, valid))
                    available = valid = false;
                if (!available)
                {
                    Missing++;
                    Diagnostics.Missing(tick, Accepted);
                }
                else if (!valid)
                {
                    Invalid++;
                    held.Clear();
                }
                else
                {
                    if (++Accepted == 1) Diagnostics.FirstAccepted = tick;
                    if (MotionDiagnostics.Forced(Accepted) && !Manual)
                    {
                        // Simulate a server-only obstruction, without changing client input.
                        input.Keys = 0;
                        Blocked++;
                        Diagnostics.Stops.Add(tick);
                    }
                    held.Record(input);
                }
            }
            if (!valid)
            {
                input = new Intent { Tick = tick, Posture = previous.Posture, Yaw = previous.Yaw, Pitch = previous.Pitch };
                if (HasStateAuthority && !available && held.TryRepeat(tick, ref input))
                {
                    repeated = true;
                    Diagnostics.Repeated.Add(tick);
                }
            }
            contacted = false;
            if (!HasStateAuthority && obstacle != null && opponent && opponent.Object &&
                opponent.Object.IsValid && opponent.Assigned && !opponent.HasInputAuthority)
                obstacle.Prepare(tick, opponent.State, previous.Feet);
            try
            {
                input.Apply(motor);
                motor.Step(input.Yaw, Runner.DeltaTime);
            }
            finally
            {
                obstacle?.Disable();
            }
            if (contacted)
            {
                if (Runner.IsResimulation) ReplayHits++;
                else ForwardHits++;
            }
            Trial?.Step(tick, transform.position - previous.Feet, Slot, repeated);
            State = new Frame
            {
                Tick = tick, Feet = transform.position, Grounded = motor.Grounded, Fall = motor.FallSpeed,
                Posture = (int)motor.State.Posture, Lean = motor.State.Lean, Yaw = input.Yaw, Pitch = input.Pitch
            };
            if (HasStateAuthority) return;
            history.Store(State);
            if (Runner.IsResimulation) Replayed++;
            int ahead = unchecked(tick - Runner.LatestServerTick.Raw);
            if (Runner.IsForward && valid && ahead > 0 &&
                (State.Feet - previous.Feet).sqrMagnitude > 0.0001f)
            {
                Predicted++;
                Lead = Mathf.Max(Lead, ahead);
            }
        }

        public override void Render()
        {
            if (!Assigned || HasStateAuthority) return;
            if (HasInputAuthority)
            {
                if (motor == null || !Camera.main) return;
                view ??= new AvatarView(Camera.main);
                if (visualOffset.sqrMagnitude > 0.000001f) Smoothed++;
                visualOffset = Vector3.MoveTowards(visualOffset, Vector3.zero, 1.5f * Time.deltaTime);
                view.Look(State, visualOffset);
                if (unchecked(State.Tick - Runner.LatestServerTick.Raw) > 0 &&
                    history.Read(unchecked(State.Tick - 1), out var prior) && prior.Feet != State.Feet)
                    Presented++;
                return;
            }
            if (!history.Ready || unchecked(State.Tick - history.Latest) > 0)
            {
                history.Store(State);
                received = Time.unscaledTimeAsDouble;
                phase = Runner.LocalAlpha;
            }
            float alpha = phase + (float)(Time.unscaledTimeAsDouble - received) / Runner.DeltaTime;
            if (!history.Sample(alpha, out var sample, out float age, out bool between)) return;
            view ??= new AvatarView(transform);
            if (view.Show(sample))
            {
                VisibleMoves++;
                if (between) Blended++;
            }
            // Age relative to the latest whole snapshot vs delay on the fractional clock.
            int millis = Mathf.RoundToInt(age * Runner.DeltaTime * 1000);
            MinAge = Mathf.Min(MinAge, millis);
            MaxAge = Mathf.Max(MaxAge, millis);
            if (Mathf.Abs(age + Mathf.Clamp01(alpha) - 2) > 0.001f) DelayErrors++;
            Samples++;
        }
    }
}
#endif
