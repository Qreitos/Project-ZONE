#if UNITY_EDITOR || ZONE_DEVELOPMENT_SMOKE
using System.Collections.Generic;
using System.Linq;
using Fusion;

namespace Net001
{
    public sealed class SessionCounter : NetworkBehaviour
    {
        [Networked] public int Steps { get; private set; }
        [Networked] public NetworkBool Complete { get; private set; }
        [Networked] public NetworkBool ExitAllowed { get; private set; }

        private readonly HashSet<PlayerRef> received = new HashSet<PlayerRef>();
        private readonly HashSet<PlayerRef> confirmed = new HashSet<PlayerRef>();
        private int firstSeen = -1;
        public bool ObservedProgress { get; private set; }

        // Scene objects can be registered separately from dynamically acquired objects.
        public bool SpawnObserved { get; private set; }

        // Fusion disables registered scene objects on clients until their first snapshot.
        public static SessionCounter FindInScene() =>
            FindAnyObjectByType<SessionCounter>(UnityEngine.FindObjectsInactive.Include);

        public override void Spawned()
        {
            SpawnObserved = true;
            UnityEngine.Debug.Log($"ZONE NET001 counterSpawned={Runner.GameMode}");
        }

        public override void FixedUpdateNetwork()
        {
            if (!HasStateAuthority) return;
            if (Runner.GameMode == GameMode.Single)
            {
                Steps++;
                return;
            }
            if (Runner.CommittedPlayers.Count() != 2) return;
            Steps++;
            if (!Complete && Steps >= 90 && Runner.CommittedPlayers.All(confirmed.Contains))
                Complete = true;
        }

        public override void Render()
        {
            if (HasStateAuthority || ObservedProgress || Steps < 1) return;
            if (firstSeen < 0) firstSeen = Steps;
            if (Steps - firstSeen < 30) return;
            ObservedProgress = true;
            RPC_Confirm(Steps);
        }

        [Rpc(RpcSources.Proxies, RpcTargets.StateAuthority)]
        private void RPC_Confirm(int observed, RpcInfo info = default)
        {
            if (observed < 31 || observed > Steps || !Runner.CommittedPlayers.Contains(info.Source)) return;
            confirmed.Add(info.Source);
        }

        // A disconnect is not proof that the client saw the server's completion flag.
        [Rpc(RpcSources.Proxies, RpcTargets.StateAuthority)]
        public void RPC_ReceivedComplete(RpcInfo info = default)
        {
            if (!Complete || !Runner.CommittedPlayers.Contains(info.Source)) return;
            received.Add(info.Source);
            ExitAllowed = Runner.CommittedPlayers.Count() == 2 && Runner.CommittedPlayers.All(received.Contains);
        }
    }
}
#endif
