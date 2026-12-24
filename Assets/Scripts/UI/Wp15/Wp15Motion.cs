using UnityEngine;
using UnityEngine.UI;

namespace HooliganManager.UIKit.Wp15
{
    /// <summary>
    /// WP15 motion layer: pop with overshoot, slide, fade, punch, shake, press squash and lift, driven by one runner with a fixed
    /// pool (no per-frame allocations, no coroutines, no closures). Uses unscaled time so it also runs while the game is paused.
    /// When GameFeedback.ReducedMotion is on every call snaps straight to its end state.
    /// Timings follow the mockup motion tokens: pop 320 ms back-out (0.6 → 1.08 → 1), press 90 ms, stagger 60–80 ms, shake 180 ms.
    /// </summary>
    [DefaultExecutionOrder(-50)]
    public sealed class Wp15Motion : MonoBehaviour
    {
        public const float PopTime = .32f, SlideTime = .28f, FadeTime = .18f, PressTime = .09f, PunchTime = .26f, ShakeTime = .18f;
        public const float Stagger = .07f;
        const float SlideOvershoot = 1.15f;
        const int Capacity = 256;

        enum Kind : byte { Scale, Position, Alpha, Punch, Shake, Count, Bounce, Wobble }
        public enum Ease : byte { OutBack, OutCubic, InCubic, Linear, OutElastic }

        struct Tween
        {
            public bool active; public Kind kind; public Ease ease;
            public RectTransform rt; public CanvasGroup group;
            public float start, duration; public Vector3 from, to; public float amount;
            public TMPro.TMP_Text text; public string format;   // Count only
        }

        static Wp15Motion runner;
        static readonly Tween[] tweens = new Tween[Capacity];
        static int highWater;

        public static bool Reduced => GameFeedback.ReducedMotion;

        static void EnsureRunner()
        {
            if (runner || !Application.isPlaying) return;
            var go = new GameObject("WP15 Motion");
            go.hideFlags = HideFlags.HideInHierarchy;
            DontDestroyOnLoad(go);
            runner = go.AddComponent<Wp15Motion>();
        }

        // ---------- public API ----------

        /// <summary>Scale <paramref name="from"/> → 1 with overshoot (entry pop).</summary>
        public static void Pop(RectTransform rt, float delay = 0f, float from = .6f, float duration = PopTime)
        {
            if (!rt) return;
            Start(Kind.Scale, Ease.OutBack, rt, null, delay, duration, Vector3.one * from, Vector3.one, 1.7f);
        }

        /// <summary>Pop plus fade-in of the group on the same object.</summary>
        public static void PopIn(RectTransform rt, CanvasGroup group, float delay = 0f, float from = .6f)
        {
            Pop(rt, delay, from);
            if (group) FadeTo(group, 0f, 1f, PopTime * .6f, delay);
        }

        /// <summary>Scale to a value (exits: 1 → 0.9).</summary>
        public static void ScaleTo(RectTransform rt, float to, float duration, float delay = 0f, Ease ease = Ease.OutCubic)
        {
            if (!rt) return;
            Start(Kind.Scale, ease, rt, null, delay, duration, rt.localScale, Vector3.one * to, 1.7f);
        }

        /// <summary>Slide from (current anchored position + offset) to the current anchored position.</summary>
        public static void SlideIn(RectTransform rt, Vector2 offset, float delay = 0f, float duration = SlideTime)
        {
            if (!rt) return;
            Vector3 home = Home(rt);
            Start(Kind.Position, Ease.OutBack, rt, null, delay, duration, home + (Vector3)offset, home, SlideOvershoot);   // 23 Dec juice: slide lands with a small overshoot
        }

        /// <summary>Slide from the current anchored position by an offset (exits).</summary>
        public static void SlideOut(RectTransform rt, Vector2 offset, float delay = 0f, float duration = .16f)
        {
            if (!rt) return;
            Vector3 home = Home(rt);
            Start(Kind.Position, Ease.InCubic, rt, null, delay, duration, home, home + (Vector3)offset, 0f);
        }

