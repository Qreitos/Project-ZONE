#if UNITY_EDITOR || ZONE_DEVELOPMENT_SMOKE
using System.Linq;
using Fusion;
using Net003;
using UnityEngine;

namespace Net005
{
    public sealed class CombatRange : NetworkBehaviour, IAfterTick
    {
        public MotorAvatar[] Players;
        [Networked] public NetworkBool Armed { get; private set; }
        [Networked] public NetworkBool TargetDead { get; private set; }
        [Networked] public NetworkBool Complete { get; private set; }
        public bool Ready { get; private set; }
        public bool Failed { get; private set; }
        public int Replies { get; private set; }
        public double ReceivedAt { get; private set; }
        public Receipt Last { get; private set; }

        public override void Spawned() => Ready = true;

#if UNITY_EDITOR || UNITY_SERVER
        private PlayerRef[] peers;
        private readonly ShotTrial trial = new ShotTrial();
        private readonly Shot?[] queued = new Shot?[2];
        private readonly TrialEvidence proof = new TrialEvidence();

        public static bool Authorized(PlayerRef source, PlayerRef authority,
            System.Collections.Generic.IEnumerable<PlayerRef> connected)
            => source.IsRealPlayer && source == authority && connected.Contains(source);

        private readonly RaycastHit[] hits = new RaycastHit[8];

        public static Outcome Trace(Vector3 start, Vector3 end, Collider shooter, Collider target, RaycastHit[] buffer)
        {
            var segment = end - start;
            int count = Physics.RaycastNonAlloc(start, segment.normalized, buffer, segment.magnitude,
                Physics.AllLayers, QueryTriggerInteraction.Ignore);
            if (count == buffer.Length) return Outcome.Blocked;
            float closest = float.PositiveInfinity;
            var result = Outcome.Flying;
            for (int i = 0; i < count; i++)
            {
                var hit = buffer[i];
                if (hit.collider == shooter || hit.distance > closest ||
                    (hit.distance == closest && result == Outcome.Blocked)) continue;
                closest = hit.distance;
                result = hit.collider == target ? Outcome.Hit : Outcome.Blocked;
            }
            return result;
        }

        private Outcome Contact(Vector3 from, Vector3 to) => Trace(from, to,
            Players[0].GetComponent<CharacterController>(), Players[1].GetComponent<CharacterController>(), hits);

        private void Fail(string reason)
        {
            if (!Failed) Debug.Log($"ZONE NET005 serverCheck={reason} tick={Runner.Tick.Raw}");
            Failed = true;
        }

        private void Deliver(int slot, Receipt receipt)
        {
            if (!proof.Record(slot, receipt)) Fail("Evidence");
            Debug.Log($"ZONE NET005 slot={slot} id={receipt.Id} result={receipt.Result} start={receipt.Start} end={receipt.End} ammo={trial.Ammo} health={trial.Health} deaths={trial.Deaths}");
            RPC_Result(peers[slot], receipt);
        }
#endif

        public void AfterTick()
        {
#if UNITY_EDITOR || UNITY_SERVER
            if (!HasStateAuthority || Failed || Complete) return;
            if (peers == null)
            {
                if (Players.Any(p => !p.SpawnObserved || !p.Assigned)) return;
                peers = Players.Select(p => p.Object.InputAuthority).ToArray();
                if (peers[0] == peers[1] || peers.Any(p => !p.IsRealPlayer)) Fail("Peers");
            }
            int now = Runner.Tick.Raw;
            for (int i = 0; i < 2; i++)
            {
                if (!Authorized(peers[i], Players[i].Object.InputAuthority, Runner.CommittedPlayers))
                    Fail("Authority");
                else if (Players[i].State.Tick != now) Fail("MotorTick");
            }
            if (Failed) return;
            Armed = true;
            var completed = trial.Advance(now, Runner.DeltaTime, Contact);
            if (completed.HasValue) Deliver(0, completed.Value);
            TargetDead = trial.Dead;
            for (int i = 0; i < 2; i++)
            {
                if (!queued[i].HasValue) continue;
                var reply = trial.Fire(i, queued[i].Value, now, Players[i].State);
                queued[i] = null;
                if (reply.Result != Outcome.Flying) Deliver(i, reply);
            }
            Complete = !Failed && proof.Complete && trial.Ammo == 0 &&
                trial.Dead && trial.Deaths == 1 && !trial.Flying;
#endif
        }

        [Rpc(RpcSources.Proxies, RpcTargets.StateAuthority, Channel = RpcChannel.Reliable)]
        public void RPC_Fire(Shot request, RpcInfo info = default)
        {
#if UNITY_EDITOR || UNITY_SERVER
            if (!HasStateAuthority || !Armed || Complete || Failed) return;
            int slot = System.Array.IndexOf(peers, info.Source);
            if (slot < 0 || !Authorized(info.Source, Players[slot].Object.InputAuthority,
                Runner.CommittedPlayers)) return;
            // The scripted weapon allows one pending command per peer. Fail closed on bursts.
            if (queued[slot].HasValue)
            {
                if (!queued[slot].Value.Same(request)) Fail("Burst");
                return;
            }
            queued[slot] = request;
#endif
        }

        [Rpc(RpcSources.StateAuthority, RpcTargets.Proxies, Channel = RpcChannel.Reliable)]
        private void RPC_Result([RpcTarget] PlayerRef target, Receipt receipt)
        {
            ReceivedAt = Time.realtimeSinceStartupAsDouble;
            Last = receipt;
            Replies++;
        }
    }
}
#endif
