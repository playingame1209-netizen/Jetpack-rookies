using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace JetpackRookies
{
    /// Mobile-first HUD drawn in code (no prefabs or fonts to set up): health pill, fuel bar, timer / wave,
    /// scoreboard, crosshair with hit marker, sniper scope, kill feed, KO banner, damage numbers,
    /// weapon slots along the bottom (tap or 1-4), round touch buttons (FIRE, JET, AIM, NADE, R),
    /// a floating joystick and the end-of-match screen.
    public class HUD : MonoBehaviour
    {
        public static HUD I { get; private set; }
        public Soldier player;

        class Btn { public string label; public Vector2 c; public float r; public Color col; }
        static readonly List<Btn> buttons = new List<Btn>();
        static readonly Rect[] slotRects = new Rect[4];      // screen space, origin bottom-left (like touches)
        static Btn fireBtn, jetBtn, nadeBtn, reloadBtn, aimBtn;
        static bool touchUI;

        struct Num { public Vector3 p; public string t; public float age; public bool head; }
        readonly List<Num> nums = new List<Num>();
        readonly List<(string, float)> feed = new List<(string, float)>();
        string banner; float bannerT; string endText; float hitT; bool hitHead;
        GUIStyle big, mid, small, center, tiny;
        Texture2D white, circle, ring, round;
        float layoutW, layoutH;

        void Awake() { I = this; }

        void Start()
        {
            touchUI = Application.isMobilePlatform || Touchscreen.current != null;
            white = Texture2D.whiteTexture;
            circle = MakeCircle(64, 0); ring = MakeCircle(64, 6); round = UiKit.Rounded();
            Layout();
        }

        static Texture2D MakeCircle(int n, float ringWidth)
        {
            var t = new Texture2D(n, n); var px = new Color[n * n]; float c = (n - 1) / 2f, R = n / 2f;
            for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
            {
                float d = Vector2.Distance(new Vector2(x, y), new Vector2(c, c));
                float a = Mathf.Clamp01(R - d); if (ringWidth > 0) a *= Mathf.Clamp01(d - (R - ringWidth));
                px[y * n + x] = new Color(1, 1, 1, a);
            }
            t.SetPixels(px); t.Apply(); return t;
        }

        void Layout()
        {
            buttons.Clear(); layoutW = Screen.width; layoutH = Screen.height;
            float u = Mathf.Min(Screen.width, Screen.height) / 10f;  // sizes scale with the screen
            // weapon slots: bottom centre (used on PC too, for show)
            float sw = 1.55f * u, sh = .95f * u, gap = .15f * u, x0 = Screen.width / 2f - (4 * sw + 3 * gap) / 2f;
            for (int k = 0; k < 4; k++) slotRects[k] = new Rect(x0 + k * (sw + gap), .25f * u, sw, sh);
            if (!touchUI) return;
            Btn B(string l, float x, float y, float r, Color c) { var b = new Btn { label = l, c = new Vector2(Screen.width - x * u, y * u), r = r * u, col = c }; buttons.Add(b); return b; }
            fireBtn = B("FIRE", 1.9f, 2.2f, 1.25f, new Color(1f, .35f, .25f));
            jetBtn = B("JET", 4.4f, 1.4f, .9f, new Color(.2f, .8f, 1f));
            aimBtn = B("AIM", 4.3f, 3.55f, .62f, new Color(.95f, .95f, 1f));
            nadeBtn = B("NADE", 1.35f, 4.75f, .62f, new Color(.55f, .8f, .25f));
            reloadBtn = B("R", 2.85f, 4.45f, .55f, new Color(1f, .8f, .2f));
        }

        static bool In(Btn b, Vector2 p) => b != null && Vector2.Distance(p, b.c) < b.r * 1.15f;
        public static bool OverButton(Vector2 p)
        {
            foreach (var b in buttons) if (In(b, p)) return true;
            foreach (var r in slotRects) if (touchUI && r.Contains(p)) return true;
            return false;
        }
        public static bool IsFireButton(Vector2 p) => In(fireBtn, p);
        public static bool ReloadTap;

        void Update()
        {
            if (!Mathf.Approximately(layoutW, Screen.width) || !Mathf.Approximately(layoutH, Screen.height)) Layout();
            var gm = GameManager.I;
            bool fire = false, jet = false, aimHeld = false; var ts = Touchscreen.current;
            if (ts != null && gm && !gm.InLobby && !gm.Over)
                foreach (var t in ts.touches)
                {
                    if (!t.press.isPressed) continue; var p = t.position.ReadValue();
                    if (In(fireBtn, p)) fire = true;
                    if (In(jetBtn, p)) jet = true;
                    if (In(aimBtn, p)) aimHeld = true;
                    if (t.press.wasPressedThisFrame)
                    {
                        if (In(nadeBtn, p)) PlayerBrain.TouchNade = true;
                        if (In(reloadBtn, p)) ReloadTap = true;
                        if (In(aimBtn, p)) PlayerBrain.AimToggled = !PlayerBrain.AimToggled;
                        for (int k = 0; k < 4; k++) if (slotRects[k].Contains(p)) PlayerBrain.SlotTap = k + 1;
                    }
                }
            PlayerBrain.TouchFire = fire; PlayerBrain.TouchJet = jet; PlayerBrain.AimHeld = aimHeld;
            if (player && player.Dead) PlayerBrain.AimToggled = false;
            if (Keyboard.current != null && gm)
            {
                if (endText != null && Keyboard.current.enterKey.wasPressedThisFrame) gm.Restart();
                if (Keyboard.current.mKey.wasPressedThisFrame && !gm.InLobby) gm.SwitchMode();
            }
            bannerT -= Time.deltaTime; hitT -= Time.deltaTime;
            for (int i = nums.Count - 1; i >= 0; i--) { var n = nums[i]; n.age += Time.deltaTime; n.p += Vector3.up * Time.deltaTime * 1.5f; nums[i] = n; if (n.age > .9f) nums.RemoveAt(i); }
            feed.RemoveAll(f => Time.time - f.Item2 > 5);
        }

        public void DamageNumber(Vector3 at, float dmg, bool head) => nums.Add(new Num { p = at, t = Mathf.RoundToInt(dmg).ToString(), head = head });
        public void HitMarker(bool head) { hitT = .18f; hitHead = head; Effects.Play("hit", Camera.main ? Camera.main.transform.position : Vector3.zero, .25f); }
        public void KillFeed(string killer, string victim, string weapon, bool head)
        { feed.Add(((killer == "" ? victim + " fell" : $"{killer}  [{weapon}{(head ? " HS" : "")}]  {victim}"), Time.time)); if (feed.Count > 5) feed.RemoveAt(0); }
        public void Banner(string t) { banner = t; bannerT = 1.6f; }
        public void ShowEnd(string t) { endText = t; }

        void Styles()
        {
            if (big != null) return;
            float s = Screen.height / 720f;
            GUIStyle S(int size, TextAnchor a) => new GUIStyle(GUI.skin.label) { fontSize = Mathf.RoundToInt(size * s), fontStyle = FontStyle.Bold, alignment = a, normal = { textColor = Color.white } };
            big = S(54, TextAnchor.MiddleCenter); mid = S(26, TextAnchor.MiddleLeft); small = S(18, TextAnchor.UpperRight); center = S(26, TextAnchor.MiddleCenter); tiny = S(15, TextAnchor.MiddleCenter);
        }

        void Box(Rect r, Color c) { var o = GUI.color; GUI.color = c; GUI.DrawTexture(r, white); GUI.color = o; }
        void Tex(Rect r, Texture2D t, Color c) { var o = GUI.color; GUI.color = c; GUI.DrawTexture(r, t); GUI.color = o; }
        void Outlined(Rect r, string t, GUIStyle st, Color c) => UiKit.Outlined(r, t, st, c);

        void OnGUI()
        {
            Styles(); var gm = GameManager.I; if (!gm || !player || gm.InLobby) return;
            float W = Screen.width, H = Screen.height, s = H / 720f;
            bool scoped = player.Aiming && player.Weapon.id == WeaponId.Sniper && !player.Dead;

            if (scoped)
            {
                // sniper scope: dark edges around a round lens
                float d = H * .86f; var lens = new Rect(W / 2 - d / 2, H / 2 - d / 2, d, d);
                Box(new Rect(0, 0, lens.x + 2, H), new Color(0, 0, 0, .85f)); Box(new Rect(lens.xMax - 2, 0, W - lens.xMax + 2, H), new Color(0, 0, 0, .85f));
                Tex(lens, ring, new Color(0, 0, 0, .9f));
                Box(new Rect(lens.x, H / 2 - 1, d, 2), new Color(0, 0, 0, .7f)); Box(new Rect(W / 2 - 1, lens.y, 2, d), new Color(0, 0, 0, .7f));
                Tex(new Rect(W / 2 - 4 * s, H / 2 - 4 * s, 8 * s, 8 * s), circle, new Color(1, .2f, .2f, .9f));
            }

            // health pill + fuel bar (top-left)
            UiKit.Panel(new Rect(16 * s, 16 * s, 268 * s, 50 * s), new Color(0, 0, 0, .45f), round);
            float hp = Mathf.Clamp01(player.Hp / player.maxHp);
            UiKit.Panel(new Rect(22 * s, 22 * s, Mathf.Max(20 * s, 256 * s * hp), 38 * s), Color.Lerp(new Color(1, .25f, .2f), new Color(.35f, .95f, .35f), hp), round);
            Outlined(new Rect(34 * s, 22 * s, 240 * s, 38 * s), "♥ " + Mathf.CeilToInt(player.Hp), mid, Color.white);
            UiKit.Panel(new Rect(16 * s, 72 * s, 268 * s, 16 * s), new Color(0, 0, 0, .45f), round);
            if (player.Fuel01 > .02f) UiKit.Panel(new Rect(19 * s, 75 * s, Mathf.Max(10 * s, 262 * s * player.Fuel01), 10 * s), new Color(.25f, .85f, 1f), round);
            Outlined(new Rect(20 * s, 90 * s, 300 * s, 30 * s), "● x" + player.Grenades + (player.Reloading ? "    RELOADING" : ""), mid, new Color(1, .9f, .5f));

            // timer / wave + lives (top-center)
            string top = gm.mode == GameMode.Survival ? $"WAVE {gm.Wave}   ♥ {gm.Lives}" : $"{(int)(gm.TimeLeft / 60)}:{(int)(gm.TimeLeft % 60):00}";
            UiKit.Panel(new Rect(W / 2 - 120 * s, 12 * s, 240 * s, 46 * s), new Color(0, 0, 0, .45f), round);
            Outlined(new Rect(W / 2 - 120 * s, 12 * s, 240 * s, 46 * s), top, center, Color.white);
            if (gm.mode == GameMode.TeamBattle)
            {
                // team score pills either side of the timer, with progress to the kill limit
                var bl = new Rect(W / 2 - 250 * s, 12 * s, 122 * s, 46 * s); var rd = new Rect(W / 2 + 128 * s, 12 * s, 122 * s, 46 * s);
                UiKit.Panel(bl, GameManager.BlueColor * .9f, round); UiKit.Panel(rd, GameManager.RedColor * .9f, round);
                Outlined(bl, gm.BlueScore.ToString(), center, Color.white); Outlined(rd, gm.RedScore.ToString(), center, Color.white);
                float lim = gm.teamKillLimit;
                Box(new Rect(bl.x, bl.yMax + 3 * s, bl.width * Mathf.Clamp01(gm.BlueScore / lim), 4 * s), GameManager.BlueColor);
                Box(new Rect(rd.xMax - rd.width * Mathf.Clamp01(gm.RedScore / lim), rd.yMax + 3 * s, rd.width * Mathf.Clamp01(gm.RedScore / lim), 4 * s), GameManager.RedColor);
            }
            Outlined(new Rect(W / 2 - 200 * s, 58 * s, 400 * s, 28 * s), $"LVL {gm.Level}   ● {gm.Coins}", tiny, new Color(1, .85f, .3f));

            // scoreboard (top-right): FFA top 5, or best players coloured by team
            if (gm.mode != GameMode.Survival)
            {
                var list = new List<Soldier>(gm.Soldiers); list.Sort((a, b) => b.Kills.CompareTo(a.Kills));
                for (int i = 0; i < Mathf.Min(5, list.Count); i++)
                {
                    var col = list[i] == player ? new Color(1, .85f, .2f) : gm.mode == GameMode.TeamBattle ? (list[i].team == 1 ? GameManager.BlueColor : GameManager.RedColor) : Color.white;
                    Outlined(new Rect(W - 330 * s, (16 + i * 24) * s, 310 * s, 24 * s), $"{i + 1}. {list[i].displayName}  {list[i].Kills}", small, col);
                }
            }
            // name tags over other soldiers (allies blue, enemies red in Team Battle)
            var tagCam = Camera.main;
            if (tagCam)
                foreach (var o in gm.Soldiers)
                {
                    if (o == player || o.Dead || !o.gameObject.activeInHierarchy) continue;
                    var wp = o.transform.position + Vector3.up * 2.7f; var sp = tagCam.WorldToScreenPoint(wp);
                    float dist = sp.z; if (dist < 1 || dist > 45) continue;
                    bool ally = gm.mode != GameMode.FreeForAll && o.team == player.team;
                    if (!ally && Physics.Linecast(tagCam.transform.position, o.HeadPos, out var hit) && !hit.collider.GetComponentInParent<Soldier>()) continue;   // hidden enemies get no tag
                    var tc = gm.mode == GameMode.FreeForAll ? new Color(1, 1, 1, .85f) : ally ? GameManager.BlueColor : GameManager.RedColor;
                    float a = Mathf.Clamp01(1.3f - dist / 45f); tc.a *= a;
                    var tr = new Rect(sp.x - 90 * s, H - sp.y - 14 * s, 180 * s, 22 * s);
                    Outlined(tr, o.displayName, tiny, tc);
                    float ohp = Mathf.Clamp01(o.Hp / o.maxHp);
                    Box(new Rect(sp.x - 26 * s, H - sp.y + 8 * s, 52 * s, 5 * s), new Color(0, 0, 0, .5f * a));
                    Box(new Rect(sp.x - 26 * s, H - sp.y + 8 * s, 52 * s * ohp, 5 * s), new Color(tc.r, tc.g, tc.b, a));
                }
            for (int i = 0; i < feed.Count; i++) Outlined(new Rect(W - 520 * s, (146 + i * 24) * s, 500 * s, 24 * s), feed[i].Item1, small, new Color(1, 1, 1, .9f));

            // crosshair (+ hit marker)
            if (!scoped)
            {
                float spread = (player.Aiming ? 4 : 8) * s, c = 9 * s; var col = new Color(1, 1, 1, .9f);
                Box(new Rect(W / 2 - 1.5f * s, H / 2 - c - spread, 3 * s, c), col); Box(new Rect(W / 2 - 1.5f * s, H / 2 + spread, 3 * s, c), col);
                Box(new Rect(W / 2 - c - spread, H / 2 - 1.5f * s, c, 3 * s), col); Box(new Rect(W / 2 + spread, H / 2 - 1.5f * s, c, 3 * s), col);
                Tex(new Rect(W / 2 - 2 * s, H / 2 - 2 * s, 4 * s, 4 * s), circle, col);
            }
            if (hitT > 0)
            {
                var hc = hitHead ? new Color(1, .25f, .2f) : Color.white; float m = 14 * s, th = 3 * s;
                var o = GUI.matrix;
                for (int k = 0; k < 4; k++)
                {
                    GUIUtility.RotateAroundPivot(45 + k * 90, new Vector2(W / 2, H / 2));
                    Box(new Rect(W / 2 + 7 * s, H / 2 - th / 2, m, th), hc);
                    GUI.matrix = o;
                }
            }
            if (player.HurtFlash > 0) Box(new Rect(0, 0, W, H), new Color(1, 0, 0, player.HurtFlash * .5f));

            // damage numbers
            var cam = Camera.main;
            if (cam) foreach (var n in nums)
                {
                    var sp = cam.WorldToScreenPoint(n.p); if (sp.z < 0) continue;
                    Outlined(new Rect(sp.x - 60 * s, H - sp.y - 20 * s, 120 * s, 40 * s), n.t, center, n.head ? new Color(1, .3f, .2f) : new Color(1, .95f, .4f));
                }

            if (bannerT > 0) Outlined(new Rect(0, H * .25f, W, 80 * s), banner, big, new Color(1, .85f, .2f));

            // weapon slots (bottom centre): name + ammo, the active one glows
            for (int k = 0; k < 4; k++)
            {
                var sr = slotRects[k]; var r = new Rect(sr.x, H - sr.y - sr.height, sr.width, sr.height);
                bool on = player.Weapon.id == (WeaponId)k;
                if (on) UiKit.Panel(new Rect(r.x - 3 * s, r.y - 3 * s, r.width + 6 * s, r.height + 6 * s), new Color(1f, .82f, .2f, .95f), round);
                UiKit.Panel(r, on ? new Color(.12f, .14f, .2f, .9f) : new Color(0, 0, 0, .45f), round);
                var def = WeaponDef.Get((WeaponId)k);
                string ammo = on && player.Reloading ? "..." : $"{player.MagOf((WeaponId)k)}/{def.magSize}";
                Outlined(new Rect(r.x, r.y + r.height * .08f, r.width, r.height * .5f), def.name.ToUpper(), tiny, on ? new Color(1, .85f, .3f) : Color.white);
                Outlined(new Rect(r.x, r.y + r.height * .45f, r.width, r.height * .5f), ammo, tiny, on ? Color.white : new Color(1, 1, 1, .7f));
                if (!touchUI) Outlined(new Rect(r.x + 4 * s, r.y, 20 * s, 20 * s), (k + 1).ToString(), tiny, new Color(1, 1, 1, .45f));
            }

            // touch buttons (GUI y runs top-down, touch y bottom-up)
            foreach (var b in buttons)
            {
                var r = new Rect(b.c.x - b.r, H - b.c.y - b.r, b.r * 2, b.r * 2);
                bool lit = (b == aimBtn && player.Aiming) || (b == fireBtn && PlayerBrain.TouchFire) || (b == jetBtn && PlayerBrain.TouchJet);
                Tex(r, circle, new Color(b.col.r, b.col.g, b.col.b, lit ? .85f : .5f));
                Tex(r, ring, new Color(1, 1, 1, .5f));
                Outlined(r, b.label, b.r > 50 * s ? center : tiny, Color.white);
            }
            // floating joystick
            if (touchUI)
            {
                float jr = H * .12f;
                if (PlayerBrain.StickActive)
                {
                    var a = new Vector2(PlayerBrain.StickStart.x, H - PlayerBrain.StickStart.y); var n = new Vector2(PlayerBrain.StickNow.x, H - PlayerBrain.StickNow.y);
                    n = a + Vector2.ClampMagnitude(n - a, jr);
                    Tex(new Rect(a.x - jr, a.y - jr, jr * 2, jr * 2), circle, new Color(1, 1, 1, .15f)); Tex(new Rect(a.x - jr, a.y - jr, jr * 2, jr * 2), ring, new Color(1, 1, 1, .45f));
                    Tex(new Rect(n.x - jr * .45f, n.y - jr * .45f, jr * .9f, jr * .9f), circle, new Color(1, 1, 1, .7f));
                }
                else
                {
                    var a = new Vector2(W * .14f, H * .72f);
                    Tex(new Rect(a.x - jr, a.y - jr, jr * 2, jr * 2), ring, new Color(1, 1, 1, .25f));
                    Tex(new Rect(a.x - jr * .45f, a.y - jr * .45f, jr * .9f, jr * .9f), circle, new Color(1, 1, 1, .22f));
                }
            }

            if (player.Dead && endText == null) Outlined(new Rect(0, H * .55f, W, 50 * s), "Respawning...", center, Color.white);
            // online: room code, player count, leave
            var om = OnlineManager.I;
            if (om && om.InSession)
            {
                string info = (om.IsPrivate ? "ROOM " + om.Code + "   " : "ONLINE   ") + om.PlayerCount + "/" + OnlineManager.MaxPlayers + " players";
                Outlined(new Rect(20 * s, 118 * s, 420 * s, 26 * s), info, tiny, new Color(.6f, 1f, .7f));
                if (endText == null && (touchUI || Cursor.lockState != CursorLockMode.Locked) && UiKit.Button(new Rect(W - 150 * s, 140 * s, 130 * s, 44 * s), "LEAVE", new Color(.85f, .3f, .3f), 18, round)) om.Leave();
            }
            if (endText != null)
            {
                Box(new Rect(0, 0, W, H), new Color(0, 0, 0, .6f));
                Outlined(new Rect(0, H * .12f, W, H * .5f), endText, big, Color.white);
                float bw = 260 * s, bh = 74 * s, y = H * .7f;
                if (om && om.InSession)
                {
                    if (UiKit.Button(new Rect(W / 2 - bw / 2, y, bw, bh), "LEAVE MATCH", new Color(.3f, .62f, 1f), 28, round)) om.Leave();
                }
                else
                {
                    if (UiKit.Button(new Rect(W / 2 - bw - 14 * s, y, bw, bh), "PLAY AGAIN", new Color(1f, .78f, .15f), 30, round)) gm.Restart();
                    if (UiKit.Button(new Rect(W / 2 + 14 * s, y, bw, bh), "LOBBY", new Color(.3f, .62f, 1f), 30, round)) gm.ToLobby();
                }
            }
            else if (!touchUI && Cursor.lockState != CursorLockMode.Locked && !player.Dead)
                Outlined(new Rect(0, H * .62f, W, 50 * s), "Click to play  -  WASD move, Space jetpack, Right click aim, 1-4 / Q weapons, G grenade, R reload", center, Color.white);
        }
    }
}
