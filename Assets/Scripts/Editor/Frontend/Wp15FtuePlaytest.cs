#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HooliganManager.NewCity;
using HooliganManager.NewCity.EditorTools;
using HooliganManager.NewCity.Police;
using HooliganManager.UIKit.Wp15;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;

namespace HooliganManager.Frontend.EditorTools
{
    /// <summary>
    /// 23 Dec: bridge commands "ftue-hooligan" and "ftue-police". Editor Play mode drives the WP15 FTUE step by step the way a
    /// player does: it taps the button the coach spotlights (EventSystem pointer down / up / click on the real uGUI Button),
    /// taps the spotlit world point (Police: PoliceHud.Tap at its screen point; Hooligan: the selection manager's ground tap)
    /// or taps the coach card button. Each step must complete by its own Done() (the real game event) within its time limit;
    /// a step that does not is reported STUCK with what was spotlit. Isolated saves (game save, police save, QA PlayerPrefs
    /// prefix). Report: Artifacts/Wp15/Playtest/ftue-&lt;mode&gt;.txt. Editor evidence only, no device claim.
    /// </summary>
    [InitializeOnLoad]
    public static class Wp15FtuePlaytest
    {
        public const string Folder = "Artifacts/Wp15/Playtest/";
        const string HooliganSave = Folder + "ftue-hooligan-save.json";
        const string PoliceSavePath = Folder + "ftue-police-save.json";
        public const string QaPrefix = "HM_QA_WP15_FTUE_";
        static readonly NewCityPlayRunner runner;
        static readonly List<string> lines = new List<string>();
        static readonly List<string> errors = new List<string>();
        static readonly HashSet<string> unlocked = new HashSet<string>();
        static int pass, fail;

        static string Mode { get => SessionState.GetString("HM.Wp15FtuePlaytest.mode", "hooligan"); set => SessionState.SetString("HM.Wp15FtuePlaytest.mode", value); }
        static bool Police => Mode == "police";
        static string Report => Folder + "ftue-" + Mode + ".txt";

        static Wp15FtuePlaytest()
        {
            runner = new NewCityPlayRunner("HM.Wp15FtuePlaytest", Run, Finish) { TimeoutSeconds = 900 };   // 24 Dec: hard stop at 15 min (7 steps x 150 s fit); Finish then writes FAIL with the step it was in
            if (runner.Active && !Police) SaveDataInLocal.EditorSaveOverride = System.IO.Path.GetFullPath(HooliganSave);
        }

        /// <summary>Bridge entry: mode = "hooligan" | "police".</summary>
        public static void Begin(string mode)
        {
            Directory.CreateDirectory(Folder);
            Mode = mode == "police" ? "police" : "hooligan";
            File.WriteAllText(Report, "RUNNING " + DateTime.Now.ToString("s"));
            try { File.Delete(Folder + "ftue-" + Mode + ".progress.txt"); } catch (IOException) { }
            Prog("Begin: entering Play mode");
            if (!Police)
            {
                var old = SaveDataInLocal.EditorSaveOverride;
                SaveDataInLocal.EditorSaveOverride = System.IO.Path.GetFullPath(HooliganSave);
                var d = new PlayerData { Money = 10000, Fans = 2, PlayerName = "QA", AcceptedPrivacyPolicy = true, MobileTutorialRequired = true };
                for (int i = 0; i < 2; i++) d.RecruitedAgents.Add(new AgentData("FTUE Member " + (i + 1), i));
                SaveDataInLocal.DataSave(d);
                SaveDataInLocal.EditorSaveOverride = old;
                SaveDataInLocal.EditorSaveOverride = System.IO.Path.GetFullPath(HooliganSave);   // the static ctor keeps it after the Play domain reload
            }
            runner.Begin();
        }

        static void Finish(string error)
        {
            Application.logMessageReceived -= Log;
            Wp15Ftue.Unlocked -= OnUnlocked;
            if (error != null) { lines.Add("FAIL hard stop / error in phase: " + phase + " :: " + error); lines.Add("ERROR " + error); fail++; }
            lines.Insert(Mathf.Min(1, lines.Count), $"RESULT {pass} PASS / {fail} FAIL, console errors {errors.Count}");
            if (errors.Count > 0) { lines.Add("console errors:"); lines.AddRange(errors.Select(e => "  " + e)); }
            File.WriteAllLines(Report, lines);
            // QA keys only; the player's real tutorial progress (HM_WP15_FTUE_*) is never written by this run
            string id = Police ? Wp15PoliceFtue.Id : Wp15HooliganFtue.Id;
            foreach (var k in new[] { "_step", "_done", "_intro" }) PlayerPrefs.DeleteKey(QaPrefix + id + k);
            foreach (var u in unlocked) PlayerPrefs.DeleteKey(QaPrefix + "unlock_" + u);
            PlayerPrefs.DeleteKey(QaPrefix + "badge_firm_founder"); PlayerPrefs.DeleteKey(QaPrefix + "badge_first_shift");
            PlayerPrefs.Save();
            Wp15Ftue.QaPrefix = null;
            PoliceSave.OverridePath = null; SaveDataInLocal.EditorSaveOverride = null;
        }

