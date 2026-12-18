using UnityEngine;
using UnityEngine.SceneManagement;

namespace JetpackRookies
{
    /// Lobby drawn over the live arena (the character stands on its island and cheers):
    /// top bar (avatar, name, level/XP, coins, gems), PLAY / CUSTOMIZE / SHOP / SETTINGS,
    /// match setup (mode, arena, bots, difficulty), a rarity shop paid with coins or gems, and settings.
    public class Lobby : MonoBehaviour
    {
        enum Page { Home, Customize, Shop, Settings, Online }
        string joinCode = "";
        Page page;
        string shopKind = "paint", toast; float toastT;
        Vector2 scroll;
        Texture2D circle;
        static readonly string[] Arenas = { "SkyIslands", "LavaKeep", "JungleOutpost", "FrostFort", "Fortress" };
        static readonly string[] ArenaNames = { "SKY ISLANDS", "LAVA SKULL KEEP", "JUNGLE OUTPOST", "FROST FORTRESS", "CLASSIC FORTRESS" };
        static readonly GameMode[] ModeOrder = { GameMode.FreeForAll, GameMode.TeamBattle, GameMode.Survival };
        static readonly string[] Tips = {
            "Tip: hold JET to fly - fuel refills on the ground.",
            "Tip: headshots do almost double damage.",
            "Tip: glowing pads launch you up to the sniper decks.",
            "Tip: grab the spinning coins for extra cash.",
            "Tip: AIM steadies your shots - the sniper gets a real scope.",
            "Tip: every level up gives you 5 gems for the shop." };

        static readonly Color Yellow = new Color(1f, .78f, .15f), Blue = new Color(.3f, .62f, 1f), Navy = new Color(.08f, .11f, .2f, .78f), Green = new Color(.3f, .8f, .4f);

        void Start()
        {
            const int n = 64; circle = new Texture2D(n, n); var px = new Color[n * n];
            for (int y = 0; y < n; y++) for (int x = 0; x < n; x++) px[y * n + x] = new Color(1, 1, 1, Mathf.Clamp01(32 - Vector2.Distance(new Vector2(x, y), new Vector2(31.5f, 31.5f))));
            circle.SetPixels(px); circle.Apply();
        }

        void Toast(string t) { toast = t; toastT = 2.2f; }
        void Update() { toastT -= Time.deltaTime; }

        void Swatch(Rect r, Color c, bool rainbow = false)
        {
            if (Event.current.type != EventType.Repaint) return;
            var o = GUI.color; GUI.color = new Color(0, 0, 0, .35f); GUI.DrawTexture(new Rect(r.x + 2, r.y + 4, r.width, r.height), circle);
            GUI.color = rainbow ? Color.HSVToRGB(Time.time * .4f % 1f, .75f, 1f) : c; GUI.DrawTexture(r, circle);
            GUI.color = new Color(1, 1, 1, .35f); GUI.DrawTexture(new Rect(r.x + r.width * .2f, r.y + r.height * .12f, r.width * .3f, r.height * .22f), circle);
            GUI.color = o;
        }

        void OnGUI()
        {
            var gm = GameManager.I; if (!gm || !gm.InLobby) return;
            float W = Screen.width, H = Screen.height, s = UiKit.S;
            GUI.depth = -10;

            TopBar(gm, W, s);
            switch (page)
            {
                case Page.Home: Home(gm, W, H, s); break;
                case Page.Customize: Customize(W, H, s); break;
                case Page.Shop: Shop(W, H, s); break;
                case Page.Settings: Settings(W, H, s); break;
                case Page.Online: Online(gm, W, H, s); break;
            }
            if (toastT > 0)
            {
                var r = new Rect(W / 2 - 260 * s, H - 120 * s, 520 * s, 60 * s);
                UiKit.Panel(r, new Color(.1f, .12f, .2f, .92f)); UiKit.Text(r, toast, 24, Yellow);
            }
        }

