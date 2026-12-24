using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace HooliganManager.Frontend
{
    /// <summary>
    /// Splash scene: logo punch-in (scale overshoot + light sweep), preload the config assets, fade out, then Login.
    /// If consent was never answered (scene opened directly) it hands over to the GDPR scene first, which returns here.
    /// 24 Dec motion pass: the whole splash is about 1.3 s (was up to 3 s) and a tap skips the hold; the preload still finishes first.
    /// </summary>
    public sealed class SplashController : MonoBehaviour
    {
        public string gdprScene = "Gdpr", nextScene = "Login";
        public float fadeIn = .7f, hold = .9f, fadeOut = .5f, minTotal = 2f;   // scene values are capped in code (FadeIn/Hold/FadeOut/MinTotal)
        public CanvasGroup logoGroup;

        const float FadeIn = .3f, Hold = .35f, FadeOut = .22f, MinTotal = .95f;
        bool skip;

        IEnumerator Start()
        {
            if (!ConsentService.Answered && Application.CanStreamedLevelBeLoaded(gdprScene)) { SceneManager.LoadScene(gdprScene); yield break; }
            if (!logoGroup) BuildLogo();
            logoGroup.alpha = 0f;
            float start = Time.realtimeSinceStartup;

            // logo punch-in: 0.55 -> 1.1 -> 1 over 0.45 s while it fades in, a light sweep crosses it once it lands
            var logoRt = logoGroup.transform as RectTransform;
            if (logoRt) HooliganManager.UIKit.Wp15.Wp15Motion.Pop(logoRt, 0f, .55f, .45f);
            var art = FindLogoArt();
            if (art) HooliganManager.UIKit.Wp15.Wp15Motion.LogoShine(art, 2.4f, .35f);
            HooliganManager.UIKit.Wp15.Wp15Sfx.Whoosh();
            yield return Fade(0f, 1f, Mathf.Min(fadeIn, FadeIn));

            // Preload: the small config assets every later scene needs, then the ad SDK (consent already applied).
            Resources.Load<MonetizationConfig>(MonetizationConfig.ResourcePath);
            var reqs = new[] { Resources.LoadAsync<DailyRewardTable>(DailyRewardTable.ResourcePath), Resources.LoadAsync<IapCatalog>(IapCatalog.ResourcePath), Resources.LoadAsync<PlayFabConfig>("PlayFabConfig") };
            foreach (var r in reqs) while (!r.isDone) yield return null;
            HooliganManager.MobileLifecycle.AfterMenuFrame(() => AdsService.Instance.Initialize());   // 23 Dec: SDK init after the first menu frame, not on the splash

            float min = Mathf.Min(minTotal, MinTotal), hl = Mathf.Min(hold, Hold);
            while (!skip && Time.realtimeSinceStartup - start < min) yield return null;
            for (float t = 0f; !skip && t < hl; t += Time.unscaledDeltaTime) yield return null;
            yield return Fade(1f, 0f, Mathf.Min(fadeOut, FadeOut));

            if (Application.CanStreamedLevelBeLoaded(nextScene)) HooliganManager.UIKit.UiScreenTransition.Load(nextScene);
            else Debug.LogError("[Splash] scene '" + nextScene + "' is not in Build Settings");
        }

        void Update()
        {
            if (skip) return;
            var p = UnityEngine.InputSystem.Pointer.current;   // tap / click anywhere skips the hold
            if (p != null && p.press.wasPressedThisFrame) skip = true;
        }

        UnityEngine.UI.Image FindLogoArt()
        {
            foreach (var img in logoGroup.GetComponentsInChildren<UnityEngine.UI.Image>(true))
                if (img.sprite && img.rectTransform.rect.width < 1400f) return img;   // the logo art, not a full-screen backdrop
            return null;
        }

        IEnumerator Fade(float from, float to, float seconds)
        {
            float t = 0f;
            while (t < seconds) { t += Time.unscaledDeltaTime; logoGroup.alpha = Mathf.Lerp(from, to, Mathf.Clamp01(t / Mathf.Max(.01f, seconds))); yield return null; }
            logoGroup.alpha = to;
        }

        // Fallback when the scene has no logo group: a text logo in the existing style.
        void BuildLogo()
        {
            var canvas = FindFirstObjectByType<Canvas>();
            if (!canvas) return;
            var rt = LandscapeUI.Rect("Logo", canvas.transform, 0, 0, 1600, 900);
            LandscapeUI.Stretch(rt);
            logoGroup = rt.gameObject.AddComponent<CanvasGroup>();
            // children are authored in the 1600 x 900 frame and stay centred on every aspect
            
            LandscapeUI.Text("Title", rt, "HOOLIGAN MANAGER", 200, 360, 1200, 120, 84, LandscapeUI.White, true, TextAlignmentOptions.Center);
            LandscapeUI.Text("Tag", rt, "RTS · FIRM · CITY", 200, 480, 1200, 50, 28, LandscapeUI.Gold, true, TextAlignmentOptions.Center);
            HooliganManager.UIKit.ResponsiveLayout.AnchorChildren(rt, null, .5f);
        }
    }
}
