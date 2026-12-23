using UnityEngine;
using UnityEngine.UI;

namespace HooliganManager.UIKit.Wp15
{
    /// <summary>
    /// 24 Dec flair pass: the juice that is not a plain tween (those stay in Wp15Motion's pooled runner).
    /// One overlay canvas, fixed pools built once, one Update loop that only writes transforms and colours (no allocation, no layout):
    /// - Ripple: soft ring grows out of a tapped tile.
    /// - MapBurst: order-confirm burst ring on the map at the target (follows the world point, flat on the ground).
    /// - FlyToPill: reward icons arc into the currency pill, the pill bumps on each hit and the number counts up (Wp15CurrencyBar).
    /// - Wipe: diagonal team-colour band sweeps over the screen on a screen change.
    /// Everything is skipped in edit mode and under reduced motion (the end state is what matters there).
    /// </summary>
    [DefaultExecutionOrder(-40)]
    public sealed class Wp15Juice : MonoBehaviour
    {
        const int Ripples = 8, Bursts = 6, Flyers = 18;

        struct Fx { public bool on; public float start, life; public Vector3 world; public Vector2 a, b, c; public Color color; public float size; public int extra; }

        static Wp15Juice runner;
        RectTransform layer;
        readonly Fx[] ripple = new Fx[Ripples], burst = new Fx[Bursts], fly = new Fx[Flyers];
        readonly RectTransform[] rippleRt = new RectTransform[Ripples], burstRt = new RectTransform[Bursts], burstRt2 = new RectTransform[Bursts], flyRt = new RectTransform[Flyers];
        readonly Image[] rippleImg = new Image[Ripples], burstImg = new Image[Bursts], burstImg2 = new Image[Bursts], flyImg = new Image[Flyers];
        readonly RectTransform[] flyTarget = new RectTransform[Flyers];
        int nr, nb, nf;
        RectTransform wipeRt, wipeEdge; Image wipeImg; float wipeStart = -10f; const float WipeTime = .55f;

        static bool Live => Application.isPlaying && !Wp15Motion.Reduced;

        static Wp15Juice R
        {
            get
            {
                if (runner || !Application.isPlaying) return runner;
                var go = new GameObject("WP15 Juice", typeof(RectTransform), typeof(Canvas));
                DontDestroyOnLoad(go);
                var c = go.GetComponent<Canvas>(); c.renderMode = RenderMode.ScreenSpaceOverlay; c.sortingOrder = 31990;   // over HUDs, under the spark layer; no raycaster
                runner = go.AddComponent<Wp15Juice>(); runner.layer = (RectTransform)go.transform; runner.BuildPools();
                return runner;
            }
        }

        Image Make(string name, Sprite sp, out RectTransform rt)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            rt = (RectTransform)go.transform; rt.SetParent(layer, false);
            rt.anchorMin = rt.anchorMax = Vector2.zero; rt.pivot = new Vector2(.5f, .5f);
            var img = go.GetComponent<Image>(); img.sprite = sp; img.raycastTarget = false; img.preserveAspect = false;
            go.SetActive(false);
            return img;
        }

        void BuildPools()
        {
            var ring = Wp15StyleAtlas.Get("ripple") ?? Wp15Atlas.Get("ring");
            var br = Wp15StyleAtlas.Get("burstRing") ?? Wp15Atlas.Get("glow");
            for (int i = 0; i < Ripples; i++) rippleImg[i] = Make("Ripple", ring, out rippleRt[i]);
            for (int i = 0; i < Bursts; i++) { burstImg[i] = Make("Burst", br, out burstRt[i]); burstImg2[i] = Make("BurstRing", ring, out burstRt2[i]); }
            for (int i = 0; i < Flyers; i++) { flyImg[i] = Make("Fly", null, out flyRt[i]); flyImg[i].preserveAspect = true; }
            wipeImg = Make("Wipe", null, out wipeRt); wipeRt.localRotation = Quaternion.Euler(0, 0, -18f);
            var edge = Make("WipeEdge", null, out wipeEdge); edge.color = new Color(1, 1, 1, .85f);
            wipeEdge.SetParent(wipeRt, false); wipeEdge.anchorMin = new Vector2(1, 0); wipeEdge.anchorMax = new Vector2(1, 1); wipeEdge.sizeDelta = new Vector2(10, 0); wipeEdge.gameObject.SetActive(true);
        }

        static Vector2 ScreenOf(RectTransform rt)
        {
            var canvas = rt.GetComponentInParent<Canvas>(); if (!canvas) return Vector2.zero;
            canvas = canvas.rootCanvas;
            Camera cam = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
            return RectTransformUtility.WorldToScreenPoint(cam, rt.TransformPoint(rt.rect.center));
        }

