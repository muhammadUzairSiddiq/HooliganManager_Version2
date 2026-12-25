#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using HooliganManager.NewCity.Police;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;

namespace HooliganManager.NewCity.EditorTools
{
    /// <summary>
    /// WP10 Play-mode playtest (bridge "wp10-a1" .. "wp10-a4"): isolated police save, Police mode on one area through
    /// <see cref="PoliceMode.Run"/>, a scripted "good commander" that plays through the real tap path (HUD.Tap on
    /// screen points, task and context buttons), PASS/FAIL checks for design steps P1-P13, and game-camera captures with
    /// the HUD. Report: Artifacts/NewCity/Police/wp10-&lt;area&gt;.txt. Editor evidence only, no device claim.
    /// </summary>
    [InitializeOnLoad]
    public static class NewCityPolicePlaytest
    {
        public const string Folder = "Artifacts/NewCity/Police/";
        const string SavePath = Folder + "wp10-save.json";
        static readonly NewCityPlayRunner runner;
        static readonly List<string> lines = new List<string>();
        static readonly List<string> errors = new List<string>();
        static CityAreaId target { get => (CityAreaId)SessionState.GetInt("HM.NewCityPolicePlaytest.area", (int)CityAreaId.A3_CivicSquare); set => SessionState.SetInt("HM.NewCityPolicePlaytest.area", (int)value); }
        static string Tag => target == CityAreaId.A1_MarketStreet ? "a1" : target == CityAreaId.A2_StadiumQuarter ? "a2" : target == CityAreaId.A4_RailwayStationYard ? "a4" : "a3";
        static string Report => Folder + "wp10-" + Tag + ".txt";
        static int pass, fail;

        static NewCityPolicePlaytest()
        {
            runner = new NewCityPlayRunner("HM.NewCityPolicePlaytest", Run, error =>
            {
                Application.logMessageReceived -= Log;
                Time.timeScale = 1f; Time.captureFramerate = 0; HooliganManager.NewCity.Police.SimRandom.Deterministic = false;   // restore free-running frame time
                if (error != null) { lines.Add("ERROR " + error); fail++; }
                lines.Insert(1, $"RESULT {pass} PASS / {fail} FAIL, console errors {errors.Count}");
                if (errors.Count > 0) { lines.Add("console errors:"); lines.AddRange(errors.Select(e => "  " + e)); }
                File.WriteAllLines(Report, lines);
                PoliceSave.OverridePath = null; PoliceLessons.Force = null;
            }) { TimeoutSeconds = 900 };
        }

        public static void Begin(CityAreaId id)
        {
            Directory.CreateDirectory(Folder + "Captures");
            target = id;
            File.WriteAllText(Report, "RUNNING " + DateTime.Now.ToString("s"));
            runner.Begin();
        }

        static void Log(string msg, string trace, LogType type)
        {
            if ((type == LogType.Error || type == LogType.Exception) && errors.Count < 40)
                errors.Add(type + ": " + msg.Split('\n')[0] + " | " + (trace ?? "").Split('\n').FirstOrDefault());
        }

        // state names read from the controller asset: an Animator on a hidden body (suspect loaded in the van) answers HasState false
        static HashSet<string> StateNames(RuntimeAnimatorController rac) { var ac = rac as UnityEditor.Animations.AnimatorController; return ac ? new HashSet<string>(ac.layers.SelectMany(l => l.stateMachine.states).Select(s => s.state.name)) : new HashSet<string>(); }
        static readonly string[] PoliceArrestStates = { "Arrest_Grab", "Arrest_Takedown", "Arrest_Cuff", "Arrest_Stand", "Arrest_Escort", "Arrest_Van" };
        /// <summary>23 Dec (developer saw officers and a van on roofs): no officer, dog or van may stand more than 1.5 m above the street.</summary>
        static void RoofCheck(string when)
        {
            float max = -99f; string who = "";
            foreach (var t in Op.Teams) if (t) foreach (var o in t.Officers.Concat(t.Dogs)) if (o && o.transform.position.y > max) { max = o.transform.position.y; who = t.CallSign; }
            foreach (var v in Op.Vans) if (v && !v.Gone && v.transform.position.y > max) { max = v.transform.position.y; who = v.Name; }
            Check(max <= HooliganManager.NewCity.Police.PoliceMode.StreetY + HooliganManager.NewCity.Police.PoliceMode.MaxAboveStreet, $"P2b no unit above the street {when} (highest y {max:0.0} m, {who})");
        }
        static void Check(bool ok, string label) { lines.Add((ok ? "PASS " : "FAIL ") + label); if (ok) pass++; else fail++; }
        static void Info(string s) => lines.Add("     " + s);

        /// <summary>Diagnostic logs the game appends to on its own (DevLog hm-log*.txt, PerfFrameLog perf-frames.txt, MobileLifecycle startup-time.txt): not saves, so they never count as a changed save.</summary>
        static bool IsDiagnosticLog(string f) { var n = Path.GetFileName(f); return n.StartsWith("hm-log") || n == "perf-frames.txt" || n == "startup-time.txt"; }

        static string HashDir(string dir)
        {
            if (!Directory.Exists(dir)) return "none";
            using (var md5 = MD5.Create())
            {
                var parts = Directory.GetFiles(dir, "*", SearchOption.AllDirectories).Where(f => !f.EndsWith(".log") && !f.Contains("Unity") && !IsDiagnosticLog(f)).OrderBy(f => f)
                    .Select(f => { try { return f + ":" + BitConverter.ToString(md5.ComputeHash(File.ReadAllBytes(f))); } catch { return f + ":locked"; } });
                return BitConverter.ToString(md5.ComputeHash(System.Text.Encoding.UTF8.GetBytes(string.Join("|", parts)))).Replace("-", "").Substring(0, 16);
            }
        }

        // ------------------------------------------------------------------ tap helpers (the real input path)

        static PoliceOperation Op => PoliceMode.Op;
        static PoliceHud Hud => PoliceMode.Hud;
        static int orders;
        static int lastShotDc, maxShotDc;

        static void Look(Vector3 p, float distance = -1)
        {
            var rig = CityCameraRig.Instance; if (!rig) return;
            if (distance > 0) rig.SetDistance(distance, true);
            rig.FocusOn(p, true); rig.ApplyPose();
            NewCityHooligan.RefreshDisplayScale();
        }

        static void TapWorld(Vector3 p, float up = .9f)
        {
            Look(p);
            Hud.Tap(Hud.ScreenOf(p + Vector3.up * up * NewCityHooligan.DisplayScale));
        }

        static PoliceTeam TeamOf(string letter) => Op.Teams.FirstOrDefault(t => t && t.Letter == letter);

        static bool Select(string letter)
        {
            var t = TeamOf(letter); if (!t) return false;
            if (Op.Selected == t) return true;
            if (Op.Selected) Op.Deselect();
            var o = t.Officers.FirstOrDefault(x => x && !t.Busy.Contains(x)) ?? t.Officers.FirstOrDefault(x => x);
            if (o) TapWorld(o.transform.position);
            if (Op.Selected != t) { Info($"tap on {t.CallSign} picked {Hud.LastPick}; selecting from the team card"); Op.SelectTeam(t); }
            return Op.Selected == t;
        }