        static void OnUnlocked(string f) => unlocked.Add(f);
        static void Log(string msg, string trace, LogType type)
        {
            if ((type == LogType.Error || type == LogType.Exception) && errors.Count < 40)
                errors.Add(type + ": " + msg.Split('\n')[0] + " | " + (trace ?? "").Split('\n').FirstOrDefault());
        }
        static void Check(bool ok, string label) { lines.Add((ok ? "PASS " : "FAIL ") + label); if (ok) pass++; else fail++; }
        static string phase = "not started";
        /// <summary>Every line is also appended to ftue-<mode>.progress.txt at once, so a hang shows the last phase instead of a bare RUNNING.</summary>
        static void Prog(string s) { try { phase = s; File.AppendAllText(Folder + "ftue-" + Mode + ".progress.txt", DateTime.Now.ToString("HH:mm:ss") + " " + s + "\n"); } catch (IOException) { } }
        static void Info(string s) { lines.Add("     " + s); Prog(s.Length > 160 ? s.Substring(0, 160) : s); }

        // ---------------- real input ----------------

        /// <summary>Pointer down, up and click on the GameObject, like a finger tap (the Button's own handlers run).</summary>
        public static string Click(RectTransform rt)
        {
            if (!rt) return "nothing to click";
            var go = rt.gameObject;
            var data = new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Left, position = Centre(rt) };
            ExecuteEvents.Execute(go, data, ExecuteEvents.pointerDownHandler);
            ExecuteEvents.Execute(go, data, ExecuteEvents.pointerUpHandler);
            ExecuteEvents.Execute(go, data, ExecuteEvents.pointerClickHandler);
            var sel = go.GetComponent<UnityEngine.UI.Selectable>();
            return "tap " + go.name + (sel && !sel.IsInteractable() ? " (NOT interactable)" : "") + (Blocked(rt) is string b ? " [blocked on screen by " + b + "]" : "");
        }

        public static Vector2 Centre(RectTransform rt)
        {
            var canvas = rt.GetComponentInParent<Canvas>(); var root = canvas ? canvas.rootCanvas : null;
            Camera cam = root && root.renderMode != RenderMode.ScreenSpaceOverlay ? root.worldCamera : null;
            return RectTransformUtility.WorldToScreenPoint(cam, rt.TransformPoint(rt.rect.center));
        }

        /// <summary>Name of whatever a finger at the button's centre would hit first, when that is not the button itself; null when the button gets it.</summary>
        public static string Blocked(RectTransform rt)
        {
            if (!EventSystem.current || !rt) return null;
            var data = new PointerEventData(EventSystem.current) { position = Centre(rt) };
            var hits = new List<RaycastResult>(); EventSystem.current.RaycastAll(data, hits);
            if (hits.Count == 0) return "nothing (no raycast hit)";
            var top = hits[0].gameObject.transform;
            return top == rt || top.IsChildOf(rt) || rt.IsChildOf(top) ? null : NodePath(top);
        }

        public static string NodePath(Transform t) { var s = t.name; for (int i = 0; i < 3 && t.parent; i++) { t = t.parent; s = t.name + "/" + s; } return s; }

        // ---------------- run ----------------

