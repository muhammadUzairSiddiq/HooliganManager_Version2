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
                Time.timeScale = 1f;
                if (error != null) { lines.Add("ERROR " + error); fail++; }
                lines.Insert(1, $"RESULT {pass} PASS / {fail} FAIL, console errors {errors.Count}");
                if (errors.Count > 0) { lines.Add("console errors:"); lines.AddRange(errors.Select(e => "  " + e)); }
                File.WriteAllLines(Report, lines);
                PoliceSave.OverridePath = null;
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

        static void Check(bool ok, string label) { lines.Add((ok ? "PASS " : "FAIL ") + label); if (ok) pass++; else fail++; }
        static void Info(string s) => lines.Add("     " + s);

        static string HashDir(string dir)
        {
            if (!Directory.Exists(dir)) return "none";
            using (var md5 = MD5.Create())
            {
                var parts = Directory.GetFiles(dir, "*", SearchOption.AllDirectories).Where(f => !f.EndsWith(".log") && !f.Contains("Unity")).OrderBy(f => f)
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
            string stats = $"{UnityStats.triangles / 1000}k tris, {UnityStats.batches} batches, {UnityStats.drawCalls} draw calls"; lastShotDc = UnityStats.drawCalls; maxShotDc = Mathf.Max(maxShotDc, lastShotDc);
            var path = $"{Folder}Captures/WP10_{Tag.ToUpperInvariant()}_{name}_1672x941.png";
            var urpCam = rig.Camera.GetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
            if (urpCam) urpCam.resetHistory = true;   // 20 Dec: the capture is a different size from the game view; stale TAA history smeared the HUD text
            NewCityPlayRunner.Capture(rig.Camera, path, 1672, 941);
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
            lines.Add($"WP10 POLICE PLAYTEST {Tag.ToUpperInvariant()} {DateTime.Now:yyyy-MM-dd HH:mm:ss}  (editor Play mode, High tier, isolated police save; no device claim)");
            Application.logMessageReceived += Log;
            string persistentBefore = HashDir(Application.persistentDataPath);

            // P1: save round trip on the isolated file; nothing else written
            Directory.CreateDirectory(Folder);
            PoliceSave.OverridePath = Path.GetFullPath(SavePath);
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
            looks &= officerLooks.All(x => x.look == (x.Unit == UnitType.Riot ? "WP6b_Police_Riot" : x.Unit == UnitType.Dog ? "WP6b_Police_Handler" : "WP6b_Police_Foot"));
            Check(looks, $"P2 every officer has his WP6b look (riot Police_Riot, handlers Police_Handler, foot and riders Police_Foot; AC_Police, mounted AC_Horse + AC_Rider): {string.Join(", ", officerLooks.GroupBy(x => x.Unit + " " + x.look).Select(g => g.Key + " x" + g.Count()))}");
            yield return OldCharacterCheck("at the start");
            var dogs = teams.SelectMany(t => t.Dogs).ToList();
            if (expected.Contains("K9")) Check(dogs.Count == 2 && dogs.All(d => d && d.Dog), $"P2 two police dogs from Police_Dog.fbx animate with the Playables mixer ({dogs.Count(d => d && d.Dog)}/2)");
            Check(teams.All(t => t.Officers.All(o => o && o.Agent.isOnNavMesh)), "P2 all officers on the NavMesh");
            Check(Op.Vans.Count > 0, $"P2 vans live: {string.Join(", ", Op.Vans.Select(v => v.Name + (v.Adopted ? " (adopted from the dressing)" : " (driven in)")))}");
            Check(PoliceOperation.Groups.Count > 0 || target == CityAreaId.A4_RailwayStationYard || target == CityAreaId.A1_MarketStreet, $"P4 crowd groups at start: {string.Join(", ", PoliceOperation.Groups.Select(g => g.Title + " " + g.LiveCount))}");
            yield return Shot("start_force", teams[0].Centre, 46f);
            yield return Shot("start_default", teams[0].Centre, CityCameraRig.Design.Default);
            var budget = Op.GetComponent<PoliceRenderBudget>(); var batcher = Op.GetComponent<WorldUIBatcher>();
            Check(lastShotDc <= 250, $"P19 Police view at the default zoom under 250 draw calls: {lastShotDc} (live meshes shadowed {budget?.Shadowed}, blob shadows {budget?.Blobs}, baked-pose crowd {budget?.Proxies}, world UI {batcher?.Pieces} pieces in {batcher?.Draws} draws; live because: {budget?.Reasons})");
            yield return Breakdown();

            // P3: input — a tap on an officer selects his team; a task + a world tap orders it
            var first = teams[0];
            Op.Deselect();
            TapWorld(first.Officers[0].transform.position);
            Check(Op.Selected == first, $"P3 tap on an officer selects his team ({Hud.LastPick})");
            Op.Deselect();

            int cast = teams.Sum(t => t.Strength) + PoliceOperation.Groups.Sum(g => g.LiveCount);
            Time.timeScale = 3f;
            float lastMinute = -1;
            bool shotLine = false, shotCuff = false, shotVan = false, shotBeat = false, shotTrain = false;
            var done = new HashSet<string>();
            bool Once(string key) => done.Add(key);
            while (!Op.Finished)
            {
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
                if (Time.frameCount % 30 == 0) cast = Mathf.Max(cast, Op.Teams.Sum(t => t.Strength) + PoliceOperation.Groups.Sum(g => g.LiveCount));
                yield return null;
            }
            Time.timeScale = 1f;
            // let vans finish (A3 books live at custody)
            yield return NewCityPlayRunner.Until(() => !Op.Vans.Any(v => v && v.Driving) && (target != CityAreaId.A3_CivicSquare || Op.Booked + Op.Bailed >= Op.Vans.Sum(v => v ? v.Delivered : 0) && !Op.Vans.Any(v => v && v.Count > 0 && !v.Gone)), 90);
            yield return 1f;
            yield return Shot("end_report", Op.Teams[0].Centre, CityCameraRig.Design.Default);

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
            Check(full.Count > 0, $"P6 arrest chain close in > grab > down > cuff > up > walk > van in order: {full.Count} of {arrested.Count} arrests ({string.Join(", ", arrested.Select(p => (p.Nickname ?? p.name) + " [" + string.Join(">", p.Chain) + "]"))})");
            if (full.Count > 0)
            {
                var p = full[0];
                Check(p.HasCuffs, "P6 cuffs visible on the suspect's wrist from the cuff step on");
                string[] suspectClips = { "PA_SuspectSeized", "Kneeling+", "CuffedKneel+", "Cuffed+", "PA_SuspectIntoCar" };   // WP6b S7-S12
                Check(suspectClips.All(a => p.Body.ActionLog.Contains(a)), $"P6 suspect clips S7 seized > S8 kneel > S9 cuffed kneeling > S10/S11 cuffed stand/walk > S12 into the van: {string.Join(",", p.Body.ActionLog.Where(a => suspectClips.Contains(a)))}");
                string[] officerClips = { "PA_PoliceGrabArm", "Kneeling+", "PA_PoliceTakedown", "PA_PoliceCuff", "PA_PoliceLiftUp", "Escorting+", "PA_PoliceSeatSuspect" };   // WP6b O10-O15
                var officers = Op.Teams.SelectMany(t => t.Officers).Where(o => o && o.ActionLog.Contains("PA_PoliceGrabArm")).ToList();
                var bestOfficer = officers.OrderByDescending(o => officerClips.Count(c => o.ActionLog.Contains(c))).FirstOrDefault();
                Check(bestOfficer && officerClips.All(c => bestOfficer.ActionLog.Contains(c)), $"P6 officer clips O10 grab > O11 takedown over kneel > O12 cuff > O13 lift up > O14 escort walk > O15 seat suspect on {officers.Count} officers: {(bestOfficer ? string.Join(",", bestOfficer.ActionLog.Where(a => officerClips.Contains(a))) : "none")}");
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
                    if (!a.StartsWith("IdleStyle") && !body.Has(a)) missing.Add($"{body.Anim.runtimeAnimatorController.name}.{a}");
            Check(missing.Count == 0, $"P21 every action sent by the operation has its Animator parameter: {(missing.Count == 0 ? "all present" : "missing " + string.Join(", ", missing))}");
            var empty = new List<string>();
            foreach (var path in new[] { "Assets/NewCity/Art/Characters/Controllers/AC_Police.controller", "Assets/NewCity/Art/Characters/Controllers/AC_Fan.controller" })
            {
                var ac = AssetDatabase.LoadAssetAtPath<UnityEditor.Animations.AnimatorController>(path);
                if (!ac) { empty.Add(path + " missing"); continue; }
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
                    if (m >= 14 * 60 + 30 && once("A patrol split")) Task("A", TeamTask.Patrol, PoliceMode.Point(CityPointIds.A2_BarrierFanZone, new Vector3(50, 0, 4)) + new Vector3(-6, 0, 6));
                    if (m >= 14 * 60 + 32 && once("escort away")) TapGroup(Group("AWAY FANS"), TeamTask.Escort);
                    if (m >= 14 * 60 + 41 && once("separate firm")) TapGroup(Group("RIVERSIDE FIRM"), TeamTask.Separate);
                    if (m >= 14 * 60 + 56 && once("arrest flare")) { var f = Group("AWAY FANS")?.Members.FirstOrDefault(p => p && p.Nickname == "flare holder"); if (f && f.Free) TapPerson(f, "ARREST"); }
                    if (m >= 15 * 60 + 21 && once("send fight")) SendMarker("FIGHT");
                    if (m >= 16 * 60 + 10 && once("dogs split")) Task("K9", TeamTask.Separate, PoliceMode.Point(CityPointIds.A2_BarrierFanZone, new Vector3(50, 0, 4)) + new Vector3(4, 0, 0));
                    if (m >= 16 * 60 + 21 && once("mounted sweep")) { var z = Group("FAN ZONE"); if (z) { Select("M"); Hud.TaskTap(TeamTask.Intervene); TapWorld(z.Centre, 0f); } }
                    break;
                case CityAreaId.A3_CivicSquare:
                    if (m >= 11 * 60 + 2 && once("C west road")) Task("C", TeamTask.Separate, new Vector3(-30, 0, -8));
                    if (m >= 11 * 60 + 3 && once("A patrol square")) Task("A", TeamTask.Patrol, new Vector3(-6, 0, -14));
                    if (m >= 11 * 60 + 5 && once("M march")) { Select("M"); Hud.TaskTap(TeamTask.Escort); var g = Group("TOWN HALL PROTEST"); if (g) TapWorld(g.Centre, 2.6f); }
                    if (m >= 11 * 60 + 6 && once("B patrol hall")) Task("B", TeamTask.Patrol, new Vector3(20, 0, 20));
                    if (m >= 11 * 60 + 19 && once("arrest bottle")) { var b = Group("COUNTER-PROTEST")?.Members.FirstOrDefault(p => p && p.Nickname == "bottle thrower"); if (b && b.Free) TapPerson(b, "ARREST"); }
                    if (m >= 11 * 60 + 29 && once("arrest ringleader")) { var r = Group("COUNTER-PROTEST")?.Ringleader; if (r && r.Free) TapPerson(r, "ARREST"); }
                    if (m >= 11 * 60 + 40 && once("talk rowdy")) { var p = PoliceOperation.Groups.SelectMany(g => g.Members).FirstOrDefault(x => x && x.Free && x.Mood == PersonMood.Rowdy); if (p) TapPerson(p, "TALK"); }
                    break;
                case CityAreaId.A4_RailwayStationYard:
                    if (m >= 13 * 60 + 45 && once("C approach")) Task("C", TeamTask.Separate, new Vector3(-34, 0, -12));
                    if (m >= 13 * 60 + 47 && Group("AWAY FANS") && once("escort away")) TapGroup(Group("AWAY FANS"), TeamTask.Escort);
                    if (m >= 13 * 60 + 51 && once("A talk core")) { var c = Group("AWAY CORE")?.Members.FirstOrDefault(p => p && p.Free && p.Mood != PersonMood.Calm); if (c) TapPerson(c, "TALK"); }
                    if (m >= 14 * 60 + 1 && once("M crossing")) Task("M", TeamTask.Separate, new Vector3(70, 0, 24));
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
