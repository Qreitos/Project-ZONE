#if UNITY_EDITOR || ZONE_DEVELOPMENT_SMOKE
using Fusion;
using UnityEngine;

namespace Net005
{
    public enum Outcome { Flying, Miss, Blocked, Hit, Killed, Invalid, Conflict, Dead, Empty, Cooldown }

    public struct Shot : INetworkStruct
    {
        public int Id, Tick;
        public float Yaw, Pitch;

        public bool Same(Shot other) => Id == other.Id && Tick == other.Tick &&
            Yaw.Equals(other.Yaw) && Pitch.Equals(other.Pitch);
    }

    public struct Receipt : INetworkStruct
    {
        public int Id, Start, End;
        public Outcome Result;
    }

    public static class Trajectory
    {
        // Synthetic fixture units. No production ammunition data.
        public const int Lifetime = 8;
        public static Vector3 Position(Vector3 origin, Vector3 direction, float seconds)
            => origin + direction * (30f * seconds) + Vector3.down * (4.905f * seconds * seconds);
    }

#if UNITY_EDITOR || UNITY_SERVER
    // Separate acceptance evidence from game state. Both deliveries must match for each command.
    public sealed class TrialEvidence
    {
        private static readonly Outcome[][] Expected =
        {
            new[] { Outcome.Miss, Outcome.Blocked, Outcome.Hit, Outcome.Killed, Outcome.Empty },
            new[] { Outcome.Dead }
        };
        private readonly int[] count = new int[2];
        private readonly Receipt[] first = new Receipt[2];
        public bool Complete => count[0] == 10 && count[1] == 2;

        public bool Record(int slot, Receipt reply)
        {
            int index = count[slot] / 2;
            if (index >= Expected[slot].Length || reply.Id != index + 1 ||
                reply.Result != Expected[slot][index]) return false;
            if (count[slot] % 2 == 0) first[slot] = reply;
            else if (!first[slot].Equals(reply)) return false;
            count[slot]++;
            return true;
        }
    }

    // One test weapon, one target, a bounded sequence per admitted slot for this session only.
    public sealed class ShotTrial
    {
        private sealed class Entry
        {
            public Shot Request;
            public Receipt Reply;
        }

        private readonly Entry[,] ledger = new Entry[2, 6];
        private readonly int[] last = new int[2];
        private Entry flight;
        private Vector3 origin, direction, position;
        private int lastFire, lastCommandTick;
        public int Ammo { get; private set; } = 4;
        public int Health { get; private set; } = 2;
        public bool Dead => Health == 0;
        public int Deaths { get; private set; }
        public bool Flying => flight != null;

        public Receipt Fire(int slot, Shot request, int now, Net003.Frame state)
        {
            var reply = new Receipt { Id = request.Id, Start = now, End = now, Result = Outcome.Invalid };
            if ((uint)slot >= 2 || request.Id < 1 || request.Id > 5) return reply;
            var prior = ledger[slot, request.Id];
            if (prior != null)
            {
                if (prior.Request.Same(request)) return prior.Reply;
                reply.Result = Outcome.Conflict;
                return reply;
            }
            var entry = new Entry { Request = request, Reply = reply };
            ledger[slot, request.Id] = entry;
            // A skipped ID is terminal in this bounded script. A retry cannot become a fresh shot.
            if (request.Id != last[slot] + 1) return reply;
            last[slot] = request.Id;
            if (slot == 1) reply.Result = Dead ? Outcome.Dead : Outcome.Invalid;
            else if (state.Tick != now || state.Posture != 0 || !ValidAim(request, state) ||
                unchecked((uint)(now - request.Tick)) > 15 ||
                (Ammo < 4 && unchecked(request.Tick - lastCommandTick) <= 0)) reply.Result = Outcome.Invalid;
            else if (Ammo == 0) reply.Result = Outcome.Empty;
            else if (Dead) reply.Result = Outcome.Invalid;
            else if (Flying || (Ammo < 4 && unchecked(now - lastFire) < 10)) reply.Result = Outcome.Cooldown;
            else
            {
                Ammo--;
                lastFire = now;
                lastCommandTick = request.Tick;
                flight = entry;
                position = origin = state.Feet + Vector3.up * 1.35f;
                direction = Quaternion.Euler(state.Pitch, state.Yaw, 0) * Vector3.forward;
                reply.Result = Outcome.Flying;
            }
            entry.Reply = reply;
            return reply;
        }

        private static bool ValidAim(Shot shot, Net003.Frame state) =>
            shot.Yaw >= 0 && shot.Yaw < 360 && shot.Pitch >= -85 && shot.Pitch <= 85 &&
            Mathf.Abs(Mathf.DeltaAngle(state.Yaw, shot.Yaw)) <= 1 &&
            Mathf.Abs(state.Pitch - shot.Pitch) <= 1;

        // Advance only on authoritative ticks. The callback returns the nearest contact on this segment.
        public Receipt? Advance(int tick, float delta, System.Func<Vector3, Vector3, Outcome> contact)
        {
            if (!Flying) return null;
            int age = unchecked(tick - lastFire);
            if (age <= 0) return null;
            var next = Trajectory.Position(origin, direction, age * delta);
            var result = contact(position, next);
            position = next;
            if (result == Outcome.Flying && age < Trajectory.Lifetime) return null;
            if (result == Outcome.Flying) result = Outcome.Miss;
            if (result == Outcome.Hit && --Health == 0)
            {
                Deaths++;
                result = Outcome.Killed;
            }
            flight.Reply.End = tick;
            flight.Reply.Result = result;
            var completed = flight.Reply;
            flight = null;
            return completed;
        }
    }
#endif
}
#endif