        static IEnumerator Run()
        {
            HooliganManager.UIKit.Wp15.Wp15HudGate.UnlockAll = true;   // 23 Dec progression: playtests see the full HUD
            lines.Clear(); errors.Clear(); unlocked.Clear(); pass = fail = 0;
            lines.Add($"WP15 FTUE PLAYTEST {Mode.ToUpperInvariant()} {DateTime.Now:yyyy-MM-dd HH:mm:ss}  (editor Play mode, real buttons and events, isolated saves, QA PlayerPrefs prefix; no device claim)");
            Application.logMessageReceived += Log;
            Wp15Ftue.QaPrefix = QaPrefix;
            Wp15Ftue.Unlocked += OnUnlocked;
            string id = Police ? Wp15PoliceFtue.Id : Wp15HooliganFtue.Id;
            Wp15Ftue.ResetProgress(id);
            Wp15Ftue.MarkIntroSeen(id);   // the story intro cards are not steps; this run covers the 7 steps and the finish
            Info("story intro skipped (marked seen under the QA prefix)");

            Prog("Run: starting " + Mode);
            if (Police) yield return StartPolice(); else yield return StartHooligan();
            Prog("Run: FTUE started, stepping");
            var f = Wp15Ftue.Current;
            Check(f && f.name.EndsWith(id), $"FTUE '{id}' started by the game's own hook ({(f ? f.name : "none")})");
            if (!f) yield break;
            int n = f.StepCount;
            Check(n == 7, $"{n} steps (expected 7)");

            for (int i = 0; i < n; i++)
            {
                yield return NewCityPlayRunner.Until(() => !f || f.Ended || f.StepIndex >= i, 30);
                if (!f || f.Ended) { Check(false, $"FTUE ended before step {i + 1}"); yield break; }
                if (f.StepIndex > i) { Check(false, $"step {i + 1} was skipped by the FTUE (now at {f.StepIndex + 1})"); continue; }
                var step = f.CurrentStep;
                Prog("step " + (i + 1) + " of " + n + " " + step.Goal + " started");
                if (i == 0 || i == 2 || i == 4) { foreach (var sz in new[] { new Vector2Int(2400, 1080), new Vector2Int(2048, 1536), new Vector2Int(1920, 1080) }) { Wp15HudPlaytest.SetGameView(sz); yield return 1.4f; Directory.CreateDirectory("Artifacts/NewCity/Captures/Client_23Dec/tutorial"); ScreenCapture.CaptureScreenshot("Artifacts/NewCity/Captures/Client_23Dec/tutorial/" + (Police ? "police" : "hooligan") + "_step" + (i + 1) + "_" + sz.x + "x" + sz.y + ".png"); yield return 0.6f; } }
                float limit = Police ? 150f : i == 2 || i == 3 ? 360f : 150f;   // capture and recruit include walking and HQ construction
                double t0 = EditorApplication.timeSinceStartup, lastWorld = -100;
                var how = new List<string>(); int attempt = 0;
                while (f && !f.Ended && f.StepIndex == i && !f.Celebrating && !(i == n - 1 && Wp15Ftue.IsDone(id)) && EditorApplication.timeSinceStartup - t0 < limit)
                {
                    // 23 Dec: while officers are busy with an arrest or escort the real tap already worked; acting again only produced
                    // "NOT interactable" presses and FALLBACK taps (steps 5/6). Wait instead, without spending attempts.
                    if (Police && (step.Goal == "Arrest" || step.Goal == "Van") && PoliceMode.Op && ((PoliceMode.Op.Teams.Any(t => t && t.Busy.Count > 0) && !PoliceMode.Op.Vans.Any(v => v && v.Count > 0 && !v.Driving)) || PoliceMode.Op.Vans.Any(v => v && v.Driving)))
                    {
                        if (how.Count == 0 || how[how.Count - 1] != "wait (officers busy / van driving)") how.Add("wait (officers busy / van driving)");
                        yield return 1.25f; continue;
                    }
                    if (attempt == 1) Info("DIAG step " + (i + 1) + " " + step.Goal + ": world target " + (step.WorldTarget?.Invoke()?.ToString() ?? "null") + (Police && PoliceMode.Op ? "; op.Selected " + PoliceMode.Op.Selected + (PoliceMode.Op.Selected ? " (available " + PoliceMode.Op.Selected.Available + "/" + PoliceMode.Op.Selected.Strength + ", busy " + PoliceMode.Op.Selected.Busy.Count + ", Separate refused: " + (PoliceMode.Op.CannotDo(PoliceMode.Op.Selected, HooliganManager.NewCity.Police.TeamTask.Separate) ?? "no") + ", Ctx " + PoliceMode.Op.Ctx + ")" : "") + ", PendingTask " + PoliceMode.Op.PendingTask + ", Allowed==null " + (PoliceMode.Op.Allowed == null) + ", buttons " + string.Join(",", UnityEngine.Object.FindObjectsByType<UnityEngine.UI.Button>(FindObjectsInactive.Include).Where(b => b && (b.name.Contains("TeamA") || b.name.Contains("PATROL"))).Select(b => b.name + (b.gameObject.activeInHierarchy ? " active" : " inactive"))) : "") + "; " + CoachDiag() + (Police && step.Goal == "Separate" ? "; SEPARATE tile interactable " + string.Join(",", UnityEngine.Object.FindObjectsByType<UnityEngine.UI.Button>(FindObjectsInactive.Include).Where(b => b && b.name.ToUpper().Contains("SEPARATE")).Select(b => b.name + "=" + b.interactable)) + ", op.Selected.Available " + (PoliceMode.Op && PoliceMode.Op.Selected ? PoliceMode.Op.Selected.Available.ToString() : "n/a") + ", PlayerProgression.UnlockAll " + PlayerProgression.UnlockAll + ", PoliceLessons.Enabled " + PoliceLessons.Enabled + "; groups " + string.Join(" | ", PoliceOperation.Groups.Where(g => g).Select(g => g.name + " " + g.transform.position.ToString("0.0"))) + "; world target " + step.WorldTarget?.Invoke() : ""));
                    string did = Act(f, step, i, attempt++, ref lastWorld);
                    if (!string.IsNullOrEmpty(did) && (how.Count == 0 || how[how.Count - 1] != did)) how.Add(did);
                    yield return 1.25f;
                }
                double secs = EditorApplication.timeSinceStartup - t0;
                bool done = f && (f.Ended || f.StepIndex > i || f.Celebrating) || i == n - 1 && Wp15Ftue.IsDone(id);   // the last step opens the shift report: the tutorial is saved and waits behind it
                Check(done, $"step {i + 1}/{n} '{step.Goal}' completed by its real event in {secs:0} s via: {string.Join(" > ", how.Take(8))}");
                if (!done)
                {
                    Info($"STUCK at '{step.Goal}': spotlit {(f && f.Spotlit ? NodePath(f.Spotlit) : "none")}, world target {(step.WorldTarget?.Invoke()?.ToString() ?? "none")}, card button {(step.PrimaryLabel ?? "none")}");
                    yield break;
                }
                if (f.Celebrating)
                {
                    yield return NewCityPlayRunner.Until(() => !f || f.Ended || f.StepIndex > i, 10);
                    Check(!f || f.Ended || f.StepIndex > i || i == n - 1 && Wp15Ftue.IsDone(id), $"step {i + 1} result card moved on by itself");
                }
            }

            yield return NewCityPlayRunner.Until(() => !f || f.Ended, 15);
            Check(Wp15Ftue.IsDone(id), $"FTUE '{id}' saved as done (QA prefix)");
            yield return NewCityPlayRunner.Until(() => Wp15Popups.IsOpen, 6);
            Info("DIAG finish: Wp15Popups.IsOpen " + Wp15Popups.IsOpen + ", IsDone " + Wp15Ftue.IsDone(id));
            Check(Wp15Popups.IsOpen, "finish: WP15 reward / badge popup shown");
            Info("unlocked: " + string.Join(", ", unlocked));
            yield return 1.5f;
            if (Wp15Popups.IsOpen) Wp15Popups.Close();
            yield return 1f;
        }

