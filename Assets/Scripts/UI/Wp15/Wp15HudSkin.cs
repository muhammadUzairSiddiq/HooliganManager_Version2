using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace HooliganManager.UIKit.Wp15
{
    /// <summary>
    /// 23 Dec HUD pass 2: the old gameplay screen UI (top bar, Selected Squad, Event Feed, minimap frame, objectives rail,
    /// Police roster) keeps its layout but takes the WP15 look. 24 Dec theme "Floodlit Night": Lilita / Barlow on every label, navy
    /// glass on flat boxes (glass rows for list rows, a tint kept where the colour means something), glass or kit 3D faces on buttons. Runs on build and then once a second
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

        int seen = -1;
        void LateUpdate()
        {   // 25 Dec: anything the old builder made this frame is dressed before it is drawn
            if (Time.unscaledTime < next && seen == LandscapeUI.Version) return;
            next = Time.unscaledTime + 1f;
            Scan();
        }

        // 25 Dec (developer: "the old UI still opens from a button"): the old art itself. A panel or button that shows one of these sprites, whenever it
        // gets it (selected tabs swap sprites), is changed to the WP15 face with the same meaning.
        static Sprite oldPanel, oldCard, oldRed, oldGreen, oldDark, oldOutline; static bool artLoaded;
        static bool OldArt(Sprite s, out Wp15Accent role, out bool button)
        {
            role = Wp15Accent.Steel; button = false; if (!s) return false;
            if (!artLoaded && LandscapeTheme.Current) { artLoaded = true; var t = LandscapeTheme.Current; oldPanel = t.panel; oldCard = t.card; oldRed = t.redButton; oldGreen = t.greenButton; oldDark = t.darkButton; oldOutline = t.outlineButton; }
            if (s == oldPanel || s == oldCard || s.texture && s.texture.name == "TacticalPanel") return true;
            button = true;
            if (s == oldRed) { role = Wp15Accent.Rival; return true; }
            if (s == oldGreen) { role = Wp15Accent.Firm; return true; }
            if (s == oldOutline) { role = Wp15Accent.Police; return true; }
            return s == oldDark;
        }
        static bool OnSheet(Transform t) { for (var p = t.parent; p; p = p.parent) { var i = p.GetComponent<Image>(); if (i && i.sprite && i.color.a > .3f) return true; } return false; }
        static void Redress(Image img, Wp15Accent role, bool button)
        {
            var r = img.rectTransform.rect; float w = r.width, h = r.height;
            if (button && img.GetComponent<Selectable>()) { KitButton(img, Mathf.Max(24f, h), role); return; }
            if (w >= 1300 && h >= 760 && !Wp15Glass.Available) return;
            img.color = new Color(.05f, .08f, .12f, .96f); Glass(img, w, h); if (img.sprite == Wp15Glass.Row) { img.sprite = Wp15Glass.Panel(HooliganManager.NewCity.Police.PoliceMode.Active); img.pixelsPerUnitMultiplier = Mathf.Clamp(150f / Mathf.Max(40f, h), 1f, 3f); img.color = Color.white; }   // a bar of its own (pinned lad): the clear list-row glass would leave its text on the bare street
        }

        static void Load()
        {
            if (loaded) return; loaded = true;
            legacyDisplay = Resources.Load<Font>("LilitaOne-Regular") ?? Resources.Load<Font>("BarlowCondensed-Bold");   // 24 Dec theme: Lilita display
            legacyBody = Resources.Load<Font>("Barlow-Medium");
        }

        void Scan()
        {
            Load();
            seen = LandscapeUI.Version; GetComponentsInChildren(true, graphics);
            for (int i = 0; i < graphics.Count; i++)
            {
                var g = graphics[i];
                if (!g) continue;
                if (g is Image old && OldArt(old.sprite, out var oldRole, out bool oldButton)) { Redress(old, oldRole, oldButton); done.Add(g); continue; }
                if (!done.Add(g)) continue;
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
            if (display) t.characterSpacing = Wp15Fonts.DisplayIsLilita ? .5f : Mathf.Max(t.characterSpacing, 2f);   // 24 Dec theme: Lilita needs no tracking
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
            if (img.GetComponentInParent<Wp15PortraitFrame>(true)) return;   // portrait frame parts are styled already
            var sp = img.sprite;
            if (sp && sp.name != "UISprite" && sp.name != "Background" && sp.name != "InputFieldBackground") return;
            var r = img.rectTransform.rect; float w = r.width, h = r.height;
            if (w < 40 || h < 24) return;   // bars, rules, dots and icons stay as they are
            if (img.name == "Dim" || img.name.EndsWith("Background") || (w >= 1300 && h >= 760)) return;   // 24 Dec: full-screen dims / backdrops are not panels
            bool button = img.GetComponent<Selectable>();
            if (button && h <= 96 && (w <= 240 || w <= 700 && PlainButton(img)))   // list rows (crew, teams) are wider: they get the panel look below
            {
                if (Wp15Style.Enabled && Wp15StyleAtlas.Get("btnBody")) { KitButton(img, h); return; }
                img.sprite = Wp15Atlas.Get("pill"); img.type = Image.Type.Sliced; img.pixelsPerUnitMultiplier = 1f;
                return;
            }
            if (w < 120 || h < 40) return;
            if (Wp15Glass.Available) { Glass(img, w, h); return; }   // 24 Dec theme "Floodlit Night": navy glass like the menus
            // panel: dark ink tint kept (the old colours carry meaning: amber heat, red alerts), metal frame and hatch on top
            img.sprite = Wp15Icons3D.Panel ?? Wp15Atlas.Get("panel"); img.type = Image.Type.Sliced;   // 24 Dec kit frame
            var c = img.color; img.color = new Color(Mathf.Lerp(c.r, 1f, .55f), Mathf.Lerp(c.g, 1f, .55f), Mathf.Lerp(c.b, 1f, .55f), Mathf.Max(c.a, .92f));
            if (!img.transform.Find("Hatch") && img.GetComponentsInChildren<Graphic>(true).Length > 1)
            {
                var hatch = Wp15Ui.Image("Hatch", img.transform, Wp15Atlas.Get("hatch"), new Color(1, 1, 1, .5f));
                hatch.type = Image.Type.Tiled; Wp15Ui.Fill(hatch.rectTransform, 2, 2, 2, 2); hatch.transform.SetAsFirstSibling();
            }
            if (w >= 260 && h >= 140) Wp15Premium.Brackets((RectTransform)img.transform, new Color(Wp15Theme.Current.steelHi.r, Wp15Theme.Current.steelHi.g, Wp15Theme.Current.steelHi.b, .5f));
            var o = img.GetComponent<Outline>(); if (o) o.effectColor = new Color(Wp15Theme.Current.steelHi.r, Wp15Theme.Current.steelHi.g, Wp15Theme.Current.steelHi.b, .35f);
        }

        /// <summary>24 Dec theme: a flat HUD box becomes navy glass (panel or, for list rows, a light glass row). A strongly coloured box
        /// (amber heat, red alert, team colour) keeps a tint of its colour so the meaning stays.</summary>
        static void Glass(Image img, float w, float h)
        {
            var c = img.color; Color.RGBToHSV(c, out _, out float sat, out float val);
            bool meaning = sat > .35f && val > .3f;
            bool row = h <= 90f && w > h * 2.2f && OnSheet(img.transform);   // a bar of its own (pinned lad) needs a real plate
            img.sprite = row ? Wp15Glass.Row : Wp15Glass.Panel(HooliganManager.NewCity.Police.PoliceMode.Active); img.type = Image.Type.Sliced;
            img.pixelsPerUnitMultiplier = row ? 1f : Mathf.Clamp(150f / Mathf.Max(60f, Mathf.Min(w, h)), 1f, 2.4f);
            img.color = row ? (meaning ? new Color(c.r, c.g, c.b, .35f) : new Color(1, 1, 1, .07f)) : meaning ? Color.Lerp(Color.white, new Color(c.r, c.g, c.b, 1f), .35f) : Color.white;
            var o = img.GetComponent<Outline>(); if (o) o.enabled = false;
            if (!row && w >= 480f && h >= 280f && !img.transform.Find("SheetBacking"))
            {   // 25 Dec: a sheet over another sheet (Sound over Pause) must not let the one behind show through its glass
                var back = Wp15Ui.Image("SheetBacking", img.transform, img.sprite, Color.white); back.type = Image.Type.Sliced; back.pixelsPerUnitMultiplier = img.pixelsPerUnitMultiplier; back.raycastTarget = false;   // the same glass twice: 98 % solid, same look
                Wp15Ui.Fill(back.rectTransform); back.transform.SetAsFirstSibling(); back.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            }
        }

        /// <summary>24 Dec button kit: an old flat HUD button joins the one button family (bevelled face, gloss, dark depth under it,
        /// press sink). Its colour keeps its meaning, snapped to the kit roles: green confirm, blue secondary, red danger, gold premium,
        /// grey neutral.</summary>
        public static void KitButton(Image img, float h) => KitButton(img, h, Role(img.color));
        /// <summary>A button of the old builder that carries only its caption (not a list row with a face or a price).</summary>
        static bool PlainButton(Image img)
        {
            int texts = 0;
            foreach (Transform c in img.transform) { if (c.name is "Shine" or "SelectedGlow" or "ResponseRim" or "KitGloss") continue; if (c.GetComponent<TMP_Text>()) texts++; else return false; }
            return texts == 1;
        }
        public static void KitButton(Image img, float h, Wp15Accent role)
        {
            if (role == Wp15Accent.Steel && Wp15Glass.Round)
            {   // 24 Dec theme: neutral buttons are glass, like the menu's round buttons
                img.sprite = Wp15Glass.Round; img.type = Image.Type.Sliced; img.pixelsPerUnitMultiplier = Mathf.Clamp(110f / Mathf.Max(40f, h), .8f, 2.4f); img.color = Color.white;
                var drop = img.GetComponent<Shadow>(); if (!drop) drop = img.gameObject.AddComponent<Shadow>(); drop.effectColor = new Color(0, 0, 0, .55f); drop.effectDistance = new Vector2(0, -6);
                if (!img.GetComponent<KitPress>()) img.gameObject.AddComponent<KitPress>();
                foreach (var t in img.GetComponentsInChildren<TextMeshProUGUI>(true)) t.color = Color.white;
                foreach (var t in img.GetComponentsInChildren<Text>(true)) t.color = Color.white;
                return;
            }
            float ppu = Mathf.Clamp(100f / Mathf.Max(40f, h), .7f, 2.2f);
            img.sprite = Wp15StyleAtlas.Get("btnBody"); img.type = Image.Type.Sliced; img.pixelsPerUnitMultiplier = ppu;
            img.color = Wp15Style.Face(role);
            var depth = img.GetComponent<Shadow>(); if (!depth) depth = img.gameObject.AddComponent<Shadow>();
            depth.effectColor = Wp15Style.Base(role); depth.effectDistance = new Vector2(0, -6); depth.useGraphicAlpha = true;
            if (!img.transform.Find("KitGloss"))
            {
                var gloss = Wp15Ui.Image("KitGloss", img.transform, Wp15StyleAtlas.Get("btnGloss"), new Color(1, 1, 1, .85f));
                gloss.type = Image.Type.Sliced; gloss.pixelsPerUnitMultiplier = ppu; gloss.raycastTarget = false;
                Wp15Ui.Fill(gloss.rectTransform); gloss.transform.SetAsFirstSibling();
            }
            if (!img.GetComponent<KitPress>()) img.gameObject.AddComponent<KitPress>();
            foreach (var t in img.GetComponentsInChildren<TextMeshProUGUI>(true)) { t.color = Color.white; if (Wp15Fonts.DisplayFx) { t.font = Wp15Fonts.Display; t.fontSharedMaterial = Wp15Fonts.DisplayFx; } }
            foreach (var t in img.GetComponentsInChildren<Text>(true)) { t.color = Color.white; if (!t.GetComponent<Outline>()) { var o = t.gameObject.AddComponent<Outline>(); o.effectColor = new Color(0, 0, 0, .75f); o.effectDistance = new Vector2(2, -2); } }
        }

        static Wp15Accent Role(Color c)
        {
            Color.RGBToHSV(c, out float hue, out float sat, out float val);
            if (sat < .25f || val < .2f) return Wp15Accent.Steel;
            if (hue < .05f || hue > .92f) return Wp15Accent.Rival;
            if (hue < .19f) return Wp15Accent.Reward;
            if (hue < .47f) return Wp15Accent.Firm;
            if (hue < .75f) return Wp15Accent.Police;
            return Wp15Accent.Steel;
        }

        /// <summary>Press feel for skinned old buttons: children drop 5 px while held, squash + bounce and locked shake via Wp15Motion (the shared Wp15Button feel), no allocation.</summary>
        sealed class KitPress : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
        {
            bool down;
            public void OnPointerDown(PointerEventData e)
            {   // 24 Dec motion pass: same feel as Wp15Button: locked = shake + buzz, else sink + squash 0.92, release bounces 1.05 -> 1
                var s = GetComponent<Selectable>();
                if (s && !s.IsInteractable()) { Wp15Motion.Shake((RectTransform)transform, 6f); Wp15Sfx.Error(); return; }
                Shift(-5f); down = true; Wp15Motion.Press((RectTransform)transform, true);
            }
            public void OnPointerUp(PointerEventData e) => Up();
            public void OnPointerExit(PointerEventData e) => Up();
            void OnDisable() => Up();
            void Up() { if (!down) return; down = false; Shift(5f); if (isActiveAndEnabled) Wp15Motion.Press((RectTransform)transform, false); else transform.localScale = Vector3.one; }
            void Shift(float dy) { for (int i = 0; i < transform.childCount; i++) if (transform.GetChild(i) is RectTransform r) r.anchoredPosition += new Vector2(0, dy); }
        }
    }
}