        /// <summary>Move the anchored position to <paramref name="target"/> (lifts, tab underline, knob).</summary>
        public static void MoveTo(RectTransform rt, Vector2 target, float duration, float delay = 0f, Ease ease = Ease.OutBack)
        {
            if (!rt) return;
            Start(Kind.Position, ease, rt, null, delay, duration, Home(rt), target, 1.4f);
        }

        public static void FadeTo(CanvasGroup g, float from, float to, float duration = FadeTime, float delay = 0f)
        {
            if (!g) return;
            Start(Kind.Alpha, Ease.OutCubic, null, g, delay, duration, new Vector3(from, 0, 0), new Vector3(to, 0, 0), 0f);
        }

        /// <summary>Quick scale punch 1 → amount → 1 (currency chip on change, reward land).</summary>
        public static void Punch(RectTransform rt, float amount = 1.15f, float duration = PunchTime)
        {
            if (!rt) return;
            Start(Kind.Punch, Ease.Linear, rt, null, 0f, duration, Vector3.one, Vector3.one, amount);
        }

        /// <summary>Positional shake that decays back to the start position (impact, rewards, denied tap).</summary>
        public static void Shake(RectTransform rt, float pixels = 8f, float duration = ShakeTime, float delay = 0f)
        {
            if (!rt || Reduced) return;
            Vector3 home = Home(rt);
            Start(Kind.Shake, Ease.Linear, rt, null, delay, duration, home, home, pixels);
        }

        /// <summary>Button squash: down = 0.92 fast (the face also sinks, Wp15Button), up = bounce 1.05 → 1.0.</summary>
        public static void Press(RectTransform rt, bool down)
        {
            if (!rt) return;
            if (down) Start(Kind.Scale, Ease.OutCubic, rt, null, 0f, PressTime, rt.localScale, new Vector3(.92f, .92f, 1f), 0f);   // 24 Dec motion pass: 0.92 squash
            else Start(Kind.Bounce, Ease.Linear, rt, null, 0f, .3f, rt.localScale, Vector3.one, 1.05f);   // release: 1.05 then settle at 1.0
        }

        /// <summary>Entry stagger: each item slides in by <paramref name="offset"/> and fades, <paramref name="step"/> seconds apart.</summary>
        public static void StaggerIn(RectTransform[] items, Vector2 offset, float delay = 0f, float step = Stagger)
        {
            if (items == null) return;
            for (int i = 0; i < items.Length; i++)
            {
                var rt = items[i]; if (!rt || !rt.gameObject.activeInHierarchy) continue;
                SlideIn(rt, offset, delay + i * step);
                var g = rt.GetComponent<CanvasGroup>(); if (g) FadeTo(g, 0f, 1f, SlideTime, delay + i * step);
            }
        }

        /// <summary>Same as StaggerIn but with pops (cards dealing, reward items).</summary>
        /// <summary>
        /// 24 Dec motion pass 2: list entry = fade + 24 px rise + 0.96 → 1 scale, <paramref name="step"/> apart (40-60 ms).
        /// Each parent layout group is rebuilt once first, so items rise onto their laid-out positions (not to (0,0)).
        /// Edit mode / reduced motion: nothing moves (the items stay where they are, fully visible).
        /// </summary>
        public static void Rise(RectTransform[] items, float delay = 0f, float step = .05f)
        {
            if (items == null || !Application.isPlaying || Reduced) return;
            for (int i = 0; i < items.Length; i++)
            {
                var rt = items[i]; if (!rt || !rt.gameObject.activeInHierarchy) continue;
                float d = delay + i * step;
                // 25 Dec: layout children (grids, rows, tiles) never move: fade + a small scale pop only. Free rects also rise 24 px.
                bool laid = LayoutDriven(rt);
                if (!laid) SlideIn(rt, new Vector2(0, -24), d, .3f);
                FadeTo(Wp15Ui.Group(rt), 0f, 1f, .22f, d);
                float s0 = laid ? .9f : .96f; rt.localScale = new Vector3(s0, s0, 1f); ScaleTo(rt, 1f, .3f, d);
            }
        }