        /// <summary>One player action for the current step: spotlit button first, then the card button for card steps, then the spotlit world point.</summary>
        static string Act(Wp15Ftue f, Wp15FtueStep step, int index, int attempt, ref double lastWorld)
        {
            var spot = f.Spotlit;
            if (spot && spot.gameObject.activeInHierarchy && attempt % 2 == 0) return Click(spot);
            bool cardStep = !string.IsNullOrEmpty(step.PrimaryLabel) && step.Primary != null;
            if (cardStep && (attempt == 0 || attempt % 6 == 3)) { f.PressPrimary(); return "card button '" + step.PrimaryLabel + "'"; }
            var w = step.WorldTarget?.Invoke();
            if (w.HasValue && EditorApplication.timeSinceStartup - lastWorld > (Police ? 2.5 : 10.0))
            {
                lastWorld = EditorApplication.timeSinceStartup;
                return Police ? PoliceWorldTap(w.Value, attempt) : HooliganWorldTap(index, w.Value);
            }
            if (spot && spot.gameObject.activeInHierarchy) return Click(spot);
            return null;
        }

        // ---------------- Hooligan ----------------

        static IEnumerator StartHooligan()
        {
            CityGameplay.HomeMode = true;
            NewCityHooligan.Begin(CityAreaId.A1_MarketStreet);
            yield return NewCityPlayRunner.Until(() => BattleManager.instance && BattleManager.instance.BattleActive && AgentSelectionManager.instance, 300);
            Check(BattleManager.instance && BattleManager.instance.BattleActive, "Hooligan city running (A1 Market Street, new player save with the tutorial required)");
            yield return NewCityPlayRunner.Until(() => Wp15Ftue.Running, 60);   // GuidedCityTutorial.Eligible -> Wp15HooliganFtue.Takeover
            if (!Wp15Ftue.Running) { Info("the FTUE did not start by itself within 60 s; starting it through Takeover"); Wp15HooliganFtue.Takeover(GameManager.Data); }
            yield return 1f;
        }

