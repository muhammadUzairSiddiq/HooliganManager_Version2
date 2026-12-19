using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;

namespace HooliganManager.UIKit
{
    /// <summary>Press squash on pointer down, springy bounce back on release. Unscaled time, no Animator.</summary>
    [DisallowMultipleComponent]
    public sealed class UiPressWobble : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        public float pressedScale = .92f;
        public float downSeconds = .07f, upSeconds = .38f;
        Vector3 rest = Vector3.one;
        Coroutine run;
        bool down;

        void Awake() => rest = transform.localScale;
        void OnDisable() { down = false; if (run != null) { StopCoroutine(run); run = null; } if (transform) transform.localScale = rest; }

        public void OnPointerDown(PointerEventData e) { down = true; Play(rest * pressedScale, downSeconds, Easing.OutCubic); }
        public void OnPointerUp(PointerEventData e) => Release();
        public void OnPointerExit(PointerEventData e) { if (down) Release(); }

        void Release() { if (!down) return; down = false; Play(rest, upSeconds, Easing.OutElastic); }

        void Play(Vector3 to, float seconds, System.Func<float, float> ease)
        {
            if (!isActiveAndEnabled) return;
            if (run != null) StopCoroutine(run);
            run = StartCoroutine(UiTween.Scale(transform, to, seconds, ease));
        }
    }
}
