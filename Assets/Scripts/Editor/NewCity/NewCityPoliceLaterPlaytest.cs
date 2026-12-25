#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HooliganManager.NewCity.Police;
using UnityEngine;

namespace HooliganManager.NewCity.EditorTools
{
    /// <summary>
    /// 24 Dec: bridge command <c>lessons-later</c>. Smoke test of the later Police lessons L8 (A7 East Docks), L9 (A8 Old Town), L10 (A5 Seafront) on an isolated
    /// police save (career with the seven basic lessons done, lessons forced on). Each lesson: skipped with a visible SKIP row while its area is not streamed
    /// (CityWorldLayout.LiveLaterAreas), otherwise started and checked for teams, the lesson's groups, one objective, the clock live without a briefing, no console
    /// errors and no failure over 25 s of play. Solving each lesson (gates, escort, kettle) needs the area's baked geometry: done in the bulk round once the area is live.
    /// Report: Artifacts/NewCity/Police/lessons-later.txt (progress next to it).
    /// </summary>
    [UnityEditor.InitializeOnLoad]   // without this the test is not there after the reload into Play mode: Play ran, the test never started
    public static class NewCityPoliceLaterPlaytest
    {
        const string Folder = "Artifacts/NewCity/Police/";
        static readonly NewCityPlayRunner runner;
        static readonly List<string> lines = new List<string>();
        static readonly List<string> errors = new List<string>();
        static int pass, fail, skip;
        static PoliceOperation Op => PoliceMode.Op;

        static NewCityPoliceLaterPlaytest()
        {
            runner = new NewCityPlayRunner("HM.NewCityPoliceLater", Run, error =>
            {
                Application.logMessageReceived -= Log;
                Time.timeScale = 1f; PoliceLessons.Force = null; PoliceSave.OverridePath = null; SaveDataInLocal.EditorSaveOverride = null;
                if (error != null) { lines.Add("FAIL hard stop / error: " + error); fail++; }
                lines.Insert(0, $"RESULT {pass} PASS / {fail} FAIL / {skip} SKIP (area not live), console errors {errors.Count}");
                if (errors.Count > 0) { lines.Add("console errors:"); lines.AddRange(errors.Select(e => "  " + e)); }
                File.WriteAllLines(Folder + "lessons-later.txt", lines);
            }) { TimeoutSeconds = 600 };
        }

        public static void Begin()
        {
            Directory.CreateDirectory(Folder);
            File.WriteAllText(Folder + "lessons-later.txt", "RUNNING " + DateTime.Now.ToString("s"));
            try { File.Delete(Folder + "lessons-later.progress.txt"); } catch { }
            try { runner.Begin(); } catch (Exception e) { File.WriteAllText(Folder + "lessons-later.txt", "ERROR " + e.Message); throw; }
        }

        static void Log(string msg, string trace, LogType type)
        {
            if ((type == LogType.Error || type == LogType.Exception) && errors.Count < 40) errors.Add(type + ": " + msg.Split('\n')[0] + " | " + (trace ?? "").Split('\n').FirstOrDefault());
        }
        static void Prog(string s) { try { File.AppendAllText(Folder + "lessons-later.progress.txt", DateTime.Now.ToString("T") + " " + s + "\n"); } catch { } }
        static void Check(bool ok, string label) { lines.Add((ok ? "PASS " : "FAIL ") + label); if (ok) pass++; else fail++; Prog((ok ? "PASS " : "FAIL ") + label); }

        static IEnumerator Run()
        {
            Application.logMessageReceived += Log; lines.Clear(); errors.Clear(); pass = fail = skip = 0;
            PoliceSave.OverridePath = Path.GetFullPath(Folder + "lessons-later-save.json"); SaveDataInLocal.EditorSaveOverride = Path.GetFullPath(Folder + "lessons-later-hooligan-save.json");
            PoliceLessons.Force = true; HooliganManager.UIKit.Wp15.Wp15PoliceLevels.Off = true; Time.timeScale = 3f;
            yield return NewCityPlayRunner.Until(() => AreaLoader.Instance && CityCameraRig.Instance, 60);
            yield return NewCityPlayRunner.Until(() => !AreaLoader.Instance.IsLoading && AreaLoader.Instance.CurrentArea, 120);
            foreach (var m in PoliceLessons.Later)
            {
                int level = m.Lesson;
                if (!CityWorldLayout.Streamed(m.Area)) { lines.Add($"SKIP L{level} {m.Title}: {m.Area} is not in CityWorldLayout.LiveLaterAreas"); skip++; Prog("skip L" + level); continue; }
                var c = PoliceCareer.NewCareer(); c.lesson = level - 1; PoliceSave.Save(c);
                Check(PoliceLessons.NextLater(PoliceSave.Load())?.Lesson == level, $"L{level}: the career with {level - 1} lessons done is offered {m.Title}");
                Prog("running L" + level);
                PoliceMode.Run(m.Area);
                int no = PoliceLessons.First + level - 1;
                yield return NewCityPlayRunner.Until(() => Op && Op.MissionNo == no && PoliceMode.Hud && Op.Teams.Count > 0 && !AreaLoader.Instance.IsLoading, 180);
                Check(Op && Op.MissionNo == no, $"L{level} lesson {no} started in {m.Area}");
                if (!Op) continue;
                yield return 2f;
                Check(Op.Stage == PoliceOperation.Phase.Live && !PoliceMode.Hud.BriefingShown, $"L{level} no briefing, the clock is live ({Op.Stage})");
                Check(Op.Teams.Count >= 2, $"L{level} at least two teams spawned ({Op.Teams.Count}: {string.Join(", ", Op.Teams.Select(t => t.Letter + " " + t.Unit))})");
                Check(Op.Teams.All(t => t && !float.IsNaN(t.Centre.x)), $"L{level} every team has a position");
                string[] titles = level == 8 ? new[] { "DOCK LADS", "QUAY LADS" } : level == 9 ? new[] { "AWAY FANS", "LOCAL LADS" } : new[] { "ARCADE FIRM", "BEACH FIRM" };
                foreach (var t in titles) Check(PoliceOperation.Groups.Any(g => g && g.Title == t && g.LiveCount > 0), $"L{level} group {t} is on the street");
                Check(Op.Objectives.Count == 1, $"L{level} one objective ({Op.Objectives.Count})");
                yield return 8f;   // 24 s of the game (3x): without any order the two groups do meet later
                Check(Op && !Op.Failed && !Op.Finished, $"L{level} still running after 24 s of the game, not failed");
                if (Op && !Op.Finished) Op.Finish(true);
                yield return 2f;
            }
        }
    }
}

#endif