        /// <summary>Slide + fade one element in from <paramref name="offset"/> (side panels, tab content). No-op in edit mode / reduced motion.</summary>
        public static void In(Component c, Vector2 offset, float delay = 0f)
        {
            if (!c || !Application.isPlaying || Reduced) return;
            var rt = (RectTransform)c.transform;
            SlideIn(rt, offset, delay); FadeTo(Wp15Ui.Group(rt), 0f, 1f, .22f, delay);
        }

        public static void StaggerPop(RectTransform[] items, float delay = 0f, float step = .09f, float from = .6f)
        {
            if (items == null) return;
            for (int i = 0; i < items.Length; i++) if (items[i] && items[i].gameObject.activeInHierarchy) Pop(items[i], delay + i * step, from);
        }

        // ---------- 23 Dec juice: screen open, count-up, burst, screen shake ----------

        /// <summary>Whole screen / panel open: scale punch from <paramref name="from"/> with overshoot plus fade-in.</summary>
        public static void Open(RectTransform rt, CanvasGroup group, float delay = 0f, float from = .94f)
        {
            if (!rt) return;
            Start(Kind.Scale, Ease.OutBack, rt, null, delay, PopTime, Vector3.one * from, Vector3.one, 2.2f);
            if (group) FadeTo(group, 0f, 1f, FadeTime + .04f, delay);
        }

        /// <summary>
        /// Counts a number up on a TMP text (rewards, scores). <paramref name="format"/> is a TMP SetText format such as
        /// "+{0:0}" or "{0:0} XP": no string is built per frame. Reduced motion writes the end value at once.
        /// </summary>
        public static void CountUp(TMPro.TMP_Text text, float from, float to, float duration = .7f, float delay = 0f, string format = "{0:0}")
        {
            if (!text) return;
            Start(Kind.Count, Ease.OutCubic, null, null, delay, duration, new Vector3(from, 0, 0), new Vector3(to, 0, 0), 0f, text, format);
        }

        /// <summary>Small shake of the whole screen (the safe-area root of the canvas <paramref name="anyChild"/> is on). Big rewards, defeats.</summary>
        public static void ScreenShake(Transform anyChild, float pixels = 14f, float duration = .26f, float delay = 0f)
        {
            if (!anyChild || Reduced) return;
            var canvas = anyChild.GetComponentInParent<Canvas>(); if (!canvas) return;
            var root = canvas.rootCanvas.transform;
            var target = root.childCount > 0 ? root.GetChild(0) as RectTransform : null;   // Wp15Ui puts SafeArea first
            if (target) Shake(target, pixels, duration, delay);
        }

        const int Sparks = 48;
        static RectTransform[] spark;
        static UnityEngine.UI.Image[] sparkImage;
        static RectTransform sparkLayer;
        static int sparkNext;

        /// <summary>
        /// Particle burst at <paramref name="at"/>: <paramref name="count"/> diamonds fly out and shrink (pooled, 48 max,
        /// drawn on a top overlay canvas). Skipped under reduced motion.
        /// </summary>
        public static void Burst(RectTransform at, Color color, int count = 16, float delay = 0f, float radius = 220f)
        {
            if (!at || Reduced || !Application.isPlaying) return;
            var canvas = at.GetComponentInParent<Canvas>(); if (!canvas) return;
            canvas = canvas.rootCanvas;
            Camera cam = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
            Vector2 screen = RectTransformUtility.WorldToScreenPoint(cam, at.position);
            EnsureSparks();
            float px = Screen.height / 1080f;   // the mockup is 1080 tall; sparks are drawn in screen pixels
            count = Mathf.Min(count, Sparks);
            for (int i = 0; i < count; i++)
            {
                int s = sparkNext; sparkNext = (sparkNext + 1) % Sparks;
                var rt = spark[s]; sparkImage[s].color = i % 3 == 2 ? Color.white : color;
                float size = (14f + 12f * Random.value) * px; rt.sizeDelta = new Vector2(size, size);
                float angle = (i + Random.value * .6f) / count * Mathf.PI * 2f;
                float dist = radius * (.55f + .45f * Random.value) * px;
                Vector3 end = screen + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * dist;
                float d = .45f + .2f * Random.value;
                Start(Kind.Position, Ease.OutCubic, rt, null, delay, d, screen, end, 0f);
                Start(Kind.Scale, Ease.InCubic, rt, null, delay, d, Vector3.one * 1.2f, Vector3.zero, 0f);
            }
        }

