#if UNITY_EDITOR
using System;
using System.IO;
using HooliganManager.UIKit;
using UnityEditor;
using UnityEngine;

namespace HooliganManager.UIKit.EditorTools
{
    /// <summary>
    /// Procedural Full-HD UI art kit (no third-party art). Writes PNG sprites to Assets/UI/Kit/, sets the TextureImporter
    /// (Sprite, 9-slice borders, no mipmaps, uncompressed) and fills Assets/Resources/UiKitTheme.asset.
    /// Menu: Hooligan > Front-end > Generate UI Kit. Deterministic and idempotent. Palette: deep navy, amber, accent red.
    /// </summary>
    public static class UiKitGenerator
    {
        const string Folder = "Assets/UI/Kit";
        const string ThemePath = "Assets/Resources/UiKitTheme.asset";

        static readonly Color Navy = C(9, 15, 20), NavyPanel = C(18, 27, 34), NavyLight = C(34, 50, 62), Amber = C(232, 186, 90), AmberDark = C(176, 122, 36),
            Red = C(197, 43, 49), RedDark = C(120, 20, 28), Teal = C(31, 199, 194), Green = C(97, 193, 116), White = C(238, 241, 234);
        static Color C(int r, int g, int b, int a = 255) => new Color32((byte)r, (byte)g, (byte)b, (byte)a);

        [MenuItem("Hooligan/Front-end/Generate UI Kit")]
        public static void Generate()
        {
            Directory.CreateDirectory(Folder); Directory.CreateDirectory("Assets/Resources");
            var theme = AssetDatabase.LoadAssetAtPath<UiKitTheme>(ThemePath);
            if (!theme) { theme = ScriptableObject.CreateInstance<UiKitTheme>(); AssetDatabase.CreateAsset(theme, ThemePath); }

            theme.panelGlass = Save("panel_glass", Panel(256, 256, 40, false), 48);
            theme.panelAccent = Save("panel_accent", Panel(256, 256, 40, true), 48);
            theme.buttonPrimary = Save("btn_primary", Button(384, 128, 40, Lerp(Amber, C(255, 214, 120), .35f), AmberDark, Navy), 52, 48, 52, 62);
            theme.buttonSecondary = Save("btn_secondary", Button(384, 128, 40, NavyLight, C(14, 22, 30), White), 52, 48, 52, 62);
            theme.buttonDanger = Save("btn_danger", Button(384, 128, 40, C(226, 70, 74), RedDark, White), 52, 48, 52, 62);
            theme.badgePill = Save("badge_pill", Pill(128, 64), 32);
            theme.barFrame = Save("bar_frame", Bar(512, 48, false), 24);
            theme.barFill = Save("bar_fill", Bar(512, 48, true), 24);
            theme.iconCash = Save("icon_cash", IconCash(128));
            theme.iconGems = Save("icon_gems", IconGems(128));
            theme.iconSupplies = Save("icon_supplies", IconSupplies(128));
            theme.iconIntel = Save("icon_intel", IconIntel(128));
            theme.vignette = Save("vignette", Vignette(512));
            EditorUtility.SetDirty(theme); AssetDatabase.SaveAssets();
            Debug.Log("[Frontend] UI kit written to " + Folder + " and theme " + ThemePath);
        }

        // ── file + importer ────────────────────────────────────────────────
        static Sprite Save(string name, Texture2D tex, int left = 0, int bottom = -1, int right = -1, int top = -1)
        {
            string path = $"{Folder}/{name}.png";
            File.WriteAllBytes(path, tex.EncodeToPNG()); UnityEngine.Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            var imp = (TextureImporter)AssetImporter.GetAtPath(path);
            imp.textureType = TextureImporterType.Sprite; imp.spriteImportMode = SpriteImportMode.Single;
            imp.mipmapEnabled = false; imp.alphaIsTransparency = true; imp.filterMode = FilterMode.Bilinear;
            imp.textureCompression = TextureImporterCompression.Uncompressed; imp.maxTextureSize = 1024; imp.spritePixelsPerUnit = 100;
            imp.wrapMode = TextureWrapMode.Clamp; imp.sRGBTexture = true;
            if (left > 0) { if (bottom < 0) bottom = right = top = left; imp.spriteBorder = new Vector4(left, bottom, right, top); }   // x=left y=bottom z=right w=top
            else imp.spriteBorder = Vector4.zero;
            imp.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        // ── drawing helpers (origin top-left in the drawing code; flipped on write) ──
        sealed class Canvas
        {
            public readonly int w, h; readonly Color[] px;
            public Canvas(int w, int h) { this.w = w; this.h = h; px = new Color[w * h]; }
            public Color this[int x, int y] { get => px[(h - 1 - y) * w + x]; set => px[(h - 1 - y) * w + x] = value; }
            public Texture2D ToTexture() { var t = new Texture2D(w, h, TextureFormat.RGBA32, false); t.SetPixels(px); t.Apply(); return t; }
            public void Each(Func<int, int, Color> f) { for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) this[x, y] = f(x, y); }
        }