        void TopBar(GameManager gm, float W, float s)
        {
            var paint = Profile.Equipped("paint");
            UiKit.Panel(new Rect(16 * s, 14 * s, 66 * s, 66 * s), Color.white);
            Swatch(new Rect(21 * s, 19 * s, 56 * s, 56 * s), paint.color);
            UiKit.Text(new Rect(21 * s, 19 * s, 56 * s, 56 * s), Profile.Name.Substring(0, 1).ToUpper(), 30, Color.white);
            var np = new Rect(90 * s, 14 * s, 280 * s, 66 * s); UiKit.Panel(np, Navy);
            UiKit.Text(new Rect(np.x + 14 * s, np.y + 4 * s, np.width, 32 * s), Profile.Name, 24, Color.white, TextAnchor.MiddleLeft);
            UiKit.Text(new Rect(np.x + 14 * s, np.y + 34 * s, 80 * s, 26 * s), "LVL " + gm.Level, 18, Yellow, TextAnchor.MiddleLeft);
            float xp = Mathf.Clamp01(gm.Xp / (float)GameManager.XpNeed(gm.Level));
            UiKit.Panel(new Rect(np.x + 92 * s, np.y + 42 * s, 170 * s, 12 * s), new Color(0, 0, 0, .5f));
            UiKit.Panel(new Rect(np.x + 92 * s, np.y + 42 * s, 170 * s * xp, 12 * s), new Color(.4f, .85f, 1f));

            UiKit.Text(new Rect(W / 2 - 300 * s, 10 * s, 600 * s, 70 * s), "JETPACK ROOKIES", 46, Yellow);

            var cr = new Rect(W - 380 * s, 20 * s, 180 * s, 52 * s); UiKit.Panel(cr, Navy);
            Swatch(new Rect(cr.x + 8 * s, cr.y + 9 * s, 34 * s, 34 * s), new Color(1f, .8f, .2f));
            UiKit.Text(new Rect(cr.x + 48 * s, cr.y, cr.width - 56 * s, cr.height), Profile.Coins.ToString("N0"), 24, Color.white, TextAnchor.MiddleLeft);
            var gr = new Rect(W - 190 * s, 20 * s, 170 * s, 52 * s); UiKit.Panel(gr, Navy);
            Swatch(new Rect(gr.x + 8 * s, gr.y + 9 * s, 34 * s, 34 * s), new Color(.55f, .4f, 1f));
            UiKit.Text(new Rect(gr.x + 48 * s, gr.y, gr.width - 56 * s, gr.height), Profile.Gems.ToString("N0"), 24, Color.white, TextAnchor.MiddleLeft);
        }

        bool Back(float s, float H)
        {
            return UiKit.Button(new Rect(24 * s, H - 100 * s, 200 * s, 70 * s), "◀ BACK", Blue, 26);
        }

