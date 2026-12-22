using UnityEngine;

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
        const int Capacity = 256;

        enum Kind : byte { Scale, Position, Alpha, Punch, Shake }
        public enum Ease : byte { OutBack, OutCubic, InCubic, Linear, OutElastic }

        struct Tween
        {
            public bool active; public Kind kind; public Ease ease;
            public RectTransform rt; public CanvasGroup group;
            public float start, duration; public Vector3 from, to; public float amount;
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
            Start(Kind.Position, Ease.OutCubic, rt, null, delay, duration, home + (Vector3)offset, home, 0f);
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

        /// <summary>Button squash: down = 0.94 fast, up = spring back with overshoot.</summary>
        public static void Press(RectTransform rt, bool down)
        {
            if (!rt) return;
            if (down) Start(Kind.Scale, Ease.OutCubic, rt, null, 0f, PressTime, rt.localScale, new Vector3(.94f, .92f, 1f), 0f);
            else Start(Kind.Scale, Ease.OutBack, rt, null, 0f, .22f, rt.localScale, Vector3.one, 2.2f);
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
        public static void StaggerPop(RectTransform[] items, float delay = 0f, float step = .09f, float from = .6f)
        {
            if (items == null) return;
            for (int i = 0; i < items.Length; i++) if (items[i] && items[i].gameObject.activeInHierarchy) Pop(items[i], delay + i * step, from);
        }

        /// <summary>Stops every tween on the object and leaves it where it is.</summary>
        public static void Kill(Object target)
        {
            for (int i = 0; i < highWater; i++)
                if (tweens[i].active && ((Object)tweens[i].rt == target || (Object)tweens[i].group == target)) Finish(i, false);
        }

        // ---------- runner ----------

        static Vector3 Home(RectTransform rt)
        {
            // a running position/shake tween already knows the resting position; use it so repeated entries never drift
            for (int i = 0; i < highWater; i++)
                if (tweens[i].active && tweens[i].rt == rt && (tweens[i].kind == Kind.Position || tweens[i].kind == Kind.Shake)) return tweens[i].to;
            return rt.anchoredPosition;
        }

        static void Start(Kind kind, Ease ease, RectTransform rt, CanvasGroup g, float delay, float duration, Vector3 from, Vector3 to, float amount)
        {
            bool positional = kind == Kind.Position || kind == Kind.Shake;
            bool scalar = kind == Kind.Scale || kind == Kind.Punch;
            int slot = -1;
            for (int i = 0; i < highWater; i++)
            {
                ref var t = ref tweens[i];
                if (!t.active) { if (slot < 0) slot = i; continue; }
                bool same = g ? t.group == g : t.rt == rt && ((positional && (t.kind == Kind.Position || t.kind == Kind.Shake)) || (scalar && (t.kind == Kind.Scale || t.kind == Kind.Punch)));
                if (same) { t.active = false; if (slot < 0) slot = i; }
            }
            if (Reduced || !Application.isPlaying)
            {
                Apply(kind, rt, g, kind == Kind.Shake ? from : to, 1f, amount, true);
                return;
            }
            if (slot < 0) { if (highWater >= Capacity) { Apply(kind, rt, g, to, 1f, amount, true); return; } slot = highWater++; }
            EnsureRunner();
            tweens[slot] = new Tween { active = true, kind = kind, ease = ease, rt = rt, group = g, start = Time.unscaledTime + delay, duration = Mathf.Max(.01f, duration), from = from, to = to, amount = amount };
            Apply(kind, rt, g, from, 0f, amount, false);    // hold the start pose during the delay (no first-frame flash)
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
                if ((t.rt == null && t.group == null) || (t.kind != Kind.Alpha && !t.rt) || (t.kind == Kind.Alpha && !t.group)) { t.active = false; continue; }
                if (now < t.start) continue;
                float k = Mathf.Clamp01((now - t.start) / t.duration);
                if (k >= 1f) { Finish(i, true); continue; }
                float e = Evaluate(t.ease, k, t.amount);
                Vector3 v = t.kind == Kind.Alpha || t.kind == Kind.Scale || t.kind == Kind.Position ? Vector3.LerpUnclamped(t.from, t.to, e) : t.from;
                Apply(t.kind, t.rt, t.group, v, k, t.amount, false);
            }
            highWater = top;
        }

        static void Finish(int i, bool snapToEnd)
        {
            ref var t = ref tweens[i];
            if (snapToEnd) Apply(t.kind, t.rt, t.group, t.kind == Kind.Shake ? t.from : t.to, 1f, t.amount, true);
            t.active = false; t.rt = null; t.group = null;
        }

        static void Apply(Kind kind, RectTransform rt, CanvasGroup g, Vector3 v, float k, float amount, bool end)
        {
            switch (kind)
            {
                case Kind.Scale: if (rt) rt.localScale = v; break;
                case Kind.Position: if (rt) rt.anchoredPosition = v; break;
                case Kind.Alpha: if (g) g.alpha = v.x; break;
                case Kind.Punch:
                    if (!rt) break;
                    float p = end ? 1f : 1f + (amount - 1f) * Mathf.Sin(k * Mathf.PI) * (1f - k * .35f);
                    rt.localScale = new Vector3(p, p, 1f); break;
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
}
