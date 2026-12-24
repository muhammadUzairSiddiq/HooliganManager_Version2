#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using HooliganManager.NewCity.Police;
using HooliganManager.UIKit;
using HooliganManager.UIKit.Wp15;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace HooliganManager.Frontend.EditorTools
{
    /// <summary>
    /// 24 Dec developer: "UI goes off screen on my phone; does it look the same on every phone?" Layout maths over a device matrix
    /// (2400x1080, 2340x1080, 2778x1284 iPhone, 1920x1080, 2048x1536 iPad, 2960x1440, 1600x720) with a simulated notch /
    /// punch-hole / rounded corners / home bar (SafeAreaFitter.DebugSafe, also honoured by LandscapeViewport).
    /// FAIL: a visible button or text outside the screen or the safe area, or two buttons overlapping.
    /// WARN: a button under 120 reference units (2400x1080 Expand), a TMP text that overflows its box.
    /// Bridge "ui-fit-audit" (edit mode: login, GDPR, menu, mode select, shop, settings, loading, WP15 HUD shell both modes at
    /// L1/L4/L8, coach card, level banner, results) -> Artifacts/Wp15/Playtest/ui-fit-audit.txt.
    /// Bridge "ui-fit-audit-live:&lt;label&gt;[:level]" in Play mode (the real city / Police HUD, optional PlayerProgression level)
    /// -> Artifacts/Wp15/Playtest/ui-fit-live-&lt;label&gt;.txt. Editor layout evidence only, never a device claim.
    /// </summary>
    public static class UiFitAudit
    {
        public static readonly Vector2Int[] Sizes =
        {
            new Vector2Int(1920, 1080),   // PRIMARY: Android landscape 16:9, the developer's Game view (ui-gameview-169)
            new Vector2Int(2400, 1080), new Vector2Int(2340, 1080), new Vector2Int(2778, 1284),
            new Vector2Int(2048, 1536), new Vector2Int(2960, 1440), new Vector2Int(1600, 720),
        };
        public static readonly Vector2Int Primary = new Vector2Int(1920, 1080);
        const string Folder = Wp15FtuePlaytest.Folder;
        const float Tolerance = 2f, MinButton = 120f;

        /// <summary>Simulated device cut-outs: wide phones lose the notch / punch-hole side and the rounded corners on both sides plus
        /// the home bar; 16:9 and 4:3 keep a home-bar strip only.</summary>
        public static Rect SafeFor(Vector2Int s)
        {
            float aspect = s.x / (float)s.y;
            float side = aspect > 1.9f ? s.x * .035f : 0f, bottom = aspect > 1.9f ? s.y * .045f : s.y * .025f, top = aspect > 1.9f ? 0f : s.y * .01f;
            return new Rect(side, bottom, s.x - 2f * side, s.y - bottom - top);
        }

        /// <summary>24 Dec developer: the Game view shows exactly the phone layout: 1920x1080 landscape (16:9), the design reference.
        /// Menu Hooligan/UI/Game View 1920x1080 (16:9 phone) and bridge "ui-gameview-169". Wide phones (18:9-20:9) add side margins,
        /// 4:3 adds height; ui-fit-audit checks those.</summary>
        [MenuItem("Hooligan/UI/Game View 1920x1080 (16:9 phone)")]
        public static void GameView169()
        {
            string note = Wp15HudPlaytest.SetGameView(Primary);
            Debug.Log("[ui-gameview-169] Game view 1920x1080 landscape (16:9)" + (string.IsNullOrEmpty(note) ? "" : " - " + note));
        }

        // ------------------------------------------------------------------ edit mode

        public static void Run()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) { Debug.LogError("[ui-fit-audit] Stop Play mode first (or use ui-fit-audit-live)."); return; }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var sb = new StringBuilder($"UI FIT AUDIT (edit mode) {DateTime.Now:yyyy-MM-dd HH:mm}  sizes: {string.Join(", ", Sizes.Select(s => s.x + "x" + s.y))}\n");
            int pass = 0, fail = 0, warnN = 0, unbuilt = 0, primaryFail = 0;
            bool keepAll = Wp15HudGate.UnlockAll; var keepFn = Wp15HudGate.IsUnlocked;
            foreach (var (name, build) in Screens())
            {
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                try { build(); }
                catch (Exception e) { unbuilt++; sb.AppendLine($"SKIP  {name}: not buildable in edit mode ({e.GetType().Name}: {e.Message.Split('\n')[0]})"); continue; }
                foreach (var size in Sizes)
                {
                    var warns = new List<string>();
                    var findings = MeasureEdit(size, warns);
                    string label = $"{name} @ {size.x}x{size.y}" + (size == Primary ? " [PRIMARY 16:9]" : "");
                    if (findings.Count == 0) { pass++; sb.AppendLine("PASS  " + label + (warns.Count > 0 ? $"  ({warns.Count} warn)" : "")); }
                    else { fail++; if (size == Primary) primaryFail++; sb.AppendLine("FAIL  " + label); foreach (var f in findings.Take(10)) sb.AppendLine("        " + f); if (findings.Count > 10) sb.AppendLine($"        ... {findings.Count - 10} more"); }
                    foreach (var w in warns.Take(4)) sb.AppendLine("  warn  " + w);
                    warnN += warns.Count;
                }
            }
            Wp15HudGate.UnlockAll = keepAll; Wp15HudGate.IsUnlocked = keepFn;
            SafeAreaFitter.DebugSafe = null; SafeAreaFitter.DebugScreen = null;
            sb.AppendLine($"\nPRIMARY 1920x1080 (16:9): {(primaryFail == 0 ? "PASS" : primaryFail + " screen(s) FAIL")}");
            sb.AppendLine($"RESULT: {pass} pass / {fail} fail / {warnN} warn / {unbuilt} not buildable in edit mode (layout maths, not a device check)");
            Directory.CreateDirectory(Folder); File.WriteAllText(Folder + "ui-fit-audit.txt", sb.ToString());
            Debug.Log($"[ui-fit-audit] {pass} pass / {fail} fail / {warnN} warn -> {Folder}ui-fit-audit.txt");
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        }

        static IEnumerable<(string, Action)> Screens()
        {
            yield return ("Login", () => Wp15Screen.Create<Wp15LoginScreen>("A Login", 10).Show());
            yield return ("GDPR", () => GdprPopup.Show(null));
            yield return ("Main menu", () => Wp15Screen.Create<Wp15MainMenuScreen>("A MainMenu", 10).Show());
            yield return ("Mode select", () => Wp15Screen.Create<Wp15ModeSelectScreen>("A ModeSelect", 10).Show());
            yield return ("Shop daily", () => Wp15ShopScreen.Open("daily"));
            yield return ("Shop gems", () => Wp15ShopScreen.Open("gems"));
            yield return ("Shop items", () => Wp15ShopScreen.Open("items"));
            for (int t = 0; t <= 5; t++) { int tab = t; yield return ("Settings tab " + tab, () => Wp15Popups.SettingsPro(tab)); }
            yield return ("Loading home", () => Wp15LoadingScreen.Open(false, "A1", "Market Street"));
            yield return ("Loading police", () => Wp15LoadingScreen.Open(true, "A3", "Civic Square"));
            foreach (int lv in new[] { 1, 4, 8 })
            {
                int l = lv;
                yield return ($"HUD Hooligan L{l}", () => Hud(false, l));
                yield return ($"HUD Police L{l}", () => Hud(true, l));
            }
            yield return ("Coach card", () =>
            {
                var c = Wp15Coach.Create("A Coach", 30000);
                c.Show(); c.SetStep(1, 2, Wp15Accent.Firm);
                c.Card(Wp15Coach.CardKind.Do, null, "Tap your crew", "Tap Big Ray's lads, then tap the street to move them.", "Next", true, true);
            });
            yield return ("Level banner", () => Wp15LevelBanner.Show(PlayerProgression.Mode.Hooligan, 3));
            yield return ("Result victory", () => Wp15Result.Show(new Wp15ResultSpec { victory = true, mode = Wp15HudMode.Hooligan, title = "MATCHDAY WON", subtitle = "Stadium Quarter held", stats = new[] { ("Fights won", "3"), ("Crew", "8") } }));
            yield return ("Result police", () => Wp15Result.Show(new Wp15ResultSpec { victory = false, mode = Wp15HudMode.Police, title = "SHIFT FAILED", subtitle = "Order lost", stats = new[] { ("Arrests", "0") } }));
        }

        /// <summary>The WP15 HUD shell with the command tiles of level <paramref name="level"/> (PlayerProgression's table via the HUD gate map).</summary>
        static void Hud(bool police, int level)
        {
            var hud = Wp15RtsHud.Create(police ? Wp15HudMode.Police : Wp15HudMode.Hooligan);
            string[] names = police
                ? new[] { "Move", "Intervene", "Arrest", "Separate", "Patrol", "Guard", "Block", "Retreat", "Disperse", "Support", "Escort" }
                : new[] { "Move", "Attack", "Guard", "Patrol", "Retreat", "Special" };
            var list = names.Select(n => new Wp15Command(n.ToLowerInvariant(), n.ToUpperInvariant(), "Button " + n.ToUpperInvariant())).ToArray();
            hud.SetCommands(list, 6, police ? 128f : 144f);
            hud.FilterCommands(i =>
            {
                int at = PlayerProgression.UnlockLevel(Wp15HudGate.Map(Wp15HudGate.Command(names[i]), police));
                return at == 0 || at <= level;
            });
        }

        static List<string> MeasureEdit(Vector2Int size, List<string> warns)
        {
            var findings = new List<string>();
            var camGo = new GameObject("UiFitAuditCamera", typeof(Camera)); var cam = camGo.GetComponent<Camera>();
            var texture = new RenderTexture(size.x, size.y, 0);
            cam.targetTexture = texture; cam.orthographic = true; cam.orthographicSize = size.y / 2f; cam.nearClipPlane = .01f; cam.farClipPlane = 100f;
            camGo.transform.position = new Vector3(0, 0, -10);
            try
            {
                var safe = SafeFor(size);
                SafeAreaFitter.DebugScreen = size; SafeAreaFitter.DebugSafe = safe;
                var roots = UnityEngine.Object.FindObjectsByType<Canvas>(FindObjectsInactive.Exclude, FindObjectsSortMode.None).Where(c => c.isRootCanvas).ToList();
                foreach (var canvas in roots)
                {
                    var scaler = canvas.GetComponent<CanvasScaler>();
                    float factor = Factor(scaler, size);
                    if (scaler) scaler.enabled = false;
                    canvas.renderMode = RenderMode.ScreenSpaceCamera; canvas.worldCamera = cam; canvas.planeDistance = 1f;
                    canvas.scaleFactor = factor;
                }
                Canvas.ForceUpdateCanvases();
                foreach (var v in UnityEngine.Object.FindObjectsByType<LandscapeViewport>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)) v.Fit(safe, new Vector2(size.x, size.y));
                foreach (var f in UnityEngine.Object.FindObjectsByType<SafeAreaFitter>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)) f.Apply();
                Canvas.ForceUpdateCanvases();
                Check(roots, cam, size, safe, findings, warns);
            }
            finally
            {
                SafeAreaFitter.DebugScreen = null; SafeAreaFitter.DebugSafe = null;
                UnityEngine.Object.DestroyImmediate(camGo);
                texture.Release(); UnityEngine.Object.DestroyImmediate(texture);
            }
            return findings;
        }

        /// <summary>The scale a CanvasScaler would use at <paramref name="size"/> (with the runtime guard's rule: Expand).</summary>
        static float Factor(CanvasScaler s, Vector2Int size)
        {
            if (!s || s.uiScaleMode != CanvasScaler.ScaleMode.ScaleWithScreenSize) return s && s.uiScaleMode == CanvasScaler.ScaleMode.ConstantPixelSize ? s.scaleFactor : 1f;
            var r = CanvasScalerSetup.Frame169(s.referenceResolution);   // the runtime guard: 16:9 reference + Expand on every canvas
            return Mathf.Min(size.x / r.x, size.y / r.y);
        }

        // ------------------------------------------------------------------ shared checks

        static void Check(List<Canvas> roots, Camera cam, Vector2Int size, Rect safe, List<string> findings, List<string> warns)
        {
            var screen = new Rect(0, 0, size.x, size.y);
            float minPx = MinButton * Mathf.Min(size.x / 2400f, size.y / 1080f);
            var buttons = new List<(Button b, Rect r)>();
            foreach (var canvas in roots)
            {
                var c = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : cam;
                foreach (var b in canvas.GetComponentsInChildren<Button>(false))
                {
                    if (!Visible(b.transform)) continue;
                    var r = ScreenRect((RectTransform)b.transform, c);
                    if (r.width <= 1 || r.height <= 1) continue;
                    if (IsBackdrop(r, screen)) continue;   // full-screen tap-to-close dims are not buttons to fit
                    buttons.Add((b, r));
                    if (Mathf.Min(r.width, r.height) < minPx - Tolerance) warns.Add($"small button ({r.width:0}x{r.height:0} px < {minPx:0}): {Path(b.transform)}");
                }
                foreach (var t in canvas.GetComponentsInChildren<TMP_Text>(false))
                {
                    if (!Visible(t.transform) || string.IsNullOrWhiteSpace(t.text)) continue;
                    var r = ScreenRect(t.rectTransform, c);
                    if (r.width > 1 && r.height > 1) Inside(findings, "text", t.transform, r, screen, safe);
                    if (t.isTextOverflowing) warns.Add($"text overflows its box: {Path(t.transform)} \"{Short(t.text)}\"");
                }
            }
            foreach (var (b, r) in buttons) Inside(findings, "button", b.transform, r, screen, safe);
            for (int i = 0; i < buttons.Count; i++)
                for (int j = i + 1; j < buttons.Count; j++)
                {
                    var a = buttons[i]; var o = buttons[j];
                    if (a.b.transform.IsChildOf(o.b.transform) || o.b.transform.IsChildOf(a.b.transform)) continue;
                    float w = Mathf.Min(a.r.xMax, o.r.xMax) - Mathf.Max(a.r.xMin, o.r.xMin), h = Mathf.Min(a.r.yMax, o.r.yMax) - Mathf.Max(a.r.yMin, o.r.yMin);
                    if (w > 4f && h > 4f) findings.Add($"buttons overlap: {Path(a.b.transform)} x {Path(o.b.transform)} ({w:0}x{h:0} px)");
                }
        }

        static bool IsBackdrop(Rect r, Rect screen) => r.width >= screen.width * .95f && r.height >= screen.height * .95f;

        static void Inside(List<string> findings, string kind, Transform t, Rect r, Rect screen, Rect safe)
        {
            if (r.xMin < screen.xMin - Tolerance || r.xMax > screen.xMax + Tolerance || r.yMin < screen.yMin - Tolerance || r.yMax > screen.yMax + Tolerance)
                findings.Add($"{kind} OFF SCREEN: {Path(t)} [{r.xMin:0},{r.yMin:0} to {r.xMax:0},{r.yMax:0}]");
            else if (r.xMin < safe.xMin - Tolerance || r.xMax > safe.xMax + Tolerance || r.yMin < safe.yMin - Tolerance || r.yMax > safe.yMax + Tolerance)
                findings.Add($"{kind} outside the safe area: {Path(t)} [{r.xMin:0},{r.yMin:0} to {r.xMax:0},{r.yMax:0}] safe [{safe.xMin:0},{safe.yMin:0} to {safe.xMax:0},{safe.yMax:0}]");
        }

        static Rect ScreenRect(RectTransform rt, Camera cam)
        {
            var c = new Vector3[4]; rt.GetWorldCorners(c);
            float x0 = float.MaxValue, y0 = float.MaxValue, x1 = float.MinValue, y1 = float.MinValue;
            foreach (var w in c) { Vector2 p = RectTransformUtility.WorldToScreenPoint(cam, w); x0 = Mathf.Min(x0, p.x); y0 = Mathf.Min(y0, p.y); x1 = Mathf.Max(x1, p.x); y1 = Mathf.Max(y1, p.y); }
            return Rect.MinMaxRect(x0, y0, x1, y1);
        }

        /// <summary>Visible = active, not faded out by a CanvasGroup (locked HUD pieces), not clipped inside a scroll area.</summary>
        static bool Visible(Transform t)
        {
            if (!t.gameObject.activeInHierarchy) return false;
            var sel = t.GetComponent<Selectable>();
            if (sel && !sel.interactable && sel.targetGraphic && sel.targetGraphic.color.a <= .01f) return false;
            for (var p = t; p; p = p.parent)
            {
                var g = p.GetComponent<CanvasGroup>();
                if (g && g.alpha <= .01f) return false;
                if (p.GetComponent<ScrollRect>()) return false;
                var cv = p.GetComponent<Canvas>(); if (cv && !cv.enabled) return false;
            }
            return true;
        }

        static string Short(string s) { s = s.Replace("\n", " "); return s.Length > 40 ? s.Substring(0, 40) + "..." : s; }
        static string Path(Transform t) { var parts = new List<string>(); for (var p = t; p && parts.Count < 5; p = p.parent) parts.Insert(0, p.name); return string.Join("/", parts); }

        // ------------------------------------------------------------------ Play mode (the real HUDs)

        static int step = -1, frames; static string liveLabel; static StringBuilder liveSb; static int livePass, liveFail, liveWarn;
        static bool restoreAll; static int restoreLevel = -1; static PlayerProgression.Mode liveMode;

        /// <summary>Play mode: measures every canvas on screen at each size of the matrix (Game view resized, simulated notch).
        /// <paramref name="level"/> &gt; 0 sets the current mode's PlayerProgression level first (restored afterwards).</summary>
        public static void RunLive(string label, int level = 0)
        {
            if (!EditorApplication.isPlaying) { Debug.LogError("[ui-fit-audit-live] Enter Play mode in the city / Police scene first."); return; }
            if (step >= 0) { Debug.LogWarning("[ui-fit-audit-live] already running"); return; }
            liveLabel = string.IsNullOrEmpty(label) ? "live" : label;
            liveMode = PoliceMode.Active ? PlayerProgression.Mode.Police : PlayerProgression.Mode.Hooligan;
            if (level > 0)
            {
                restoreAll = PlayerProgression.UnlockAll; restoreLevel = PlayerProgression.Level(liveMode);
                PlayerProgression.UnlockAll = false; Wp15HudGate.UnlockAll = false; PlayerProgression.SetLevel(liveMode, level);
                Wp15HudGate.NotifyUnlocked("");   // re-applies the gate to the HUD that is already built
            }
            liveSb = new StringBuilder($"UI FIT AUDIT (Play) {liveLabel} {liveMode} level {(level > 0 ? level.ToString() : "as is")}  {DateTime.Now:yyyy-MM-dd HH:mm}\n");
            livePass = liveFail = liveWarn = 0; step = 0; frames = 0;
            EditorApplication.update -= Tick; EditorApplication.update += Tick;
        }

        static void Tick()
        {
            if (!EditorApplication.isPlaying) { Finish("play mode ended early"); return; }
            if (step >= Sizes.Length) { Finish(null); return; }
            var size = Sizes[step];
            if (frames == 0)
            {
                string w = Wp15HudPlaytest.SetGameView(size);
                if (!string.IsNullOrEmpty(w)) liveSb.AppendLine("  note " + w);
                SafeAreaFitter.DebugScreen = size; SafeAreaFitter.DebugSafe = SafeFor(size);
            }
            if (++frames < 8) return;   // the Game view, the fitters and the layout settle over a few frames
            frames = 0;
            var roots = UnityEngine.Object.FindObjectsByType<Canvas>(FindObjectsInactive.Exclude, FindObjectsSortMode.None).Where(c => c.isRootCanvas && c.enabled && c.renderMode != RenderMode.WorldSpace).ToList();
            var findings = new List<string>(); var warns = new List<string>();
            var real = new Vector2Int(Screen.width, Screen.height);
            if (real != size) liveSb.AppendLine($"  note Game view is {real.x}x{real.y}, asked {size.x}x{size.y}: measured at the real size");
            var safe = SafeFor(real); SafeAreaFitter.DebugScreen = real; SafeAreaFitter.DebugSafe = safe;
            Check(roots, null, real, safe, findings, warns);
            string label = $"{liveLabel} @ {size.x}x{size.y}" + (size == Primary ? " [PRIMARY 16:9]" : "");
            if (findings.Count == 0) { livePass++; liveSb.AppendLine("PASS  " + label + (warns.Count > 0 ? $"  ({warns.Count} warn)" : "")); }
            else { liveFail++; liveSb.AppendLine("FAIL  " + label); foreach (var f in findings.Take(12)) liveSb.AppendLine("        " + f); }
            foreach (var w in warns.Take(4)) liveSb.AppendLine("  warn  " + w);
            liveWarn += warns.Count;
            step++;
        }

        static void Finish(string why)
        {
            EditorApplication.update -= Tick; step = -1;
            SafeAreaFitter.DebugSafe = null; SafeAreaFitter.DebugScreen = null;
            if (restoreLevel > 0) { PlayerProgression.SetLevel(liveMode, restoreLevel); PlayerProgression.UnlockAll = restoreAll; restoreLevel = -1; Wp15HudGate.NotifyUnlocked(""); }
            if (why != null) liveSb.AppendLine("STOPPED: " + why);
            liveSb.AppendLine($"\nRESULT: {livePass} pass / {liveFail} fail / {liveWarn} warn (layout maths in the editor, not a device check)");
            Directory.CreateDirectory(Folder);
            string file = Folder + "ui-fit-live-" + string.Concat(liveLabel.Select(ch => char.IsLetterOrDigit(ch) || ch == '-' ? ch : '_')) + ".txt";
            File.WriteAllText(file, liveSb.ToString());
            Debug.Log($"[ui-fit-audit-live] {livePass} pass / {liveFail} fail -> {file}");
        }
    }
}
#endif
