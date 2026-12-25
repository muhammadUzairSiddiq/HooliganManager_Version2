#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HooliganManager.NewCity.Police;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;

namespace HooliganManager.NewCity.EditorTools
{
    /// <summary>
    /// 25 Dec: bridge command <c>sqa:home|matchday|away|police</c>. About one minute of free play after the tutorial, on an isolated save: real orders,
    /// Game-view shots (Captures/Sqa_&lt;mode&gt;) and, four times a second for EVERY person on the map, "is he inside a building / off the pavement mesh".
    /// Report Artifacts/NewCity/sqa-&lt;mode&gt;.txt. Editor evidence only.
    /// </summary>
    [InitializeOnLoad]
    public static class NewCitySqaBot
    {
        const string Key = "HM.SqaBot", ModeKey = "HM.SqaBot.Mode", Save = "Artifacts/NewCity/sqa-save.json", PSave = "Artifacts/NewCity/sqa-police-save.json";
        static readonly NewCityPlayRunner runner; static readonly List<string> log = new List<string>(), errors = new List<string>(); static int shots; static float t0;
        static string Mode => SessionState.GetString(ModeKey, "home");
        static string Dir => "Artifacts/NewCity/Captures/Sqa_" + Mode + "/";

        static NewCitySqaBot()
        {
            runner = new NewCityPlayRunner(Key, Run, Finish) { TimeoutSeconds = 330 };
            if (SessionState.GetBool(Key, false)) { SaveDataInLocal.EditorSaveOverride = Path.GetFullPath(Save); if (Mode == "police") PoliceSave.OverridePath = Path.GetFullPath(PSave); }
        }
        public static bool Handles(string c) => c.StartsWith("sqa:");
        public static void Begin(string c)
        {
            if (EditorApplication.isPlaying) throw new InvalidOperationException("Stop Play mode first."); SessionState.SetString(ModeKey, c.Substring(4)); foreach (var p in new[] { Save, PSave }) if (File.Exists(p)) File.Delete(p);
            Directory.CreateDirectory(Dir); foreach (var f in Directory.GetFiles(Dir, "*.png")) File.Delete(f);
            SaveDataInLocal.EditorSaveOverride = Path.GetFullPath(Save);
            var d = new PlayerData { Money = 10000, Fans = 8, PlayerName = "QA", AcceptedPrivacyPolicy = true };
            for (int i = 0; i < 8; i++) d.RecruitedAgents.Add(new AgentData("Lad " + (i + 1), i));
            d.HomeBuildings = new List<HomeBuildingState> { new HomeBuildingState { site = 0, level = 1, complete = true }, new HomeBuildingState { site = 1, level = 2, complete = true } };
            if (Mode == "away") { d.CurrentLevel = 2; d.LastSelectedDestination = "North End"; d.SelectedAwayAgentIds = d.RecruitedAgents.Select(a => a.AgentId).ToList(); d.ActiveAwayAgentIds = new List<string>(d.SelectedAwayAgentIds); }
            SaveDataInLocal.DataSave(d);
            runner.Begin();
        }

        static void Say(string s) => log.Add($"{Time.realtimeSinceStartup - t0,6:0.0}  {s}");
        static void Shot(string name) { shots++; ScreenCapture.CaptureScreenshot($"{Dir}{shots:00}_{name}.png"); Say("shot " + name); Holes(); }

