using UnityEngine;

namespace JetpackRookies
{
    public enum Rarity { Common, Rare, Epic, Legendary, Mythic }

    /// One cosmetic in the shop. kind = "paint" (suit / robot colour), "blaster" (gun skin) or "flame" (jetpack flame).
    public class Item
    {
        public string id, name, kind; public Rarity rarity; public int coins, gems; public Color color;
        public bool Free => coins == 0 && gems == 0;
    }

    /// Everything the player owns and chose, saved with PlayerPrefs (same keys on PC and Android).
    public static class Profile
    {
        static Item I(string id, string name, string kind, Rarity r, int coins, int gems, Color c) => new Item { id = id, name = name, kind = kind, rarity = r, coins = coins, gems = gems, color = c };

        public static readonly Item[] Items =
        {
            I("p_olive",  "Field Olive",   "paint", Rarity.Common,    0,   0, new Color(.55f, .68f, .38f)),
            I("p_sky",    "Sky Blue",      "paint", Rarity.Common,    150, 0, new Color(.45f, .72f, 1f)),
            I("p_sunset", "Sunset",        "paint", Rarity.Common,    150, 0, new Color(1f, .58f, .3f)),
            I("p_mint",   "Mint Pop",      "paint", Rarity.Rare,      400, 0, new Color(.45f, 1f, .75f)),
            I("p_bubble", "Bubblegum",     "paint", Rarity.Rare,      400, 0, new Color(1f, .55f, .8f)),
            I("p_royal",  "Royal Violet",  "paint", Rarity.Epic,      900, 0, new Color(.62f, .45f, 1f)),
            I("p_gold",   "Gold Rush",     "paint", Rarity.Legendary, 0,  40, new Color(1f, .82f, .25f)),
            I("p_night",  "Midnight Neon", "paint", Rarity.Mythic,    0, 120, new Color(.25f, .3f, .55f)),

            I("b_stock",  "Stock",         "blaster", Rarity.Common,    0,   0, Color.white),
            I("b_tiger",  "Tiger Stripe",  "blaster", Rarity.Rare,      300, 0, new Color(1f, .6f, .2f)),
            I("b_toxic",  "Toxic",         "blaster", Rarity.Epic,      700, 0, new Color(.5f, 1f, .3f)),
            I("b_ice",    "Ice Cold",      "blaster", Rarity.Epic,      700, 0, new Color(.5f, .9f, 1f)),
            I("b_gold",   "Golden Blaster","blaster", Rarity.Legendary, 0,  30, new Color(1f, .8f, .2f)),

            I("f_classic","Classic Flame", "flame", Rarity.Common,    0,   0, new Color(1f, .55f, .15f)),
            I("f_plasma", "Blue Plasma",   "flame", Rarity.Rare,      350, 0, new Color(.3f, .7f, 1f)),
            I("f_toxic",  "Toxic Burn",    "flame", Rarity.Epic,      600, 0, new Color(.4f, 1f, .3f)),
            I("f_nova",   "Pink Nova",     "flame", Rarity.Epic,      600, 0, new Color(1f, .35f, .8f)),
            I("f_rainbow","Rainbow Rocket","flame", Rarity.Mythic,    0,  80, Color.white),
        };

        public static Color RarityColor(Rarity r) => r switch
        {
            Rarity.Rare => new Color(.3f, .62f, 1f),
            Rarity.Epic => new Color(.72f, .42f, 1f),
            Rarity.Legendary => new Color(1f, .76f, .2f),
            Rarity.Mythic => new Color(1f, .3f, .45f),
            _ => new Color(.75f, .78f, .8f)
        };

        public static Item Get(string id) { foreach (var i in Items) if (i.id == id) return i; return null; }

        // --- wallet ---
        public static int Coins { get => PlayerPrefs.GetInt("jr_coins", 0); set { PlayerPrefs.SetInt("jr_coins", Mathf.Max(0, value)); PlayerPrefs.Save(); } }
        public static int Gems { get => PlayerPrefs.GetInt("jr_gems", 20); set { PlayerPrefs.SetInt("jr_gems", Mathf.Max(0, value)); PlayerPrefs.Save(); } }

