using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace HooliganManager.UIKit.Wp15
{
    /// <summary>
    /// WP15 button: text button, icon button or command tile.
    /// 24 Dec flair pass (Wp15Style, wp15_style atlas): chunky 3D. The root image is the dark base plate (depth 6–8 px below the face);
    /// the face carries the colour family's vertical gradient (light top → saturated bottom), a 3 px dark outline, a 2 px light inner rim
    /// and a gloss on the top 40 %; labels use the Title preset (outline + drop shadow, white → pale gold). Press = the face sinks 6 px into
    /// the base, the button squashes to 0.96, both spring back with ease-out-back; tiles throw a ripple; click SFX + haptic go through
    /// Wp15Style hooks. Primary CTAs breathe slowly and get a shine sweep every 4 s.
    /// Without the style atlas the 23 Dec look (chamfered sprite + lip) is used unchanged.
    /// <c>body</c> is always the coloured face (callers tint it); <c>plate</c> is the base (null in the old look).
    /// </summary>
    [RequireComponent(typeof(RectTransform))]
    public sealed class Wp15Button : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        public Button button;
        public Image body, icon, ring, plate;
        public TextMeshProUGUI label;
        public RectTransform content;
        Color bodyColor, labelColor, iconColor, plateColor, rippleColor = Color.white; bool lastInteractable = true, pressed, selected, kindTile, styled, police;
        Sprite normalSprite, pressedSprite; Vector2 contentHome, faceHome; RectTransform face; Image gloss; float depth;
        Wp15Pulse ringPulse; float lastBodyAlpha = 1f; bool glassFace;

        public event Action Clicked;
        public bool Interactable { get => button && button.interactable; set { if (button) button.interactable = value; Refresh(); } }

        static Wp15Theme T => Wp15Theme.Current;

        void Hit()
        {
            button = gameObject.AddComponent<Button>();
            button.transition = Selectable.Transition.None; button.targetGraphic = plate ? plate : body;
            var nav = button.navigation; nav.mode = Navigation.Mode.None; button.navigation = nav;
            button.onClick.AddListener(OnClick);
        }

        /// <summary>Base plate on the root + face child (gradient body + gloss). Content goes under the face so it sinks with it.</summary>
        void Build3D(float height, float d, Color faceColor, Color baseColor, float glossAlpha = 1f, Sprite glass = null)
        {
            styled = true; depth = d;
            if (glass)
            {   // 24 Dec approved theme: navy glass face (gold / steel hairline) over a dark drop of the same shape; no gloss
                glassFace = true; float gm = Mathf.Clamp(96f / Mathf.Max(40f, height), .8f, 2f);
                plate = gameObject.AddComponent<Image>(); plate.sprite = glass; plate.type = Image.Type.Sliced; plate.pixelsPerUnitMultiplier = gm;
                plateColor = baseColor; plate.color = baseColor;
                var gdrop = gameObject.AddComponent<Shadow>(); gdrop.effectColor = new Color(0, 0, 0, .45f); gdrop.effectDistance = new Vector2(0, -8);
                body = Wp15Ui.Image("Face", transform, glass, faceColor); body.type = Image.Type.Sliced; body.pixelsPerUnitMultiplier = gm;
                face = body.rectTransform; Wp15Ui.Fill(face, 0, d, 0, 0); faceHome = face.anchoredPosition;
                bodyColor = faceColor; return;
            }
            float ppu = Mathf.Clamp(100f / Mathf.Max(40f, height), .7f, 2.2f);
            plate = gameObject.AddComponent<Image>(); plate.sprite = Wp15StyleAtlas.Get("btnBase"); plate.type = Image.Type.Sliced; plate.pixelsPerUnitMultiplier = ppu;
            plateColor = baseColor; plate.color = baseColor;
            var drop = gameObject.AddComponent<Shadow>(); drop.effectColor = new Color(0, 0, 0, .4f); drop.effectDistance = new Vector2(0, -5);
            body = Wp15Ui.Image("Face", transform, Wp15StyleAtlas.Get("btnBody"), faceColor);
            body.type = Image.Type.Sliced; body.pixelsPerUnitMultiplier = ppu;
            face = body.rectTransform; Wp15Ui.Fill(face, 0, d, 0, 0); faceHome = face.anchoredPosition;
            gloss = Wp15Ui.Image("Gloss", face, Wp15StyleAtlas.Get("btnGloss"), new Color(1, 1, 1, glossAlpha));
            gloss.type = Image.Type.Sliced; gloss.pixelsPerUnitMultiplier = ppu; Wp15Ui.Fill(gloss.rectTransform);
            bodyColor = faceColor;
        }

        public void Build(string text, string iconId, Wp15Accent accent, float fontSize, float height)
        {
            var rt = (RectTransform)transform;
            if (Wp15Style.Enabled)
            {
                if (accent == Wp15Accent.Steel && Wp15Glass.Round) Build3D(height, 6, Color.white, GlassDrop, 1f, Wp15Glass.Round);
                else Build3D(height, height >= 90 ? 8 : 6, Wp15Style.Face(accent), Wp15Style.Base(accent));
                police = accent == Wp15Accent.Police; rippleColor = Color.white;
                labelColor = Color.white; iconColor = Color.white;
                content = Wp15Ui.Rect("Content", face); Wp15Ui.Fill(content, 18, 2, 18, 0);
            }
            else
            {
                normalSprite = Wp15Atlas.Get("button"); pressedSprite = Wp15Atlas.Get("buttonPressed");
                body = gameObject.AddComponent<Image>(); body.sprite = normalSprite; body.type = Image.Type.Sliced;
                body.pixelsPerUnitMultiplier = 104f / height;
                var drop = gameObject.AddComponent<Shadow>(); drop.effectColor = new Color(0, 0, 0, .45f); drop.effectDistance = new Vector2(0, -7);
                SetAccent(accent);
                content = Wp15Ui.Rect("Content", rt); Wp15Ui.Fill(content, 18, 8, 18, 0);
            }
            Wp15Ui.Row(content, 14, TextAnchor.MiddleCenter);
            float inner = height - (styled ? depth : 0);
            if (!string.IsNullOrEmpty(iconId))
            {
                if (Wp15Glass.Available && (iconId == "plus" || iconId == "play"))
                {   // 24 Dec theme: "+" and "play" on labelled buttons are bold white glyphs like the currency pills (no medallion)
                    float g = inner * .42f;
                    icon = Wp15Ui.Image("Icon", content, null, Color.white); icon.enabled = false; Wp15Ui.Size(icon, g, g);
                    if (iconId == "plus") { Bar(g * .78f, g * .26f, 0, 0, 0, icon.transform); Bar(g * .78f, g * .26f, 0, 0, 90, icon.transform); }
                    else
                    {
                        var tri = Wp15Ui.Image("Glyph", icon.transform, Triangle, Color.white); tri.raycastTarget = false; Wp15Ui.Fill(tri.rectTransform);
                        var sh = tri.gameObject.AddComponent<Shadow>(); sh.effectColor = new Color(0, 0, 0, .45f); sh.effectDistance = new Vector2(0, -3);
                    }
                }
                else
                {
                icon = Wp15Ui.Image("Icon", content, IconSprite(iconId), iconColor);
                float s = inner * (styled ? .58f : .46f); Wp15Ui.Size(icon, s, s);
                icon.preserveAspect = true;
                }
            }
            if (!string.IsNullOrEmpty(text))
            {
                label = Wp15Ui.Text(content, text, Wp15Anchor.Center, 0, 0, 10, inner - 12, fontSize, labelColor, true, TextAlignmentOptions.Center);
                label.textWrappingMode = TextWrappingModes.NoWrap;
                float iconW = icon ? inner * (styled ? .58f : .46f) + 14 : 0;
                float w = Mathf.Min(label.GetPreferredValues(text, 4000, height).x + 6, rt.sizeDelta.x - 40 - iconW);
                Wp15Ui.Size(label, Mathf.Max(20, w), inner - 12);
                if (styled) Wp15Style.Title(label, police);
            }
            contentHome = content.anchoredPosition;
            Hit();
        }

        static Sprite triangle;
        /// <summary>A soft-edged white "play" triangle (generated once).</summary>
        static Sprite Triangle
        {
            get
            {
                if (triangle) return triangle;
                const int n = 64; var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { name = "Play glyph", wrapMode = TextureWrapMode.Clamp };
                var px = new Color[n * n]; Vector2 a = new Vector2(14, 6), b = new Vector2(14, 58), c = new Vector2(58, 32);
                for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
                {
                    var p = new Vector2(x + .5f, y + .5f);
                    float d = Mathf.Min(Edge(a, b, p), Mathf.Min(Edge(b, c, p), Edge(c, a, p)));   // distance inside the triangle
                    px[y * n + x] = new Color(1, 1, 1, Mathf.Clamp01(d + .5f));
                }
                tex.SetPixels(px); tex.Apply(false, true);
                return triangle = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(.5f, .5f), 100f);
            }
        }
        static float Edge(Vector2 a, Vector2 b, Vector2 p) { var e = b - a; return (e.x * (p.y - a.y) - e.y * (p.x - a.x)) / e.magnitude * -1f; }

        /// <summary>One rounded white bar of a vector glyph ("+" / back chevron), dark drop under it, centred at (x, y) and rotated.</summary>
        void Bar(float len, float thick, float x, float y, float angle, Transform parent = null)
        {
            var b = Wp15Ui.Image("Glyph", parent ? parent : content, Wp15Atlas.Get("pill"), Color.white); b.type = Image.Type.Sliced; b.raycastTarget = false;
            b.pixelsPerUnitMultiplier = 64f / Mathf.Max(8f, thick);
            var rt = b.rectTransform; rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(.5f, .5f);
            rt.sizeDelta = new Vector2(len + thick, thick); rt.anchoredPosition = new Vector2(x, y); rt.localEulerAngles = new Vector3(0, 0, angle);
            var sh = b.gameObject.AddComponent<Shadow>(); sh.effectColor = new Color(0, 0, 0, .45f); sh.effectDistance = new Vector2(0, -3);
        }

        public void BuildIcon(string iconId, Wp15Accent accent, float size)
        {
            if (Wp15Style.Enabled)
            {
                if (accent == Wp15Accent.Steel && Wp15Glass.Round) Build3D(size, 6, Color.white, GlassDrop, 1f, Wp15Glass.Round);
                else Build3D(size, 6, Wp15Style.Face(accent), Wp15Style.Base(accent), .85f);
                content = Wp15Ui.Rect("Content", face); Wp15Ui.Fill(content);
                if (Wp15Glass.Available && (iconId == "plus" || iconId == "back" || iconId == "close"))
                {   // 24 Dec theme: "+" and back are bold white glyphs (the 3D medallion icons read as a small round icon on a button)
                    iconColor = Color.white;
                    icon = Wp15Ui.Image("Icon", content, null, Color.white); icon.enabled = false; Wp15Ui.Fill(icon.rectTransform);
                    float s = size - 6;
                    if (iconId == "plus") { Bar(s * .5f, s * .15f, 0, 0, 0); Bar(s * .5f, s * .15f, 0, 0, 90); }
                    else if (iconId == "close") { Bar(s * .46f, s * .14f, 0, 0, 45); Bar(s * .46f, s * .14f, 0, 0, -45); }   // bold white X
                    else
                    {
                        float len = s * .36f, k = len * .3536f, vx = -s * .13f;
                        Bar(len, s * .13f, vx + k, k, 45); Bar(len, s * .13f, vx + k, -k, -45);
                    }
                    contentHome = content.anchoredPosition;
                    Hit(); return;
                }
                var sp = IconSprite(iconId); iconColor = Wp15StyleAtlas.IsStyleSprite(sp) ? Color.white : T.text;
                icon = Wp15Ui.Image("Icon", content, sp, iconColor); icon.preserveAspect = true;
                float inset = (size - 6) * (glassFace ? .08f : .14f); Wp15Ui.Fill(icon.rectTransform, inset, inset, inset, inset);
                contentHome = content.anchoredPosition;
                Hit(); return;
            }
            body = gameObject.AddComponent<Image>(); body.sprite = Wp15Atlas.Get("plate"); body.type = Image.Type.Sliced;
            body.pixelsPerUnitMultiplier = 64f / Mathf.Max(32, size * .8f);
            bodyColor = accent == Wp15Accent.Steel ? T.steelHi : T.AccentDark(accent); body.color = bodyColor;
            content = Wp15Ui.Rect("Content", transform); Wp15Ui.Fill(content);
            icon = Wp15Ui.Image("Icon", content, IconSprite(iconId), T.text); Wp15Ui.Fill(icon.rectTransform, size * .24f, size * .24f, size * .24f, size * .24f);
            iconColor = T.text; contentHome = content.anchoredPosition;
            Hit();
        }

        public void BuildTile(string iconId, string text, Color color, float size)
        {
            kindTile = true;
            if (Wp15Style.Enabled)
            {
                var hud = GetComponentInParent<Wp15RtsHud>(); police = hud && hud.Mode == Wp15HudMode.Police;
                if (Wp15Glass.Tile) { BuildGlassTile(iconId, text, color, size); return; }
                ring = Wp15Ui.Image("Ring", transform, Wp15Atlas.Get("frame"), Wp15Style.TeamTrim(police)); Wp15Ui.Fill(ring.rectTransform, -8, -8, -8, -8); ring.enabled = false;
                Build3D(size, 8, Wp15Theme.Hex(0x3E5878), Wp15Style.TeamBase(police), .7f);
                ring.transform.SetAsFirstSibling();
                rippleColor = color;
                // team trim: thin gold (Hooligan) / silver (Police) line under the top rim
                var trim = Wp15Ui.Image("Trim", face, null, new Color(Wp15Style.TeamTrim(police).r, Wp15Style.TeamTrim(police).g, Wp15Style.TeamTrim(police).b, .75f));
                Wp15Ui.FillWidth(trim.rectTransform, size * .22f, size * .22f, 7, 3);
                content = Wp15Ui.Rect("Content", face); Wp15Ui.Fill(content);
                float bs = size * .52f;
                var badge = Wp15Ui.Image("Badge", content, Wp15Anchor.Top, 0, size * .09f, bs, bs, Wp15StyleAtlas.Get("badge2"), color);
                badge.type = Image.Type.Sliced; badge.pixelsPerUnitMultiplier = 128f / bs;
                var bg = Wp15Ui.Image("Gloss", badge.transform, Wp15StyleAtlas.Get("badgeGloss"), Color.white); bg.type = Image.Type.Sliced; bg.pixelsPerUnitMultiplier = 128f / bs; Wp15Ui.Fill(bg.rectTransform);
                var sp = IconSprite(iconId); iconColor = Wp15StyleAtlas.IsStyleSprite(sp) ? Color.white : T.text;
                icon = Wp15Ui.Image("Icon", badge.transform, sp, iconColor); icon.preserveAspect = true;
                float pad = bs * .1f; Wp15Ui.Fill(icon.rectTransform, pad, pad * .6f, pad, pad * 1.2f);
                labelColor = Color.white;
                label = Wp15Ui.Text(content, text, Wp15Anchor.Bottom, 0, size * .05f, size - 10, size * .27f, 26, labelColor, true, TextAlignmentOptions.Center);
                label.characterSpacing = 1.5f;
                Wp15Style.Title(label, police);
                contentHome = content.anchoredPosition;
                Hit(); return;
            }
            body = gameObject.AddComponent<Image>(); body.sprite = Wp15Atlas.Get("frame"); body.type = Image.Type.Sliced;
            bodyColor = T.steelHi; body.color = bodyColor;
            ring = Wp15Ui.Image("Ring", transform, Wp15Atlas.Get("frame"), color); Wp15Ui.Fill(ring.rectTransform, -7, -7, -7, -7); ring.transform.SetAsFirstSibling(); ring.enabled = false;
            content = Wp15Ui.Rect("Content", transform); Wp15Ui.Fill(content);
            var plateImg = Wp15Ui.IconPlate(content, iconId, color, Wp15Anchor.Top, 0, size * .1f, size * .47f);
            icon = plateImg.transform.GetChild(0).GetComponent<Image>(); iconColor = T.text;
            label = Wp15Ui.Text(content, text, Wp15Anchor.Bottom, 0, size * .08f, size - 8, size * .26f, 26, T.text, true, TextAlignmentOptions.Center);
            labelColor = T.text; contentHome = content.anchoredPosition;
            Hit();
        }

        static readonly Color GlassDrop = new Color(0f, 0f, 0f, .55f);

        /// <summary>24 Dec approved theme tile: glass face, 3D icon on top, white label; gold (Police: blue) glow ring when selected.</summary>
        void BuildGlassTile(string iconId, string text, Color color, float size)
        {
            var trimCol = police ? Wp15Glass.Steel : Wp15Glass.Gold;
            var ringSprite = Wp15Glass.Ring; ring = Wp15Ui.Image("Ring", transform, ringSprite ? ringSprite : Wp15Atlas.Get("frame"), trimCol);
            ring.type = Image.Type.Sliced; Wp15Ui.Fill(ring.rectTransform, -7, -7, -7, -7); ring.enabled = false;
            Build3D(size, 8, Color.white, GlassDrop, 1f, Wp15Glass.Tile);
            ring.transform.SetAsFirstSibling();
            rippleColor = color;
            content = Wp15Ui.Rect("Content", face); Wp15Ui.Fill(content);
            var sp = IconSprite(iconId); iconColor = Wp15Icons3D.Is(sp) || Wp15StyleAtlas.IsStyleSprite(sp) ? Color.white : color;
            float isz = size * .66f;
            icon = Wp15Ui.Image("Icon", content, Wp15Anchor.Top, 0, size * .03f, isz, isz, sp, iconColor); icon.preserveAspect = true;
            labelColor = Color.white;
            label = Wp15Ui.Text(content, text, Wp15Anchor.Bottom, 0, size * .06f, size - 12, size * .24f, 28, labelColor, true, TextAlignmentOptions.Center);
            Wp15Style.Title(label, police);
            contentHome = content.anchoredPosition;
            Hit();
        }

        static Sprite IconSprite(string id)
        {
            if (id == null) return null;
            if (id.StartsWith("cur_") || id.StartsWith("crest_")) return Wp15Atlas.Get(id);
            return Wp15Atlas.Icon(id);
        }

        public void SetAccent(Wp15Accent accent)
        {
            if (styled)
            {
                bodyColor = Wp15Style.Face(accent); plateColor = Wp15Style.Base(accent); police = accent == Wp15Accent.Police;
                if (body) body.color = bodyColor; if (plate) plate.color = plateColor;
                if (label) { label.color = labelColor; Wp15Style.Gradient(label, police); }
                return;
            }
            bodyColor = T.Accent(accent);
            // the greyscale sprite carries the light→dark gradient; tint toward the dark accent at the bottom by blending once here
            bodyColor = Color.Lerp(bodyColor, T.AccentDark(accent), .15f);
            labelColor = T.OnAccent(accent); iconColor = labelColor;
            if (body) body.color = bodyColor;
            if (label) label.color = labelColor;
            if (icon) icon.color = iconColor;
        }

        Wp15Badge badge; Wp15Shine shine; Wp15Pulse idle;

        /// <summary>Primary CTA (PLAY, SELECT, WATCH, BUY): slow idle pulse + shine sweep every 4 s. Safe to call twice.</summary>
        public Wp15Button Primary()
        {
            if (!shine) shine = Wp15Premium.Shine(face ? face : (RectTransform)transform, 4f, .8f);
            if (styled && !idle && face) { idle = face.gameObject.AddComponent<Wp15Pulse>(); idle.amount = .025f; idle.speed = 2.4f; }
            return this;
        }

        /// <summary>Red count badge top-right (0 hides it).</summary>
        public void SetBadge(int n) { if (!badge) { if (n <= 0) return; badge = Wp15Premium.Badge((RectTransform)transform); } badge.Set(n); }

        public void SetLabel(string text) { if (label) UiText.Set(label, text); }

        public void Select(bool on)
        {
            if (selected == on) return; selected = on;
            var rt = (RectTransform)transform;
            if (styled)
            {
                if (ring)
                {
                    ring.enabled = on;
                    if (on && !ringPulse) { ringPulse = ring.gameObject.AddComponent<Wp15Pulse>(); ringPulse.amount = .04f; ringPulse.speed = 6f; ringPulse.fade = ring; ringPulse.fadeMin = .5f; }
                    if (ringPulse) ringPulse.enabled = on;
                }
                if (body) body.color = on && !glassFace ? Color.Lerp(bodyColor, Wp15Style.TeamFace(police), .45f) : bodyColor;
                if (on) { Wp15Motion.Punch(rt, 1.08f, .22f); if (icon) Wp15Motion.Punch(icon.rectTransform, 1.25f, .26f); }
                return;
            }
            if (ring) ring.enabled = on;
            if (body && kindTile) body.color = on ? Color.white * .85f + T.steelHi * .15f : bodyColor;
            if (content) Wp15Motion.MoveTo(content, contentHome + new Vector2(0, on ? 10 : 0), .18f);
            if (on) Wp15Motion.Punch(rt, 1.06f, .2f);
        }

        void OnClick()
        {
            if (!Interactable) return;
            Wp15Style.Click(this);
            Clicked?.Invoke();
        }

        public void OnPointerDown(PointerEventData e)
        {
            if (!Interactable) { Wp15Motion.Shake((RectTransform)transform, 6f); Wp15Sfx.Error(); if (kindTile) Wp15HudFx.FlashIcon((RectTransform)transform, Wp15Atlas.Icon("lock"), ((RectTransform)transform).rect.height * .55f); return; }   // HUD juice: lock flash
            pressed = true;
            if (styled)
            {
                Wp15Motion.Kill(face);
                face.anchoredPosition = faceHome - new Vector2(0, Mathf.Min(6f, depth));   // sink into the base
                if (gloss) { var g = gloss.color; g.a *= .6f; gloss.color = g; }
                if (kindTile || ((RectTransform)transform).rect.height >= 90) Wp15Juice.Ripple((RectTransform)transform, rippleColor);
            }
            else
            {
                if (pressedSprite) body.sprite = pressedSprite;
                if (content) content.anchoredPosition = contentHome + new Vector2(0, selected ? 5 : -5);
            }
            Wp15Motion.Press((RectTransform)transform, true);
        }

        public void OnPointerUp(PointerEventData e) => Release();
        public void OnPointerExit(PointerEventData e) { if (pressed) Release(); }

        void Release()
        {
            if (!pressed) return; pressed = false;
            if (styled)
            {
                Wp15Motion.MoveTo(face, faceHome, .26f, 0f, Wp15Motion.Ease.OutBack);   // spring back up
                if (gloss) { var g = gloss.color; g.a = Mathf.Min(1f, g.a / .6f); gloss.color = g; }
            }
            else
            {
                if (normalSprite) body.sprite = normalSprite;
                if (content) content.anchoredPosition = contentHome + new Vector2(0, selected ? 10 : 0);
            }
            Wp15Motion.Press((RectTransform)transform, false);
        }

        void LateUpdate()
        {
            if (!button) return;
            bool on = button.IsInteractable();
            if (on != lastInteractable) Refresh();
            if (styled && body && body.color.a != lastBodyAlpha)
            {   // a caller faded the face (ghost / text buttons): fade the base and gloss with it
                lastBodyAlpha = body.color.a;
                if (plate) { var c = plate.color; c.a = plateColor.a * lastBodyAlpha; plate.color = c; }
                if (gloss) { var c = gloss.color; c.a = Mathf.Min(1f, lastBodyAlpha); gloss.color = c; }
                var sh = GetComponent<Shadow>(); if (sh) sh.enabled = lastBodyAlpha > .9f;
            }
        }

        void Refresh()
        {
            if (!button) return;
            bool on = button.IsInteractable(); lastInteractable = on;
            if (styled)
            {
                float a = body ? body.color.a : 1f;
                if (body) body.color = on ? WithA(selected && !glassFace ? Color.Lerp(bodyColor, Wp15Style.TeamFace(police), .45f) : bodyColor, a) : WithA(new Color(.5f, .54f, .6f), a);
                if (plate) plate.color = on ? WithA(plateColor, plate.color.a) : WithA(new Color(.17f, .2f, .24f), plate.color.a);
                if (label) { label.color = on ? labelColor : new Color(.8f, .83f, .87f, .85f); if (on) Wp15Style.Gradient(label, police); else label.enableVertexGradient = false; }
                if (icon) icon.color = on ? iconColor : new Color(.75f, .78f, .82f, .7f);
                lastBodyAlpha = a;
                return;
            }
            var grey = new Color(.42f, .45f, .5f, 1f);
            if (body) body.color = on ? bodyColor : grey;
            if (label) label.color = on ? labelColor : new Color(.82f, .85f, .88f, .8f);
            if (icon) icon.color = on ? iconColor : new Color(.82f, .85f, .88f, .8f);
        }

        static Color WithA(Color c, float a) { c.a = a; return c; }
    }
}
