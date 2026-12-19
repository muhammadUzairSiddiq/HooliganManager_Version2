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
            theme.buttonPrimary = Save("btn_primary", Button(512, 160, 0, Lerp(Amber, C(255, 226, 140), .6f), AmberDark, Navy), 56, 70, 56, 52);
            theme.buttonSecondary = Save("btn_secondary", Button(512, 160, 0, NavyLight, C(14, 22, 30), White), 56, 70, 56, 52);
            theme.buttonDanger = Save("btn_danger", Button(512, 160, 0, C(226, 70, 74), RedDark, White), 56, 70, 56, 52);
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
            public void Each(Func<float, float, Color> f)
            {   // 4x4 supersampling, premultiplied average
                const int N = 4; float inv = 1f / (N * N);
                for (int y = 0; y < h; y++) for (int x = 0; x < w; x++)
                {
                    float r = 0, g = 0, b = 0, a = 0;
                    for (int j = 0; j < N; j++) for (int i = 0; i < N; i++)
                    {
                        var c = f(x + (i + .5f) / N, y + (j + .5f) / N);
                        r += c.r * c.a; g += c.g * c.a; b += c.b * c.a; a += c.a;
                    }
                    a *= inv; this[x, y] = a <= 0 ? Color.clear : new Color(r * inv / a, g * inv / a, b * inv / a, a);
                }
            }
        }

        static Color Lerp(Color a, Color b, float t) => Color.Lerp(a, b, Mathf.Clamp01(t));
        static float Smooth(float a, float b, float x) { float t = Mathf.Clamp01((x - a) / (b - a)); return t * t * (3 - 2 * t); }
        /// <summary>Signed distance to a rounded box centred at (cx,cy): negative inside.</summary>
        static float Box(float x, float y, float cx, float cy, float hw, float hh, float r)
        {
            float qx = Mathf.Abs(x - cx) - (hw - r), qy = Mathf.Abs(y - cy) - (hh - r);
            return new Vector2(Mathf.Max(qx, 0), Mathf.Max(qy, 0)).magnitude + Mathf.Min(Mathf.Max(qx, qy), 0) - r;
        }
        static float Cover(float d) => 1f - Smooth(-.4f, .4f, d);                 // anti-aliased edge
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
                float d = Box(x, y, w / 2f, h / 2f, w / 2f - m, h / 2f - m, r);
                float shadow = .35f * (1 - Smooth(-4, 14, Box(x, y - 6f, w / 2f, h / 2f, w / 2f - m, h / 2f - m, r)));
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
        static Texture2D Button(int w, int h, float unusedRadius, Color top, Color bottom, Color labelTone)
        {
            var c = new Canvas(w, h); float mx = 20, mt = 12, mb = 32;                      // room for the soft shadow below
            float bodyH = h - mt - mb, r = bodyH * .18f;                                    // ~18% of the height: rounded rectangle, not a pill
            float cx = w / 2f, cy = mt + bodyH / 2f, hw = w / 2f - mx, hh = bodyH / 2f;
            var rimDark = Lerp(bottom, Navy, .55f);
            c.Each((x, y) =>
            {
                float d = Box(x, y, cx, cy, hw, hh, r);
                float t = Mathf.Clamp01((y - mt) / bodyH);
                // soft drop shadow: two blurred layers, offset down
                float sh1 = .38f * (1 - Smooth(-8, 20, Box(x, y - 9f, cx, cy, hw, hh, r)));
                float sh2 = .30f * (1 - Smooth(-2, 7, Box(x, y - 4f, cx, cy, hw, hh, r)));
                // vertical gradient (lighter top -> darker bottom) with a gentle mid curve
                var col = Lerp(top, bottom, Smooth(0f, 1f, t * .9f + .05f));
                // glossy sheen over the upper half, fading out
                col = Lerp(col, White, .14f * (1 - Smooth(.05f, .52f, t)) * Smooth(-1f, -9f, d));
                // subtle bevel: lighter top-left lip, darker lower lip
                col = Lerp(col, White, .22f * (1 - Smooth(.0f, .22f, t)) * Smooth(-10, -3, d));
                col = Lerp(col, Navy, .26f * Smooth(.62f, 1f, t) * Smooth(-12, -3, d));
                // 1-2 px inner highlight at the top edge
                float topLine = Smooth(-3.2f, -1.2f, d) * (1 - Smooth(-1.2f, -.2f, d)) * (1 - Smooth(.0f, .30f, t));
                col = Lerp(col, White, .70f * topLine);
                // dark inner rim, strongest at the bottom
                float innerRim = Smooth(-4.5f, -1.5f, d) * (1 - Smooth(-1.5f, -.3f, d));
                col = Lerp(col, rimDark, innerRim * Mathf.Lerp(.18f, .85f, Smooth(.35f, 1f, t)));
                // crisp outer outline
                float outline = Smooth(-1.6f, -.4f, d);
                col = Lerp(col, Navy, .55f * outline);
                return Over(A(col, Cover(d)), A(Navy, Mathf.Clamp01(sh1 + sh2)));
            });
            return c.ToTexture();
        }

        static Texture2D Pill(int w, int h)
        {
            var c = new Canvas(w, h);
            c.Each((x, y) =>
            {
                float d = Box(x, y, w / 2f, h / 2f, w / 2f - 3, h / 2f - 3, h / 2f - 3);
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
                float d = Box(x, y, w / 2f, h / 2f, w / 2f - 1, h / 2f - 1, h / 2f - 1);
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
        {   // banknote stack: three offset rounded notes (green tones), inner border line, centre circle emblem
            var c = new Canvas(s, s);
            var darks = new[] { C(34, 92, 58), C(44, 118, 72), C(58, 150, 88) };
            var lights = new[] { C(72, 160, 104), C(92, 190, 122), C(132, 224, 150) };
            var centres = new[] { new Vector2(s * .44f, s * .36f), new Vector2(s * .50f, s * .46f), new Vector2(s * .56f, s * .58f) };   // back -> front
            var angles = new[] { -10f, -3f, 5f };
            float nw = s * .34f, nh = s * .20f, nr = s * .045f;
            c.Each((x, y) =>
            {
                var p = new Vector2(x, y);
                // soft shadow under the whole stack
                float shadow = 0;
                for (int i = 0; i < 3; i++) shadow = Mathf.Max(shadow, .30f * (1 - Smooth(-3, 9, Box(x, y - s * .04f, centres[i].x, centres[i].y, nw, nh, nr))));
                var col = Color.clear;
                for (int i = 0; i < 3; i++)
                {
                    float a = angles[i] * Mathf.Deg2Rad; float ca = Mathf.Cos(a), sa = Mathf.Sin(a);
                    var q = p - centres[i]; var l = new Vector2(q.x * ca + q.y * sa, -q.x * sa + q.y * ca);   // note-local coords
                    float d = Box(l.x, l.y, 0, 0, nw, nh, nr);
                    float t = Mathf.Clamp01((l.y + nh) / (2 * nh));
                    var body = Lerp(lights[i], darks[i], Smooth(0, 1, t));
                    // inner border line
                    float inset = s * .035f, dl = Mathf.Abs(Box(l.x, l.y, 0, 0, nw - inset, nh - inset, nr * .6f)) - s * .006f;
                    body = Lerp(body, Lerp(lights[i], White, .5f), .8f * (1 - Smooth(-.4f, .6f, dl)));
                    // centre circle emblem: ring + disc + tiny dot
                    float rr = l.magnitude;
                    float ring = 1 - Smooth(-.4f, .6f, Mathf.Abs(rr - nh * .52f) - s * .008f);
                    float disc = 1 - Smooth(-.4f, .6f, rr - nh * .38f);
                    body = Lerp(body, Lerp(lights[i], White, .55f), .85f * ring);
                    body = Lerp(body, Lerp(darks[i], Navy, .15f), .55f * disc);
                    body = Lerp(body, Lerp(lights[i], White, .6f), .85f * (1 - Smooth(-.4f, .6f, rr - nh * .10f)));
                    // outer outline + top highlight
                    body = Lerp(body, Navy, .55f * Smooth(-1.8f, -.4f, d));
                    body = Lerp(body, White, .30f * (1 - Smooth(0, .18f, t)) * Smooth(-5, -2, d));
                    col = Over(A(body, Cover(d)), col);
                }
                return Over(col, A(Navy, shadow));
            });
            return c.ToTexture();
        }

        static Texture2D IconGems(int s)
        {
            var c = new Canvas(s, s);
            c.Each((x, y) =>
            {
                float px = (x) / s, py = (y) / s;                                          // 0..1, y down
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
                float d = Box(x, y, s / 2f, s / 2f + 3, s * .34f, s * .30f, 8);
                var col = Lerp(C(205, 150, 80), C(130, 84, 36), Smooth(s * .25f, s * .8f, y));
                float px = (x) / s, py = (y) / s;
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
                var p = new Vector2(x, y); var lens = new Vector2(s * .42f, s * .42f); float R = s * .26f;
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
                float nx = (x) / s * 2 - 1, ny = (y) / s * 2 - 1;
                float d = Mathf.Sqrt(nx * nx + ny * ny) / 1.4142f;
                float a = Smooth(.45f, 1f, d); a *= a * .85f;
                return new Color(Navy.r, Navy.g, Navy.b, a);
            });
            return c.ToTexture();
        }
    }
}
#endif
