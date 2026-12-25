using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace HooliganManager.UIKit.Wp15
{
    /// <summary>
    /// 23 Dec "simple HUD" pass (client, Client_Messages_September.txt: map first, fewer popups, feedback through action,
    /// small indicators instead of windows, phone-readable). Pieces the live HUDs (ModernCityHud, PoliceScreenHud, PoliceHud,
    /// CityNewsFeed) attach to their existing panels. The screen layout is unchanged: same panels, same places, less text.
    /// Enabled = false keeps every old panel as it was.
    /// </summary>
    public static class Wp15SimpleHud
    {
        public static bool Enabled = true;
        public static readonly Color Good = new Color(.36f, .88f, .23f), Warn = new Color(1f, .68f, .1f), Bad = new Color(1f, .29f, .23f), Ink = new Color(.02f, .07f, .11f, .96f), Dim = new Color(.6f, .68f, .72f);

        internal static RectTransform Rect(string name, Transform parent, float x, float y, float w, float h)
        {
            var go = new GameObject(name, typeof(RectTransform)); go.layer = parent ? parent.gameObject.layer : 5;
            var rt = (RectTransform)go.transform; rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0, 1); rt.anchoredPosition = new Vector2(x, -y); rt.sizeDelta = new Vector2(w, h);
            return rt;
        }

        /// <summary>True while a WP15 popup (result card, reward, settings...) is up: world pins and name tags hide under it.</summary>
        public static bool ModalOpen => Wp15Popups.IsOpen;

        /// <summary>Icon for a city location pin (no text on the map, client rule): HQ flag, recovery medkit, training speed...</summary>
        public static string LocationIcon(string location)
        {
            var n = (location ?? "").ToUpperInvariant();
            if (n.Contains("HEADQUARTER") || n == "HQ") return "flag";
            if (n.Contains("RECOVER")) return "medkit";
            if (n.Contains("TRAIN")) return "speed";
            if (n.Contains("RECRUIT")) return "user";
            if (n.Contains("PUB")) return "token";
            if (n.Contains("STADIUM")) return "trophy";
            if (n.Contains("SUPPLY")) return "cart";
            return "globe";
        }

        /// <summary>Round 72 px icon pin (dark disc, accent ring, icon) replacing a text plate. Keeps the GameObject name for tutorial lookups.</summary>
        public static Button IconPin(Transform parent, string name, string location, Color accent)
        {
            var rt = Rect(name, parent, 0, 0, 72, 72);
            var disc = rt.gameObject.AddComponent<Image>(); disc.sprite = Wp15Atlas.Get("circle"); disc.color = Ink; disc.raycastTarget = true;
            rt.gameObject.AddComponent<Shadow>().effectDistance = new Vector2(0, -3);
            Img("Ring", rt, 0, 0, 72, 72, Wp15Atlas.Get("ring"), accent);
            Img("Icon", rt, 16, 16, 40, 40, Wp15Atlas.Icon(LocationIcon(location)), Color.white);
            var b = rt.gameObject.AddComponent<Button>(); b.targetGraphic = disc; b.transition = Selectable.Transition.ColorTint;
            return b;
        }

        internal static Image Img(string name, Transform parent, float x, float y, float w, float h, Sprite sprite, Color color)
        {
            var img = Rect(name, parent, x, y, w, h).gameObject.AddComponent<Image>();
            img.sprite = sprite; img.color = color; img.raycastTarget = false; img.preserveAspect = sprite != null && w == h;
            return img;
        }

        internal static TextMeshProUGUI Label(string name, Transform parent, float x, float y, float w, float h, float size, Color color, bool display = true, TextAlignmentOptions align = TextAlignmentOptions.MidlineLeft)
        {
            var t = Rect(name, parent, x, y, w, h).gameObject.AddComponent<TextMeshProUGUI>();
            Wp15Ui.Style(t, size, color, display, align);
            t.textWrappingMode = TextWrappingModes.NoWrap; t.fontSizeMin = Mathf.Max(10, size * .7f);
            return t;
        }

        /// <summary>Short money / count: 950, 12.4k, 1.2M (event-time only).</summary>
        public static string Short(float v)
        {
            float a = Mathf.Abs(v);
            return a >= 1e6f ? (v / 1e6f).ToString("0.#") + "M" : a >= 1e4f ? (v / 1e3f).ToString("0") + "k" : a >= 1e3f ? (v / 1e3f).ToString("0.#") + "k" : v.ToString("0");
        }
    }

    // ======================================================================= icon + number chips

    /// <summary>Icon + number chip with an optional thin bar under the number (cells used, vans free). Text changes only when the value does.</summary>
    public sealed class Wp15StatChip : MonoBehaviour
    {
        Image icon, barFill; TextMeshProUGUI value; float barW; int lastA = int.MinValue, lastB = int.MinValue; float lastBar = -1;

        public static Wp15StatChip Create(Transform parent, string name, Sprite sprite, float x, float y, float w, float h, Color tint, bool bar)
        {
            var rt = Wp15SimpleHud.Rect(name, parent, x, y, w, h);
            var c = rt.gameObject.AddComponent<Wp15StatChip>();
            float s = h - 8;
            c.icon = Wp15SimpleHud.Img("Icon", rt, 2, 4, s, s, sprite, tint);
            c.value = Wp15SimpleHud.Label("Value", rt, s + 8, bar ? 0 : 0, w - s - 10, bar ? h - 10 : h, h * .62f, Color.white);
            if (bar)
            {
                c.barW = w - s - 12;
                var track = Wp15SimpleHud.Img("Bar", rt, s + 8, h - 9, c.barW, 5, null, new Color(.16f, .2f, .22f, .9f));
                c.barFill = Wp15SimpleHud.Img("Fill", track.transform, 0, 0, c.barW, 5, null, tint);
            }
            return c;
        }

        /// <summary>Plain number (format e.g. "{0}" or "£{0}"): SetText formats without allocating.</summary>
        public void Set(int a, string format = "{0}") { if (a == lastA && lastB == int.MinValue) return; lastA = a; lastB = int.MinValue; value.SetText(format, a); }
        /// <summary>"used/cap" plus the bar.</summary>
        public void Set(int a, int b, float bar01) { if (a != lastA || b != lastB) { lastA = a; lastB = b; value.SetText("{0}/{1}", a, b); } Bar(bar01); }
        /// <summary>Pre-shortened text (12.4k); call only when the source value changed.</summary>
        public void SetText(string text) { if (value.text != text) value.text = text; lastA = int.MinValue; }
        public void Bar(float v01)
        {
            if (!barFill || Mathf.Abs(v01 - lastBar) < .005f) return; lastBar = v01;
            barFill.rectTransform.sizeDelta = new Vector2(barW * Mathf.Clamp01(v01), 5);
            barFill.color = v01 >= .9f ? Wp15SimpleHud.Bad : v01 >= .7f ? Wp15SimpleHud.Warn : icon.color;
        }
        public void Tint(Color c) { if (value.color != c) value.color = c; }
    }

    // ======================================================================= HP / STA rings

    /// <summary>Two rings around a portrait: outer HP (green, red when low), inner STA (amber). Radial fill on the atlas ring.</summary>
    public sealed class Wp15Rings : MonoBehaviour
    {
        Image hp, sta; float lastHp = -1, lastSta = -1;

        /// <summary>Adds the rings behind <paramref name="portrait"/> (same centre); <paramref name="size"/> = outer ring diameter.</summary>
        public static Wp15Rings Around(RectTransform portrait, float size)
        {
            var parent = portrait.parent;
            var root = Wp15SimpleHud.Rect("Rings", parent, 0, 0, size, size);
            root.anchorMin = portrait.anchorMin; root.anchorMax = portrait.anchorMax; root.pivot = new Vector2(.5f, .5f);
            var p = portrait.anchoredPosition + new Vector2((.5f - portrait.pivot.x) * portrait.rect.width, (.5f - portrait.pivot.y) * portrait.rect.height);
            root.anchoredPosition = p;
            root.SetSiblingIndex(portrait.GetSiblingIndex());
            var r = root.gameObject.AddComponent<Wp15Rings>();
            var ring = Wp15Atlas.Get("ring");
            Image Ring(string n, float d, Color c, bool fill)
            {
                var i = Wp15SimpleHud.Img(n, root, (size - d) * .5f, (size - d) * .5f, d, d, ring, c);
                if (fill) { i.type = Image.Type.Filled; i.fillMethod = Image.FillMethod.Radial360; i.fillOrigin = (int)Image.Origin360.Top; i.fillClockwise = true; }
                return i;
            }
            Ring("HpTrack", size, new Color(1, 1, 1, .12f), false);
            r.hp = Ring("Hp", size, Wp15SimpleHud.Good, true);
            float inner = size * .8f;
            Ring("StaTrack", inner, new Color(1, 1, 1, .1f), false);
            r.sta = Ring("Sta", inner, Wp15SimpleHud.Warn, true);
            return r;
        }

        public void Set(float hp01, float sta01)
        {
            hp01 = Mathf.Clamp01(hp01); sta01 = Mathf.Clamp01(sta01);
            if (Mathf.Abs(hp01 - lastHp) > .004f) { lastHp = hp01; hp.fillAmount = hp01; hp.color = hp01 < .3f ? Wp15SimpleHud.Bad : Wp15SimpleHud.Good; }
            if (Mathf.Abs(sta01 - lastSta) > .004f) { lastSta = sta01; sta.fillAmount = sta01; }
        }
    }

    // ======================================================================= objectives rail: icons, tap to expand

    public enum Wp15GoalState : byte { None, Pending, Current, Done, Failed }

    /// <summary>
    /// Objectives rail collapsed to a column of status icons (pending ring, current pulse, green tick, red cross) with a
    /// short count. Tap the column to read the full goals (auto collapses after 6 s). Failed goals = red icon, not red text.
    /// The rail keeps its place; its old rows / header stay in the hierarchy (tutorial lookups) and only hide while collapsed.
    /// </summary>
    public sealed class Wp15CompactRail : MonoBehaviour
    {
        public const float CollapsedWidth = 92f, ExpandSeconds = 6f;
        RectTransform rail, keep, column; Vector2 fullSize, keepPos, keepSize;
        readonly List<GameObject> hide = new List<GameObject>();
        Image[] dot, mark; TextMeshProUGUI[] count, number; Graphic[] oldTicks;
        Wp15GoalState[] state; int[] shownA, shownB;
        Image flag; TextMeshProUGUI head; GameObject keepIcon; TMP_Text keepLabel; bool collapsed; float expandedUntil;
        public bool Collapsed => collapsed;

        /// <summary>
        /// <paramref name="rows"/> = number of goal rows, <paramref name="rowTop"/>/<paramref name="rowStep"/> their layout (the old
        /// tick sits at x 13, y rowTop + i*rowStep + 9), <paramref name="keep"/> = the rail button that stays (SHOW ME / NEXT).
        /// </summary>
        public static Wp15CompactRail Attach(RectTransform rail, int rows, float rowTop, float rowStep, RectTransform keep, Graphic[] ticks)
        {
            if (!rail) return null;
            var c = rail.gameObject.AddComponent<Wp15CompactRail>();
            c.rail = rail; c.keep = keep; c.fullSize = rail.sizeDelta; c.oldTicks = ticks;
            if (keep) { c.keepPos = keep.anchoredPosition; c.keepSize = keep.sizeDelta; }
            foreach (Transform t in rail) if (t != keep) c.hide.Add(t.gameObject);
            c.column = Wp15SimpleHud.Rect("GoalIcons", rail, 0, 0, CollapsedWidth, rowTop + rows * rowStep);
            c.flag = Wp15SimpleHud.Img("Flag", c.column, 14, 8, 28, 28, Wp15Atlas.Icon("flag"), Color.white);
            c.head = Wp15SimpleHud.Label("Head", c.column, 42, 10, CollapsedWidth - 44, 26, 15, Color.white); c.head.text = "GOALS";   // 25 Dec: a column of bare dots said nothing to a new player
            c.dot = new Image[rows]; c.mark = new Image[rows]; c.count = new TextMeshProUGUI[rows]; c.number = new TextMeshProUGUI[rows];
            c.state = new Wp15GoalState[rows]; c.shownA = new int[rows]; c.shownB = new int[rows];
            for (int i = 0; i < rows; i++)
            {
                float y = rowTop + i * rowStep + 6;
                c.dot[i] = Wp15SimpleHud.Img("Goal" + i, c.column, 10, y, 26, 26, Wp15Atlas.Get("circle"), Wp15SimpleHud.Dim);
                c.mark[i] = Wp15SimpleHud.Img("Mark", c.dot[i].transform, 4, 4, 18, 18, null, Color.white);
                c.count[i] = Wp15SimpleHud.Label("Count" + i, c.column, 40, y, CollapsedWidth - 44, 26, 18, Color.white);
                c.dot[i].gameObject.SetActive(false); c.count[i].text = "";
                c.number[i] = Wp15SimpleHud.Label("No", c.dot[i].transform, 0, 0, 26, 26, 17, new Color(.04f, .08f, .10f), true, TextAlignmentOptions.Center); c.number[i].SetText("{0}", i + 1);
                c.shownA[i] = c.shownB[i] = int.MinValue;
            }
            if (ticks != null) foreach (var g in ticks) if (g) g.color = Color.clear;   // the old tick is replaced by the icon on the same spot
            var hit = Wp15SimpleHud.Img("Tap", c.column, 0, 0, CollapsedWidth, rowTop + rows * rowStep, null, Color.clear);
            hit.raycastTarget = true; hit.transform.SetAsFirstSibling();
            var b = hit.gameObject.AddComponent<Button>(); b.transition = Selectable.Transition.None;
            b.onClick.AddListener(c.Toggle);
            if (keep)
            {
                c.keepLabel = keep.GetComponentInChildren<TMP_Text>(true);   // hidden via enabled, never SetActive: ModernCityHud looks it up with an active-only GetComponentInChildren (was an NRE every frame)
                c.keepIcon = Wp15SimpleHud.Img("KeepIcon", keep, 0, 0, 26, 26, Wp15Atlas.Icon("play"), Color.white).gameObject;
                var k = (RectTransform)c.keepIcon.transform; k.anchorMin = k.anchorMax = k.pivot = new Vector2(.5f, .5f); k.anchoredPosition = Vector2.zero;
            }
            rail.gameObject.AddComponent<RectMask2D>();   // 25 Dec: folded = nothing of the old header may stick out of the narrow column
            Wp15HudGate.Gate(rail.gameObject, Wp15HudGate.Move, true);   // one message at a time: no goal column while the tutorial coaches
            c.Apply(true);
            return c;
        }

        public void Toggle() { if (collapsed) { Apply(false); expandedUntil = Time.unscaledTime + ExpandSeconds; } else Apply(true); GameAudio.Play("click"); }

        void Apply(bool collapse)
        {
            collapsed = collapse;
            Wp15HudGate.ObjectiveBusy = !collapse;   // the expanded goal text holds the toasts back
            rail.sizeDelta = new Vector2(collapse ? CollapsedWidth : fullSize.x, fullSize.y);
            for (int i = 0; i < hide.Count; i++) if (hide[i] && hide[i].name != "GoalIcons") Show(hide[i], !collapse, i);
            for (int i = 0; i < count.Length; i++) count[i].enabled = collapse;
            if (flag) flag.enabled = collapse; if (head) head.enabled = collapse;   // open: the mission name stands there
            if (keep)
            {
                keep.anchoredPosition = collapse ? new Vector2(8, keepPos.y) : keepPos;
                keep.sizeDelta = collapse ? new Vector2(CollapsedWidth - 16, keepSize.y) : keepSize;
                if (keepLabel) keepLabel.enabled = !collapse;
                if (keepIcon) keepIcon.SetActive(collapse);
            }
            if (!collapse) Wp15Motion.Open(rail, null, 0f, .97f);
        }

        // headers / frames stay; only rows and titles hide
        readonly List<bool> was = new List<bool>();
        void Show(GameObject go, bool on, int i)
        {
            while (was.Count <= i) was.Add(true);
            if (!on) { was[i] = go.activeSelf; if (IsRow(go)) go.SetActive(false); }
            else if (IsRow(go)) go.SetActive(was[i]);
        }
        static bool IsRow(GameObject go) { var n = go.name; return n.Contains("Row") || n == "Stage" || n == "Goal"; }

        /// <summary>Row state from the HUD refresh. target &gt; 1 shows "a/b" in the collapsed column.</summary>
        public void SetRow(int i, Wp15GoalState s, int a = 0, int target = 0)
        {
            if (i < 0 || i >= dot.Length) return;
            if (state[i] != s)
            {
                var was0 = state[i]; state[i] = s;
                dot[i].gameObject.SetActive(s != Wp15GoalState.None);
                dot[i].color = s == Wp15GoalState.Done ? Wp15SimpleHud.Good : s == Wp15GoalState.Failed ? Wp15SimpleHud.Bad : s == Wp15GoalState.Current ? Wp15Theme.Current.firm : Wp15SimpleHud.Dim;
                mark[i].sprite = s == Wp15GoalState.Done ? Wp15Atlas.Icon("check") : s == Wp15GoalState.Failed ? Wp15Atlas.Icon("close") : null;
                mark[i].enabled = mark[i].sprite; number[i].enabled = !mark[i].sprite;
                {   // HUD juice: a goal that completes flashes gold with its check popping; a goal that becomes current slides in
                    var row = dot[i].transform.parent as RectTransform;
                    if (s == Wp15GoalState.Done && was0 != Wp15GoalState.None) { Wp15HudFx.GlowOnce(row, Wp15Glass.Gold, 18f); if (mark[i].enabled) Wp15Motion.Pop(mark[i].rectTransform, .05f, .3f); }
                    else if (s == Wp15GoalState.Current && was0 != Wp15GoalState.Current && row && Application.isPlaying && !Wp15Motion.Reduced) Wp15Motion.SlideIn(row, new Vector2(-60, 0), 0f, .25f);
                }
                if (s == Wp15GoalState.Done || s == Wp15GoalState.Failed) { Wp15Motion.Punch(dot[i].rectTransform, 1.35f); if (was0 != Wp15GoalState.None) GameAudio.Play(s == Wp15GoalState.Done ? "capture" : "impact"); }
            }
            if (target > 1 && s != Wp15GoalState.Done) { if (a != shownA[i] || target != shownB[i]) { shownA[i] = a; shownB[i] = target; count[i].SetText("{0}/{1}", a, target); } }
            else if (shownA[i] != int.MinValue) { shownA[i] = shownB[i] = int.MinValue; count[i].text = ""; }
        }

        void Update()
        {
            if (!collapsed && expandedUntil > 0f && Time.unscaledTime > expandedUntil) { expandedUntil = 0f; Apply(true); }
            if (!collapsed && Wp15HudGate.CoachBusy) { expandedUntil = 0f; Apply(true); }   // coach first: the goal folds back to icons
            // the current goal breathes (no allocation)
            for (int i = 0; i < dot.Length; i++)
                if (state[i] == Wp15GoalState.Current && !Wp15Motion.Reduced) { float s = 1f + .08f * Mathf.Sin(Time.unscaledTime * 4f); dot[i].rectTransform.localScale = new Vector3(s, s, 1f); }
        }
    }

    // ======================================================================= feed toasts

    /// <summary>
    /// The event feed stays collapsed; the newest 2 lines show as small toasts under its header and fade after 3.5 s.
    /// Tap a toast (or the header) for the full log.
    /// </summary>
    public sealed class Wp15FeedToasts : MonoBehaviour
    {
        public static Wp15FeedToasts City, Police;
        static Color Plate => new Color(Wp15SimpleHud.Ink.r, Wp15SimpleHud.Ink.g, Wp15SimpleHud.Ink.b, 1f);   // 25 Dec: solid, it lies over the EVENT FEED heading and the two texts mixed
        const float Hold = 3.5f, Fade = .5f;
        RectTransform[] slot = new RectTransform[2]; CanvasGroup[] group = new CanvasGroup[2]; TextMeshProUGUI[] text = new TextMeshProUGUI[2]; Image[] icon = new Image[2];
        float[] born = { -100f, -100f };
        float urgentAt;
        Func<bool> allowed; Action open; TMP_Text heading;   // 25 Dec: the EVENT FEED heading steps aside while a line lies over it (the glass skin made the plate see-through, both texts mixed)

        public static Wp15FeedToasts Attach(RectTransform feedPanel, float headerHeight, float width, Func<bool> allowed, Action openLog)
        {
            // 23 Dec: the collapsed feed line sits IN the header row (below it, it covered the squad panel title under the feed)
            float hh = Mathf.Max(36f, headerHeight);
            var root = Wp15SimpleHud.Rect("FeedToasts", feedPanel, 0, 0, width, hh);
            var t = root.gameObject.AddComponent<Wp15FeedToasts>();
            t.allowed = allowed; t.open = openLog; t.heading = feedPanel.Find("NewsToggle") is Transform h ? h.GetComponentInChildren<TMP_Text>(true) : null;
            for (int i = 0; i < 2; i++)
            {
                var bg = Wp15SimpleHud.Img("Toast" + i, root, 0, i * (hh + 6), width, hh, Wp15Atlas.Get("pill"), Plate);
                bg.type = Image.Type.Sliced; bg.raycastTarget = true;
                var b = bg.gameObject.AddComponent<Button>(); b.transition = Selectable.Transition.None; b.onClick.AddListener(() => t.open?.Invoke());
                t.slot[i] = bg.rectTransform; t.group[i] = bg.gameObject.AddComponent<CanvasGroup>(); t.group[i].alpha = 0f; t.group[i].blocksRaycasts = false;
                t.icon[i] = Wp15SimpleHud.Img("Icon", bg.transform, 10, (hh - 24f) * .5f, 24, 24, Wp15Atlas.Icon("bell"), Color.white);
                t.text[i] = Wp15SimpleHud.Label("Text", bg.transform, 42, 0, width - 52, hh, 18, Color.white, false);
                t.text[i].overflowMode = TextOverflowModes.Ellipsis;
            }
            return t;
        }

        /// <summary>New feed line (event time). Newest on top; the older one moves down.</summary>
        public void Push(string message, bool critical)
        {
            if (string.IsNullOrEmpty(message)) return;
            text[1].text = text[0].text; icon[1].sprite = icon[0].sprite; icon[1].color = icon[0].color; born[1] = born[0];
            text[0].text = message; born[0] = Time.unscaledTime;
            icon[0].sprite = Wp15Atlas.Icon(critical ? "heat" : "bell"); icon[0].color = critical ? Wp15SimpleHud.Bad : Color.white;
            if (gameObject.activeInHierarchy && (allowed == null || allowed())) Wp15Motion.SlideIn(slot[0], new Vector2(-60, 0), 0f, .22f);
            if (critical && !Wp15Motion.Reduced) { urgentAt = Time.unscaledTime; Wp15Motion.Punch(slot[0], 1.06f, .22f); }   // HUD juice: urgent lines pulse red once
        }

        void Update()
        {
            bool on = (allowed == null || allowed()) && Wp15HudGate.ToastAllowed;   // one message at a time: coach > objective > toast
            float now = Time.unscaledTime;
            if (urgentAt > 0f)
            {
                var bg = slot[0] ? slot[0].GetComponent<Image>() : null; float k = (now - urgentAt) / .7f;
                if (bg) bg.color = k >= 1f ? Plate : Color.Lerp(Wp15SimpleHud.Bad, Plate, k * k);
                if (k >= 1f) urgentAt = 0f;
            }
            for (int i = 0; i < 2; i++)
            {
                float age = now - born[i];
                float a = i == 0 ? (!on || born[0] < 0f ? 0f : 1f) : 0f;   // 23 Dec HUD pass 2: collapsed feed = the latest line always shown (fresh lines bright), tap expands the log
                if (Mathf.Abs(group[i].alpha - a) > .01f || (a == 0f && group[i].alpha != 0f)) { group[i].alpha = a; group[i].blocksRaycasts = a > .2f; }
            }
            if (heading && heading.enabled == group[0].alpha > .2f) heading.enabled = group[0].alpha <= .2f;
        }
    }

    // ======================================================================= in-world order feedback

    /// <summary>
    /// Order feedback on the map instead of a confirmation popup / toast: a floating command icon over the unit, a short
    /// pulse ring and a sound tick. Screen-space overlay under every HUD panel (no 3D world text). Pooled, allocation-free per frame.
    /// </summary>
    public sealed class Wp15WorldPing : MonoBehaviour
    {
        const int Pool = 16; const float Life = .9f;
        struct P { public bool on; public Transform follow; public Vector3 at; public float start; }
        static Wp15WorldPing runner;
        readonly P[] p = new P[Pool];
        readonly RectTransform[] root = new RectTransform[Pool], iconRt = new RectTransform[Pool], ringRt = new RectTransform[Pool];
        readonly Image[] iconImg = new Image[Pool], ringImg = new Image[Pool];
        int next; float lastSound;

        /// <summary>Ping over a unit (follows it) or a world point. icon = atlas command id (move, attack, arrest...).</summary>
        public static void Ping(Transform follow, Vector3 at, string icon, Color color, bool sound = true)
        {
            if (!Wp15SimpleHud.Enabled || !Application.isPlaying) return;
            Ensure();
            var r = runner; int i = r.next; r.next = (r.next + 1) % Pool;
            r.p[i] = new P { on = true, follow = follow, at = at, start = Time.unscaledTime };
            r.iconImg[i].sprite = Wp15Atlas.Icon(icon) ?? Wp15Atlas.Icon("move"); r.iconImg[i].color = Color.white;
            r.ringImg[i].color = color;
            r.root[i].gameObject.SetActive(true);
            if (sound && Time.unscaledTime - r.lastSound > .12f) { r.lastSound = Time.unscaledTime; Wp15Sfx.Order(icon); }   // 24 Dec SFX: per-command order sound
            if (!follow) Wp15Juice.MapBurst(at, color);   // 24 Dec flair: order-confirm burst ring at a map target (Police team orders)
        }

        static void Ensure()
        {
            if (runner) return;
            var go = new GameObject("WP15 World Pings", typeof(RectTransform), typeof(Canvas)); DontDestroyOnLoad(go);
            var c = go.GetComponent<Canvas>(); c.renderMode = RenderMode.ScreenSpaceOverlay; c.sortingOrder = 1;   // on the map, under every HUD panel; no raycaster
            runner = go.AddComponent<Wp15WorldPing>();
            for (int i = 0; i < Pool; i++)
            {
                var r = new GameObject("Ping", typeof(RectTransform)); var rt = (RectTransform)r.transform; rt.SetParent(go.transform, false);
                rt.anchorMin = rt.anchorMax = Vector2.zero; rt.pivot = new Vector2(.5f, .5f); rt.sizeDelta = Vector2.zero;
                var ring = new GameObject("Ring", typeof(RectTransform), typeof(Image)); var rr = (RectTransform)ring.transform; rr.SetParent(rt, false);
                var ri = ring.GetComponent<Image>(); ri.sprite = Wp15Atlas.Get("ring"); ri.raycastTarget = false;
                var ic = new GameObject("Icon", typeof(RectTransform), typeof(Image)); var ir = (RectTransform)ic.transform; ir.SetParent(rt, false);
                var ii = ic.GetComponent<Image>(); ii.raycastTarget = false; ii.preserveAspect = true;
                runner.root[i] = rt; runner.ringRt[i] = rr; runner.ringImg[i] = ri; runner.iconRt[i] = ir; runner.iconImg[i] = ii;
                r.SetActive(false);
            }
        }

        void LateUpdate()
        {
            var cam = Camera.main; float now = Time.unscaledTime, px = Screen.height / 1080f; bool reduced = Wp15Motion.Reduced;
            for (int i = 0; i < Pool; i++)
            {
                if (!p[i].on) continue;
                float k = (now - p[i].start) / Life;
                if (k >= 1f || !cam) { p[i].on = false; root[i].gameObject.SetActive(false); continue; }
                Vector3 w = p[i].follow ? p[i].follow.position : p[i].at;
                var sp = cam.WorldToScreenPoint(w + Vector3.up * 2.2f);
                if (sp.z < 0f) { root[i].localScale = Vector3.zero; continue; }
                root[i].localScale = Vector3.one; root[i].anchoredPosition = new Vector2(sp.x, sp.y);
                float fade = k < .55f ? 1f : 1f - (k - .55f) / .45f;
                float icon = 56f * px, rise = reduced ? 0f : 46f * px * (1f - (1f - k) * (1f - k));
                iconRt[i].sizeDelta = new Vector2(icon, icon); iconRt[i].anchoredPosition = new Vector2(0, 30f * px + rise);
                var ic = iconImg[i].color; ic.a = fade; iconImg[i].color = ic;
                float ring = (reduced ? 90f : Mathf.Lerp(30f, 130f, 1f - (1f - k) * (1f - k))) * px;
                ringRt[i].sizeDelta = new Vector2(ring, ring * .55f); ringRt[i].anchoredPosition = new Vector2(0, -60f * px);   // flat ring at the feet
                var rc = ringImg[i].color; rc.a = .9f * (1f - k); ringImg[i].color = rc;
            }
        }
    }

    /// <summary>Hooligan crew: pings every member whose AgentController.OrderRevision changed (an accepted order) since the last check.</summary>
    public static class Wp15OrderPings
    {
        static readonly Dictionary<AgentController, int> seen = new Dictionary<AgentController, int>();
        /// <summary>Icon of the last WP15 command tile pressed (Wp15HudBridge), used for 3 s; otherwise a move.</summary>
        public static string LastCommand = "move"; public static float LastCommandAt = -10f;

        public static void Tick(IReadOnlyList<AgentController> crew)
        {
            if (!Wp15SimpleHud.Enabled || crew == null) return;
            Wp15CrewDamage.Tick(crew);   // 24 Dec flair: red vignette pulse when the crew takes damage
            string icon = Time.unscaledTime - LastCommandAt < 3f ? LastCommand : "move";
            int pinged = 0;
            for (int i = 0; i < crew.Count; i++)
            {
                var a = crew[i]; if (!a) continue;
                int rev = a.OrderRevision;
                if (seen.TryGetValue(a, out int old))
                {
                    if (old != rev && a.IsAlive) { if (pinged == 0) Wp15Juice.MapBurst(a.CommandDestination, Wp15Theme.Current.firm); Wp15WorldPing.Ping(a.transform, a.transform.position, icon, Wp15Theme.Current.firm, pinged == 0); pinged++; }
                    if (old != rev) seen[a] = rev;
                }
                else seen.Add(a, rev);
            }
            if (seen.Count > 64) seen.Clear();   // scene change: forget dead references
        }
    }
}