        static Color Lerp(Color a, Color b, float t) => Color.Lerp(a, b, Mathf.Clamp01(t));
        static float Smooth(float a, float b, float x) { float t = Mathf.Clamp01((x - a) / (b - a)); return t * t * (3 - 2 * t); }
        /// <summary>Signed distance to a rounded box centred at (cx,cy): negative inside.</summary>
        static float Box(float x, float y, float cx, float cy, float hw, float hh, float r)
        {
            float qx = Mathf.Abs(x - cx) - (hw - r), qy = Mathf.Abs(y - cy) - (hh - r);
            return new Vector2(Mathf.Max(qx, 0), Mathf.Max(qy, 0)).magnitude + Mathf.Min(Mathf.Max(qx, qy), 0) - r;
        }
        static float Cover(float d) => 1f - Smooth(-.75f, .75f, d);                 // anti-aliased edge
        static Color Over(Color top, Color bottom)                                    // straight-alpha "over"
        {
            float a = top.a + bottom.a * (1 - top.a); if (a <= 0) return Color.clear;
            var rgb = (new Vector3(top.r, top.g, top.b) * top.a + new Vector3(bottom.r, bottom.g, bottom.b) * bottom.a * (1 - top.a)) / a;
            return new Color(rgb.x, rgb.y, rgb.z, a);
        }
        static Color A(Color c, float a) { c.a *= a; return c; }

        // ── 9-slice panels ─────────────────────────────────────────────────
        static Texture2D Panel(int w, int h, float r, bool accent)
        {
            var c = new Canvas(w, h); float m = 6;
            c.Each((x, y) =>
            {
                float d = Box(x + .5f, y + .5f, w / 2f, h / 2f, w / 2f - m, h / 2f - m, r);
                float shadow = .35f * (1 - Smooth(-4, 14, Box(x + .5f, y - 5.5f, w / 2f, h / 2f, w / 2f - m, h / 2f - m, r)));
                var body = Lerp(C(26, 40, 54), NavyPanel, (y - m) / (h - 2 * m)); body.a = accent ? .96f : .88f;      // dark glass
                var rim = accent ? Amber : C(110, 150, 175);
                float rimW = accent ? 3f : 2f, rimK = Smooth(-rimW - 1, -rimW + .5f, d) * (accent ? 1f : .55f);
                var col = Lerp(body, rim, rimK);
                float top = Smooth(-14, -2, d) * (1 - Smooth(0, h * .35f, y - m)) * .10f;                              // glass sheen at the top
                col = Lerp(col, White, top);
                var o = Over(A(col, Cover(d)), A(Navy, shadow));
                if (accent) o = Over(o, A(Amber, .22f * (1 - Smooth(-1, 8, d)) * Smooth(-1, 1, d)));                    // soft glow outside the rim
                return o;
            });
            return c.ToTexture();
        }

        // ── buttons: vertical gradient, bevel, soft shadow ──────────────────
        static Texture2D Button(int w, int h, float r, Color top, Color bottom, Color labelTone)
        {
            var c = new Canvas(w, h); float mx = 14, mt = 10, mb = 22;                     // room for the shadow below
            float cx = w / 2f, cy = mt + (h - mt - mb) / 2f, hw = w / 2f - mx, hh = (h - mt - mb) / 2f;
            c.Each((x, y) =>
            {
                float d = Box(x + .5f, y + .5f, cx, cy, hw, hh, r);
                float shadow = .5f * (1 - Smooth(-6, 16, Box(x + .5f, y - 7.5f, cx, cy, hw, hh, r)));
                float t = Mathf.Clamp01((y - mt) / (h - mt - mb));
                var col = Lerp(top, bottom, Smooth(0, 1, t));
                col = Lerp(col, White, .38f * (1 - Smooth(-5, -1, -d) ) * (1 - Smooth(0, .45f, t)) * Smooth(-9, -2, d));  // top bevel highlight
                col = Lerp(col, Navy, .35f * Smooth(-6, -1, d) * Smooth(.55f, 1f, t));                                   // bottom bevel shade
                float inner = Smooth(-2.5f, -.5f, d);                                                                       // thin dark outline just inside the edge
                col = Lerp(col, Navy, .35f * inner * (1 - Smooth(-.5f, .5f, d)));
                return Over(A(col, Cover(d)), A(Navy, shadow));
            });
            return c.ToTexture();
        }