        // --- ownership ---
        public static bool Owns(Item i) => i.Free || PlayerPrefs.GetInt("jr_own_" + i.id, 0) == 1;
        public static bool CanAfford(Item i) => Coins >= i.coins && Gems >= i.gems;
        public static bool Buy(Item i)
        {
            if (Owns(i) || !CanAfford(i)) return false;
            Coins -= i.coins; Gems -= i.gems; PlayerPrefs.SetInt("jr_own_" + i.id, 1); PlayerPrefs.Save(); return true;
        }

        // --- equipped look ---
        static string Default(string kind) => kind == "paint" ? "p_olive" : kind == "blaster" ? "b_stock" : "f_classic";
        public static Item Equipped(string kind) { var i = Get(PlayerPrefs.GetString("jr_eq_" + kind, Default(kind))); return i != null && Owns(i) ? i : Get(Default(kind)); }
        public static void Equip(Item i) { if (!Owns(i)) return; PlayerPrefs.SetString("jr_eq_" + i.kind, i.id); PlayerPrefs.Save(); }
        public static bool RainbowFlame => Equipped("flame").id == "f_rainbow";

        // --- choices & settings ---
        public static string Character { get => PlayerPrefs.GetString("jr_char", "rookie"); set { PlayerPrefs.SetString("jr_char", value); PlayerPrefs.Save(); } }
        public static string Name { get => PlayerPrefs.GetString("jr_name", "Rookie"); set { PlayerPrefs.SetString("jr_name", string.IsNullOrWhiteSpace(value) ? "Rookie" : value.Trim()); PlayerPrefs.Save(); } }
        public static int Difficulty { get => PlayerPrefs.GetInt("jr_diff", 1); set { PlayerPrefs.SetInt("jr_diff", value); PlayerPrefs.Save(); } }
        public static int Bots { get => PlayerPrefs.GetInt("jr_bots", 7); set { PlayerPrefs.SetInt("jr_bots", value); PlayerPrefs.Save(); } }
        public static bool AutoFire { get => PlayerPrefs.GetInt("jr_af", 1) == 1; set { PlayerPrefs.SetInt("jr_af", value ? 1 : 0); PlayerPrefs.Save(); } }
        public static bool AimHold { get => PlayerPrefs.GetInt("jr_aimhold", 0) == 1; set { PlayerPrefs.SetInt("jr_aimhold", value ? 1 : 0); PlayerPrefs.Save(); } }
        public static float Sensitivity { get => PlayerPrefs.GetFloat("jr_sens", 1f); set { PlayerPrefs.SetFloat("jr_sens", value); PlayerPrefs.Save(); } }
        public static float Volume { get => PlayerPrefs.GetFloat("jr_vol", 1f); set { PlayerPrefs.SetFloat("jr_vol", value); AudioListener.volume = value; PlayerPrefs.Save(); } }
        public static int Graphics { get => PlayerPrefs.GetInt("jr_gfx", 2); set { PlayerPrefs.SetInt("jr_gfx", value); PlayerPrefs.Save(); ApplyGraphics(); } }

        public static void ApplyGraphics()
        {
            int g = Graphics; int n = QualitySettings.names.Length;
            if (n > 0) QualitySettings.SetQualityLevel(Mathf.Clamp(g == 0 ? 0 : g == 1 ? n / 2 : n - 1, 0, n - 1), true);
            var vol = Object.FindAnyObjectByType<UnityEngine.Rendering.Volume>(); if (vol) vol.enabled = g > 0;
        }

        public static readonly string[] Difficulties = { "Easy", "Normal", "Hard" };
        public static float BotSkill => new[] { .25f, .55f, .85f }[Mathf.Clamp(Difficulty, 0, 2)];
    }
}
