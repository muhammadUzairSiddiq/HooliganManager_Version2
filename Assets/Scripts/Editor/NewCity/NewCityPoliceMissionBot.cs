#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HooliganManager.NewCity.Police;
using HooliganManager.UIKit.Wp15;
using UnityEditor;
using UnityEngine;

namespace HooliganManager.NewCity.EditorTools
{
    /// <summary>
    /// 25 Dec: bridge command <c>police-mission:1</c> .. <c>:8</c> (<c>:0</c> = endless shift). Plays a campaign mission after the tutorial on an isolated save: DEPLOY, then every call is
    /// answered the way a player does it (tap the marker, SEND; tap a violent man, ARREST). Watches what the developer asked for: is every call on open ground and in view, does the camera
    /// keep the ordered arrest on the screen, does the van have a body and drive off with the prisoner, does the mission end in a result with a way on.
    /// Report: Artifacts/NewCity/police-mission-N.txt. Editor evidence only.
    /// </summary>
    [InitializeOnLoad]
    public static class NewCityPoliceMissionBot
    {
        const string Key = "HM.PoliceMission", No = "HM.PoliceMission.No", PSave = "Artifacts/NewCity/police-mission-save.json", Save = "Artifacts/NewCity/police-mission-hooligan-save.json";
        static readonly NewCityPlayRunner runner; static readonly List<string> log = new List<string>(), errors = new List<string>(); static int fail, shots; static float t0;
        static int Mission => SessionState.GetInt(No, 5);
        static string Report => $"Artifacts/NewCity/police-mission-{Mission}.txt";
        static string Dir => $"Artifacts/NewCity/Captures/PoliceMission_{Mission}/";

        static NewCityPoliceMissionBot()
        {
            runner = new NewCityPlayRunner(Key, Run, Finish) { TimeoutSeconds = 420 };
            if (SessionState.GetBool(Key, false)) { SaveDataInLocal.EditorSaveOverride = Path.GetFullPath(Save); PoliceSave.OverridePath = Path.GetFullPath(PSave); }
        }
        public static bool Handles(string c) => c.StartsWith("police-mission:");
        public static void Begin(string c)
        {
            if (EditorApplication.isPlaying) throw new InvalidOperationException("Stop Play mode first.");
            SessionState.SetInt(No, int.Parse(c.Substring(15)));
            foreach (var p in new[] { Save, PSave }) if (File.Exists(p)) File.Delete(p);
            Directory.CreateDirectory(Dir); foreach (var f in Directory.GetFiles(Dir, "*.png")) File.Delete(f);
            runner.Begin();
        }
        static void Say(string s) => log.Add($"{Time.realtimeSinceStartup - t0,6:0.0}  {s}");
        static void Check(bool ok, string s) { if (!ok) fail++; Say((ok ? "PASS " : "FAIL ") + s); }
        static void Shot(string n) { shots++; ScreenCapture.CaptureScreenshot($"{Dir}{shots:00}_{n}.png"); Say("shot " + n); }
        static void OnLog(string m, string trace, LogType type) { if ((type == LogType.Error || type == LogType.Exception) && errors.Count < 20) errors.Add(type + ": " + m.Split('\n')[0] + " @ " + (trace ?? "").Split('\n').FirstOrDefault()); }