        /// <summary>
        /// Counts up a label that shows a plain number such as "+500", "x3", "84" or "250 XP" (parsed once, here).
        /// Labels with separators or other text are left as they are. Returns true when it counts.
        /// </summary>
        public static bool TryCountUp(TMPro.TMP_Text text, string shown, float delay = 0f, float duration = .7f)
        {
            if (!text || string.IsNullOrEmpty(shown)) return false;
            int a = 0; while (a < shown.Length && (shown[a] == '+' || shown[a] == 'x' || shown[a] == '\u00D7' || shown[a] == ' ')) a++;
            int b = a; while (b < shown.Length && char.IsDigit(shown[b])) b++;
            if (b == a || b - a > 7) return false;
            string rest = shown.Substring(b);
            if (rest.IndexOfAny(new[] { '{', '}', ',', '.', '/', ':' }) >= 0 || (rest.Length > 0 && char.IsDigit(rest[0]))) return false;
            float to = float.Parse(shown.Substring(a, b - a), System.Globalization.CultureInfo.InvariantCulture);
            if (to < 2f) return false;
            CountUp(text, 0f, to, duration, delay, shown.Substring(0, a) + "{0:0}" + rest);
            return true;
        }

        static void EnsureSparks()
        {
            if (sparkLayer) return;
            var go = new GameObject("WP15 Burst", typeof(RectTransform), typeof(Canvas));
            DontDestroyOnLoad(go);
            var c = go.GetComponent<Canvas>(); c.renderMode = RenderMode.ScreenSpaceOverlay; c.sortingOrder = 32000;   // above every HUD and popup, no raycaster
            sparkLayer = (RectTransform)go.transform;
            spark = new RectTransform[Sparks]; sparkImage = new UnityEngine.UI.Image[Sparks];
            for (int i = 0; i < Sparks; i++)
            {
                var s = new GameObject("Spark", typeof(RectTransform), typeof(UnityEngine.UI.Image));
                var rt = (RectTransform)s.transform; rt.SetParent(sparkLayer, false);
                rt.anchorMin = rt.anchorMax = Vector2.zero; rt.pivot = new Vector2(.5f, .5f);
                rt.localRotation = Quaternion.Euler(0, 0, 45f); rt.localScale = Vector3.zero;
                var img = s.GetComponent<UnityEngine.UI.Image>(); img.raycastTarget = false;
                spark[i] = rt; sparkImage[i] = img;
            }
        }

        /// <summary>Big reward moment: count-up on <paramref name="value"/>, punch, burst, small screen shake.</summary>
        public static void RewardLand(TMPro.TMP_Text value, float amount, Color color, float delay = 0f, string format = "+{0:0}", bool big = true)
        {
            if (!value) return;
            CountUp(value, 0f, amount, .7f, delay, format);
            var rt = value.rectTransform;
            Start(Kind.Punch, Ease.Linear, rt, null, delay + .7f, PunchTime, Vector3.one, Vector3.one, 1.25f);
            Burst(rt, color, big ? 18 : 10, delay + .7f);
            if (big) ScreenShake(rt, 10f, .22f, delay + .7f);
        }

        /// <summary>Rotation wobble around z that decays to 0 (hero button idle, unlock pops). <paramref name="degrees"/> = first swing.</summary>
        public static void Wobble(RectTransform rt, float degrees = 5f, float duration = .5f, float delay = 0f)
        {
            if (!rt || Reduced) return;
            Start(Kind.Wobble, Ease.Linear, rt, null, delay, duration, Vector3.zero, Vector3.zero, degrees);
        }

        /// <summary>Scale 0 → overshoot → 1 with a wobble: a new thing appears (HUD unlock, reward icon).</summary>
        public static void PopNew(RectTransform rt, float delay = 0f)
        {
            if (!rt) return;
            Start(Kind.Scale, Ease.OutBack, rt, null, delay, .42f, Vector3.one * .2f, Vector3.one, 2.4f);
            Wobble(rt, 7f, .55f, delay + .12f);
        }

