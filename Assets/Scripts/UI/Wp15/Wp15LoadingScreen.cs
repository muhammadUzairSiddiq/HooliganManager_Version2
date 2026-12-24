using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace HooliganManager.UIKit.Wp15
{
    /// <summary>Kept for callers; 24 Dec the loading screen has one premium layout (both values give it).</summary>
    public enum Wp15LoadingVariant { A, B }

    /// <summary>
    /// Loading screen, 24 Dec premium redesign (developer: the old one "looks like a child's drawing").
    /// Full-bleed painted key art (Hooligan: the crew over the night city, CityPresentation/CityLoading_Docks; Police: the dusk city
    /// with a blue grade, CityPresentation/CityLoading) with slow Ken Burns drift, floodlight beams and drifting flares (Wp15MenuLife),
    /// dark gradients for readability, the area name in the Title preset with a team-colour code tag, ONE tip line, a slim 6 px
    /// team-colour bar at the bottom with a moving shine, and a classic rotating dot spinner bottom-right.
    /// Everything animates on unscaled time every frame (the spinner never freezes while the async load runs); per-frame work only
    /// writes transforms and colours. Async loading, minimum show time (0.8 s) and ShaderWarmup.WaitUntilDone(3 s) are in
    /// SceneTransitionManager; area streaming feeds SetProgress from Wp15Bootstrap.
    /// Use: var l = Wp15LoadingScreen.Open(police, "A1", "Harbourne Docks"); l.SetProgress(p); l.Close();
    /// </summary>
    public sealed class Wp15LoadingScreen : Wp15Screen
    {
        public static Wp15LoadingVariant Variant = Wp15LoadingVariant.A;
        static Wp15LoadingScreen instance;
        const string HooliganArt = "CityPresentation/CityLoading_Docks", PoliceArt = "CityPresentation/CityLoading";

        static readonly string[] HooliganTips =
        {
            "Tap a crew member, then tap the ground to move them.",
            "Regroup before you push. A scattered crew loses fights.",
            "Heat rises with every fight. Lie low when the bar turns red.",
            "Guard a point to hold territory while the rest move on.",
        };
        static readonly string[] PoliceTips =
        {
            "Tap any person to give the nearest officers an order.",
            "Contain first, then arrest. Kettled groups lose morale.",
            "Call backup before a crowd grows past your line.",
            "Escort fans away from rival groups to stop fights early.",
        };

        const int Dots = 10;

        // ---- 24 Dec safety net: the loading screen never stays up. It hides 1.5 s after the target scene is active (or after
        // it opened, if no scene change follows) unless a real load is still running (SceneTransitionManager routine or an area
        // load), and even then after 20 s at most.
        static float sceneActiveAt;
        float openedAt = float.MaxValue;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void HookScenes()
        {
            sceneActiveAt = 0f;
            UnityEngine.SceneManagement.SceneManager.activeSceneChanged -= OnActiveScene;
            UnityEngine.SceneManagement.SceneManager.activeSceneChanged += OnActiveScene;
        }
        static void OnActiveScene(UnityEngine.SceneManagement.Scene a, UnityEngine.SceneManagement.Scene b) => sceneActiveAt = Time.unscaledTime;

        void SafetyNet()
        {
            if (!Application.isPlaying || openedAt == float.MaxValue) return;
            float now = Time.unscaledTime, since = now - Mathf.Max(sceneActiveAt, openedAt);
            bool busy = SceneTransitionManager.Busy || (HooliganManager.NewCity.AreaLoader.Instance && HooliganManager.NewCity.AreaLoader.Instance.IsLoading);
            if (since > 1.5f && !busy || now - openedAt > 20f)
            {
                if (since <= 1.5f || busy) Debug.LogWarning("[Wp15LoadingScreen] safety net: closed after 20 s");
                openedAt = float.MaxValue; Hide();
            }
        }
        bool police; string[] tips; int tipIndex; float nextTip, shown, target, clock;
        Image grade;

        // ---- 24 Dec rotating backgrounds: a pool per mode (Resources/LoadingArt/manifest.txt lists the beauty shots from
        // `loading-art:capture`; the mode's painted key art is always in it; empty manifest = the 2 key arts). Random start, never
        // the one shown last time (PlayerPrefs), a new random one every 2.5 s with a 0.8 s crossfade, each slide keeps its own
        // slow Ken Burns zoom. Mobile-cheap: only the current + next texture are loaded (next via LoadAsync), the old one is unloaded.
        const float SlideSeconds = 2.5f, FadeSeconds = .8f, ZoomPerSecond = .012f;
        readonly RawImage[] slide = new RawImage[2]; readonly Texture[] slideTex = new Texture[2]; readonly bool[] slideOwned = new bool[2];
        readonly float[] slideBorn = new float[2]; readonly Vector2[] slidePan = new Vector2[2]; readonly string[] slidePath = new string[2];
        int front; float nextSwap, fadeT = -1f; string[] pool = new string[0]; int poolAt = -1, nextAt = -1;
        ResourceRequest nextLoad; Wp15Meter bar; RectTransform barTrack, shineRt, headRt, spinner; Image[] dots; Image headImg;
        // 24 Dec motion pass: breathing crest that flips like a coin every 4.5 s, sparks off the bar head, sliding tips
        RectTransform logoRt, tipRt; const int EdgeSparks = 12; RectTransform[] edgeRt; Image[] edgeImg; Vector2[] edgeVel; float[] edgeBorn; int edgeNext; float edgeEmitAt, tipSwapAt = -1f; Vector2 tipHome;
        TextMeshProUGUI percent, tip, status, areaCode, areaName; Image codeTag; CanvasGroup tipGroup;

        public static Wp15LoadingScreen Open(bool policeMode, string code, string area)
        {
            if (!instance)
            {
                instance = Create<Wp15LoadingScreen>("WP15 Loading", 900);
                if (Application.isPlaying) DontDestroyOnLoad(instance.gameObject);
            }
            instance.Configure(policeMode); instance.SetArea(code, area); instance.SetProgress(0f, true); instance.SetStatus("");
            instance.openedAt = Time.unscaledTime; instance.Show();
            return instance;
        }

        /// <summary>Scene transitions (SceneTransitionManager) show this screen above the old overlay (32000).</summary>
        public static Wp15LoadingScreen OpenTransition(bool policeMode, string title)
        {
            var s = Open(policeMode, "", title);
            var c = s.canvas ? s.canvas : s.GetComponentInParent<Canvas>();
            if (c) c.sortingOrder = 32010;
            return s;
        }

        public static void CloseIfOpen() { if (instance) { instance.openedAt = float.MaxValue; instance.Hide(); } }

        protected override void Build()
        {
            for (int i = 0; i < 2; i++)
            {
                var rt = Wp15Ui.Rect("KeyArt" + i, Back); Wp15Ui.Fill(rt);
                slide[i] = rt.gameObject.AddComponent<RawImage>(); slide[i].raycastTarget = false; slide[i].color = new Color(1, 1, 1, 0);
            }
            grade =Wp15Ui.Image("Grade", Back, null, new Color(0, 0, 0, 0)); Wp15Ui.Fill(grade.rectTransform);   // Police blue grade
            Wp15Ui.Fade(Back, true, 300, .55f); Wp15Ui.Fade(Back, false, 640, .97f);

            // area: code tag + big title, bottom-left
            codeTag = Wp15Ui.Tag(Safe, "A1", T.firm, T.textOnLight, Wp15Anchor.BottomLeft, 64, 238, 44, 26);
            areaCode = codeTag.GetComponentInChildren<TextMeshProUGUI>();
            areaName = Wp15Ui.Text(Safe, "", Wp15Anchor.BottomLeft, 60, 120, 1500, 116, 104, T.text, true);
            areaName.textWrappingMode = TextWrappingModes.NoWrap; areaName.characterSpacing = 6f;
            Wp15Style.Title(areaName);
            Enter(areaName, Wp15Enter.SlideRight, .05f); Enter(codeTag, Wp15Enter.SlideRight, 0f);

            // one tip line
            var tipRt = Wp15Ui.Rect("Tip", Safe, Wp15Anchor.BottomLeft, 64, 58, 1600, 48);
            tipGroup = Wp15Ui.Group(tipRt);
            tip = Wp15Ui.Text(tipRt, "", Wp15Anchor.Left, 0, 0, 1600, 48, 30, new Color(T.text.r, T.text.g, T.text.b, .85f));
            tip.textWrappingMode = TextWrappingModes.NoWrap;
            Enter(tipRt, Wp15Enter.Fade, .2f); this.tipRt = tipRt; tipHome = tipRt.anchoredPosition;

            // status (small, left of the spinner) and percent (kept for callers, hidden)
            status = Wp15Ui.Text(Safe, "", Wp15Anchor.BottomRight, 160, 56, 600, 40, 24, T.textMuted, false, TextAlignmentOptions.MidlineRight);
            percent = Wp15Ui.Text(Safe, "", Wp15Anchor.BottomRight, 160, 56, 10, 10, 10, Color.clear, true); percent.gameObject.SetActive(false);

            // slim bar along the bottom edge of the safe area
            barTrack = Wp15Ui.Rect("Bar", Safe);
            barTrack.anchorMin = new Vector2(0, 0); barTrack.anchorMax = new Vector2(1, 0); barTrack.pivot = new Vector2(.5f, 0);
            barTrack.offsetMin = new Vector2(64, 24); barTrack.offsetMax = new Vector2(-64, 30);
            bar = Wp15Ui.Meter(barTrack, Wp15Anchor.Center, 0, 0, 10, 6, 0, T.firm); Wp15Ui.Fill((RectTransform)bar.transform);
            bar.GetComponent<Image>().color = new Color(1, 1, 1, .14f);
            bar.fill.gameObject.AddComponent<RectMask2D>();
            var shine = Wp15Ui.Image("Shine", bar.fill, Wp15Atlas.Get("glow"), new Color(1, 1, 1, .85f));
            shineRt = shine.rectTransform; shineRt.anchorMin = shineRt.anchorMax = new Vector2(0, .5f); shineRt.sizeDelta = new Vector2(220, 18); shine.preserveAspect = false;
            var head = Wp15Ui.Image("Head", barTrack, Wp15Atlas.Get("glow"), new Color(1, 1, 1, .9f)); headImg = head;
            headRt = head.rectTransform; headRt.anchorMin = headRt.anchorMax = new Vector2(0, .5f); headRt.sizeDelta = new Vector2(56, 40); head.preserveAspect = false;

            // spinner: 10 dots on a ring, the bright one runs around (classic buffering)
            spinner = Wp15Ui.Rect("Spinner", Safe, Wp15Anchor.BottomRight, 64, 44, 76, 76);
            dots = new Image[Dots]; var circle = Wp15Atlas.Get("circle");
            for (int i = 0; i < Dots; i++)
            {
                float a = i * Mathf.PI * 2f / Dots;
                var d = Wp15Ui.Image("Dot" + i, spinner, Wp15Anchor.Center, Mathf.Sin(a) * 30f, -Mathf.Cos(a) * 30f, 13, 13, circle, Color.white);
                d.preserveAspect = false; dots[i] = d;
            }
            // crest top-left: breathes, flips, light sweep
            var logo = Wp15Ui.Image("Logo", Safe, Wp15Anchor.TopLeft, 56, 36, 150, 165, Wp15Atlas.Crest("logo"), Color.white);
            logo.raycastTarget = false; logoRt = logo.rectTransform; Wp15Motion.LogoShine(logo, 3.6f, 1f);
            Enter(logo, Wp15Enter.Pop, .08f);
            // sparks thrown off the bar head (pooled, scale/alpha/position writes only)
            edgeRt = new RectTransform[EdgeSparks]; edgeImg = new Image[EdgeSparks]; edgeVel = new Vector2[EdgeSparks]; edgeBorn = new float[EdgeSparks];
            for (int i = 0; i < EdgeSparks; i++)
            {
                var sp = Wp15Ui.Image("Spark" + i, barTrack, circle, new Color(1, 1, 1, 0)); sp.raycastTarget = false; sp.preserveAspect = false;
                var r = sp.rectTransform; r.anchorMin = r.anchorMax = new Vector2(0, .5f); r.sizeDelta = new Vector2(9, 9);
                edgeRt[i] = r; edgeImg[i] = sp; edgeBorn[i] = -9f;
            }
            Pose(0f);
        }

        void Configure(bool policeMode)
        {
            police = policeMode; tips = police ? PoliceTips : HooliganTips; tipIndex = Random.Range(0, tips.Length);
            StartSlides();
            var team = Wp15Style.TeamFace(police);
            bar.SetColor(team);
            if (codeTag) codeTag.color = police ? T.police : T.firm;
            if (areaCode) areaCode.color = police ? Color.white : T.textOnLight;
            Wp15Style.Gradient(areaName, police);
            for (int i = 0; i < dots.Length; i++) dots[i].color = police ? new Color(.75f, .87f, 1f, 1f) : new Color(1f, .9f, .6f, 1f);
            Wp15MenuLife.Attach(Back, police, false);   // drift + beams + flares, once per screen (re-attach returns the same)
            UiText.Set(tip, tips[tipIndex]); nextTip = Time.unscaledTime + 5f;
            if (tipRt) { Wp15Motion.Kill(tipRt); tipRt.anchoredPosition = tipHome; } tipSwapAt = -1f;
        }

        public void SetArea(string code, string name)
        {
            UiText.Set(areaCode, code ?? "");
            if (codeTag) codeTag.gameObject.SetActive(!string.IsNullOrEmpty(code));
            UiText.Set(areaName, name ?? "");
        }
        public void SetStatus(string s) => UiText.Set(status, s ?? "");
        public void SetTips(string[] custom) { if (custom != null && custom.Length > 0) { tips = custom; tipIndex = 0; UiText.Set(tip, tips[0]); } }

        /// <summary>0..1. The bar eases toward the target so jumpy async progress still looks smooth.</summary>
        public void SetProgress(float p, bool snap = false)
        {
            target = Mathf.Clamp01(p);
            if (snap) { shown = target; bar.Set(shown); }
        }

        public void Close() => Hide();

        protected override void Update()
        {
            base.Update();
            SafetyNet();
            float dt = Time.unscaledDeltaTime;
            if (!Mathf.Approximately(shown, target))
            {
                shown = Mathf.MoveTowards(shown, target, Mathf.Max(.35f * dt, (target - shown) * 6f * dt));
                bar.Set(shown);
            }
            clock += dt;
            Pose(clock);
            TickSlides(Time.unscaledTime);
            if (tips != null && Time.unscaledTime >= nextTip)
            {   // 24 Dec motion pass: the old tip slides out left and fades, the new one slides in from the right
                nextTip = Time.unscaledTime + 5f; tipIndex = (tipIndex + 1) % tips.Length;
                if (tipRt && !Wp15Motion.Reduced) { Wp15Motion.Kill(tipRt); Wp15Motion.MoveTo(tipRt, tipHome - new Vector2(80, 0), .2f, 0f, Wp15Motion.Ease.InCubic); Wp15Motion.FadeTo(tipGroup, tipGroup.alpha, 0f, .2f); tipSwapAt = Time.unscaledTime + .21f; }
                else { UiText.Set(tip, tips[tipIndex]); Wp15Motion.FadeTo(tipGroup, 0f, 1f, .3f); }
            }
            if (tipSwapAt > 0f && Time.unscaledTime >= tipSwapAt)
            {
                tipSwapAt = -1f;
                UiText.Set(tip, tips[tipIndex]);       // one string assignment per 5 s
                Wp15Motion.Kill(tipRt); tipRt.anchoredPosition = tipHome + new Vector2(80, 0);
                Wp15Motion.MoveTo(tipRt, tipHome, .3f, 0f, Wp15Motion.Ease.OutBack);
                Wp15Motion.FadeTo(tipGroup, 0f, 1f, .25f);
            }
        }

        // ------------------------------------------------------------------ rotating backgrounds

        /// <summary>Resource paths for this mode: manifest lines "Hooligan/A1_HighStreet" + the mode's key art; never empty.</summary>
        public static string[] Pool(bool policeMode)
        {
            var list = new System.Collections.Generic.List<string>();
            var manifest = Resources.Load<TextAsset>("LoadingArt/manifest");
            if (manifest)
            {
                string prefix = policeMode ? "Police/" : "Hooligan/";
                foreach (var raw in manifest.text.Split('\n'))
                {
                    var line = raw.Trim();
                    if (line.StartsWith(prefix)) list.Add("LoadingArt/" + line);
                }
                if (Application.isPlaying) Resources.UnloadAsset(manifest);
            }
            // 24 Dec: the painted key arts were rejected by the developer: no longer in the pool (files stay, other screens use them)
            if (list.Count == 0) list.Add("");   // empty pool: the generated team backdrop (T.KeyArt), never a stuck or missing image
            return list.ToArray();
        }

        static string LastKey(bool p) => p ? "HM.LoadingArt.LastPolice" : "HM.LoadingArt.LastHooligan";

        int PickOther(int avoid)
        {
            if (pool.Length <= 1) return 0;
            int i = Random.Range(0, pool.Length - 1);
            return i >= avoid && avoid >= 0 ? i + 1 : i;
        }

        void StartSlides()
        {
            ReleaseSlides();
            pool = Pool(police);
            int last = System.Array.IndexOf(pool, PlayerPrefs.GetString(LastKey(police), ""));
            poolAt = PickOther(last);
            PlayerPrefs.SetString(LastKey(police), pool[poolAt]);
            front = 0; fadeT = -1f;
            SetSlide(0, pool[poolAt], pool[poolAt].Length > 0 ? Resources.Load<Texture2D>(pool[poolAt]) : null, 1f);
            slide[1].color = new Color(1, 1, 1, 0);
            slide[0].transform.SetSiblingIndex(0); slide[1].transform.SetSiblingIndex(1);
            nextSwap = Time.unscaledTime + SlideSeconds;
            QueueNext();
        }

        void SetSlide(int i, string path, Texture tex, float alpha)
        {
            if (slideTex[i] && slideOwned[i] && slideTex[i] != slideTex[1 - i]) Unload(slideTex[i]);   // free the old one
            slideOwned[i] = tex;
            if (!tex) tex = T.KeyArt(police);
            slideTex[i] = tex; slidePath[i] = path; slide[i].texture = tex;
            slide[i].color = tex ? new Color(1, 1, 1, alpha) : new Color(T.ink1.r, T.ink1.g, T.ink1.b, alpha);
            slideBorn[i] = Time.unscaledTime;
            slidePan[i] = Random.insideUnitCircle.normalized;
            PoseSlide(i, Time.unscaledTime);
        }

        void QueueNext()
        {
            nextLoad = null; nextAt = -1;
            if (pool.Length < 2) return;
            nextAt = PickOther(poolAt);
            nextLoad = Resources.LoadAsync<Texture2D>(pool[nextAt]);   // streams in while the current slide shows
        }

        void TickSlides(float now)
        {
            if (fadeT < 0f && nextAt >= 0 && now >= nextSwap && nextLoad != null && nextLoad.isDone)
            {
                int back = 1 - front;
                SetSlide(back, pool[nextAt], nextLoad.asset as Texture2D, 0f);
                slide[back].transform.SetSiblingIndex(slide[front].transform.GetSiblingIndex() + 1);   // the new one fades in on top
                poolAt = nextAt; fadeT = 0f;
            }
            if (fadeT >= 0f)
            {
                fadeT += Time.unscaledDeltaTime / FadeSeconds;
                int back = 1 - front; var c = slide[back].color; c.a = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(fadeT)); slide[back].color = c;
                if (fadeT >= 1f)
                {
                    fadeT = -1f;
                    if (slideTex[front] && slideOwned[front] && slideTex[front] != slideTex[back]) Unload(slideTex[front]);
                    slideTex[front] = null; slideOwned[front] = false; slide[front].texture = null; slide[front].color = new Color(1, 1, 1, 0);
                    front = back; nextSwap = now + SlideSeconds - FadeSeconds; QueueNext();
                }
            }
            PoseSlide(0, now); PoseSlide(1, now);
            // the painted key art gets the team grade; the captured shots are graded already
            bool keyArt = slidePath[front] == HooliganArt || slidePath[front] == PoliceArt;
            var g = police ? new Color(.05f, .16f, .48f, keyArt ? .32f : .1f) : new Color(.25f, .12f, 0f, keyArt ? .12f : .04f);
            grade.color = Color.Lerp(grade.color, g, Mathf.Min(1f, Time.unscaledDeltaTime * 3f));
        }

        /// <summary>Cover-fit plus a slow, never-ending Ken Burns zoom and drift per slide (writes only the uvRect).</summary>
        void PoseSlide(int i, float now)
        {
            var img = slide[i]; var tex = img ? img.texture : null; if (!tex) return;
            var size = ((RectTransform)img.transform).rect.size; if (size.x <= 0f || size.y <= 0f) size = new Vector2(2400f, 1080f);
            float texAspect = (float)tex.width / tex.height, rectAspect = size.x / size.y;
            float w = rectAspect > texAspect ? 1f : rectAspect / texAspect, h = rectAspect > texAspect ? texAspect / rectAspect : 1f;
            float age = Wp15Motion.Reduced ? 0f : now - slideBorn[i];
            float zoom = 1f / (1.02f + Mathf.Min(age * ZoomPerSecond, .1f));
            float zw = w * zoom, zh = h * zoom;
            var pan = slidePan[i] * Mathf.Min(age * .004f, .03f);
            float x = Mathf.Clamp((1f - zw) * .5f + pan.x, 0f, 1f - zw), y = Mathf.Clamp((1f - zh) * .5f + pan.y, 0f, 1f - zh);
            img.uvRect = new Rect(x, y, zw, zh);
        }

        void ReleaseSlides()
        {
            for (int i = 0; i < 2; i++)
            {
                if (slideTex[i] && slideOwned[i] && slideTex[i] != slideTex[1 - i]) Unload(slideTex[i]);
                slideTex[i] = null; slideOwned[i] = false; if (slide[i]) slide[i].texture = null;
            }
            nextLoad = null; nextAt = -1; fadeT = -1f;
        }

        static void Unload(Texture t) { if (t && Application.isPlaying) Resources.UnloadAsset(t); }   // edit-mode shots keep assets loaded

        void OnDisable() { ReleaseSlides(); }   // closed: no loading art stays in memory

        void Pose(float t)
        {
            // spinner: the bright dot steps around 12x a second, trailing dots fade (never pauses: unscaled time, every frame)
            if (dots != null)
            {
                float head = Mathf.Repeat(t * 12f, Dots);
                for (int i = 0; i < Dots; i++)
                {
                    float back = Mathf.Repeat(head - i, Dots);   // 0 = the head
                    var c = dots[i].color; c.a = Mathf.Lerp(1f, .18f, back / (Dots - 1)); dots[i].color = c;
                    float s = Mathf.Lerp(1.15f, .7f, back / (Dots - 1)); dots[i].rectTransform.localScale = new Vector3(s, s, 1f);
                }
            }
            // bar shine sweeps along the filled part; the head glows at the tip
            if (barTrack)
            {
                float w = barTrack.rect.width; if (w <= 0f) w = 2272f;
                float filled = w * bar.value;
                shineRt.anchoredPosition = new Vector2(Mathf.Repeat(t * 700f, filled + 440f) - 220f, 0f);
                headRt.anchoredPosition = new Vector2(filled, 0f);
                var c = Wp15Style.TeamFace(police); c.a = bar.value > .002f ? .55f + .25f * Mathf.Sin(t * 6f) : 0f; headImg.color = c;
            }
            // 24 Dec motion pass: crest breathes and flips like a coin every 4.5 s (never looks frozen)
            if (logoRt && !Wp15Motion.Reduced && !Wp15Motion.IsScaling(logoRt))
            {
                float b = 1f + .035f * Mathf.Sin(t * 2.3f);
                float u = Mathf.Repeat(t, 4.5f) - 3.6f;   // 0.9 s flip at the end of each cycle
                float x = u > 0f ? Mathf.Cos(u / .9f * Mathf.PI * 2f) : 1f;
                logoRt.localScale = new Vector3(b * x, b, 1f);
            }
            // sparks off the bar head: one every 70 ms, fly back and up, fall, fade (pool of 12)
            if (edgeRt != null && barTrack && !Wp15Motion.Reduced)
            {
                float now = Time.unscaledTime;
                if (bar.value > .002f && now >= edgeEmitAt)
                {
                    edgeEmitAt = now + .07f;
                    int i = edgeNext; edgeNext = (edgeNext + 1) % EdgeSparks;
                    edgeBorn[i] = now; edgeRt[i].anchoredPosition = headRt.anchoredPosition;
                    edgeVel[i] = new Vector2(Random.Range(-170f, -50f), Random.Range(-20f, 110f));
                    var col = Wp15Style.TeamFace(police); col = Color.Lerp(col, Color.white, .45f); col.a = 0f; edgeImg[i].color = col;
                }
                float dt = Time.unscaledDeltaTime;
                for (int i = 0; i < EdgeSparks; i++)
                {
                    float age = now - edgeBorn[i];
                    var c = edgeImg[i].color;
                    if (age > .55f) { if (c.a != 0f) { c.a = 0f; edgeImg[i].color = c; } continue; }
                    edgeVel[i].y -= 320f * dt;
                    edgeRt[i].anchoredPosition += edgeVel[i] * dt;
                    float k = age / .55f;
                    c.a = 1f - k; edgeImg[i].color = c;
                    float s = Mathf.Lerp(1.2f, .3f, k); edgeRt[i].localScale = new Vector3(s, s, 1f);
                }
            }
        }
    }
}
