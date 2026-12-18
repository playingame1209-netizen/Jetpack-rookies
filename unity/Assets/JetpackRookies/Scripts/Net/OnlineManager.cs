using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using Unity.Services.Authentication;
using Unity.Services.Core;
using Unity.Services.Multiplayer;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace JetpackRookies
{
    /// Online play over Unity Multiplayer Services (sessions + Relay, so it works across home networks and mobile data):
    ///   Quick Match  - joins an open game of the same mode, or starts one (bots fill the empty spots)
    ///   Private room - hosts a game with a 6-character code to share
    ///   Join code    - joins a friend's private room
    /// The session's default network handler starts Netcode for GameObjects as host or client.
    public class OnlineManager : MonoBehaviour
    {
        public static OnlineManager I { get; private set; }
        public const int MaxPlayers = 8;
        public string Status { get; private set; } = "";
        public bool Busy { get; private set; }
        public ISession Session { get; private set; }
        public bool InSession => Session != null;
        public string Code => Session?.Code;
        public bool IsPrivate => Session != null && Session.IsPrivate;
        public int PlayerCount => Session?.PlayerCount ?? 0;

        public static OnlineManager Get()
        {
            if (I) return I;
            var go = new GameObject("Online"); DontDestroyOnLoad(go);
            I = go.AddComponent<OnlineManager>(); return I;
        }

        async Task<bool> Ready()
        {
            try
            {
                if (UnityServices.State != ServicesInitializationState.Initialized)
                {
                    // one sign-in profile per game copy, so test copies on one PC are different players
                    var opts = new InitializationOptions();
                    opts.SetProfile("jr" + ((uint)Application.dataPath.GetHashCode()).ToString("x"));
                    await UnityServices.InitializeAsync(opts);
                }
                if (!AuthenticationService.Instance.IsSignedIn) await AuthenticationService.Instance.SignInAnonymouslyAsync();
                EnsureNetworkManager();
                return true;
            }
            catch (Exception e) { Fail("Can't reach the online service. Check your internet.", e); return false; }
        }

        /// One NetworkManager for the whole app, created in code with our three network prefabs (from Resources/Net).
        static void EnsureNetworkManager()
        {
            if (NetworkManager.Singleton) return;
            var go = new GameObject("NetworkManager"); go.SetActive(false); DontDestroyOnLoad(go);
            var transport = go.AddComponent<UnityTransport>();
            var nm = go.AddComponent<NetworkManager>();
            nm.NetworkConfig = new NetworkConfig { NetworkTransport = transport, EnableSceneManagement = true, TickRate = 30, ConnectionApproval = false };
            var player = Resources.Load<GameObject>("Net/NetPlayer");
            nm.NetworkConfig.PlayerPrefab = player;
            go.SetActive(true);
            foreach (var n in new[] { "Net/NetPlayer", "Net/NetBot", "Net/NetMatch" })
            {
                var p = Resources.Load<GameObject>(n);
                if (p) nm.AddNetworkPrefab(p); else Debug.LogError("Jetpack Rookies: missing network prefab Resources/" + n + " - run Jetpack Rookies > Build ALL Arenas.");
            }
            nm.OnClientDisconnectCallback += id =>
            {
                if (I && !nm.IsServer && id == nm.LocalClientId) { I.Status = "Disconnected from the match."; I.Leave(); }
            };
        }

        static SessionOptions Options(bool isPrivate)
        {
            var gm = GameManager.I; var mode = gm && gm.mode == GameMode.TeamBattle ? "team" : "ffa";
            return new SessionOptions
            {
                MaxPlayers = MaxPlayers, IsPrivate = isPrivate, Name = Profile.Name + "'s game",
                SessionProperties = new Dictionary<string, SessionProperty>
                {
                    { "mode", new SessionProperty(mode, VisibilityPropertyOptions.Public, PropertyIndex.String1) },
                    { "arena", new SessionProperty(SceneManager.GetActiveScene().name, VisibilityPropertyOptions.Public) }
                }
            }.WithRelayNetwork();
        }

        public async void QuickMatch()
        {
            if (Busy || InSession) return; Busy = true; Status = "Finding a match...";
            if (!await Ready()) return;
            try
            {
                var gm = GameManager.I; var mode = gm && gm.mode == GameMode.TeamBattle ? "team" : "ffa";
                var quick = new QuickJoinOptions
                {
                    CreateSession = true,
                    Filters = new List<FilterOption>
                    {
                        new FilterOption(FilterField.AvailableSlots, "1", FilterOperation.GreaterOrEqual),
                        new FilterOption(FilterField.StringIndex1, mode, FilterOperation.Equal)
                    }
                };
                Session = await MultiplayerService.Instance.MatchmakeSessionAsync(quick, Options(false));
                Started(Session.IsHost ? "Match started - players can drop in" : "Joined a match!");
            }
            catch (Exception e) { Fail("Couldn't find or start a match.", e); }
        }

        public async void HostPrivate()
        {
            if (Busy || InSession) return; Busy = true; Status = "Creating a private room...";
            if (!await Ready()) return;
            try
            {
                Session = await MultiplayerService.Instance.CreateSessionAsync(Options(true));
                Started("Room code: " + Session.Code);
            }
            catch (Exception e) { Fail("Couldn't create a room.", e); }
        }

        public async void JoinCode(string code)
        {
            code = (code ?? "").Trim().ToUpperInvariant();
            if (Busy || InSession) return;
            if (code.Length < 4) { Status = "Type the room code first."; return; }
            Busy = true; Status = "Joining room " + code + "...";
            if (!await Ready()) return;
            try
            {
                Session = await MultiplayerService.Instance.JoinSessionByCodeAsync(code);
                Started("Joined room " + code);
            }
            catch (Exception e) { Fail("No room found with that code.", e); }
        }

        void Started(string msg)
        {
            Busy = false; Status = msg;
            Session.RemovedFromSession += () => { Status = "You left the match."; Leave(); };
            Session.Deleted += () => { Status = "The host closed the match."; Leave(); };
            // The host keeps its current arena; clients are moved to the host's arena by Netcode's scene sync.
            if (Session.IsHost) GameManager.I?.GoOnline();
        }

        void Fail(string msg, Exception e)
        {
            Busy = false; Status = msg; Session = null;
            Debug.LogWarning("Jetpack Rookies online: " + msg + "\n" + e);
        }

        bool leaving;
        /// Leave the session, stop networking and reload this arena offline (back to the lobby).
        public async void Leave()
        {
            if (leaving) return; leaving = true;
            var s = Session; Session = null;
            try { if (s != null) await s.LeaveAsync(); } catch (Exception e) { Debug.LogWarning(e); }
            if (NetworkManager.Singleton && NetworkManager.Singleton.IsListening) NetworkManager.Singleton.Shutdown();
            leaving = false; Busy = false;
            GameManager.SkipLobby = false;
            SceneManager.LoadScene(SceneManager.GetActiveScene().name);
        }

        void OnApplicationQuit() { try { Session?.LeaveAsync(); } catch { } }
    }
}
