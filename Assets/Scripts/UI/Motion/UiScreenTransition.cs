using System;
using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace HooliganManager.UIKit
{
    /// <summary>
    /// Persistent singleton: fades (or slides) a black cover over the screen while the next scene loads asynchronously, with an
    /// optional <see cref="LoadingScreen"/> for progress and tips. Call <c>UiScreenTransition.Load("MainMenu")</c>.
    /// </summary>
    public sealed class UiScreenTransition : MonoBehaviour
    {
        public enum Style { Fade, SlideLeft, SlideUp }
        public static UiScreenTransition Instance { get; private set; }
        public static bool Busy => Instance && Instance.busy;

        CanvasGroup group; RectTransform cover; bool busy; string target;   // target: the scene the running Load is going to
        LoadingScreen loading;

        static UiScreenTransition Get()
        {
            if (Instance) return Instance;
            var go = new GameObject("UiScreenTransition"); DontDestroyOnLoad(go);
            var canvas = go.AddComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 31000;
            var scaler = go.AddComponent<CanvasScaler>(); scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080); scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;   // 24 Dec: one 16:9 rule
            Instance = go.AddComponent<UiScreenTransition>();
            Instance.group = go.AddComponent<CanvasGroup>(); Instance.group.alpha = 0; Instance.group.blocksRaycasts = false;
            var c = new GameObject("Cover", typeof(RectTransform), typeof(Image)); c.transform.SetParent(go.transform, false);
            Instance.cover = (RectTransform)c.transform; Instance.cover.anchorMin = Vector2.zero; Instance.cover.anchorMax = Vector2.one; Instance.cover.offsetMin = Instance.cover.offsetMax = Vector2.zero;
            var img = c.GetComponent<Image>(); img.color = new Color(.035f, .06f, .075f, 1); img.raycastTarget = true;
            Instance.loading = c.AddComponent<LoadingScreen>(); Instance.loading.BuildDefault();
            return Instance;
        }

        /// <summary>Cover, load the scene async (progress and tips shown), reveal. Safe to call from any scene.</summary>
        public static void Load(string scene, Style style = Style.Fade, float seconds = .3f, bool showLoading = true)
            => Get().StartCoroutine(Get().Go(scene, style, seconds, showLoading));

        /// <summary>Just the cover animation for in-scene screen changes: run <paramref name="swap"/> while covered.</summary>
        public static void Swap(Action swap, Style style = Style.Fade, float seconds = .22f)
            => Get().StartCoroutine(Get().SwapRoutine(swap, style, seconds));

        IEnumerator Cover(bool on, Style style, float seconds)
        {
            group.blocksRaycasts = true;
            if (style == Style.Fade) { yield return UiTween.Fade(group, on ? 1 : 0, seconds, Easing.InOutSine); }
            else
            {
                group.alpha = 1;
                var off = style == Style.SlideLeft ? new Vector2(Screen.width * 2f, 0) : new Vector2(0, -Screen.height * 2f);
                if (on) { cover.anchoredPosition = off; yield return UiTween.Move(cover, Vector2.zero, seconds, Easing.OutCubic); }
                else { yield return UiTween.Move(cover, -off, seconds, Easing.InCubic); cover.anchoredPosition = Vector2.zero; group.alpha = 0; }
            }
            if (!on) { group.alpha = 0; group.blocksRaycasts = false; }
        }

        IEnumerator SwapRoutine(Action swap, Style style, float seconds)
        {
            if (busy) { swap?.Invoke(); yield break; }
            busy = true; loading.Hide();
            yield return Cover(true, style, seconds);
            swap?.Invoke(); yield return null;
            yield return Cover(false, style, seconds);
            busy = false;
        }

        IEnumerator Go(string scene, Style style, float seconds, bool showLoading)
        {
            // 20 Dec: a request during a running transition used to be dropped, so a scene that forwards in Start (GDPR
            // with stored consent) stayed stuck. Now it waits its turn; only a duplicate request for the same scene is dropped.
            if (busy && target == scene) yield break;
            while (busy) yield return null;
            busy = true; target = scene;
            if (!Application.CanStreamedLevelBeLoaded(scene)) { Debug.LogError("[UiScreenTransition] scene not in build: " + scene); busy = false; yield break; }
            yield return Cover(true, style, seconds);
            // 25 Dec: the old LoadingScreen UI is gone (it showed between GDPR and Login). Front scenes switch behind the plain cover; the heavy ones use the one approved Wp15LoadingScreen (mockup 08).
            loading.Hide();
            bool heavy = showLoading && (scene == GameManager.SCENE_GAME || scene == GameManager.SCENE_DASHBOARD);
            HooliganManager.UIKit.Wp15.Wp15LoadingScreen wl = heavy ? HooliganManager.UIKit.Wp15.Wp15LoadingScreen.OpenTransition(false, "Loading") : null;
            var op = SceneManager.LoadSceneAsync(HooliganManager.NewCity.NewCityHooliganEntry.Resolve(scene)); op.allowSceneActivation = false;
            float shown = 0;
            while (op.progress < .9f)
            {
                shown = Mathf.MoveTowards(shown, Mathf.Clamp01(op.progress / .9f), Time.unscaledDeltaTime * 1.2f);
                if (wl) wl.SetProgress(shown * .95f);
                yield return null;
            }
            if (heavy && !HooliganManager.ShaderWarmup.Done && HooliganManager.ShaderWarmup.Running) yield return HooliganManager.ShaderWarmup.WaitUntilDone(3f);
            if (wl) yield return HooliganManager.UIKit.Wp15.Wp15LoadingScreen.FinishBar();
            op.allowSceneActivation = true;
            while (!op.isDone) yield return null;
            yield return null;
            loading.Hide(); if (wl) HooliganManager.UIKit.Wp15.Wp15LoadingScreen.CloseIfOpen();
            yield return Cover(false, style, seconds);
            busy = false;
        }
    }
}