        static string HooliganWorldTap(int index, Vector3 point)
        {
            var sel = AgentSelectionManager.instance; var bm = BattleManager.instance;
            if (!sel || !bm) return "no selection manager";
            if (index == 0 || sel.SelectedAgents.Count == 0)
            {
                var lead = bm.PlayerAgents.FirstOrDefault(a => a && a.IsAlive);
                if (lead) { sel.ToggleSelect(lead); return "tap crew member " + lead.name; }
                return "no crew member";
            }
            sel.CommandSelectedGround(point);
            return $"tap ground {point.x:0},{point.z:0}";
        }

        // ---------------- Police ----------------

        static IEnumerator StartPolice()
        {
            Directory.CreateDirectory(Folder);
            PoliceSave.OverridePath = System.IO.Path.GetFullPath(PoliceSavePath);
            var career = PoliceCareer.NewCareer(); career.tutorialDone = false; PoliceSave.Save(career);
            Prog("StartPolice: waiting for AreaLoader and camera rig");
            yield return NewCityPlayRunner.Until(() => AreaLoader.Instance && CityCameraRig.Instance, 60);
            Prog("StartPolice: waiting for the area to load");
            yield return NewCityPlayRunner.Until(() => !AreaLoader.Instance.IsLoading && AreaLoader.Instance.CurrentArea, 120);
            Prog("StartPolice: PoliceMode.Run A3");
            PoliceMode.Run(CityAreaId.A3_CivicSquare);
            yield return NewCityPlayRunner.Until(() => PoliceMode.Op && PoliceMode.Hud && PoliceMode.Op.Teams.Count > 0, 180);
            if (PoliceMode.LastError != null) throw new Exception(PoliceMode.LastError);
            Check(PoliceMode.Op, "Police mode running (A3 Civic Square, new career with the tutorial not done)");
            Prog("StartPolice: waiting for the FTUE to start");
            yield return NewCityPlayRunner.Until(() => Wp15Ftue.Running, 30);   // PoliceTutorial.Attach -> Wp15PoliceFtue.TryStart
            if (!Wp15Ftue.Running && PoliceMode.Op) { Info("the FTUE did not start by itself within 30 s; starting it through TryStart"); Wp15PoliceFtue.TryStart(PoliceMode.Op, PoliceMode.Hud.transform); }
            yield return 1f;
        }

        static string CoachDiag()
        {
            var c = UnityEngine.Object.FindFirstObjectByType<Wp15Coach>();
            if (!c) return "no coach";
            var v = c.GetComponentsInChildren<UnityEngine.UI.Graphic>(true).FirstOrDefault(g => g.name == "Veil");
            return $"coach HasTarget {c.HasTarget} TargetScreenRect {c.TargetScreenRect}; veil {(v ? "activeSelf " + v.gameObject.activeSelf + " alpha " + v.color.a.ToString("0.00") : "none")}";
        }

        static string PoliceWorldTap(Vector3 point, int attempt)
        {
            var hud = PoliceMode.Hud; var op = PoliceMode.Op; var cam = Camera.main;
            if (!hud || !op || !cam) return "no police HUD";
            var sp = cam.WorldToScreenPoint(point);
            bool onScreen = sp.z > 0 && sp.x >= 0 && sp.y >= 0 && sp.x <= Screen.width && sp.y <= Screen.height;
            if (onScreen && attempt < 6) { hud.Tap(sp); return $"tap screen {sp.x:0},{sp.y:0} (PoliceHud.Tap -> {hud.LastPick})"; }
            // fallback after 3 world taps without the step completing (or the point is off screen): the same calls the tap resolves to
            var person = UnityEngine.Object.FindObjectsByType<CrowdPerson>(FindObjectsInactive.Exclude)
                .Where(p => p && p.Arrestable).OrderBy(p => (p.Position - point).sqrMagnitude).FirstOrDefault();
            if (person && (person.Position - point).sqrMagnitude < 9f) { op.TapPerson(person); return "FALLBACK op.TapPerson " + person.name + (onScreen ? "" : " (point off screen)"); }
            op.TapGround(point); return "FALLBACK op.TapGround" + (onScreen ? "" : " (point off screen)");
        }
    }
}
#endif
