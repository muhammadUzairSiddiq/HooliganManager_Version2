using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace HooliganManager.Frontend
{
    /// <summary>
    /// Splash scene: logo fade in, preload the config assets and start the ad SDK (after consent), fade out, then Login.
    /// If consent was never answered (scene opened directly) it hands over to the GDPR scene first, which returns here.
    /// </summary>
    public sealed class SplashController : MonoBehaviour
    {
        public string gdprScene = "Gdpr", nextScene = "Login";
        public float fadeIn = .7f, hold = .9f, fadeOut = .5f, minTotal = 2f;
        public CanvasGroup logoGroup;

        IEnumerator Start()
        {
            if (!ConsentService.Answered && Application.CanStreamedLevelBeLoaded(gdprScene)) { SceneManager.LoadScene(gdprScene); yield break; }
            if (!logoGroup) BuildLogo();
            logoGroup.alpha = 0f;
            float start = Time.realtimeSinceStartup;

            yield return Fade(0f, 1f, fadeIn);

            // Preload: the small config assets every later scene needs, then the ad SDK (consent already applied).
            Resources.Load<MonetizationConfig>(MonetizationConfig.ResourcePath);
            var reqs = new[] { Resources.LoadAsync<DailyRewardTable>(DailyRewardTable.ResourcePath), Resources.LoadAsync<IapCatalog>(IapCatalog.ResourcePath), Resources.LoadAsync<PlayFabConfig>("PlayFabConfig") };
            foreach (var r in reqs) while (!r.isDone) yield return null;
            HooliganManager.MobileLifecycle.AfterMenuFrame(() => AdsService.Instance.Initialize());   // 23 Dec: SDK init after the first menu frame, not on the splash

            while (Time.realtimeSinceStartup - start < minTotal) yield return null;
            yield return new WaitForSecondsRealtime(hold);
            yield return Fade(1f, 0f, fadeOut);

            if (Application.CanStreamedLevelBeLoaded(nextScene)) HooliganManager.UIKit.UiScreenTransition.Load(nextScene);
            else Debug.LogError("[Splash] scene '" + nextScene + "' is not in Build Settings");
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
