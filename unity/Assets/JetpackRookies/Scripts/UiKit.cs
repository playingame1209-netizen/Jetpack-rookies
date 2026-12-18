using System.Collections.Generic;
using UnityEngine;

namespace JetpackRookies
{
    /// Tiny immediate-mode UI kit: rounded toy panels and chunky buttons (with a darker bottom lip),
    /// outlined text. Sizes follow the screen height (720p reference), so it works on phones and PCs.
    public static class UiKit
    {
        static Texture2D roundTex;
        static GUIStyle panel;
        static readonly Dictionary<(int, TextAnchor), GUIStyle> styles = new Dictionary<(int, TextAnchor), GUIStyle>();
        public static float S => Screen.height / 720f;

        /// 48x48 white rounded square, radius 16, with a slightly darker bottom lip (looks like a pressable toy button once tinted).
        public static Texture2D Rounded()
        {
            if (roundTex) return roundTex;
            const int n = 48; const float rad = 16;
            roundTex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var px = new Color[n * n];
            for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
            {
                float cx = Mathf.Clamp(x + .5f, rad, n - rad), cy = Mathf.Clamp(y + .5f, rad, n - rad);
                float d = Vector2.Distance(new Vector2(x + .5f, y + .5f), new Vector2(cx, cy));
                float a = Mathf.Clamp01(rad - d + .5f);
                float shade = y < 6 ? .72f : y > n - 8 ? 1f : .93f;   // y = 0 is the bottom row
                px[y * n + x] = new Color(shade, shade, shade, a);
            }
            roundTex.SetPixels(px); roundTex.Apply(); return roundTex;
        }

        public static GUIStyle Style(int size, TextAnchor anchor = TextAnchor.MiddleCenter)
        {
            int px = Mathf.Max(8, Mathf.RoundToInt(size * S));
            if (!styles.TryGetValue((px, anchor), out var st))
            {
                st = new GUIStyle(GUI.skin.label) { fontSize = px, fontStyle = FontStyle.Bold, alignment = anchor, wordWrap = true, normal = { textColor = Color.white } };
                styles[(px, anchor)] = st;
            }
            return st;
        }

        public static void Panel(Rect r, Color c, Texture2D tex = null)
        {
            if (Event.current.type != EventType.Repaint) return;
            tex = tex ? tex : Rounded();
            var o = GUI.color; GUI.color = c;
            if (r.height < 30 || r.width < 30) GUI.DrawTexture(r, Texture2D.whiteTexture);   // too small to 9-slice nicely
            else
            {
                if (panel == null || panel.normal.background != tex) panel = new GUIStyle { normal = { background = tex }, border = new RectOffset(16, 16, 16, 16) };
                panel.Draw(r, false, false, false, false);
            }
            GUI.color = o;
        }

        public static void Outlined(Rect r, string t, GUIStyle st, Color c)
        {
            var o = st.normal.textColor; st.normal.textColor = new Color(0, 0, 0, .7f * c.a);
            float d = Mathf.Max(1, st.fontSize / 14f);
            GUI.Label(new Rect(r.x + d, r.y + d * 1.4f, r.width, r.height), t, st);
            GUI.Label(new Rect(r.x - d, r.y + d, r.width, r.height), t, st);
            GUI.Label(new Rect(r.x + d, r.y - d * .5f, r.width, r.height), t, st);
            st.normal.textColor = c; GUI.Label(r, t, st); st.normal.textColor = o;
        }
        public static void Text(Rect r, string t, int size, Color c, TextAnchor a = TextAnchor.MiddleCenter) => Outlined(r, t, Style(size, a), c);

        /// Chunky toy button. Returns true when clicked or tapped.
        public static bool Button(Rect r, string label, Color c, int size = 26, Texture2D tex = null, bool enabled = true)
        {
            bool hover = enabled && r.Contains(Event.current.mousePosition);
            var col = enabled ? (hover ? Color.Lerp(c, Color.white, .18f) : c) : new Color(.42f, .44f, .5f, .9f);
            Panel(new Rect(r.x, r.y + 5 * S, r.width, r.height), new Color(0, 0, 0, .35f), tex);
            Panel(r, col, tex);
            Text(r, label, size, enabled ? Color.white : new Color(.85f, .85f, .9f));
            return GUI.Button(r, GUIContent.none, GUIStyle.none) && enabled;
        }

        /// Row of choices; returns the picked index.
        public static int Choice(Rect r, string[] options, int current, Color on, int size = 20)
        {
            float w = (r.width - (options.Length - 1) * 6 * S) / options.Length;
            for (int i = 0; i < options.Length; i++)
            {
                var b = new Rect(r.x + i * (w + 6 * S), r.y, w, r.height);
                if (Button(b, options[i], i == current ? on : new Color(.22f, .26f, .36f, .95f), size)) current = i;
            }
            return current;
        }
    }
}
