using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace HooliganManager.UIKit.Wp15
{
    /// <summary>
    /// One short message pill near the bottom of the screen ("Ad not available, try later"). One toast at a time, never blocks input,
    /// disappears after about 2.6 s. Used instead of a dead button or a popup for small refusals.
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
            Wp15Motion.Pop(pill.rectTransform, 0f, .9f, .18f);
            pill.gameObject.AddComponent<Wp15DelayedDestroy>().At(2.6f);
        }
    }
}
