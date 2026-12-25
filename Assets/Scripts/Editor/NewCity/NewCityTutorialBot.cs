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
        const string PoliceFile = "Artifacts/NewCity/tutorial-police-save.json";
        public const string Report = "Artifacts/NewCity/tutorial-play.txt", Shots = "Artifacts/NewCity/Captures/Tutorial/";
        static readonly NewCityPlayRunner runner;
        static readonly List<string> log = new List<string>(), errors = new List<string>();
        static int leaks, shots, taps, offNav, openFrames, wrongTries; static float t0; static InputSettings.EditorInputBehaviorInPlayMode keepInput;

        static NewCityTutorialBot()
        {
            runner = new NewCityPlayRunner(Key, Run, Finish) { TimeoutSeconds = 560 };
            if (SessionState.GetBool(Key, false)) { SaveDataInLocal.EditorSaveOverride = Path.GetFullPath(Save); PoliceSave.OverridePath = Path.GetFullPath(PoliceFile); }   // 25 Dec: the Police career has its own file and its own switch
        }

        public static bool Handles(string c) => c == "tutorial-play" || c.StartsWith("tutorial-play:");
        public static void Begin(string c)
        {
            SessionState.SetBool(Key + ".skip", c.EndsWith("skip")); if (c.EndsWith("skip")) c = "tutorial-play:1-1";   // presses "Skip tutorial" on the first step
            bool police = c.StartsWith("tutorial-play:police"); SessionState.SetBool(Key + ".police", police); if (police) c = "tutorial-play:menu" + (c.Length > 20 ? c.Substring(20) : "1-3");   // tutorial-play:police1-3 = menu, Play, Police, lessons 1-3
            bool menu = c.StartsWith("tutorial-play:menu"); SessionState.SetBool(Key + ".menu", menu); if (menu) c = "tutorial-play:" + (c.Length > 18 ? c.Substring(18) : "1-3");   // tutorial-play:menu1-3 = no save, through the main menu
            runner.StartScenePath = menu ? "Assets/Scenes/MainMenu.unity" : null;
            SessionState.SetString(LastKey, c.Contains(":") ? c.Substring(c.IndexOf(':') + 1) : "1-5");
            foreach (var p in new[] { Save, Save + ".police.json", Save + ".police.json.bak", PoliceFile }) if (File.Exists(p)) File.Delete(p);
            Directory.CreateDirectory(Shots); foreach (var f in Directory.GetFiles(Shots, "*.png")) File.Delete(f);
            SaveDataInLocal.EditorSaveOverride = Path.GetFullPath(Save);
            var range = SessionState.GetString(LastKey, "1-5").Split('-'); int first = int.Parse(range[0]);
            var d = new PlayerData { Money = 1000, Fans = 5, PlayerName = "QA", AcceptedPrivacyPolicy = true };
            RecoveryProgression.Begin(d);
            for (int i = 0; i < RecoveryProgression.StarterCrew; i++) d.RecruitedAgents.Add(new AgentData("Level Member " + (i + 1), i));
            PlayerProgression.Ensure(d); d.ProgHooligan = first;
            if (!menu) SaveDataInLocal.DataSave(d);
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

        /// <summary>The way a new player comes in: no save, main menu, a look at the Crew page and back, Play, Home.</summary>
        static IEnumerator FromMenu(params string[] words)
        {
            t0 = Time.realtimeSinceStartup;
            yield return NewCityPlayRunner.Until(() => UnityEngine.Object.FindFirstObjectByType<Wp15MainMenuScreen>(), 60); yield return 3f; Shot("menu"); yield return .4f;
            if (words.Length == 0) words = new[] { "Collect", "Claim", "Crew", "IconBtn_Back", "Play|Start", "Home" };
            foreach (var word in words)
            {
                Component b = null; float until = Time.realtimeSinceStartup + (word == "Collect" || word == "Claim" ? .5f : 6f);
                while (!(b = UnityEngine.Object.FindObjectsByType<Wp15Button>(FindObjectsSortMode.None).Cast<Component>().Concat(UnityEngine.Object.FindObjectsByType<UnityEngine.UI.Button>(FindObjectsSortMode.None)).FirstOrDefault(x => word.Split('|').Any(w => x.name.Equals(w, StringComparison.OrdinalIgnoreCase) || x.GetComponentsInChildren<TMPro.TMP_Text>().Any(t => t.text.StartsWith(w, StringComparison.OrdinalIgnoreCase)))
                    && Top(Centre((RectTransform)x.transform)) is GameObject g && g.transform.IsChildOf(x.transform))) && Time.realtimeSinceStartup < until) yield return .15f;
                if (!b) { Say("menu: no button " + word); if (word == "Play|Start" || word == "Home" || word == "Police") { leaks++; throw new Exception("menu: no button " + word); } continue; }
                var at = Centre((RectTransform)b.transform); Say("menu tap " + word); yield return Press(at, at); yield return 1.5f; Shot("menu_" + word.Split('|')[0]); yield return .3f;
            }
        }
        /// <summary>25 Dec: Police from the menu the way a new player plays it: only the hand's target is tapped. While officers work, the camera must keep them and
        /// their man in the picture, and nobody may stand behind a building.</summary>
        static IEnumerator Police(int first, int end)
        {
            if (PoliceSave.FilePath != Path.GetFullPath(PoliceFile)) { leaks++; Say("STOP the Police save is not isolated: " + PoliceSave.FilePath); yield break; }
            HooliganManager.NewCity.Police.PoliceLessons.Force = true; for (int i = 1; i <= 10; i++) Wp15Ftue.ResetProgress("plevel" + i);
            if (first > 1) { var c0 = HooliganManager.NewCity.Police.PoliceSave.Load(); c0.lesson = first - 1; HooliganManager.NewCity.Police.PoliceSave.Save(c0); }
            Say("police save " + HooliganManager.NewCity.Police.PoliceSave.FilePath);
            yield return FromMenu("Collect", "Claim", "Play|Start", "Police");
            yield return NewCityPlayRunner.Until(() => PoliceMode.Op && PoliceMode.Op.Teams.Count > 0 && Wp15Ftue.Running, 200);
            t0 = Time.realtimeSinceStartup; string stage = null; float vanShotAt = 0f, stageAt = 0f, shotAt = 0f, sampleAt = 0f, reportAt = -1f; bool shot = false; int tapsHere = 0, away = 0, behind = 0, looked = 0;
            while (Time.realtimeSinceStartup - t0 < 300f)
            {
                float now = Time.realtimeSinceStartup; var op = PoliceMode.Op; if (!op) { yield return .1f; continue; }
                int level = op.MissionNo - 100; var cam = Camera.main;
                if (op.Finished)
                {
                    if (reportAt < 0f) { reportAt = now; Say($"LESSON {level} finished, failed {op.Failed}, saved {HooliganManager.NewCity.Police.PoliceSave.Load().lesson}"); if (op.Failed) leaks++; }
                    if (now - reportAt < 2.5f) { yield return .1f; continue; }
                    Shot("report_L" + level); yield return .4f; if (level >= end) break;
                    var next = UnityEngine.Object.FindObjectsByType<Wp15Button>(FindObjectsSortMode.None).OrderByDescending(b => b.name.StartsWith("Btn_Next")).FirstOrDefault(b => b.name.StartsWith("Btn_Next") || b.name.StartsWith("Btn_Continue") || b.name.StartsWith("Btn_Retry")); if (!next) { leaks++; Say("LEAK the report has no Next button"); break; }
                    var c = Centre((RectTransform)next.transform); Say("real tap " + PathOf(Top(c))); yield return Press(c, c); yield return NewCityPlayRunner.Until(() => PoliceMode.Op && !PoliceMode.Op.Finished, 60); reportAt = -1f; stage = null; continue;
                }
                var intro = UnityEngine.Object.FindFirstObjectByType<Wp15StoryIntro>();
                if (intro)
                {
                    if (stage != "story") { stage = "story"; stageAt = now; shot = false; } if (!shot && now - stageAt > 1.6f) { shot = true; Shot("story"); }
                    if (now - stageAt > 2.2f) { var b = intro.GetComponentsInChildren<Wp15Button>().FirstOrDefault(x => x.name == "Btn_Next" || x.name == "Btn_Continue"); if (b) Say("tap " + Click(Centre((RectTransform)b.transform))); stageAt = now; shot = false; }
                    yield return .1f; continue;
                }
                var f = Wp15Ftue.Current; var step = f ? f.CurrentStep : null; var coach = f ? f.Coach : null; string line = coach && coach.BodyText ? coach.BodyText.text : "";
                string st = step == null ? "L" + level + " no guide" : f.name + " step " + (f.StepIndex + 1) + "/" + f.StepCount + (f.Celebrating ? " done" : "") + " | " + step.Goal + " | " + line;
                if (st != stage) { stage = st; stageAt = shotAt = now; shot = false; tapsHere = 0; Say("STAGE " + st); File.WriteAllLines(Report + ".live", log); }
                var man = PoliceScenarios.Stage?.Man; var chase = op.ChasePoint;
                if (man && man.Current == CrowdPerson.State.Escorted && now > vanShotAt && op.Vans.Any(v => v && !v.Gone && Vector3.Distance(v.transform.position, man.Position) < 11f))
                {   // the hand-over at the van, close together in time: the van, its open doors, the man stepping in
                    vanShotAt = now + .7f; var v = op.Vans.Where(x => x && !x.Gone).OrderBy(x => (x.transform.position - man.Position).sqrMagnitude).First();
                    int shown = v.GetComponentsInChildren<MeshRenderer>().Count(r => r.enabled && r.GetComponent<MeshFilter>() && r.GetComponent<MeshFilter>().sharedMesh && r.GetComponent<MeshFilter>().sharedMesh.vertexCount > 200);
                    if (shown == 0) { leaks++; Say("LEAK the van has no visible body"); }
                    Say($"   van {(v.Driving ? "driving" : "parked")} doors open {v.DoorsOpen} bodies shown {shown}"); Shot("van");
                }
                if (now > sampleAt && cam && chase.HasValue)
                {   // the running arrest: where are the officer and his man on the screen, and does a house stand in front of them
                    sampleAt = now + .5f; looked++; var v = cam.WorldToViewportPoint(chase.Value); bool inside = v.z > 0f && v.x > .12f && v.x < .88f && v.y > .12f && v.y < .88f; if (!inside && cam && !(PoliceOperation.Groups.Where(g => g).SelectMany(g => g.Members).Any(p => p && p.Current == CrowdPerson.State.InVan))) away++;   // the van has gone with him: the view belongs to the officers then
                   
                    bool seen = !man || PoliceOpenGround.Seen(man.Position); if (!seen) behind++;
                    Say($"   chase at {v.x:0.00},{v.y:0.00} seen {seen} man {(man ? man.Current + " " + man.Position.ToString("F0") : "-")}");
                }
                if (step == null || !coach || !coach.HasTarget)
                {
                    if (now - shotAt > 2.5f) { shotAt = now; Shot("watch_L" + level + "_" + (f ? f.StepIndex + 1 : 0)); }
                    if (now - stageAt > (level == 7 && !f ? 170f : 90f)) { leaks++; Say("STOP stuck at " + st); Shot("stuck"); break; } yield return .1f; continue;
                }
                if (now - stageAt < 1.3f) { yield return .1f; continue; }
                if (!shot)
                {
                    shot = true; CameraNear(step); var w = step.WorldTarget?.Invoke(); if (w.HasValue && step.Button == null && !PoliceOpenGround.Seen(w.Value)) { leaks++; Say("LEAK a building hides the place to tap " + w.Value); }
                    Shot("tap_L" + level + "_" + (f.StepIndex + 1)); Wrong(coach.TargetScreenRect); yield return .2f;
                }
                if (++tapsHere > 6) { leaks++; Say("STOP taps did nothing at " + st); Shot("stuck"); break; }
                { var at = coach.TargetScreenRect.center; Say("real tap " + PathOf(Top(at))); taps++; yield return Press(at, at); } yield return .8f;
            }
            if (away > 2 || behind > 2) leaks++; Say($"chase samples {looked}, off screen {away}, behind a building {behind}");
        }
        /// <summary>What stops the world camera and the world taps right now.</summary>
        static string Blockers()
        {
            var l = new List<string>(); var pan = CameraPanTouchOnly.Instance;
            void Add(string n, bool on) { if (on) l.Add(n); }
            Add("camera off", pan && !pan.enabled); Add("old tutorial", GuidedCityTutorial.BlocksInput); Add("settings", GameFeedback.SettingsInputBlocked); Add("time 0", Time.timeScale == 0f); Add("big map", LiveMiniMap.IsExpanded);
            Add("dispatch", PoliceCityMode.Instance && PoliceCityMode.Instance.IsDispatchOpen); Add("sheet", ModernCityHud.Instance && ModernCityHud.Instance.SheetOpen); Add("orders", ModernCityHud.Instance && ModernCityHud.Instance.OrdersOpen);
            Add("result", HooliganManager.UIKit.ResultModal.IsOpen); Add("popup", GamePopup.AnyOpen); Add("crew page", Wp15CrewScreen.IsUp); Add("recruit panel", !Wp15CrewScreen.IsUp && RecruitPackagePanel.AnyOpen); Add("recruit talk", RecruitDialogBox.AnyOpen);
            Add("mission panel", CityMissionHUD.MissionOpen); Add("development", CityDevelopmentSystem.Instance && CityDevelopmentSystem.Instance.IsOpen); Add("talk", NpcConversationUI.Instance && NpcConversationUI.Instance.IsConversationOpen);
            Add("board", CityOperationsSystem.Instance && CityOperationsSystem.Instance.IsBoardOpen); Add("business", CityBusinessSystem.Instance && CityBusinessSystem.Instance.IsOpen); Add("commerce", CityCommerceSystem.Instance && CityCommerceSystem.Instance.IsOpen);
            Add("strategy", MatchdayStrategySystem.Instance && MatchdayStrategySystem.Instance.IsOpen); Add("squad board", SquadBoard.Instance && SquadBoard.Instance.IsOpen);
            return l.Count == 0 ? "none" : string.Join(", ", l);
        }
        /// <summary>25 Dec: what is drawn between the camera and the target (a roof over the people is what the developer complained about).</summary>
        static string Hidden(Camera cam, Vector3 at)
        {
            var from = cam.transform.position; var to = at + Vector3.up * 1.2f; var dir = to - from; float len = dir.magnitude; var hits = new List<string>();
            foreach (var mf in UnityEngine.Object.FindObjectsByType<MeshFilter>(FindObjectsSortMode.None))
            {
                var r = mf.GetComponent<MeshRenderer>(); if (!r || !r.enabled || !mf.sharedMesh || !r.bounds.IntersectRay(new Ray(from, dir / len), out float d) || d > len - 1.5f || r.bounds.size.y < 1.5f) continue;
                var m = mf.sharedMesh; if (!m.isReadable) { hits.Add("?" + mf.name); continue; }
                var a = mf.transform.InverseTransformPoint(from); var b = mf.transform.InverseTransformPoint(to); var ray = new Ray(a, b - a); float max = (b - a).magnitude; var v = m.vertices; var tr = m.triangles; bool hit = false;
                for (int i = 0; i + 2 < tr.Length && !hit; i += 3)
                {
                    Vector3 p = v[tr[i]], e1 = v[tr[i + 1]] - p, e2 = v[tr[i + 2]] - p, h = Vector3.Cross(ray.direction, e2); float det = Vector3.Dot(e1, h); if (Mathf.Abs(det) < 1e-9f) continue;
                    float f = 1f / det; var s = a - p; float u = f * Vector3.Dot(s, h); if (u < 0f || u > 1f) continue; var q = Vector3.Cross(s, e1); float w = f * Vector3.Dot(ray.direction, q); if (w < 0f || u + w > 1f) continue;
                    float t = f * Vector3.Dot(e2, q); hit = t > .01f && t < max;
                }
                if (hit) { string n = mf.name; for (var x = mf.transform.parent; x && x.parent; x = x.parent) n = x.name + "/" + n; hits.Add(n + " at " + r.bounds.center.ToString("F0") + " size " + r.bounds.size.ToString("F0") + " scene " + mf.gameObject.scene.name); }
            }
            return $"at {at:F0} open ground {HooliganManager.NewCity.Police.PoliceOpenGround.Seen(at)}, drawn in front: {(hits.Count == 0 ? "nothing" : string.Join(", ", hits.Take(4)))}";
        }
        /// <summary>25 Dec: the lad to tap must be close enough to see: camera distance and its place on the screen, measured before every tap on the street.</summary>
        static void CameraNear(Wp15FtueStep step)
        {
            var cam = Camera.main; var t = step.WorldTarget?.Invoke(); if (!cam || !t.HasValue) return; float d = Vector3.Distance(cam.transform.position, t.Value); var v = cam.WorldToViewportPoint(t.Value);
            bool far = step.Zoom > 0f && d > step.Zoom * 1.4f; if (far) leaks++;
            Say($"{(far ? "LEAK camera too far" : "camera")} {d:0} m (step asks {step.Zoom:0}), fov {cam.fieldOfView:0}, {Hidden(cam, t.Value)}, target at {v.x:0.00},{v.y:0.00}, blockers: {Blockers()}");
        }

        static IEnumerator Run()
        {
            log.Clear(); errors.Clear(); last.Clear(); leaks = shots = taps = offNav = openFrames = wrongTries = 0; keepInput = InputSystem.settings.editorInputBehaviorInPlayMode; InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView; if (Mouse.current == null) InputSystem.AddDevice<Mouse>(); t0 = Time.realtimeSinceStartup;
            Application.logMessageReceived += OnLog;
            Wp15Ftue.QaPrefix = Qa; for (int i = 1; i <= 7; i++) Wp15Ftue.ResetProgress("hlevel" + i);
            PlayerProgression.EditorRealGates = true; PlayerProgression.UnlockAll = false; GuidedCityTutorial.EditorExerciseTutorial = true;
            var range = SessionState.GetString(LastKey, "1-5").Split('-'); int first = int.Parse(range[0]), end = int.Parse(range[range.Length - 1]);
            if (SessionState.GetBool(Key + ".police", false)) { yield return Police(first, end); yield break; }
            if (SessionState.GetBool(Key + ".menu", false)) yield return FromMenu(); else { CityGameplay.HomeMode = true; NewCityHooligan.Begin(CityAreaId.A1_MarketStreet); }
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
                if (!shot) { shot = true; CameraNear(step); Shot("tap_L" + PlayerProgression.Level(PlayerProgression.Mode.Hooligan) + "_" + (f.StepIndex + 1)); if (!f.Free) { Wrong(coach.TargetScreenRect); yield return WrongForReal(coach.TargetScreenRect); } stageAt = now; yield return .3f; continue; }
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
            GuidedCityTutorial.EditorExerciseTutorial = false; PlayerProgression.EditorRealGates = false; PlayerProgression.UnlockAll = true; SaveDataInLocal.EditorSaveOverride = null; PoliceSave.OverridePath = null; PoliceLessons.Force = null;
            int end = int.Parse(SessionState.GetString(LastKey, "1-5").Split('-').Last());
            var head = new List<string> { $"TUTORIAL PLAY  leaks {leaks} in {wrongTries} wrong taps/drags, open {openFrames}, taps {taps}, off-nav {offNav}, errors {errors.Count}, runner {(error ?? "ok")}  {DateTime.Now:s}", "Editor Play mode, isolated save, only the hand's target is tapped.", "" };
            File.WriteAllLines(Report, head.Concat(errors).Concat(log));
        }
    }
}
#endif