        // ---------------- HOME ----------------
        void Home(GameManager gm, float W, float H, float s)
        {
            float x = 24 * s, y = 110 * s, w = 300 * s;
            if (UiKit.Button(new Rect(x, y, w, 110 * s), "PLAY", Yellow, 52)) { gm.BeginMatch(); return; }
            y += 126 * s;
            if (UiKit.Button(new Rect(x, y, w, 70 * s), "PLAY ONLINE", Green, 26)) page = Page.Online; y += 84 * s;
            if (UiKit.Button(new Rect(x, y, w, 70 * s), "CUSTOMIZE", Blue, 26)) page = Page.Customize; y += 84 * s;
            if (UiKit.Button(new Rect(x, y, w, 70 * s), "SHOP", new Color(.95f, .4f, .6f), 26)) page = Page.Shop; y += 84 * s;
            if (UiKit.Button(new Rect(x, y, w, 70 * s), "SETTINGS", new Color(.45f, .5f, .62f), 26)) page = Page.Settings;

            var p = new Rect(W - 390 * s, 96 * s, 370 * s, 548 * s); UiKit.Panel(p, Navy);
            float px = p.x + 18 * s, pw = p.width - 36 * s, py = p.y + 14 * s;
            UiKit.Text(new Rect(px, py, pw, 40 * s), "MATCH", 30, Yellow); py += 50 * s;

            UiKit.Text(new Rect(px, py, pw, 26 * s), "MODE", 18, new Color(1, 1, 1, .7f), TextAnchor.MiddleLeft); py += 28 * s;
            int mi = System.Array.IndexOf(ModeOrder, gm.mode);
            int m = UiKit.Choice(new Rect(px, py, pw, 56 * s), new[] { "FREE\nFOR ALL", "TEAM\nBATTLE", "SURVIVAL" }, mi, Yellow, 16);
            if (m != mi) gm.SetMode(ModeOrder[m]); py += 70 * s;

            int cur = System.Array.IndexOf(Arenas, SceneManager.GetActiveScene().name);
            int avail = 0; foreach (var a in Arenas) if (Application.CanStreamedLevelBeLoaded(a)) avail++;
            if (avail > 1)
            {
                // arena picker: < name > (loads that arena's lobby)
                UiKit.Text(new Rect(px, py, pw, 26 * s), "ARENA", 18, new Color(1, 1, 1, .7f), TextAnchor.MiddleLeft); py += 28 * s;
                int dir = 0;
                if (UiKit.Button(new Rect(px, py, 56 * s, 56 * s), "<", Blue, 26)) dir = -1;
                if (UiKit.Button(new Rect(px + pw - 56 * s, py, 56 * s, 56 * s), ">", Blue, 26)) dir = 1;
                var nr = new Rect(px + 62 * s, py, pw - 124 * s, 56 * s); UiKit.Panel(nr, new Color(.22f, .26f, .36f, .95f));
                UiKit.Text(nr, cur >= 0 ? ArenaNames[cur] : SceneManager.GetActiveScene().name.ToUpper(), 18, Yellow);
                if (dir != 0)
                    for (int k = 1; k <= Arenas.Length; k++)
                    {
                        int a = ((cur < 0 ? 0 : cur) + dir * k + Arenas.Length * 4) % Arenas.Length;
                        if (Application.CanStreamedLevelBeLoaded(Arenas[a])) { GameManager.SkipLobby = false; SceneManager.LoadScene(Arenas[a]); break; }
                    }
                py += 70 * s;
                if (gm.mode == GameMode.TeamBattle && (gm.blueSpawns == null || gm.blueSpawns.Length == 0))
                { UiKit.Text(new Rect(px, py - 12 * s, pw, 22 * s), "Tip: team arenas have Blue & Red bases", 14, new Color(1, 1, 1, .6f)); }
            }
            if (gm.mode != GameMode.Survival)
            {
                UiKit.Text(new Rect(px, py, pw, 26 * s), gm.mode == GameMode.TeamBattle ? "PLAYERS (you + bots)" : "BOTS", 18, new Color(1, 1, 1, .7f), TextAnchor.MiddleLeft); py += 28 * s;
                int[] counts = { 3, 5, 7 }; int bi = System.Array.IndexOf(counts, Profile.Bots); if (bi < 0) bi = 2;
                int nb = UiKit.Choice(new Rect(px, py, pw, 56 * s), new[] { "3", "5", "7" }, bi, Yellow, 22);
                if (nb != bi) { Profile.Bots = counts[nb]; gm.ffaBots = counts[nb]; }
                py += 70 * s;
            }
            UiKit.Text(new Rect(px, py, pw, 26 * s), "DIFFICULTY", 18, new Color(1, 1, 1, .7f), TextAnchor.MiddleLeft); py += 28 * s;
            int d = UiKit.Choice(new Rect(px, py, pw, 56 * s), new[] { "EASY", "NORMAL", "HARD" }, Profile.Difficulty, Yellow, 19);
            if (d != Profile.Difficulty) Profile.Difficulty = d; py += 70 * s;
            if (gm.mode == GameMode.Survival) UiKit.Text(new Rect(px, py, pw, 30 * s), "Best wave: " + PlayerPrefs.GetInt("jr_best_surv", 0), 20, Color.white);

            UiKit.Text(new Rect(W / 2 - 330 * s, H - 64 * s, 660 * s, 40 * s), Tips[(int)(Time.time / 6f) % Tips.Length], 19, new Color(1, 1, 1, .9f));
        }

