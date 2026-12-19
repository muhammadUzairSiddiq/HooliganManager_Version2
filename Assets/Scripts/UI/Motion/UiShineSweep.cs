using UnityEngine;
using UnityEngine.UI;

namespace HooliganManager.UIKit
{
    /// <summary>
    /// Looping diagonal shine over a button (Play / Shop / Remove Ads). Creates a masked, non-raycast sweep band as a child
    /// of the button; if the button already has a "Shine" child it is reused. Runs on unscaled time.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class UiShineSweep : MonoBehaviour
    {
        public float period = 3.2f;       // seconds per loop (sweep + pause)
        public float sweepSeconds = .7f;
        public float angle = -18f;
        public float widthFraction = .16f;
        [Range(0, 1)] public float strength = .32f;
        public float startDelay = .4f;

        RectTransform band, rect;
        float t0;

        void OnEnable()
        {
            rect = (RectTransform)transform;
            if (!GetComponent<RectMask2D>() && !GetComponent<Mask>()) gameObject.AddComponent<RectMask2D>();
            if (!band)
            {
                var existing = transform.Find("Shine");
                if (existing) band = existing as RectTransform;
                else
                {
                    var go = new GameObject("Shine", typeof(RectTransform), typeof(Image));
                    band = (RectTransform)go.transform; band.SetParent(transform, false);
                    var img = go.GetComponent<Image>(); img.raycastTarget = false; img.color = new Color(1, 1, 1, strength);
                }
            }
            band.anchorMin = band.anchorMax = new Vector2(.5f, .5f);
            t0 = Time.unscaledTime + startDelay;
        }

        void Update()
        {
            if (!band) return;
            float w = rect.rect.width, h = rect.rect.height;
            band.sizeDelta = new Vector2(Mathf.Max(24f, w * widthFraction), h * 2f);
            band.localEulerAngles = new Vector3(0, 0, angle);
            float t = Time.unscaledTime - t0;
            if (t < 0) { band.gameObject.SetActive(false); return; }
            float phase = Mathf.Repeat(t, Mathf.Max(period, sweepSeconds)) / sweepSeconds;
            bool on = phase <= 1f;
            if (band.gameObject.activeSelf != on) band.gameObject.SetActive(on);
            if (!on) return;
            float x = Mathf.Lerp(-w * .7f, w * .7f, Easing.InOutSine(phase));
            band.anchoredPosition = new Vector2(x, 0);
        }
    }
}
