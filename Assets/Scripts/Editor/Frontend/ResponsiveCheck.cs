#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using HooliganManager.UIKit;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace HooliganManager.Frontend.EditorTools
{
    /// <summary>
    /// WP14 req 7 responsive check. Menu: Hooligan > Front-end > Responsive Check. Edit-mode, no Play needed.
    /// For each front-end scene (Gdpr, Splash, Login, MainMenu incl. its mode-select and New/Continue overlays, Shop) and each
    /// game-view size (1672x941, 2400x1080, 2778x1284, 2048x1536) it renders every root canvas through a camera into a
    /// RenderTexture of that size, applies the CanvasScaler rule by hand, fits every LandscapeViewport with a synthetic notch
    /// (wide phones: 2.7 % side and 4 % bottom inset; iPad: 2 % bottom inset) and asserts that
    ///   1. every visible Button and TMP text rect lies inside the screen AND inside the safe area, and
    ///   2. no two visible Buttons overlap.
    /// UI that is built when the scene starts (Shop, GDPR popup, Splash logo) is built through its private build methods first.
    /// Result: Artifacts/NewCity/responsive.txt. The scenes are opened but never saved.
    /// </summary>
    public static class ResponsiveCheck
    {
        static readonly Vector2Int[] Sizes = { new Vector2Int(1672, 941), new Vector2Int(2400, 1080), new Vector2Int(2778, 1284), new Vector2Int(2048, 1536) };
        static readonly string[] Scenes = { "Assets/Scenes/Gdpr.unity", "Assets/Scenes/Splash.unity", "Assets/Scenes/Login.unity", "Assets/Scenes/MainMenu.unity", "Assets/Scenes/Shop.unity" };
        const string Report = "Artifacts/NewCity/responsive.txt";
        const float Tolerance = 1.5f;

        [MenuItem("Hooligan/Front-end/Responsive Check")]
        public static void Run()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) { Debug.LogError("[Responsive] Stop Play mode first."); return; }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var sb = new StringBuilder();
            int pass = 0, fail = 0;
            sb.AppendLine("WP14 RESPONSIVE CHECK " + DateTime.Now.ToString("yyyy-MM-dd HH:mm"));
            sb.AppendLine("sizes: " + string.Join(", ", Sizes.Select(s => s.x + "x" + s.y)) + "; synthetic notch insets on wide phones, 2% bottom on iPad");
            foreach (var path in Scenes)
            {
                if (!File.Exists(path)) { sb.AppendLine("WARN  scene missing, skipped: " + path); continue; }
                EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                string name = System.IO.Path.GetFileNameWithoutExtension(path);
                BuildRuntimeUi(name);
                foreach (var variant in Variants(name))
                {
                    var toggled = variant == null ? null : FindInactive(variant);
                    if (variant != null && toggled == null) { sb.AppendLine($"WARN  {name}: overlay '{variant}' not found"); continue; }
                    if (toggled) toggled.SetActive(true);
                    foreach (var size in Sizes)
                    {
                        var findings = Measure(size);
                        string label = $"{name}{(variant == null ? "" : "/" + variant)} @ {size.x}x{size.y}";
                        if (findings.Count == 0) { pass++; sb.AppendLine("PASS  " + label); }
                        else { fail++; sb.AppendLine("FAIL  " + label); foreach (var f in findings.Take(12)) sb.AppendLine("        " + f); if (findings.Count > 12) sb.AppendLine($"        (+{findings.Count - 12} more)"); }
                    }
                    if (toggled) toggled.SetActive(false);
                }
            }
            sb.AppendLine();
            sb.AppendLine($"RESULT: {pass} pass / {fail} fail");
            Directory.CreateDirectory(System.IO.Path.GetDirectoryName(Report));
            File.WriteAllText(Report, sb.ToString());
            Debug.Log($"[Responsive] {pass} pass / {fail} fail -> {Report}");
        }

        static IEnumerable<string> Variants(string scene)
        {
            yield return null;
            if (scene == "MainMenu") { yield return "FrontendModeSelect"; yield return "FrontendChoice"; }
        }

        static GameObject FindInactive(string name) =>
            Resources.FindObjectsOfTypeAll<Transform>().Where(t => t.gameObject.scene.IsValid() && t.name == name).Select(t => t.gameObject).FirstOrDefault();

        // Scenes whose UI is created in Start: run the same build methods in edit mode.
        static void BuildRuntimeUi(string scene)
        {
            const BindingFlags any = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
            if (scene == "MainMenu") { var legacy = FindInactive("LoadGame"); if (legacy) legacy.SetActive(false); }   // MainMenuController.Start hides the legacy LoadGame button; Start does not run in edit mode
            if (scene == "Shop")
                foreach (var c in UnityEngine.Object.FindObjectsByType<ShopController>(FindObjectsSortMode.None))
                {
                    var canvas = c.GetComponentInParent<Canvas>();
                    typeof(ShopController).GetField("root", any)?.SetValue(c, (RectTransform)(canvas ? canvas.transform : c.transform));
                    typeof(ShopController).GetMethod("Build", any)?.Invoke(c, null);
                }
            else if (scene == "Splash")
                foreach (var c in UnityEngine.Object.FindObjectsByType<SplashController>(FindObjectsSortMode.None))
                    typeof(SplashController).GetMethod("BuildLogo", any)?.Invoke(c, null);
            else if (scene == "Gdpr")
                GdprPopup.Show(null);
        }

        static List<string> Measure(Vector2Int size)
        {
            var findings = new List<string>();
            var camGo = new GameObject("ResponsiveCheckCamera", typeof(Camera));
            var cam = camGo.GetComponent<Camera>();
            var texture = new RenderTexture(size.x, size.y, 0);
            cam.targetTexture = texture; cam.orthographic = true; cam.orthographicSize = size.y / 2f; cam.nearClipPlane = .01f; cam.farClipPlane = 100f;
            camGo.transform.position = new Vector3(0, 0, -10);
            try
            {
                // Synthetic safe area: wide phones lose the notch sides and the home indicator.
                float aspect = size.x / (float)size.y;
                float insetX = aspect > 1.9f ? size.x * .027f : 0f, insetY = aspect > 1.9f ? size.y * .04f : size.y * .02f;
                var safe = new Rect(insetX, insetY, size.x - 2 * insetX, size.y - insetY);   // x,y = bottom-left; top edge is free
                var screen = new Rect(0, 0, size.x, size.y);

                var roots = UnityEngine.Object.FindObjectsByType<Canvas>(FindObjectsInactive.Exclude, FindObjectsSortMode.None).Where(c => c.isRootCanvas).ToList();
                foreach (var canvas in roots)
                {
                    var scaler = canvas.GetComponent<CanvasScaler>();
                    float factor = 1f;
                    if (scaler && scaler.uiScaleMode == CanvasScaler.ScaleMode.ScaleWithScreenSize)
                    {
                        float sx = size.x / scaler.referenceResolution.x, sy = size.y / scaler.referenceResolution.y;
                        factor = scaler.screenMatchMode == CanvasScaler.ScreenMatchMode.Expand ? Mathf.Min(sx, sy)
                               : scaler.screenMatchMode == CanvasScaler.ScreenMatchMode.Shrink ? Mathf.Max(sx, sy)
                               : Mathf.Pow(2f, Mathf.Lerp(Mathf.Log(sx, 2f), Mathf.Log(sy, 2f), scaler.matchWidthOrHeight));
                    }
                    if (scaler) scaler.enabled = false;
                    canvas.renderMode = RenderMode.ScreenSpaceCamera; canvas.worldCamera = cam; canvas.planeDistance = 1f;
                    canvas.scaleFactor = factor;
                }
                Canvas.ForceUpdateCanvases();
                foreach (var v in UnityEngine.Object.FindObjectsByType<LandscapeViewport>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)) v.Fit(safe, new Vector2(size.x, size.y));
                foreach (var f in UnityEngine.Object.FindObjectsByType<SafeAreaFitter>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)) f.Apply();
                Canvas.ForceUpdateCanvases();

                var buttons = new List<(Button b, Rect r)>();
                foreach (var canvas in roots)
                {
                    foreach (var graphicOwner in canvas.GetComponentsInChildren<Selectable>(false).OfType<Button>())
                        if (Visible(graphicOwner.transform)) { var r = ScreenRect(graphicOwner.transform as RectTransform, cam); if (r.width > 1 && r.height > 1) buttons.Add((graphicOwner, r)); }
                    foreach (var t in canvas.GetComponentsInChildren<TMP_Text>(false))
                    {
                        if (!Visible(t.transform) || string.IsNullOrWhiteSpace(t.text)) continue;
                        var r = ScreenRect(t.rectTransform, cam);
                        if (r.width > 1 && r.height > 1) Inside(findings, "text", t.transform, r, screen, safe);
                    }
                }
                foreach (var (b, r) in buttons) Inside(findings, "button", b.transform, r, screen, safe);
                for (int i = 0; i < buttons.Count; i++)
                    for (int j = i + 1; j < buttons.Count; j++)
                    {
                        var a = buttons[i]; var c = buttons[j];
                        if (a.b.transform.IsChildOf(c.b.transform) || c.b.transform.IsChildOf(a.b.transform)) continue;
                        float w = Mathf.Min(a.r.xMax, c.r.xMax) - Mathf.Max(a.r.xMin, c.r.xMin), h = Mathf.Min(a.r.yMax, c.r.yMax) - Mathf.Max(a.r.yMin, c.r.yMin);
                        if (w > 4f && h > 4f) findings.Add($"overlap: {Path(a.b.transform)} x {Path(c.b.transform)} ({w:0}x{h:0} px)");
                    }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(camGo);
                texture.Release(); UnityEngine.Object.DestroyImmediate(texture);
            }
            return findings;
        }

        static void Inside(List<string> findings, string kind, Transform t, Rect r, Rect screen, Rect safe)
        {
            if (r.xMin < screen.xMin - Tolerance || r.xMax > screen.xMax + Tolerance || r.yMin < screen.yMin - Tolerance || r.yMax > screen.yMax + Tolerance)
                findings.Add($"{kind} outside the screen: {Path(t)} [{r.xMin:0},{r.yMin:0} to {r.xMax:0},{r.yMax:0}]");
            else if (r.xMin < safe.xMin - Tolerance || r.xMax > safe.xMax + Tolerance || r.yMin < safe.yMin - Tolerance || r.yMax > safe.yMax + Tolerance)
                findings.Add($"{kind} outside the safe area: {Path(t)} [{r.xMin:0},{r.yMin:0} to {r.xMax:0},{r.yMax:0}] safe [{safe.xMin:0},{safe.yMin:0} to {safe.xMax:0},{safe.yMax:0}]");
        }

        static Rect ScreenRect(RectTransform rt, Camera cam)
        {
            if (!rt) return default;
            var c = new Vector3[4]; rt.GetWorldCorners(c);
            float x0 = float.MaxValue, y0 = float.MaxValue, x1 = float.MinValue, y1 = float.MinValue;
            foreach (var w in c) { Vector2 p = RectTransformUtility.WorldToScreenPoint(cam, w); x0 = Mathf.Min(x0, p.x); y0 = Mathf.Min(y0, p.y); x1 = Mathf.Max(x1, p.x); y1 = Mathf.Max(y1, p.y); }
            return Rect.MinMaxRect(x0, y0, x1, y1);
        }

        // Visible = active, not faded out by a CanvasGroup, not inside a scroll area (clipped by design).
        static bool Visible(Transform t)
        {
            if (!t.gameObject.activeInHierarchy) return false;
            var sel = t.GetComponent<Selectable>();
            if (sel && !sel.interactable && sel.targetGraphic && sel.targetGraphic.color.a <= .01f) return false;   // hidden and dead: not a tap target
            for (var p = t; p; p = p.parent)
            {
                var g = p.GetComponent<CanvasGroup>();
                if (g && g.alpha <= .01f) return false;
                if (p.GetComponent<ScrollRect>()) return false;
            }
            return true;
        }

        static string Path(Transform t)
        {
            var parts = new List<string>();
            for (var p = t; p && parts.Count < 4; p = p.parent) parts.Add(p.name);
            parts.Reverse();
            return string.Join("/", parts);
        }
    }
}
#endif
