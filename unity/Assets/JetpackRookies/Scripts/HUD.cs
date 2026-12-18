using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace JetpackRookies
{
    /// Mobile-first HUD drawn in code (no prefabs or fonts to set up): health pill, fuel bar, ammo, timer / wave,
    /// scoreboard, crosshair, kill feed, KO banner, damage numbers, end screen,
    /// and round touch buttons (FIRE, JET, NADE, RELOAD) that feed PlayerBrain.
    public class HUD : MonoBehaviour
    {
        public static HUD I { get; private set; }
        public Soldier player;

        class Btn { public string label; public Vector2 c; public float r; public Color col; }
        static readonly List<Btn> buttons = new List<Btn>();
        static Btn fireBtn, jetBtn, nadeBtn, reloadBtn;
        static bool touchUI;

        struct Num { public Vector3 p; public string t; public float age; public bool head; }
        readonly List<Num> nums = new List<Num>();
        readonly List<(string, float)> feed = new List<(string, float)>();
        string banner; float bannerT; string endText;
        GUIStyle big, mid, small, center;
        Texture2D white, circle;

        void Awake() { I = this; }

        void Start()
        {
            touchUI = Application.isMobilePlatform || Touchscreen.current != null;
            white = Texture2D.whiteTexture;
            circle = new Texture2D(64, 64); var px = new Color[64 * 64];
            for (int y = 0; y < 64; y++) for (int x = 0; x < 64; x++) { float d = Vector2.Distance(new Vector2(x, y), new Vector2(31.5f, 31.5f)); px[y * 64 + x] = new Color(1, 1, 1, Mathf.Clamp01(32 - d)); }
            circle.SetPixels(px); circle.Apply();
            Layout();
        }

        void Layout()
        {
            buttons.Clear(); if (!touchUI) return;
            float u = Mathf.Min(Screen.width, Screen.height) / 10f;  // button size scales with the screen
            Btn B(string l, float x, float y, float r, Color c) { var b = new Btn { label = l, c = new Vector2(Screen.width - x * u, y * u), r = r * u, col = c }; buttons.Add(b); return b; }
            // screen coordinates: origin bottom-left (same as Input System touch positions)
            fireBtn = B("FIRE", 1.9f, 2.0f, 1.25f, new Color(1f, .35f, .25f));
            jetBtn = B("JET", 4.3f, 1.3f, .9f, new Color(.2f, .8f, 1f));
            nadeBtn = B("NADE", 1.4f, 4.6f, .7f, new Color(.55f, .8f, .25f));
            reloadBtn = B("R", 3.7f, 3.6f, .6f, new Color(1f, .8f, .2f));
        }

        public static bool OverButton(Vector2 p) { foreach (var b in buttons) if (Vector2.Distance(p, b.c) < b.r * 1.15f) return true; return false; }
        public static bool IsFireButton(Vector2 p) => fireBtn != null && Vector2.Distance(p, fireBtn.c) < fireBtn.r * 1.15f;

        void Update()
        {
            if (touchUI && Screen.width > 0 && (buttons.Count == 0 || Mathf.Abs(fireBtn.c.x - (Screen.width - 1.9f * Mathf.Min(Screen.width, Screen.height) / 10f)) > 2)) Layout();
            bool fire = false, jet = false; var ts = Touchscreen.current;
            if (ts != null)
                foreach (var t in ts.touches)
                {
                    if (!t.press.isPressed) continue; var p = t.position.ReadValue();
                    if (fireBtn != null && Vector2.Distance(p, fireBtn.c) < fireBtn.r * 1.15f) fire = true;
                    if (jetBtn != null && Vector2.Distance(p, jetBtn.c) < jetBtn.r * 1.15f) jet = true;
                    if (t.press.wasPressedThisFrame)
                    {
                        if (nadeBtn != null && Vector2.Distance(p, nadeBtn.c) < nadeBtn.r * 1.15f) PlayerBrain.TouchNade = true;
                        if (endText != null) GameManager.I.Restart();
                    }
                }
            PlayerBrain.TouchFire = fire; PlayerBrain.TouchJet = jet;
            if (Keyboard.current != null && endText != null && Keyboard.current.enterKey.wasPressedThisFrame) GameManager.I.Restart();
            if (Keyboard.current != null && Keyboard.current.mKey.wasPressedThisFrame) GameManager.I.SwitchMode();
            bannerT -= Time.deltaTime;
            for (int i = nums.Count - 1; i >= 0; i--) { var n = nums[i]; n.age += Time.deltaTime; n.p += Vector3.up * Time.deltaTime * 1.5f; nums[i] = n; if (n.age > .9f) nums.RemoveAt(i); }
            feed.RemoveAll(f => Time.time - f.Item2 > 5);
        }

        // reload button uses a tap too
        void LateUpdate()
        {
            var ts = Touchscreen.current; if (ts == null || reloadBtn == null || !player) return;
            foreach (var t in ts.touches) if (t.press.wasPressedThisFrame && Vector2.Distance(t.position.ReadValue(), reloadBtn.c) < reloadBtn.r * 1.15f) ReloadTap = true;
        }
        public static bool ReloadTap;

        public void DamageNumber(Vector3 at, float dmg, bool head) => nums.Add(new Num { p = at, t = Mathf.RoundToInt(dmg).ToString(), head = head });
        public void KillFeed(string killer, string victim, string weapon, bool head)
        { feed.Add(((killer == "" ? victim + " fell" : $"{killer}  [{weapon}{(head ? " HS" : "")}]  {victim}"), Time.time)); if (feed.Count > 5) feed.RemoveAt(0); }
        public void Banner(string t) { banner = t; bannerT = 1.6f; }
        public void ShowEnd(string t) { endText = t; }

        void Styles()
        {
            if (big != null) return;
            float s = Screen.height / 720f;
            GUIStyle S(int size, TextAnchor a) => new GUIStyle(GUI.skin.label) { fontSize = Mathf.RoundToInt(size * s), fontStyle = FontStyle.Bold, alignment = a, normal = { textColor = Color.white } };
            big = S(54, TextAnchor.MiddleCenter); mid = S(26, TextAnchor.MiddleLeft); small = S(18, TextAnchor.UpperRight); center = S(26, TextAnchor.MiddleCenter);
        }

        void Box(Rect r, Color c) { var o = GUI.color; GUI.color = c; GUI.DrawTexture(r, white); GUI.color = o; }
        void Outlined(Rect r, string t, GUIStyle st, Color c)
        {
            var o = st.normal.textColor; st.normal.textColor = new Color(0, 0, 0, .75f);
            float d = Mathf.Max(1, st.fontSize / 14f);
            foreach (var v in new[] { new Vector2(d, d), new Vector2(-d, d), new Vector2(d, -d), new Vector2(-d, -d) }) GUI.Label(new Rect(r.x + v.x, r.y + v.y, r.width, r.height), t, st);
            st.normal.textColor = c; GUI.Label(r, t, st); st.normal.textColor = o;
        }

        void OnGUI()
        {
            Styles(); var gm = GameManager.I; if (!gm || !player) return;
            float W = Screen.width, H = Screen.height, s = H / 720f;

            // health pill + fuel bar (top-left)
            Box(new Rect(20 * s, 20 * s, 260 * s, 44 * s), new Color(0, 0, 0, .45f));
            float hp = Mathf.Clamp01(player.Hp / player.maxHp);
            Box(new Rect(26 * s, 26 * s, 248 * s * hp, 32 * s), Color.Lerp(new Color(1, .25f, .2f), new Color(.35f, .95f, .35f), hp));
            Outlined(new Rect(34 * s, 20 * s, 240 * s, 44 * s), "♥ " + Mathf.CeilToInt(player.Hp), mid, Color.white);
            Box(new Rect(20 * s, 70 * s, 260 * s, 12 * s), new Color(0, 0, 0, .45f));
            Box(new Rect(22 * s, 72 * s, 256 * s * player.Fuel01, 8 * s), new Color(.25f, .85f, 1f));

            // ammo
            string ammo = player.Reloading ? "RELOADING" : $"{player.Mag}/{player.Weapon.magSize}  {player.Weapon.name}   ● x{player.Grenades}";
            Outlined(new Rect(20 * s, 88 * s, 500 * s, 36 * s), ammo, mid, new Color(1, .9f, .5f));

            // timer / wave + lives (top-center)
            string top = gm.mode == GameMode.Survival ? $"WAVE {gm.Wave}   LIVES {gm.Lives}" : $"{(int)(gm.TimeLeft / 60)}:{(int)(gm.TimeLeft % 60):00}";
            Box(new Rect(W / 2 - 130 * s, 14 * s, 260 * s, 44 * s), new Color(0, 0, 0, .45f));
            Outlined(new Rect(W / 2 - 130 * s, 14 * s, 260 * s, 44 * s), top, center, Color.white);
            Outlined(new Rect(W / 2 - 200 * s, 58 * s, 400 * s, 30 * s), $"LVL {gm.Level}   {gm.Coins} coins", center, new Color(1, .85f, .3f));

            // scoreboard (top-right, FFA)
            if (gm.mode == GameMode.FreeForAll)
            {
                var list = new List<Soldier>(gm.Soldiers); list.Sort((a, b) => b.Kills.CompareTo(a.Kills));
                for (int i = 0; i < Mathf.Min(5, list.Count); i++)
                    Outlined(new Rect(W - 330 * s, (20 + i * 24) * s, 310 * s, 24 * s), $"{list[i].displayName}  {list[i].Kills}", small, list[i] == player ? new Color(1, .85f, .2f) : Color.white);
            }
            // kill feed
            for (int i = 0; i < feed.Count; i++) Outlined(new Rect(W - 520 * s, (150 + i * 24) * s, 500 * s, 24 * s), feed[i].Item1, small, new Color(1, 1, 1, .9f));

            // crosshair
            float c = 10 * s; var col = new Color(1, 1, 1, .9f);
            Box(new Rect(W / 2 - 1.5f * s, H / 2 - c - 6 * s, 3 * s, c), col); Box(new Rect(W / 2 - 1.5f * s, H / 2 + 6 * s, 3 * s, c), col);
            Box(new Rect(W / 2 - c - 6 * s, H / 2 - 1.5f * s, c, 3 * s), col); Box(new Rect(W / 2 + 6 * s, H / 2 - 1.5f * s, c, 3 * s), col);
            if (player.HurtFlash > 0) Box(new Rect(0, 0, W, H), new Color(1, 0, 0, player.HurtFlash * .6f));

            // damage numbers
            var cam = Camera.main;
            if (cam) foreach (var n in nums)
                {
                    var sp = cam.WorldToScreenPoint(n.p); if (sp.z < 0) continue;
                    Outlined(new Rect(sp.x - 60 * s, H - sp.y - 20 * s, 120 * s, 40 * s), n.t, center, n.head ? new Color(1, .3f, .2f) : new Color(1, .95f, .4f));
                }

            if (bannerT > 0) Outlined(new Rect(0, H * .25f, W, 80 * s), banner, big, new Color(1, .85f, .2f));

            // touch buttons (GUI y runs top-down, touch y bottom-up)
            foreach (var b in buttons)
            {
                var r = new Rect(b.c.x - b.r, H - b.c.y - b.r, b.r * 2, b.r * 2);
                var o = GUI.color; GUI.color = new Color(b.col.r, b.col.g, b.col.b, .55f); GUI.DrawTexture(r, circle); GUI.color = o;
                Outlined(r, b.label, center, Color.white);
            }
            if (buttons.Count > 0) Outlined(new Rect(30 * s, H - 60 * s, 400 * s, 40 * s), "◀ drag left side to move", mid, new Color(1, 1, 1, .35f));

            if (dead && endText == null) Outlined(new Rect(0, H * .55f, W, 50 * s), "Respawning...", center, Color.white);
            if (endText != null)
            {
                Box(new Rect(0, 0, W, H), new Color(0, 0, 0, .6f));
                Outlined(new Rect(0, H * .2f, W, H * .5f), endText, big, Color.white);
                Outlined(new Rect(0, H * .75f, W, 50 * s), touchUI ? "Tap to play again" : "Enter = play again    M = switch mode", center, new Color(1, .85f, .3f));
            }
            else if (!touchUI && Cursor.lockState != CursorLockMode.Locked)
                Outlined(new Rect(0, H * .62f, W, 50 * s), "Click to play  -  WASD move, Space jetpack, Mouse aim/fire, G grenade, R reload, M mode", center, Color.white);
        }
        bool dead => player && player.Dead;
    }
}
