#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HooliganManager.NewCity;
using HooliganManager.NewCity.EditorTools;
using HooliganManager.UIKit.Wp15;
using UnityEditor;
using UnityEngine;

namespace HooliganManager.Frontend.EditorTools
{
    /// <summary>
    /// 24 Dec: bridge command "progression-hooligan" (report Artifacts/NewCity/progression-hooligan.txt). A BRAND-NEW isolated save plays
    /// Hooligan levels L1 (select + move to the pub), L2 (attack 3 rivals) and L3 (guard a corner) through the real orders; checks that
    /// locked orders and background systems stay shut until their level and that old campaigns migrate fully unlocked.
    /// Editor evidence only: no device claim.
    /// </summary>
    [InitializeOnLoad]
    public static class ProgressionChecks
    {
        public const string ReportPath = "Artifacts/NewCity/progression-hooligan.txt";
        const string Key = "HM.ProgressionChecks", SavePath = "Artifacts/NewCity/progression-save.json", Qa = "HM_QA_PROG_";
        static readonly NewCityPlayRunner runner;
        static readonly List<string> body = new List<string>();
        static readonly List<string> errors = new List<string>();
        static int passed, failed;

        static ProgressionChecks()
        {
            runner = new NewCityPlayRunner(Key, Run, Finish) { TimeoutSeconds = 900 };
            if (SessionState.GetBool(Key, false)) SaveDataInLocal.EditorSaveOverride = Path.GetFullPath(SavePath);
        }

        [MenuItem("Hooligan Manager/Progression/Run Hooligan Levels Playtest (L1-L3)")]
        public static void Begin()
        {
            foreach (var p in new[] { SavePath, SavePath + ".police.json", SavePath + ".police.json.bak" }) if (File.Exists(p)) File.Delete(p);
            Directory.CreateDirectory(Path.GetDirectoryName(ReportPath));
            File.WriteAllText(ReportPath, "RUNNING " + DateTime.Now.ToString("s"));
            SaveDataInLocal.EditorSaveOverride = Path.GetFullPath(SavePath);
            var d = new PlayerData { Money = 1000, Fans = 5, PlayerName = "QA", AcceptedPrivacyPolicy = true };
            RecoveryProgression.Begin(d);                              // a brand-new campaign: guided start, tutorial required
            for (int i = 0; i < RecoveryProgression.StarterCrew; i++) d.RecruitedAgents.Add(new AgentData("Level Member " + (i + 1), i));
            SaveDataInLocal.DataSave(d);
            runner.Begin();
        }


        /// <summary>No Play mode: data checks of the campaign levels L8-L12 (bridge command "progression-campaign", report Artifacts/NewCity/progression-campaign.txt).</summary>
        [MenuItem("Hooligan Manager/Progression/Check Campaign Levels L8-L12 (data)")]
        public static void CampaignDataCheck()
        {
            body.Clear(); passed = failed = 0;
            Func<string, int> words = s => string.IsNullOrWhiteSpace(s) ? 0 : s.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries).Length;
            Check(HooliganCampaign.All.Length == PlayerProgression.CampaignCount, "5 campaign levels");
            for (int i = 0; i < HooliganCampaign.All.Length; i++)
            {
                var c = HooliganCampaign.All[i]; var line = StoryLines.Get(PlayerProgression.Mode.Hooligan, c.level);
                Check(c.level == 8 + i, $"L{c.level} in order");
                Check(!string.IsNullOrEmpty(c.firm) && !string.IsNullOrEmpty(c.leader) && words(c.taunt) > 0 && words(c.taunt) <= 10, $"L{c.level} firm, leader and a taunt of at most 10 words", c.taunt);
                Check(words(line.intro) > 0 && words(line.intro) <= 10 && words(line.outro) <= 10 && (c.level == 12 || words(line.outro) > 0), $"L{c.level} story intro/outro at most 10 words", line.intro + " | " + line.outro);
                Check(c.points != null && c.points.Length > 0 && c.points.All(p => !string.IsNullOrEmpty(p)), $"L{c.level} key points set");
                Check(c.hp > 0 && c.dmg > 0 && c.rivals > 0, $"L{c.level} rivals set (hp {c.hp}, dmg {c.dmg}, count {c.rivals})");
                if (i > 0) Check(c.hp >= HooliganCampaign.All[i - 1].hp && c.cash >= HooliganCampaign.All[i - 1].cash, $"L{c.level} difficulty and reward do not drop");
            }
            Check(HooliganCampaign.All.Select(c => c.firm).Distinct().Count() == 5, "five different firm names");
            bool anyLive = HooliganManager.NewCity.CityWorldLayout.LiveLaterAreas.Length > 0;
            if (!anyLive) Check(HooliganCampaign.Next() == null, "dormant: no campaign level while LiveLaterAreas is empty (stage 0)");
            Check(HooliganCampaign.AwayArea(new PlayerData { LastSelectedDestination = "North End" }) == HooliganManager.NewCity.CityAreaId.A4_RailwayStationYard || anyLive, "away trip still goes to A4 while the new areas are dormant");
            Directory.CreateDirectory(Path.GetDirectoryName(CampaignReport));
            File.WriteAllLines(CampaignReport, new[] { $"PROGRESSION CAMPAIGN DATA {(failed == 0 ? "PASS" : "FAIL")} ({passed} passed, {failed} failed) {DateTime.Now:yyyy-MM-dd HH:mm:ss}", "Data only, no Play mode.", "" }.Concat(body));
            Debug.Log("[progression-campaign] " + passed + " passed, " + failed + " failed");
        }
        const string CampaignReport = "Artifacts/NewCity/progression-campaign.txt";

