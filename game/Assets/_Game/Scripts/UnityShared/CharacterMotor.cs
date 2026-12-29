using Game.Domain;
using UnityEngine;

namespace Game.Unity.Shared
{
    public sealed class CharacterMotor
    {
        private readonly CharacterController body;
        private readonly Collider[] clearanceHits = new Collider[2];
        private float verticalSpeed;

        public MovementState State { get; } = new MovementState();

        public CharacterMotor(CharacterController body)
        {
            this.body = body;
            body.radius = 0.29f;
            body.skinWidth = 0.025f;
            body.stepOffset = 0.25f;
            body.minMoveDistance = 0;
            Resize();
        }

        private static float Height(Stance posture) =>
            posture == Stance.Prone ? 0.66f : posture == Stance.Crouched ? 1.2f : 1.8f;

        public void TogglePosture(Stance requested)
        {
            var old = State.Posture;
            State.TogglePosture(requested, HasClearance);
            if (old != State.Posture) Resize();
        }

        private void Resize()
        {
            body.height = Height(State.Posture);
            body.center = Vector3.up * (body.height * 0.5f);
            body.stepOffset = State.Posture == Stance.Prone ? 0.08f : 0.25f;
        }

        private bool HasClearance(Stance next)
        {
            float height = Height(next);
            if (height <= body.height) return true;
            // Only check the additional volume above the existing capsule.
            Vector3 feet = body.transform.position;
            int hits = Physics.OverlapCapsuleNonAlloc(
                feet + Vector3.up * (body.height - body.radius),
                feet + Vector3.up * (height - body.radius),
                body.radius, clearanceHits, ~0, QueryTriggerInteraction.Ignore);
            return hits == 0 || (hits == 1 && clearanceHits[0] == body);
        }

        public void Step(float yaw, float seconds)
        {
            if (body.isGrounded && verticalSpeed < 0) verticalSpeed = -2f;
            verticalSpeed += Physics.gravity.y * seconds;
            var direction = Quaternion.Euler(0, yaw, 0) * new Vector3(State.Strafe, 0, State.Forward);
            var velocity = direction * State.Speed + Vector3.up * verticalSpeed;
            body.Move(velocity * seconds);
        }
    }
}