        /// <summary>Nine points of the screen: is there drawn ground under them?</summary>
        static void Holes()
        {
            var cam = Camera.main; if (!cam) return; var all = UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None);
            for (int i = 0; i < 9; i++)
            {
                var ray = cam.ViewportPointToRay(new Vector3(.2f + i % 3 * .3f, .2f + i / 3 * .3f)); if (ray.direction.y > -.05f) continue; var p = ray.GetPoint(-ray.origin.y / ray.direction.y);
                var under = all.Where(r => { var b = r.bounds; return b.min.x < p.x && b.max.x > p.x && b.min.z < p.z && b.max.z > p.z && b.min.y < 1f && b.size.x > 6f && b.size.z > 6f; }).ToList();
                if (Verbose && i == 0 && shots < 8) { Say("  clear " + cam.clearFlags + cam.backgroundColor + " far " + cam.farClipPlane + " at " + p.ToString("0") + " | probe " + RenderSettings.defaultReflectionMode); foreach (var r in under) Say("    " + Kind(r.transform) + " en " + r.enabled + " off " + r.forceRenderingOff + " vis " + r.isVisible + " " + r.bounds.size.ToString("0") + " y " + r.bounds.min.y.ToString("0.00") + " " + r.shadowCastingMode + " " + string.Join(",", r.sharedMaterials.Take(9).Select(m => m ? m.name : "null"))); }
                if (under.Any(r => r.isVisible && r.enabled && !r.forceRenderingOff && r.shadowCastingMode != UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly)) continue;
                holes++; if (holes < 14) Say("  HOLE at " + p.ToString("0") + " under: " + string.Join("; ", under.Take(6).Select(r => Kind(r.transform) + (r.enabled ? "" : " disabled") + (r.forceRenderingOff ? " culled" : "") + (r.gameObject.activeInHierarchy ? "" : " inactive") + " r" + r.bounds.extents.magnitude.ToString("0"))));
            }
        }
        static int holes; const bool Verbose = false;

        static readonly Dictionary<string, (int n, string first)> walls = new Dictionary<string, (int, string)>(), off = new Dictionary<string, (int, string)>();
        static readonly HashSet<int> wallPeople = new HashSet<int>(); static int samples, people; static List<NavIntegrity.Solid> solids; static Animator[] all; static float nextFind, nextSample;
        static string Kind(Transform t) { var names = new List<string>(); for (var p = t; p; p = p.parent) names.Add(p.name.Replace("(Clone)", "")); names.Reverse(); return string.Join("/", names.Take(names.Count).Skip(Mathf.Max(0, names.Count - 3))); }
        static void People()
        {
            float now = Time.realtimeSinceStartup; if (now < nextSample) return; nextSample = now + .25f;
            if (now > nextFind)
            {
                nextFind = now + 2f; all = UnityEngine.Object.FindObjectsByType<Animator>(FindObjectsSortMode.None).Where(a => a.runtimeAnimatorController && Array.IndexOf(NewCityHooligan.Wp6Controllers, a.runtimeAnimatorController.name) >= 0).ToArray();
                solids = new List<NavIntegrity.Solid>(); foreach (var area in UnityEngine.Object.FindObjectsByType<CityArea>(FindObjectsSortMode.None)) solids.AddRange(NavIntegrity.Solids(area.transform));
                people = Mathf.Max(people, all.Length);
            }
            foreach (var a in all)
            {
                if (!a || !a.gameObject.activeInHierarchy) continue; samples++; var p = a.transform.position;
                var wall = NavIntegrity.Inside(solids, p, .1f);
                if (wall != null) { wallPeople.Add(a.StableId()); var k = Kind(a.transform); walls.TryGetValue(k, out var w); walls[k] = (w.n + 1, w.first ?? wall + " at " + p); float deep = .1f; while (deep < 3f && NavIntegrity.Inside(solids, p, deep + .05f) != null) deep += .05f; NavMesh.FindClosestEdge(p, out var edge, NavMesh.AllAreas); if (walls[k].n % 6 == 1) Say($"  IN WALL {wall} {p:F2} depth {deep:0.00} edge {edge.distance:0.00} at {edge.position:F2} nav pos {a.GetComponentInParent<NavMeshAgent>()?.nextPosition:F2}"); }
                if (!NavMesh.SamplePosition(p, out _, 1f, NavMesh.AllAreas)) { var k = Kind(a.transform); off.TryGetValue(k, out var w); off[k] = (w.n + 1, w.first ?? p.ToString()); }
            }
        }
        static IEnumerator Watch(float seconds, string shot = null)
        {
            float end = Time.realtimeSinceStartup + seconds, mid = Time.realtimeSinceStartup + seconds * .55f;
            while (Time.realtimeSinceStartup < end) { People(); if (shot != null && Time.realtimeSinceStartup > mid) { Shot(shot); shot = null; } yield return .05f; }
        }

