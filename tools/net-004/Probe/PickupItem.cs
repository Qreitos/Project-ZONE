#if UNITY_EDITOR || ZONE_DEVELOPMENT_SMOKE
using System.Linq;
using Fusion;
using Net003;
using UnityEngine;

namespace Net004
{
    public sealed class PickupItem : NetworkBehaviour, IAfterTick
    {
        public MotorAvatar[] Players;
        public GameObject Model;
        [Networked] public Phase Stage { get; private set; }
        [Networked] public int Version { get; private set; }
        [Networked] public NetworkBool FirstArrived { get; private set; }
        public bool Ready { get; private set; }
        public Result DistantReply { get; private set; }
        public Result ContestReply { get; private set; }
        public int DecisionTick { get; private set; }
        public int Replies { get; private set; }
        public bool Failed { get; private set; }

        public override void Spawned()
        {
            Ready = true;
            if (!HasStateAuthority)
                Model.GetComponent<Renderer>().sharedMaterial = GameObject.Find("Ground").GetComponent<Renderer>().sharedMaterial;
            Model.SetActive(!HasStateAuthority);
        }

        public override void Render()
        {
            if (!HasStateAuthority) Model.SetActive(Version == 0);
        }

#if UNITY_EDITOR || UNITY_SERVER
        private readonly PickupTrial trial = new PickupTrial();
        private PlayerRef[] peers;
        private bool Connected() => peers.All(p => Runner.CommittedPlayers.Contains(p)) &&
            Players[0].Object.InputAuthority == peers[0] && Players[1].Object.InputAuthority == peers[1];

#endif
        public void AfterTick()
        {
#if UNITY_EDITOR || UNITY_SERVER
            if (!HasStateAuthority || Failed || Stage == Phase.Taken) return;
            if (peers == null)
            {
                if (Players.Any(p => !p.SpawnObserved || !p.Assigned)) return;
                peers = Players.Select(p => p.Object.InputAuthority).ToArray();
                if (peers[0] == peers[1] || peers.Any(p => !p.IsRealPlayer)) Failed = true;
            }
            if (Failed || !Connected() || Players[0].State.Tick != Runner.Tick.Raw ||
                Players[1].State.Tick != Runner.Tick.Raw)
            {
                Failed = true;
                return;
            }
            float Distance(int slot) => (Players[slot].State.Feet - transform.position).sqrMagnitude;
            trial.Step(Runner.Tick.Raw, Distance(0), Distance(1), Reply);
            Version = trial.Version;
            Stage = trial.Stage;
            FirstArrived = trial.WaitingForSecond;
            Failed = Stage == Phase.Failed;
#endif
        }

#if UNITY_EDITOR || UNITY_SERVER
        private void Reply(int slot, int operation, Result result, int tick)
        {
            Debug.Log($"ZONE NET004 decision={slot} op={operation} result={result} tick={tick} version={trial.Version}");
            RPC_Reply(peers[slot], operation, result, tick);
        }
#endif

        [Rpc(RpcSources.Proxies, RpcTargets.StateAuthority, Channel = RpcChannel.Reliable)]
        public void RPC_Take(int operation, string item, int version, RpcInfo info = default)
        {
#if UNITY_EDITOR || UNITY_SERVER
            if (!HasStateAuthority || peers == null || Failed) return;
            int slot = System.Array.IndexOf(peers, info.Source);
            if (slot < 0 || !Runner.CommittedPlayers.Contains(info.Source) ||
                Players[slot].Object.InputAuthority != info.Source) return;
            var result = trial.Submit(slot, operation, item, version, out int tick);
            if (result != Result.Pending) RPC_Reply(info.Source, operation, result, tick);
#endif
        }

        [Rpc(RpcSources.StateAuthority, RpcTargets.Proxies, Channel = RpcChannel.Reliable)]
        private void RPC_Reply([RpcTarget] PlayerRef target, int operation, Result result, int tick)
        {
            if (operation == Fixture.Distant) DistantReply = result;
            else if (operation == Fixture.Contest)
            {
                if (Replies > 0 && (ContestReply != result || DecisionTick != tick)) Failed = true;
                ContestReply = result;
                DecisionTick = tick;
                Replies++;
            }
            else Failed = true;
        }
    }
}
#endif
