using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace HooliganManager.UIKit.Wp15
{
    /// <summary>
    /// 23 Dec HUD pass 2: the old gameplay screen UI (top bar, Selected Squad, Event Feed, minimap frame, objectives rail,
    /// Police roster) keeps its layout but takes the WP15 look: Barlow Condensed / Barlow on every label, metal panel
    /// (sliced, hatch, corner brackets) on flat boxes, pill caps on flat buttons. Runs on build and then once a second
    /// for rows added later (no allocation per frame: cached lists, a skinned-set of instance ids).
    /// Everything already made by the WP15 kit (TMP using a Barlow asset, sprites from the atlas) is left alone.
    /// </summary>
    public sealed class Wp15HudSkin : MonoBehaviour
    {
        static Font legacyDisplay, legacyBody; static bool loaded;
        readonly HashSet<Graphic> done = new HashSet<Graphic>();
        readonly List<Graphic> graphics = new List<Graphic>(256);
        float next;

        /// <summary>Skins <paramref name="root"/> now and keeps watching it. Safe to call twice.</summary>
        public static Wp15HudSkin Attach(Transform root)
        {
            if (!root || !Wp15SimpleHud.Enabled) return null;
            var s = root.GetComponent<Wp15HudSkin>(); if (!s) s = root.gameObject.AddComponent<Wp15HudSkin>();
            s.Scan(); return s;
        }

        void Update()
        {
            if (Time.unscaledTime < next) return;
            next = Time.unscaledTime + 1f;
            Scan();
        }

        static void Load()
        {
            if (loaded) return; loaded = true;
            legacyDisplay = Resources.Load<Font>("BarlowCondensed-Bold");
            legacyBody = Resources.Load<Font>("Barlow-Medium");
        }

        void Scan()
        {
            Load();
            GetComponentsInChildren(true, graphics);
            for (int i = 0; i < graphics.Count; i++)
            {
                var g = graphics[i];
                if (!g || !done.Add(g)) continue;
                switch (g)
                {
                    case TextMeshProUGUI t: Skin(t); break;
                    case Text t: Skin(t); break;
                    case Image img: Skin(img); break;
                }
            }
        }

        static bool IsBarlow(TMP_FontAsset f) => f && (f == Wp15Fonts.Display || f == Wp15Fonts.Body);

        static void Skin(TextMeshProUGUI t)
        {
            if (IsBarlow(t.font) || !Wp15Fonts.Display) return;
            bool display = t.fontSize >= 22 || (t.fontStyle & FontStyles.Bold) != 0 || (t.fontStyle & FontStyles.UpperCase) != 0;
            t.font = display ? Wp15Fonts.Display : Wp15Fonts.Body;
            t.fontSharedMaterial = display && t.fontSize >= 24 && Wp15Fonts.DisplayFx ? Wp15Fonts.DisplayFx : t.font.material;
            t.fontStyle &= ~FontStyles.Bold;   // Barlow Condensed Bold is already heavy: no faux bold
            if (display) t.characterSpacing = Mathf.Max(t.characterSpacing, 2f);
            if (display && t.fontSize >= 24) Wp15Style.Title(t, HooliganManager.NewCity.Police.PoliceMode.Active);   // 24 Dec flair: Title preset on the old HUD labels too
        }

        static void Skin(Text t)
        {
            var f = t.fontSize >= 22 || t.fontStyle == FontStyle.Bold ? legacyDisplay : legacyBody;
            if (!f || t.font == legacyDisplay || t.font == legacyBody) return;
            t.font = f; if (t.fontStyle == FontStyle.Bold) t.fontStyle = FontStyle.Normal;
        }

        static void Skin(Image img)
        {
            // only flat boxes: no sprite (or Unity's default UI sprites), not a fill / meter, visible, big enough to be a panel or button
            if (img.type == Image.Type.Filled || img.color.a < .25f) return;
            var sp = img.sprite;
            if (sp && sp.name != "UISprite" && sp.name != "Background" && sp.name != "InputFieldBackground") return;
            var r = img.rectTransform.rect; float w = r.width, h = r.height;
            if (w < 40 || h < 24) return;   // bars, rules, dots and icons stay as they are
            bool button = img.GetComponent<Selectable>();
            if (button && w <= 240 && h <= 96)   // list rows (crew, teams) are wider: they get the panel look below
            {
                img.sprite = Wp15Atlas.Get("pill"); img.type = Image.Type.Sliced; img.pixelsPerUnitMultiplier = 1f;
                return;
            }
            if (w < 120 || h < 40) return;
            // panel: dark ink tint kept (the old colours carry meaning: amber heat, red alerts), metal frame and hatch on top
            img.sprite = Wp15Atlas.Get("panel"); img.type = Image.Type.Sliced;
            var c = img.color; img.color = new Color(Mathf.Lerp(c.r, 1f, .55f), Mathf.Lerp(c.g, 1f, .55f), Mathf.Lerp(c.b, 1f, .55f), Mathf.Max(c.a, .92f));
            if (!img.transform.Find("Hatch") && img.GetComponentsInChildren<Graphic>(true).Length > 1)
            {
                var hatch = Wp15Ui.Image("Hatch", img.transform, Wp15Atlas.Get("hatch"), new Color(1, 1, 1, .5f));
                hatch.type = Image.Type.Tiled; Wp15Ui.Fill(hatch.rectTransform, 2, 2, 2, 2); hatch.transform.SetAsFirstSibling();
            }
            if (w >= 260 && h >= 140) Wp15Premium.Brackets((RectTransform)img.transform, new Color(Wp15Theme.Current.steelHi.r, Wp15Theme.Current.steelHi.g, Wp15Theme.Current.steelHi.b, .5f));
            var o = img.GetComponent<Outline>(); if (o) o.effectColor = new Color(Wp15Theme.Current.steelHi.r, Wp15Theme.Current.steelHi.g, Wp15Theme.Current.steelHi.b, .35f);
        }
    }
}
