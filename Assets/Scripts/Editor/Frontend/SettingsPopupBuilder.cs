#if UNITY_EDITOR
using System.IO;
using HooliganManager.UIKit;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace HooliganManager.Frontend.EditorTools
{
    /// <summary>
    /// Hooligan > Front-end > Build Settings Popup: writes Assets/Resources/UI/SettingsPopup.prefab (SettingsPopup + UiPopupAnimator,
    /// music/SFX sliders, vibration toggle, Low/Medium/High buttons, language placeholder, privacy/GDPR/account buttons, close).
    /// The prefab is its own 1920x1080-based layout (does not touch LandscapeUI's 1600x900 screens). Open it at runtime with SettingsPopup.Open().
    /// </summary>
    public static class SettingsPopupBuilder
    {
        const string PrefabPath = "Assets/Resources/UI/SettingsPopup.prefab";
        static readonly Color Dim = new Color(.02f, .04f, .06f, .86f);

        [MenuItem("Hooligan/Front-end/Build Settings Popup")]
        public static void Build()
        {
            Directory.CreateDirectory("Assets/Resources/UI");
            var root = new GameObject("SettingsPopup", typeof(RectTransform), typeof(CanvasGroup));
            var rt = (RectTransform)root.transform; Stretch(rt);
            var dim = LandscapeUI.Image("Dim", rt, 0, 0, 100, 100, null, Dim); Stretch(dim.rectTransform); dim.raycastTarget = true;

            // centred 1100x800 panel
            var panel = LandscapeUI.Panel("Panel", rt, 0, 0, 1100, 800, true);
            var prt = panel.rectTransform; prt.anchorMin = prt.anchorMax = prt.pivot = new Vector2(.5f, .5f); prt.anchoredPosition = Vector2.zero;

            LandscapeUI.Text("Title", prt, "SETTINGS", 0, 28, 1100, 70, 46, LandscapeUI.White, true, TextAlignmentOptions.Center);
            var popup = root.AddComponent<SettingsPopup>();
            var anim = root.AddComponent<UiPopupAnimator>(); anim.content = prt;

            // audio + vibration
            LandscapeUI.Text("MusicLabel", prt, "MUSIC", 90, 130, 220, 52, 26, LandscapeUI.White, true);
            popup.musicSlider = Slider(prt, "MusicVolume", 330, 142, 680);
            LandscapeUI.Text("SfxLabel", prt, "EFFECTS", 90, 210, 220, 52, 26, LandscapeUI.White, true);
            popup.sfxSlider = Slider(prt, "SfxVolume", 330, 222, 680);
            LandscapeUI.Text("VibLabel", prt, "VIBRATION", 90, 290, 220, 52, 26, LandscapeUI.White, true);
            popup.vibrationToggle = Toggle(prt, "Vibration", 330, 294);

            // quality
            LandscapeUI.Text("QualityLabel", prt, "QUALITY", 90, 380, 220, 52, 26, LandscapeUI.White, true);
            popup.lowButton = LandscapeUI.Button("Low", prt, "LOW", 330, 374, 210, 60);
            popup.mediumButton = LandscapeUI.Button("Medium", prt, "MEDIUM", 560, 374, 210, 60);
            popup.highButton = LandscapeUI.Button("High", prt, "HIGH", 790, 374, 210, 60);
            popup.qualityNote = LandscapeUI.Text("QualityNote", prt, "", 330, 440, 680, 36, 20, LandscapeUI.Muted);

            // language placeholder
            LandscapeUI.Text("LangLabel", prt, "LANGUAGE", 90, 500, 220, 52, 26, LandscapeUI.White, true);
            LandscapeUI.Text("LangValue", prt, "English  (more coming)", 330, 504, 680, 44, 24, LandscapeUI.Muted);

            // links
            popup.privacyButton = LandscapeUI.Button("Privacy", prt, "PRIVACY POLICY", 90, 590, 300, 60);
            popup.gdprButton = LandscapeUI.Button("Gdpr", prt, "GDPR / CONSENT", 400, 590, 300, 60);
            popup.accountButton = LandscapeUI.Button("Account", prt, "ACCOUNT", 710, 590, 300, 60);
            popup.accountLabel = LandscapeUI.Text("AccountLabel", prt, "", 90, 660, 920, 36, 20, LandscapeUI.Muted, false, TextAlignmentOptions.Center);

            popup.closeButton = LandscapeUI.Button("Close", prt, "CLOSE", 400, 705, 300, 62, "green");
            foreach (var b in new[] { popup.closeButton, popup.lowButton, popup.mediumButton, popup.highButton, popup.privacyButton, popup.gdprButton, popup.accountButton })
                if (b) b.gameObject.AddComponent<UiPressWobble>();

            var saved = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            Object.DestroyImmediate(root);
            AssetDatabase.SaveAssets();
            Debug.Log("[Frontend] Settings popup prefab written: " + PrefabPath + (saved ? "" : " (FAILED)"));
        }


        static void Stretch(RectTransform r) { r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = r.offsetMax = Vector2.zero; r.localScale = Vector3.one; }

        static Slider Slider(Transform parent, string name, float x, float y, float w)
        {
            var rt = LandscapeUI.Rect(name, parent, x, y, w, 36);
            var bg = LandscapeUI.Image("Background", rt, 0, 12, w, 12, null, new Color(1, 1, 1, .14f)); bg.raycastTarget = true;
            var fillArea = LandscapeUI.Rect("Fill Area", rt, 0, 12, w, 12);
            var fill = LandscapeUI.Image("Fill", fillArea, 0, 0, 10, 12, null, new Color32(97, 193, 116, 255));
            var handleArea = LandscapeUI.Rect("Handle Slide Area", rt, 14, 0, w - 28, 36);
            var handle = LandscapeUI.Image("Handle", handleArea, 0, 0, 28, 36, null, LandscapeUI.White); handle.raycastTarget = true;
            var s = rt.gameObject.AddComponent<Slider>();
            // Slider drives these rects by anchors, so switch them from the top-left helper layout to anchor-driven
            fill.rectTransform.anchorMin = Vector2.zero; fill.rectTransform.anchorMax = new Vector2(0, 1); fill.rectTransform.pivot = new Vector2(0, .5f); fill.rectTransform.sizeDelta = new Vector2(0, 0); fill.rectTransform.anchoredPosition = Vector2.zero;
            handle.rectTransform.anchorMin = new Vector2(0, 0); handle.rectTransform.anchorMax = new Vector2(0, 1); handle.rectTransform.pivot = new Vector2(.5f, .5f); handle.rectTransform.sizeDelta = new Vector2(28, 0); handle.rectTransform.anchoredPosition = Vector2.zero;
            Anchored(fillArea, 0, 12, w, 12); Stretch(handleArea); handleArea.offsetMin = new Vector2(14, 0); handleArea.offsetMax = new Vector2(-14, 0);
            s.fillRect = fill.rectTransform; s.handleRect = handle.rectTransform; s.targetGraphic = handle; s.direction = UnityEngine.UI.Slider.Direction.LeftToRight;
            s.minValue = 0; s.maxValue = 1; s.value = 1;
            return s;
        }

        static void Anchored(RectTransform r, float x, float y, float w, float h)
        { r.anchorMin = new Vector2(0, 1); r.anchorMax = new Vector2(0, 1); r.pivot = new Vector2(0, 1); r.anchoredPosition = new Vector2(x, -y); r.sizeDelta = new Vector2(w, h); }

        static Toggle Toggle(Transform parent, string name, float x, float y)
        {
            var rt = LandscapeUI.Rect(name, parent, x, y, 120, 44);
            var box = LandscapeUI.Image("Box", rt, 0, 0, 80, 44, null, new Color(1, 1, 1, .14f)); box.raycastTarget = true;
            var check = LandscapeUI.Image("Check", box.transform, 40, 4, 36, 36, null, new Color32(97, 193, 116, 255));
            var t = rt.gameObject.AddComponent<Toggle>(); t.targetGraphic = box; t.graphic = check; t.isOn = true;
            return t;
        }
    }
}
#endif
