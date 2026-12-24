using System;
using TMPro;
using UnityEngine;

namespace HooliganManager.UIKit.Wp15
{
    /// <summary>
    /// 24 Dec flair pass (developer: "still basic, no shashka"): the shared WP15 style layer. Same layout, more finish.
    /// - Colour families for the chunky 3D buttons: green (go/confirm), red (attack/danger), blue (Police/info), gold (premium/shop),
    ///   steel (secondary). Each family = light face tint (gradient comes from the greyscale btnBody sprite) + dark base plate.
    /// - Team identity on the same components: Hooligan = green with gold trim, Police = blue with silver trim.
    /// - TMP presets: Title (Barlow Condensed Bold, white → pale gold vertical gradient, 0.25 dark outline, soft underlay shadow),
    ///   Number (same + count-up via Wp15Motion), Body (Barlow Medium, clean). Shared materials: one instance each, never per label.
    /// - Click SFX + haptic hooks for every Wp15Button (haptic rate-limited, Handheld.Vibrate only through SettingsService).
    /// </summary>
    public static class Wp15Style
    {
        public static bool Enabled => Wp15StyleAtlas.Available;

        // ---------- colour families ----------
        static readonly Color[] face =
        {
            Wp15Theme.Hex(0x3BDB78),   // Firm  = green
            Wp15Theme.Hex(0xFF4F59),   // Rival = red
            Wp15Theme.Hex(0x3F8DFF),   // Police = blue
            Wp15Theme.Hex(0xFFC53A),   // Reward = gold
            Wp15Theme.Hex(0x5F7B9C),   // Steel
        };
        static readonly Color[] baseDark =
        {
            Wp15Theme.Hex(0x0B5E2E), Wp15Theme.Hex(0x86141E), Wp15Theme.Hex(0x123C8E), Wp15Theme.Hex(0x8F5404), Wp15Theme.Hex(0x1A2636),
        };

        public static Color Face(Wp15Accent a) => face[(int)a];
        public static Color Base(Wp15Accent a) => baseDark[(int)a];

        /// <summary>Face/base for any colour (command tiles): face as given, base = 45 % of it.</summary>
        public static Color BaseOf(Color c) => new Color(c.r * .42f, c.g * .42f, c.b * .42f, 1f);

        // ---------- team identity ----------
        public static readonly Color HooliganTrim = Wp15Theme.Hex(0xFFD45E), PoliceTrim = Wp15Theme.Hex(0xD8E4F2);
        public static Color TeamFace(bool police) => police ? face[2] : face[0];
        public static Color TeamTrim(bool police) => police ? PoliceTrim : HooliganTrim;
        /// <summary>Dark team tint for tile base plates: deep green / deep blue.</summary>
        public static Color TeamBase(bool police) => police ? Wp15Theme.Hex(0x0F2E66) : Wp15Theme.Hex(0x0C3F24);

        static readonly VertexGradient goldTitle = new VertexGradient(Color.white, Color.white, Wp15Theme.Hex(0xFFE7A3), Wp15Theme.Hex(0xFFE7A3));
        static readonly VertexGradient silverTitle = new VertexGradient(Color.white, Color.white, Wp15Theme.Hex(0xCFDDF0), Wp15Theme.Hex(0xCFDDF0));

        // ---------- text presets ----------
        static Material titleFx, labelFx;

        /// <summary>Title / Number material: 0.25 dark outline + soft drop shadow (underlay).</summary>
        public static Material TitleFx => titleFx ? titleFx : titleFx = MakeFx("Wp15 Title FX", .14f, .75f);
        /// <summary>Smaller display labels (24–40 px): same look, thinner outline so counters stay open.</summary>
        public static Material LabelFx => labelFx ? labelFx : labelFx = MakeFx("Wp15 Label FX", .1f, .65f);

        static Material MakeFx(string name, float outline, float shadow)
        {
            var font = Wp15Fonts.Display; if (!font) return null;
            var m = new Material(font.material) { name = name };
            m.EnableKeyword("OUTLINE_ON"); m.SetFloat("_OutlineWidth", outline); m.SetColor("_OutlineColor", new Color(.03f, .05f, .08f, 1f));
            m.EnableKeyword("UNDERLAY_ON"); m.SetColor("_UnderlayColor", new Color(0, 0, 0, shadow));
            m.SetFloat("_UnderlayOffsetX", 0f); m.SetFloat("_UnderlayOffsetY", -.9f); m.SetFloat("_UnderlaySoftness", .2f); m.SetFloat("_UnderlayDilate", .2f);   // 24 Dec theme: straight-down hard-ish drop (CSS 0 2px 0)
            m.SetFloat("_FaceDilate", .05f);
            m.hideFlags |= HideFlags.DontUnloadUnusedAsset;
            return m;
        }