        // ---------------- CUSTOMIZE ----------------
        void Customize(float W, float H, float s)
        {
            float x = 24 * s, y = 110 * s, w = 300 * s;
            var lp = new Rect(x, y, w, 150 * s); UiKit.Panel(lp, Navy);
            UiKit.Text(new Rect(x, y + 8 * s, w, 34 * s), "CHARACTER", 22, Yellow);
            int c = Profile.Character == "bot" ? 1 : 0;
            int nc = UiKit.Choice(new Rect(x + 14 * s, y + 52 * s, w - 28 * s, 76 * s), new[] { "ROOKIE", "BOLT BOT" }, c, Yellow, 20);
            if (nc != c) { Profile.Character = nc == 1 ? "bot" : "rookie"; RefreshPlayer(); }
            if (Back(s, H)) page = Page.Home;

            var p = new Rect(W - 520 * s, 100 * s, 500 * s, H - 130 * s); UiKit.Panel(p, Navy);
            float py = p.y + 12 * s;
            foreach (var kind in new[] { "paint", "blaster", "flame" })
            {
                UiKit.Text(new Rect(p.x + 18 * s, py, 300 * s, 32 * s), kind == "paint" ? "PAINT" : kind == "blaster" ? "BLASTER SKIN" : "JET FLAME", 21, Yellow, TextAnchor.MiddleLeft);
                py += 36 * s; float sx = p.x + 18 * s; var eq = Profile.Equipped(kind);
                foreach (var it in Profile.Items)
                {
                    if (it.kind != kind) continue;
                    var r = new Rect(sx, py, 48 * s, 48 * s);
                    if (it == eq) UiKit.Panel(new Rect(r.x - 5 * s, r.y - 5 * s, r.width + 10 * s, r.height + 10 * s), Yellow);
                    UiKit.Panel(new Rect(r.x - 2 * s, r.y - 2 * s, r.width + 4 * s, r.height + 4 * s), Profile.RarityColor(it.rarity));
                    Swatch(r, it.color, it.id == "f_rainbow");
                    bool own = Profile.Owns(it);
                    if (!own) { UiKit.Panel(r, new Color(0, 0, 0, .55f)); UiKit.Text(r, "LOCK", 14, Color.white); }
                    if (GUI.Button(r, GUIContent.none, GUIStyle.none))
                    {
                        if (own) { Profile.Equip(it); RefreshPlayer(); Toast(it.name + " equipped"); }
                        else { shopKind = kind; page = Page.Shop; }
                    }
                    sx += 56 * s;
                }
                py += 62 * s;
                UiKit.Text(new Rect(p.x + 18 * s, py - 10 * s, p.width - 36 * s, 26 * s), eq.name + "  ·  " + eq.rarity, 17, Profile.RarityColor(eq.rarity), TextAnchor.MiddleLeft);
                py += 26 * s;
            }
        }

        static void RefreshPlayer()
        {
            var gm = GameManager.I; if (gm && gm.player) gm.player.GetComponent<PlayerLook>()?.Refresh();
        }