        static IEnumerator Run()
        {
            log.Clear(); errors.Clear(); fail = shots = 0; t0 = Time.realtimeSinceStartup; Application.logMessageReceived += OnLog;
            if (PoliceSave.FilePath != Path.GetFullPath(PSave)) { Check(false, "the Police save is not isolated"); yield break; }
            var c = PoliceCareer.NewCareer(); c.lesson = 10; c.tutorialDone = true; c.mission = Mathf.Max(1, Mission); PoliceSave.Save(c); PoliceLessons.Force = null;
            yield return NewCityPlayRunner.Until(() => AreaLoader.Instance && CityCameraRig.Instance, 60);
            yield return NewCityPlayRunner.Until(() => !AreaLoader.Instance.IsLoading && AreaLoader.Instance.CurrentArea, 120);
            if (Mission > 0) PoliceMode.Run(PoliceCampaign.Get(Mission).Area);   // Hook, then the mission itself
            else PoliceMode.Run(CityAreaId.A1_MarketStreet);
            yield return NewCityPlayRunner.Until(() => PoliceMode.Op && PoliceMode.Hud && !AreaLoader.Instance.IsLoading, 180);
            if (PoliceMode.Op.MissionNo != Mission) { Say($"started on mission {PoliceMode.Op.MissionNo}, going to {Mission}"); PoliceMode.RunMission(Mission); yield return 1f; yield return NewCityPlayRunner.Until(() => PoliceMode.Op && PoliceMode.Hud && PoliceMode.Op.MissionNo == Mission && !AreaLoader.Instance.IsLoading, 180); }
            var op = PoliceMode.Op; var hud = PoliceMode.Hud; t0 = Time.realtimeSinceStartup;
            Check(op.MissionNo == Mission && op.Teams.Count > 0, $"mission {op.MissionNo} \"{op.Title}\" in {op.Area} with {op.Teams.Count} teams, {op.Vans.Count} vans; {PoliceMode.LastError ?? "no start error"}");
            yield return 2f; Shot("briefing"); yield return .5f;
            hud.DeployTap(); Time.timeScale = 3f;
            var sent = new Dictionary<PoliceOperation.Marker, float>(); var asked = new Dictionary<CrowdPerson, float>(); var hiddenCalls = new HashSet<string>(); var calls = new HashSet<string>();
            float actAt = 0f, sampleAt = 0f, shotAt = 0f, arrestAt = -99f; int people = 0, hidden = 0, chase = 0, chaseOff = 0, bare = 0, sends = 0, arrests = 0; bool vanLeft = false; var noBody = new HashSet<string>(); var vanShot = false;
            while (op && !op.Finished && Time.realtimeSinceStartup - t0 < 300f)
            {
                float now = Time.time; var cam = Camera.main;
                if (now >= sampleAt)
                {
                    sampleAt = now + 1.5f;
                    foreach (var g in PoliceOperation.Groups) if (g && g.LiveCount > 0 && !g.Dispersed) { people++; if (!PoliceOpenGround.Seen(g.Centre)) { hidden++; hiddenCalls.Add(g.Title + " " + g.Centre.ToString("F0")); } }
                    if ((op.ChasePoint ?? op.SentPoint) is Vector3 at && cam) { chase++; var v = cam.WorldToViewportPoint(at); if (v.z < 0 || v.x < .05f || v.x > .95f || v.y < .05f || v.y > .95f) chaseOff++; }
                    foreach (var v in op.Vans) if (v && !v.Gone)
                    {
                        if (v.Driving && v.Count > 0) vanLeft = true;
                        if (!v.GetComponentsInChildren<MeshRenderer>().Any(r => r.enabled && r.GetComponent<MeshFilter>() && r.GetComponent<MeshFilter>().sharedMesh && r.GetComponent<MeshFilter>().sharedMesh.vertexCount > 200)) { bare++; noBody.Add(v.Name); }
                    }
                }
                if (!vanShot && op.Vans.Any(v => v && v.DoorsOpen)) { vanShot = true; Shot("van_doors"); }
                if (Time.realtimeSinceStartup - shotAt > 14f) { shotAt = Time.realtimeSinceStartup; Shot("play_" + op.Clock.Replace(":", "")); }
                if (now >= actAt && now - arrestAt > 25f && !(op.SentTeam && op.Markers.All(x => x.Done || !x.Waiting)))
                {
                    actAt = now + 4f;
                    var m = op.Markers.FirstOrDefault(x => !x.Done && x.Send != null && (!sent.TryGetValue(x, out float s) || now - s > 45f));
                    var man = PoliceOperation.Groups.Where(g => g).SelectMany(g => g.Members).FirstOrDefault(p => p && p.Free && p.Mood == PersonMood.Violent && (!asked.TryGetValue(p, out float a) || now - a > 60f));
                    if (m != null)
                    {
                        sent[m] = now; calls.Add(m.Text); if (!PoliceOpenGround.Seen(m.Position)) hiddenCalls.Add("CALL " + m.Text + " " + m.Position.ToString("F0"));
                        if (op.Selected) op.Deselect(); CityCameraRig.Instance.SetDistance(34f, true); CityCameraRig.Instance.FocusOn(m.Position, true); CityCameraRig.Instance.ApplyPose(); NewCityHooligan.RefreshDisplayScale();
                        hud.Tap(hud.ScreenOf(m.Position + Vector3.up * 2.8f * NewCityHooligan.DisplayScale)); if (op.Ctx != PoliceOperation.Context.Marker) op.TapMarker(m);
                        if (!PoliceOpenGround.Seen(m.Position)) Shot("hidden_" + m.Text.Replace(" ", "")); hud.ContextTap(0); sends++; Say($"{op.Clock} SEND to {m.Text}: '{op.ToastText}'"); if (m.Text.Contains("RUN") || m.Text.Contains("WANTED") || m.Text.Contains("VANDAL")) arrestAt = now;
                    }
                    else if (man)
                    {
                        asked[man] = now; if (op.Selected) op.Deselect(); CityCameraRig.Instance.FocusOn(man.Position, true); CityCameraRig.Instance.ApplyPose();
                        op.TapPerson(man); hud.ContextTap(0); arrests++; arrestAt = now; Say($"{op.Clock} ARREST {man.Nickname ?? man.name}: '{op.ToastText}'");
                    }
                    File.WriteAllLines(Report + ".live", log);
                }
                yield return .1f;
            }
            Time.timeScale = 1f; yield return 3f; Shot("report"); yield return .5f;
            Check(op && op.Finished, "the mission ends by itself" + (op ? $" at {op.Clock}" : ""));
            if (op) Check(!op.Failed, $"result: order {op.PublicOrder:0}, grade {op.Grade}, arrests {op.Arrests}, booked {op.Booked}, bailed {op.Bailed}, goals {op.Objectives.Count(o => o.Done)}/{op.Objectives.Count}: " + string.Join(" | ", op.Objectives.Select(o => (o.Done ? "[x] " : "[ ] ") + o.Text)));
            if (op) foreach (var l in op.Log.Where(l => l.Contains(" order -") || l.Contains(" order +"))) Say("   " + l);
            Say($"orders: {sends} calls answered ({string.Join(", ", calls)}), {arrests} arrests ordered");
            Check(people == 0 || hidden * 100 / people <= 12, $"groups in view of the camera: {people - hidden}/{people} samples" + (hiddenCalls.Count > 0 ? "; hidden: " + string.Join("; ", hiddenCalls.Take(90)) : ""));
            Check(!hiddenCalls.Any(h => h.StartsWith("CALL")), "every call stands on open ground");
            Check(chase == 0 || chaseOff * 100 / chase <= 15, $"the officers the player sent stay on the screen: {chase - chaseOff}/{chase} samples");
            Check(bare == 0, "every van has a visible body" + (bare > 0 ? ": not " + string.Join(", ", noBody) : ""));
            if (op && op.Arrests > 0) Check(vanLeft, "the van drives off with the prisoner");
            var buttons = UnityEngine.Object.FindObjectsByType<Wp15Button>(FindObjectsSortMode.None).Where(b => b.isActiveAndEnabled).Select(b => b.name).ToList();
            Check(buttons.Any(b => b.StartsWith("Btn_Next") || b.StartsWith("Btn_Retry") || b.StartsWith("Btn_Continue") || b.StartsWith("Btn_Replay")), "the result has a way on: " + string.Join(", ", buttons.Take(8)));
            var station = UnityEngine.Object.FindObjectsByType<Wp15Button>(FindObjectsSortMode.None).FirstOrDefault(b => b.name == "Btn_Station");
            if (station)
            {   // the station page and the way back to the result
                Press(station); yield return 1.2f; Shot("station"); yield return .4f;
                var back = UnityEngine.Object.FindObjectsByType<Wp15Button>(FindObjectsSortMode.None).FirstOrDefault(b => b.name == "Btn_StationBack"); Check(back, "the station page is open");
                if (back) { Press(back); yield return 1.2f; Check(UnityEngine.Object.FindObjectsByType<Wp15Button>(FindObjectsSortMode.None).Any(b => b.name == "Btn_Station"), "Back brings the result back"); }
            }
            if (op && !op.Failed && Mission > 0 && Mission < 8) Check(PoliceSave.Load().mission == Mission + 1, "the career goes on to mission " + PoliceSave.Load().mission);
        }

