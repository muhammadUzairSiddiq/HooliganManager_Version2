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
        bool police; string[] tips; int tipIndex; float nextTip, shown, target, clock;
        RawImage art; Image grade; Wp15Meter bar; RectTransform barTrack, shineRt, headRt, spinner; Image[] dots; Image headImg;
        TextMeshProUGUI percent, tip, status, areaCode, areaName; Image codeTag; CanvasGroup tipGroup;

        public static Wp15LoadingScreen Open(bool policeMode, string code, string area)
        {
            if (!instance)
            {
                instance = Create<Wp15LoadingScreen>("WP15 Loading", 900);
                if (Application.isPlaying) DontDestroyOnLoad(instance.gameObject);
            }
            instance.Configure(policeMode); instance.SetArea(code, area); instance.SetProgress(0f, true); instance.SetStatus("");
            instance.Show();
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

        public static void CloseIfOpen() { if (instance) instance.Hide(); }

        protected override void Build()
        {
            var cover = Wp15CoverImage.Create(Back, null, "KeyArt"); art = cover.image;
            grade = Wp15Ui.Image("Grade", Back, null, new Color(0, 0, 0, 0)); Wp15Ui.Fill(grade.rectTransform);   // Police blue grade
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
            Enter(tipRt, Wp15Enter.Fade, .2f);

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
            Pose(0f);
        }

        void Configure(bool policeMode)
        {
            police = policeMode; tips = police ? PoliceTips : HooliganTips; tipIndex = Random.Range(0, tips.Length);
            var tex = Resources.Load<Texture2D>(police ? PoliceArt : HooliganArt);
            art.texture = tex ? tex : T.KeyArt(police); art.color = art.texture ? Color.white : T.ink1;
            art.GetComponent<Wp15CoverImage>().Fit();
            grade.color = police ? new Color(.05f, .16f, .48f, .32f) : new Color(.25f, .12f, 0f, .12f);
            var team = Wp15Style.TeamFace(police);
            bar.SetColor(team);
            if (codeTag) codeTag.color = police ? T.police : T.firm;
            if (areaCode) areaCode.color = police ? Color.white : T.textOnLight;
            Wp15Style.Gradient(areaName, police);
            for (int i = 0; i < dots.Length; i++) dots[i].color = police ? new Color(.75f, .87f, 1f, 1f) : new Color(1f, .9f, .6f, 1f);
            Wp15MenuLife.Attach(Back, police, false);   // drift + beams + flares, once per screen (re-attach returns the same)
            UiText.Set(tip, tips[tipIndex]); nextTip = Time.unscaledTime + 5f;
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
            float dt = Time.unscaledDeltaTime;
            if (!Mathf.Approximately(shown, target))
            {
                shown = Mathf.MoveTowards(shown, target, Mathf.Max(.35f * dt, (target - shown) * 6f * dt));
                bar.Set(shown);
            }
            clock += dt;
            Pose(clock);
            if (tips != null && Time.unscaledTime >= nextTip)
            {
                nextTip = Time.unscaledTime + 5f; tipIndex = (tipIndex + 1) % tips.Length;
                UiText.Set(tip, tips[tipIndex]);       // one string assignment per 5 s
                Wp15Motion.FadeTo(tipGroup, 0f, 1f, .3f);
            }
        }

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
        }
    }
}