        /// <summary>23 Dec: literals in Policy() are area-local design coordinates; the streamed areas are shifted in the world.</summary>
        static Vector3 Loc(float x, float z) { var a = HooliganManager.NewCity.CityArea.Current; var c = a ? a.GroundRect.center : Vector2.zero; return new Vector3(x + c.x, 0, z + c.y); }
        static void Task(string letter, TeamTask task, Vector3 ground)
        {
            if (!Select(letter)) return;
            Hud.TaskTap(task);
            TapWorld(ground, 0f);
            Info($"{Op.Clock} {letter} {task} at {ground.x:0},{ground.z:0} -> {Hud.LastPick}; toast '{Op.ToastText}'");
        }

        static void TapPerson(CrowdPerson p, string action)
        {
            if (!p) return;
            if (Op.Selected) Op.Deselect();
            TapWorld(p.Position);
            if (Op.Ctx != PoliceOperation.Context.Person || Op.CtxPerson != p) { Info($"tap on {p.Nickname ?? p.name} picked {Hud.LastPick}; using the person directly"); Op.TapPerson(p); }
            Hud.ContextTap(action == "ARREST" ? 0 : action == "TALK" ? 1 : 2);
            Info($"{Op.Clock} {action} {p.Nickname ?? p.name} ({p.Mood}); toast '{Op.ToastText}'");
        }

        static void TapGroup(CrowdGroup g, TeamTask task)
        {
            if (!g) return;
            if (Op.Selected) Op.Deselect();
            TapWorld(g.Centre, 2.6f);
            if (Op.Ctx != PoliceOperation.Context.Group || Op.CtxGroup != g) { Info($"tap on tag {g.Title} picked {Hud.LastPick}; using the group directly"); Op.TapGroup(g); }
            Hud.ContextTap(task == TeamTask.Separate ? 0 : task == TeamTask.Escort ? 1 : 2);
            Info($"{Op.Clock} group {g.Title} {task}; toast '{Op.ToastText}'");
        }

        static void SendMarker(string text)
        {
            var m = Op.Markers.FirstOrDefault(x => x.Text == text && !x.Done);
            if (m == null) { Info("no marker " + text); return; }
            if (Op.Selected) Op.Deselect();
            TapWorld(m.Position, 2.8f);
            if (Op.Ctx != PoliceOperation.Context.Marker) { Info($"tap on marker {text} picked {Hud.LastPick}; using the marker directly"); Op.TapMarker(m); }
            Hud.ContextTap(0);
            Info($"{Op.Clock} SEND to {text}; toast '{Op.ToastText}'");
        }

        static CrowdGroup Group(string title) => PoliceOperation.Groups.FirstOrDefault(g => g && g.Title == title);

        static IEnumerator Shot(string name, Vector3 focus, float distance = 58f)
        {
            var rig = CityCameraRig.Instance; if (!rig) yield break;
            Look(focus, distance);
            if (Hud) Hud.ForCapture(rig.Camera, true);   // 20 Dec: HUD in the camera before the wait, so TAA history has it (no ghosted text)
            yield return .15f; Look(focus, distance);   // 19 Dec: let a game-view frame render so the stats below are this view's (they were the previous frame's)
            string stats = $"{UnityStats.triangles / 1000}k tris, {UnityStatsCompat.Batches} batches, {UnityStats.drawCalls} draw calls"; lastShotDc = UnityStats.drawCalls; maxShotDc = Mathf.Max(maxShotDc, lastShotDc);
            var path = $"{Folder}Captures/WP10_{Tag.ToUpperInvariant()}_{name}_2400x1080.png";
            var urpCam = rig.Camera.GetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
            if (urpCam) urpCam.resetHistory = true;   // 20 Dec: the capture is a different size from the game view; stale TAA history smeared the HUD text
            NewCityPlayRunner.Capture(rig.Camera, path, 2400, 1080);   // 23 Dec: 2400x1080 = the game-view aspect the HUD is laid out for (at 1672x941 the HUD was cut off left and right)
            if (Hud) Hud.ForCapture(rig.Camera, false);
            Info($"shot {path} at {Op?.Clock}: {stats} (game view, HUD on)");
        }

        /// <summary>19 Dec budget: where the Police-mode draw calls go at the default view (each part switched off in turn).</summary>
        /// <summary>P20 (20 Dec): no old character anywhere in the scene. Every skinned person comes from the WP6b
        /// folder (animals: the WP6 horse and the police dog); every instanced crowd pose and every impostor atlas is a
        /// WP6b bake.</summary>
        public static IEnumerator OldCharacterCheck(string when)
        {
            var bad = OldCharacters(out int people, out int poses);
            Check(bad.Count == 0, $"P20 no old character {when}: {people} skinned people + {poses} crowd pose sets are WP6b{(bad.Count == 0 ? "" : "; OLD: " + string.Join(", ", bad.Take(10)) + (bad.Count > 10 ? $" (+{bad.Count - 10})" : ""))}");
            yield break;
        }

        public static List<string> OldCharacters(out int people, out int poses)
        {
            var bad = new SortedSet<string>(); people = 0; poses = 0;
            foreach (var s in UnityEngine.Object.FindObjectsByType<SkinnedMeshRenderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (!s.sharedMesh) continue;
                var path = AssetDatabase.GetAssetPath(s.sharedMesh);
                if (path.EndsWith("Police_Horse.fbx") || path.EndsWith("Police_Dog.fbx")) continue;
                people++;
                if (!path.Contains("/Characters/WP6b/")) bad.Add($"{s.transform.root.name}/{s.name} ({Path.GetFileName(path)})");
            }
            foreach (var c in UnityEngine.Object.FindObjectsByType<HooliganManager.NewCity.CityCrowd>(FindObjectsSortMode.None))
            {
                if (c.kitLibraries != null)
                    foreach (var lib in c.kitLibraries.Where(l => l))
                    {
                        poses++;
                        if (!lib.name.StartsWith("WP6b_")) bad.Add($"crowd library {lib.name}");
                        foreach (var v in lib.variants) if (!v.name.StartsWith("WP6b_") && !v.name.StartsWith("Police_Horse_Mounted")) bad.Add($"crowd pose {v.name}");
                    }
                int kits = System.Enum.GetValues(typeof(HooliganManager.NewCity.CityCrowd.Kit)).Length;
                for (int k = 0; k < kits; k++) if (c.kitLibraries == null || k >= c.kitLibraries.Length || !c.kitLibraries[k]) bad.Add($"crowd kit {(HooliganManager.NewCity.CityCrowd.Kit)k} falls back to the old pose library");
                if (c.kitImpostors != null) foreach (var m in c.kitImpostors.Where(m => m)) if (!m.name.Contains("WP6b")) bad.Add($"impostor {m.name}");
            }
            return bad.ToList();
        }

