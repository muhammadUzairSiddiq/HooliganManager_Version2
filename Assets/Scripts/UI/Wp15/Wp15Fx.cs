using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace HooliganManager.UIKit.Wp15
{
    /// <summary>
    /// 24 Dec flair pass 2: big-moment FX + the UI sound/haptic pass. One overlay canvas (2400x1080 Expand, no raycaster), built once:
    /// - Flash: white screen flash (victory, purchase).
    /// - WinMoment: flash + short slow-mo punch (0.3x for 0.35 s real time, only when the game is running at 1x) + Heavy haptic.
    /// - DamagePulse: red edge vignette pulse when your crew takes damage (CrewDamage.Tick polls HP 4x a second, no events needed).
    /// - Banner: "SHIFT START" / "MATCHDAY 3" ribbon slams in (2.2x → 1 ease-out-back), holds, slides away.
    /// - Sfx: click / whoosh / coin / reward / banner / open from the project's own clips (Resources/Audio/Presentation), rate-limited.
    /// Haptics go through HooliganManager.Haptics (Light / Medium / Heavy, player switch, throttled).
    /// Edit mode and reduced motion: no flash, no slow-mo, no vignette (sounds still play in Play mode).
    /// </summary>
    public sealed class Wp15Fx : MonoBehaviour
    {
        static Wp15Fx runner;
        Image flash, vignette; RectTransform bannerRt; Image bannerRibbon; TextMeshProUGUI bannerText; CanvasGroup bannerGroup;
        float flashStart = -10f, flashLife = .2f, flashPeak = .7f;
        float vigStart = -10f, vigPeak; static float lastBuzz = -10f;
        float slowEnd = -1f, slowPrevScale = 1f; bool slowActive;
        float bannerHideAt = -1f;

        static bool Live => Application.isPlaying && !Wp15Motion.Reduced;

        static Wp15Fx R
        {
            get
            {
                if (runner || !Application.isPlaying) return runner;
                var safe = Wp15Ui.CanvasRoot("WP15 Fx", null, 31980, out var canvas);
                var ray = canvas.GetComponent<GraphicRaycaster>(); if (ray) Destroy(ray);
                DontDestroyOnLoad(canvas.gameObject);
                runner = canvas.gameObject.AddComponent<Wp15Fx>(); runner.Build(canvas.transform, safe);
                return runner;
            }
        }

        void Build(Transform root, RectTransform safe)
        {
            vignette = Wp15Ui.Image("Vignette", root, Sprite.Create(VignetteTexture(), new Rect(0, 0, 64, 64), new Vector2(.5f, .5f)), new Color(.85f, .05f, .08f, 0f));
            vignette.preserveAspect = false; Wp15Ui.Fill(vignette.rectTransform); vignette.gameObject.SetActive(false);
            flash = Wp15Ui.Image("Flash", root, null, new Color(1, 1, 1, 0)); Wp15Ui.Fill(flash.rectTransform); flash.gameObject.SetActive(false);
            bannerRt = Wp15Ui.Rect("Banner", safe, Wp15Anchor.Center, 0, -140, 1200, 170);
            bannerGroup = bannerRt.gameObject.AddComponent<CanvasGroup>(); bannerGroup.blocksRaycasts = false; bannerGroup.interactable = false;
            bannerRibbon = Wp15Ui.Image("Ribbon", bannerRt, Wp15Atlas.Get("ribbon"), Color.white); Wp15Ui.Fill(bannerRibbon.rectTransform);
            bannerRibbon.pixelsPerUnitMultiplier = 72f / 170f;
            var sh = bannerRibbon.gameObject.AddComponent<Shadow>(); sh.effectColor = new Color(0, 0, 0, .55f); sh.effectDistance = new Vector2(0, -10);
            bannerText = Wp15Ui.Text(bannerRt, "", Wp15Anchor.Center, 0, 4, 1040, 150, 104, Color.white, true, TextAlignmentOptions.Center);
            bannerText.characterSpacing = 8f; bannerText.textWrappingMode = TextWrappingModes.NoWrap;
            bannerRt.gameObject.SetActive(false);
        }

        static Texture2D vigTex;
        static Texture2D VignetteTexture()
        {
            if (vigTex) return vigTex;
            vigTex = new Texture2D(64, 64, TextureFormat.Alpha8, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, name = "wp15_vignette" };
            var px = new Color32[64 * 64];
            for (int y = 0; y < 64; y++) for (int x = 0; x < 64; x++)
            {
                float dx = (x + .5f) / 32f - 1f, dy = (y + .5f) / 32f - 1f;
                float d = Mathf.Max(Mathf.Abs(dx) * 1.0f, Mathf.Abs(dy) * 1.0f) * .6f + Mathf.Sqrt(dx * dx + dy * dy) * .4f;
                float a = Mathf.Clamp01((d - .62f) / .38f); a = a * a;
                px[y * 64 + x] = new Color32(255, 255, 255, (byte)(a * 255));
            }
            vigTex.SetPixels32(px); vigTex.Apply(false, true); vigTex.hideFlags |= HideFlags.DontUnloadUnusedAsset;
            return vigTex;
        }

        // ---------------- API ----------------

        /// <summary>White full-screen flash (peak alpha, seconds).</summary>
        public static void Flash(float peak = .65f, float life = .22f)
        {
            if (!Live) return; var r = R; if (!r) return;
            r.flashStart = Time.unscaledTime; r.flashLife = life; r.flashPeak = peak;
            r.flash.gameObject.SetActive(true); r.flash.transform.SetAsLastSibling();
        }

        /// <summary>Victory: flash, slow-mo punch (only from normal speed), heavy haptic, reward jingle.</summary>
        public static void WinMoment()
        {
            Sfx(Cue.Reward); Haptics.Heavy();
            if (!Live) return; var r = R; if (!r) return;
            Flash(.75f, .3f);
            if (!r.slowActive && Mathf.Approximately(Time.timeScale, 1f))
            {
                r.slowActive = true; r.slowPrevScale = Time.timeScale; Time.timeScale = .3f; r.slowEnd = Time.unscaledTime + .35f;
            }
        }

        /// <summary>Red edge vignette pulse; <paramref name="strength"/> 0..1 (bigger hits pulse harder).</summary>
        public static void DamagePulse(float strength = .6f)
        {
            if (!Live) return; var r = R; if (!r) return;
            float now = Time.unscaledTime;
            // 25 Dec: during a fight this fired 4 times a second: the whole screen stayed red and the phone kept buzzing.
            // One light pulse, then a pause.
            if (now - r.vigStart < 1.6f) return;
            r.vigPeak = Mathf.Clamp(strength * .2f, .06f, .16f);
            r.vigStart = now; r.vignette.gameObject.SetActive(true);
            if (now - lastBuzz > 4f) { lastBuzz = now; Haptics.Medium(); }
        }

        /// <summary>Scene-start banner: slams in, holds <paramref name="hold"/> s, slides out. Police = blue ribbon, Hooligan = green.</summary>
        public static void Banner(string text, bool police, float hold = 1.3f)
        {
            if (string.IsNullOrEmpty(text) || !Application.isPlaying) return; var r = R; if (!r) return;
            r.bannerRt.gameObject.SetActive(true);
            r.bannerRibbon.color = Wp15Style.TeamFace(police);
            UiText.Set(r.bannerText, text); Wp15Style.Title(r.bannerText, police);
            r.bannerRt.anchoredPosition = new Vector2(0, 140f);   // Center anchor, y down: matches Wp15Ui.Place(Center, 0, -140)
            r.bannerGroup.alpha = 1f;
            if (!Wp15Motion.Reduced)
            {
                r.bannerRt.localScale = Vector3.one * 2.2f;
                Wp15Motion.FadeTo(r.bannerGroup, 0f, 1f, .08f);
                Wp15Motion.ScaleTo(r.bannerRt, 1f, .32f, 0f, Wp15Motion.Ease.OutBack);
                Wp15Motion.ScreenShake(r.bannerRt, 10f, .2f, .26f);
            }
            else r.bannerRt.localScale = Vector3.one;
            r.bannerHideAt = Time.unscaledTime + .32f + hold;
            Sfx(Cue.Banner); Haptics.Medium();
        }

        // ---------------- sound ----------------

        public enum Cue { Click, Whoosh, Coin, Reward, Banner, Open, Close }
        static readonly string[] clip = { "Presentation/click_001", "Presentation/open_001", "Presentation/handleCoins", "Presentation/jingles_STEEL00", "Presentation/jingles_STEEL14", "Presentation/metalLatch", "Presentation/close_001" };
        static readonly float[] gap = { .05f, .3f, .09f, .8f, 1f, .15f, .15f };
        static readonly float[] lastCue = new float[7] { -9, -9, -9, -9, -9, -9, -9 };

        /// <summary>Plays a UI cue from the project's own clips (GameFeedback mixer, SFX volume and mute respected), rate-limited per cue.</summary>
        public static void Sfx(Cue c)
        {
            if (!Application.isPlaying) return;
            int i = (int)c; float now = Time.unscaledTime;
            if (now - lastCue[i] < gap[i]) return;
            lastCue[i] = now;
            GameFeedback.PlayLegacy(clip[i]);
        }

        // ---------------- runner ----------------

        void Update()
        {
            float now = Time.unscaledTime;
            if (flash.gameObject.activeSelf)
            {
                float k = (now - flashStart) / flashLife;
                if (k >= 1f) flash.gameObject.SetActive(false);
                else { var c = flash.color; c.a = flashPeak * (k < .15f ? k / .15f : 1f - (k - .15f) / .85f); flash.color = c; }
            }
            if (vignette.gameObject.activeSelf)
            {
                float k = (now - vigStart) / .6f;
                if (k >= 1f) vignette.gameObject.SetActive(false);
                else { var c = vignette.color; c.a = vigPeak * (k < .12f ? k / .12f : 1f - (k - .12f) / .88f); vignette.color = c; }
            }
            if (slowActive && now >= slowEnd)
            {
                slowActive = false;
                if (Mathf.Approximately(Time.timeScale, .3f)) Time.timeScale = slowPrevScale;   // only undo our own slow-mo (a pause since then wins)
            }
            if (bannerHideAt > 0f && now >= bannerHideAt)
            {
                bannerHideAt = -1f;
                Wp15Motion.SlideOut(bannerRt, new Vector2(1600f, 0f), 0f, .28f);
                Wp15Motion.FadeTo(bannerGroup, 1f, 0f, .28f);
                Sfx(Cue.Whoosh);
            }
        }

        void OnDestroy()
        {
            if (runner == this) runner = null;
            if (slowActive && Mathf.Approximately(Time.timeScale, .3f)) Time.timeScale = slowPrevScale;
        }
    }

    /// <summary>Polls the player crew's HP 4x a second and pulses the red vignette when it drops (no per-frame work, no allocation after warm-up).</summary>
    public static class Wp15CrewDamage
    {
        static readonly Dictionary<AgentController, float> hp = new Dictionary<AgentController, float>(32);
        static float next;

        public static void Tick(IReadOnlyList<AgentController> crew)
        {
            if (crew == null || Time.unscaledTime < next) return;
            next = Time.unscaledTime + .25f;
            float lost = 0f, total = 0f;
            for (int i = 0; i < crew.Count; i++)
            {
                var a = crew[i]; if (!a) continue;
                float now = a.CurrentHp; total += Mathf.Max(1f, now);
                if (hp.TryGetValue(a, out float before) && now < before - .01f) lost += before - now;
                hp[a] = now;
            }
            if (hp.Count > 64) hp.Clear();
            if (lost > 0f) Wp15Fx.DamagePulse(Mathf.Clamp01(.3f + lost / Mathf.Max(1f, total) * 6f));
        }
    }
}

namespace HooliganManager.UIKit.Wp15
{
    /// <summary>24 Dec: keeps the music ducked (0.55) while a WP15 popup is open; released 0.4 s after it closes.</summary>
    public sealed class Wp15PopupDuck : MonoBehaviour
    {
        float next;
        void Update()
        {
            if (Time.unscaledTime < next) return;
            next = Time.unscaledTime + .3f;
            HooliganManager.Audio.MusicDirector.Duck(.45f, .55f);
        }
    }
}