        /// <summary>
        /// Light sweep across a logo / crest, clipped to the sprite's own shape (stencil mask on a copy of the sprite), every
        /// <paramref name="period"/> s. One extra masked draw; off under reduced motion (Wp15Shine).
        /// </summary>
        public static Wp15Shine LogoShine(UnityEngine.UI.Image logo, float period = 3.2f, float delay = .5f)
        {
            if (!logo || !logo.sprite) return null;
            var maskImg = Wp15Ui.Image("ShineMask", logo.transform, logo.sprite, Color.white);
            Wp15Ui.Fill(maskImg.rectTransform); maskImg.preserveAspect = logo.preserveAspect; maskImg.raycastTarget = false;
            maskImg.gameObject.AddComponent<UnityEngine.UI.Mask>().showMaskGraphic = false;
            var band = Wp15Ui.Image("Shine", maskImg.transform, Wp15Atlas.Get("shine"), new Color(1, 1, 1, .6f));
            band.raycastTarget = false;
            var rt = band.rectTransform; rt.anchorMin = new Vector2(0, 0); rt.anchorMax = new Vector2(0, 1); rt.pivot = new Vector2(.5f, .5f);
            rt.sizeDelta = new Vector2(110, 80); rt.localRotation = Quaternion.Euler(0, 0, -18f);
            var s = maskImg.gameObject.AddComponent<Wp15Shine>(); s.band = rt; s.period = period; s.delay = delay; s.sweep = .8f;
            return s;
        }

        /// <summary>Snaps every tween on the object (rect or group) to its end state (tap-to-skip).</summary>
        public static void Complete(Object target)
        {
            for (int i = 0; i < highWater; i++)
                if (tweens[i].active && ((Object)tweens[i].rt == target || (Object)tweens[i].group == target)) Finish(i, true);
        }

        /// <summary>True while a scale-type tween (pop, press, punch, bounce) runs on <paramref name="t"/>; idle loops skip those frames.</summary>
        public static bool IsScaling(Transform t)
        {
            for (int i = 0; i < highWater; i++)
                if (tweens[i].active && (Transform)tweens[i].rt == t && (tweens[i].kind == Kind.Scale || tweens[i].kind == Kind.Punch || tweens[i].kind == Kind.Bounce)) return true;
            return false;
        }

        /// <summary>Stops every tween on the object and leaves it where it is.</summary>
        public static void Kill(Object target)
        {
            for (int i = 0; i < highWater; i++)
                if (tweens[i].active && ((Object)tweens[i].rt == target || (Object)tweens[i].group == target)) Finish(i, false);
        }

        // ---------- runner ----------

        /// <summary>True when a parent layout group (or a ScrollRect content fitter) positions this rect.</summary>
        public static bool LayoutDriven(RectTransform rt)
        {
            if (!rt) return false;
            var p = rt.parent; if (!p) return false;
            var lg = p.GetComponent<UnityEngine.UI.LayoutGroup>(); if (!lg || !lg.enabled) return false;
            var le = rt.GetComponent<UnityEngine.UI.LayoutElement>(); return !(le && le.ignoreLayout);
        }

        static Vector3 Home(RectTransform rt)
        {
            // a running position/shake tween already knows the resting position; use it so repeated entries never drift
            for (int i = 0; i < highWater; i++)
                if (tweens[i].active && tweens[i].rt == rt && (tweens[i].kind == Kind.Position || tweens[i].kind == Kind.Shake)) return tweens[i].to;
            return rt.anchoredPosition;
        }

