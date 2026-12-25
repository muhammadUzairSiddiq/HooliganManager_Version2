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
    /// 25 Dec: bridge command <c>showcase:home|matchday|away|police&lt;n&gt;</c>. Real play on an isolated save; at the good moments the game is slowed down and the
    /// same moment is taken from several distances (game camera angle), with the HUD and without it. Captures/Showcase/raw/&lt;mode&gt;. Pictures for the client.
    /// </summary>
    [InitializeOnLoad]
    public static class NewCityShowcase
    {
        const string Key = "HM.Showcase", ModeKey = "HM.Showcase.Mode", Save = "Artifacts/NewCity/showcase-save.json", PSave = "Artifacts/NewCity/showcase-police-save.json";
        static readonly NewCityPlayRunner runner; static readonly List<string> log = new List<string>(); static int shots;
        static string Mode => SessionState.GetString(ModeKey, "home");
        static string Dir => "Artifacts/NewCity/Captures/Showcase/raw/" + Mode + "/";
        static NewCityShowcase()
        {
            runner = new NewCityPlayRunner(Key, Run, Finish) { TimeoutSeconds = 330 };
            if (SessionState.GetBool(Key, false)) { SaveDataInLocal.EditorSaveOverride = Path.GetFullPath(Save); PoliceSave.OverridePath = Path.GetFullPath(PSave); }
        }
        public static bool Handles(string c) => c.StartsWith("showcase:");
        public static void Begin(string c)
        {
            if (EditorApplication.isPlaying) throw new InvalidOperationException("Stop Play mode first.");
            SessionState.SetString(ModeKey, c.Substring(9)); foreach (var p in new[] { Save, PSave }) if (File.Exists(p)) File.Delete(p);
            Directory.CreateDirectory(Dir); foreach (var f in Directory.GetFiles(Dir, "*.png")) File.Delete(f);
            SaveDataInLocal.EditorSaveOverride = Path.GetFullPath(Save); PoliceSave.OverridePath = Path.GetFullPath(PSave);
            var d = new PlayerData { Money = 4200, Fans = 8, PlayerName = "North City", AcceptedPrivacyPolicy = true };
            for (int i = 0; i < 8; i++) d.RecruitedAgents.Add(new AgentData("Lad " + (i + 1), i));
            d.HomeBuildings = new List<HomeBuildingState> { new HomeBuildingState { site = 0, level = 1, complete = true }, new HomeBuildingState { site = 1, level = 2, complete = true } };
            if (Mode == "away") { d.CurrentLevel = 2; d.LastSelectedDestination = "North End"; d.SelectedAwayAgentIds = d.RecruitedAgents.Select(a => a.AgentId).ToList(); d.ActiveAwayAgentIds = new List<string>(d.SelectedAwayAgentIds); }
            SaveDataInLocal.DataSave(d); runner.Begin();
        }
        static void Say(string s) { log.Add(s); File.WriteAllLines("Artifacts/NewCity/showcase.txt.live", log); }

        /// <summary>The same moment from several distances. The normal camera script is off for that time.</summary>
        static IEnumerator Take(string name, Func<Vector3> focus, params float[] dist)
        {
            var cam = Camera.main; if (!cam) yield break; float ts = Time.timeScale; Time.timeScale = .02f;
            var off = new List<Behaviour>(); if (CameraPanTouchOnly.Instance && CameraPanTouchOnly.Instance.enabled) off.Add(CameraPanTouchOnly.Instance); if (CityCameraRig.Instance && CityCameraRig.Instance.enabled) off.Add(CityCameraRig.Instance);
            foreach (var b in off) b.enabled = false; var pos = cam.transform.position; var rot = cam.transform.rotation;
            foreach (float d in dist)
            {
                cam.transform.position = focus() + Vector3.up - cam.transform.up * d * .06f - cam.transform.forward * d; NewCityHooligan.RefreshDisplayScale(); Time.timeScale = .3f; yield return .9f; Time.timeScale = .02f;
                shots++; string n = $"{Dir}{shots:00}_{name}_{d:0}"; ScreenCapture.CaptureScreenshot(n + ".png"); yield return .35f;
                var hud = UnityEngine.Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None).Where(c => c.isRootCanvas && c.enabled && c.renderMode != RenderMode.WorldSpace).ToList();
                foreach (var c in hud) c.enabled = false; yield return .15f; ScreenCapture.CaptureScreenshot(n + "_clean.png"); yield return .35f; foreach (var c in hud) if (c) c.enabled = true;
            }
            cam.transform.SetPositionAndRotation(pos, rot); foreach (var b in off) if (b) b.enabled = true; Time.timeScale = ts; Say("took " + name);
        }

        static IEnumerator Run()
        {
            log.Clear(); shots = 0; if (Mode.StartsWith("police")) { yield return Police(int.Parse(Mode.Substring(6))); yield break; }
            CityGameplay.HomeMode = Mode != "away"; NewCityHooligan.Begin(Mode == "matchday" ? CityAreaId.A2_StadiumQuarter : Mode == "away" ? CityAreaId.A4_RailwayStationYard : CityAreaId.A1_MarketStreet);
            yield return NewCityPlayRunner.Until(() => BattleManager.instance && BattleManager.instance.BattleActive && AgentSelectionManager.instance && CityGameplay.Instance, 200); yield return 5f;
            var sel = AgentSelectionManager.instance; var bm = BattleManager.instance; var pan = CameraPanTouchOnly.Instance; var turf = StreetTurfDirector.Instance;
            List<AgentController> Lads() => bm.PlayerAgents.Where(a => a && a.IsAlive).ToList();
            Vector3 Mid() { var l = Lads(); var c = Vector3.zero; foreach (var a in l) c += a.transform.position; return l.Count > 0 ? c / l.Count : c; }
            if (Mode == "away")
            {   // off the train, then through the fan zone
                sel.SelectAll(false); yield return .5f; yield return Take("arrive", Mid, 13f, 15f);
                var places = CityGameplay.Instance.Locations.OrderBy(p => Mathf.Abs(Vector3.Distance(p, Mid()) - 45f)).ToList(); sel.CommandSelectedMoveTo(places[0]); yield return 7f; sel.CommandSelectedMoveTo(places[1]);
                for (int i = 0; i < 3; i++) { yield return 3f; pan?.TutorialShot(Mid(), 26f); yield return Take("walk" + i, Mid, 22f, 27f); }
            }
            var corners = turf ? turf.Corners.Where(c => !c.ours).OrderByDescending(c => c.lads.Count(e => e && e.IsAlive)).ToList() : new List<StreetTurfDirector.Corner>();
            foreach (var c in corners) Say($"corner {c.name} {c.firm} {c.lads.Count(e => e && e.IsAlive)} at {c.point:F0}");
            int no = 0;
            foreach (var c in corners.Where(c => (c.point - Mid()).sqrMagnitude < 14400f).Take(1))
            {
                no++; var foe = c.lads.Where(e => e && e.IsAlive).ToList(); if (foe.Count == 0) continue; var fc = Vector3.zero; foreach (var e in foe) fc += e.transform.position; fc /= foe.Count;
                // the open side: the longest free way from the corner
                Vector3 dir = Vector3.forward; float best = -1; for (int i = 0; i < 16; i++) { var d = Quaternion.Euler(0, i * 22.5f, 0) * Vector3.forward; float len = NavMesh.Raycast(fc, fc + d * 40f, out var h, NavMesh.AllAreas) ? h.distance : 40f; if (len > best) { best = len; dir = d; } }
                void Place(float far) { var side = Vector3.Cross(Vector3.up, dir); int k = 0; foreach (var a in Lads()) { var p = fc + dir * (far + (k / 4) * 1.7f) + side * ((k % 4 - 1.5f) * 1.7f); if (NavMesh.SamplePosition(p, out var h, 3f, NavMesh.AllAreas)) { a.GetComponent<NavMeshAgent>().Warp(h.position); a.transform.rotation = Quaternion.LookRotation(-dir); } k++; } }
                sel.SelectAll(false); Place(Mathf.Min(26f, best - 4f)); pan?.TutorialShot(Mid(), 26f); yield return 1.2f;
                sel.CommandSelectedMoveTo(fc + dir * 9f); yield return 1.6f; yield return Take("march" + no, () => Mid() - dir * 3f, 22f, 30f);
                Place(9f); yield return .8f; sel.SelectAll(false); pan?.TutorialShot(fc + dir * 4f, 24f); string firm = foe[0].firmName;
                WorldChoiceBar.Present(foe[0].transform, firm, ("FIGHT", new Color(.72f, .14f, .14f), () => bm.AttackGang(firm)), ("PAY", LandscapeUI.Gold, () => { }), ("MOVE ON", new Color(.16f, .38f, .62f), () => { }));
                yield return 1.2f; yield return Take("choice" + no, () => fc + dir * 5f, 21f, 25f, 29f);
                var card = UnityEngine.Object.FindAnyObjectByType<HooliganManager.UIKit.Wp15.Wp15ChoiceCard>(); if (card) card.Buttons[0].onClick.Invoke(); else bm.AttackGang(firm);
                Vector3 Fight() { var l = foe.Where(e => e && e.IsAlive).Select(e => e.transform.position).Concat(Lads().Select(a => a.transform.position)).Where(p => (p - fc).sqrMagnitude < 200f).ToList(); if (l.Count == 0) return fc; var x = Vector3.zero; foreach (var p in l) x += p; return x / l.Count; }
                for (int i = 0; i < 4; i++) { yield return i == 0 ? 2.6f : 1.5f; Say($"fight {no}.{i}: {foe.Count(e => e && e.IsAlive)} rivals up"); yield return Take("fight" + no + i, Fight, 17f, 23f); }
                float end = Time.realtimeSinceStartup + 14f; Time.timeScale = 2.5f; while (foe.Any(e => e && e.IsAlive) && Time.realtimeSinceStartup < end) { pan?.TutorialShot(Fight(), 26f); yield return .3f; } Time.timeScale = 1f;
                sel.SelectAll(false); sel.CommandSelectedMoveTo(c.point); yield return 5f; yield return Take("held" + no, () => c.point, 22f, 30f); if (shots > 60) break;
            }
            if (Mode == "matchday") foreach (var c in bm.EnemyAgents.Where(e => e && e.IsHomeMatchdaySupporter).Take(1)) { pan?.TutorialShot(c.transform.position, 30f); yield return 1.5f; yield return Take("crowd", () => c.transform.position, 22f, 34f, 46f); }
        }

        static IEnumerator Police(int mission)
        {
            var c = PoliceCareer.NewCareer(); c.lesson = 10; c.tutorialDone = true; c.mission = Mathf.Max(1, mission); PoliceSave.Save(c); PoliceLessons.Force = null;
            yield return NewCityPlayRunner.Until(() => AreaLoader.Instance && CityCameraRig.Instance, 60); yield return NewCityPlayRunner.Until(() => !AreaLoader.Instance.IsLoading && AreaLoader.Instance.CurrentArea, 120);
            PoliceMode.Run(PoliceCampaign.Get(mission).Area); yield return NewCityPlayRunner.Until(() => PoliceMode.Op && PoliceMode.Hud && !AreaLoader.Instance.IsLoading, 180);
            if (PoliceMode.Op.MissionNo != mission) { PoliceMode.RunMission(mission); yield return 1f; yield return NewCityPlayRunner.Until(() => PoliceMode.Op && PoliceMode.Hud && PoliceMode.Op.MissionNo == mission && !AreaLoader.Instance.IsLoading, 180); }
            var op = PoliceMode.Op; var hud = PoliceMode.Hud; yield return 2f; hud.DeployTap(); yield return 1.5f;
            if (op.Teams.Count > 0) yield return Take("team", () => op.Teams[0].Centre, 16f, 26f);
            var sent = new HashSet<PoliceOperation.Marker>(); int calls = 0, chase = 0, lines = 0; bool door = false; float began = Time.realtimeSinceStartup, chaseAt = 0, lineAt = 0; Time.timeScale = 1.6f;
            while (op && !op.Finished && Time.realtimeSinceStartup - began < 210f && shots < 26)
            {
                var van = op.Vans.FirstOrDefault(v => v && v.DoorsOpen); if (van && !door) { door = true; yield return Take("van", () => van.transform.position, 13f, 18f); }
                if (op.ChasePoint is Vector3 at && chase < 3 && Time.realtimeSinceStartup > chaseAt) { chase++; yield return .8f; yield return Take("chase", () => op.ChasePoint ?? at, 14f, 20f); chaseAt = Time.realtimeSinceStartup + 3f; }
                var big = PoliceOperation.Groups.Where(g => g && !g.Dispersed && g.LiveCount >= 8 && op.Teams.Any(t => (t.Centre - g.Centre).sqrMagnitude < 200f)).OrderByDescending(g => g.LiveCount).FirstOrDefault();
                if (big && lines < 3 && Time.realtimeSinceStartup > lineAt) { lines++; yield return Take("crowd", () => big.Centre, 20f, 30f); lineAt = Time.realtimeSinceStartup + 14f; }
                var m = op.Markers.FirstOrDefault(x => !x.Done && x.Send != null && !sent.Contains(x));
                if (m != null && op.ChasePoint == null)
                {
                    sent.Add(m); if (op.Selected) op.Deselect(); CityCameraRig.Instance.SetDistance(28f, true); CityCameraRig.Instance.FocusOn(m.Position, true); CityCameraRig.Instance.ApplyPose(); op.TapMarker(m); yield return .8f;
                    if (calls++ < 2) yield return Take("call", () => m.Position, 18f, 26f); hud.ContextTap(0); Say("SEND " + m.Text); yield return 2f;
                }
                yield return .2f;
            }
            Time.timeScale = 1f;
        }
        static void Finish(string error)
        {
            Time.timeScale = 1f; SaveDataInLocal.EditorSaveOverride = null; PoliceSave.OverridePath = null; log.Insert(0, $"SHOWCASE {Mode}: {shots} moments, runner {error ?? "ok"}  {DateTime.Now:s}"); File.WriteAllLines("Artifacts/NewCity/showcase.txt", log);
        }
    }
}
#endif