        static IEnumerator Run()
        {
            log.Clear(); errors.Clear(); walls.Clear(); off.Clear(); wallPeople.Clear(); samples = people = shots = holes = 0; nextFind = nextSample = 0; t0 = Time.realtimeSinceStartup;
            Application.logMessageReceived += OnLog;
            if (Mode == "police") { yield return Police(); yield break; }
            CityGameplay.HomeMode = Mode != "away"; NewCityHooligan.Begin(Mode == "matchday" ? CityAreaId.A2_StadiumQuarter : Mode == "away" ? CityAreaId.A4_RailwayStationYard : CityAreaId.A1_MarketStreet);
            yield return NewCityPlayRunner.Until(() => BattleManager.instance && BattleManager.instance.BattleActive && AgentSelectionManager.instance && CityGameplay.Instance, 200);
            t0 = Time.realtimeSinceStartup; Say("running " + Mode + " " + Screen.width + "x" + Screen.height); yield return Watch(4f, "start");
            foreach (var gr in UnityEngine.Object.FindObjectsByType<UnityEngine.UI.Graphic>(FindObjectsSortMode.None))
            {   // what is drawn at the small mark under the top bar (313, 222 on 1920 x 1080)?
                if (!gr.isActiveAndEnabled) continue; var cv = gr.canvas; var at = new Vector2(313f / 1920f * Screen.width, (1f - 222f / 1080f) * Screen.height);
                if (RectTransformUtility.RectangleContainsScreenPoint(gr.rectTransform, at, cv && cv.renderMode != RenderMode.ScreenSpaceOverlay ? cv.worldCamera : null)) Say("  mark: " + Kind(gr.transform) + " " + gr.GetType().Name + " " + gr.rectTransform.rect.size + " a " + gr.color.a.ToString("0.00"));
            }
            var sel = AgentSelectionManager.instance; var bm = BattleManager.instance;
            Vector3 Mid() { var l = bm.PlayerAgents.Where(a => a && a.IsAlive).ToList(); var c = Vector3.zero; foreach (var a in l) c += a.transform.position; return l.Count > 0 ? c / l.Count : c; }
            // 1 walk with half the crew: camera stays on them, the others become edge avatars
            sel.SelectAll(false); var places = CityGameplay.Instance.Locations.OrderBy(p => Mathf.Abs(Vector3.Distance(p, Mid()) - 40f)).ToList();
            sel.CommandSelectedMoveTo(places[0]); CameraPanTouchOnly.Instance?.CenterOnSelection(); yield return Watch(5f, "walk");
            CameraPanTouchOnly.Instance?.TutorialShot(Mid() + new Vector3(30, 0, 22), 38f); yield return Watch(3.5f, "edge_avatars");
            // 2 tap a rival: the choice card, then fight
            var rival = bm.EnemyAgents.Where(e => e && e.IsAlive && e.firmName != "POLICE" && !e.IsHomeMatchdaySupporter).OrderBy(e => (e.transform.position - Mid()).sqrMagnitude).FirstOrDefault();
            Say("nearest rival " + (rival ? rival.firmName + " " + Vector3.Distance(rival.transform.position, Mid()).ToString("0") + " m" : "none"));
            if (rival)
            {   // can he be reached at all? where does the path stop?
                foreach (var g in bm.EnemyAgents.Where(e => e && e.IsAlive).GroupBy(e => e.firmName + " " + e.MatchdayRole)) Say($"  firm {g.Key}: {g.Count()} up, {g.Count(e => (NavIntegrity.StreetSide(e.transform.position) - e.transform.position).sqrMagnitude > 4f)} in a closed yard" + " at " + g.First().transform.position.ToString("F0"));
                var ag = bm.PlayerAgents.First(a => a && a.IsAlive).GetComponent<NavMeshAgent>(); var pt = new NavMeshPath();
                foreach (var m in new[] { ag.areaMask, NavMesh.AllAreas })
                    foreach (var pair in new[] { (ag.transform.position, rival.transform.position), (rival.transform.position, ag.transform.position) })
                    { bool ok = NavMesh.CalculatePath(pair.Item1, pair.Item2, m, pt); Say($"  path mask {m} {pair.Item1:F0} -> {pair.Item2:F0}: {ok} {pt.status} {pt.corners.Length} corners: " + string.Join(" ", pt.corners.Select(c => c.ToString("F0")))); }
                Say("  loaded " + string.Join(", ", UnityEngine.Object.FindObjectsByType<CityArea>(FindObjectsSortMode.None).Select(a => a.name + " at " + a.transform.position.ToString("F0"))));
                for (float z = 10; z >= -130; z -= 5)   // o = the crew can get there, x = ground with no way to it, . = no ground
                { var row = new System.Text.StringBuilder(); for (float x = 20; x <= 200; x += 3) { bool g = NavMesh.SamplePosition(new Vector3(x, .1f, z), out var h, 1.2f, NavMesh.AllAreas); if (!g) row.Append('.'); else { NavMesh.CalculatePath(ag.transform.position, h.position, NavMesh.AllAreas, pt); row.Append(pt.status == NavMeshPathStatus.PathComplete ? 'o' : 'x'); } } Say("   map z " + z.ToString("000") + " " + row); }
                ag.SamplePathPosition(ag.areaMask, 0, out var here); Say($"  costs " + string.Join(" ", Enumerable.Range(0, 8).Select(i => NavMesh.GetAreaCost(i))) + $" on area {here.mask}");
                for (float x = Mathf.Min(ag.transform.position.x, rival.transform.position.x); x < Mathf.Max(ag.transform.position.x, rival.transform.position.x); x += 8f)
                { float t = Mathf.InverseLerp(ag.transform.position.x, rival.transform.position.x, x); var q = Vector3.Lerp(ag.transform.position, rival.transform.position, t); string s = "none"; if (NavMesh.SamplePosition(q, out var h, 4f, NavMesh.AllAreas)) { NavMesh.CalculatePath(ag.transform.position, h.position, NavMesh.AllAreas, pt); s = h.position.ToString("F0") + " area " + h.mask + " " + pt.status; } Say("   line " + q.ToString("F0") + " " + s); }
            }
            if (rival)
            {
                CameraPanTouchOnly.Instance?.TutorialShot(rival.transform.position, 26f);
                WorldChoiceBar.Present(rival.transform, rival.firmName, ("FIGHT", new Color(.72f, .14f, .14f), () => bm.AttackGang(rival.firmName)), ("PAY", LandscapeUI.Gold, () => RivalSettlement.Offer(rival.transform)), ("MOVE ON", new Color(.16f, .38f, .62f), () => { }));
                yield return Watch(3f, "choice_card");
                var card = UnityEngine.Object.FindAnyObjectByType<HooliganManager.UIKit.Wp15.Wp15ChoiceCard>(); if (card) card.Buttons[0].onClick.Invoke();
                for (int i = 0; i < (rival.firmName.Length > 0 && bm.EnemyAgents.Count(e => e && e.IsAlive && e.firmName == rival.firmName) > 4 ? 20 : 7); i++) { var at = bm.PlayerAgents.FirstOrDefault(a => a && a.IsAlive && a.CurrentState == AgentController.State.AutoAttacking); CameraPanTouchOnly.Instance?.TutorialShot(at ? at.transform.position : Mid(), 22f); yield return Watch(3f, "fight" + i); if (i % 5 == 4) Say("  view: " + NewCityOccluderFade.Why(at ? at.transform.position : Mid())); if (rival) { var a0 = bm.PlayerAgents.FirstOrDefault(a => a && a.IsAlive); Say($"  rival {Vector3.Distance(rival.transform.position, Mid()):0} m from the crew, speed {rival.GetComponent<NavMeshAgent>().velocity.magnitude:0.0}, crew {a0?.CurrentState} speed {a0?.GetComponent<NavMeshAgent>().velocity.magnitude:0.0}, rivals up {bm.EnemyAgents.Count(e => e && e.IsAlive && e.firmName == rival.firmName)} | crew at {a0?.transform.position:F0} to {a0?.GetComponent<NavMeshAgent>().destination:F0} path {a0?.GetComponent<NavMeshAgent>().pathStatus} left {a0?.GetComponent<NavMeshAgent>().remainingDistance:0}, rival at {rival.transform.position:F0} to {rival.GetComponent<NavMeshAgent>().destination:F0} {rival.GetComponent<NavMeshAgent>().pathStatus} | hp rivals {bm.EnemyAgents.Where(e => e && e.IsAlive && e.firmName == rival.firmName).Sum(e => e.CurrentHp):0}/{rival.MaxHp:0} each, crew {bm.PlayerAgents.Where(a => a).Sum(a => a.CurrentHp):0} | {rival.DebugState}"); } }
            }
            // 3 long walk across the map: the path test
            sel.SelectAll(false); sel.CommandSelectedMoveTo(places[places.Count - 1]);
            for (int i = 0; i < 4; i++) { CameraPanTouchOnly.Instance?.TutorialShot(Mid(), 30f); yield return Watch(3f, "cross" + i); }
        }

