using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace HooliganManager.UIKit.Wp15
{
    public enum Wp15Anchor { TopLeft, Top, TopRight, Left, Center, Right, BottomLeft, Bottom, BottomRight }
    public enum Wp15ButtonSize { Small, Medium, Large }

    /// <summary>
    /// WP15 uGUI primitives. Positions are mockup pixels on the 2400x1080 reference, measured inward from the chosen anchor
    /// (x grows toward the centre from left/right edges, y grows toward the centre from top/bottom edges). Everything is built
    /// once; nothing here runs per frame.
    /// </summary>
    public static class Wp15Ui
    {
        static Wp15Theme T => Wp15Theme.Current;

        /// <summary>Reference 2400x1080 with Expand: every aspect (16:9, 2.16:1, 4:3) gets at least the full 2400x1080 layout area.</summary>
        public static void ConfigureScaler(CanvasScaler scaler)
        {
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = Wp15Theme.Reference;
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            scaler.referencePixelsPerUnit = 100f;
        }

        /// <summary>Full-screen canvas root with scaler, raycaster and a SafeArea child (returned). Backgrounds go on the canvas, UI under SafeArea.</summary>
        public static RectTransform CanvasRoot(string name, Transform parent, int sortingOrder, out Canvas canvas)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            if (parent) go.transform.SetParent(parent, false);
            canvas = go.GetComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = sortingOrder;
            ConfigureScaler(go.GetComponent<CanvasScaler>());
            var safe = Rect("SafeArea", go.transform);
            Fill(safe); safe.gameObject.AddComponent<SafeAreaFitter>();
            return safe;
        }

        // ---------- layout ----------

        public static RectTransform Rect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform)); go.layer = 5;
            var rt = (RectTransform)go.transform; rt.SetParent(parent, false); return rt;
        }

        public static RectTransform Rect(string name, Transform parent, Wp15Anchor a, float x, float y, float w, float h)
        {
            var rt = Rect(name, parent); Place(rt, a, x, y, w, h); return rt;
        }

        public static void Place(RectTransform rt, Wp15Anchor a, float x, float y, float w, float h)
        {
            Vector2 p = Pivot(a);
            rt.anchorMin = rt.anchorMax = p; rt.pivot = p; rt.sizeDelta = new Vector2(w, h);
            float sx = p.x == 0 ? 1 : p.x == 1 ? -1 : 1, sy = p.y == 0 ? 1 : p.y == 1 ? -1 : -1;
            rt.anchoredPosition = new Vector2(x * sx, y * sy); rt.localScale = Vector3.one;
        }

        static Vector2 Pivot(Wp15Anchor a)
        {
            switch (a)
            {
                case Wp15Anchor.TopLeft: return new Vector2(0, 1);
                case Wp15Anchor.Top: return new Vector2(.5f, 1);
                case Wp15Anchor.TopRight: return new Vector2(1, 1);
                case Wp15Anchor.Left: return new Vector2(0, .5f);
                case Wp15Anchor.Center: return new Vector2(.5f, .5f);
                case Wp15Anchor.Right: return new Vector2(1, .5f);
                case Wp15Anchor.BottomLeft: return new Vector2(0, 0);
                case Wp15Anchor.Bottom: return new Vector2(.5f, 0);
                default: return new Vector2(1, 0);
            }
        }

        public static void Fill(RectTransform rt, float l = 0, float b = 0, float r = 0, float t = 0)
        {
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.pivot = new Vector2(.5f, .5f);
            rt.offsetMin = new Vector2(l, b); rt.offsetMax = new Vector2(-r, -t); rt.localScale = Vector3.one;
        }

        /// <summary>Stretch between the left and right of the parent at a fixed top offset and height.</summary>
        public static void FillWidth(RectTransform rt, float left, float right, float top, float height)
        {
            rt.anchorMin = new Vector2(0, 1); rt.anchorMax = new Vector2(1, 1); rt.pivot = new Vector2(.5f, 1);
            rt.offsetMin = new Vector2(left, -top - height); rt.offsetMax = new Vector2(-right, -top);
        }

        public static HorizontalLayoutGroup Row(RectTransform rt, float spacing, TextAnchor align = TextAnchor.MiddleLeft, bool expandWidth = false)
        {
            var h = rt.GetComponent<HorizontalLayoutGroup>(); if (!h) h = rt.gameObject.AddComponent<HorizontalLayoutGroup>();   // 25 Dec: no ?? on Unity objects (editor fake-null)
            h.spacing = spacing; h.childAlignment = align; h.childControlWidth = expandWidth; h.childControlHeight = false;
            h.childForceExpandWidth = expandWidth; h.childForceExpandHeight = false; return h;
        }

        public static VerticalLayoutGroup Column(RectTransform rt, float spacing, RectOffset padding = null)
        {
            // 24 Dec: reuse the existing group. A rebuilt page (settings tab switch) called this twice; AddComponent then
            // returned null (one LayoutGroup per object), the NullReference aborted the rebuild and the tab stayed empty.
            var v = rt.GetComponent<VerticalLayoutGroup>(); if (!v) v = rt.gameObject.AddComponent<VerticalLayoutGroup>();   // 25 Dec: no ?? on Unity objects (editor fake-null)
            v.spacing = spacing; v.childAlignment = TextAnchor.UpperLeft; v.childControlWidth = true; v.childControlHeight = false;
            v.childForceExpandWidth = true; v.childForceExpandHeight = false; if (padding != null) v.padding = padding; return v;
        }

        public static void Size(Component c, float w, float h)
        {
            var le = c.GetComponent<LayoutElement>(); if (!le) le = c.gameObject.AddComponent<LayoutElement>();
            if (w > 0) { le.preferredWidth = w; le.minWidth = w; }
            if (h > 0) { le.preferredHeight = h; le.minHeight = h; }
            var rt = (RectTransform)c.transform; rt.sizeDelta = new Vector2(w > 0 ? w : rt.sizeDelta.x, h > 0 ? h : rt.sizeDelta.y);
        }

        public static CanvasGroup Group(Component c) { var g = c.GetComponent<CanvasGroup>(); return g ? g : c.gameObject.AddComponent<CanvasGroup>(); }   // not "??": editor GetComponent returns a fake-null

        // ---------- graphics ----------

        public static Image Image(string name, Transform parent, Sprite sprite, Color color, bool raycast = false)
        {
            var rt = Rect(name, parent);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = sprite; img.color = color; img.raycastTarget = raycast;
            if (sprite && sprite.border.sqrMagnitude > 0) img.type = UnityEngine.UI.Image.Type.Sliced;
            else img.preserveAspect = sprite;
            return img;
        }

        public static Image Image(string name, Transform parent, Wp15Anchor a, float x, float y, float w, float h, Sprite sprite, Color color, bool raycast = false)
        {
            var img = Image(name, parent, sprite, color, raycast); Place(img.rectTransform, a, x, y, w, h); return img;
        }

        public static Image Icon(Transform parent, string id, Wp15Anchor a, float x, float y, float size, Color? color = null)
            => Image("Icon_" + id, parent, a, x, y, size, size, Wp15Atlas.Icon(id), color ?? T.text);

        /// <summary>Rounded plate with a white icon (objective rows, feed rows, item cards).</summary>
        public static Image IconPlate(Transform parent, string id, Color plate, Wp15Anchor a, float x, float y, float size)
        {
            var bg = Image("Plate_" + id, parent, a, x, y, size, size, Wp15Atlas.Get("plate"), plate);
            bg.pixelsPerUnitMultiplier = size < 64 ? 64f / size : 1f;
            var icon = Image("Icon", bg.transform, Wp15Atlas.Icon(id), T.text); Fill(icon.rectTransform, size * .16f, size * .16f, size * .16f, size * .16f);
            return bg;
        }

        /// <summary>Dark steel panel with a soft drop shadow; optional header with the accent tick. Returns the panel image.</summary>
        public static Image Panel(string name, Transform parent, Wp15Anchor a, float x, float y, float w, float h, string title = null, Color? tick = null, bool raycast = true)
        {
            var root = Rect(name, parent, a, x, y, w, h);
            var shadow = Image("Shadow", root, Wp15Atlas.Get("shadow"), new Color(0, 0, 0, .55f)); Fill(shadow.rectTransform, -26, -34, -26, -18);
            var img = root.gameObject.AddComponent<Image>(); img.type = UnityEngine.UI.Image.Type.Sliced; img.color = Color.white; img.raycastTarget = raycast;
            var glass = Wp15Glass.Panel(HooliganManager.NewCity.Police.PoliceMode.Active);
            if (glass) img.sprite = glass;   // 24 Dec approved "Floodlit Night": navy glass, gold (Police: steel) hairline; no hatch, brackets or stripe
            else
            {
                var leather = Wp15Icons3D.Panel; img.sprite = leather ? leather : Wp15Atlas.Get("panel");
                var hatch = Image("Hatch", root, Wp15Atlas.Get("hatch"), Color.white); hatch.type = UnityEngine.UI.Image.Type.Tiled; Fill(hatch.rectTransform, 2, 2, 2, 2);
                if (w >= 120 && h >= 80) Wp15Style.PanelDepth(root, w, h, HooliganManager.NewCity.Police.PoliceMode.Active);
                if (w >= 260 && h >= 140) Wp15Premium.Brackets(root, new Color(T.steelHi.r, T.steelHi.g, T.steelHi.b, .55f));
            }
            if (title != null) Header(root, title, tick ?? T.firm, w);
            return img;
        }

        public static TextMeshProUGUI Header(RectTransform panel, string title, Color tick, float width)
        {
            float h = T.panelHeader;
            var bar = Rect("Header", panel); FillWidth(bar, 0, 0, 0, h);
            if (Wp15Glass.Available)
            {   // glass header: Lilita title, gold hairline under it (no tick)
                var hair = Wp15Glass.Hairline(bar); FillWidth(hair.rectTransform, 30, 30, h - 2, 2);
                return Text(bar, title, Wp15Anchor.Left, 30, 0, width - 60, h, 40, T.text, true);
            }
            var line = Image("Line", bar, null, T.steelLine); FillWidth(line.rectTransform, 2, 2, h - 2, 2);
            Image("Tick", bar, Wp15Anchor.Left, 22, 0, 10, 28, null, tick);
            var label = Text(bar, title, Wp15Anchor.Left, 46, 0, width - 70, h, 30, T.text, true);
            return label;
        }

        // ---------- scrolling lists (25 Dec: one helper for every Wp15 list; the Shop grid had no ScrollRect and its 3rd row could not be reached) ----------

        /// <summary>Turns `view` into a vertical scroll viewport: RectMask2D, a transparent raycast plate (a drag anywhere scrolls, buttons inside still click), and a top-stretch
        /// content child (pivot y=1) that grows with a ContentSizeFitter(vertical PreferredSize). The caller adds its VerticalLayoutGroup/GridLayoutGroup to `content`
        /// (or uses Column) and calls ScrollRefresh after adding or removing children. Elastic, inertia, wheel sensitivity 40.</summary>
        public static ScrollRect ScrollList(RectTransform view, out RectTransform content, string contentName = "Content")
        {
            if (!view.GetComponent<RectMask2D>()) view.gameObject.AddComponent<RectMask2D>();
            var hit = view.GetComponent<Image>(); if (!hit) hit = view.gameObject.AddComponent<Image>();
            hit.color = new Color(0, 0, 0, 0); hit.raycastTarget = true;
            content = Rect(contentName, view);
            content.anchorMin = new Vector2(0, 1); content.anchorMax = new Vector2(1, 1); content.pivot = new Vector2(.5f, 1); content.offsetMin = content.offsetMax = Vector2.zero; content.anchoredPosition = Vector2.zero;
            var fit = content.gameObject.AddComponent<ContentSizeFitter>(); fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize; fit.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            var sr = view.GetComponent<ScrollRect>(); if (!sr) sr = view.gameObject.AddComponent<ScrollRect>();
            sr.content = content; sr.viewport = view; sr.horizontal = false; sr.vertical = true;
            sr.movementType = ScrollRect.MovementType.Elastic; sr.elasticity = .08f; sr.inertia = true; sr.decelerationRate = .135f; sr.scrollSensitivity = 40f;
            sr.verticalScrollbar = null; sr.horizontalScrollbar = null;
            return sr;
        }

        /// <summary>Recomputes the content height after cards were added or removed and keeps the scroll position inside the new range.</summary>
        public static void ScrollRefresh(ScrollRect sr, bool toTop = false)
        {
            if (!sr || !sr.content) return;
            Canvas.ForceUpdateCanvases();
            LayoutRebuilder.ForceRebuildLayoutImmediate(sr.content);
            if (toTop) sr.verticalNormalizedPosition = 1f; else sr.verticalNormalizedPosition = Mathf.Clamp01(sr.verticalNormalizedPosition);
        }

        public static Image Dim(Transform parent, bool blocks = true)
        {
            var img = Image("Dim", parent, null, T.dim, blocks); Fill(img.rectTransform); return img;
        }

        /// <summary>Vertical fade (top or bottom band) for keeping text readable over key art or the menu background.</summary>
        public static Image Fade(Transform parent, bool top, float height, float alpha)
        {
            var img = Image(top ? "FadeTop" : "FadeBottom", parent, Wp15Atlas.Get("fadeV"), new Color(T.ink0.r, T.ink0.g, T.ink0.b, alpha));
            var rt = img.rectTransform;
            rt.anchorMin = new Vector2(0, top ? 1 : 0); rt.anchorMax = new Vector2(1, top ? 1 : 0); rt.pivot = new Vector2(.5f, top ? 1 : 0);
            rt.sizeDelta = new Vector2(0, height); rt.anchoredPosition = Vector2.zero;
            if (!top) { rt.pivot = new Vector2(.5f, .5f); rt.anchoredPosition = new Vector2(0, height * .5f); rt.localScale = new Vector3(1, -1, 1); }
            img.type = UnityEngine.UI.Image.Type.Simple; img.preserveAspect = false;
            return img;
        }

        // ---------- text ----------

        /// <summary>Text. display = Barlow Condensed style (uppercase, bold, tracked); otherwise body.</summary>
        public static TextMeshProUGUI Text(Transform parent, string value, Wp15Anchor a, float x, float y, float w, float h, float size, Color color, bool display = false, TextAlignmentOptions align = TextAlignmentOptions.MidlineLeft)
        {
            var rt = Rect("Text", parent, a, x, y, w, h);
            var t = rt.gameObject.AddComponent<TextMeshProUGUI>();
            Style(t, size, color, display, align); t.text = value;
            return t;
        }

        public static void Style(TextMeshProUGUI t, float size, Color color, bool display, TextAlignmentOptions align = TextAlignmentOptions.MidlineLeft)
        {
            var font = display ? T.display : T.body; if (!font) font = T.display ? T.display : T.body;
            if (!font) font = display ? Wp15Fonts.Display : Wp15Fonts.Body;   // 23 Dec: Barlow TTFs from Assets/Fonts/Barlow/Resources when the theme has no TMP asset
            if (font) t.font = font;
            t.fontSize = size; t.color = color; t.alignment = align; t.raycastTarget = false;
            t.textWrappingMode = TextWrappingModes.Normal; t.overflowMode = TextOverflowModes.Ellipsis;
            t.enableAutoSizing = true; t.fontSizeMax = size; t.fontSizeMin = Mathf.Max(T.label * .85f, size * .6f);
            if (display)
            {   // 23 Dec premium: Barlow Condensed is already bold (no faux bold), wider tracking, shared outline + drop shadow material
                bool barlow = font && font == Wp15Fonts.Display;
                bool lilita = barlow && Wp15Fonts.DisplayIsLilita;   // 24 Dec approved theme: Lilita One in mixed case, near-zero tracking
                t.fontStyle = lilita ? FontStyles.Normal : barlow ? FontStyles.UpperCase : FontStyles.Bold | FontStyles.UpperCase;
                t.characterSpacing = lilita ? .5f : T.display || barlow ? (size >= 40 ? 4f : 3f) : -1f;
                if (barlow && size >= 24 && Wp15Fonts.DisplayFx) t.fontSharedMaterial = Wp15Fonts.DisplayFx;
                if (barlow && size >= 24) Wp15Style.Title(t);   // 24 Dec flair: Title preset (0.25 outline, soft shadow, white → pale gold)
            }
            else t.fontStyle = FontStyles.Normal;
        }

        // ---------- controls ----------

        public static Wp15Button Button(Transform parent, string label, string icon, Wp15Accent accent, Wp15ButtonSize size, Wp15Anchor a, float x, float y, float w)
        {
            float h = size == Wp15ButtonSize.Small ? T.buttonSmall : size == Wp15ButtonSize.Large ? T.buttonLarge : T.buttonHeight;
            float fs = size == Wp15ButtonSize.Small ? 36 : size == Wp15ButtonSize.Large ? 56 : 40;   // 24 Dec kit: never under 28 units at 1920x1080 (= 35 here)
            var rt = Rect("Btn_" + (label ?? icon), parent, a, x, y, w, h);
            var b = rt.gameObject.AddComponent<Wp15Button>();
            b.Build(label, icon, accent, fs, h);
            return b;
        }

        public static Wp15Button IconButton(Transform parent, string icon, string name, Wp15Anchor a, float x, float y, float size = 88, Wp15Accent accent = Wp15Accent.Steel)
        {
            var rt = Rect("IconBtn_" + name, parent, a, x, y, size, size);
            var b = rt.gameObject.AddComponent<Wp15Button>();
            b.BuildIcon(icon, accent, size);
            return b;
        }

        /// <summary>Command tile (144x144): icon on its colour plate, label below; Select() lifts it and rings it in its colour.</summary>
        public static Wp15Button CommandTile(Transform parent, string icon, string label, Color color, float size = 144)
        {
            var rt = Rect("Cmd_" + icon, parent); rt.sizeDelta = new Vector2(size, size);
            var b = rt.gameObject.AddComponent<Wp15Button>();
            b.BuildTile(icon, label, color, size);
            return b;
        }

        /// <summary>Accent ribbon with arrow ends (modal header band).</summary>
        public static Image Ribbon(Transform parent, string text, Wp15Accent accent, Wp15Anchor a, float x, float y, float w, float h, float size = 46)
        {
            if (Wp15Glass.Available)
            {   // 24 Dec theme "Floodlit Night": a bevelled title plate in the accent colour (gold for rewards), white Lilita, coloured lip
                var face = Wp15Style.Face(accent); var lipCol = Wp15Style.Base(accent);
                var plate = Image("Ribbon", parent, a, x, y, w, h, Wp15Atlas.Get("pill"), face); plate.type = UnityEngine.UI.Image.Type.Sliced;
                var lip = plate.gameObject.AddComponent<Shadow>(); lip.effectColor = lipCol; lip.effectDistance = new Vector2(0, -8);
                var drop = plate.gameObject.AddComponent<Shadow>(); drop.effectColor = new Color(0, 0, 0, .45f); drop.effectDistance = new Vector2(0, -20);
                var hi = Image("Hi", plate.transform, Wp15Atlas.Get("pill"), new Color(1, 1, 1, .28f)); hi.type = UnityEngine.UI.Image.Type.Sliced; FillWidth(hi.rectTransform, 6, 6, 4, h * .48f);
                var pt = Text(plate.transform, text, Wp15Anchor.Center, 0, 0, w - 60, h, size, Color.white, true, TextAlignmentOptions.Center);
                pt.enableAutoSizing = true; pt.fontSizeMin = size * .6f; pt.textWrappingMode = TextWrappingModes.NoWrap;
                var ts = pt.gameObject.AddComponent<Shadow>(); ts.effectColor = lipCol; ts.effectDistance = new Vector2(0, -4);
                return plate;
            }
            // 23 Dec premium: dark fold triangles under both ends (drawn first = behind the band)
            var fsp = Wp15Atlas.Get("fold");
            if (fsp) for (int i = 0; i < 2; i++)
            {
                var f = Image("Fold" + i, parent, a, x + (i == 0 ? -w * .5f + h * .3f : w * .5f - h * .3f), y + h * .78f, h * .42f, h * .42f, fsp, new Color(0, 0, 0, .6f));
                if (i == 0) f.rectTransform.localScale = new Vector3(-1, 1, 1);
            }
            var img = Image("Ribbon", parent, a, x, y, w, h, Wp15Atlas.Get("ribbon"), T.Accent(accent));
            img.pixelsPerUnitMultiplier = 72f / h;
            var rs = img.gameObject.AddComponent<Shadow>(); rs.effectColor = new Color(0, 0, 0, .5f); rs.effectDistance = new Vector2(0, -8);
            var t = Text(img.transform, text, Wp15Anchor.Center, 0, 0, w - 90, h, size, T.OnAccent(accent), true, TextAlignmentOptions.Center);
            t.characterSpacing = 4;
            return img;
        }

        /// <summary>Small rounded tag; width follows the text.</summary>
        public static Image Tag(Transform parent, string text, Color fill, Color textColor, Wp15Anchor a, float x, float y, float h = 42, float size = 26)
        {
            var img = Image("Tag", parent, Wp15Atlas.Get("tag"), fill);
            var t = Text(img.transform, text, Wp15Anchor.Center, 0, 0, 10, h, size, textColor, true, TextAlignmentOptions.Center);
            t.enableAutoSizing = false; t.textWrappingMode = TextWrappingModes.NoWrap;
            float w = Mathf.Ceil(t.GetPreferredValues(text, 2000, h).x) + 28;
            t.rectTransform.sizeDelta = new Vector2(w - 20, h);
            Place(img.rectTransform, a, x, y, w, h);
            return img;
        }

        public static Image Badge(Transform parent, string text, Color fill)
        {
            var img = Image("Badge", parent, Wp15Atlas.Get("pill"), fill);
            var rt = img.rectTransform; rt.anchorMin = rt.anchorMax = new Vector2(1, 1); rt.pivot = new Vector2(.5f, .5f);
            rt.anchoredPosition = new Vector2(-6, -6); rt.sizeDelta = new Vector2(40, 40); img.pixelsPerUnitMultiplier = 72f / 40f;
            var t = Text(img.transform, text, Wp15Anchor.Center, 0, 0, 36, 36, 24, Color.white, true, TextAlignmentOptions.Center); t.enableAutoSizing = false;
            return img;
        }

        public static Wp15Meter Meter(Transform parent, Wp15Anchor a, float x, float y, float w, float h, float value, Color fill)
        {
            var track = Image("Meter", parent, a, x, y, w, h, Wp15Atlas.Get("bar"), T.track);
            track.pixelsPerUnitMultiplier = 16f / h;
            var m = track.gameObject.AddComponent<Wp15Meter>();
            var f = Image("Fill", track.transform, Wp15Atlas.Get("bar"), fill); f.pixelsPerUnitMultiplier = 16f / h;
            m.fill = f.rectTransform; m.Set(value);
            return m;
        }

        public static Toggle Toggle(Transform parent, bool on, Action<bool> changed)
        {
            var rt = Rect("Toggle", parent); rt.sizeDelta = new Vector2(100, 54);
            var track = rt.gameObject.AddComponent<Image>(); track.sprite = Wp15Atlas.Get("pill"); track.type = UnityEngine.UI.Image.Type.Sliced; track.pixelsPerUnitMultiplier = 72f / 54f; track.color = T.steel;
            var knob = Image("Knob", rt, Wp15Anchor.Left, 7, 0, 40, 40, Wp15Atlas.Get("circle"), T.text);
            var tg = rt.gameObject.AddComponent<Toggle>(); tg.targetGraphic = track; tg.transition = Selectable.Transition.None; tg.isOn = on;
            var view = rt.gameObject.AddComponent<Wp15ToggleView>(); view.track = track; view.knob = knob.rectTransform; view.Apply(on, false);
            tg.onValueChanged.AddListener(v => { view.Apply(v, true); changed?.Invoke(v); });
            return tg;
        }

        public static Slider Slider(Transform parent, float value, Action<float> changed)
        {
            var rt = Rect("Slider", parent); rt.sizeDelta = new Vector2(600, 48);
            var bg = Image("Track", rt, Wp15Atlas.Get("bar"), T.track); bg.rectTransform.anchorMin = new Vector2(0, .5f); bg.rectTransform.anchorMax = new Vector2(1, .5f); bg.rectTransform.sizeDelta = new Vector2(0, 16);
            var fillArea = Rect("FillArea", rt); fillArea.anchorMin = new Vector2(0, .5f); fillArea.anchorMax = new Vector2(1, .5f); fillArea.sizeDelta = new Vector2(0, 16);
            var fill = Image("Fill", fillArea, Wp15Atlas.Get("bar"), T.firm); fill.rectTransform.sizeDelta = Vector2.zero;
            var handleArea = Rect("HandleArea", rt); Fill(handleArea, 24, 0, 24, 0);
            var handle = Image("Handle", handleArea, Wp15Atlas.Get("circle"), T.text, true); handle.rectTransform.sizeDelta = new Vector2(48, 48);
            var ring = Image("Ring", handle.transform, Wp15Atlas.Get("ring"), T.firm); Fill(ring.rectTransform);
            var s = rt.gameObject.AddComponent<Slider>(); s.fillRect = fill.rectTransform; s.handleRect = handle.rectTransform; s.targetGraphic = handle;
            s.direction = UnityEngine.UI.Slider.Direction.LeftToRight; s.minValue = 0; s.maxValue = 1; s.value = value;
            s.onValueChanged.AddListener(v => changed?.Invoke(v));
            return s;
        }

        /// <summary>Segmented control. Returns the option buttons; the selected one is filled with the accent.</summary>
        public static Wp15Segmented Segmented(Transform parent, string[] options, int selected, Action<int> changed)
        {
            var rt = Rect("Segmented", parent); rt.sizeDelta = new Vector2(900, 76);
            var bg = rt.gameObject.AddComponent<Image>(); bg.sprite = Wp15Atlas.Get("frame"); bg.type = UnityEngine.UI.Image.Type.Sliced; bg.color = T.track;
            var row = Rect("Options", rt); Fill(row, 6, 6, 6, 6);
            { var hl = Row(row, 6, TextAnchor.MiddleCenter, true); hl.childControlHeight = true; hl.childForceExpandHeight = true; }   // 25 Dec: cells fill the height (were a thin bar with hidden labels)
            var seg = rt.gameObject.AddComponent<Wp15Segmented>(); seg.Build(row, options, selected, changed);
            return seg;
        }
    }

    /// <summary>Meter fill driven by anchors (keeps the 9-slice ends round at any value).</summary>
    public sealed class Wp15Meter : MonoBehaviour
    {
        public RectTransform fill; public float value;
        public void Set(float v)
        {
            value = Mathf.Clamp01(v); if (!fill) return;
            fill.anchorMin = Vector2.zero; fill.anchorMax = new Vector2(value, 1); fill.offsetMin = fill.offsetMax = Vector2.zero;
            fill.gameObject.SetActive(value > .001f);
        }
        public void SetColor(Color c) { if (fill) fill.GetComponent<Image>().color = c; }

        // 24 Dec motion pass 2: animated fill 0 → value (ease-out cubic), unscaled time; the Update switches itself off when done
        float animTo, animStart, animTime; bool animating;
        public void Animate(float to, float duration = .6f, float delay = 0f)
        {
            to = Mathf.Clamp01(to);
            if (!Application.isPlaying || Wp15Motion.Reduced) { Set(to); return; }
            animTo = to; animStart = Time.unscaledTime + delay; animTime = Mathf.Max(.05f, duration); animating = true; Set(0f); enabled = true;
        }
        void Update()
        {
            if (!animating) { enabled = false; return; }
            float k = (Time.unscaledTime - animStart) / animTime; if (k < 0f) return;
            k = Mathf.Clamp01(k); float e = 1f - (1f - k) * (1f - k) * (1f - k);
            Set(animTo * e); if (k >= 1f) { animating = false; enabled = false; }
        }
    }

    public sealed class Wp15ToggleView : MonoBehaviour
    {
        public Image track; public RectTransform knob;
        public void Apply(bool on, bool animate)
        {
            if (track) track.color = on ? Wp15Theme.Current.firm : Wp15Theme.Current.steel;
            if (!knob) return;
            var target = new Vector2(on ? 53f : 7f, 0f);
            if (animate) Wp15Motion.MoveTo(knob, target, .14f, 0f, Wp15Motion.Ease.OutBack); else knob.anchoredPosition = target;
        }
    }

    public sealed class Wp15Segmented : MonoBehaviour
    {
        Image[] fills; TextMeshProUGUI[] labels; Action<int> changed; public int Selected { get; private set; }

        public void Build(RectTransform row, string[] options, int selected, Action<int> onChanged)
        {
            changed = onChanged; fills = new Image[options.Length]; labels = new TextMeshProUGUI[options.Length];
            for (int i = 0; i < options.Length; i++)
            {
                int k = i;
                var cell = Wp15Ui.Rect("Opt" + i, row); cell.sizeDelta = new Vector2(100, 64);
                fills[i] = cell.gameObject.AddComponent<Image>(); fills[i].sprite = Wp15Atlas.Get("tag"); fills[i].type = Image.Type.Sliced; fills[i].raycastTarget = true;
                labels[i] = Wp15Ui.Text(cell, options[i], Wp15Anchor.Center, 0, 0, 280, 64, 28, Wp15Theme.Current.textMuted, true, TextAlignmentOptions.Center);
                Wp15Ui.Fill(labels[i].rectTransform);
                var b = cell.gameObject.AddComponent<Button>(); b.transition = Selectable.Transition.None; b.onClick.AddListener(() => Select(k, true));
            }
            Select(selected, false);
        }

        public void Select(int i, bool notify)
        {
            Selected = i; var th = Wp15Theme.Current;
            for (int k = 0; k < fills.Length; k++)
            {
                bool on = k == i;
                fills[k].color = on ? th.firm : new Color(0, 0, 0, 0);
                labels[k].color = on ? th.textOnLight : th.textMuted;
            }
            if (notify) { Wp15Motion.Punch((RectTransform)fills[i].transform, 1.06f); changed?.Invoke(i); }
        }
    }
}