        static readonly Vector3[] corners = new Vector3[4];
        static float ScreenSize(RectTransform rt)
        {
            var canvas = rt.GetComponentInParent<Canvas>(); if (!canvas) return 100f;
            canvas = canvas.rootCanvas;
            Camera cam = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
            rt.GetWorldCorners(corners);
            Vector2 a = RectTransformUtility.WorldToScreenPoint(cam, corners[0]), b = RectTransformUtility.WorldToScreenPoint(cam, corners[2]);
            return Mathf.Max(Mathf.Abs(b.x - a.x), Mathf.Abs(b.y - a.y));
        }

        // ---------------- API ----------------

        /// <summary>Soft ring grows out of the tapped control (command tiles, chunky buttons).</summary>
        public static void Ripple(RectTransform at, Color color)
        {
            if (!at || !Live) return; var r = R; if (!r) return;
            int i = r.nr; r.nr = (r.nr + 1) % Ripples;
            r.ripple[i] = new Fx { on = true, start = Time.unscaledTime, life = .38f, a = ScreenOf(at), color = color, size = ScreenSize(at) };
            r.rippleImg[i].color = color; r.rippleRt[i].gameObject.SetActive(true); r.rippleRt[i].SetAsLastSibling();
        }

        /// <summary>Order-confirm burst ring on the map at <paramref name="world"/> (flat on the ground, two rings, 0.55 s).</summary>
        public static void MapBurst(Vector3 world, Color color)
        {
            if (!Live) return; var r = R; if (!r) return;
            int i = r.nb; r.nb = (r.nb + 1) % Bursts;
            r.burst[i] = new Fx { on = true, start = Time.unscaledTime, life = .55f, world = world, color = color };
            r.burstImg[i].color = color; r.burstImg2[i].color = Color.white;
            r.burstRt[i].gameObject.SetActive(true); r.burstRt2[i].gameObject.SetActive(true);
        }

        /// <summary>
        /// Reward icons (<paramref name="count"/>, max 8) arc from <paramref name="from"/> into the currency pill of <paramref name="currency"/>;
        /// each hit bumps the pill. Without a currency bar on screen nothing flies.
        /// </summary>
        public static void FlyToPill(RectTransform from, Currency currency, int count = 6, float delay = 0f)
        {
            if (!from || !Live) return;
            var target = Wp15CurrencyBar.ChipFor(currency); if (!target) return;
            var r = R; if (!r) return;
            Vector2 a = ScreenOf(from), c = ScreenOf(target);
            var sp = Wp15Atlas.Currency(currency); float px = Screen.height / 1080f;
            count = Mathf.Clamp(count, 1, 8);
            for (int k = 0; k < count; k++)
            {
                int i = r.nf; r.nf = (r.nf + 1) % Flyers;
                Vector2 jitter = new Vector2(Random.Range(-90f, 90f), Random.Range(-60f, 60f)) * px;
                Vector2 mid = Vector2.Lerp(a, c, .35f) + new Vector2(Random.Range(-160f, 160f), 260f) * px;
                r.fly[i] = new Fx { on = true, start = Time.unscaledTime + delay + k * .07f, life = .62f, a = a + jitter, b = mid, c = c, size = 72f * px, extra = 0 };
                r.flyImg[i].sprite = sp; r.flyImg[i].color = Color.white; r.flyTarget[i] = target;
                r.flyRt[i].localScale = Vector3.zero; r.flyRt[i].gameObject.SetActive(true); r.flyRt[i].SetAsLastSibling();
            }
        }

        /// <summary>FlyToPill for a reward whose atlas sprite is "cur_cash" / "cur_supplies" / "cur_intel" / "cur_gems"; other sprites do nothing.</summary>
        public static void FlyReward(RectTransform from, string sprite, float delay = 0f)
        {
            if (string.IsNullOrEmpty(sprite) || !sprite.StartsWith("cur_")) return;
            Currency c;
            switch (sprite) { case "cur_cash": c = Currency.Cash; break; case "cur_gems": c = Currency.Gems; break; case "cur_supplies": c = Currency.Supplies; break; case "cur_intel": c = Currency.Intel; break; default: return; }
            FlyToPill(from, c, 6, delay);
        }

        /// <summary>Diagonal team-colour wipe over the whole screen (0.55 s). Police = blue, Hooligan = green; a white edge leads.</summary>
        public static void Wipe(bool police)
        {
            if (!Live) return; var r = R; if (!r) return;
            if (Time.unscaledTime - r.wipeStart < WipeTime) return;   // one wipe per change
            r.wipeStart = Time.unscaledTime;
            var c = Wp15Style.TeamBase(police); c.a = .96f; r.wipeImg.color = c;
            float d = Mathf.Sqrt(Screen.width * (float)Screen.width + Screen.height * (float)Screen.height);
            r.wipeRt.sizeDelta = new Vector2(d * 1.1f, d * 1.4f);
            r.wipeRt.gameObject.SetActive(true); r.wipeRt.SetAsLastSibling();
            Wp15Fx.Sfx(Wp15Fx.Cue.Whoosh);
        }

        // ---------------- runner ----------------