        // ---------------- SHOP ----------------
        void Shop(float W, float H, float s)
        {
            if (Back(s, H)) page = Page.Home;
            UiKit.Text(new Rect(24 * s, 120 * s, 300 * s, 80 * s), "Earn coins by playing.\nEvery level up = 5 gems.", 18, Color.white, TextAnchor.UpperLeft);

            var p = new Rect(340 * s, 100 * s, W - 360 * s, H - 130 * s); UiKit.Panel(p, Navy);
            string[] kinds = { "paint", "blaster", "flame" };
            int k = System.Array.IndexOf(kinds, shopKind);
            int nk = UiKit.Choice(new Rect(p.x + 16 * s, p.y + 12 * s, Mathf.Min(p.width - 32 * s, 560 * s), 52 * s), new[] { "PAINTS", "BLASTERS", "FLAMES" }, k, Yellow, 20);
            if (nk != k) { shopKind = kinds[nk]; scroll = Vector2.zero; }

            float cw = 196 * s, ch = 236 * s, gap = 14 * s;
            int cols = Mathf.Max(1, (int)((p.width - 32 * s + gap) / (cw + gap)));
            int count = 0; foreach (var it in Profile.Items) if (it.kind == shopKind) count++;
            int rows = (count + cols - 1) / cols;
            var view = new Rect(p.x + 16 * s, p.y + 76 * s, p.width - 24 * s, p.height - 88 * s);
            var content = new Rect(0, 0, view.width - 24 * s, rows * (ch + gap));
            scroll = GUI.BeginScrollView(view, scroll, content, false, false);
            int i = 0;
            foreach (var it in Profile.Items)
            {
                if (it.kind != shopKind) continue;
                var r = new Rect((i % cols) * (cw + gap), (i / cols) * (ch + gap), cw, ch); i++;
                var rc = Profile.RarityColor(it.rarity);
                UiKit.Panel(r, rc);
                UiKit.Panel(new Rect(r.x + 4 * s, r.y + 4 * s, r.width - 8 * s, r.height - 8 * s), new Color(.12f, .15f, .26f, .97f));
                Swatch(new Rect(r.x + r.width / 2 - 44 * s, r.y + 16 * s, 88 * s, 88 * s), it.color, it.id == "f_rainbow");
                UiKit.Text(new Rect(r.x + 6 * s, r.y + 108 * s, r.width - 12 * s, 30 * s), it.name, 19, Color.white);
                UiKit.Text(new Rect(r.x + 6 * s, r.y + 136 * s, r.width - 12 * s, 24 * s), it.rarity.ToString().ToUpper(), 15, rc);
                var br = new Rect(r.x + 14 * s, r.y + ch - 64 * s, r.width - 28 * s, 50 * s);
                bool own = Profile.Owns(it), eq = Profile.Equipped(it.kind) == it;
                if (own)
                {
                    if (UiKit.Button(br, eq ? "EQUIPPED" : "EQUIP", eq ? Green : Blue, 19, null, !eq)) { Profile.Equip(it); RefreshPlayer(); Toast(it.name + " equipped"); }
                }
                else
                {
                    string price = it.gems > 0 ? "◆ " + it.gems : "● " + it.coins;
                    bool can = Profile.CanAfford(it);
                    if (UiKit.Button(br, price, it.gems > 0 ? new Color(.55f, .4f, 1f) : Yellow, 21, null, can))
                    {
                        if (Profile.Buy(it)) { Profile.Equip(it); RefreshPlayer(); Effects.Play("kcoin", Camera.main ? Camera.main.transform.position : Vector3.zero, .8f); Toast("Unlocked " + it.name + "!"); }
                    }
                    else if (!can && br.Contains(Event.current.mousePosition) && Event.current.type == EventType.MouseDown) Toast(it.gems > 0 ? "Not enough gems yet" : "Not enough coins yet");
                }
            }
            GUI.EndScrollView();
        }