        static IEnumerator Breakdown()
        {
            var parts = new List<string>();
            string Probe(string label) => $"{label}: {UnityStats.drawCalls} dc / {UnityStats.triangles / 1000}k";
            yield return .2f; parts.Add(Probe("all"));
            var all = UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None).Where(r => r.enabled && r.gameObject.activeInHierarchy).ToList();
            var ui = all.Where(r => r.GetComponentInParent<HooliganManager.NewCity.UI.WorldUIElement>()).ToList();
            var vans = all.Where(r => r.GetComponentInParent<PoliceVanUnit>()).Except(ui).ToList();
            var people = all.Where(r => r is SkinnedMeshRenderer).Except(ui).Except(vans).ToList();
            var police = all.Where(r => Op && r.transform.IsChildOf(Op.transform)).Except(ui).Except(vans).Except(people).ToList();
            foreach (var (label, set) in new[] { ("no world UI", ui), ("no live vans", vans), ("no characters (skinned)", people), ("no other Police-mode renderers", police) })
            {
                foreach (var r in set) if (r) r.enabled = false;
                yield return .2f; parts.Add(Probe(label) + $" ({set.Count} renderers)");
                foreach (var r in set) if (r) r.enabled = true;
            }
            var casting = people.Where(r => r && r.shadowCastingMode != UnityEngine.Rendering.ShadowCastingMode.Off).ToList();
            foreach (var r in casting) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            yield return .2f; parts.Add(Probe("characters cast no shadow") + $" ({casting.Count} casters)");
            foreach (var r in casting) if (r) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            // 20 Dec: the rest of the frame (HUD canvas, ambient crowd and traffic, city shadows, dressing groups)
            var hudCanvas = Hud ? Hud.GetComponentInChildren<Canvas>(true) : null;
            if (hudCanvas) { hudCanvas.enabled = false; yield return .2f; parts.Add(Probe("no HUD canvas")); hudCanvas.enabled = true; }
            foreach (var c in UnityEngine.Object.FindObjectsByType<CityCrowd>(FindObjectsSortMode.None)) { c.enabled = false; }
            yield return .2f; parts.Add(Probe("no ambient CityCrowd"));
            foreach (var c in UnityEngine.Object.FindObjectsByType<CityCrowd>(FindObjectsInactive.Include, FindObjectsSortMode.None)) c.enabled = true;
            var urp = UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline as UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset;
            if (urp) { float sd = urp.shadowDistance; urp.shadowDistance = 0; yield return .2f; parts.Add(Probe("no shadows at all")); urp.shadowDistance = sd; }
            var ao = Resources.FindObjectsOfTypeAll<UnityEngine.Rendering.Universal.ScriptableRendererFeature>().Where(x => x && x.isActive && x.GetType().Name.Contains("AmbientOcclusion")).ToList();
            foreach (var x in ao) x.SetActive(false); yield return .2f; parts.Add(Probe($"no SSAO ({ao.Count})")); foreach (var x in ao) x.SetActive(true);
            NewCityOutlines.Enabled = false; yield return .8f; parts.Add(Probe("no passer-by outlines")); NewCityOutlines.Enabled = true;
            var area = UnityEngine.Object.FindObjectsByType<CityArea>(FindObjectsSortMode.None).FirstOrDefault(a => a.Id == target);
            if (area)
                foreach (var name in new[] { "Traffic (moving, visual only)", "Dusk light pools", "Signs", "Props", "Vehicles", "Trees", "Crowds" })
                {
                    var g = area.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == name);
                    if (!g || !g.gameObject.activeSelf) continue;
                    g.gameObject.SetActive(false); yield return .2f; parts.Add(Probe("no " + name)); g.gameObject.SetActive(true);
                }
            Info("budget breakdown at the default view: " + string.Join("; ", parts));
        }

        // ------------------------------------------------------------------ the run

        static IEnumerator Run()
        {
            lines.Clear(); errors.Clear(); pass = fail = 0; orders = 0; lastShotDc = maxShotDc = 0;
            lines.Add($"WP10 POLICE PLAYTEST {Tag.ToUpperInvariant()} {DateTime.Now:yyyy-MM-dd HH:mm:ss}  (editor Play mode, High tier, isolated police save, captureFramerate 30; no device claim)");
            Application.logMessageReceived += Log;
            Time.captureFramerate = 30;   // deterministic sim: every frame advances 1/30 s of game time (x timeScale), independent of editor frame rate
            HooliganManager.NewCity.Police.SimRandom.Deterministic = true; HooliganManager.NewCity.Police.SimRandom.Begin(1009 + (int)target);   // the Police AI rolls the same numbers every run
            string persistentBefore = HashDir(Application.persistentDataPath);

            // P1: save round trip on the isolated file; nothing else written
            Directory.CreateDirectory(Folder);
            PoliceSave.OverridePath = Path.GetFullPath(SavePath);
            PoliceLessons.Force = false; PoliceLessons.Replaying = false;   // 24 Dec: an old forced-on state can never leak into the scenario runs
            if (File.Exists(SavePath)) File.Delete(SavePath);
            var career = PoliceCareer.NewCareer(); career.xp = 123; career.cellsUsed = 1;
            PoliceSave.Save(career);
            var back = PoliceSave.Load();
            Check(JsonUtility.ToJson(back) == JsonUtility.ToJson(career), "P1 police save round trip equals the input (" + SavePath + ")");
            File.Delete(SavePath);

            yield return NewCityPlayRunner.Until(() => AreaLoader.Instance && CityCameraRig.Instance, 60);
            yield return NewCityPlayRunner.Until(() => !AreaLoader.Instance.IsLoading && AreaLoader.Instance.CurrentArea, 120);
            PoliceMode.Run(target);
            yield return NewCityPlayRunner.Until(() => PoliceMode.Op && PoliceMode.Hud && PoliceMode.Op.Teams.Count > 0 && AreaLoader.Instance.CurrentArea && AreaLoader.Instance.CurrentArea.Id == target && !AreaLoader.Instance.IsLoading, 180);
            if (PoliceMode.LastError != null) throw new Exception(PoliceMode.LastError);
            if (!Op) throw new Exception("Police mode did not start on " + target);
            yield return 2f;
            Op.OnOrder += (t, task) => orders++;

            // P17 (20 Dec): the operation opens on the briefing card with the clock held; DEPLOY starts it
            Check(Hud.BriefingShown && Op.Stage == PoliceOperation.Phase.Briefing && Hud.BriefingText.Contains("OBJECTIVE") && Hud.BriefingText.Contains("ON DUTY"), $"P17 briefing card first (objectives, force on duty, intel): {Op.Briefing.Count} lines");
            yield return Shot("briefing", Op.Teams[0].Centre, CityCameraRig.Design.Default);
            float held = Op.Minute; yield return 1.5f;
            Check(Op.Minute == held && Op.Stage == PoliceOperation.Phase.Briefing, $"P17 clock held at {Op.Clock} during the briefing");
            Hud.DeployTap();
            Check(Op.Stage == PoliceOperation.Phase.Deployment && !Hud.BriefingShown, "P17 DEPLOY closes the card and starts the clock (deployment)");

            // P2: force, looks, NavMesh, vans
            var teams = Op.Teams;
            var expected = target == CityAreaId.A1_MarketStreet ? new[] { "A", "B" } : new[] { "A", "B", "C", "M", "K9" };
            Check(expected.All(l => TeamOf(l)), $"P2 teams present: {string.Join(", ", teams.Select(t => $"{t.Letter} {t.Unit} {t.Strength}"))}");
            bool looks = teams.All(t => t.Officers.All(o => o && o.Anim && o.Anim.runtimeAnimatorController && (t.Unit == UnitType.Mounted ? o.Anim.runtimeAnimatorController.name == "AC_Horse" && o.Rider : o.Anim.runtimeAnimatorController.name == "AC_Police")));
            string Look(PoliceBody o) { var s = (o.Rider ? o.Rider.gameObject : o.Model.gameObject).GetComponentInChildren<SkinnedMeshRenderer>(true); return s && s.sharedMesh ? System.IO.Path.GetFileNameWithoutExtension(UnityEditor.AssetDatabase.GetAssetPath(s.sharedMesh)) : "none"; }
            var officerLooks = teams.SelectMany(t => t.Officers.Where(o => o).Select(o => (t.Unit, look: Look(o)))).ToList();
            looks &= officerLooks.All(x => x.look == (x.Unit == UnitType.Riot ? "WP6b_Police_Riot" : x.Unit == UnitType.Dog ? "WP6b_Police_Handler" : x.Unit == UnitType.Mounted ? "WP6b_Police_Mounted" : "WP6b_Police_Foot"));
            Check(looks, $"P2 every officer has his WP6b look (riot Police_Riot, handlers Police_Handler, foot Police_Foot, riders Police_Mounted; AC_Police, mounted AC_Horse + AC_Rider): {string.Join(", ", officerLooks.GroupBy(x => x.Unit + " " + x.look).Select(g => g.Key + " x" + g.Count()))}");
            yield return OldCharacterCheck("at the start");
            var dogs = teams.SelectMany(t => t.Dogs).ToList();
            if (expected.Contains("K9")) Check(dogs.Count == 2 && dogs.All(d => d && d.Dog), $"P2 two police dogs from Police_Dog.fbx animate with the Playables mixer ({dogs.Count(d => d && d.Dog)}/2)");
            Check(teams.All(t => t.Officers.All(o => o && o.Agent.isOnNavMesh)), "P2 all officers on the NavMesh");
            RoofCheck("at deployment");
            Check(Op.Vans.Count > 0, $"P2 vans live: {string.Join(", ", Op.Vans.Select(v => v.Name + (v.Adopted ? " (adopted from the dressing)" : " (driven in)") + $" at {v.transform.position.x:0},{v.transform.position.z:0}"))}");
            Check(PoliceOperation.Groups.Count > 0 || target == CityAreaId.A4_RailwayStationYard || target == CityAreaId.A1_MarketStreet, $"P4 crowd groups at start: {string.Join(", ", PoliceOperation.Groups.Select(g => g.Title + " " + g.LiveCount))}");
            yield return Shot("start_force", teams[0].Centre, 46f);
            yield return Shot("start_default", teams[0].Centre, CityCameraRig.Design.Default);
            NewCityPerf.Begin("police-" + target); while (NewCityPerf.Running) yield return null;   // 19 Dec lag report: 300-frame CPU sample at the default view
            var budget = Op.GetComponent<PoliceRenderBudget>(); var batcher = Op.GetComponent<WorldUIBatcher>();
            RoofCheck("after the first minutes");
            Check(lastShotDc <= 250, $"P19 Police view at the default zoom under 250 draw calls: {lastShotDc} (live meshes shadowed {budget?.Shadowed}, blob shadows {budget?.Blobs}, baked-pose crowd {budget?.Proxies}, world UI {batcher?.Pieces} pieces in {batcher?.Draws} draws; live because: {budget?.Reasons})");
            if (File.Exists(NewCityFrameList.Flag)) { yield return NewCityFrameList.Dump(target.ToString()); yield break; }
            yield return Breakdown();

            // P22 (19 Dec developer rule): the old city screen UI panels in Police mode, bound to the operation
            var scr = Hud.ScreenHud;
            yield return 1f;
            Check(scr && scr.PanelNames.Length == 7 && scr.TeamRows == teams.Count && scr.MinimapReady && scr.Caption.Contains(Op.Title) && !GameObject.Find("Operation card"),
                $"P22 old screen UI: panels {(scr ? string.Join(", ", scr.PanelNames) : "none")} (top, objectives rail, EVENT FEED, coach, transport, crew panel {scr?.TeamRows}/{teams.Count} teams, minimap {(scr && scr.MinimapReady ? "area map rendered" : "NOT READY")}); caption {scr?.Caption}; the WP10 operation card / team cards hidden");
            // P23 (19 Dec developer feedback): the mounted unit at 50% and animated whenever it moves
            var horses = teams.Where(t => t.Unit == UnitType.Mounted).SelectMany(t => t.Officers).Where(o => o && o.Rider).ToList();
            if (horses.Count > 0)
            {
                var footRef = teams.Where(t => t.Unit == UnitType.Foot || t.Unit == UnitType.Riot).SelectMany(t => t.Officers).FirstOrDefault(o => o && o.Model);
                float ratio(PoliceBody h) => HooliganManager.NewCity.CharacterSizing.Height(h.Model.gameObject) / Mathf.Max(.01f, NewCityHooligan.DisplayScale);   // 24 Dec: real height in metres (display scale divided out)
                float want = HooliganManager.NewCity.CharacterSizing.MountedHeight;
                Check(horses.All(h => Mathf.Abs(ratio(h) - want) < want * .06f && h.Rider.transform.IsChildOf(h.Model) && h.Anim.cullingMode == AnimatorCullingMode.AlwaysAnimate),
                    $"P23 mounted unit real size (horse + rider {ratio(horses[0]):0.00} m = {want:0.00} m), rider seated under the horse, horse + rider always animate; foot ring radius .9");
            }
            // P3: input — a tap on an officer selects his team; a task + a world tap orders it
            var first = teams[0];
            Op.Deselect();
            TapWorld(first.Officers[0].transform.position);
            Check(Op.Selected == first, $"P3 tap on an officer selects his team ({Hud.LastPick})");
            Op.Deselect();

            int cast = teams.Sum(t => t.Strength) + PoliceOperation.Groups.Sum(g => g.LiveCount);
            Time.timeScale = 3f;
            float lastMinute = -1;
            bool shotLine = false, shotCuff = false, shotVan = false, shotBeat = false, shotTrain = false; bool shotMounted = false;
            var horseMoving = new List<(float speed, string clip, float t, float riderSpeed)>(); var horseStill = new List<string>();
            int pairSamples = 0, pairStateMiss = 0; float pairOffsetMax = 0f; var handGaps = new List<float>(); var pairMissed = new Dictionary<PoliceBody, float>(); string pairMissWhat = "";
            var walkAt = new Dictionary<CrowdPerson, float>(); var vanAt = new Dictionary<CrowdPerson, float>();   // van timing per arrest (game seconds)
            var done = new HashSet<string>();
            bool Once(string key) => done.Add(key);
            while (!Op.Finished)
            {
                foreach (var g in PoliceOperation.Groups) foreach (var cp in g.Members)
                {
                    if (!cp) continue;
                    if (!walkAt.ContainsKey(cp) && cp.Chain.Contains("6 walk")) walkAt[cp] = Time.time;
                    if (!vanAt.ContainsKey(cp) && cp.Chain.Contains("7 van")) vanAt[cp] = Time.time;
                }
                foreach (var cp in walkAt.Keys)   // a loaded prisoner leaves the crowd groups (InVan, inactive): keep timing everyone seen walking
                {
                    if (cp && !vanAt.ContainsKey(cp) && cp.Chain.Contains("7 van")) vanAt[cp] = Time.time;
                }
                float m = Op.Minute;
                if (m != lastMinute)
                {
                    lastMinute = m;
                    try { Policy(m, Once); } catch (Exception e) { Info("policy error " + e.Message); }
                }
                // captures of the beats as they happen
                var line = PoliceOperation.Lines.FirstOrDefault(l => l && l.Formed);
                if (!shotLine && line && line.BarriersPlanted > 0) { shotLine = true; yield return Shot("line_formed", line.Centre, 40f); }
                var cuffing = PoliceOperation.Groups.SelectMany(g => g.Members).FirstOrDefault(p => p && p.Chain.Contains("4 cuff") && !p.Chain.Contains("5 up"));
                if (!shotCuff && cuffing) { shotCuff = true; yield return Shot("arrest_cuff", cuffing.Position, 34f); }
                var vanOpen = Op.Vans.FirstOrDefault(v => v && v.DoorsOpen);
                if (!shotVan && vanOpen) { shotVan = true; yield return Shot("van_doors", vanOpen.transform.position, 34f); }
                if (!shotBeat && Op.ObjectiveArrowText != null && Op.Markers.Count > 0) { shotBeat = true; yield return Shot("beat_marker", Op.Markers[0].Position, 50f); }
                var train = UnityEngine.Object.FindFirstObjectByType<PoliceTrain>();
                if (!shotTrain && train && train.Stopped) { shotTrain = true; yield return Shot("train_platform", new Vector3(-6, 0, 22), 58f); }
                foreach (var h in horses) if (h && h.Anim && Time.frameCount % 15 == 0)
                    {
                        float sp = h.Speed; var st = h.Anim.GetCurrentAnimatorStateInfo(0);
                        if (sp > 1f) horseMoving.Add((sp, h.LocoClip, st.normalizedTime, h.Rider ? h.Rider.speed : 0f));
                        else horseStill.Add(h.LocoClip);
                    }
                if (Time.frameCount % 3 == 0)
                    foreach (var o in Op.Teams.SelectMany(t => t.Officers).Where(o => o && o.Paired && o.Anim))
                    {
                        var heldP = PoliceOperation.Groups.SelectMany(g => g.Members).FirstOrDefault(m => m && m.Body && m.Body == o.Partner);
                        if (!heldP) continue;
                        var st = o.Anim.GetCurrentAnimatorStateInfo(0); var ss = heldP.Body.Anim.GetCurrentAnimatorStateInfo(0);
                        if (o.Anim.IsInTransition(0) || heldP.Body.Anim.IsInTransition(0)) continue;
                        string name = PoliceArrestStates.FirstOrDefault(n => st.IsName(n));
                        if (name == null) continue;
                        pairSamples++;
                        if (!ss.IsName(name)) { if (!pairMissed.TryGetValue(o, out var since)) pairMissed[o] = Time.time; else if (Time.time - since > .5f) { pairStateMiss++; pairMissWhat = $"{o.name}: officer {name}, suspect {heldP.Body.Anim.GetCurrentAnimatorClipInfo(0).FirstOrDefault().clip?.name}"; pairMissed[o] = Time.time; } }   // the two animators switch on different frames; a difference only counts if it lasts over half a second
                        else pairMissed.Remove(o);
                        var want = heldP.transform.position + heldP.transform.rotation * new Vector3(.42f, 0, -.20f);
                        pairOffsetMax = Mathf.Max(pairOffsetMax, Vector3.Distance(o.transform.position, want), Quaternion.Angle(o.transform.rotation, heldP.transform.rotation) > 2f ? 1f : 0f);
                        if (o.HandGapSamples > 0) { handGaps.Add(o.HandGapPeak); o.ResetHandGap(); }   // peak of every frame since the last sample, bone vs bone in LateUpdate (all animators done)
                    }
                var walker = horses.FirstOrDefault(h => h && h.Speed > 1f);
                if (!shotMounted && walker) { shotMounted = true; yield return Shot("mounted_walk", walker.transform.position, 30f); }
                if (Time.frameCount % 30 == 0) cast = Mathf.Max(cast, Op.Teams.Sum(t => t.Strength) + PoliceOperation.Groups.Sum(g => g.LiveCount));
                yield return null;
            }
            Time.timeScale = 1f;
            // let vans finish (A3 books live at custody)
            yield return NewCityPlayRunner.Until(() => !Op.Vans.Any(v => v && v.Driving) && (target != CityAreaId.A3_CivicSquare || Op.Booked + Op.Bailed >= Op.Vans.Sum(v => v ? v.Delivered : 0) && !Op.Vans.Any(v => v && v.Count > 0 && !v.Gone)), 90);
            yield return 1f;
            yield return Shot("end_report", Op.Teams[0].Centre, CityCameraRig.Design.Default);
            if (horses.Count > 0)
            {
                bool gait = horseMoving.Count > 0 && horseMoving.All(x => x.clip.Length > 0 && x.clip != "Horse_Idle" && (x.speed < 3.5f || x.clip == "Horse_Gallop" || x.clip == "Horse_Walk") && x.riderSpeed > .7f)
                    && horseMoving.Select(x => x.t).Distinct().Count() > 1;
                Check(gait, $"P23 the horse animates with its speed (NavMesh speed > 1 m/s never shows Horse_Idle; the rider's Ride_Idle runs faster with the gait): {horseMoving.Count} moving samples " +
                    string.Join(", ", horseMoving.GroupBy(x => x.clip).Select(g => $"{g.Key} x{g.Count()} at {g.Min(x => x.speed):0.0}-{g.Max(x => x.speed):0.0} m/s rider x{g.Average(x => x.riderSpeed):0.00}")) + $"; standing: {string.Join(", ", horseStill.GroupBy(x => x).Select(g => g.Key + " x" + g.Count()))}");
            }
            var news = Hud.ScreenHud;
            Check(news && news.NewsRows > 0 && news.NewsRows == Mathf.Min(Op.FeedLines.Count, CityNewsFeed.MaximumEntries) && Op.FeedHistory.Any(t => t.Contains("ESCALATION") || t.Contains("rrest") || t.Contains("Booked") || t.Contains("stopped") || t.Contains("Talked down")),
                $"P22 EVENT FEED (old news feed panel) shows the operation feed: {news?.NewsRows} rows ({Op.FeedHistory.Count} beats this operation); latest {news?.NewsLatest}");
            // ---------------------------------------------------------- checks
            Info("beats fired: " + string.Join(" | ", Op.Beats.Select(b => (b.Fired ? "" : "NOT ") + b.Name)));
            Check(Op.Beats.All(b => b.Fired), $"P12 every screenplay beat fired ({Op.Beats.Count(b => b.Fired)}/{Op.Beats.Count})");
            int sends = Op.Log.Count(l => l.Contains(" send "));   // marker SEND (one-tap control) is an order too
            Check(orders + sends >= 2, $"P3 orders through task bar / context bar / marker SEND: {orders} + {sends}");
            var people = PoliceOperation.Groups.SelectMany(g => g.Members).Where(p => p).ToList();
            var arrested = people.Where(p => p.Chain.Contains("4 cuff")).ToList();
            string[] chain = { "1 close in", "2 grab", "3 down", "4 cuff", "5 up", "6 walk", "7 van" };
            bool Ordered(CrowdPerson p) { int i = 0; foreach (var s in p.Chain) if (i < chain.Length && s == chain[i]) i++; return i == chain.Length; }
            var full = arrested.Where(Ordered).ToList();
            // valid branches: a suspect may flee / be tackled / be held by a dog (extra steps are skipped by Ordered). The van step also needs the van to
            // arrive and park, which can fall after the operation ends; an escort still walking at the end is a valid state, not a broken chain.
            bool OrderedToWalk(CrowdPerson p) { int i = 0; foreach (var s in p.Chain) if (i < 6 && s == chain[i]) i++; return i == 6; }
            var toWalk = arrested.Where(OrderedToWalk).ToList();
            var enRoute = toWalk.Where(p => !p.Chain.Contains("7 van") && p && p.Current == CrowdPerson.State.Escorted).ToList();
            var chainPick = full.FirstOrDefault() ?? toWalk.FirstOrDefault();
            var stuck = toWalk.Where(p => !p.Chain.Contains("7 van") && !enRoute.Contains(p)).ToList();
            Check(toWalk.Count > 0 && stuck.Count == 0, $"P6 arrest chain close in > grab > down > cuff > up > walk in order, then van or still Escorted: {toWalk.Count} of {arrested.Count} arrests to walk, {full.Count} into the van, {enRoute.Count} escort(s) en route at the end, {stuck.Count} stuck ({string.Join(", ", arrested.Select(p => (p.Nickname ?? p.name) + " [" + string.Join(">", p.Chain) + "]"))})");
            // van timing: "6 walk" (van called, VanFor) to "7 van" (pair at the open doors), game seconds; the escort step itself gives up after 120 s
            foreach (var p in toWalk)
            {
                string who = p.Nickname ?? p.name;
                if (walkAt.TryGetValue(p, out var tw) && vanAt.TryGetValue(p, out var tv)) Info($"P6 van timing {who}: walk to van {tv - tw:0.0} s");
                else if (walkAt.TryGetValue(p, out tw) && p && (p.Chain.Contains("7 van") || p.Current == CrowdPerson.State.InVan)) Info($"P6 van timing {who}: in the van, van step not sampled (left the crowd groups); walk start + {Time.time - tw:0.0} s at the end of the operation");
                else if (walkAt.TryGetValue(p, out tw)) Info($"P6 van timing {who}: NOT in the van at the end, escorting {Time.time - tw:0.0} s (state {(p ? p.Current.ToString() : "gone")}; escort gives up at 120 s)");
                else Info($"P6 van timing {who}: walk start not sampled");
            }
            {   // every escort reaches a van fast: in the van within 60 s of the walk start, or (still walking at the end) not past 60 s yet
                var slow = toWalk.Where(q => walkAt.TryGetValue(q, out var w0) && (vanAt.TryGetValue(q, out var v0) ? v0 - w0 : Time.time - w0) > 60f).ToList();
            foreach (var v in Op.Vans) if (v) Info($"P6 van {v.Name}: at {v.transform.position.x:0},{v.transform.position.z:0}, {(v.Driving ? "driving to " + v.Destination.x.ToString("0") + "," + v.Destination.z.ToString("0") : "parked")}, cage {v.Count}/{v.Capacity}, escorts {v.Escorts}, riot {v.Riot}");
                Check(slow.Count == 0, $"P6 every escort reaches the van in under 60 s: {toWalk.Count(q => vanAt.ContainsKey(q))} reached it, {slow.Count} slower than 60 s ({string.Join(", ", slow.Select(q => (q.Nickname ?? q.name) + " " + (vanAt.TryGetValue(q, out var v1) && walkAt.TryGetValue(q, out var w1) ? (v1 - w1).ToString("0") : (Time.time - walkAt[q]).ToString("0")) + " s"))})");
                Check(!arrested.Any(q => q.Chain.Contains("SNAP")), $"P6 no escort needed the safety-net snap to the van doors (visible teleport is a FAIL): {arrested.Count(q => q.Chain.Contains("SNAP"))} snapped, stall trace: {string.Join("; ", arrested.SelectMany(q => q.Chain.Where(c => c.StartsWith("stall"))).Take(6))}");
            }
            if (chainPick)
            {
                var p = chainPick;
                Check(p.HasCuffs, "P6 cuffs visible on the suspect's wrist from the cuff step on");
                // WP6b 5.6: the paired BL chain on both bodies, every step started by code on the same frame
                string[] steps = { "@Arrest_Grab", "@Arrest_Takedown", "@Arrest_Cuff", "@Arrest_Stand", "@Arrest_Escort", "@Arrest_Van" };
                Check(steps.All(a => p.Body.ActionLog.Contains(a)), $"P6 suspect plays the paired chain S7-S12 (BL_Arrest_*_Suspect): {string.Join(",", p.Body.ActionLog.Where(a => a.StartsWith("@")))}");
                var officers = Op.Teams.SelectMany(t => t.Officers).Where(o => o && o.ActionLog.Contains("@Arrest_Grab")).ToList();
                var bestOfficer = officers.OrderByDescending(o => steps.Count(c => o.ActionLog.Contains(c))).FirstOrDefault();
                Check(bestOfficer && steps.All(c => bestOfficer.ActionLog.Contains(c)), $"P6 officer plays the paired chain O10-O15 (BL_Arrest_*_Officer) on {officers.Count} officers: {(bestOfficer ? string.Join(",", bestOfficer.ActionLog.Where(a => a.StartsWith("@"))) : "none")}");
                Check(pairSamples > 0 && pairOffsetMax < .08f && pairStateMiss == 0, $"P6 pair offset: officer at suspect.pos + suspect.rot * (0.42, 0, -0.20), same facing, both in the same Arrest_ state: {pairSamples} samples, worst offset {pairOffsetMax:0.000} m, state mismatches {pairStateMiss} {pairMissWhat}");
                Check((handGaps.Count > 0 || !arrested.Any(a => a.Chain.Contains("5 up"))) && (handGaps.Count == 0 || handGaps.Max() < .05f), $"P6 left-hand IK on the cuffs during Cuff / Stand / Escort: {handGaps.Count} samples, gap officer LeftHand bone to the suspect's posed wrist bone (peak per 10 frames, LateUpdate) max {(handGaps.Count > 0 ? handGaps.Max() : -1):0.000} m, mean {(handGaps.Count > 0 ? handGaps.Average() : -1):0.000} m");
            }
            var talks = people.Where(p => p.Chain.Contains("talk:talking")).ToList();
            if (talks.Count > 0)
                Check(talks.Any(p => p.Chain.Contains("talk:calmed") || p.Chain.Contains("talk:failed")) && Op.Teams.SelectMany(t => t.Officers).Any(o => o && o.ActionLog.Contains("IdleStyle2") && o.ActionLog.Contains("Point")),
                    $"P5 TALK: Idle_Talk + Point, he calms (or swings): {string.Join(", ", talks.Select(p => (p.Nickname ?? p.name) + " " + p.Chain.Last()))}");
            else Info("P5 no TALK happened in this run");
            var lines2 = PoliceOperation.Lines.Where(l => l).ToList();
            if (lines2.Count > 0 || target != CityAreaId.A1_MarketStreet)
            {
                var l = lines2.FirstOrDefault(x => x.Formed);
                Check(l, $"P8 a police line formed ({string.Join(", ", lines2.Select(x => $"{x.Team.CallSign} {x.Length:0} m, barriers {x.BarriersPlanted}, bashes {x.Bashes}, stress {x.Stress:0.00}, {(x.Breached ? "BREACHED" : "held")}"))})");
                if (l)
                {
                    var path = new NavMeshPath();
                    var a = l.Closest(l.Centre) + l.Front * 4f; var b = l.Centre - l.Front * 4f;
                    bool through = false;
                    if (NavMesh.CalculatePath(a, b, NavMesh.AllAreas, path) && path.status == NavMeshPathStatus.PathComplete)
                        for (int i = 1; i < path.corners.Length; i++)
                            if (PoliceLine.SegmentsIntersect(new Vector2(path.corners[i - 1].x, path.corners[i - 1].z), new Vector2(path.corners[i].x, path.corners[i].z), new Vector2(l.A.x, l.A.z), new Vector2(l.B.x, l.B.z))) through = true;
                    Check(!through || l.Breached, $"P8 no path straight through the held line (path {path.status}, {path.corners.Length} corners)");
                    if (l.Team.Unit == UnitType.Riot) Check(l.BarriersPlanted > 0 && l.Barriers.All(x => x && x.name == "Barrier (planted)"), $"P8 barriers carried from the van and planted, not spawned ({l.BarriersPlanted})");
                    if (PoliceOperation.Groups.Any(g => g && g.Pressure > 0) || l.Bashes > 0) Info($"line pressure answered: {l.Bashes} bashes/pushes");
                }
            }
            var spotted = people.Where(p => p.Ringleader && p.Spotted).ToList();
            if (expected.Contains("M")) Info("P10 ringleaders spotted: " + string.Join(", ", spotted.Select(p => p.Nickname)));
            var dogged = people.Where(p => p.Chain.Contains("dog chase")).ToList();
            if (dogged.Count > 0) Check(dogged.Any(p => p.Chain.Contains("held by dog")), $"P10 dog chased a runner and held him barking: {string.Join(", ", dogged.Select(p => p.Nickname ?? p.name))}");
            var train2 = UnityEngine.Object.FindFirstObjectByType<PoliceTrain>();
            if (target == CityAreaId.A4_RailwayStationYard)
            {
                Check(train2 && train2.Train, "A4 regional train model (PoliceExtra/Train_Regional_2Car) in place");
                Check(train2 && train2.Closures >= 1, $"A4 level crossing closed for trains: {(train2 ? train2.Closures : 0)} closures, {(train2 ? train2.Passes : 0)} passes");
            }
            if (target == CityAreaId.A3_CivicSquare) Check(Op.Booked + Op.Bailed > 0 || Op.Arrests == 0, $"P7 live custody booking at the A3 custody door: booked {Op.Booked}, bail {Op.Bailed}, arrests {Op.Arrests}");
            Check(Op.Grade.Length == 1, $"P11 operation graded: {Op.Grade} (Public Order {Op.PublicOrder:0}, force {Op.ForceCount}, arrests {Op.Arrests}, fights {Op.FightsStarted}/{Op.FightsStopped} stopped, objectives {string.Join("; ", Op.Objectives.Select(o => (o.Done ? "met " : "MISSED ") + o.Text))})");
            // P17/P18 (20 Dec): the whole flow ran, and the debrief consequences reached the career
            var stages = new[] { "briefing", "deploy", "live (", "debrief" };
            Check(stages.All(s => Op.Log.Any(l => l.Substring(6).StartsWith(s))) && Op.Stage == PoliceOperation.Phase.Debrief,
                $"P17 flow briefing > deployment > live > debrief: {string.Join(" > ", Op.Log.Where(l => stages.Any(s => l.Substring(6).StartsWith(s))).Select(l => l.Substring(0, Mathf.Min(l.Length, 44))))}");
            Info($"P17 escalation reached {Op.Escalation} {PoliceOperation.EscalationNames[Op.Escalation]}: {string.Join(" | ", Op.Log.Where(l => l.Contains(" escalation ")))}");
            var saved = PoliceSave.Load();
            Check(saved.xp > 0 && saved.history.Count == 1 && Op.Debrief.Any(d => d.StartsWith("BUDGET")) && Op.Debrief.Any(d => d.StartsWith("NEXT")),
                $"P18 consequences written to the career: budget £{saved.budget}, xp {saved.xp} {saved.rank}, mission {saved.mission}, firms {string.Join(", ", saved.firms.Select(f => f.name + " " + f.strength))}, injured {saved.teams.Sum(t => t.injured)}, intel {saved.intel}");
            Check(Hud.ReportText.Contains("BUDGET") && Hud.ReportText.Contains("NEXT"), "P18 the debrief card lists the consequences: " + string.Join(" / ", Op.Debrief));
            Info($"P19 draw calls of every shot this run: max {maxShotDc}");
            yield return OldCharacterCheck("at the debrief");
            // P21 (WP6b clip map): every Animator action the operation sent exists on that body's controller and its state has a clip
            var missing = new SortedSet<string>();
            foreach (var body in PoliceBody.All.Where(b => b && b.Anim && b.Anim.runtimeAnimatorController))
                foreach (var a in body.ActionLog.Select(x => x.TrimEnd('+', '-')).Distinct())
                    if (a.StartsWith("@") ? !StateNames(body.Anim.runtimeAnimatorController).Contains(a.Substring(1)) : !a.StartsWith("IdleStyle") && !body.Has(a)) missing.Add($"{body.Anim.runtimeAnimatorController.name}.{a}");
            Check(missing.Count == 0, $"P21 every action sent by the operation has its Animator parameter: {(missing.Count == 0 ? "all present" : "missing " + string.Join(", ", missing))}");
            var empty = new List<string>();
            foreach (var path in new[] { "Assets/NewCity/Art/Characters/Controllers/AC_Police.controller", "Assets/NewCity/Art/Characters/Controllers/AC_Fan.controller" })
            {
                var ac = AssetDatabase.LoadAssetAtPath<UnityEditor.Animations.AnimatorController>(path);
                if (!ac) { empty.Add(path + " missing"); continue; }
                foreach (var s in ac.layers[0].stateMachine.states)
                    if (((s.state.name.StartsWith("Arrest_") && s.state.name != "Arrest_Kneel") || s.state.name == "MX_Kneel_Idle" || s.state.name == "CuffedKneel" || s.state.name == "Benched") && !s.state.iKOnFeet) empty.Add($"{ac.name}/{s.state.name} Foot IK off");
                if (ac.name == "AC_Police" && !ac.layers[0].iKPass) empty.Add("AC_Police base layer IK pass off");
                foreach (var layer in ac.layers) foreach (var s in layer.stateMachine.states)
                    if (s.state.name != "Empty" && !s.state.motion) empty.Add($"{ac.name}/{layer.name}/{s.state.name}");
            }
            var used = PoliceBody.All.Where(b => b).SelectMany(b => b.ActionLog).Select(x => x.TrimEnd('+', '-')).Where(x => !x.StartsWith("IdleStyle")).Distinct().OrderBy(x => x).ToList();
            Check(empty.Count == 0, $"P21 every state of AC_Police and AC_Fan has its clip ({(empty.Count == 0 ? "none empty" : string.Join(", ", empty))}); actions used this run: {string.Join(" ", used)}");
            Check(File.Exists(SavePath) && PoliceSave.Load().history.Count == 1, "P1 operation written to the isolated police save only");
            Check(HashDir(Application.persistentDataPath) == persistentBefore, "P1 nothing in persistentDataPath changed (Hooligan save and old police save untouched)");
            Check(cast <= 82, $"P16 live cast within the High budget (82): peak {cast}");
            var labels = UnityEngine.Object.FindObjectsByType<HooliganManager.NewCity.UI.WorldUILabel>(FindObjectsSortMode.None).Length;
            Info($"WP12 world UI live at the end: {labels} labels, {UnityEngine.Object.FindObjectsByType<HooliganManager.NewCity.UI.WorldUISquadRings>(FindObjectsSortMode.None).Length} squad rings, {UnityEngine.Object.FindObjectsByType<HooliganManager.NewCity.UI.WorldUITension>(FindObjectsSortMode.None).Length} tension discs");
            lines.Add("operation log:");
            lines.AddRange(Op.Log.Select(s => "  " + s));
            PoliceMode.End();
        }

        /// <summary>A "good commander" for each screenplay: what a player is expected to tap at each beat.</summary>
        static void Policy(float m, Func<string, bool> once)
        {
            switch (target)
            {
                case CityAreaId.A2_StadiumQuarter:
                    if (m >= 14 * 60 + 30 && once("A patrol split")) Task("A", TeamTask.Patrol, PoliceMode.Point(CityPointIds.A2_BarrierFanZone, Loc(50, 4)) + new Vector3(-6, 0, 6));
                    if (m >= 14 * 60 + 32 && once("escort away")) TapGroup(Group("AWAY FANS"), TeamTask.Escort);
                    if (m >= 14 * 60 + 41 && once("separate firm")) TapGroup(Group("RIVERSIDE FIRM"), TeamTask.Separate);
                    if (m >= 14 * 60 + 56 && once("arrest flare")) { var f = Group("AWAY FANS")?.Members.FirstOrDefault(p => p && p.Nickname == "flare holder"); if (f && f.Free) TapPerson(f, "ARREST"); }
                    if (m >= 15 * 60 + 21 && once("send fight")) SendMarker("FIGHT");
                    if (m >= 16 * 60 + 10 && once("dogs split")) Task("K9", TeamTask.Separate, PoliceMode.Point(CityPointIds.A2_BarrierFanZone, Loc(50, 4)) + new Vector3(4, 0, 0));
                    if (m >= 16 * 60 + 21 && once("mounted sweep")) { var z = Group("FAN ZONE"); if (z) { Select("M"); Hud.TaskTap(TeamTask.Intervene); TapWorld(z.Centre, 0f); } }
                    break;
                case CityAreaId.A3_CivicSquare:
                    if (m >= 11 * 60 + 2 && once("C west road")) Task("C", TeamTask.Separate, Loc(-30, -8));
                    if (m >= 11 * 60 + 3 && once("A patrol square")) Task("A", TeamTask.Patrol, Loc(-6, -14));
                    if (m >= 11 * 60 + 5 && once("M march")) { Select("M"); Hud.TaskTap(TeamTask.Escort); var g = Group("TOWN HALL PROTEST"); if (g) TapWorld(g.Centre, 2.6f); }
                    if (m >= 11 * 60 + 6 && once("B patrol hall")) Task("B", TeamTask.Patrol, Loc(20, 20));
                    if (m >= 11 * 60 + 19 && once("arrest bottle")) { var b = Group("COUNTER-PROTEST")?.Members.FirstOrDefault(p => p && p.Nickname == "bottle thrower"); if (b && b.Free) TapPerson(b, "ARREST"); }
                    if (m >= 11 * 60 + 29 && once("arrest ringleader")) { var r = Group("COUNTER-PROTEST")?.Ringleader; if (r && r.Free) TapPerson(r, "ARREST"); }
                    if (m >= 11 * 60 + 40 && once("talk rowdy")) { var p = PoliceOperation.Groups.SelectMany(g => g.Members).FirstOrDefault(x => x && x.Free && x.Mood == PersonMood.Rowdy); if (p) TapPerson(p, "TALK"); }
                    break;
                case CityAreaId.A4_RailwayStationYard:
                    if (m >= 13 * 60 + 45 && once("C approach")) Task("C", TeamTask.Separate, Loc(-34, -12));
                    if (m >= 13 * 60 + 47 && Group("AWAY FANS") && once("escort away")) TapGroup(Group("AWAY FANS"), TeamTask.Escort);
                    if (m >= 13 * 60 + 51 && once("A talk core")) { var c = Group("AWAY CORE")?.Members.FirstOrDefault(p => p && p.Free && p.Mood != PersonMood.Calm); if (c) TapPerson(c, "TALK"); }
                    if (m >= 14 * 60 + 1 && once("M crossing")) Task("M", TeamTask.Separate, Loc(70, 24));
                    if (m >= 14 * 60 + 6 && once("arrest runner")) SendMarker("RUNNER");   // 23 Dec: the screenplay beat "runner to the taxi rank" is an arrest the commander is expected to make
                    break;
                default:
                    if (m >= 12 * 60 + 3 && once("runner")) SendMarker("RUNNER");
                    if (m >= 12 * 60 + 11 && once("argument")) SendMarker("ARGUMENT");
                    if (m >= 12 * 60 + 19 && once("fight")) SendMarker("FIGHT");
                    if (m >= 12 * 60 + 27 && once("wanted")) { var r = Group("MARKET CROSS LADS")?.Ringleader; if (r && r.Free) TapPerson(r, "ARREST"); }
                    break;
            }
        }
    }
}
#endif
