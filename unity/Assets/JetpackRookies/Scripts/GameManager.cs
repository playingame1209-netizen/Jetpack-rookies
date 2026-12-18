using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace JetpackRookies
{
    public enum GameMode { FreeForAll, Survival, TeamBattle }

    /// Runs a match: spawns and respawns soldiers, keeps score, runs Survival waves,
    /// and saves coins / XP / level / best wave with PlayerPrefs (same economy as the web version).
    public class GameManager : MonoBehaviour
    {
        public static GameManager I { get; private set; }

        [Header("Setup (filled by Jetpack Rookies > Build Arena)")]
        public Soldier player;
        public GameObject botPrefab;          // a Soldier with BotBrain (+ RookieRig model)
        public Transform[] spawnPoints;
        public Vector3 arenaCenter; public float arenaRadius = 30f;
        public Transform lobbySpot;
        public Transform[] blueSpawns, redSpawns;   // team arenas
        public int teamKillLimit = 30;
        public int BlueScore { get; private set; }
        public int RedScore { get; private set; }
        public static readonly Color BlueColor = new Color(.3f, .6f, 1f), RedColor = new Color(1f, .35f, .3f);           // where the character stands in the lobby
        public static bool SkipLobby;         // set before reloading to go straight into a match
        public bool InLobby { get; private set; }

        [Header("Rules")]
        public GameMode mode = GameMode.FreeForAll;
        public int ffaBots = 7, killLimit = 20; public float matchSeconds = 300f, respawnDelay = 3f;
        public int survivalLives = 3;

        public readonly List<Soldier> Soldiers = new List<Soldier>();
        public float TimeLeft { get; private set; }
        public int Wave { get; private set; }
        public int Lives { get; private set; }
        public bool Over { get; private set; }
        public string OverText { get; private set; }
        public int Streak { get; private set; }

        // saved progression
        public int Coins { get => PlayerPrefs.GetInt("jr_coins", 0); private set => PlayerPrefs.SetInt("jr_coins", value); }
        public int Xp { get => PlayerPrefs.GetInt("jr_xp", 0); private set => PlayerPrefs.SetInt("jr_xp", value); }
        public int Level { get => PlayerPrefs.GetInt("jr_lvl", 1); private set => PlayerPrefs.SetInt("jr_lvl", value); }
        public static int XpNeed(int lvl) => 200 + 100 * lvl;
        int matchXp, matchCoins;

        void Awake() { I = this; }

        /// Coins picked up in the arena (saved straight away).
        public void AddCoins(int n) { Coins += n; matchCoins += n; PlayerPrefs.Save(); }

        void Start()
        {
            Profile.ApplyGraphics(); AudioListener.volume = Profile.Volume;
            ffaBots = Profile.Bots;
            Soldiers.Clear();
            if (player) { Soldiers.Add(player); player.displayName = Profile.Name; }
            if (!SkipLobby && GetComponent<Lobby>()) EnterLobby(); else BeginMatch();
            SkipLobby = false;
        }

        void EnterLobby()
        {
            InLobby = true; Cursor.lockState = CursorLockMode.None;
            if (!player) return;
            Vector3 p = lobbySpot ? lobbySpot.position : RandomPoint();
            var outward = p - arenaCenter; outward.y = 0; float yaw = outward.sqrMagnitude > .01f ? Mathf.Atan2(outward.x, outward.z) * Mathf.Rad2Deg : 0;
            player.Respawn(p + Vector3.up * .2f, yaw); player.GetComponent<PlayerBrain>()?.SetYaw(yaw);
        }

        /// Starts the match in the current arena (called by the lobby's PLAY button, or straight away after "Play again").
        public void BeginMatch()
        {
            InLobby = false;
            if (player) { player.team = mode == GameMode.FreeForAll ? 0 : 1; player.displayName = Profile.Name; Spawn(player); }
            Lives = survivalLives; TimeLeft = matchSeconds; BlueScore = RedScore = 0;
            if (mode == GameMode.FreeForAll) for (int i = 0; i < ffaBots; i++) Spawn(MakeBot(0, BotName(i)));
            else if (mode == GameMode.TeamBattle)
            {
                int allies = ffaBots / 2;   // you + allies vs the rest
                for (int i = 0; i < ffaBots; i++) Spawn(MakeBot(i < allies ? 1 : 2, BotName(i)));
            }
            else StartCoroutine(Waves());
        }

        static readonly string[] NAMES = { "Pixel", "Nova", "Bolt", "Mango", "Rex", "Kiwi", "Dash", "Tango", "Bean", "Zap", "Comet", "Fizz" };
        static string BotName(int i) => NAMES[i % NAMES.Length] + (i >= NAMES.Length ? (i / NAMES.Length + 1).ToString() : "");

        Soldier MakeBot(int team, string name)
        {
            var go = Instantiate(botPrefab); var s = go.GetComponent<Soldier>();
            s.team = team; s.displayName = name; go.name = "Bot " + name; Soldiers.Add(s);
            var bb = go.GetComponent<BotBrain>(); if (bb) bb.skill = Profile.BotSkill;
            if (mode == GameMode.TeamBattle) { var rig = go.GetComponentInChildren<BotRig>(true); if (rig) rig.tint = team == 1 ? BlueColor : RedColor; }
            return s;
        }

        public Vector3 RandomPoint()
        {
            var sp = spawnPoints != null && spawnPoints.Length > 0 ? spawnPoints[Random.Range(0, spawnPoints.Length)].position : arenaCenter;
            return sp + new Vector3(Random.Range(-3f, 3f), 0, Random.Range(-3f, 3f));
        }

        void Spawn(Soldier s)
        {
            // team arenas: spawn at your own base; otherwise the point farthest from living enemies
            Transform[] pool = spawnPoints;
            if (mode != GameMode.FreeForAll && s.team == 1 && blueSpawns != null && blueSpawns.Length > 0) pool = blueSpawns;
            if (mode == GameMode.TeamBattle && s.team == 2 && redSpawns != null && redSpawns.Length > 0) pool = redSpawns;
            Vector3 best = RandomPoint(); float bestD = -1;
            if (pool != null)
                foreach (var p in pool)
                {
                    float d = 999;
                    foreach (var o in Soldiers) if (o != s && !o.Dead && o.gameObject.activeSelf && s.IsEnemy(o)) d = Mathf.Min(d, Vector3.Distance(o.transform.position, p.position));
                    foreach (var o in Soldiers) if (o != s && !o.Dead && o.gameObject.activeSelf && Vector3.Distance(o.transform.position, p.position) < 1.2f) d -= 50;   // don't stack on a teammate
                    d += Random.Range(0, 6f);
                    if (d > bestD) { bestD = d; best = p.position; }
                }
            var look = arenaCenter - best; look.y = 0;
            float yaw = Mathf.Atan2(look.x, look.z) * Mathf.Rad2Deg;
            s.Respawn(best + Vector3.up * .2f, yaw);
            if (s == player) player.GetComponent<PlayerBrain>()?.SetYaw(yaw);
        }

        IEnumerator RespawnLater(Soldier s, float t) { yield return new WaitForSeconds(t); if (!Over && s) Spawn(s); }

        public void OnPlayerHit(Soldier victim, float dmg, bool head) => HUD.I?.DamageNumber(victim.HeadPos, dmg, head);

        public void OnKill(Soldier killer, Soldier victim, string weapon, bool head)
        {
            if (Over) return;
            HUD.I?.KillFeed(killer ? killer.displayName : "", victim.displayName, weapon, head);
            if (killer == player)
            {
                Streak++; Reward(head ? 15 : 10, head ? 12 : 8);
                HUD.I?.Banner(Streak >= 5 ? "UNSTOPPABLE!" : Streak == 3 ? "TRIPLE KO!" : Streak == 2 ? "DOUBLE KO!" : head ? "HEADSHOT KO!" : "KNOCKOUT!");
            }
            if (victim == player)
            {
                Streak = 0;
                if (mode == GameMode.Survival && --Lives <= 0) { End(false); return; }
                StartCoroutine(RespawnLater(victim, respawnDelay));
            }
            else if (mode != GameMode.Survival) StartCoroutine(RespawnLater(victim, respawnDelay));
            else { Soldiers.Remove(victim); Destroy(victim.gameObject, .1f); }

            if (mode == GameMode.TeamBattle)
            {
                if (victim.team == 1) RedScore++; else if (victim.team == 2) BlueScore++;
                if (BlueScore >= teamKillLimit || RedScore >= teamKillLimit) End(BlueScore > RedScore);
            }
            if (mode == GameMode.FreeForAll && killer && killer.Kills >= killLimit) End(killer == player);
        }

        IEnumerator Waves()
        {
            yield return new WaitForSeconds(2f);
            while (!Over)
            {
                Wave++;
                HUD.I?.Banner("WAVE " + Wave);
                int n = Mathf.Min(3 + Wave * 2, 14);
                for (int i = 0; i < n; i++)
                {
                    var b = MakeBot(2, BotName(i + Wave * 3));
                    b.maxHp = 70 + Wave * 6; b.runSpeed = 6.5f + Mathf.Min(2, Wave * .15f);
                    Spawn(b); yield return new WaitForSeconds(.35f);
                }
                while (!Over && Soldiers.Exists(s => s.team == 2)) yield return new WaitForSeconds(.5f);
                if (Over) yield break;
                Reward(25 + Wave * 10, 20 + Wave * 5);
                if (player && !player.Dead) { player.Grenades = Mathf.Min(4, player.Grenades + 1); }
                HUD.I?.Banner("WAVE " + Wave + " CLEAR!");
                yield return new WaitForSeconds(3f);
            }
        }

        void Update()
        {
            if (Over || InLobby) return;
            if (mode != GameMode.Survival)
            {
                TimeLeft -= Time.deltaTime;
                if (TimeLeft <= 0)
                {
                    if (mode == GameMode.TeamBattle) End(BlueScore > RedScore);
                    else { Soldier top = null; foreach (var s in Soldiers) if (!top || s.Kills > top.Kills) top = s; End(top == player); }
                }
            }
        }

        void Reward(int xp, int coins)
        {
            matchXp += xp; matchCoins += coins; Coins += coins;
            int x = Xp + xp, l = Level;
            while (x >= XpNeed(l)) { x -= XpNeed(l); l++; Profile.Gems += 5; HUD.I?.Banner("LEVEL " + l + "!  +5 GEMS"); }
            Xp = x; Level = l; PlayerPrefs.Save();
        }

        void End(bool won)
        {
            Over = true;
            if (mode == GameMode.Survival)
            {
                int best = PlayerPrefs.GetInt("jr_best_surv", 0);
                if (Wave > best) PlayerPrefs.SetInt("jr_best_surv", Wave);
                Reward(Wave * 20, Wave * 15);
                OverText = $"You survived to wave {Wave}\nBest: {Mathf.Max(best, Wave)}";
            }
            else if (mode == GameMode.TeamBattle)
            {
                bool draw = BlueScore == RedScore;
                if (won) Reward(120, 110); else Reward(35, 30);
                OverText = (draw ? "DRAW!" : won ? "BLUE TEAM WINS!" : "RED TEAM WINS") + $"\nBlue {BlueScore} - {RedScore} Red";
            }
            else { if (won) Reward(100, 100); else Reward(30, 25); OverText = won ? "VICTORY!" : "Match over"; }
            OverText += $"\n+{matchXp} XP   +{matchCoins} coins\nLevel {Level}";
            Cursor.lockState = CursorLockMode.None;
            PlayerPrefs.Save();
            HUD.I?.ShowEnd(OverText);
        }

        public void Restart() { SkipLobby = true; Reload(); }
        public void ToLobby() { SkipLobby = false; Reload(); }
        static void Reload() => UnityEngine.SceneManagement.SceneManager.LoadScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene().buildIndex);
        public void SetMode(GameMode m) { mode = m; PlayerPrefs.SetInt("jr_mode", (int)m); PlayerPrefs.Save(); }
        public void SwitchMode() { SetMode(mode == GameMode.FreeForAll ? GameMode.Survival : GameMode.FreeForAll); Restart(); }
        void OnEnable() { if (PlayerPrefs.HasKey("jr_mode")) mode = (GameMode)PlayerPrefs.GetInt("jr_mode"); }
    }
}