        static void Check(bool ok, string what, string detail = null)
        {
            if (ok) passed++; else failed++;
            body.Add((ok ? "PASS " : "FAIL ") + what + (string.IsNullOrEmpty(detail) ? "" : "  [" + detail + "]"));
        }
        static void Info(string s) => body.Add("     " + s);
        static void Log(string msg, string trace, LogType type)
        { if ((type == LogType.Error || type == LogType.Exception) && errors.Count < 30) errors.Add(type + ": " + msg.Split('\n')[0]); }

        static void Finish(string error)
        {
            Application.logMessageReceived -= Log;
            Time.timeScale = 1f;
            GuidedCityTutorial.EditorExerciseTutorial = false;
            Wp15Ftue.QaPrefix = null;
            PlayerProgression.EditorRealGates = false; PlayerProgression.UnlockAll = true;
            SaveDataInLocal.EditorSaveOverride = null;
            if (error != null) { failed++; body.Add("FAIL runner error: " + error); }
            if (errors.Count > 0) { body.Add("console errors:"); body.AddRange(errors.Select(e => "  " + e)); }
            var head = new List<string> { $"PROGRESSION HOOLIGAN {(failed == 0 ? "PASS" : "FAIL")}  ({passed} passed, {failed} failed)  {DateTime.Now:yyyy-MM-dd HH:mm:ss}",
                "Editor Play mode, brand-new isolated save " + SavePath + ", real orders. Editor evidence only, no device claim.", "" };
            File.WriteAllLines(ReportPath, head.Concat(body));
        }

        static int Level => PlayerProgression.Level(PlayerProgression.Mode.Hooligan);
        static IEnumerator WaitRunning(int level, float seconds)
        {
            yield return NewCityPlayRunner.Until(() => Wp15Ftue.Current && Wp15Ftue.Current.name.EndsWith("hlevel" + level), seconds);
            Check(Wp15Ftue.Current && Wp15Ftue.Current.name.EndsWith("hlevel" + level), $"L{level} started by the game's own hook");
        }

