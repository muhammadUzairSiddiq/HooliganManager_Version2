#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using HooliganManager.NewCity;
using HooliganManager.NewCity.EditorTools;
using HooliganManager.NewCity.Police;
using HooliganManager.UIKit;
using HooliganManager.UIKit.Wp15;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace HooliganManager.Frontend.EditorTools
{
    /// <summary>
    /// 23 Dec: bridge command "hud-wp15". The LIVE modes (ResponsiveCheckWp15 covers the WP15 screens alone in an empty scene):
    /// Hooligan city (ModernCityHud) then Police (PoliceHud + PoliceScreenHud), each at 2400x1080 and 2048x1536 Game view.
    /// Checks: (1) every WP15 command tile is on screen and inside the safe area; (2) no tile overlaps a kept old HUD panel or
    /// button by more than 10 % of the tile; (3) a finger at each tile centre hits the tile (no old canvas on top);
    /// (4) the WP15 result card draws above every HUD canvas and its buttons take the tap; (5) ResultModal (Matchday / Away
    /// scorecards) presents through WP15 with its tutorial id on the WP15 button, and the tap closes both.
    /// Report Artifacts/Wp15/Playtest/hud-wp15.txt, one capture per mode and size. Editor evidence only, no device claim.
    /// </summary>
    [InitializeOnLoad]
    public static class Wp15HudPlaytest
    {
        const string Folder = Wp15FtuePlaytest.Folder;
        const string Report = Folder + "hud-wp15.txt";
        const string HooliganSave = Folder + "hud-wp15-save.json";
        const string PoliceSavePath = Folder + "hud-wp15-police-save.json";
        static readonly Vector2Int[] Sizes = { new Vector2Int(2400, 1080), new Vector2Int(2048, 1536) };
        static readonly NewCityPlayRunner runner;
        static readonly List<string> lines = new List<string>();
        static readonly List<string> errors = new List<string>();

        static bool Police { get => SessionState.GetBool("HM.Wp15HudPlaytest.police", false); set => SessionState.SetBool("HM.Wp15HudPlaytest.police", value); }
        static int Pass { get => SessionState.GetInt("HM.Wp15HudPlaytest.pass", 0); set => SessionState.SetInt("HM.Wp15HudPlaytest.pass", value); }
        static int Fail { get => SessionState.GetInt("HM.Wp15HudPlaytest.fail", 0); set => SessionState.SetInt("HM.Wp15HudPlaytest.fail", value); }

        static Wp15HudPlaytest()
        {
            runner = new NewCityPlayRunner("HM.Wp15HudPlaytest", Run, Finish) { TimeoutSeconds = 900 };
            // part 2 starts only after EnteredEditMode: starting it earlier let the runner's own late EnteredEditMode clear its Active flag,
            // so the Police Play session ran with no routine and never exited (unity-lane, 23 Dec)
            EditorApplication.playModeStateChanged += s =>
            {
                if (s != PlayModeStateChange.EnteredEditMode || !SessionState.GetBool("HM.Wp15HudPlaytest.policePending", false)) return;
                SessionState.SetBool("HM.Wp15HudPlaytest.policePending", false);
                EditorApplication.delayCall += StartPolicePart;
            };
            if (runner.Active && !Police) SaveDataInLocal.EditorSaveOverride = Path.GetFullPath(HooliganSave);
        }

        public static void Begin()
        {
            Directory.CreateDirectory(Folder + "Captures");
            Police = false; Pass = 0; Fail = 0;
            File.WriteAllText(Report, $"WP15 LIVE HUD CHECK {DateTime.Now:yyyy-MM-dd HH:mm:ss}  (editor Play mode, Game view sizes set by reflection; layout + hit test, not a device check)\n");
            var old = SaveDataInLocal.EditorSaveOverride;
            SaveDataInLocal.EditorSaveOverride = Path.GetFullPath(HooliganSave);
            var d = new PlayerData { Money = 10000, Fans = 4, PlayerName = "QA", AcceptedPrivacyPolicy = true, MobileTutorialRequired = false };
            for (int i = 0; i < 4; i++) d.RecruitedAgents.Add(new AgentData("HUD Member " + (i + 1), i));
            SaveDataInLocal.DataSave(d);
            SaveDataInLocal.EditorSaveOverride = old;
            SaveDataInLocal.EditorSaveOverride = Path.GetFullPath(HooliganSave);
            runner.Begin();
        }

        static void StartPolicePart()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling) { EditorApplication.delayCall += StartPolicePart; return; }
            try { runner.Begin(); }
            catch (Exception e) { File.AppendAllText(Report, "ERROR police part did not start: " + e.Message + "\n"); Police = false; }
        }

        static void Finish(string error)
        {
            Application.logMessageReceived -= Log;
            if (error != null) { lines.Add("ERROR " + error); Fail++; }
            if (errors.Count > 0) { lines.Add("console errors:"); lines.AddRange(errors.Select(e => "  " + e)); }
            File.AppendAllLines(Report, lines);
            PoliceSave.OverridePath = null; SaveDataInLocal.EditorSaveOverride = null;
            if (!Police)
            {   // part 2: Police mode in a fresh Play session
                Police = true;
                SessionState.SetBool("HM.Wp15HudPlaytest.policePending", true);   // StartPolicePart runs once Unity is back in edit mode
            }
            else
            {
                Police = false;
                File.AppendAllText(Report, $"\nRESULT {Pass} PASS / {Fail} FAIL\n");
            }
        }

        static void Log(string msg, string trace, LogType type)
        {
            if ((type == LogType.Error || type == LogType.Exception) && errors.Count < 30)
                errors.Add(type + ": " + msg.Split('\n')[0] + " | " + (trace ?? "").Split('\n').FirstOrDefault());
        }
        static void Check(bool ok, string label) { lines.Add((ok ? "PASS " : "FAIL ") + label); if (ok) Pass++; else Fail++; }
        static void Info(string s) => lines.Add("     " + s);

        // ---------------- Game view size (editor reflection; WARN when this Unity version hides it) ----------------

        internal static string SetGameView(Vector2Int size)
        {
            try
            {
                var asm = typeof(Editor).Assembly;
                var sizesType = asm.GetType("UnityEditor.GameViewSizes");
                var single = typeof(ScriptableSingleton<>).MakeGenericType(sizesType);
                var sizes = single.GetProperty("instance").GetValue(null);
                var groupType = sizesType.GetProperty("currentGroupType").GetValue(sizes);
                var group = sizesType.GetMethod("GetGroup").Invoke(sizes, new[] { groupType });
                var gType = group.GetType();
                int count = (int)gType.GetMethod("GetTotalCount").Invoke(group, null), index = -1;
                for (int i = 0; i < count && index < 0; i++)
                {
                    var s = gType.GetMethod("GetGameViewSize").Invoke(group, new object[] { i });
                    var st = s.GetType();
                    if ((int)st.GetProperty("width").GetValue(s) == size.x && (int)st.GetProperty("height").GetValue(s) == size.y && st.GetProperty("sizeType").GetValue(s).ToString() == "FixedResolution") index = i;
                }
                if (index < 0)
                {
                    var sizeType = asm.GetType("UnityEditor.GameViewSize"); var kind = asm.GetType("UnityEditor.GameViewSizeType");
                    var made = Activator.CreateInstance(sizeType, Enum.Parse(kind, "FixedResolution"), size.x, size.y, "QA " + size.x + "x" + size.y);
                    gType.GetMethod("AddCustomSize").Invoke(group, new[] { made });
                    index = (int)gType.GetMethod("GetTotalCount").Invoke(group, null) - 1;
                }
                var gvType = asm.GetType("UnityEditor.GameView");
                var gv = EditorWindow.GetWindow(gvType);
                var select = gvType.GetMethod("SizeSelectionCallback", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                if (select != null) select.Invoke(gv, new object[] { index, null });
                else gvType.GetProperty("selectedSizeIndex", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic).SetValue(gv, index);
                return null;
            }
            catch (Exception e) { return e.GetType().Name + ": " + (e.InnerException ?? e).Message.Split('\n')[0]; }
        }

        // ---------------- run ----------------

        static IEnumerator Run()
        {
            HooliganManager.UIKit.Wp15.Wp15HudGate.UnlockAll = true;   // 23 Dec progression: playtests see the full HUD
            lines.Clear(); errors.Clear();
            lines.Add(Police ? "\n== POLICE (A3 Civic Square) ==" : "\n== HOOLIGAN (new city A1, ModernCityHud) ==");
            Application.logMessageReceived += Log;
            if (Police) yield return StartPolice(); else yield return StartHooligan();

            foreach (var size in Sizes)
            {
                string warn = SetGameView(size);
                yield return NewCityPlayRunner.Until(() => Screen.width == size.x && Screen.height == size.y, 5);
                yield return .6f;   // scalers, safe-area fitters and layout settle
                string label = $"{(Police ? "Police" : "Hooligan")} @ {size.x}x{size.y}";
                bool sized = Screen.width == size.x && Screen.height == size.y;
                Check(sized, $"{label}: Game view is {Screen.width}x{Screen.height}{(warn != null ? " (size not settable: " + warn + ")" : "")}");
                if (Police) PoliceSelect();
                yield return .8f;
                TilesChecks(label);
                yield return ResultChecks(label);
                ScreenCapture.CaptureScreenshot(Folder + "Captures/hud-wp15_" + (Police ? "police" : "hooligan") + "_" + size.x + "x" + size.y + ".png");
                yield return .5f;
            }
        }

        static IEnumerator StartHooligan()
        {
            CityGameplay.HomeMode = true;
            NewCityHooligan.Begin(CityAreaId.A1_MarketStreet);
            yield return NewCityPlayRunner.Until(() => BattleManager.instance && BattleManager.instance.BattleActive && ModernCityHud.Instance, 300);
            Check(ModernCityHud.Instance, "Hooligan city running with ModernCityHud");
            yield return 2f;
        }

        static IEnumerator StartPolice()
        {
            PoliceSave.OverridePath = Path.GetFullPath(PoliceSavePath);
            var career = PoliceCareer.NewCareer(); career.tutorialDone = true; PoliceSave.Save(career);   // no FTUE in this check
            yield return NewCityPlayRunner.Until(() => AreaLoader.Instance && CityCameraRig.Instance, 60);
            yield return NewCityPlayRunner.Until(() => !AreaLoader.Instance.IsLoading && AreaLoader.Instance.CurrentArea, 120);
            PoliceMode.Run(CityAreaId.A3_CivicSquare);
            yield return NewCityPlayRunner.Until(() => PoliceMode.Op && PoliceMode.Hud && PoliceMode.Op.Teams.Count > 0, 180);
            if (PoliceMode.LastError != null) throw new Exception(PoliceMode.LastError);
            Check(PoliceMode.Op, "Police mode running");
            var deploy = HooliganManager.UIKit.Wp15.Wp15Ftue.FindButton("DEPLOY");
            if (deploy) { Info(Wp15FtuePlaytest.Click(deploy)); yield return 1.5f; }
        }

        static void PoliceSelect()
        {
            var op = PoliceMode.Op;
            if (op && !op.Selected && op.Teams.Count > 0) op.SelectTeam(op.Teams[0]);   // the task bar shows only with a team selected
        }

        // ---------------- tiles ----------------

        static Rect ScreenRect(RectTransform rt)
        {
            var c = new Vector3[4]; rt.GetWorldCorners(c);
            var canvas = rt.GetComponentInParent<Canvas>(); var root = canvas ? canvas.rootCanvas : null;
            Camera cam = root && root.renderMode != RenderMode.ScreenSpaceOverlay ? root.worldCamera : null;
            Vector2 a = RectTransformUtility.WorldToScreenPoint(cam, c[0]), b = RectTransformUtility.WorldToScreenPoint(cam, c[2]);
            return Rect.MinMaxRect(Mathf.Min(a.x, b.x), Mathf.Min(a.y, b.y), Mathf.Max(a.x, b.x), Mathf.Max(a.y, b.y));
        }

        static float Overlap(Rect a, Rect b)
        {
            float w = Mathf.Min(a.xMax, b.xMax) - Mathf.Max(a.xMin, b.xMin), h = Mathf.Min(a.yMax, b.yMax) - Mathf.Max(a.yMin, b.yMin);
            return w > 0 && h > 0 ? w * h : 0f;
        }

        static void TilesChecks(string label)
        {
            var hud = UnityEngine.Object.FindObjectsByType<Wp15RtsHud>(FindObjectsInactive.Exclude).FirstOrDefault(h => h.CommandCount > 0 && h.CommandsShown);
            Check(hud, $"{label}: WP15 command bar shown (Wp15HudBridge)");
            if (!hud) return;
            var hudCanvas = hud.GetComponentInParent<Canvas>().rootCanvas;
            Rect screen = new Rect(0, 0, Screen.width, Screen.height), safe = Screen.safeArea;
            var tiles = Enumerable.Range(0, hud.CommandCount).Select(hud.Command).Where(b => b && b.gameObject.activeInHierarchy).ToList();
            Info($"{tiles.Count} tiles on canvas '{hudCanvas.name}' (order {hudCanvas.sortingOrder})");

            // the kept old HUD: buttons and raycast panels on other canvases, minus full-screen layers
            var old = UnityEngine.Object.FindObjectsByType<Graphic>(FindObjectsInactive.Exclude)
                .Where(g => g.raycastTarget && g.canvas && g.canvas.rootCanvas != hudCanvas && g.color.a > .05f && !g.GetComponentInParent<Wp15RtsHud>())
                .Where(g => !g.canvas.rootCanvas.name.StartsWith("WP15 FTUE") && !g.canvas.rootCanvas.name.StartsWith("WP15 Burst"))
                .Select(g => (g, r: ScreenRect(g.rectTransform)))
                .Where(x => x.r.width * x.r.height < screen.width * screen.height * .4f && x.r.width > 4 && x.r.height > 4).ToList();

            int off = 0, overlapping = 0, blocked = 0;
            foreach (var t in tiles)
            {
                var rt = (RectTransform)t.transform; var r = ScreenRect(rt);
                if (!screen.Contains(r.min) || !screen.Contains(r.max) || !safe.Contains(r.min + Vector2.one) || !safe.Contains(r.max - Vector2.one)) { off++; Info($"off screen / outside safe area: {t.name} {r}"); }
                float area = r.width * r.height;
                foreach (var (g, gr) in old)
                {
                    float o = Overlap(r, gr);
                    if (o > area * .10f) { overlapping++; Info($"overlap {o / area:P0}: {t.name} x {Wp15FtuePlaytest.NodePath(g.transform)} (canvas {g.canvas.rootCanvas.name} order {g.canvas.rootCanvas.sortingOrder})"); }
                }
                var b = Wp15FtuePlaytest.Blocked(rt);
                if (b != null) { blocked++; Info($"tap on {t.name} hits {b}"); }
            }
            Check(off == 0, $"{label}: all {tiles.Count} tiles on screen and inside the safe area ({off} not)");
            Check(overlapping == 0, $"{label}: no tile overlaps a kept old HUD element by more than 10 % ({overlapping} overlaps)");
            Check(blocked == 0, $"{label}: a tap on every tile reaches the tile ({blocked} blocked)");
        }

        // ---------------- result card ----------------

        static IEnumerator ResultChecks(string label)
        {
            bool continued = false;
            Wp15Result.Show(new Wp15ResultSpec
            {
                victory = true, mode = Police ? Wp15HudMode.Police : Wp15HudMode.Hooligan, title = "QA result", subtitle = "sort order check",
                stats = new[] { ("Arrests", "4") },
                choices = new[] { new Wp15ResultChoice("Continue", Police ? Wp15Accent.Police : Wp15Accent.Firm, () => continued = true, "qa.result.continue") },
            });
            yield return .7f;
            var popup = GameObject.Find("ResultPopup");
            var popupCanvas = popup ? popup.GetComponentInParent<Canvas>().rootCanvas : null;
            var hudOrders = UnityEngine.Object.FindObjectsByType<Canvas>(FindObjectsInactive.Exclude)
                .Where(c => c.isRootCanvas && c != popupCanvas && c.renderMode == RenderMode.ScreenSpaceOverlay && !c.name.StartsWith("WP15 FTUE") && !c.name.StartsWith("WP15 Burst") && c.name != "Wp15Confetti" && c.GetComponentsInChildren<UnityEngine.UI.Graphic>().Any(g => g.enabled && g.color.a > .01f && g.canvasRenderer.GetInheritedAlpha() > .01f))   // only canvases that draw something (an idle fade canvas does not cover the card)
                .Select(c => (c.name, c.sortingOrder)).ToList();
            int top = hudOrders.Count > 0 ? hudOrders.Max(c => c.sortingOrder) : 0;
            Check(popupCanvas && popupCanvas.sortingOrder > top, $"{label}: result card canvas order {(popupCanvas ? popupCanvas.sortingOrder : -1)} above every HUD canvas (top: {string.Join(", ", hudOrders.OrderByDescending(c => c.sortingOrder).Take(3).Select(c => c.name + " " + c.sortingOrder))})");
            var btn = TutorialAnchor.Find("qa.result.continue");
            Check(btn && popup && btn.transform.IsChildOf(popup.transform), $"{label}: result button carries its tutorial id");
            if (btn)
            {
                var b = Wp15FtuePlaytest.Blocked((RectTransform)btn.transform);
                Check(b == null, $"{label}: tap on the result button reaches it{(b != null ? " (hits " + b + ")" : "")}");
                Info(Wp15FtuePlaytest.Click((RectTransform)btn.transform));
            }
            yield return .5f;
            Check(continued && !Wp15Popups.IsOpen, $"{label}: result choice ran its action and closed the card");
            if (Wp15Popups.IsOpen) Wp15Popups.Close();

            // ResultModal (Matchday / Away scorecards) through WP15
            bool picked = false;
            ResultModal.Present("QA SCORECARD\nBody line one\nBody line two", new ResultModal.Choice("CONTINUE", UiKitTheme.ButtonRole.Primary, () => picked = true, "qa.scorecard.continue"));
            yield return .7f;
            var sbtn = TutorialAnchor.Find("qa.scorecard.continue");
            var wpPopup = GameObject.Find("ResultPopup");
            Check(Wp15Popups.IsOpen && wpPopup && sbtn && sbtn.transform.IsChildOf(wpPopup.transform), $"{label}: ResultModal drawn by WP15 with its tutorial id on the WP15 button");
            if (sbtn) Info(Wp15FtuePlaytest.Click((RectTransform)sbtn.transform));
            yield return .5f;
            Check(picked && !ResultModal.IsOpen && !Wp15Popups.IsOpen, $"{label}: scorecard tap ran the choice and closed both cards");
            if (Wp15Popups.IsOpen) Wp15Popups.Close();
            yield return .3f;
        }
    }
}
#endif
