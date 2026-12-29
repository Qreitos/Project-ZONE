#if UNITY_EDITOR || ZONE_DEVELOPMENT_SMOKE
using Game.Domain;
using Game.Unity.Shared;
using UnityEngine;

namespace Net003
{
    // A client-only obstacle. Never move the rendered avatar or simulate remote input.
    public sealed class PredictionBody
    {
        private readonly CharacterController body;
        private readonly CharacterMotor shape;
        private Frame last;
        private bool sampled;
        private Vector3 travel;

        public PredictionBody(Transform remote)
        {
            var obstacle = new GameObject("Remote movement obstacle");
            obstacle.layer = LayerMask.NameToLayer("Ignore Raycast");
            obstacle.transform.SetParent(remote, false);
            body = obstacle.AddComponent<CharacterController>();
            shape = new CharacterMotor(body);
            body.enabled = false;
        }

        public bool Matches(Collider collider) => body && collider == body;

        public void Disable()
        {
            if (body && body.enabled) body.enabled = false;
        }

        public void Prepare(int tick, Frame confirmed, Vector3 ownerFeet)
        {
            // Use only a preceding authoritative sample, including during replay.
            // Bound stale blocking to the six-tick lead observed in NET-003.
            int age = unchecked(tick - confirmed.Tick);
            if (!body || age < 1 || age > 6)
            {
                Disable();
                return;
            }
            if (!sampled || confirmed.Tick != last.Tick || confirmed.Feet != last.Feet ||
                confirmed.Posture != last.Posture)
            {
                travel = sampled && unchecked(confirmed.Tick - last.Tick) == 1 &&
                    confirmed.Posture == last.Posture ? confirmed.Feet - last.Feet : Vector3.zero;
                last = confirmed;
                sampled = true;
            }

            var position = confirmed.Feet;
            var offset = position - ownerFeet;
            // Don't keep the follower pinned to the leader's previous position.
            // Project at most one walking step from the snapshot, never accumulate per replay.
            const float walkStep = 2f / 30;
            if (offset.sqrMagnitude < 1f && Mathf.Abs(travel.y) < .001f &&
                travel.sqrMagnitude <= .201f * .201f &&
                Vector3.Dot(offset.normalized, travel.normalized) > .99f)
            {
                position += Vector3.ClampMagnitude(new Vector3(travel.x, 0, travel.z), walkStep);
            }
            shape.Restore(position, (Stance)confirmed.Posture, 0, false);
            if (!body.enabled) body.enabled = true;
        }
    }
}
#endif