        /// <summary>Barlow Condensed title: outline + shadow material, white → pale gold (or silver for Police) when the text is white-ish.</summary>
        public static void Title(TMP_Text t, bool police = false)
        {
            if (!t || !Enabled) return;
            var fd = Wp15Fonts.Display; if (!fd || t.font != fd) return;
            var m = t.fontSize >= 40 ? TitleFx : LabelFx; if (m) t.fontSharedMaterial = m;
            Gradient(t, police);
        }

        /// <summary>Number preset: Title look; use Wp15Motion.CountUp / TryCountUp for the count.</summary>
        public static void Number(TMP_Text t, bool police = false) => Title(t, police);

        /// <summary>Body preset: Barlow Medium, default material, no gradient.</summary>
        public static void Body(TMP_Text t)
        {
            if (!t) return;
            var fb = Wp15Fonts.Body; if (fb && t.font != fb) t.font = fb;
            if (t.font) t.fontSharedMaterial = t.font.material;
            t.enableVertexGradient = false;
        }

        /// <summary>
        /// Vertical white → pale gold/silver gradient. TMP multiplies it with the text colour, so white text reads white → gold and
        /// coloured text (green score, red alert) keeps its colour with a slightly warmer, deeper bottom. Later colour changes stay valid.
        /// </summary>
        public static void Gradient(TMP_Text t, bool police = false)
        {
            if (!t) return;
            if (Wp15Glass.Available) { t.enableVertexGradient = false; return; }   // 24 Dec approved theme: plain white titles
            t.enableVertexGradient = true;
            t.colorGradient = police ? silverTitle : goldTitle;
        }

        // ---------- panel depth ----------

        /// <summary>
        /// Card/panel depth on top of the metal panel: bright top-edge light, soft inner shade at the bottom and a team-colour stripe
        /// along the bottom edge (Hooligan green / Police blue). Three static images, no update.
        /// </summary>
        public static void PanelDepth(RectTransform panel, float w, float h, bool police)
        {
            if (!panel || !Enabled) return;
            var top = Wp15Ui.Image("TopLight", panel, Wp15Atlas.Get("fadeV"), new Color(1f, 1f, 1f, .16f));
            var rt = top.rectTransform; rt.anchorMin = new Vector2(0, 1); rt.anchorMax = new Vector2(1, 1); rt.pivot = new Vector2(.5f, 1);
            rt.sizeDelta = new Vector2(-12, Mathf.Min(70f, h * .3f)); rt.anchoredPosition = new Vector2(0, -4); top.type = UnityEngine.UI.Image.Type.Simple; top.preserveAspect = false;
            var edge = Wp15Ui.Image("TopEdge", panel, null, new Color(1f, 1f, 1f, .32f)); Wp15Ui.FillWidth(edge.rectTransform, 14, 14, 3, 2);
            var shade = Wp15Ui.Image("BottomShade", panel, Wp15Atlas.Get("fadeV"), new Color(0f, 0f, 0f, .35f));
            var sr = shade.rectTransform; sr.anchorMin = new Vector2(0, 0); sr.anchorMax = new Vector2(1, 0); sr.pivot = new Vector2(.5f, .5f);
            float sh = Mathf.Min(80f, h * .35f); sr.sizeDelta = new Vector2(-8, sh); sr.anchoredPosition = new Vector2(0, sh * .5f + 4); sr.localScale = new Vector3(1, -1, 1);
            shade.type = UnityEngine.UI.Image.Type.Simple; shade.preserveAspect = false;
            var c = TeamFace(police); c.a = .85f;
            var stripe = Wp15Ui.Image("TeamStripe", panel, null, c);
            var st = stripe.rectTransform; st.anchorMin = new Vector2(0, 0); st.anchorMax = new Vector2(1, 0); st.pivot = new Vector2(.5f, 0);
            st.sizeDelta = new Vector2(-Mathf.Min(w * .5f, 160f), 4); st.anchoredPosition = new Vector2(0, 3);
            foreach (var g in new UnityEngine.UI.Graphic[] { top, edge, shade, stripe }) g.raycastTarget = false;
        }

        // ---------- feedback hooks ----------

        /// <summary>Click sound for every Wp15Button. Replace to route through another mixer; null = silent.</summary>
        public static Action<Wp15Button> ClickSfx = _ => GameAudio.Play("click");
        /// <summary>Haptic tick. Goes through SettingsService (player toggle, handheld only). Rate-limited to one per 0.25 s.</summary>
        public static Action Haptic = HooliganManager.Haptics.Medium;   // android-lane wrapper (VibrationEffect / UIImpactFeedback, player switch)
        static float lastHaptic = -1f;

        public static void Click(Wp15Button b)
        {
            try { ClickSfx?.Invoke(b); } catch (Exception e) { Debug.LogWarning("[WP15] click sfx: " + e.Message); }
            if (Time.unscaledTime - lastHaptic < .06f) return;
            lastHaptic = Time.unscaledTime;
            Haptic?.Invoke();
        }
    }
}
