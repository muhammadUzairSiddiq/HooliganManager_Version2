using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace HooliganManager.UIKit
{
    /// <summary>
    /// Loading screen content: progress bar plus a rotating tips list. Used by <see cref="UiScreenTransition"/> (built with
    /// <see cref="BuildDefault"/>), or assign the fields on your own panel.
    /// </summary>
    public sealed class LoadingScreen : MonoBehaviour
    {
        public RectTransform root;               // shown/hidden as a whole
        public Image barFill;                    // Image.Type.Filled, or any Image whose width is driven
        public TextMeshProUGUI percentText, tipText, titleText;
        public float tipSeconds = 3.4f;
        public string[] tips =
        {
            "Tap a member, then tap the street to send them there.",
            "Keep the crew together: a lone lad loses every fight.",
            "Build the HQ first; it opens the Matchday and the street war.",
            "Supplies run out. Gather them before you train.",
            "Watch the scout reports: they tell you which corner is hit next.",
            "Police heat fades when your lads stay quiet.",
            "Upgrade the training yard to make every member tougher.",
        };

        float progress; Coroutine tipRun; int tipIndex;

        void OnEnable() { if (root && root.gameObject.activeSelf && tipRun == null) tipRun = StartCoroutine(Tips()); }
        void OnDisable() { tipRun = null; }

        public void Show()
        {
            if (!root) BuildDefault();
            root.gameObject.SetActive(true); SetProgress(0);
            if (tipRun != null) StopCoroutine(tipRun);
            tipIndex = Random.Range(0, Mathf.Max(1, tips.Length));
            tipRun = StartCoroutine(Tips());
        }
        public void Hide() { if (root) root.gameObject.SetActive(false); if (tipRun != null) { StopCoroutine(tipRun); tipRun = null; } }

        public void SetProgress(float p)
        {
            progress = Mathf.Clamp01(p);
            if (barFill)
            {
                if (barFill.type == Image.Type.Filled) barFill.fillAmount = progress;
                else { var r = barFill.rectTransform; r.anchorMin = new Vector2(0, 0); r.anchorMax = new Vector2(progress, 1); r.offsetMin = r.offsetMax = Vector2.zero; }
            }
            if (percentText) percentText.text = Mathf.RoundToInt(progress * 100) + "%";
        }

        IEnumerator Tips()
        {
            var g = tipText ? tipText.GetComponent<CanvasGroup>() ?? tipText.gameObject.AddComponent<CanvasGroup>() : null;
            while (true)
            {
                if (tipText && tips != null && tips.Length > 0) tipText.text = "TIP · " + tips[tipIndex++ % tips.Length];
                if (g) yield return UiTween.Fade(g, 1, .3f);
                yield return Wait(tipSeconds);
                if (g) yield return UiTween.Fade(g, 0, .25f);
            }
        }
        static IEnumerator Wait(float s) { for (float t = 0; t < s; t += Time.unscaledDeltaTime) yield return null; }

        /// <summary>Builds a full-screen loading layout under this object (1920x1080 reference, anchored to stretch/bottom).</summary>
        public void BuildDefault()
        {
            var rt = (RectTransform)new GameObject("Loading", typeof(RectTransform)).transform; rt.SetParent(transform, false);
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;
            root = rt;
            titleText = Text(rt, "Title", "LOADING", 54, FontStyles.Bold, new Vector2(.5f, .58f), new Vector2(900, 90));
            var track = new GameObject("Bar", typeof(RectTransform), typeof(Image)); track.transform.SetParent(rt, false);
            var tr = (RectTransform)track.transform; tr.anchorMin = tr.anchorMax = new Vector2(.5f, .46f); tr.sizeDelta = new Vector2(900, 22);
            track.GetComponent<Image>().color = new Color(1, 1, 1, .12f); track.GetComponent<Image>().raycastTarget = false;
            var fill = new GameObject("Fill", typeof(RectTransform), typeof(Image)); fill.transform.SetParent(tr, false);
            barFill = fill.GetComponent<Image>(); barFill.color = new Color32(97, 193, 116, 255); barFill.raycastTarget = false;
            percentText = Text(rt, "Percent", "0%", 28, FontStyles.Normal, new Vector2(.5f, .41f), new Vector2(300, 50));
            tipText = Text(rt, "Tip", "", 30, FontStyles.Italic, new Vector2(.5f, .22f), new Vector2(1300, 120));
            tipText.color = new Color32(155, 173, 181, 255);
            root.gameObject.SetActive(false);
        }

        static TextMeshProUGUI Text(Transform p, string name, string s, float size, FontStyles style, Vector2 anchor, Vector2 sizeDelta)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI)); go.transform.SetParent(p, false);
            var r = (RectTransform)go.transform; r.anchorMin = r.anchorMax = anchor; r.sizeDelta = sizeDelta;
            var t = go.GetComponent<TextMeshProUGUI>(); t.text = s; t.fontSize = size; t.fontStyle = style; t.alignment = TextAlignmentOptions.Center;
            t.color = new Color32(238, 241, 234, 255); t.raycastTarget = false; t.enableWordWrapping = true;
            return t;
        }
    }
}