        // ---------------- ONLINE ----------------
        void Online(GameManager gm, float W, float H, float s)
        {
            var om = OnlineManager.Get();
            if (Back(s, H) && !om.Busy) page = Page.Home;
            var p = new Rect(W / 2 - 320 * s, 96 * s, 640 * s, H - 120 * s); UiKit.Panel(p, Navy);
            float px = p.x + 28 * s, pw = p.width - 56 * s, py = p.y + 14 * s;
            UiKit.Text(new Rect(px, py, pw, 44 * s), "PLAY ONLINE", 32, Yellow); py += 46 * s;
            string modeName = gm.mode == GameMode.TeamBattle ? "TEAM BATTLE" : "FREE-FOR-ALL";
            int cur = System.Array.IndexOf(Arenas, SceneManager.GetActiveScene().name);
            UiKit.Text(new Rect(px, py, pw, 28 * s), modeName + "  ·  " + (cur >= 0 ? ArenaNames[cur] : "ARENA") + "  ·  up to " + OnlineManager.MaxPlayers + " players", 18, Color.white); py += 30 * s;
            if (gm.mode == GameMode.Survival) { UiKit.Text(new Rect(px, py, pw, 24 * s), "Survival is offline only - online uses Free-for-all", 15, new Color(1, .8f, .5f)); }
            py += 26 * s;
            bool free = !om.Busy && !om.InSession;
            if (UiKit.Button(new Rect(px, py, pw, 92 * s), "QUICK MATCH", Yellow, 40, null, free)) om.QuickMatch(); py += 100 * s;
            UiKit.Text(new Rect(px, py, pw, 22 * s), "Jump into an open game, or start one. Bots fill the empty spots.", 15, new Color(1, 1, 1, .7f)); py += 34 * s;
            if (UiKit.Button(new Rect(px, py, pw, 64 * s), "HOST A PRIVATE ROOM", Blue, 24, null, free)) om.HostPrivate(); py += 74 * s;
            UiKit.Text(new Rect(px, py, pw, 24 * s), "JOIN A FRIEND'S ROOM", 18, new Color(1, 1, 1, .75f), TextAnchor.MiddleLeft); py += 28 * s;
            var tf = new GUIStyle(GUI.skin.textField) { fontSize = Mathf.RoundToInt(28 * s), alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
            joinCode = GUI.TextField(new Rect(px, py, pw * .62f, 60 * s), joinCode.ToUpperInvariant(), 10, tf);
            if (UiKit.Button(new Rect(px + pw * .65f, py, pw * .35f, 60 * s), "JOIN", Green, 26, null, free)) om.JoinCode(joinCode); py += 74 * s;
            if (!string.IsNullOrEmpty(om.Status)) UiKit.Text(new Rect(px, py, pw, 50 * s), om.Status, 20, om.Busy ? Color.white : Yellow);
        }

        // ---------------- SETTINGS ----------------
        void Settings(float W, float H, float s)
        {
            if (Back(s, H)) page = Page.Home;
            var p = new Rect(W / 2 - 300 * s, 100 * s, 600 * s, H - 130 * s); UiKit.Panel(p, Navy);
            float px = p.x + 24 * s, pw = p.width - 48 * s, py = p.y + 14 * s;
            UiKit.Text(new Rect(px, py, pw, 40 * s), "SETTINGS", 30, Yellow); py += 48 * s;

            void Label(string t) { UiKit.Text(new Rect(px, py, pw, 26 * s), t, 18, new Color(1, 1, 1, .75f), TextAnchor.MiddleLeft); py += 28 * s; }
            Label("NAME");
            var tf = new GUIStyle(GUI.skin.textField) { fontSize = Mathf.RoundToInt(22 * s), alignment = TextAnchor.MiddleLeft, padding = new RectOffset((int)(12 * s), 8, 4, 4) };
            string n = GUI.TextField(new Rect(px, py, pw, 46 * s), Profile.Name, 14, tf);
            if (n != Profile.Name && n.Trim().Length > 0) Profile.Name = n; py += 58 * s;
            Label("AUTO FIRE (touch)");
            int af = UiKit.Choice(new Rect(px, py, pw, 48 * s), new[] { "ON", "OFF" }, Profile.AutoFire ? 0 : 1, Yellow, 19); Profile.AutoFire = af == 0; py += 60 * s;
            Label("AIM BUTTON");
            int ah = UiKit.Choice(new Rect(px, py, pw, 48 * s), new[] { "TAP TO TOGGLE", "HOLD" }, Profile.AimHold ? 1 : 0, Yellow, 19); Profile.AimHold = ah == 1; py += 60 * s;
            Label("GRAPHICS");
            int g = UiKit.Choice(new Rect(px, py, pw, 48 * s), new[] { "LOW", "MEDIUM", "HIGH" }, Profile.Graphics, Yellow, 19);
            if (g != Profile.Graphics) Profile.Graphics = g; py += 60 * s;
            Label("AIM SENSITIVITY  " + Profile.Sensitivity.ToString("0.0"));
            float sv = GUI.HorizontalSlider(new Rect(px, py + 8 * s, pw, 24 * s), Profile.Sensitivity, .3f, 2.5f);
            if (!Mathf.Approximately(sv, Profile.Sensitivity)) Profile.Sensitivity = sv; py += 40 * s;
            Label("VOLUME  " + Mathf.RoundToInt(Profile.Volume * 100) + "%");
            float vv = GUI.HorizontalSlider(new Rect(px, py + 8 * s, pw, 24 * s), Profile.Volume, 0f, 1f);
            if (!Mathf.Approximately(vv, Profile.Volume)) Profile.Volume = vv; py += 44 * s;
            UiKit.Text(new Rect(px, p.yMax - 44 * s, pw, 30 * s), "3D art & sounds: Kenney (CC0)  ·  Made with Unity", 15, new Color(1, 1, 1, .55f));
        }
    }
}