        static void Start(Kind kind, Ease ease, RectTransform rt, CanvasGroup g, float delay, float duration, Vector3 from, Vector3 to, float amount, TMPro.TMP_Text text = null, string format = null)
        {
            bool positional = kind == Kind.Position || kind == Kind.Shake;
            // 25 Dec (18:9 layout bug): a layout group owns its children's positions. A position tween on such a child captured the
            // pre-layout position (canvas not sized yet), wrote it every frame and left it there: cards in one column, rows behind the
            // tabs, tiles at (0,0). Layout children get scale/alpha motion only; their position is never animated.
            if (positional && LayoutDriven(rt)) return;
            bool scalar = kind == Kind.Scale || kind == Kind.Punch || kind == Kind.Bounce;
            int slot = -1;
            for (int i = 0; i < highWater; i++)
            {
                ref var t = ref tweens[i];
                if (!t.active) { if (slot < 0) slot = i; continue; }
                bool same = text ? t.text == text : g ? t.group == g : t.rt == rt && ((positional && (t.kind == Kind.Position || t.kind == Kind.Shake)) || (scalar && (t.kind == Kind.Scale || t.kind == Kind.Punch || t.kind == Kind.Bounce)) || (kind == Kind.Wobble && t.kind == Kind.Wobble));
                if (same) { t.active = false; if (slot < 0) slot = i; }
            }
            if (Reduced || !Application.isPlaying)
            {
                Apply(kind, rt, g, kind == Kind.Shake ? from : to, 1f, amount, true, text, format);
                return;
            }
            if (slot < 0) { if (highWater >= Capacity) { Apply(kind, rt, g, to, 1f, amount, true, text, format); return; } slot = highWater++; }
            EnsureRunner();
            tweens[slot] = new Tween { active = true, kind = kind, ease = ease, rt = rt, group = g, start = Time.unscaledTime + delay, duration = Mathf.Max(.01f, duration), from = from, to = to, amount = amount, text = text, format = format };
            Apply(kind, rt, g, from, 0f, amount, false, text, format);    // hold the start pose during the delay (no first-frame flash)
        }

        void Update()
        {
            float now = Time.unscaledTime;
            int top = 0;
            for (int i = 0; i < highWater; i++)
            {
                ref var t = ref tweens[i];
                if (!t.active) continue;
                top = i + 1;
                if (t.kind == Kind.Count ? !t.text : (t.rt == null && t.group == null) || (t.kind != Kind.Alpha && !t.rt) || (t.kind == Kind.Alpha && !t.group)) { t.active = false; continue; }
                if (now < t.start) continue;
                float k = Mathf.Clamp01((now - t.start) / t.duration);
                if (k >= 1f) { Finish(i, true); continue; }
                float e = Evaluate(t.ease, k, t.amount);
                Vector3 v = t.kind == Kind.Alpha || t.kind == Kind.Scale || t.kind == Kind.Position || t.kind == Kind.Count ? Vector3.LerpUnclamped(t.from, t.to, e) : t.from;
                Apply(t.kind, t.rt, t.group, v, k, t.amount, false, t.text, t.format);
            }
            highWater = top;
        }

        static void Finish(int i, bool snapToEnd)
        {
            ref var t = ref tweens[i];
            if (snapToEnd) Apply(t.kind, t.rt, t.group, t.kind == Kind.Shake ? t.from : t.to, 1f, t.amount, true, t.text, t.format);
            t.active = false; t.rt = null; t.group = null; t.text = null;
        }

        static void Apply(Kind kind, RectTransform rt, CanvasGroup g, Vector3 v, float k, float amount, bool end, TMPro.TMP_Text text = null, string format = null)
        {
            switch (kind)
            {
                case Kind.Scale: if (rt) rt.localScale = v; break;
                case Kind.Position: if (rt) rt.anchoredPosition = v; break;
                case Kind.Alpha: if (g) g.alpha = v.x; break;
                case Kind.Count: if (text) text.SetText(format ?? "{0:0}", end ? v.x : Mathf.Floor(v.x)); break;   // SetText(string, float) formats without allocating
                case Kind.Punch:
                    if (!rt) break;
                    float p = end ? 1f : 1f + (amount - 1f) * Mathf.Sin(k * Mathf.PI) * (1f - k * .35f);
                    rt.localScale = new Vector3(p, p, 1f); break;
                case Kind.Bounce:
                    if (!rt) break;
                    if (end) { rt.localScale = v; break; }
                    if (k < .35f) { float a = 1f - k / .35f; rt.localScale = Vector3.LerpUnclamped(v, Vector3.one * amount, 1f - a * a * a); }   // v = from (start pose)
                    else { float b = Evaluate(Ease.OutBack, (k - .35f) / .65f, 1.2f); rt.localScale = Vector3.LerpUnclamped(Vector3.one * amount, Vector3.one, b); }
                    break;
                case Kind.Wobble:
                    if (!rt) break;
                    rt.localRotation = end ? Quaternion.identity : Quaternion.Euler(0f, 0f, amount * Mathf.Sin(k * Mathf.PI * 4f) * (1f - k));
                    break;
                case Kind.Shake:
                    if (!rt) break;
                    if (end) { rt.anchoredPosition = v; break; }
                    float decay = 1f - k;
                    float ox = Mathf.Sin(k * 47f) * amount * decay, oy = Mathf.Cos(k * 39f) * amount * .6f * decay;
                    rt.anchoredPosition = new Vector2(v.x + ox, v.y + oy); break;
            }
        }