        static IEnumerator Run()
        {
            body.Clear(); errors.Clear(); passed = failed = 0;
            Application.logMessageReceived += Log;
            Wp15Ftue.QaPrefix = Qa;
            for (int i = 1; i <= 7; i++) { Wp15Ftue.ResetProgress("hlevel" + i); Wp15Ftue.MarkIntroSeen("hlevel" + i); }   // the story card is not a step; checked by hand in the captures
            PlayerProgression.EditorRealGates = true;                     // isolated saves otherwise run with everything unlocked
            PlayerProgression.UnlockAll = false;
            GuidedCityTutorial.EditorExerciseTutorial = true;             // isolated saves normally skip the tutorial hook

            // migration: an old campaign starts fully unlocked, a new one on level 1
            var old = new PlayerData { RecoveryGuidedStart = false, CurrentLevel = 3 }; PlayerProgression.Ensure(old);
            Check(old.ProgHooligan > PlayerProgression.LevelCount(PlayerProgression.Mode.Hooligan) && old.ProgPolice > PlayerProgression.LevelCount(PlayerProgression.Mode.Police), "old campaign starts fully unlocked");
            var nw = new PlayerData { RecoveryGuidedStart = true, CurrentLevel = 1 }; PlayerProgression.Ensure(nw);
            Check(nw.ProgHooligan == 1 && nw.ProgPolice == 1, "new campaign starts on level 1 (both modes)");

            CityGameplay.HomeMode = true;
            NewCityHooligan.Begin(CityAreaId.A1_MarketStreet);
            yield return NewCityPlayRunner.Until(() => BattleManager.instance && BattleManager.instance.BattleActive && AgentSelectionManager.instance && CityGameplay.Instance, 300);
            Check(BattleManager.instance && BattleManager.instance.BattleActive, "Hooligan city running with a brand-new save");
            var sel = AgentSelectionManager.instance; var bm = BattleManager.instance;
            Check(Level == 1, "starts on level 1", "level " + Level);
            Check(!PlayerProgression.UnlockAll, "UnlockAll is off for this test");
            Check(!PlayerProgression.IsUnlocked(PlayerProgression.F.Attack) && !PlayerProgression.IsUnlocked(PlayerProgression.F.Guard) && !PlayerProgression.IsUnlocked(PlayerProgression.F.Patrol), "attack / guard / patrol are locked on level 1");
            Check(!PlayerProgression.IsUnlocked(PlayerProgression.F.Heat) && !PlayerProgression.IsUnlocked(PlayerProgression.F.RivalRaids) && !PlayerProgression.IsUnlocked(PlayerProgression.F.Events), "heat / raids / events are locked on level 1");
            sel.DeselectAll(); var lead = bm.PlayerAgents.FirstOrDefault(a => a && a.IsAlive);
            if (lead) sel.ToggleSelect(lead);
            sel.CommandSelectedAttack();
            Check(sel.PendingCommand == AgentSelectionManager.TargetCommand.Move, "ATTACK order refused on level 1 (stays on MOVE)");
            RtsGestureController.Instance?.BeginGuard();
            Check(RtsGestureController.Instance && RtsGestureController.Instance.Mode != RtsGestureController.InputMode.GuardArea, "GUARD refused on level 1");
            RtsGestureController.Instance?.Cancel();
            float heat0 = GameManager.Data.PoliceHeat;

            // ── L1 ──
            yield return WaitRunning(1, 90);
            var f = Wp15Ftue.Current; if (!f) yield break;
            Check(f.StepCount == 2, "L1 has 2 small steps (select, move to the pub)", f.StepCount.ToString());
            sel.DeselectAll(); yield return 0.5f;
            if (lead) sel.ToggleSelect(lead);
            yield return NewCityPlayRunner.Until(() => !f || f.StepIndex >= 1, 20);
            Check(f && f.StepIndex >= 1, "L1 step 1 done by selecting a crew member");
            Vector3? pub = f && f.CurrentStep != null ? f.CurrentStep.WorldTarget?.Invoke() : null;
            Check(pub.HasValue, "L1 shows one world target (the pub)");
            if (pub.HasValue) { sel.SelectAll(false); sel.CommandSelectedGround(pub.Value); }
            yield return NewCityPlayRunner.Until(() => Level >= 2, 120);
            Check(Level == 2, "L1 completes by walking the crew to the pub, level 2 opens", "level " + Level);
            Check(PlayerProgression.IsUnlocked(PlayerProgression.F.Attack) && !PlayerProgression.IsUnlocked(PlayerProgression.F.Guard), "ATTACK unlocked, GUARD still locked on level 2");

            // ── L2 ──
            yield return WaitRunning(2, 60);
            yield return 2f;
            var rivals = bm.EnemyAgents.Where(e => e && e.IsAlive && e.firmName == "East Town").ToList();
            Check(rivals.Count == 3, "L2 spawned exactly 3 rivals", rivals.Count.ToString());
            sel.SelectAll(false);
            if (rivals.Count > 0) sel.CommandSelectedAttackTarget(rivals[0]);
            yield return NewCityPlayRunner.Until(() => Level >= 3, 180);
            Check(Level == 3, "L2 completes when the 3 rivals are beaten, level 3 opens", "level " + Level + ", rivals alive " + bm.EnemyAgents.Count(e => e && e.IsAlive && e.firmName == "East Town"));
            Check(bm.PlayerAgents.Count(a => a && a.IsAlive) >= 2, "the crew still stands (fight was winnable)", bm.PlayerAgents.Count(a => a && a.IsAlive) + " alive");

            // ── L3 ──
            yield return WaitRunning(3, 60);
            f = Wp15Ftue.Current; Vector3? corner = f && f.CurrentStep != null ? f.CurrentStep.WorldTarget?.Invoke() : null;
            Check(corner.HasValue, "L3 shows one world target (the corner)");
            sel.SelectAll(false);
            if (RtsGestureController.Instance && corner.HasValue) { RtsGestureController.Instance.BeginGuard(); RtsGestureController.Instance.AcceptTargetPoint(corner.Value); }
            yield return NewCityPlayRunner.Until(() => Level >= 4, 60);
            Check(Level == 4, "L3 completes with a GUARD order on the corner, level 4 opens", "level " + Level);

            // ── background systems stayed shut, save holds the level ──
            Check(GameManager.Data.ProgHooligan == 4, "the level is saved in the campaign", GameManager.Data.ProgHooligan.ToString());
            Check(!PlayerProgression.IsUnlocked(PlayerProgression.F.Heat) && !PlayerProgression.IsUnlocked(PlayerProgression.F.RivalRaids), "heat and raids still locked after level 3");
            Check(GameManager.Data.PoliceHeat <= heat0 + 0.01f, "no police heat gained during levels 1 to 3", $"{heat0} -> {GameManager.Data.PoliceHeat}");
            yield return 1f;   // the win moment (Wp15Fx.WinMoment) slows time to 0.3 for 0.35 s of real time after the last level-up
            Check(Mathf.Approximately(Time.timeScale, 1f), "time scale back at 1 after the fights", Time.timeScale.ToString("0.00"));
            yield return 1f;
        }

    }
}
#endif
