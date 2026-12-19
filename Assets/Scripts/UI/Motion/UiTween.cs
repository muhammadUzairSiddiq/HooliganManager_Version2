using System;
using System.Collections;
using UnityEngine;

namespace HooliganManager.UIKit
{
    public static class Easing
    {
        public static float Linear(float t) => t;
        public static float OutCubic(float t) { t = 1 - t; return 1 - t * t * t; }
        public static float InCubic(float t) => t * t * t;
        public static float InOutSine(float t) => -(Mathf.Cos(Mathf.PI * t) - 1) * .5f;
        /// <summary>Overshoots past 1 then settles (popup scale-in).</summary>
        public static float OutBack(float t, float s = 1.70158f) { t -= 1; return t * t * ((s + 1) * t + s) + 1; }
        public static float InBack(float t, float s = 1.70158f) => t * t * ((s + 1) * t - s);
        public static float OutElastic(float t)
        {
            if (t <= 0) return 0; if (t >= 1) return 1;
            return Mathf.Pow(2, -10 * t) * Mathf.Sin((t * 10 - .75f) * (2 * Mathf.PI / 3)) + 1;
        }
    }

    /// <summary>Tiny unscaled-time tween helpers (no third-party package). Run with StartCoroutine.</summary>
    public static class UiTween
    {
        public static IEnumerator Run(float seconds, Action<float> apply, Func<float, float> ease = null, Action done = null)
        {
            ease = ease ?? Easing.OutCubic;
            if (seconds <= 0) { apply(ease(1f)); done?.Invoke(); yield break; }
            for (float t = 0; t < seconds; t += Time.unscaledDeltaTime) { apply(ease(Mathf.Clamp01(t / seconds))); yield return null; }
            apply(ease(1f));
            done?.Invoke();
        }

        public static IEnumerator Fade(CanvasGroup g, float to, float seconds, Func<float, float> ease = null)
        {
            if (!g) yield break; float from = g.alpha;
            yield return Run(seconds, k => g.alpha = Mathf.LerpUnclamped(from, to, k), ease);
        }

        public static IEnumerator Scale(Transform t, Vector3 to, float seconds, Func<float, float> ease = null)
        {
            if (!t) yield break; var from = t.localScale;
            yield return Run(seconds, k => { if (t) t.localScale = Vector3.LerpUnclamped(from, to, k); }, ease);
        }

        public static IEnumerator Move(RectTransform r, Vector2 to, float seconds, Func<float, float> ease = null)
        {
            if (!r) yield break; var from = r.anchoredPosition;
            yield return Run(seconds, k => { if (r) r.anchoredPosition = Vector2.LerpUnclamped(from, to, k); }, ease);
        }
    }
}
