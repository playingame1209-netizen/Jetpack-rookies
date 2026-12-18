using Unity.Netcode;
using UnityEngine;

namespace JetpackRookies
{
    /// Online match state the host owns: mode, timer, team scores, game over. Spawned by the host when a match starts.
    /// Kill feed, rewards and the end screen are sent as events; each device rewards its own player.
    public class NetMatch : NetworkBehaviour
    {
        public static NetMatch I { get; private set; }
        readonly NetworkVariable<byte> nMode = new NetworkVariable<byte>(0);
        readonly NetworkVariable<float> nTime = new NetworkVariable<float>(300);
        readonly NetworkVariable<short> nBlue = new NetworkVariable<short>(0), nRed = new NetworkVariable<short>(0);
        readonly NetworkVariable<bool> nOver = new NetworkVariable<bool>(false);

        public override void OnNetworkSpawn() { I = this; }
        public override void OnNetworkDespawn() { if (I == this) I = null; }

        void Update()
        {
            if (!IsSpawned) return; var gm = GameManager.I; if (!gm) return;
            if (IsServer)
            {
                if (nMode.Value != (byte)gm.mode) nMode.Value = (byte)gm.mode;
                if (Mathf.Abs(nTime.Value - gm.TimeLeft) > .5f) nTime.Value = gm.TimeLeft;
                if (nBlue.Value != gm.BlueScore) nBlue.Value = (short)gm.BlueScore;
                if (nRed.Value != gm.RedScore) nRed.Value = (short)gm.RedScore;
                if (nOver.Value != gm.Over) nOver.Value = gm.Over;
            }
            else gm.ApplyNetMatch((GameMode)nMode.Value, nTime.Value, nBlue.Value, nRed.Value);
        }

        [Rpc(SendTo.Everyone)]
        public void KillRpc(ulong killerId, ulong victimId, FixedName weapon, bool head)
        {
            GameManager.I?.LocalKillEvent(Net.Find(killerId), Net.Find(victimId), weapon.Value, head);
        }

        [Rpc(SendTo.Everyone)]
        public void EndRpc(int winTeam, ulong topId) { GameManager.I?.LocalEnd(winTeam, Net.Find(topId)); }

        [Rpc(SendTo.Everyone)]
        public void RestartRpc() { GameManager.I?.LocalRestart(); }
    }

    /// Small fixed-size string for RPC parameters (weapon names).
    public struct FixedName : INetworkSerializable
    {
        public string Value;
        public FixedName(string v) { Value = v; }
        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter { serializer.SerializeValue(ref Value); }
        public static implicit operator FixedName(string v) => new FixedName(v);
    }
}