        static Texture2D Pill(int w, int h)
        {
            var c = new Canvas(w, h);
            c.Each((x, y) =>
            {
                float d = Box(x + .5f, y + .5f, w / 2f, h / 2f, w / 2f - 3, h / 2f - 3, h / 2f - 3);
                var col = Lerp(Lerp(Red, C(236, 80, 80), .35f), RedDark, Smooth(0, h, y));
                col = Lerp(col, White, .25f * (1 - Smooth(0, h * .5f, y)) * Smooth(-8, -2, d));
                col = Lerp(col, White, .8f * Smooth(-2.2f, -1f, d) * (1 - Smooth(-1f, 0f, d)));                      // white ring
                return A(col, Cover(d));
            });
            return c.ToTexture();
        }

        static Texture2D Bar(int w, int h, bool fill)
        {
            var c = new Canvas(w, h);
            c.Each((x, y) =>
            {
                float d = Box(x + .5f, y + .5f, w / 2f, h / 2f, w / 2f - 1, h / 2f - 1, h / 2f - 1);
                if (!fill)
                {
                    var col = Lerp(C(8, 13, 18), C(24, 36, 46), Smooth(0, h, y));
                    col = Lerp(col, C(110, 150, 175), .7f * Smooth(-2.5f, -1f, d) * (1 - Smooth(-1f, .3f, d)));
                    return A(col, Cover(d));
                }
                var f = Lerp(C(130, 224, 150), C(60, 150, 84), Smooth(0, h, y));
                f = Lerp(f, White, .4f * (1 - Smooth(0, h * .45f, y)) * Smooth(-8, -2, d));
                return A(f, Cover(d));
            });
            return c.ToTexture();
        }

        // ── currency icons (vector-style) ──────────────────────────────────
        static Texture2D IconCash(int s)
        {
            var c = new Canvas(s, s); float m = s / 2f;
            c.Each((x, y) =>
            {
                float dc = new Vector2(x + .5f - m, y + .5f - m).magnitude - (m - 6);
                var coin = Lerp(C(255, 214, 120), AmberDark, Smooth(0, s, y + (x * .3f)));
                coin = Lerp(coin, AmberDark, .8f * Smooth(-s * .09f, -s * .06f, dc) * (1 - Smooth(-s * .06f, -s * .04f, dc)));     // inner ring
                // "£" built from shapes: stem, top arc, base bar, cross bar
                float px = (x + .5f - m) / s, py = (y + .5f - m) / s;
                bool stem = Mathf.Abs(px + .02f) < .045f && py > -.2f && py < .22f;
                bool arc = new Vector2(px + .02f + .09f, py + .2f).magnitude is float rr && rr > .09f && rr < .14f && py < -.14f && px < .1f;
                bool bar = py > .17f && py < .25f && px > -.17f && px < .17f;
                bool cross = py > -.03f && py < .03f && px > -.14f && px < .08f;
                if (stem || arc || bar || cross) coin = Navy;
                return Over(A(coin, Cover(dc)), A(Navy, .35f * (1 - Smooth(-3, 9, dc + (y - m > 0 ? 0 : 99)))));
            });
            return c.ToTexture();
        }

