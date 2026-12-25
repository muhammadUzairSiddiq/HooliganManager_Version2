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
    /// 23 Dec: bridge command <c>progression-police</c>. A fresh isolated Police save (lessons forced on) plays lessons 1-3 through the real flow:
    /// L1 starts on the street with one team, no briefing, locked orders refused, MOVE to the shopkeeper ends it; the report card's NEXT starts
    /// L2 (INTERVENE ends it); then L3 (ARREST, booked). After each lesson the saved career says how many levels are done.
    /// Report: Artifacts/NewCity/Police/progression-police.txt. Lessons are forced on here (isolated saves leave them off so the A1-A4 scenario tests stay intact).
    /// </summary>
    [UnityEditor.InitializeOnLoad]   // without this the test is not there after the reload into Play mode: Play ran, the test never started
    public static class NewCityPoliceProgressionPlaytest
    {
        const string Folder = "Artifacts/NewCity/Police/";
        const string SavePath = Folder + "progression-save.json";
        static readonly NewCityPlayRunner runner;
        static readonly List<string> lines = new List<string>();
        static readonly List<string> errors = new List<string>();
        static int pass, fail;
        static PoliceOperation Op => PoliceMode.Op;

        static NewCityPoliceProgressionPlaytest()
        {
            runner = new NewCityPlayRunner("HM.NewCityPoliceProgression", Run, error =>
            {
                Application.logMessageReceived -= Log;
                Time.timeScale = 1f; PoliceLessons.Force = null; PoliceSave.OverridePath = null; SaveDataInLocal.EditorSaveOverride = null; UnityEditor.SessionState.SetBool("HM.Prog.UnlockAll", true);
                if (error != null) { lines.Add("ERROR " + error); fail++; }
                lines.Insert(0, $"RESULT {pass} PASS / {fail} FAIL, console errors {errors.Count}");
                if (errors.Count > 0) { lines.Add("console errors:"); lines.AddRange(errors.Select(e => "  " + e)); }
                File.WriteAllLines(Folder + "progression-police.txt", lines);
            }) { TimeoutSeconds = 900 };
        }

        public static void Begin()
        {
            Directory.CreateDirectory(Folder);
            File.WriteAllText(Folder + "progression-police.txt", "RUNNING " + DateTime.Now.ToString("s"));
            try { runner.Begin(); } catch (Exception e) { File.WriteAllText(Folder + "progression-police.txt", "ERROR " + e.Message); throw; }
        }

        static void Log(string msg, string trace, LogType type)
        {
            if ((type == LogType.Error || type == LogType.Exception) && errors.Count < 40) errors.Add(type + ": " + msg.Split('\n')[0] + " | " + (trace ?? "").Split('\n').FirstOrDefault());
        }
        static void Check(bool ok, string label) { lines.Add((ok ? "PASS " : "FAIL ") + label); if (ok) pass++; else fail++; Progress((ok ? "PASS " : "FAIL ") + label); }
        /// <summary>One line per step in a side file, so a hang shows the last step reached (the report itself is written only at the end).</summary>
        static void Progress(string s) { try { File.AppendAllText(Folder + "progression-police.progress.txt", DateTime.Now.ToString("T") + " " + s + "\n"); } catch { } }

        static IEnumerator Level(int level)
        {
            int no = PoliceLessons.First + level - 1;
            Progress("waiting for lesson " + level + " (mission " + no + ")");
            yield return NewCityPlayRunner.Until(() => Op && Op.MissionNo == no && PoliceMode.Hud && Op.Teams.Count > 0 && !AreaLoader.Instance.IsLoading, 120);
            Check(Op && Op.MissionNo == no, $"L{level} lesson {no} started (area {Op?.Area})");
            if (!Op) yield break;
            yield return 2f;
        }

        static IEnumerator Finish(int level, string what)
        {
            Progress("waiting for L" + level + " to finish (" + what + ")");
            yield return NewCityPlayRunner.Until(() => Op.Finished, 150);
            Check(Op.Finished && !Op.Failed, $"L{level} ended as a success after {what}");
            yield return 1f;
            Check(PoliceSave.Load().lesson == level, $"L{level} saved: {PoliceSave.Load().lesson} of 7 levels done");
        }

        static IEnumerator Run()
        {
            Application.logMessageReceived += Log; lines.Clear(); errors.Clear(); pass = fail = 0;
            try { File.Delete(Folder + "progression-police.progress.txt"); } catch { }
            UnityEditor.SessionState.SetBool("HM.Prog.UnlockAll", false);   // the runner switches it on for every play test; this one runs with the real gating
            Directory.CreateDirectory(Folder);
            PoliceSave.OverridePath = Path.GetFullPath(SavePath); SaveDataInLocal.EditorSaveOverride = Path.GetFullPath(Folder + "progression-hooligan-save.json");   // PlayerProgression.CompleteLevel saves the game: keep it off the real save
            if (File.Exists(SavePath)) File.Delete(SavePath);
            PoliceSave.Save(PoliceCareer.NewCareer());
            PoliceLessons.Force = true; HooliganManager.UIKit.Wp15.Wp15PoliceLevels.Off = true; Time.timeScale = 3f;
            Check(PoliceLessons.Next(PoliceSave.Load())?.Lesson == 1, "fresh career: the ladder starts at level 1");
            yield return NewCityPlayRunner.Until(() => AreaLoader.Instance && CityCameraRig.Instance, 60);
            yield return NewCityPlayRunner.Until(() => !AreaLoader.Instance.IsLoading && AreaLoader.Instance.CurrentArea, 120);
            PoliceMode.Run(CityAreaId.A1_MarketStreet);

            // ---- L1: MOVE to the shopkeeper
            yield return Level(1);
            Check(Op.Stage == PoliceOperation.Phase.Live && !PoliceMode.Hud.BriefingShown, $"L1 no briefing and no DEPLOY: the clock is live ({Op.Stage})");
            Check(Op.Teams.Count == 1, $"L1 one team on the street ({Op.Teams.Count}: {string.Join(", ", Op.Teams.Select(t => t.Letter + " " + t.Strength))})");
            var a = Op.Teams[0];
            Check(Op.CannotDo(a, TeamTask.Separate) != null && Op.CannotDo(a, TeamTask.Patrol) != null && Op.CannotDo(a, TeamTask.Move) == null, "L1 only MOVE is open (SEPARATE and PATROL refused: " + Op.CannotDo(a, TeamTask.Separate) + ")");
            var keeper = PoliceOperation.Groups.FirstOrDefault(g => g && g.Title == "SHOPKEEPER");
            Check(keeper, "L1 the shopkeeper is on the street");
            if (keeper) Op.Issue(a, TeamTask.Move, keeper.Centre, null, null);
            yield return Finish(1, "moving the team to the shopkeeper");

            // ---- L2: INTERVENE
            PoliceMode.Hud.NextTap();
            yield return Level(2);
            Check(Op.CannotDo(Op.Teams[0], TeamTask.Intervene) == null && Op.CannotDo(Op.Teams[0], TeamTask.Arrest) != null, "L2 INTERVENE opened, ARREST still locked");
            var arg = PoliceOperation.Groups.FirstOrDefault(g => g && g.Title == "ARGUMENT");
            Check(arg, "L2 two locals are arguing");
            if (arg) Op.Issue(Op.Teams[0], TeamTask.Intervene, arg.Centre, arg, null);
            yield return Finish(2, "calming the argument");

            // ---- L3: ARREST
            PoliceMode.Hud.NextTap();
            yield return Level(3);
            var thief = PoliceOperation.Groups.FirstOrDefault(g => g && g.Title == "SHOPLIFTER");
            Check(thief && thief.Members.Count == 1, "L3 a shoplifter runs from the shop");
            if (thief) Op.StartCoroutine(PoliceActions.Arrest(Op, Op.Teams[0], thief.Members[0], false));
            yield return Finish(3, "the arrest");
            Check(Op.Booked >= 1 || Op.Arrests >= 1, $"L3 arrests {Op.Arrests}, booked {Op.Booked} (the van came by itself)");
            var next = PoliceLessons.Next(PoliceSave.Load());
            Check(next != null && next.Lesson == 4, "the ladder moves on to level 4 (" + next?.Title + ")");

            // ---- L4: two teams SEPARATE two small groups (tap between them)
            PoliceMode.Hud.NextTap();
            yield return Level(4);
            Check(Op.Teams.Count == 2, $"L4 two teams ({string.Join(", ", Op.Teams.Select(t => t.Letter))})");
            Check(Op.CannotDo(Op.Teams[0], TeamTask.Separate) == null && Op.CannotDo(Op.Teams[0], TeamTask.Patrol) != null, "L4 SEPARATE opened, PATROL still locked");
            var la = PoliceOperation.Groups.FirstOrDefault(g => g && g.Title == "LOCAL LADS"); var lb = PoliceOperation.Groups.FirstOrDefault(g => g && g.Title == "RIVERSIDE LADS");
            Check(la && lb && la.Hostile(lb), "L4 two hostile small groups");
            if (la && lb)
            {
                var mid = (la.Centre + lb.Centre) * .5f;
                Check(UnityEngine.AI.NavMesh.SamplePosition(mid, out _, 8f, UnityEngine.AI.NavMesh.AllAreas) || UnityEngine.AI.NavMesh.SamplePosition(mid, out _, 30f, UnityEngine.AI.NavMesh.AllAreas), "L4 the point between the groups is reachable on the NavMesh");
                int seps = 0; Op.OnOrder += (t, task) => { if (task == TeamTask.Separate) seps++; };
                foreach (var t in Op.Teams) Op.Issue(t, TeamTask.Separate, mid + (t == Op.Teams[0] ? Vector3.left : Vector3.right) * 2f, null, null);
                yield return 1f;
                Check(seps >= 1, $"L4 a SEPARATE order was accepted ({seps})");
            }
            yield return Finish(4, "holding the line");

            // ---- L5: PATROL then GUARD
            PoliceMode.Hud.NextTap();
            yield return Level(5);
            Check(Op.Teams.Count == 3 && Op.CannotDo(Op.Teams[0], TeamTask.Guard) == null && Op.CannotDo(Op.Teams[0], TeamTask.Disperse) != null, "L5 three teams, PATROL/GUARD open, DISPERSE locked");
            var foot = Op.Teams.First(t => t.Unit == UnitType.Foot);
            Op.Issue(foot, TeamTask.Patrol, foot.Centre + new Vector3(30f, 0, 0), null, null);
            yield return NewCityPlayRunner.Until(() => Op.Finished || PoliceOperation.Groups.Any(g => g && g.Title == "ROWDY LADS"), 90);
            var rowdy = PoliceOperation.Groups.FirstOrDefault(g => g && g.Title == "ROWDY LADS");
            Check(rowdy != null, "L5 after the patrol the rowdy lads gather (no earlier incident)");
            var guard = Op.Teams.First(t => t != foot && t.Unit == UnitType.Foot);
            if (rowdy) Op.Issue(guard, TeamTask.Guard, rowdy.Centre, rowdy, null);
            yield return Finish(5, "patrol and guard");

            // ---- L6: DISPERSE + SUPPORT (A2 matchday)
            PoliceMode.Hud.NextTap();
            yield return Level(6);
            Check(Op.Area == CityAreaId.A2_StadiumQuarter, "L6 plays at the stadium (" + Op.Area + ")");
            Check(Op.CannotDo(Op.Teams[0], TeamTask.Disperse) == null && Op.CannotDo(Op.Teams[0], TeamTask.Escort) != null, "L6 DISPERSE/SUPPORT open, ESCORT still locked");
            var fans = PoliceOperation.Groups.FirstOrDefault(g => g && g.Title == "RESTLESS FANS");
            Check(fans, "L6 a restless group by the fan zone");
            if (fans) { Op.Issue(Op.Teams[0], TeamTask.Disperse, fans.Centre, fans, null); Op.Issue(Op.Teams[1], TeamTask.Support, Op.Teams[0].Centre, null, null); }
            yield return Finish(6, "disperse and support");

            // ---- L7: everything open (the Town Hall protest itself is the existing A3 scenario)
            PoliceMode.Hud.NextTap();
            yield return Level(7);
            Check(Op.Teams.Count >= 4 && Op.Teams.All(t => Op.CannotDo(t, TeamTask.Escort) == null || t.Unit == UnitType.Riot) && !Op.TaskLocked(TeamTask.Escort), $"L7 every team on the street, nothing locked ({Op.Teams.Count} teams)");
            Op.Finish(false);
            yield return 1f;
            Check(PoliceSave.Load().lesson == 7 && PoliceLessons.Next(PoliceSave.Load()) == null, "L7 done: the ladder is over, the full campaign is open");
        }
    }
}

#endif