        void Update()
        {
            float now = Time.unscaledTime;
            for (int i = 0; i < Ripples; i++)
            {
                if (!ripple[i].on) continue;
                float k = (now - ripple[i].start) / ripple[i].life;
                if (k >= 1f) { ripple[i].on = false; rippleRt[i].gameObject.SetActive(false); continue; }
                float e = 1f - (1f - k) * (1f - k) * (1f - k);
                float s = ripple[i].size * Mathf.Lerp(.55f, 1.55f, e);
                rippleRt[i].anchoredPosition = ripple[i].a; rippleRt[i].sizeDelta = new Vector2(s, s);
                var c = ripple[i].color; c.a = .85f * (1f - k); rippleImg[i].color = c;
            }

            Camera cam = null; float px = Screen.height / 1080f;
            for (int i = 0; i < Bursts; i++)
            {
                if (!burst[i].on) continue;
                if (!cam) cam = Camera.main;
                float k = (now - burst[i].start) / burst[i].life;
                if (k >= 1f || !cam) { burst[i].on = false; burstRt[i].gameObject.SetActive(false); burstRt2[i].gameObject.SetActive(false); continue; }
                var sp = cam.WorldToScreenPoint(burst[i].world);
                if (sp.z < 0f) { burstRt[i].localScale = burstRt2[i].localScale = Vector3.zero; continue; }
                burstRt[i].localScale = burstRt2[i].localScale = Vector3.one;
                float e = 1f - (1f - k) * (1f - k) * (1f - k);
                float s = Mathf.Lerp(40f, 240f, e) * px, s2 = Mathf.Lerp(20f, 150f, Mathf.Clamp01(k * 1.4f)) * px;
                burstRt[i].anchoredPosition = burstRt2[i].anchoredPosition = new Vector2(sp.x, sp.y);
                burstRt[i].sizeDelta = new Vector2(s, s * .5f); burstRt2[i].sizeDelta = new Vector2(s2, s2 * .5f);
                var c = burst[i].color; c.a = 1f - k; burstImg[i].color = c;
                var w = Color.white; w.a = .9f * (1f - k); burstImg2[i].color = w;
            }

            for (int i = 0; i < Flyers; i++)
            {
                if (!fly[i].on) continue;
                if (now < fly[i].start) continue;
                float k = (now - fly[i].start) / fly[i].life;
                if (k >= 1f)
                {
                    fly[i].on = false; flyRt[i].gameObject.SetActive(false);
                    if (flyTarget[i]) { Wp15Motion.Punch(flyTarget[i], 1.12f, .16f); Wp15Fx.Sfx(Wp15Fx.Cue.Coin); }
                    flyTarget[i] = null; continue;
                }
                float t = k * k * (3f - 2f * k), u = 1f - t;   // smooth start and end along the arc
                Vector2 p = u * u * fly[i].a + 2f * u * t * fly[i].b + t * t * fly[i].c;
                flyRt[i].anchoredPosition = p;
                float pop = k < .18f ? k / .18f * 1.25f : Mathf.Lerp(1.25f, .7f, (k - .18f) / .82f);
                flyRt[i].localScale = new Vector3(pop, pop, 1f);
                flyRt[i].sizeDelta = new Vector2(fly[i].size, fly[i].size);
            }

            if (wipeRt && wipeRt.gameObject.activeSelf)
            {
                float k = (now - wipeStart) / WipeTime;
                if (k >= 1f) wipeRt.gameObject.SetActive(false);
                else
                {
                    float e = k < .5f ? 4f * k * k * k : 1f - Mathf.Pow(-2f * k + 2f, 3f) * .5f;   // in-out cubic
                    float w = wipeRt.sizeDelta.x;
                    wipeRt.anchoredPosition = new Vector2(Mathf.Lerp(-w * .75f, Screen.width + w * .75f, e), Screen.height * .5f);
                }
            }
        }

        void OnDestroy() { if (runner == this) runner = null; }
    }

    /// <summary>
    /// Slow idle "breathing" on a primary CTA face and a pulse on a selection ring. Only scale / alpha writes, unscaled time,
    /// off under reduced motion. Put it on a child (the face), never on an object Wp15Motion tweens.
    /// </summary>
    public sealed class Wp15Pulse : MonoBehaviour
    {
        public float amount = .03f, speed = 2.2f; public Graphic fade; public float fadeMin = .45f;
        float phase; Color baseColor;

        void OnEnable() { phase = Random.value * 6.28f; if (fade) baseColor = fade.color; }

        void Update()
        {
            if (Wp15Motion.Reduced) { transform.localScale = Vector3.one; return; }
            float s = Mathf.Sin(Time.unscaledTime * speed + phase);
            float k = 1f + amount * (s * .5f + .5f);
            transform.localScale = new Vector3(k, k, 1f);
            if (fade) { var c = baseColor; c.a = baseColor.a * Mathf.Lerp(fadeMin, 1f, s * .5f + .5f); fade.color = c; }
        }

        void OnDisable() { transform.localScale = Vector3.one; if (fade) fade.color = baseColor; }
    }
}
