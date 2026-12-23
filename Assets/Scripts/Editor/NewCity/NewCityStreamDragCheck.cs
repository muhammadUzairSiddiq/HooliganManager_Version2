#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HooliganManager.NewCity;
using HooliganManager.NewCity.Police;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;

namespace HooliganManager.NewCity.EditorTools
{
    /// <summary>
    /// 23 Dec seamless-city drag check in Police mode (bridge "wp10-stream", report Artifacts/NewCity/Police/wp10-stream.txt).
    /// Isolated police save; the camera rig is dragged A1 > A2 > A1 > A3 > A1 > A4 > A1 in small steps; each leg: the streamer
    /// must have that area as focus, NavMesh must exist under the camera, the slowest editor frame is logged. Editor evidence only.
    /// </summary>
    [InitializeOnLoad]
    public static class NewCityStreamDragCheck
    {
        const string Report = "Artifacts/NewCity/Police/wp10-stream.txt", SavePath = "Artifacts/NewCity/Police/wp10-save.json";
        static readonly NewCityPlayRunner runner;
        static readonly List<string> rows = new List<string>(); static readonly List<string> errors = new List<string>();
        static int pass, fail;

        static NewCityStreamDragCheck()
        {
            runner = new NewCityPlayRunner("HM.NewCityStreamDrag", Run, error =>
            {
                Application.logMessageReceived -= Log; Time.timeScale = 1f;
                if (error != null) { rows.Add("ERROR " + error); fail++; }
                rows.Insert(0, $"WP10 STREAM DRAG (Police mode) {DateTime.Now:yyyy-MM-dd HH:mm:ss}  RESULT {pass} PASS / {fail} FAIL, console errors {errors.Count}  (editor Play mode; no device claim)");
                rows.AddRange(errors.Select(e => "  console: " + e));
                File.WriteAllLines(Report, rows); PoliceSave.OverridePath = null;
            }) { TimeoutSeconds = 600 };
        }

        public static void Begin() { Directory.CreateDirectory("Artifacts/NewCity/Police"); File.WriteAllText(Report, "RUNNING " + DateTime.Now.ToString("s")); runner.Begin(); }
        static void Log(string m, string t, LogType type) { if ((type == LogType.Error || type == LogType.Exception) && errors.Count < 30) errors.Add(type + ": " + m.Split('\n')[0]); }
        static void Check(bool ok, string s) { if (ok) pass++; else fail++; rows.Add((ok ? "PASS " : "FAIL ") + s); Flush(); }
        static void Flush() { try { File.WriteAllLines(Report, new[] { "RUNNING (partial)" }.Concat(rows)); } catch { } }

        static IEnumerator Run()
        {
            rows.Clear(); errors.Clear(); pass = fail = 0; Application.logMessageReceived += Log;
            PoliceSave.OverridePath = Path.GetFullPath(SavePath); if (File.Exists(SavePath)) File.Delete(SavePath); PoliceSave.Save(PoliceCareer.NewCareer()); rows.Add("INFO save ready"); Flush();
            yield return NewCityPlayRunner.Until(() => AreaLoader.Instance && CityCameraRig.Instance, 60);
            yield return NewCityPlayRunner.Until(() => !AreaLoader.Instance.IsLoading && AreaLoader.Instance.CurrentArea, 120);
            rows.Add("INFO loader ready, starting Police A1"); Flush(); PoliceMode.Run(CityAreaId.A1_MarketStreet);
            yield return NewCityPlayRunner.Until(() => PoliceMode.Op && PoliceMode.Hud && PoliceMode.Op.Teams.Count > 0, 90);
            rows.Add("INFO police operation up"); Flush(); yield return 3f;
            var st = CityAreaStreamer.Instance; var rig = CityCameraRig.Instance;
            Check(st && rig, "S1 streamer and camera rig exist in Police mode");
            if (!st || !rig) yield break;
            rows.Add($"INFO start: focus area {st.FocusArea}, loaded {st.LoadedCount}, loads {st.Loads}, unloads {st.Unloads}");
            var stops = new[] { CityAreaId.A2_StadiumQuarter, CityAreaId.A1_MarketStreet, CityAreaId.A3_CivicSquare, CityAreaId.A1_MarketStreet, CityAreaId.A4_RailwayStationYard, CityAreaId.A1_MarketStreet };
            foreach (var id in stops)
            {
                var g = CityWorldLayout.Ground(id); var target = new Vector3(g.center.x, 0, g.center.y);
                var from = rig.Focus; float worst = 0; double last = EditorApplication.timeSinceStartup; int loads0 = st.Loads;
                for (int i = 1; i <= 90; i++)
                {
                    rig.FocusOn(Vector3.Lerp(from, target, i / 90f), true);
                    yield return null;
                    double now = EditorApplication.timeSinceStartup; worst = Mathf.Max(worst, (float)(now - last)); last = now;
                }
                yield return NewCityPlayRunner.Until(() => st.FocusArea == id && !st.Busy, 25);
                yield return 1f;
                bool nav = NavMesh.SamplePosition(target, out _, 40f, NavMesh.AllAreas);
                Check(st.FocusArea == id && !st.Busy, $"S2 drag to {id}: focus area {st.FocusArea}, loaded {st.LoadedCount}, busy {st.Busy}");
                Check(nav, $"S3 {id}: walkable NavMesh under the camera (no hole)");
                Check(worst < .25f, $"S4 {id}: slowest editor frame {worst * 1000f:0} ms (hitch over 120 ms: {(worst > .12f ? "yes" : "no")}), new loads {st.Loads - loads0}, last activate {st.LastActivateMs:0.0} ms");
            }
            rows.Add($"INFO end: focus area {st.FocusArea}, loaded {st.LoadedCount}, loads {st.Loads}, unloads {st.Unloads}");
        }
    }
}
#endif
