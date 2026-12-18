using Unity.Collections;
using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEngine;

namespace JetpackRookies
{
    /// Puts a Soldier online (Netcode for GameObjects).
    /// Owner (the player's own device, or the host for bots) simulates movement and aiming and publishes
    /// compact presentation state; everyone else shows a smooth "remote" copy.
    /// The host decides health, deaths, kills and team (one writer per value). Shots ask the host to apply damage.
    [RequireComponent(typeof(Soldier))]
    public class NetSoldier : NetworkBehaviour
    {
        // written by the owner
        readonly NetworkVariable<FixedString32Bytes> nName = new NetworkVariable<FixedString32Bytes>(default, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        readonly NetworkVariable<Vector2> nAim = new NetworkVariable<Vector2>(default, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        readonly NetworkVariable<byte> nFlags = new NetworkVariable<byte>(0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        readonly NetworkVariable<byte> nWeapon = new NetworkVariable<byte>(0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        readonly NetworkVariable<int> nLook = new NetworkVariable<int>(-1, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        // written by the host
        readonly NetworkVariable<float> nHp = new NetworkVariable<float>(100, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        readonly NetworkVariable<bool> nDead = new NetworkVariable<bool>(false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        readonly NetworkVariable<short> nKills = new NetworkVariable<short>(0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        readonly NetworkVariable<short> nDeaths = new NetworkVariable<short>(0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        readonly NetworkVariable<byte> nTeam = new NetworkVariable<byte>(0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        readonly NetworkVariable<byte> nPaint = new NetworkVariable<byte>(255, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        Soldier s; NetworkTransform nt; bool fellSent;

        void Awake() { s = GetComponent<Soldier>(); nt = GetComponent<NetworkTransform>(); }

        public override void OnNetworkSpawn()
        {
            bool playerPrefab = GetComponent<PlayerBrain>() != null;
            s.Remote = !IsOwner;
            if (!IsOwner)
            {
                s.brain = null; s.isPlayer = false;
                var pb = GetComponent<PlayerBrain>(); if (pb) pb.enabled = false;
                var bb = GetComponent<BotBrain>(); if (bb) bb.enabled = false;
            }
            else if (!playerPrefab) { var bb = GetComponent<BotBrain>(); if (bb) bb.skill = Profile.BotSkill; }

            // hooks the Soldier calls while online
            s.OnTeleport = (p, r) => { if (nt && nt.IsSpawned && nt.CanCommitToTransform) nt.Teleport(p, r, transform.localScale); };
            s.NetHit = RequestHit;
            s.NetShot = (a, b) => ShotFxRpc(a, b, (byte)s.Weapon.id);
            s.NetGrenade = (p, v) => GrenadeRpc(p, v);
            s.NetFell = () => { if (!fellSent) { fellSent = true; FellRpc(); } };
            if (IsServer) s.NetRespawn = ServerRespawn;

            var look = GetComponent<PlayerLook>();
            if (IsOwner && playerPrefab)
            {
                nName.Value = new FixedString32Bytes(Profile.Name);
                nLook.Value = PackLook();
                GameManager.I?.SetLocalPlayer(s);
            }
            else if (look) look.remote = true;
            if (IsOwner && !playerPrefab) nName.Value = new FixedString32Bytes(s.displayName);

            nName.OnValueChanged += (_, v) => s.displayName = v.ToString();
            if (nName.Value.Length > 0) s.displayName = nName.Value.ToString();
            nLook.OnValueChanged += (_, v) => { if (!IsOwner) ApplyLook(v); };
            if (!IsOwner) ApplyLook(nLook.Value);
            nTeam.OnValueChanged += (_, v) => s.team = v;
            s.team = nTeam.Value;
            nPaint.OnValueChanged += (_, v) => ApplyPaint(v);
            if (IsServer && !playerPrefab) nPaint.Value = (byte)(s.team > 0 ? 100 + s.team : Random.Range(0, BotRig.PAINT.Length));
            ApplyPaint(nPaint.Value);
            nDead.OnValueChanged += (_, v) => { if (!IsServer) s.ApplyDead(v); };
            nWeapon.OnValueChanged += (_, v) => { if (!IsOwner) s.SetRemoteWeapon((WeaponId)v); };

            GameManager.I?.RegisterSoldier(s);
            if (IsServer) GameManager.I?.ServerSoldierJoined(s);
        }

        public override void OnNetworkDespawn() { GameManager.I?.UnregisterSoldier(s); }

        int PackLook()
        {
            int Idx(string kind) { var it = Profile.Equipped(kind); return System.Array.IndexOf(Profile.Items, it) & 31; }
            return (Profile.Character == "bot" ? 1 : 0) | Idx("paint") << 1 | Idx("blaster") << 6 | Idx("flame") << 11;
        }
        void ApplyLook(int v)
        {
            if (v < 0) return; var look = GetComponent<PlayerLook>(); if (!look) return;
            Item I(int i) => i >= 0 && i < Profile.Items.Length ? Profile.Items[i] : null;
            look.Apply((v & 1) == 1, I(v >> 1 & 31), I(v >> 6 & 31), I(v >> 11 & 31));
        }
        void ApplyPaint(byte v)
        {
            if (v == 255) return; var rig = GetComponentInChildren<BotRig>(true); if (!rig || GetComponent<PlayerBrain>()) return;
            var c = v >= 100 ? (v - 100 == 1 ? GameManager.BlueColor : GameManager.RedColor) : BotRig.PAINT[v % BotRig.PAINT.Length];
            rig.SetLook(c, Color.white, new Color(1f, .6f, .15f), false);
        }

        /// Host decides teams (balanced on join).
        public void ServerSetTeam(int team) { if (IsServer) { nTeam.Value = (byte)team; s.team = team; if (GetComponent<BotBrain>()) nPaint.Value = (byte)(team > 0 ? 100 + team : nPaint.Value); } }
        public void ServerResetScore() { if (IsServer) { s.Kills = 0; s.Deaths = 0; } }

        void Update()
        {
            if (!IsSpawned) return;
            if (IsOwner)
            {
                var aim = new Vector2(s.Yaw, s.Pitch);
                if ((aim - nAim.Value).sqrMagnitude > .25f) nAim.Value = aim;
                byte f = (byte)((s.Grounded ? 1 : 0) | (s.Jetting ? 2 : 0) | (s.Aiming ? 4 : 0) | (s.Reloading ? 8 : 0));
                if (f != nFlags.Value) nFlags.Value = f;
                if (s.Weapon != null && (byte)s.Weapon.id != nWeapon.Value) nWeapon.Value = (byte)s.Weapon.id;
            }
            else
            {
                byte f = nFlags.Value;
                s.SetRemoteState(nAim.Value.x, nAim.Value.y, (f & 1) != 0, (f & 2) != 0, (f & 4) != 0, (f & 8) != 0);
            }
            if (IsServer)
            {
                if (Mathf.Abs(nHp.Value - s.Hp) > .01f) nHp.Value = s.Hp;
                if (nDead.Value != s.Dead) nDead.Value = s.Dead;
                if (nKills.Value != s.Kills) nKills.Value = (short)s.Kills;
                if (nDeaths.Value != s.Deaths) nDeaths.Value = (short)s.Deaths;
            }
            else s.ApplyServerStats(nHp.Value, nKills.Value, nDeaths.Value);
        }

        // ---------- shots, hits, grenades ----------
        bool RequestHit(Soldier target, float dmg, bool head, Vector3 push)
        {
            if (IsServer) return false;   // the host applies damage directly
            HitRpc(Net.Id(target), Mathf.Min(dmg, 200f), head, push, (byte)s.Weapon.id);
            return true;
        }

        [Rpc(SendTo.Server)]
        void HitRpc(ulong targetId, float dmg, bool head, Vector3 push, byte weapon, RpcParams rpcParams = default)
        {
            if (rpcParams.Receive.SenderClientId != OwnerClientId || s.Dead) return;   // only the shooter's own device may report its hits
            var t = Net.Find(targetId); if (!t || t == s || t.Dead) return;
            if (Vector3.Distance(t.transform.position, transform.position) > WeaponDef.Get((WeaponId)weapon).range + 10) return;
            t.TakeDamage(Mathf.Clamp(dmg, 0, 200), s, WeaponDef.Get((WeaponId)weapon).name, head, push);
        }

        [Rpc(SendTo.NotMe)]
        void ShotFxRpc(Vector3 from, Vector3 to, byte weapon) { if (s) s.RemoteShot(from, to, (WeaponId)weapon); }

        [Rpc(SendTo.NotMe)]
        void GrenadeRpc(Vector3 pos, Vector3 vel) { if (s) s.SpawnGrenade(pos, vel); }

        [Rpc(SendTo.Server)]
        void FellRpc(RpcParams rpcParams = default)
        {
            if (rpcParams.Receive.SenderClientId != OwnerClientId) return;
            s.ServerFell();
        }

        // ---------- respawn (host decides where) ----------
        void ServerRespawn(Vector3 pos, float yaw)
        {
            s.ServerRevive(); nDead.Value = false; nHp.Value = s.maxHp;
            RespawnRpc(pos, yaw);
        }

        [Rpc(SendTo.Owner)]
        void RespawnRpc(Vector3 pos, float yaw)
        {
            fellSent = false;
            s.Respawn(pos, yaw);
            GetComponent<PlayerBrain>()?.SetYaw(yaw);
        }
    }
}