        static Texture2D IconGems(int s)
        {
            var c = new Canvas(s, s);
            c.Each((x, y) =>
            {
                float px = (x + .5f) / s, py = (y + .5f) / s;                                          // 0..1, y down
                // diamond: top trapezoid (crown) + bottom triangle (pavilion)
                float crownTop = .22f, girdle = .42f, tip = .9f;
                float halfTop = .27f, halfMid = .42f;
                float d;
                if (py < crownTop || py > tip) d = 1;
                else if (py <= girdle) { float k = (py - crownTop) / (girdle - crownTop); float half = Mathf.Lerp(halfTop, halfMid, k); d = Mathf.Abs(px - .5f) - half; }
                else { float k = (py - girdle) / (tip - girdle); float half = Mathf.Lerp(halfMid, 0, k); d = Mathf.Abs(px - .5f) - half; }
                float cover = 1f - Smooth(-.004f, .004f, d);
                if (py < crownTop || py > tip) cover = 0;
                var col = Lerp(C(120, 235, 245), C(30, 140, 200), Smooth(.2f, .9f, py));
                // facets: darker/lighter wedges
                if (py > girdle) { float f = Mathf.Abs(px - .5f); col = Lerp(col, C(20, 90, 150), .45f * Smooth(.0f, .22f, f)); }
                else { float f = (px - .5f); col = Lerp(col, White, .35f * Smooth(.02f, -.1f, f) * (1 - Smooth(.2f, .42f, py))); }
                float edge = Smooth(-.02f, -.006f, d) * (1 - Smooth(-.006f, .004f, d)); col = Lerp(col, White, .7f * edge);
                if (Mathf.Abs(py - girdle) < .008f && cover > 0) col = Lerp(col, White, .6f);
                return A(col, cover);
            });
            return c.ToTexture();
        }

        static Texture2D IconSupplies(int s)
        {
            var c = new Canvas(s, s);
            c.Each((x, y) =>
            {
                float d = Box(x + .5f, y + .5f, s / 2f, s / 2f + 3, s * .34f, s * .30f, 8);
                var col = Lerp(C(205, 150, 80), C(130, 84, 36), Smooth(s * .25f, s * .8f, y));
                float px = (x + .5f) / s, py = (y + .5f) / s;
                bool slat = Mathf.Abs(py - .5f) < .04f || (Mathf.Abs(px - .5f) < .04f);
                bool strap = Mathf.Abs(px - .5f) < .07f && py > .22f && py < .78f;
                if (slat) col = Lerp(col, C(96, 60, 24), .85f);
                if (strap && !slat) col = Lerp(col, C(236, 200, 120), .45f);
                col = Lerp(col, Navy, .55f * Smooth(-2.5f, -.8f, d) * (1 - Smooth(-.8f, .3f, d)));
                return A(col, Cover(d));
            });
            return c.ToTexture();
        }

        static Texture2D IconIntel(int s)
        {
            var c = new Canvas(s, s);
            c.Each((x, y) =>
            {
                var p = new Vector2(x + .5f, y + .5f); var lens = new Vector2(s * .42f, s * .42f); float R = s * .26f;
                float dl = (p - lens).magnitude - R;
                // handle: capsule from lens edge toward bottom-right
                Vector2 a = lens + new Vector2(1, 1).normalized * R * .95f, b = new Vector2(s * .84f, s * .84f);
                Vector2 pa = p - a, ba = b - a; float hh = Mathf.Clamp01(Vector2.Dot(pa, ba) / ba.sqrMagnitude);
                float dh = (pa - ba * hh).magnitude - s * .055f;
                var col = Color.clear;
                float ring = Cover(Mathf.Abs(dl) - s * .045f);                 // lens ring
                float glass = Cover(dl + s * .045f) * .30f;                     // tinted glass
                col = Over(A(Teal, glass), col);
                col = Over(A(Lerp(C(235, 240, 244), C(150, 175, 190), Smooth(0, s, y)), ring), col);
                col = Over(A(Lerp(C(255, 214, 120), AmberDark, Smooth(s * .5f, s * .9f, y)), Cover(dh)), col);
                float spec = Cover((p - (lens + new Vector2(-R * .35f, -R * .35f))).magnitude - R * .16f) * .55f;       // glint
                return Over(A(White, spec), col);
            });
            return c.ToTexture();
        }

        static Texture2D Vignette(int s)
        {
            var c = new Canvas(s, s);
            c.Each((x, y) =>
            {
                float nx = (x + .5f) / s * 2 - 1, ny = (y + .5f) / s * 2 - 1;
                float d = Mathf.Sqrt(nx * nx + ny * ny) / 1.4142f;
                float a = Smooth(.45f, 1f, d); a *= a * .85f;
                return new Color(Navy.r, Navy.g, Navy.b, a);
            });
            return c.ToTexture();
        }
    }
}
#endif
