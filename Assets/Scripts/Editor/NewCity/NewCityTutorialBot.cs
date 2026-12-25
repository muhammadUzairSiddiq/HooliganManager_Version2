#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HooliganManager.UIKit.Wp15;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace HooliganManager.NewCity.EditorTools
{
    /// <summary>
    /// 25 Dec: bridge command <c>tutorial-play[:last level]</c>. Plays the Hooligan levels from a brand-new isolated save the way a player does:
    /// it only taps what the hand points at (through the EventSystem, so a blocked button stays blocked), taps wrong places first to prove the
    /// lock, takes a Game-view shot of every stage and logs which clip every fighter plays. Report Artifacts/NewCity/tutorial-play.txt,
    /// shots Artifacts/NewCity/Captures/Tutorial. Editor evidence only.
    /// </summary>
    [InitializeOnLoad]
    public static class NewCityTutorialBot
    {
        const string Key = "HM.TutorialBot", LastKey = "HM.TutorialBot.Last", Save = "Artifacts/NewCity/tutorial-save.json", Qa = "HM_QA_TUT_";
        public const string Report = "Artifacts/NewCity/tutorial-play.txt", Shots = "Artifacts/NewCity/Captures/Tutorial/";
        static readonly NewCityPlayRunner runner;
        static readonly List<string> log = new List<string>(), errors = new List<string>();
        static int leaks, shots, taps, offNav, openFrames, wrongTries; static float t0; static InputSettings.EditorInputBehaviorInPlayMode keepInput;

        static NewCityTutorialBot()
        {
            runner = new NewCityPlayRunner(Key, Run, Finish) { TimeoutSeconds = 560 };
            if (SessionState.GetBool(Key, false)) SaveDataInLocal.EditorSaveOverride = Path.GetFullPath(Save);
        }

        public static bool Handles(string c) => c == "tutorial-play" || c.StartsWith("tutorial-play:");
        public static void Begin(string c)
        {
            SessionState.SetBool(Key + ".skip", c.EndsWith("skip")); if (c.EndsWith("skip")) c = "tutorial-play:1-1";   // presses "Skip tutorial" on the first step
            SessionState.SetString(LastKey, c.Contains(":") ? c.Substring(c.IndexOf(':') + 1) : "1-5");
            foreach (var p in new[] { Save, Save + ".police.json", Save + ".police.json.bak" }) if (File.Exists(p)) File.Delete(p);
            Directory.CreateDirectory(Shots); foreach (var f in Directory.GetFiles(Shots, "*.png")) File.Delete(f);
            SaveDataInLocal.EditorSaveOverride = Path.GetFullPath(Save);
            var range = SessionState.GetString(LastKey, "1-5").Split('-'); int first = int.Parse(range[0]);
            var d = new PlayerData { Money = 1000, Fans = 5, PlayerName = "QA", AcceptedPrivacyPolicy = true };
            RecoveryProgression.Begin(d);
            for (int i = 0; i < RecoveryProgression.StarterCrew; i++) d.RecruitedAgents.Add(new AgentData("Level Member " + (i + 1), i));
            PlayerProgression.Ensure(d); d.ProgHooligan = first;
            SaveDataInLocal.DataSave(d);
            runner.Begin();
        }

        static void Say(string s) { log.Add($"{Time.realtimeSinceStartup - t0,6:0.0}  {s}"); if (log.Count % 20 == 0) File.WriteAllLines(Report + ".live", log); }
        static void Shot(string name) { shots++; ScreenCapture.CaptureScreenshot($"{Shots}{shots:00}_{name}.png"); Say("shot " + shots.ToString("00") + " " + name); }

        static readonly List<RaycastResult> hits = new List<RaycastResult>();
        static GameObject Top(Vector2 p)
        {
            var es = EventSystem.current; if (!es) return null;
            hits.Clear(); es.RaycastAll(new PointerEventData(es) { position = p }, hits); return hits.Count > 0 ? hits[0].gameObject : null;
        }
        static string PathOf(GameObject g) { if (!g) return "(world)"; var t = g.transform; var s = t.name; while (t.parent) { t = t.parent; s = t.name + "/" + s; } return s; }
        static string Click(Vector2 p)
        {
            taps++; var go = Top(p); if (!go) return "(world)";
            var e = new PointerEventData(EventSystem.current) { position = p, pressPosition = p, button = PointerEventData.InputButton.Left, pointerCurrentRaycast = hits[0], pointerPressRaycast = hits[0], clickCount = 1, eligibleForClick = true };
            var down = ExecuteEvents.ExecuteHierarchy(go, e, ExecuteEvents.pointerDownHandler); var click = ExecuteEvents.GetEventHandler<IPointerClickHandler>(go);
            e.pointerPress = down ? down : click; if (down) ExecuteEvents.Execute(down, e, ExecuteEvents.pointerUpHandler);
            if (click) ExecuteEvents.Execute(click, e, ExecuteEvents.pointerClickHandler);
            return PathOf(go);
        }
        static void MouseAt(Vector2 p, bool down) => InputSystem.QueueStateEvent(Mouse.current, new MouseState { position = p }.WithButton(MouseButton.Left, down));
        /// <summary>A real press and release through the input system (what a finger does), with a drag when the two points differ.</summary>
        static IEnumerator Press(Vector2 a, Vector2 b)
        {
            MouseAt(a, false); yield return .05f; MouseAt(a, true); yield return .06f;
            if (a != b) for (int i = 1; i <= 6; i++) { MouseAt(Vector2.Lerp(a, b, i / 6f), true); yield return .03f; }
            MouseAt(b, false); yield return .12f;
        }
        static string World()
        {   // everything a wrong tap could change
            var sel = AgentSelectionManager.instance; var bm = BattleManager.instance; var g = RtsGestureController.Instance;
            return string.Join(",", bm.PlayerAgents.Where(x => x).Select(x => x.OrderRevision + (x.IsSelected ? "s" : ""))) + "|" + sel.PendingCommand + "|" + (g ? g.Mode.ToString() : "") + "|" + (ModernCityHud.Instance && ModernCityHud.Instance.SheetOpen);
        }
        /// <summary>Taps, drags and keys in wrong places with the real pointer: nothing in the game may change.</summary>
        static IEnumerator WrongForReal(Rect target)
        {
            float w = Screen.width, h = Screen.height; var cam = Camera.main.transform;
            foreach (var pair in new[] { (new Vector2(.5f, .42f), new Vector2(.5f, .42f)), (new Vector2(.62f, .55f), new Vector2(.62f, .55f)), (new Vector2(.35f, .5f), new Vector2(.62f, .4f)), (new Vector2(.1f, .08f), new Vector2(.1f, .08f)), (new Vector2(.3f, .3f), new Vector2(.3f, .3f)) })
            {
                Vector2 a = Vector2.Scale(pair.Item1, new Vector2(w, h)), b = Vector2.Scale(pair.Item2, new Vector2(w, h));
                var keep = new Rect(target.x - 50, target.y - 50, target.width + 100, target.height + 100); if (keep.Contains(a) || keep.Contains(b)) continue;
                var was = World(); var at = cam.position; wrongTries++; yield return Press(a, b);
                if (World() != was) { leaks++; Say($"LEAK real tap {pair.Item1} -> {pair.Item2}: {was} became {World()}"); }
                if (a != b && Vector3.Distance(cam.position, at) > 4f)   // the lesson camera itself eases 1-2 m after the crew; a drag that gets through moves it 10 m and more
                    { leaks++; Say($"LEAK drag moved the camera {Vector3.Distance(cam.position, at):0.0} m"); }
            }
        }
        static Vector2 Centre(RectTransform rt) { var c = new Vector3[4]; rt.GetWorldCorners(c); return (c[0] + c[2]) * .5f; }

        static readonly Dictionary<Animator, string> last = new Dictionary<Animator, string>();
        static float nextBodies;
        static void Bodies()
        {
            if (Time.realtimeSinceStartup < nextBodies) return; nextBodies = Time.realtimeSinceStartup + .25f;
            var bm = BattleManager.instance; if (!bm) return;
            foreach (var a in bm.PlayerAgents) if (a && a.gameObject.activeInHierarchy) Body(a.transform, "crew " + a.name, a.CurrentState.ToString(), a.Anim);
            foreach (var e in bm.EnemyAgents) if (e && e.gameObject.activeInHierarchy && (e.isHostile || e.firmName == "East Town")) Body(e.transform, "rival " + e.StableId(), e.isHostile ? "hostile" : "calm", e.Anim);
        }
        static void Body(Transform t, string who, string state, AgentAnimController c)
        {
            var an = t.GetComponentInChildren<Animator>(); if (!an || !an.runtimeAnimatorController) return;
            var clips = string.Join("+", an.GetCurrentAnimatorClipInfo(0).Where(x => x.weight > .15f).Select(x => (x.clip.name.StartsWith("mixamo") ? Path.GetFileNameWithoutExtension(AssetDatabase.GetAssetPath(x.clip)) : x.clip.name) + x.weight.ToString("0.0")));
            string key = state + " | " + clips + (c != null && c.WorldSpeed > .4f ? " | moving" : "");
            if (last.TryGetValue(an, out var was) && was == key) return; last[an] = key;
            Say($"   {who} {key} v {(c != null ? c.WorldSpeed : 0f):0.0} rate {an.speed:0.00}");
            if (!NavMesh.SamplePosition(t.position, out var h, 1.2f, NavMesh.AllAreas) || CityBusinessSystem.HorizontalDistance(h.position, t.position) > .6f) { offNav++; Say($"   OFFNAV {who} at {t.position}"); }
        }

        static void Wrong(Rect target)
        {   // eight places that are not the target: the top hit must be the coach itself, never a game button or the open world
            float w = Screen.width, h = Screen.height;
            foreach (var p in new[] { new Vector2(.05f, .95f), new Vector2(.3f, .96f), new Vector2(.95f, .96f), new Vector2(.05f, .5f), new Vector2(.08f, .06f), new Vector2(.5f, .5f), new Vector2(.93f, .15f), new Vector2(.42f, .06f), new Vector2(.7f, .3f) })
            {
                var at = new Vector2(p.x * w, p.y * h); if (new Rect(target.x - 30, target.y - 30, target.width + 60, target.height + 60).Contains(at)) continue;
                var path = PathOf(Top(at)); if (path.IndexOf("coach", StringComparison.OrdinalIgnoreCase) >= 0) continue;
                leaks++; Say($"LEAK tap at {p} reaches {path}");
            }
        }

        /// <summary>L7 is the Home goals list now (25 Dec): the goals are set done one by one, the guide must move on, finish and leave the player at Home.</summary>
        static IEnumerator HomeGoals()
        {
            var d = GameManager.Data; int before = -1; float until = Time.realtimeSinceStartup + 90f;
            while (PlayerProgression.Level(PlayerProgression.Mode.Hooligan) == 7 && Time.realtimeSinceStartup < until)
            {
                var f = Wp15Ftue.Current; if (!f || f.StepIndex == before || f.CurrentStep == null || f.Celebrating || !f.CurrentStep.Free) { yield return .2f; continue; }
                before = f.StepIndex; Say("HOME GOAL " + f.CurrentStep.Goal); d.CityCapturedZones ??= new List<string>(); CampaignMissions.Ensure(d); File.WriteAllLines(Report + ".live", log); if (Wp15Ftue.Locked) { leaks++; Say("LEAK the goals guide locks the game"); }
                yield return 1.5f; Shot("goal_" + (before + 1)); yield return .4f;
                switch (f.CurrentStep.Goal)
                {
                    case "Build the HQ": { var hq = d.HomeBuildings.Find(b => b.site == 0); if (hq == null) d.HomeBuildings.Add(hq = new HomeBuildingState { site = 0 }); hq.level = 1; hq.complete = true; break; }
                    case "Take a corner": d.CityCapturedZones.Add("M1:BARBER CORNER"); break;
                    case "Six lads": while (d.RecruitedAgents.Count < 6) d.RecruitedAgents.Add(new AgentData("New Lad " + d.RecruitedAgents.Count, d.RecruitedAgents.Count)); break;
                    case "Train the crew": d.HomeTrainingLevel = 1; break;
                    case "Play a matchday": d.CampaignActionKeys.Add("M1:matchday:1"); break;
                    case "Hold two corners": d.CityCapturedZones.Add("M1:CHURCH STREET"); break;
                    case "Beat three raids": for (int i = 0; i < 3; i++) d.CampaignActionKeys.Add("M1:repel:" + i); break;
                    case "Defend the HQ": d.HomeDefenceCompleted = true; break;
                    default: d.LearnedPatrol = d.LearnedGuard = d.LearnedSplitSelection = true; break;
                }
            }
            yield return NewCityPlayRunner.Until(() => Wp15LevelBanner.Showing, 12); yield return 2f; Shot("home_complete"); yield return 1f;
            if (!BattleManager.instance || !CityGameplay.HomeMode) { leaks++; Say("LEAK the player was taken away from Home"); }
        }

        static IEnumerator Run()
        {
            log.Clear(); errors.Clear(); last.Clear(); leaks = shots = taps = offNav = openFrames = wrongTries = 0; keepInput = InputSystem.settings.editorInputBehaviorInPlayMode; InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView; if (Mouse.current == null) InputSystem.AddDevice<Mouse>(); t0 = Time.realtimeSinceStartup;
            Application.logMessageReceived += OnLog;
            Wp15Ftue.QaPrefix = Qa; for (int i = 1; i <= 7; i++) Wp15Ftue.ResetProgress("hlevel" + i);
            PlayerProgression.EditorRealGates = true; PlayerProgression.UnlockAll = false; GuidedCityTutorial.EditorExerciseTutorial = true;
            var range = SessionState.GetString(LastKey, "1-5").Split('-'); int first = int.Parse(range[0]), end = int.Parse(range[range.Length - 1]);
            CityGameplay.HomeMode = true; NewCityHooligan.Begin(CityAreaId.A1_MarketStreet);
            yield return NewCityPlayRunner.Until(() => BattleManager.instance && BattleManager.instance.BattleActive && AgentSelectionManager.instance && CityGameplay.Instance, 200);
            t0 = Time.realtimeSinceStartup; Say("city running, level " + PlayerProgression.Level(PlayerProgression.Mode.Hooligan));
            string stage = null; float stageAt = 0f; bool shot = false; int tapsHere = 0; float shotAt = 0f; float idleSince = Time.realtimeSinceStartup;
            while (PlayerProgression.Level(PlayerProgression.Mode.Hooligan) <= end || Wp15LevelBanner.Showing)
            {
                if (PlayerProgression.Level(PlayerProgression.Mode.Hooligan) == 7 && Wp15Ftue.Current && Wp15Ftue.Current.Free) { yield return HomeGoals(); break; }
                float now = Time.realtimeSinceStartup; if (now - t0 > 330f) { Say("STOP time budget"); break; }
                Bodies();
                if (PlayerProgression.Level(PlayerProgression.Mode.Hooligan) <= 6 && !Wp15Ftue.Locked && ++openFrames < 6) Say("OPEN: a lesson is due but the game takes orders, stage " + stage);
                var intro = UnityEngine.Object.FindFirstObjectByType<Wp15StoryIntro>(); var banner = Wp15LevelBanner.Showing ? UnityEngine.Object.FindFirstObjectByType<Wp15LevelBanner>() : null;
                if (intro || banner)
                {
                    string s = intro ? "story" : "banner"; if (stage != s) { stage = s; stageAt = now; shot = false; }
                    if (!shot && now - stageAt > 1.6f) { shot = true; Shot(s); }
                    if (shot && now - stageAt > 2.2f)
                    {
                        var b = (intro ? intro.transform : banner.transform).GetComponentsInChildren<Wp15Button>().FirstOrDefault(x => x.name == "Btn_Next" || x.name == "Btn_Continue");
                        if (b) Say("tap " + Click(Centre((RectTransform)b.transform))); stageAt = now + 1f;
                    }
                    yield return .1f; continue;
                }
                var f = Wp15Ftue.Current; var step = f ? f.CurrentStep : null; var coach = f ? f.Coach : null;
                if (step == null || !coach || !coach.Canvas.gameObject.activeInHierarchy) { if (now - idleSince > 40f) { Say("STOP nothing on screen for 40 s"); Shot("stuck"); break; } yield return .1f; continue; }
                idleSince = now;
                string line = coach.BodyText ? coach.BodyText.text : ""; string st = f.name + " step " + (f.StepIndex + 1) + (f.Celebrating ? " done" : "") + " | " + step.Goal + " | " + line;
                if (st != stage) { stage = st; stageAt = now; shot = false; tapsHere = 0; shotAt = now; Say("STAGE " + st); }
                if (!coach.HasTarget)
                {   // watching: a shot every 2.5 s shows whether the camera follows and what the bodies do
                    if (now - shotAt > 2.5f) { shotAt = now; Shot("watch_" + f.StepIndex + "_L" + PlayerProgression.Level(PlayerProgression.Mode.Hooligan)); }
                    if (now - stageAt > 70f) { Say("STOP stuck at " + st); Shot("stuck"); break; }
                    yield return .1f; continue;
                }
                if (now - stageAt < 1.3f) { yield return .1f; continue; }
                if (!shot) { shot = true; Shot("tap_L" + PlayerProgression.Level(PlayerProgression.Mode.Hooligan) + "_" + (f.StepIndex + 1)); if (!f.Free) { Wrong(coach.TargetScreenRect); yield return WrongForReal(coach.TargetScreenRect); } stageAt = now; yield return .3f; continue; }
                if (SessionState.GetBool(Key + ".skip", false))
                {
                    var c2 = Centre((RectTransform)coach.SkipAllButton.transform); taps++; Say("real tap " + PathOf(Top(c2))); yield return Press(c2, c2); yield return 2.5f; Shot("skipped");
                    int lv = PlayerProgression.Level(PlayerProgression.Mode.Hooligan); bool gone = lv == 8 && !Wp15Ftue.Running && !Wp15Ftue.Locked; Say((gone ? "SKIP ok" : "LEAK skip failed") + ", level " + lv + ", running " + (Wp15Ftue.Current ? Wp15Ftue.Current.name : "none") + ", locked " + Wp15Ftue.Locked); if (!gone) leaks++; break;
                }
                if (!coach.HasTarget) continue;
                if (tapsHere >= 1)
                {   // 25 Dec: a tap that did nothing says who took it
                    var g = RtsGestureController.Instance; var at0 = coach.TargetScreenRect.center; string flags = "";
                    if (g) foreach (var n in new[] { "down", "dragged", "suppressed", "held" }) flags += n + "=" + typeof(RtsGestureController).GetField(n, System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)?.GetValue(g) + " ";
                    Say($"tap {tapsHere} did nothing: gesture {(g ? g.isActiveAndEnabled + " " + g.Mode : "none")} {flags}| world blocked {AgentSelectionManager.BlocksWorldTap()} | over UI {AgentSelectionManager.instance.IsPointerOverUI(at0)} | lets through {coach.LetsThrough(at0)} | mouse {Mouse.current.position.ReadValue():F0} for {at0:F0} | focus {Application.isFocused} | selected {AgentSelectionManager.instance.SelectedAgents.Count} | frame {Time.unscaledDeltaTime * 1000f:0} ms");
                }
                if (++tapsHere > 8) { Say("STOP 8 taps did nothing at " + st); Shot("stuck"); break; }
                { var at = coach.TargetScreenRect.center; taps++; Say("real tap " + PathOf(Top(at))); yield return Press(at, at); } yield return 1f;
            }
            Say("level now " + PlayerProgression.Level(PlayerProgression.Mode.Hooligan));
            if (!Wp15Ftue.Running) { yield return 3f; Shot("after"); yield return 1f; }
        }

        static void OnLog(string m, string trace, LogType type) { if ((type == LogType.Error || type == LogType.Exception) && errors.Count < 20) errors.Add(type + ": " + m.Split('\n')[0] + " @ " + (trace ?? "").Split('\n').FirstOrDefault(x => x.Contains("Assets/"))); }
        static void Finish(string error)
        {
            Application.logMessageReceived -= OnLog; Time.timeScale = 1f; InputSystem.settings.editorInputBehaviorInPlayMode = keepInput; Wp15Ftue.QaPrefix = null;
            GuidedCityTutorial.EditorExerciseTutorial = false; PlayerProgression.EditorRealGates = false; PlayerProgression.UnlockAll = true; SaveDataInLocal.EditorSaveOverride = null;
            int end = int.Parse(SessionState.GetString(LastKey, "1-5").Split('-').Last());
            var head = new List<string> { $"TUTORIAL PLAY  leaks {leaks} in {wrongTries} wrong taps/drags, open {openFrames}, taps {taps}, off-nav {offNav}, errors {errors.Count}, runner {(error ?? "ok")}  {DateTime.Now:s}", "Editor Play mode, isolated save, only the hand's target is tapped.", "" };
            File.WriteAllLines(Report, head.Concat(errors).Concat(log));
        }
    }
}
#endif