        static float Evaluate(Ease ease, float x, float s)
        {
            switch (ease)
            {
                case Ease.OutBack: { float c3 = s + 1f, y = x - 1f; return 1f + c3 * y * y * y + s * y * y; }
                case Ease.OutCubic: { float y = 1f - x; return 1f - y * y * y; }
                case Ease.InCubic: return x * x * x;
                case Ease.OutElastic: return x <= 0f ? 0f : x >= 1f ? 1f : Mathf.Pow(2f, -10f * x) * Mathf.Sin((x * 10f - .75f) * (2f * Mathf.PI / 3f)) + 1f;
                default: return x;
            }
        }

        void OnDestroy() { if (runner == this) runner = null; }
    }

    /// <summary>
    /// 24 Dec motion pass: hero CTA heartbeat (PLAY, START). Every <see cref="period"/> seconds a punch 1 → 1.07 plus a small
    /// wobble; the shine sweep comes from Wp15Button.Primary. Skips while the button is pressed or tweening; off under reduced motion.
    /// </summary>
    public sealed class Wp15Heartbeat : MonoBehaviour
    {
        public float period = 3f, punch = 1.07f, degrees = 3.5f;
        float next;
        void OnEnable() => next = Time.unscaledTime + 1.2f;
        void Update()
        {
            if (Time.unscaledTime < next) return;
            next = Time.unscaledTime + period;
            if (Wp15Motion.Reduced || Wp15Motion.IsScaling(transform)) return;
            var rt = (RectTransform)transform;
            Wp15Motion.Punch(rt, punch, .34f);
            Wp15Motion.Wobble(rt, degrees, .5f, .04f);
        }
        void OnDisable() { transform.localRotation = Quaternion.identity; }
    }
    /// <summary>24 Dec motion pass 2: idle float (emblems): a slow bob and a slight sway. Writes only position / rotation; off under reduced motion.</summary>
    public sealed class Wp15Float : MonoBehaviour
    {
        public float pixels = 10f, period = 3.4f, degrees = 1.5f;
        Vector2 home; bool hasHome; float phase;
        void OnEnable() { phase = transform.GetSiblingIndex() * .9f + (transform.parent ? transform.parent.GetSiblingIndex() * 1.3f : 0f); }
        void LateUpdate()
        {
            var rt = (RectTransform)transform;
            if (!hasHome) { home = rt.anchoredPosition; hasHome = true; }
            if (Wp15Motion.Reduced) { rt.anchoredPosition = home; rt.localRotation = Quaternion.identity; return; }
            float t = Time.unscaledTime + phase;
            rt.anchoredPosition = home + new Vector2(0f, Mathf.Sin(t * Mathf.PI * 2f / period) * pixels);
            rt.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(t * Mathf.PI * 2f / (period * 1.6f)) * degrees);
        }
        void OnDisable() { if (!hasHome) return; ((RectTransform)transform).anchoredPosition = home; transform.localRotation = Quaternion.identity; }
    }

    /// <summary>24 Dec motion pass 2: a card flips in (x scale 0 → 1 with a small overshoot), then the component removes itself.</summary>
    public sealed class Wp15Flip : MonoBehaviour
    {
        float t0, duration;
        public static void In(RectTransform rt, float delay, float duration = .38f)
        {
            if (!rt || !Application.isPlaying || Wp15Motion.Reduced) return;
            var f = rt.gameObject.AddComponent<Wp15Flip>(); f.t0 = Time.unscaledTime + delay; f.duration = duration;
            var s = rt.localScale; rt.localScale = new Vector3(0f, s.y, s.z);
        }
        void Update()
        {
            float k = (Time.unscaledTime - t0) / duration; if (k < 0f) return;
            k = Mathf.Clamp01(k); float u = k - 1f, e = 1f + 2.7f * u * u * u + 1.7f * u * u;   // ease-out-back
            var s = transform.localScale; transform.localScale = new Vector3(k >= 1f ? 1f : e, s.y, s.z);
            if (k >= 1f) Destroy(this);
        }
    }
    /// <summary>
    /// 24 Dec HUD juice: one-shot overlays on an existing element. A soft glow that swells and fades (newly unlocked tile,
    /// completed goal), an icon that flashes (locked tile), and radio static (alpha flicker on an overlay, never on the card's own group).
    /// The overlays remove themselves; nothing runs per frame once they are done. Reduced motion / edit mode: no overlay.
    /// </summary>
    public static class Wp15HudFx
    {
        public static void GlowOnce(RectTransform rt, Color color, float pad = 40f, float delay = 0f)
        {
            if (!rt || !Application.isPlaying || Wp15Motion.Reduced) return;
            var g = Wp15Ui.Image("GlowOnce", rt, Wp15Atlas.Get("glow"), new Color(color.r, color.g, color.b, .85f)); g.raycastTarget = false;
            Wp15Ui.Fill(g.rectTransform, -pad, -pad, -pad, -pad); g.transform.SetAsFirstSibling();
            var cg = Wp15Ui.Group(g); cg.alpha = 0f;
            Wp15Motion.FadeTo(cg, 0f, 1f, .15f, delay); Wp15Motion.FadeTo(cg, 1f, 0f, .5f, delay + .35f);
            g.gameObject.AddComponent<Wp15DelayedDestroy>().At(delay + .9f);
        }

        public static void FlashIcon(RectTransform rt, Sprite icon, float size)
        {
            if (!rt || !icon || !Application.isPlaying || Wp15Motion.Reduced) return;
            var old = rt.Find("FlashIcon"); if (old) Object.Destroy(old.gameObject);
            var i = Wp15Ui.Image("FlashIcon", rt, Wp15Anchor.Center, 0, 0, size, size, icon, Color.white); i.preserveAspect = true; i.raycastTarget = false;
            var cg = Wp15Ui.Group(i); Wp15Motion.Pop(i.rectTransform, 0f, .5f, .2f); Wp15Motion.FadeTo(cg, 1f, 0f, .3f, .35f);
            i.gameObject.AddComponent<Wp15DelayedDestroy>().At(.7f);
        }

        public static void Static(RectTransform card)
        {
            if (!card || !Application.isPlaying || Wp15Motion.Reduced) return;
            var t = card.Find("RadioStatic"); Wp15RadioStatic s;
            if (t) s = t.GetComponent<Wp15RadioStatic>();
            else
            {
                var img = Wp15Ui.Image("RadioStatic", card, null, new Color(.85f, .9f, 1f, 0f)); img.raycastTarget = false; Wp15Ui.Fill(img.rectTransform);
                s = img.gameObject.AddComponent<Wp15RadioStatic>(); s.img = img;
            }
            if (s) s.Play();
        }
    }

    /// <summary>0.4 s of radio static: the overlay flickers on a fixed pattern, then rests invisible and switches its Update off.</summary>
    public sealed class Wp15RadioStatic : MonoBehaviour
    {
        public Image img; float t0;
        public void Play() { t0 = Time.unscaledTime; enabled = true; transform.SetAsLastSibling(); }
        void Update()
        {
            if (!img) { enabled = false; return; }
            float k = Time.unscaledTime - t0; var c = img.color;
            if (k >= .4f) { c.a = 0f; img.color = c; enabled = false; return; }
            int step = (int)(k * 30f);
            c.a = (step * 7 % 5) switch { 0 => .32f, 1 => .05f, 2 => .22f, 3 => 0f, _ => .14f } * (1f - k / .4f);
            img.color = c;
        }
    }
}
