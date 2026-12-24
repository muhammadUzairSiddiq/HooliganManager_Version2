using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace HooliganManager.UIKit.Wp15
{
    /// <summary>
    /// One short message pill near the bottom of the screen ("Ad not available, try later"). One toast at a time, never blocks input,
    /// disappears after about 2.6 s. Used instead of a dead button or a popup for small refusals.
    /// 24 Dec motion pass: slides up + fades in with a small overshoot, slides back down + fades out.
    /// </summary>
    public static class Wp15Toast
    {
        static RectTransform host; static Canvas canvas; static GameObject current;
        static Wp15Theme T => Wp15Theme.Current;

        public static void Show(string message)
        {
            if (string.IsNullOrEmpty(message)) return;
            if (!host)
            {
                host = Wp15Ui.CanvasRoot("WP15 Toast", null, 30600, out canvas);
                if (Application.isPlaying) Object.DontDestroyOnLoad(canvas.gameObject);
                var gr = canvas.GetComponent<GraphicRaycaster>(); if (gr) gr.enabled = false;
            }
            if (current) Object.Destroy(current);
            var pill = Wp15Ui.Image("Toast", host, Wp15Anchor.Bottom, 0, 130, 1100, 96, Wp15Atlas.Get("pillFrame"), new Color(.06f, .09f, .14f, .96f));
            pill.raycastTarget = false;
            var t = Wp15Ui.Text(pill.transform, message, Wp15Anchor.Center, 0, 0, 1040, 90, 36, T.text, true, TextAlignmentOptions.Center);
            t.raycastTarget = false;
            current = pill.gameObject;
            var g = Wp15Ui.Group(pill.rectTransform);
            Wp15Motion.SlideIn(pill.rectTransform, new Vector2(0, -120), 0f, .26f);
            Wp15Motion.FadeTo(g, 0f, 1f, .18f);
            Wp15Sfx.Pop();
            pill.gameObject.AddComponent<Wp15ToastLife>().Begin(2.6f);
        }
    }

    /// <summary>Toast exit: at life - 0.22 s it slides down and fades, then it is destroyed.</summary>
    public sealed class Wp15ToastLife : MonoBehaviour
    {
        float outAt, dieAt; bool leaving;
        public void Begin(float life) { dieAt = Time.unscaledTime + life; outAt = dieAt - .22f; }
        void Update()
        {
            float now = Time.unscaledTime;
            if (!leaving && now >= outAt)
            {
                leaving = true;
                var rt = (RectTransform)transform;
                Wp15Motion.SlideOut(rt, new Vector2(0, -90), 0f, .2f);
                Wp15Motion.FadeTo(Wp15Ui.Group(rt), 1f, 0f, .2f);
            }
            if (now >= dieAt) Destroy(gameObject);
        }
    }
}
