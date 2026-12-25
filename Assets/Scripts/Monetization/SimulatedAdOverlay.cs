using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Editor / no-SDK stand-in for a rewarded ad: a full-screen, clearly labelled "TEST AD" with a countdown. It blocks input like a
/// real ad and carries no network call. AdsService decides when the reward is granted (after the countdown).
/// Never used on a device build with the real MAX SDK active.
/// </summary>
public sealed class SimulatedAdOverlay : MonoBehaviour
{
    static SimulatedAdOverlay current;
    TextMeshProUGUI countdown;

    public static void Show(string placement, float seconds)
    {
        Hide();
        var go = new GameObject("Simulated Ad", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        DontDestroyOnLoad(go);
        var canvas = go.GetComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 32000;
        var scaler = go.GetComponent<CanvasScaler>(); scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; scaler.referenceResolution = new Vector2(1920, 1080); scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;   // 24 Dec: one 16:9 rule
        var back = new GameObject("Back", typeof(RectTransform), typeof(Image)); back.transform.SetParent(go.transform, false);
        var rt = (RectTransform)back.transform; rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;
        back.GetComponent<Image>().color = new Color(.02f, .03f, .05f, .96f);
        Label(back.transform, "TEST AD", 96, new Vector2(0, 120), new Color(1f, .78f, .2f));
        Label(back.transform, "Simulated rewarded ad (" + placement + "). No network, no money.", 34, new Vector2(0, 30), new Color(.8f, .85f, .9f));
        var o = go.AddComponent<SimulatedAdOverlay>(); current = o;
        o.countdown = Label(back.transform, "", 64, new Vector2(0, -90), Color.white);
        o.StartCoroutine(o.Run(seconds));
    }

    public static void Hide() { if (current) Destroy(current.gameObject); current = null; }

    System.Collections.IEnumerator Run(float seconds)
    {
        float end = Time.unscaledTime + seconds;
        while (Time.unscaledTime < end) { if (countdown) countdown.SetText("Reward in {0:0.0} s", end - Time.unscaledTime); yield return null; }
    }

    static TextMeshProUGUI Label(Transform parent, string text, float size, Vector2 pos, Color color)
    {
        var go = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI)); go.transform.SetParent(parent, false);
        var rt = (RectTransform)go.transform; rt.sizeDelta = new Vector2(1500, size * 1.4f); rt.anchoredPosition = pos;
        var t = go.GetComponent<TextMeshProUGUI>(); if (HooliganManager.UIKit.Wp15.Wp15Fonts.Display) t.font = HooliganManager.UIKit.Wp15.Wp15Fonts.Display; t.text = text; t.fontSize = size; t.alignment = TextAlignmentOptions.Center; t.color = color; t.raycastTarget = false;
        return t;
    }
}
