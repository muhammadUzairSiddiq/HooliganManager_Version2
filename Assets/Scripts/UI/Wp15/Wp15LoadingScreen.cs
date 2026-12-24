using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace HooliganManager.UIKit.Wp15
{
    /// <summary>Kept for callers; 24 Dec the loading screen has one premium layout (both values give it).</summary>
    public enum Wp15LoadingVariant { A, B }

    /// <summary>
    /// Loading screen, 24 Dec premium redesign (developer: the old one "looks like a child's drawing").
    /// Full-bleed painted key art (pool: M2Presentation/MainMenuBackground, CityPresentation/CityLoading + the loading-art renders; the older Docks/NorthEnd/Riverside arts are not used
    /// with a blue grade, CityPresentation/CityLoading) with slow Ken Burns drift, floodlight beams and drifting flares (Wp15MenuLife),
    /// 24 Dec approved mockup 08 (no characters): dark top + bottom vignette, HM logo + game name top-left, the mode emblem (crest /
    /// coach / helmet) with a HOME / AWAY / POLICE pill, area code and big area title bottom-left, a glass TIP card bottom-right, and a
    /// thick gold bar with glow, moving shine, spark head and a big gold percentage (SetMode or NextMode picks the label).
    /// Everything animates on unscaled time every frame (the spinner never freezes while the async load runs); per-frame work only
    /// writes transforms and colours. Async loading, minimum show time (0.8 s) and ShaderWarmup.WaitUntilDone(3 s) are in
    /// SceneTransitionManager; area streaming feeds SetProgress from Wp15Bootstrap.
    /// Use: var l = Wp15LoadingScreen.Open(police, "A1", "Harbourne Docks"); l.SetProgress(p); l.Close();
    /// </summary>
    public sealed class Wp15LoadingScreen : Wp15Screen
    {
        public static Wp15LoadingVariant Variant = Wp15LoadingVariant.A;
        static Wp15LoadingScreen instance;
        const string HooliganArt = "M2Presentation/MainMenuBackground", PoliceArt = "CityPresentation/CityLoading";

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
        // load), and even then after 60 s at most.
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
            bool busy = SceneTransitionManager.Busy || UiScreenTransition.Busy || (HooliganManager.NewCity.AreaLoader.Instance && HooliganManager.NewCity.AreaLoader.Instance.IsLoading);
            if (since > 1.5f && !busy || now - openedAt > 60f)
            {
                if (since <= 1.5f || busy) Debug.LogWarning("[Wp15LoadingScreen] safety net: closed after 60 s");
                openedAt = float.MaxValue; Hide();
            }
        }
        bool police; string[] tips; int tipIndex; float nextTip, shown, target, clock;
        Image grade;

        // ---- 24 Dec developer: every loading screen is readable. The bar always fills smoothly from 0 to 100 % over at least MinSeconds
        // (own speed, never the jumpy async value), waits just under the end while the real load still runs, and only then finishes.
        // Whoever opened the loader yields FinishBar() before closing it. Backgrounds and tips keep changing behind the bar.
        public const float MinSeconds = 5f;
        const float TipSeconds = 2.5f, WaitAt = .97f, SlowBand = .35f;
        bool up, complete; float barSpeed;
        /// <summary>The loader covers the screen (opened and not closing yet).</summary>
        public static bool Up => instance && instance.up;

        /// <summary>The real load is done: let the bar reach 100 % (shown for a moment), then return. No loader up = returns at once.</summary>
        public static System.Collections.IEnumerator FinishBar()
        {
            var s = instance; if (!s || !s.up) yield break;
            s.SetProgress(1f);
            float until = Time.unscaledTime + MinSeconds + 3f;   // never a stuck load
            while (s && s.up && s.shown < 1f && Time.unscaledTime < until) yield return null;
            float hold = Time.unscaledTime + .25f;
            while (Time.unscaledTime < hold) yield return null;
        }

        public override void Hide() { up = false; base.Hide(); }

        void TickBar(float dt)
        {
            if (shown >= 1f) return;
            dt = Mathf.Min(dt, .1f);   // a long frame (scene activation) must not make the bar jump
            float speed = 1f / MinSeconds;
            if (!complete) speed *= Mathf.Clamp01((WaitAt - shown) / SlowBand);
            barSpeed = Mathf.Lerp(barSpeed, speed, Mathf.Min(1f, dt * 8f));
            shown = Mathf.Min(complete ? 1f : WaitAt, shown + barSpeed * dt);
            bar.Set(shown);
            int pct = Mathf.FloorToInt(shown * 100f + .001f); if (pct != lastPct) { lastPct = pct; percent.SetText("{0}%", pct); }
        }

        // ---- 24 Dec rotating backgrounds: a pool per mode (Resources/LoadingArt/manifest.txt lists the beauty shots from
        // `loading-art:capture`; the mode's painted key art is always in it; empty manifest = the 2 key arts). Random start, never
        // the one shown last time (PlayerPrefs), a new random one every 2 s with a 0.6 s crossfade, each slide keeps its own
        // slow Ken Burns zoom. Mobile-cheap: the current + next two textures are loaded (LoadAsync), the old one is unloaded.
        const float SlideSeconds = 2f, FadeSeconds = .6f, ZoomPerSecond = .012f;
        readonly RawImage[] slide = new RawImage[2]; readonly Texture[] slideTex = new Texture[2]; readonly bool[] slideOwned = new bool[2];
        readonly float[] slideBorn = new float[2]; readonly Vector2[] slidePan = new Vector2[2]; readonly string[] slidePath = new string[2];
        int front; float nextSwap, fadeT = -1f; string[] pool = new string[0]; int poolAt = -1, nextAt = -1;
        ResourceRequest nextLoad, laterLoad; int laterAt = -1; Wp15Meter bar; RectTransform barTrack, shineRt, headRt, spinner; Image[] dots; Image headImg;
        // 24 Dec motion pass: breathing crest that flips like a coin every 4.5 s, sparks off the bar head, sliding tips
        RectTransform logoRt, tipRt; const int EdgeSparks = 12; RectTransform[] edgeRt; Image[] edgeImg; Vector2[] edgeVel; float[] edgeBorn; int edgeNext; float edgeEmitAt, tipSwapAt = -1f; Vector2 tipHome;
        TextMeshProUGUI percent, tip, status, areaCode, areaName; Image codeTag; CanvasGroup tipGroup;
        Image emblem, emblemGlow; Wp15Button modeTag; RectTransform barGlowRt; string mode; int lastPct = -1;
        /// <summary>24 Dec: the next load's mode label ("home" / "away" / "police"); null = police or home from the open call. Reset on every open.</summary>
        public static string NextMode;

        public static Wp15LoadingScreen Open(bool policeMode, string code, string area)
        {
            if (!instance)
            {
                instance = Create<Wp15LoadingScreen>("WP15 Loading", 900);
                if (Application.isPlaying) DontDestroyOnLoad(instance.gameObject);
            }
            if (instance.up && !instance.complete)
            {   // 24 Dec: a second load behind the same loader (city scene, then its area) continues the same bar and slides
                if (!string.IsNullOrEmpty(area)) instance.SetArea(code, area);
                if (policeMode) instance.SetMode("police");
                return instance;
            }
            instance.up = true;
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
            Wp15Ui.Fade(Back, true, 330, .7f); Wp15Ui.Fade(Back, false, 780, .97f);   // 24 Dec mockup 08: dark top + bottom vignette

            // ---- 24 Dec approved mockup 08 (units = px x 1.25). Bottom-left: mode emblem + HOME / AWAY / POLICE pill + area code, big area title.
            var glowE = Wp15Ui.Image("EmblemGlow", Safe, Wp15Anchor.BottomLeft, 35, 165, 240, 240, Wp15Atlas.Get("glow"), new Color(.24f, .9f, .55f, .45f)); glowE.raycastTarget = false; emblemGlow = glowE;
            emblem = Wp15Ui.Image("Emblem", Safe, Wp15Anchor.BottomLeft, 60, 190, 190, 190, Wp15Atlas.Icon("crest"), Color.white);
            emblem.preserveAspect = true; emblem.raycastTarget = false;
            { var sh = emblem.gameObject.AddComponent<Shadow>(); sh.effectColor = new Color(0, 0, 0, .65f); sh.effectDistance = new Vector2(0, -16); }
            Enter(emblem, Wp15Enter.Pop, .05f);
            modeTag = Wp15Ui.Button(Safe, "Home", null, Wp15Accent.Firm, Wp15ButtonSize.Small, Wp15Anchor.BottomLeft, 280, 318, 150);
            Wp15Ui.Size(modeTag, 150, 52); modeTag.Interactable = false; if (modeTag.label) modeTag.label.fontSize = 30;
            codeTag = null;
            areaCode = Wp15Ui.Text(Safe, "", Wp15Anchor.BottomLeft, 450, 318, 900, 52, 29, Wp15Theme.Hex(0x7CF0AE), false, TextAlignmentOptions.MidlineLeft);
            areaCode.characterSpacing = 18; areaCode.fontStyle = FontStyles.Bold;
            areaName = Wp15Ui.Text(Safe, "", Wp15Anchor.BottomLeft, 278, 180, 1100, 130, 110, T.text, true);
            areaName.textWrappingMode = TextWrappingModes.NoWrap; areaName.enableAutoSizing = true; areaName.fontSizeMin = 60;
            { var lip = areaName.gameObject.AddComponent<Shadow>(); lip.effectColor = new Color(0, 0, 0, .55f); lip.effectDistance = new Vector2(0, -8); }
            Enter(areaName, Wp15Enter.SlideRight, .05f); Enter(modeTag, Wp15Enter.SlideRight, 0f); Enter(areaCode, Wp15Enter.SlideRight, 0f);

            // glass tip card, bottom-right: bell + TIP eyebrow + one line (slides on change)
            var card = Wp15Ui.Panel("TipCard", Safe, Wp15Anchor.BottomRight, 60, 188, 950, 180);
            Wp15Ui.Image("Bell", card.transform, Wp15Anchor.Left, 34, 0, 105, 105, Wp15Atlas.Icon("bell"), Color.white).preserveAspect = true;
            var tipEb = Wp15Ui.Text(card.transform, "TIP", Wp15Anchor.TopLeft, 165, 30, 300, 32, 23, Wp15Glass.Gold); tipEb.characterSpacing = 18; tipEb.fontStyle = FontStyles.Bold;
            var tipRt = Wp15Ui.Rect("Tip", card.transform, Wp15Anchor.TopLeft, 165, 66, 750, 96);
            tipGroup = Wp15Ui.Group(tipRt);
            tip = Wp15Ui.Text(tipRt, "", Wp15Anchor.TopLeft, 0, 0, 750, 96, 35, Wp15Theme.Hex(0xE6EDF6), false, TextAlignmentOptions.TopLeft);
            tip.textWrappingMode = TextWrappingModes.Normal; tip.enableAutoSizing = true; tip.fontSizeMin = 24;
            Enter(card, Wp15Enter.SlideLeft, .12f); this.tipRt = tipRt; tipHome = tipRt.anchoredPosition;

            // status line (left) + big gold percentage (right) above the bar
            status = Wp15Ui.Text(Safe, "", Wp15Anchor.BottomLeft, 60, 112, 1200, 48, 33, Wp15Glass.Muted, false, TextAlignmentOptions.MidlineLeft);
            percent = Wp15Ui.Text(Safe, "0%", Wp15Anchor.BottomRight, 60, 110, 300, 66, 55, Wp15Glass.GoldLight, true, TextAlignmentOptions.MidlineRight);
            { var g = percent.gameObject.AddComponent<Shadow>(); g.effectColor = new Color(.95f, .71f, .27f, .45f); g.effectDistance = new Vector2(0, 0); }

            // thick gold bar: dark glass track with a gold rim, gold fill with glow, moving shine, glowing head + sparks
            barTrack = Wp15Ui.Rect("Bar", Safe);
            barTrack.anchorMin = new Vector2(0, 0); barTrack.anchorMax = new Vector2(1, 0); barTrack.pivot = new Vector2(.5f, 0);
            barTrack.offsetMin = new Vector2(60, 60); barTrack.offsetMax = new Vector2(-60, 100);
            var rim = Wp15Ui.Image("Rim", barTrack, Wp15Glass.Pill, Color.white); rim.type = Image.Type.Sliced; Wp15Ui.Fill(rim.rectTransform, -4, -4, -4, -4); rim.raycastTarget = false;
            var rimLine = Wp15Ui.Image("RimLine", barTrack, Wp15Glass.Ring, new Color(.95f, .71f, .27f, .45f)); rimLine.type = Image.Type.Sliced; rimLine.pixelsPerUnitMultiplier = 3f; Wp15Ui.Fill(rimLine.rectTransform, -4, -4, -4, -4); rimLine.raycastTarget = false;
            var barGlow = Wp15Ui.Image("Glow", barTrack, Wp15Atlas.Get("glow"), new Color(.95f, .71f, .27f, .35f)); barGlow.raycastTarget = false; barGlowRt = barGlow.rectTransform;
            barGlowRt.anchorMin = new Vector2(0, 0); barGlowRt.anchorMax = new Vector2(0, 1); barGlowRt.pivot = new Vector2(0, .5f); barGlowRt.offsetMin = new Vector2(-20, -24); barGlowRt.offsetMax = new Vector2(0, 24);
            var inner = Wp15Ui.Rect("Inner", barTrack); Wp15Ui.Fill(inner, 5, 5, 5, 5);
            bar = Wp15Ui.Meter(inner, Wp15Anchor.Center, 0, 0, 10, 30, 0, Wp15Glass.Gold); Wp15Ui.Fill((RectTransform)bar.transform);
            bar.GetComponent<Image>().color = new Color(0, 0, 0, 0);
            bar.fill.gameObject.AddComponent<RectMask2D>();
            var band = Wp15Ui.Image("Band", bar.fill, Wp15Atlas.Get("pill"), new Color(1f, .93f, .66f, .55f)); band.type = Image.Type.Sliced; band.raycastTarget = false;
            { var b = band.rectTransform; b.anchorMin = new Vector2(0, .5f); b.anchorMax = new Vector2(1, 1); b.offsetMin = new Vector2(2, 0); b.offsetMax = new Vector2(-2, -2); }
            var shine = Wp15Ui.Image("Shine", bar.fill, Wp15Atlas.Get("glow"), new Color(1, 1, 1, .85f));
            shineRt = shine.rectTransform; shineRt.anchorMin = shineRt.anchorMax = new Vector2(0, .5f); shineRt.sizeDelta = new Vector2(260, 40); shine.preserveAspect = false;
            var head = Wp15Ui.Image("Head", barTrack, Wp15Atlas.Get("glow"), new Color(1, 1, 1, .9f)); headImg = head;
            headRt = head.rectTransform; headRt.anchorMin = headRt.anchorMax = new Vector2(0, .5f); headRt.sizeDelta = new Vector2(96, 90); head.preserveAspect = false;

            // spinner kept for the motion code, not shown (the gold bar + percentage say "loading")
            spinner = Wp15Ui.Rect("Spinner", Safe, Wp15Anchor.BottomRight, 64, 44, 76, 76);
            dots = new Image[Dots]; var circle = Wp15Atlas.Get("circle");
            for (int i = 0; i < Dots; i++)
            {
                float a = i * Mathf.PI * 2f / Dots;
                var d = Wp15Ui.Image("Dot" + i, spinner, Wp15Anchor.Center, Mathf.Sin(a) * 30f, -Mathf.Cos(a) * 30f, 13, 13, circle, Color.white);
                d.preserveAspect = false; dots[i] = d;
            }
            spinner.gameObject.SetActive(false);
            // logo top-left (breathes, flips, light sweep) + game name
            var logo = Wp15Ui.Image("Logo", Safe, Wp15Anchor.TopLeft, 60, 45, 130, 151, Wp15Atlas.Crest("logo"), Color.white);
            logo.raycastTarget = false; logoRt = logo.rectTransform; Wp15Motion.LogoShine(logo, 3.6f, 1f);
            Enter(logo, Wp15Enter.Pop, .08f);
            var name = Wp15Ui.Text(Safe, "Hooligan Manager", Wp15Anchor.TopLeft, 215, 62, 900, 72, 58, T.text, true);
            { var lip = name.gameObject.AddComponent<Shadow>(); lip.effectColor = new Color(0, 0, 0, .5f); lip.effectDistance = new Vector2(0, -5); }
            var season = Wp15Ui.Text(Safe, "SEASON 1", Wp15Anchor.TopLeft, 217, 140, 400, 32, 23, Wp15Glass.Gold); season.characterSpacing = 18; season.fontStyle = FontStyles.Bold;
            Enter(name, Wp15Enter.SlideRight, .1f); Enter(season, Wp15Enter.SlideRight, .12f);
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
            bar.SetColor(Wp15Glass.Gold);   // 24 Dec mockup 08: the bar is gold in every mode
            SetMode(NextMode ?? (police ? "police" : "home")); NextMode = null;
            for (int i = 0; i < dots.Length; i++) dots[i].color = police ? new Color(.75f, .87f, 1f, 1f) : new Color(1f, .9f, .6f, 1f);
            Wp15MenuLife.Attach(Back, police, false);   // drift + beams + flares, once per screen (re-attach returns the same)
            UiText.Set(tip, tips[tipIndex]); nextTip = Time.unscaledTime + TipSeconds;
            if (tipRt) { Wp15Motion.Kill(tipRt); tipRt.anchoredPosition = tipHome; } tipSwapAt = -1f;
        }

        /// <summary>Mode label + emblem: "home" (crew crest, green), "away" (coach, red), "police" (helmet, blue).</summary>
        public void SetMode(string m)
        {
            mode = m == "away" || m == "police" ? m : "home";
            bool p = mode == "police", a = mode == "away";
            if (emblem) emblem.sprite = Wp15Atlas.Icon(p ? "helmet" : a ? "coach" : "crest");
            if (emblemGlow) emblemGlow.color = p ? new Color(.3f, .55f, 1f, .45f) : a ? new Color(.9f, .2f, .25f, .4f) : new Color(.24f, .9f, .55f, .45f);
            if (modeTag) { modeTag.SetAccent(p ? Wp15Accent.Police : a ? Wp15Accent.Rival : Wp15Accent.Firm); modeTag.SetLabel(p ? "Police" : a ? "Away" : "Home"); }
            if (areaCode) areaCode.color = p ? Wp15Theme.Hex(0x9CC6FF) : a ? Wp15Theme.Hex(0xFF9BA1) : Wp15Theme.Hex(0x7CF0AE);
        }

        public void SetArea(string code, string name)
        {
            UiText.Set(areaCode, (code ?? "").ToUpperInvariant());
            UiText.Set(areaName, name ?? "");
        }
        public void SetStatus(string s) => UiText.Set(status, s ?? "");
        public void SetTips(string[] custom) { if (custom != null && custom.Length > 0) { tips = custom; tipIndex = 0; UiText.Set(tip, tips[0]); } }

        /// <summary>0..1 real progress. Below 1 = still loading; 1 = done (latched until the next open). The bar moves at its own smooth speed (TickBar).</summary>
        public void SetProgress(float p, bool snap = false)
        {
            target = Mathf.Clamp01(p);
            if (snap) { complete = false; barSpeed = 0f; }
            if (target >= 1f) complete = true;
            if (snap) { shown = target; bar.Set(shown); lastPct = Mathf.RoundToInt(shown * 100f); if (percent) percent.SetText("{0}%", lastPct); }
        }

        public void Close() => Hide();

        protected override void Update()
        {
            base.Update();
            SafetyNet();
            float dt = Time.unscaledDeltaTime;
            TickBar(dt);
            clock += dt;
            Pose(clock);
            TickSlides(Time.unscaledTime);
            if (tips != null && Time.unscaledTime >= nextTip)
            {   // 24 Dec motion pass: the old tip slides out left and fades, the new one slides in from the right
                nextTip = Time.unscaledTime + TipSeconds; tipIndex = (tipIndex + 1) % tips.Length;
                if (tipRt && !Wp15Motion.Reduced) { Wp15Motion.Kill(tipRt); Wp15Motion.MoveTo(tipRt, tipHome - new Vector2(80, 0), .2f, 0f, Wp15Motion.Ease.InCubic); Wp15Motion.FadeTo(tipGroup, tipGroup.alpha, 0f, .2f); tipSwapAt = Time.unscaledTime + .21f; }
                else { UiText.Set(tip, tips[tipIndex]); Wp15Motion.FadeTo(tipGroup, 0f, 1f, .3f); }
            }
            if (tipSwapAt > 0f && Time.unscaledTime >= tipSwapAt)
            {
                tipSwapAt = -1f;
                UiText.Set(tip, tips[tipIndex]);       // one string assignment per tip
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
                string prefix = "Hooligan/";   // 25 Dec: one pool for every mode (the capture saves each render in both folders)
                foreach (var raw in manifest.text.Split('\n'))
                {
                    var line = raw.Trim();
                    if (line.StartsWith(prefix)) list.Add("LoadingArt/" + line);
                }
                if (Application.isPlaying) Resources.UnloadAsset(manifest);
            }
            // 25 Dec: the developer loves the painted isometric key art: it is back, for every mode, with the in-game dusk renders that match it
            list.Insert(0, "M2Presentation/MainMenuBackground"); list.Insert(1, "CityPresentation/CityLoading");
            if (list.Count == 0) list.Add("");   // (never reached now: the two key arts are always in) empty pool: the generated team backdrop (T.KeyArt), never a stuck or missing image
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
            // 24 Dec: only the loader's own LoadingArt may be unloaded. The key arts are shared: unloading MainMenuBackground blanked the main menu behind the loader
            slideOwned[i] = tex && path.StartsWith("LoadingArt/", System.StringComparison.Ordinal);
            if (!tex) tex = T.KeyArt(police);
            slideTex[i] = tex; slidePath[i] = path; slide[i].texture = tex;
            slide[i].color = tex ? new Color(1, 1, 1, alpha) : new Color(T.ink1.r, T.ink1.g, T.ink1.b, alpha);
            slideBorn[i] = Time.unscaledTime;
            slidePan[i] = Random.insideUnitCircle.normalized;
            PoseSlide(i, Time.unscaledTime);
        }

        void QueueNext()
        {
            // Two ahead: a scene held at 90 % (allowSceneActivation = false) blocks every later async load, so the slides for one bar are requested up front.
            if (pool.Length < 2) { nextLoad = laterLoad = null; nextAt = laterAt = -1; return; }
            if (laterLoad != null) { nextAt = laterAt; nextLoad = laterLoad; }
            else { nextAt = PickOther(poolAt); nextLoad = Resources.LoadAsync<Texture2D>(pool[nextAt]); }
            laterAt = PickOther(nextAt);
            if (pool.Length > 2) while (laterAt == poolAt || laterAt == nextAt) laterAt = (laterAt + 1) % pool.Length;   // never the one on screen: it is unloaded on the swap
            laterLoad = Resources.LoadAsync<Texture2D>(pool[laterAt]);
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
            var g = police ? new Color(.05f, .16f, .48f, keyArt ? 0f : .04f) : new Color(.25f, .12f, 0f, keyArt ? 0f : .02f);   // 25 Dec: the key art shows exactly as painted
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
            Drop(nextLoad, nextAt); Drop(laterLoad, laterAt);
            nextLoad = laterLoad = null; nextAt = laterAt = -1; fadeT = -1f;
        }
        /// <summary>Frees a preloaded slide that was never shown (own LoadingArt only).</summary>
        void Drop(ResourceRequest r, int at)
        {
            if (r != null && r.isDone && at >= 0 && at < pool.Length && pool[at].StartsWith("LoadingArt/", System.StringComparison.Ordinal)) Unload(r.asset as Texture);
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
                var c = Wp15Glass.GoldLight; c.a = bar.value > .002f ? .6f + .25f * Mathf.Sin(t * 6f) : 0f; headImg.color = c;
                if (barGlowRt) { var gs = barGlowRt.sizeDelta; gs.x = filled + 40f; barGlowRt.sizeDelta = gs; }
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
                    var col = Color.Lerp(Wp15Glass.Gold, Color.white, .45f); col.a = 0f; edgeImg[i].color = col;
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