        static IEnumerator Police()
        {
            PoliceSave.OverridePath = Path.GetFullPath(PSave); var career = PoliceCareer.NewCareer(); career.tutorialDone = true; PoliceSave.Save(career);
            PoliceMode.Run(CityAreaId.A1_MarketStreet);
            yield return NewCityPlayRunner.Until(() => PoliceMode.Op && PoliceMode.Hud && PoliceMode.Op.Teams.Count > 0, 180);
            t0 = Time.realtimeSinceStartup; Say("running police " + (PoliceMode.LastError ?? "")); yield return Watch(4f, "briefing");
            var op = PoliceMode.Op; op.Deploy(); yield return Watch(3f, "deployed"); op.SelectTeam(op.Teams[0]); yield return Watch(3f, "team");
            for (int i = 0; i < 14; i++)
            {
                var g = PoliceOperation.Groups.Where(x => x && x.gameObject.activeInHierarchy).OrderBy(x => (x.transform.position - op.Teams[0].Centre).sqrMagnitude).ElementAtOrDefault(i % 3);
                if (CityCameraRig.Instance) { CityCameraRig.Instance.SetDistance(i % 2 == 0 ? 24f : 38f); CityCameraRig.Instance.FocusOn(i % 3 == 0 || !g ? op.Teams[0].Eye : g.transform.position); }
                if (i % 2 == 1) foreach (var b in UnityEngine.Object.FindObjectsByType<UnityEngine.UI.Button>(FindObjectsSortMode.None)) { var l = b.GetComponentInChildren<TMPro.TMP_Text>(); if (b.isActiveAndEnabled && l && l.text == "SEND") { b.onClick.Invoke(); Say("SEND"); break; } }
                yield return Watch(3.5f, "shift" + i);
            }
        }

