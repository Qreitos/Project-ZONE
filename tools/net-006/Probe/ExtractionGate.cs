#if UNITY_EDITOR || ZONE_DEVELOPMENT_SMOKE
using System.Linq;
using Fusion;
using Net003;
using UnityEngine;

namespace Net006
{
    public sealed class ExtractionGate : NetworkBehaviour, IAfterTick
    {
        public MotorAvatar[] Players;
        [Networked] public NetworkBool Armed { get; private set; }
        [Networked] public NetworkBool Approach { get; private set; }
        [Networked] public NetworkBool Inside { get; private set; }
        [Networked] public Life First { get; private set; }
        [Networked] public Life Second { get; private set; }
        [Networked] public int DeathTick { get; private set; }
        [Networked] public int ExitTick { get; private set; }
        [Networked] public NetworkBool Complete { get; private set; }
        public bool Ready { get; private set; }
        public bool Failed { get; private set; }
        public int Replies { get; private set; }
        public int Operation { get; private set; }
        public Decision Result { get; private set; }
        public int DecisionTick { get; private set; }

        public override void Spawned() => Ready = true;

        public override void Render()
        {
            if (HasStateAuthority) return;
            if (First != Life.Active) Players[0].Retired = true;
            if (Second != Life.Active) Players[1].Retired = true;
        }

#if UNITY_EDITOR || UNITY_SERVER
        private ExtractionCommands[] commands;

        private int Sender(PlayerRef source)
        {
            if (!HasStateAuthority || !Armed || Complete || Failed || commands == null) return -1;
            for (int i = 0; i < 2; i++)
                if (source == commands[i].Peer && commands[i].Authorized(Players[i].Object.InputAuthority,
                    Runner.CommittedPlayers)) return i;
            return -1;
        }

        private void Fail(string reason)
        {
            if (!Failed) Debug.Log($"ZONE NET006 error={reason} tick={Runner.Tick.Raw}");
            Failed = true;
        }

        private void Process(int slot, int tick)
        {
            var stream = commands[slot];
            var trial = stream.Trial;
            var avatar = Players[slot];
            trial.Step(tick, avatar.State.Feet);
            if (stream.Resolve(tick, Second == Life.Dead, out int op, out var result, out int decided))
            {
                if (slot == 0 && result == Decision.OutOfRange) Approach = true;
                Debug.Log($"ZONE NET006 decision={slot} op={op} result={result} tick={decided} inside={(trial.Inside ? 1 : 0)}");
                RPC_Result(stream.Peer, op, result, decided);
            }
            if (trial.State != Life.Active && !avatar.Retired)
            {
                avatar.Retired = true;
                Debug.Log($"ZONE NET006 ended={slot} state={trial.State} tick={trial.EndTick}");
            }
        }
#endif

        public void AfterTick()
        {
#if UNITY_EDITOR || UNITY_SERVER
            if (!HasStateAuthority || Failed || Complete) return;
            if (commands == null)
            {
                if (Players.Any(p => !p.SpawnObserved || !p.Assigned)) return;
                commands = Players.Select(p => new ExtractionCommands(p.Slot, p.Object.InputAuthority)).ToArray();
                if (commands[0].Peer == commands[1].Peer) { Fail("Peers"); return; }
            }
            int tick = Runner.Tick.Raw;
            for (int i = 0; i < 2; i++)
            {
                var player = Players[i];
                if (!commands[i].ValidateStep(player.Object.InputAuthority, Runner.CommittedPlayers))
                { Fail("Authority"); return; }
                int expectedTick = player.Retired ? commands[i].Trial.EndTick : tick;
                if (player.State.Tick != expectedTick) { Fail("Motor"); return; }
            }
            Armed = true;
            for (int i = 0; i < 2; i++) Process(i, tick);
            First = commands[0].Trial.State;
            Second = commands[1].Trial.State;
            Inside = commands[0].Trial.Inside;
            DeathTick = commands[1].Trial.EndTick;
            ExitTick = commands[0].Trial.EndTick;
            if (First == Life.Dead || Second == Life.Extracted) { Fail("Outcome"); return; }
            Complete = commands[0].Confirmed && commands[1].Confirmed && First == Life.Extracted && Second == Life.Dead;
#endif
        }

        [Rpc(RpcSources.Proxies, RpcTargets.StateAuthority, Channel = RpcChannel.Reliable)]
        public void RPC_Extract(int operation, RpcInfo info = default)
        {
#if UNITY_EDITOR || UNITY_SERVER
            int slot = Sender(info.Source);
            if (slot >= 0) commands[slot].Queue(operation);
#endif
        }

        [Rpc(RpcSources.StateAuthority, RpcTargets.Proxies, Channel = RpcChannel.Reliable)]
        private void RPC_Result([RpcTarget] PlayerRef target, int operation, Decision result, int tick)
        {
            Operation = operation;
            Result = result;
            DecisionTick = tick;
            Replies++;
        }

        [Rpc(RpcSources.Proxies, RpcTargets.StateAuthority, Channel = RpcChannel.Reliable)]
        public void RPC_Confirm(int death, int exit, RpcInfo info = default)
        {
#if UNITY_EDITOR || UNITY_SERVER
            int slot = Sender(info.Source);
            if (slot >= 0 && First == Life.Extracted && Second == Life.Dead &&
                death == DeathTick && exit == ExitTick) commands[slot].Confirm();
#endif
        }
    }
}
#endif
