using System;
using System.Collections;
using UnityEngine;

namespace HooliganManager.UIKit
{
    /// <summary>Popup open = scale-in with overshoot + fade; close = reverse, then deactivates. Put it on the popup root (needs/adds a CanvasGroup).</summary>
    [DisallowMultipleComponent, RequireComponent(typeof(CanvasGroup))]
    public sealed class UiPopupAnimator : MonoBehaviour
    {
        public RectTransform content;          // the panel that scales; defaults to this transform
        public float openSeconds = .32f, closeSeconds = .2f, startScale = .78f;
        public bool playOnEnable = true;
        public bool IsOpen { get; private set; }
        CanvasGroup group; Coroutine run; bool opening;

        CanvasGroup Group => group ? group : group = GetComponent<CanvasGroup>();
        Transform Body => content ? content : transform;

        void OnEnable() { if (playOnEnable && !opening) Open(); }

        public void Open()
        {
            gameObject.SetActive(true);
            Stop(); opening = true; IsOpen = true;
            Group.alpha = 0; Group.interactable = false; Body.localScale = Vector3.one * startScale;
            run = StartCoroutine(OpenRoutine());
        }

        IEnumerator OpenRoutine()
        {
            var a = StartCoroutine(UiTween.Fade(Group, 1, openSeconds * .7f, Easing.OutCubic));
            yield return UiTween.Scale(Body, Vector3.one, openSeconds, t => Easing.OutBack(t, 1.9f));
            Group.alpha = 1; Group.interactable = true; opening = false; run = null;
        }

        public void Close(Action done = null)
        {
            if (!isActiveAndEnabled) { IsOpen = false; gameObject.SetActive(false); done?.Invoke(); return; }
            Stop(); IsOpen = false; Group.interactable = false;
            run = StartCoroutine(CloseRoutine(done));
        }

        IEnumerator CloseRoutine(Action done)
        {
            StartCoroutine(UiTween.Fade(Group, 0, closeSeconds, Easing.InCubic));
            yield return UiTween.Scale(Body, Vector3.one * startScale, closeSeconds, t => Easing.InBack(t));
            run = null; opening = false; gameObject.SetActive(false); Body.localScale = Vector3.one;
            done?.Invoke();
        }

        void Stop() { if (run != null) { StopCoroutine(run); run = null; } }
        void OnDisable() { run = null; opening = false; }
    }
}
