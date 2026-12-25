#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HooliganManager.NewCity;
using HooliganManager.UIKit.Wp15;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace HooliganManager.NewCity.EditorTools
{
    /// <summary>
    /// 25 Dec: bridge command <c>campaign-play:8</c> .. <c>12</c>. Plays one rival-area mission on an isolated save: arms the order the step asks for,
    /// taps the marked street with a real pointer, attacks when rivals are there. Report Artifacts/NewCity/campaign-play-L.txt, shots Captures/Campaign/L*_*.png.
    /// </summary>
    [InitializeOnLoad]
    public static class NewCityCampaignBot
    {
        const string Key = "HM.CampaignPlay", LevelKey = "HM.CampaignPlay.L", Save = "Artifacts/NewCity/campaign-play-save.json", Shots = "Artifacts/NewCity/Captures/Campaign/";
        static readonly NewCityPlayRunner runner;
        static readonly List<string> log = new List<string>(), errors = new List<string>();
        static int shots, offNav, fallen; static float t0; static InputSettings.EditorInputBehaviorInPlayMode keepInput;
        static int Level => int.Parse(SessionState.GetString(LevelKey, "8"));

        static NewCityCampaignBot()
        {
            runner = new NewCityPlayRunner(Key, Run, Finish) { TimeoutSeconds = 420 };
            if (SessionState.GetBool(Key, false)) SaveDataInLocal.EditorSaveOverride = Path.GetFullPath(Save);
        }

        public static bool Handles(string c) => c.StartsWith("campaign-play:");
        public static void Begin(string c)
        {
            if (EditorApplication.isPlaying) throw new InvalidOperationException("Stop Play mode first.");
            SessionState.SetString(LevelKey, c.Substring(c.IndexOf(':') + 1));
            foreach (var p in new[] { Save, Save + ".police.json", Save + ".police.json.bak" }) if (File.Exists(p)) File.Delete(p);
            Directory.CreateDirectory(Shots); foreach (var f in Directory.GetFiles(Shots, "L" + Level + "_*.png")) File.Delete(f);
            SaveDataInLocal.EditorSaveOverride = Path.GetFullPath(Save);
            var d = new PlayerData { Money = 6000, Fans = 8, PlayerName = "QA", AcceptedPrivacyPolicy = true };
            RecoveryProgression.Begin(d); d.MobileTutorialRequired = false; d.LearnedSelection = true; d.LearnedMoveOrders = 2;
            for (int i = 0; i < 8; i++) d.RecruitedAgents.Add(new AgentData("Lad " + (i + 1), i));
            d.HomeBuildings = new List<HomeBuildingState> { new HomeBuildingState { site = 0, level = 1, complete = true }, new HomeBuildingState { site = 1, level = 2, complete = true } };
            PlayerProgression.Ensure(d); d.ProgHooligan = 8; d.ProgCampaign = Level - 8;
            var ch = HooliganCampaign.ForLevel(Level);
            if (Level != 12) { d.CurrentLevel = 2; d.LastSelectedDestination = ch.destination; d.SelectedAwayAgentIds = d.RecruitedAgents.Select(a => a.AgentId).ToList(); d.ActiveAwayAgentIds = new List<string>(d.SelectedAwayAgentIds); }
            SaveDataInLocal.DataSave(d);
            runner.Begin();
        }

        static void Say(string s) => log.Add($"{Time.realtimeSinceStartup - t0,6:0.0}  {s}");
        static void Shot(string name) { shots++; ScreenCapture.CaptureScreenshot($"{Shots}L{Level}_{shots:00}_{name}.png"); Say("shot " + name); }
        static void MouseAt(Vector2 p, bool down) => InputSystem.QueueStateEvent(Mouse.current, new MouseState { position = p }.WithButton(MouseButton.Left, down));

        static IEnumerator Run()
        {
            log.Clear(); errors.Clear(); shots = offNav = fallen = 0; Application.logMessageReceived += OnLog;
            keepInput = InputSystem.settings.editorInputBehaviorInPlayMode; InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView; if (Mouse.current == null) InputSystem.AddDevice<Mouse>();
            Wp15Ftue.QaPrefix = "HM_QA_CAMP_"; Wp15Ftue.ResetProgress("hlevel" + Level);
            PlayerProgression.EditorRealGates = true; PlayerProgression.UnlockAll = false; GuidedCityTutorial.EditorExerciseTutorial = true;
            var ch = HooliganCampaign.ForLevel(Level); t0 = Time.realtimeSinceStartup;
            CityGameplay.HomeMode = Level == 12; NewCityHooligan.Begin(ch.area);
            yield return NewCityPlayRunner.Until(() => BattleManager.instance && BattleManager.instance.BattleActive && AgentSelectionManager.instance && CityGameplay.Instance, 200);
            t0 = Time.realtimeSinceStartup; var bm = BattleManager.instance; Say($"in {ch.area}, crew {bm.PlayerAgents.Count(a => a && a.IsAlive)}, stage {PlayerProgression.CampaignStage()}");
            if (NewCityHooligan.Area != ch.area) Say("STOP wrong area " + NewCityHooligan.Area);
            yield return NewCityPlayRunner.Until(() => Wp15Ftue.Running, 45);
            if (!Wp15Ftue.Running) { Say("STOP the mission never started"); Shot("no_mission"); yield return 1f; yield break; }
            var sel = AgentSelectionManager.instance; int step = -1; float whoAt = 0f, stepAt = 0f, actAt = 0f, shotAt = 0f, bodiesAt = 0f; int acts = 0; bool pay = Level == 10;
            while (PlayerProgression.CampaignStage() == Level - 8)
            {
                float now = Time.realtimeSinceStartup; if (now - t0 > 230f) { Say("STOP time budget"); Shot("stuck"); break; }
                if (!bm || !sel) { Say("STOP the scene went away"); break; }
                var f = Wp15Ftue.Current; var s = f ? f.CurrentStep : null; if (s == null) { yield return .2f; continue; }
                if (f.StepIndex != step) { step = f.StepIndex; stepAt = now; acts = 0; actAt = now + 2f; shotAt = now + 1.5f; Say($"STEP {step + 1}/{f.StepCount} {s.Goal} | {s.Instruction}"); }
                if (now > shotAt) { shotAt = now + 12f; Shot("step" + (step + 1)); }
                if (now > bodiesAt)
                {
                    bodiesAt = now + 1f; fallen = Mathf.Max(fallen, bm.PlayerAgents.Count(a => a && !a.IsAlive));
                    foreach (var t in bm.PlayerAgents.Where(a => a && a.IsAlive).Select(a => a.transform).Concat(bm.EnemyAgents.Where(e => e && e.IsAlive && e.gameObject.activeInHierarchy && e.isHostile).Select(e => e.transform)))
                        if (!NavMesh.SamplePosition(t.position, out var h, 1.2f, NavMesh.AllAreas) || CityBusinessSystem.HorizontalDistance(h.position, t.position) > .6f) { offNav++; if (offNav < 8) Say("OFFNAV " + t.name + " " + t.position); }
                }
                if (now > whoAt) { whoAt = now + 15f; if (!string.IsNullOrEmpty(Wp15HooliganLevels.FightReport)) Say("  mission rivals: " + Wp15HooliganLevels.FightReport); }
                if (f.Celebrating || now < actAt) { yield return .15f; continue; }
                if (now - stepAt > 110f) { Say("STOP stuck on step " + (step + 1)); Shot("stuck"); break; }
                actAt = now + 5f; acts++;
                var foes = bm.EnemyAgents.Where(e => e && e.IsAlive && e.gameObject.activeInHierarchy && e.isHostile && e.firmName == ch.firm).ToList();
                var lead = bm.PlayerAgents.FirstOrDefault(a => a && a.IsAlive); if (!lead) { Say("crew down"); continue; }
                string say = s.Instruction ?? ""; var world = s.WorldTarget?.Invoke();
                if (step >= 0 && !(pay && step == 1))
                {   // the police stopped the crew: answer the card like a player (PAY)
                    var ask = UnityEngine.Object.FindObjectsByType<TMPro.TextMeshProUGUI>(FindObjectsSortMode.None).FirstOrDefault(t => t.isActiveAndEnabled && (t.text ?? "").StartsWith("POLICE \u00B7") && t.text.Contains("CREW"));
                    var btn = ask ? ask.GetComponentInParent<Canvas>().rootCanvas.GetComponentsInChildren<UnityEngine.UI.Button>().FirstOrDefault(x => x.IsInteractable() && x.GetComponentInChildren<TMPro.TextMeshProUGUI>() is TMPro.TextMeshProUGUI l && (l.text ?? "").Trim() == "PAY") : null;
                    if (btn) { Say("police card: " + ask.text + ", PAY"); btn.onClick.Invoke(); yield return 1f; }
                }
                if (sel.SelectedAgents.Count == 0) sel.SelectAll(false);
                bool order = say.Contains("SCOUT") || say.Contains("GUARD") || say.Contains("Move the crew") || say.Contains("exit");
                if (!order)
                {
                    if (pay && step == 1 && acts == 1) { Say("PAY offered: " + (foes.Count > 0)); if (foes.Count > 0) { RivalSettlement.Offer(foes[0].transform); yield return 1.5f; Shot("pay"); if (f.Celebrating) Say("FAIL the offer alone ended the step"); Say("paid: " + RivalSettlement.Pay(foes[0].firmName, RivalSettlement.Price(foes[0].firmName))); yield return 1f; } continue; }
                    if (foes.Count == 0) continue;
                    if (acts == 1 || acts % 3 == 0) { sel.SelectAll(false); var near = foes.OrderBy(e => CityBusinessSystem.HorizontalDistance(e.transform.position, lead.transform.position)).First(); sel.CommandSelectedAttackTarget(near); Say($"attack {near.firmName}, {foes.Count} left, crew {bm.PlayerAgents.Count(a => a && a.IsAlive)}, distance {CityBusinessSystem.HorizontalDistance(near.transform.position, lead.transform.position):0}"); }
                    continue;
                }
                if (!world.HasValue) continue;
                if (acts > 1 && !say.Contains("GUARD") && sel.SelectedAgents.Any(a => a && a.CurrentState == AgentController.State.MovingToPoint)) continue;
                Wp15Ftue.Focus(world.Value, 40f); yield return 1.6f;
                if (say.Contains("SCOUT")) { var tile = Wp15Ftue.FindButton("Button SCOUT"); if (!tile) { Say("STOP the SCOUT button is not on the HUD"); Shot("stuck"); break; } var c4 = new Vector3[4]; tile.GetWorldCorners(c4); var b = (Vector2)(c4[0] + c4[2]) * .5f; MouseAt(b, false); yield return .05f; MouseAt(b, true); yield return .06f; MouseAt(b, false); yield return .2f; } else if (say.Contains("GUARD")) { sel.DeselectAll(); foreach (var a in bm.PlayerAgents.Where(a => a && a.IsAlive).Skip((acts - 1) % 3 * 2).Take(2)) sel.Select(a); RtsGestureController.Instance.BeginGuard(); } else { sel.SelectAll(false); sel.ArmMoveCommand(); }
                yield return .3f; var cam = Camera.main; var at = (Vector2)cam.WorldToScreenPoint(world.Value); Say($"tap {at} for {say} (armed {sel.PendingCommand}, selected {sel.SelectedAgents.Count}, {CityBusinessSystem.HorizontalDistance(world.Value, lead.transform.position):0} m away)");
                MouseAt(at, false); yield return .05f; MouseAt(at, true); yield return .06f; MouseAt(at, false); yield return .5f; Shot("order" + (step + 1));
            }
            bool won = PlayerProgression.CampaignStage() > Level - 8; Say($"{(won ? "DONE" : "FAIL")} stage {PlayerProgression.CampaignStage()}"); yield return 2f; Shot("end"); yield return 1f;
        }

        static void OnLog(string m, string trace, LogType type) { if ((type == LogType.Error || type == LogType.Exception) && errors.Count < 20) errors.Add(type + ": " + m.Split('\n')[0] + " @ " + (trace ?? "").Split('\n').FirstOrDefault(x => x.Contains("Assets/"))); }
        static void Finish(string error)
        {
            Application.logMessageReceived -= OnLog; Time.timeScale = 1f; InputSystem.settings.editorInputBehaviorInPlayMode = keepInput; Wp15Ftue.QaPrefix = null;
            GuidedCityTutorial.EditorExerciseTutorial = false; PlayerProgression.EditorRealGates = false; PlayerProgression.UnlockAll = true; SaveDataInLocal.EditorSaveOverride = null;
            File.WriteAllLines($"Artifacts/NewCity/campaign-play-{Level}.txt", new[] { $"CAMPAIGN L{Level}  {(log.Any(l => l.Contains("DONE stage")) ? "passed" : "NOT PASSED")}, off-nav {offNav}, crew lost at worst {fallen}, errors {errors.Count}, runner {error ?? "ok"}  {DateTime.Now:s}" }.Concat(errors).Concat(log));
        }
    }
}
#endif