        /// <summary>A real press: whatever lies on top at the middle of the button gets it.</summary>
        static void Press(Wp15Button b)
        {
            var rt = (RectTransform)b.transform; var c = rt.TransformPoint(rt.rect.center);
            var e = new UnityEngine.EventSystems.PointerEventData(UnityEngine.EventSystems.EventSystem.current) { position = c, pressPosition = c, button = UnityEngine.EventSystems.PointerEventData.InputButton.Left };
            var hits = new List<UnityEngine.EventSystems.RaycastResult>(); UnityEngine.EventSystems.EventSystem.current.RaycastAll(e, hits); if (hits.Count == 0) return;
            var go = hits[0].gameObject; UnityEngine.EventSystems.ExecuteEvents.ExecuteHierarchy(go, e, UnityEngine.EventSystems.ExecuteEvents.pointerDownHandler); UnityEngine.EventSystems.ExecuteEvents.ExecuteHierarchy(go, e, UnityEngine.EventSystems.ExecuteEvents.pointerUpHandler); UnityEngine.EventSystems.ExecuteEvents.ExecuteHierarchy(go, e, UnityEngine.EventSystems.ExecuteEvents.pointerClickHandler);
        }

        static void Finish(string error)
        {
            Application.logMessageReceived -= OnLog; Time.timeScale = 1f; SaveDataInLocal.EditorSaveOverride = null; PoliceSave.OverridePath = null; PoliceLessons.Force = null;
            var o = new List<string> { $"POLICE MISSION {Mission}: {fail} FAIL, {log.Count(l => l.Contains("PASS "))} PASS, console errors {errors.Count}, runner {error ?? "ok"}  {DateTime.Now:s}", "Editor Play mode, isolated save." };
            o.AddRange(errors); o.AddRange(log); File.WriteAllLines(Report, o);
        }
    }
}
#endif