        static void OnLog(string m, string trace, LogType type) { if ((type == LogType.Error || type == LogType.Exception) && errors.Count < 20) errors.Add(type + ": " + m.Split('\n')[0] + " @ " + (trace ?? "").Split('\n').FirstOrDefault(x => x.Contains("Assets/"))); }
        static void Finish(string error)
        {
            Application.logMessageReceived -= OnLog; Time.timeScale = 1f; SaveDataInLocal.EditorSaveOverride = null; PoliceSave.OverridePath = null;
            var o = new List<string> { $"SQA {Mode}: people {people}, samples {samples}, people inside a building {wallPeople.Count}, ground holes {holes}, errors {errors.Count}, runner {(error ?? "ok")}  {DateTime.Now:s}", "Editor Play mode, isolated save.", "" };
            o.AddRange(errors); o.Add("INSIDE A BUILDING:"); o.AddRange(walls.OrderByDescending(x => x.Value.n).Take(25).Select(x => $"  {x.Value.n,5} {x.Key}  first {x.Value.first}"));
            o.Add("OFF THE NAVMESH (> 1 m):"); o.AddRange(off.OrderByDescending(x => x.Value.n).Take(25).Select(x => $"  {x.Value.n,5} {x.Key}  first {x.Value.first}")); o.AddRange(log);
            File.WriteAllLines("Artifacts/NewCity/sqa-" + Mode + ".txt", o);
        }
    }
}
#endif
