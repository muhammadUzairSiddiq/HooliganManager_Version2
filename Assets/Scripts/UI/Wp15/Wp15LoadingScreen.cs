using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace HooliganManager.UIKit.Wp15
{
    /// <summary>A = area card bottom-left + full-width bar (default). B = centred crest, big percent, bar in the middle.</summary>
    public enum Wp15LoadingVariant { A, B }

    /// <summary>
    /// Screens 08A/08B: premium loading. Full-bleed key art per mode (Hooligan dusk / Police night) with slow drift,
    /// area name card, animated progress with percent, rotating tips (4 s), status line. All per-frame work is allocation-free.
    /// Use: var l = Wp15LoadingScreen.Open(police, "A1", "Harbourne Docks"); l.SetProgress(p); l.Close();
    /// </summary>
    public sealed class Wp15LoadingScreen : Wp15Screen
    {
        public static Wp15LoadingVariant Variant = Wp15LoadingVariant.A;   // developer's choice pending (WP15 md §10)
        static Wp15LoadingScreen instance;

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

        bool police; string[] tips; int tipIndex; float nextTip, shown, target, drift;
        RawImage art; RectTransform artRt; Wp15Meter bar; TextMeshProUGUI percent, tip, status, areaCode, areaName; CanvasGroup tipGroup;
        Image barGlow;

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

        /// <summary>23 Dec HUD pass 2: scene transitions (SceneTransitionManager) show this screen too, above the old overlay (32000).</summary>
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
            var cover = Wp15CoverImage.Create(Back, null, "KeyArt"); art = cover.image; artRt = (RectTransform)cover.transform;
            Wp15Ui.Fade(Back, true, 260, .6f); Wp15Ui.Fade(Back, false, 460, .95f);

            if (Variant == Wp15LoadingVariant.A)
            {
                var card = Wp15Ui.Panel("Area", Safe, Wp15Anchor.BottomLeft, 64, 170, 760, 170, null, null, false);
                areaCode = Wp15Ui.Text(card.transform, "", Wp15Anchor.TopLeft, 30, 22, 200, 40, 28, T.reward, true);
                areaName = Wp15Ui.Text(card.transform, "", Wp15Anchor.TopLeft, 30, 64, 700, 80, T.h1, T.text, true);
                Enter(card, Wp15Enter.SlideRight, .1f);
                var tipRt = Wp15Ui.Rect("Tip", Safe, Wp15Anchor.BottomRight, 64, 190, 1100, 110);
                tipGroup = Wp15Ui.Group(tipRt);
                Wp15Ui.Image("Icon", tipRt, Wp15Anchor.Left, 0, 0, 56, 56, Wp15Atlas.Icon("bell"), T.reward);
                tip = Wp15Ui.Text(tipRt, "", Wp15Anchor.Left, 80, 0, 1020, 110, 30, T.text);
                var track = Wp15Ui.Rect("Bar", Safe); Wp15Ui.FillWidth(track, 64, 64, 0, 0);
                track.anchorMin = new Vector2(0, 0); track.anchorMax = new Vector2(1, 0); track.pivot = new Vector2(.5f, 0);
                track.offsetMin = new Vector2(64, 96); track.offsetMax = new Vector2(-64, 120);
                bar = Wp15Ui.Meter(track, Wp15Anchor.Center, 0, 0, 10, 24, 0, Police() ? T.police : T.firm); Wp15Ui.Fill((RectTransform)bar.transform);
                percent = Wp15Ui.Text(Safe, "", Wp15Anchor.BottomRight, 64, 128, 200, 50, T.h3, T.text, true, TextAlignmentOptions.MidlineRight);
                status = Wp15Ui.Text(Safe, "", Wp15Anchor.BottomLeft, 64, 40, 1200, 44, 24, T.textMuted);
            }
            else
            {
                var crest = Wp15Ui.Image("Crest", Safe, Wp15Anchor.Center, 0, -170, 200, 222, Wp15Atlas.Crest("logo"), Color.white);
                Enter(crest, Wp15Enter.Pop, .05f);
                areaCode = Wp15Ui.Text(Safe, "", Wp15Anchor.Center, 0, -20, 600, 40, 28, T.reward, true, TextAlignmentOptions.Center);
                areaName = Wp15Ui.Text(Safe, "", Wp15Anchor.Center, 0, 40, 1400, 90, T.d1, T.text, true, TextAlignmentOptions.Center);
                bar = Wp15Ui.Meter(Safe, Wp15Anchor.Center, 0, 140, 1100, 24, 0, T.firm);
                percent = Wp15Ui.Text(Safe, "", Wp15Anchor.Center, 0, 196, 400, 60, T.h2, T.text, true, TextAlignmentOptions.Center);
                var tipRt = Wp15Ui.Rect("Tip", Safe, Wp15Anchor.Bottom, 0, 90, 1500, 90);
                tipGroup = Wp15Ui.Group(tipRt);
                tip = Wp15Ui.Text(tipRt, "", Wp15Anchor.Center, 0, 0, 1500, 90, 30, T.text, false, TextAlignmentOptions.Center);
                status = Wp15Ui.Text(Safe, "", Wp15Anchor.Bottom, 0, 40, 1200, 40, 24, T.textMuted, false, TextAlignmentOptions.Center);
            }
            barGlow = Wp15Ui.Image("Glow", bar.fill, Wp15Atlas.Get("glow"), new Color(1, 1, 1, .5f));
            var g = barGlow.rectTransform; g.anchorMin = new Vector2(1, .5f); g.anchorMax = new Vector2(1, .5f); g.sizeDelta = new Vector2(90, 70);
            Enter(bar, Wp15Enter.Fade, .15f);
        }

        bool Police() => police;

        void Configure(bool policeMode)
        {
            police = policeMode; tips = police ? PoliceTips : HooliganTips; tipIndex = Random.Range(0, tips.Length);
            art.texture = T.KeyArt(police); art.color = art.texture ? Color.white : T.ink1;
            art.GetComponent<Wp15CoverImage>().Fit();
            bar.SetColor(police ? T.police : T.firm);
            UiText.Set(tip, tips[tipIndex]); nextTip = Time.unscaledTime + 4f;
        }

        public void SetArea(string code, string name) { UiText.Set(areaCode, code ?? ""); UiText.Set(areaName, name ?? ""); }
        public void SetStatus(string s) => UiText.Set(status, s ?? "");
        public void SetTips(string[] custom) { if (custom != null && custom.Length > 0) { tips = custom; tipIndex = 0; UiText.Set(tip, tips[0]); } }

        /// <summary>0..1. The bar eases toward the target so jumpy async progress still looks smooth.</summary>
        public void SetProgress(float p, bool snap = false)
        {
            target = Mathf.Clamp01(p);
            if (snap) { shown = target; bar.Set(shown); percent.SetText("{0}%", Mathf.RoundToInt(shown * 100)); }
        }

        public void Close() => Hide();

        protected override void Update()
        {
            base.Update();
            float dt = Time.unscaledDeltaTime;
            if (!Mathf.Approximately(shown, target))
            {
                shown = Mathf.MoveTowards(shown, target, Mathf.Max(.35f * dt, (target - shown) * 6f * dt));
                bar.Set(shown); percent.SetText("{0}%", Mathf.RoundToInt(shown * 100));
            }
            if (!Wp15Motion.Reduced)
            {
                drift += dt;
                float s = 1.06f + .02f * Mathf.Sin(drift * .15f);
                artRt.localScale = new Vector3(s, s, 1f);
                artRt.anchoredPosition = new Vector2(Mathf.Sin(drift * .1f) * 24f, 0f);
                if (barGlow) barGlow.color = new Color(1, 1, 1, .35f + .25f * Mathf.Sin(drift * 4f));
            }
            if (tips != null && Time.unscaledTime >= nextTip)
            {
                nextTip = Time.unscaledTime + 4f; tipIndex = (tipIndex + 1) % tips.Length;
                UiText.Set(tip, tips[tipIndex]);       // 1 string assignment per 4 s (texts are static, no formatting)
                Wp15Motion.FadeTo(tipGroup, 0f, 1f, .3f);
            }
        }
    }
}
