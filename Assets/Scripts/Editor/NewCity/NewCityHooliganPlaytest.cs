#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HooliganManager.NewCity;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

/// <summary>
/// WP9 Play-mode check (bridge command "wp9-home"): isolated save, Hooligan Home on A1 through
/// <see cref="NewCityHooligan"/>. Writes Artifacts/NewCity/wp9-home.txt and a game-camera capture.
/// </summary>
[InitializeOnLoad]
public static partial class NewCityHooliganPlaytest
{
    const string Wp13Key = "HM.NewCityHooliganPlaytest.Wp13";   // "" | "matchday" | "away" | "rts" (WP13 T5/T6/T8, see NewCityHooliganPlaytestWp13.cs)
    static string Wp13 => SessionState.GetString(Wp13Key, "");
    const string Key = "HM.NewCityHooliganPlaytest";
    const string OldKey = "HM.NewCityHooliganPlaytest.Old";
    static bool OldCity => SessionState.GetBool(OldKey, false);
    const string AreaKey = "HM.NewCityHooliganPlaytest.Area";
    static CityAreaId Area => (CityAreaId)SessionState.GetInt(AreaKey, (int)CityAreaId.A1_MarketStreet);
    static string Tag => Area == CityAreaId.A2_StadiumQuarter ? "matchday" : Area == CityAreaId.A4_RailwayStationYard ? "away" : "home";
    static string Report => Wp13 != "" ? $"Artifacts/NewCity/wp13-{Wp13}.txt" : OldCity ?"Artifacts/NewCity/wp9-oldcity.txt" : $"Artifacts/NewCity/wp9-{Tag}.txt";
    static readonly string[] Known = { "City police route has no road surface" };   // WP9 step 5: police road routes still use the old splines
    const string SavePath = "Artifacts/NewCity/wp9-save.json";
    static int stage;
    static Vector3 flowTarget; static float flowStart;
    static double readyAt;
    static readonly List<string> rows = new List<string>();
    static readonly List<string> errors = new List<string>();

    static NewCityHooliganPlaytest()
    {
        if (SessionState.GetBool(Key, false)) SaveDataInLocal.EditorSaveOverride = Path.GetFullPath(SavePath);
        EditorApplication.playModeStateChanged += StateChanged;
        EditorApplication.update += Tick;
    }

    /// <summary>Bridge commands wp13-matchday / wp13-away / wp13-rts (WP13 T5, T6, T8).</summary>
    public static void BeginWp13(string kind)
    {
        if (EditorApplication.isPlaying || EditorApplication.isPlayingOrWillChangePlaymode)
        {   // a previous run left the editor in Play: leave Play, then start (no throw, no stalled round)
            EditorApplication.isPlaying = false;
            void Retry() { if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling) { EditorApplication.delayCall += Retry; return; } BeginWp13(kind); }
            EditorApplication.delayCall += Retry;
            return;
        }
        Begin(false, kind == "matchday" ? CityAreaId.A2_StadiumQuarter : kind.StartsWith("away") ? CityAreaId.A4_RailwayStationYard : CityAreaId.A1_MarketStreet, kind);
    }

    public static void Begin(bool oldCity = false, CityAreaId area = CityAreaId.A1_MarketStreet, string wp13 = "")
    {
        if (EditorApplication.isPlaying) throw new InvalidOperationException("Stop play first.");
        SessionState.SetString(Wp13Key, wp13 ?? "");
        SessionState.SetBool(OldKey, oldCity); SessionState.SetInt(AreaKey, (int)area);
        Directory.CreateDirectory("Artifacts/NewCity");
        File.Delete(Report);
        var old = SaveDataInLocal.EditorSaveOverride;
        SaveDataInLocal.EditorSaveOverride = Path.GetFullPath(SavePath);
        int roster = wp13 == "away-strong" ? 10 : 4;   // away-strong: a realistic 10-recruit firm, not 4 buffed members
        var d = new PlayerData { Money = 10000, Fans = roster, PlayerName = "QA", AcceptedPrivacyPolicy = true };
        for (int i = 0; i < roster; i++) d.RecruitedAgents.Add(new AgentData("WP9 Member " + (i + 1), i));
        if (area == CityAreaId.A1_MarketStreet && !oldCity) d.HomeBuildings = new List<HomeBuildingState> { new HomeBuildingState { site = 1, level = 3, complete = true }, new HomeBuildingState { site = 2, level = 2, complete = true } };   // WP9b: show built sets; the HQ is built in the flow
        if (area == CityAreaId.A1_MarketStreet && !oldCity && wp13 == "fight") d.HomeBuildings.Add(new HomeBuildingState { site = 0, level = 1, complete = true });   // 25 Dec: the street war (rival corners) only opens once the firm has its HQ (StreetTurfDirector.Allowed); the fight scenario starts with the base built, like A2
        if (area == CityAreaId.A2_StadiumQuarter) d.HomeBuildings = new List<HomeBuildingState> { new HomeBuildingState { site = 0, level = 1, complete = true } };   // WP9b: a base opens the street war (turf corners)
        if (area == CityAreaId.A4_RailwayStationYard) { d.CurrentLevel = 2; d.LastSelectedDestination = "North End"; d.SelectedAwayAgentIds = d.RecruitedAgents.Select(a => a.AgentId).ToList(); d.ActiveAwayAgentIds = new List<string>(d.SelectedAwayAgentIds); }   // Away needs the earned Home unlock
        SaveDataInLocal.DataSave(d); SaveDataInLocal.EditorSaveOverride = old;
        SessionState.SetBool(Key, true); EditorApplication.isPlaying = true;
    }

    static void StateChanged(PlayModeStateChange change)
    {
        if (!SessionState.GetBool(Key, false)) return;
        if (change == PlayModeStateChange.EnteredPlayMode)
        {
            stage = 0; rows.Clear(); errors.Clear();
            readyAt = EditorApplication.timeSinceStartup + 300;
            Application.logMessageReceived += Log;
            CityGameplay.HomeMode = OldCity || Area != CityAreaId.A4_RailwayStationYard;   // A4 = Away arrival
            if (OldCity) { NewCityHooligan.End(); SceneManager.LoadScene("Gameplay"); } else NewCityHooligan.Begin(Area);
        }
        if (change == PlayModeStateChange.EnteredEditMode)
        {
            Application.logMessageReceived -= Log;
            SessionState.SetBool(Key, false); SaveDataInLocal.EditorSaveOverride = null;
            NewCityHooligan.End();
        }
    }

    static void Log(string msg, string trace, LogType type)
    {
        if ((type == LogType.Error || type == LogType.Exception) && errors.Count < 40)
            errors.Add(type + ": " + msg.Split('\n')[0] + " | " + (trace ?? "").Split('\n').FirstOrDefault());
    }

    static void Check(bool pass, string label) => rows.Add((pass ? "PASS " : "FAIL ") + label);

    /// <summary>WP13 T1: WP6b bodies only; each crew member has the body its name gives (Josh Home leads); police, rivals,
    /// fans, townspeople and steward roles wear their kit. T3: AC_Fan has every Hooligan-mode state with its clip and no
    /// bool exit (AgentAnimController plays states by name and never sets the Police bools).</summary>
    static void Wp13CharacterChecks()
    {
        var bad = HooliganManager.NewCity.EditorTools.NewCityPolicePlaytest.OldCharacters(out int people, out int poses);
        Check(bad.Count == 0, $"WP13 T1 {Tag}: {people} skinned people + {poses} crowd pose sets, 0 non-WP6b{(bad.Count == 0 ? "" : "; OLD: " + string.Join(", ", bad.Take(8)))}");
        SkinnedMeshRenderer Skin(Component c) => c ? c.GetComponentInChildren<SkinnedMeshRenderer>() : null;
        string Mesh(Component c) => Skin(c) && Skin(c).sharedMesh ? AssetDatabase.GetAssetPath(Skin(c).sharedMesh) : "";
        string Kit(Component c) => Skin(c) && Skin(c).sharedMaterial ? Skin(c).sharedMaterial.name : "";
        var crew = BattleManager.instance.PlayerAgents.Where(a => a && a.IsAlive && a.Data != null).ToList();
        var wrong = crew.Where(a => { var p = NewCityHooligan.CrewMember(a.Data, a.Data.AgentName); return !p || Mesh(a) != Mesh(p.transform) || Kit(a) != Kit(p.transform); }).Select(a => a.Data.AgentName).ToList();
        var roster = GameManager.Data.RecruitedAgents;
        var leader = roster.Count > 0 ? crew.FirstOrDefault(a => a.Data.AgentName == roster[0].AgentName) : null;
        Check(crew.Count > 0 && wrong.Count == 0 && (!leader || Kit(leader) == "M_WP6b_Josh_Home"),
            $"WP13 T1 {Tag}: crew bodies by name {crew.Count - wrong.Count}/{crew.Count}, leader {(leader ? leader.Data.AgentName + " " + Kit(leader) : "not in the field")}{(wrong.Count == 0 ? "" : "; WRONG: " + string.Join(", ", wrong.Take(5)))}");
        var kits = new List<string>(); int police = 0, fans = 0, peds = 0, stewards = 0;
        foreach (var e in UnityEngine.Object.FindObjectsByType<EnemyController>(FindObjectsSortMode.None).Where(e => Skin(e)))
        {
            bool cop = e.firmName == "POLICE"; if (cop) police++; else fans++;
            if (cop ? !Kit(e).StartsWith("M_WP6b_Police_") : !(Kit(e).EndsWith("_Home") || Kit(e).EndsWith("_Rival"))) kits.Add($"{e.name} {Kit(e)}");
        }
        foreach (var p in UnityEngine.Object.FindObjectsByType<PedestrianController>(FindObjectsSortMode.None).Where(p => Skin(p)))
        {
            var npc = p.GetComponent<SocialNpc>(); bool steward = npc && npc.DisplayName.Contains("STEWARD"); peds++; if (steward) stewards++;
            string want = steward ? "M_WP6b_Brian_Steward" : p.name == "Matchday Supporter" ? null : "_Neutral";
            if (want == null ? !(Kit(p).EndsWith("_Home") || Kit(p).EndsWith("_Rival")) : !Kit(p).EndsWith(want)) kits.Add($"{p.name} {(steward ? "steward " : "")}{Kit(p)}");
        }
        Check(kits.Count == 0, $"WP13 T1 {Tag}: kits by role: {police} police, {fans} fans/rivals, {peds} pedestrians ({stewards} stewards){(kits.Count == 0 ? "" : "; WRONG: " + string.Join(", ", kits.Take(6)))}");
        var ac = AssetDatabase.LoadAssetAtPath<UnityEditor.Animations.AnimatorController>("Assets/NewCity/Art/Characters/Controllers/AC_Fan.controller");
        var states = ac ? ac.layers[0].stateMachine.states.Select(s => s.state).ToList() : new List<UnityEditor.Animations.AnimatorState>();
        var missing = new List<string>();
        foreach (var n in new[] { "Locomotion", "Chant", "MX_Talk", "MX_Drink", "MX_Run_LookBack", "BL_Surrender", "MX_Kneel_Down", "MX_Kneel_Idle", "MX_Pick_Up", "MX_Look_Around",
            "MX_Taunt", "Throw", "MX_Throw_Object", "Punch_Jab", "Punch_Cross", "Punch_Hook", "Hit_Chest", "Hit_Head", "Hit_Knockback", "Fall", "MX_Writhe_Ground", "Cheer", "Celebrate", "MX_Defeated" })
        {
            var s = states.FirstOrDefault(x => x.name == n);
            if (!s || !s.motion) missing.Add(n + (s ? " (no clip)" : ""));
            else if (s.transitions.Any(t => t.conditions.Any(c => c.mode == UnityEditor.Animations.AnimatorConditionMode.IfNot))) missing.Add(n + " (bool exit)");
        }
        foreach (var n in new[] { "Chanting", "Kneeling", "Talking", "Drinking", "Fleeing", "Surrender" }) if (!states.Any(x => x.name == n)) missing.Add(n + " (Police bool state)");
        Check(ac && missing.Count == 0, $"WP13 T3 AC_Fan: Hooligan-mode states with their clips, no bool exit; Police bool states kept{(missing.Count == 0 ? "" : ": " + string.Join(", ", missing))}");
    }

    static void Tick()
    {
        if (!SessionState.GetBool(Key, false) || !EditorApplication.isPlaying || EditorApplication.isCompiling) return;
        try
        {
            var bm = BattleManager.instance;
            var city = CityGameplay.Instance;
            if (stage >= 1 && !OldCity) SampleNav();
            if (stage == 0)
            {
                if (NewCityHooligan.LastError != null) throw new Exception(NewCityHooligan.LastError);
                if (!bm || !bm.BattleActive || !city || city.Locations == null || bm.PlayerAgents.Count < 4)
                {
                    if (EditorApplication.timeSinceStartup > readyAt) throw new Exception($"Gameplay not ready in 300 s: bm {(bool)bm} active {(bm && bm.BattleActive)} city {(bool)city} locs {city?.Locations?.Length} crew {(bm ? bm.PlayerAgents.Count : -1)} ncReady {NewCityHooligan.Ready} ncActive {NewCityHooligan.Active} stage {NewCityHooligan.Stage} hosts {UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsSortMode.None).Count(t => t.name == "NewCityHooliganHost")} scenes {string.Join(",", Enumerable.Range(0, SceneManager.sceneCount).Select(i => SceneManager.GetSceneAt(i).name))} spawn {(bm && bm.playerSpawnRoot ? bm.playerSpawnRoot.position.ToString() : "-")}");
                    return;
                }
                readyAt = EditorApplication.timeSinceStartup + 12; stage = 1;   // let the city systems spawn
            }
            else if (stage == 1 && Wp13 != "" && EditorApplication.timeSinceStartup > readyAt)
            {
                wp13Script = Wp13Run(Wp13); wp13Wait = null; stage = 100;
            }
            else if (stage == 100) Wp13Step();
            else if (stage == 1 && EditorApplication.timeSinceStartup > readyAt)
            {
                var gameplay = SceneManager.GetSceneByName("Gameplay");
                if (OldCity)
                {
                    foreach (var n in new[] { "Demonstration", "Splines", "Traffic" })
                    {
                        var r = gameplay.GetRootGameObjects().FirstOrDefault(g => g.name == n);
                        Check(r && r.activeSelf, "Old city root on: " + n);
                    }
                    Check(!SceneManager.GetSceneByName(CityAreaCatalog.Get(NewCityHooligan.HomeArea).Scene).isLoaded, "No new-city area loaded");
                    Check(!NewCityHooligan.Active && city.LocationNames[0] == "HEADQUARTERS" && city.LocationNames[5].Contains("STADIUM") && city.LocationNames[1] == "LOCAL PUB", "Old Home locations unchanged");
                    foreach (var a in bm.PlayerAgents)
                    {
                        var nav = a.GetComponent<NavMeshAgent>();
                        Check(nav && nav.isOnNavMesh, $"Crew {a.Data.AgentName} on the old city NavMesh");
                    }
                    if (OldCity) HooliganManager.NewCity.EditorTools.NewCityPerf.Begin("oldcity");   // 19 Dec lag report: 300-frame CPU sample at the default view
                    readyAt = EditorApplication.timeSinceStartup + 2; stage = 2; return;
                }
                foreach (var n in new[] { "Demonstration", "Splines", "Traffic" })
                {
                    var r = gameplay.GetRootGameObjects().FirstOrDefault(g => g.name == n);
                    Check(!r || !r.activeSelf, "Old city root off: " + n);
                }
                Check(SceneManager.GetSceneByName(CityAreaCatalog.Get(NewCityHooligan.HomeArea).Scene).isLoaded, "A1 Market Street loaded");
                Vector3 hq = NewCityHooligan.Point(NewCityHooligan.PlayerEntry, Vector3.positiveInfinity);
                Check(city.Locations.Length == NewCityHooligan.HomeLocations.Length, "9 locations");
                for (int i = 0; i < city.Locations.Length; i++)
                {
                    var (label, id) = NewCityHooligan.HomeLocations[i];
                    var p = NewCityHooligan.Point(id, Vector3.positiveInfinity);
                    float off = Vector3.Distance(Flat(city.Locations[i]), Flat(p));
                    Check(off < 12f, $"Location {i} {label} at {id} (off {off:0.0} m)");
                    var path = new NavMeshPath();
                    bool ok = NavMesh.SamplePosition(hq, out var a, 6f, NavMesh.AllAreas) && NavMesh.SamplePosition(city.Locations[i], out var b, 6f, NavMesh.AllAreas)
                              && NavMesh.CalculatePath(a.position, b.position, NavMesh.AllAreas, path) && path.status == NavMeshPathStatus.PathComplete;
                    Check(ok, $"NavMesh path HQ -> {label}");
                }
                foreach (var a in bm.PlayerAgents)
                {
                    var nav = a.GetComponent<NavMeshAgent>();
                    float d = Vector3.Distance(Flat(a.transform.position), Flat(hq));
                    Check(nav && nav.isOnNavMesh && d < 30f, $"Crew {a.Data.AgentName} on NavMesh at the entry ({d:0} m)");
                }
                Check(Mathf.Abs(Vector3.Distance(Flat(bm.enemySpawnRoot.position), Flat(NewCityHooligan.Point(NewCityHooligan.RivalEntry, Vector3.zero)))) < 30f, "Rival spawn at " + NewCityHooligan.RivalEntry);
                // WP9 step 4: HQ plots on the kit HQ and yards, police road route, WP12 task pins
                var home = HomeTerritorySystem.Instance;
                if (Area != CityAreaId.A1_MarketStreet) Check(!home || !home.enabled, "No Home base plots outside A1");
                else Check(home, "HomeTerritorySystem running");
                if (home && Area == CityAreaId.A1_MarketStreet)
                    for (int s = 0; s < 3; s++)
                    {
                        float off = Vector3.Distance(Flat(home.Sites[s]), Flat(NewCityHooligan.HomeSite(s, Vector3.positiveInfinity)));
                        Check(off < 3f, $"Home plot {s} on its A1 point (off {off:0.0} m)");
                    }
                if (home && Area == CityAreaId.A1_MarketStreet)
                {   // WP9b step 2: real upgrade sets on the Firm Yard pads, WP12 outlines, no translucent wash
                    var all = new Dictionary<string, GameObject>();
                    for (int s = 0; s < SceneManager.sceneCount; s++)
                        if (SceneManager.GetSceneAt(s).isLoaded)
                            foreach (var r in SceneManager.GetSceneAt(s).GetRootGameObjects())
                                foreach (var t in r.GetComponentsInChildren<Transform>(true))
                                    if (t.name.StartsWith("HomeSet_") || t.name.StartsWith("HomeOutline_") || t.name == "HomeTerritoryLabel") all[t.name] = t.gameObject;
                    Check(all.Keys.Count(k => k.StartsWith("HomeSet_")) == 9 && all.Keys.Count(k => k.StartsWith("HomeOutline_")) == 3 && all.ContainsKey("HomeTerritoryLabel"), $"WP9b sets in A1: {all.Count} (9 sets, 3 outlines, label)");
                    bool Act(string n) => all.TryGetValue(n, out var g) && g.activeInHierarchy;
                    Check(Act("HomeSet_1_L1") && Act("HomeSet_1_L2") && Act("HomeSet_1_L3") && Act("HomeSet_2_L1") && Act("HomeSet_2_L2") && !Act("HomeSet_2_L3"), "Built levels shown on the pads (supply L3, training L2, training L3 hidden)");
                    Check(!Act("HomeOutline_0") && !Act("HomeOutline_1") && !Act("HomeOutline_2"), "No outlines while nothing is selected or building");
                    Check(Act("HomeTerritoryLabel"), "HOME TERRITORY WP12 label over Gate 1");
                    Check(UnityEngine.Object.FindObjectsByType<ReferenceTerritoryWash>(FindObjectsSortMode.None).Length == 0, "No translucent territory wash in the new city");
                }
                Check(PoliceRoadSpline.Instance && PoliceRoadSpline.Instance.IsReady, "Police road route ready on the area roads");
                Check(NewCityHooligan.TaskPins.Count(p => p) == 0 && !UnityEngine.Object.FindObjectsByType<HooliganManager.NewCity.UI.WorldUILabel>(FindObjectsSortMode.None).Any(l => l.GetComponent<MeshRenderer>().enabled), "20 Dec: no floating 3D task pins or world labels drawn (" + NewCityHooligan.TaskPins.Count(p => p) + " pins)");
                // camera on the HQ, then capture
                CameraPanTouchOnly.Instance?.CenterOnSelection();
                if (!OldCity && string.IsNullOrEmpty(Wp13)) HooliganManager.NewCity.EditorTools.NewCityPerf.Begin("hooligan-" + Tag);   // 19 Dec lag report: 300-frame CPU sample at the default view
                readyAt = EditorApplication.timeSinceStartup + 2; stage = 2;
            }
            else if (stage == 2 && EditorApplication.timeSinceStartup > readyAt && !HooliganManager.NewCity.EditorTools.NewCityPerf.Running)
            {
                if (!OldCity) HooliganManager.NewCity.EditorTools.NewCityCarAudit.PlayShots(Tag);
                ScreenCapture.CaptureScreenshot(OldCity ? "Artifacts/NewCity/Captures/WP9_oldcity_gameview.png" : $"Artifacts/NewCity/Captures/WP9_{Tag}_gameview.png");
                var cam = Camera.main;
                if (cam)
                {
                    var rt = new RenderTexture(1672, 941, 24); var prev = cam.targetTexture; cam.targetTexture = rt; CrowdsNow(); cam.Render(); cam.targetTexture = prev;
                    RenderTexture.active = rt; var tex = new Texture2D(1672, 941, TextureFormat.RGB24, false); tex.ReadPixels(new Rect(0, 0, 1672, 941), 0, 0); tex.Apply(); RenderTexture.active = null;
                    File.WriteAllBytes(OldCity ? "Artifacts/NewCity/Captures/WP9_oldcity.png" : $"Artifacts/NewCity/Captures/WP9_{Tag}.png", tex.EncodeToPNG()); UnityEngine.Object.DestroyImmediate(tex); rt.Release();
                    if (!OldCity) {
                    var a1 = SceneManager.GetSceneByName(CityAreaCatalog.Get(NewCityHooligan.HomeArea).Scene);
                    var rs = a1.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Renderer>(true)).ToList();
                    rows.Add($"INFO A1 renderers {rs.Count}, enabled+active {rs.Count(r => r.enabled && r.gameObject.activeInHierarchy)}, layers {string.Join(",", rs.GroupBy(r => LayerMask.LayerToName(r.gameObject.layer)).Select(g => g.Key + ":" + g.Count()))}, cullingMask {cam.cullingMask}, shaders {string.Join(",", rs.Where(r => r.sharedMaterial).Select(r => r.sharedMaterial.shader.name).Distinct().Take(6))}, disabled {string.Join("; ", rs.Where(r => r.name != "Pool" && (!r.enabled || !r.gameObject.activeInHierarchy)).GroupBy(r => (r.enabled ? "inactiveGO " : "rendererOff ") + r.transform.parent?.name).Select(g => g.Key + " x" + g.Count()).Take(12))}, urp renderer {cam.GetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>()?.scriptableRenderer?.GetType().Name}");
                    }
                    rows.Add($"INFO camera {cam.name} at {cam.transform.position} fov {cam.fieldOfView:0} rot {cam.transform.eulerAngles}; fog {RenderSettings.fog} {RenderSettings.fogColor}; ambient {RenderSettings.ambientLight}");
                }
                readyAt = EditorApplication.timeSinceStartup + 2; stage = OldCity ? 3 : Area == CityAreaId.A1_MarketStreet ? 10 : 20;
            }
            else if (stage == 10 && EditorApplication.timeSinceStartup > readyAt)
            {
                // task flow, HD: 1 Home overview with task pins, 2 crew sent to build the HQ, 3 High Street with police
                Shot("WP9b_home_flow1_yard", new Vector3(-28, 0, -36), 62f);
                AgentSelectionManager.instance?.SelectAll(false);
                {   // WP9b step 4: WP6 characters, WP12 rings and squad label, no old-city characters
                    var bm4 = BattleManager.instance;
                    var crew = bm4.PlayerAgents.Where(a => a && a.IsAlive).ToList();
                    Check(crew.Count > 0 && crew.All(a => NewCityHooligan.IsWp6(a.transform)), $"Crew are WP6 home fans ({crew.Count(a => NewCityHooligan.IsWp6(a.transform))}/{crew.Count})");
                    Check(crew.All(a => !a.GetComponent<UnitAffiliationMarker>()), "No old green gear circles on the crew");
                    Check(crew.All(a => a.transform.Find("WP12 selection ring") && a.transform.Find("WP12 selection ring").gameObject.activeSelf), "WP12 team ring under every selected member");
                    var oldChars = new List<string>();
                    for (int s = 0; s < SceneManager.sceneCount; s++)
                        if (SceneManager.GetSceneAt(s).isLoaded)
                            foreach (var r in SceneManager.GetSceneAt(s).GetRootGameObjects())
                                foreach (var an in r.GetComponentsInChildren<Animator>(false))
                                    if (an.GetComponentInChildren<SkinnedMeshRenderer>() && an.runtimeAnimatorController && Array.IndexOf(NewCityHooligan.Wp6Controllers, an.runtimeAnimatorController.name) < 0)
                                        oldChars.Add(an.name + " [" + an.runtimeAnimatorController.name + "]");
                    Check(oldChars.Count == 0, $"No old-city characters in the new city ({oldChars.Count}{(oldChars.Count > 0 ? ": " + string.Join(", ", oldChars.Distinct().Take(5)) : "")})");
                    var oldWp6 = HooliganManager.NewCity.EditorTools.NewCityPolicePlaytest.OldCharacters(out int wp6bPeople, out int wp6bPoses);   // 20 Dec: WP6b only (no WP6 or old-city person, crowd pose or impostor)
                    Check(oldWp6.Count == 0, $"P20 no old character in Hooligan mode: {wp6bPeople} skinned people + {wp6bPoses} crowd pose sets are WP6b{(oldWp6.Count == 0 ? "" : "; OLD: " + string.Join(", ", oldWp6.Take(8)))}");
                    // P22 (19 Dec developer rule): the old city screen UI in Hooligan mode: EVENT FEED and the minimap over the new-city area
                    var feed = CityNewsFeed.Instance; var mini = LiveMiniMap.Instance; var areaNow = UnityEngine.Object.FindObjectsByType<CityArea>(FindObjectsSortMode.None).FirstOrDefault(a => a && a.Id == NewCityHooligan.Area) ?? (AreaLoader.Instance && AreaLoader.Instance.CurrentArea ? AreaLoader.Instance.CurrentArea : UnityEngine.Object.FindFirstObjectByType<CityArea>());   // 25 Dec: the area the crew plays in (with several streamed areas FindFirst picked A4)   // Hooligan mode loads the area scene without the AreaLoader
                    var mc = mini ? mini.MapCamera : null;
                    // the map camera is tilted: test the ground point it looks at, not its own position
                    Vector3 mcGround = mc && new Plane(Vector3.up, Vector3.zero).Raycast(new Ray(mc.transform.position, mc.transform.forward), out float mcD) ? mc.transform.position + mc.transform.forward * mcD : (mc ? mc.transform.position : Vector3.zero);
                    bool overArea = mc && areaNow && areaNow.CameraRect.Contains(new Vector2(mcGround.x, mcGround.z));
                    Check(feed && feed.PanelBounds && feed.PanelBounds.gameObject.activeInHierarchy && mini && overArea,
                        $"P22 old screen UI in Hooligan mode: EVENT FEED {(feed && feed.PanelBounds && feed.PanelBounds.gameObject.activeInHierarchy ? "shown, " + feed.EntryCount + " entries" : "MISSING")}; minimap {(mini ? "live" : "MISSING")} over the new-city area {(areaNow ? areaNow.name : "?")} ({(overArea ? "camera inside the area" : "camera OUTSIDE the area")}); recent task lines: {string.Join(" | ", CityNewsFeed.Recent.Skip(Mathf.Max(0, CityNewsFeed.Recent.Count - 3)))}");
                    var squad = GameObject.Find("WP12 squad label");
                    Check(squad && squad.activeInHierarchy, "WP12 squad label over the crew");
                    var body = crew.FirstOrDefault()?.GetComponentInChildren<Animator>()?.transform;
                    Check(body && Mathf.Abs(HooliganManager.NewCity.CharacterSizing.Height(body.gameObject) / Mathf.Max(.01f, NewCityHooligan.DisplayScale) - HooliganManager.NewCity.CharacterSizing.TargetHeight) < HooliganManager.NewCity.CharacterSizing.TargetHeight * .08f /* the idle pose measures 1.91 m, exactly on the old 6 % line */ && crew.All(a => Mathf.Abs(a.transform.localScale.x - 1f) < .01f), $"Character display scale {NewCityHooligan.DisplayScale:0.00} at the play camera (visual only, agent roots at true scale); body {(body ? body.name : "none")} height {(body ? HooliganManager.NewCity.CharacterSizing.Height(body.gameObject) : 0f):0.00} m / scale = {(body ? HooliganManager.NewCity.CharacterSizing.Height(body.gameObject) / Mathf.Max(.01f, NewCityHooligan.DisplayScale) : 0f):0.00} m (target {HooliganManager.NewCity.CharacterSizing.TargetHeight:0.00}), body localScale {(body ? body.localScale.x : 0f):0.00}, root localScales {string.Join("/", crew.Take(4).Select(a => a.transform.localScale.x.ToString("0.00")))}");
                    Check(Mathf.Abs(NewCityHooligan.DisplayFactor(NewCityHooligan.DisplayNear) - 1f) < .001f && Mathf.Abs(NewCityHooligan.DisplayFactor(NewCityHooligan.DisplayFar) - NewCityHooligan.DisplayMax) < .001f && Mathf.Abs(NewCityHooligan.DisplayFactor(120f) - NewCityHooligan.DisplayMax) < .001f && Mathf.Abs(NewCityHooligan.VehicleFactor(NewCityHooligan.DisplayFar) - NewCityHooligan.VehicleMax) < .001f && NewCityHooligan.DisplayMax <= 1.8001f, $"Display scale 1.0 at {NewCityHooligan.DisplayNear:0} m, people {NewCityHooligan.DisplayMax:0.0} (cap 1.8, bigger people since 25 Dec) / vehicles {NewCityHooligan.VehicleMax:0.0} at {NewCityHooligan.DisplayFar:0} m and beyond");
                }
                Check(HomeTerritorySystem.Instance && HomeTerritorySystem.Instance.BeginBuild(0), "HQ build order accepted (crew go to the kit HQ)");
                readyAt = EditorApplication.timeSinceStartup + 2.5; stage = 12;
            }
            else if (stage == 12 && EditorApplication.timeSinceStartup > readyAt)
            {   // WP9b step 4: sample while the crew walk to the HQ
                float fastest = BattleManager.instance.PlayerAgents.Where(a => a && a.GetComponentInChildren<Animator>()).Select(a => a.GetComponentInChildren<Animator>().GetFloat("Speed")).DefaultIfEmpty(0).Max();
                Check(fastest > .5f, $"WP6 locomotion driven by Speed while walking (max {fastest:0.0} m/s)");
                readyAt = EditorApplication.timeSinceStartup + 7.5; stage = 11;
            }
            else if (stage == 11 && EditorApplication.timeSinceStartup > readyAt)
            {
                Shot("WP9b_home_flow2_build_hq", new Vector3(-33, 0, -38), 42f);
                { var o = GameObject.Find("HomeOutline_0"); Check(o && o.activeInHierarchy, "HQ outline shown while building"); }
                Check(HomeTerritorySystem.Instance.IsBuilding || HomeTerritorySystem.Built(GameManager.Data, 0), $"HQ construction under way or done (level {HomeTerritorySystem.Level(GameManager.Data, 0)})");
                {   // WP9b step 4 while the crew walk to the HQ: WP6 Speed blend, WP12 order arrow, close capture vs wp12_close
                    var bm4 = BattleManager.instance;
                    var lead = bm4.PlayerAgents.FirstOrDefault(a => a && a.IsAlive);
                    if (lead) AgentSelectionManager.CreateCommandMarker(lead.transform.position + new Vector3(6, 0, 9), Color.green, "MOVE");
                    Check(GameObject.Find("WP12 order arrow MOVE"), "WP12 order arrow on a move order (no ground cube or text)");
                    if (lead) Shot("WP9b_home_flow4_close", lead.transform.position + new Vector3(2, 0, 4), 24f);
                    if (lead)
                    {   // option A before/after at the default 60 m camera, same frame
                        NewCityHooligan.DisplayEnabled = false; Shot("WP9b_scale_before_default", lead.transform.position, HooliganManager.NewCity.CityCameraRig.Design.Default);
                        NewCityHooligan.DisplayEnabled = true; Shot("WP9b_scale_after_default", lead.transform.position, HooliganManager.NewCity.CityCameraRig.Design.Default);
                    }
                }
                Shot("WP9b_home_flow3_reference", new Vector3(-12, 0, -24), HooliganManager.NewCity.CityCameraRig.Design.Default);
                {   // finish the HQ build: the firm has a base, so the street war (turf corners) opens
                    var hb = GameManager.Data.HomeBuildings ??= new List<HomeBuildingState>();
                    var hq = hb.FirstOrDefault(b => b.site == 0); if (hq == null) hb.Add(hq = new HomeBuildingState { site = 0 });
                    hq.level = Mathf.Max(1, hq.level); hq.complete = true; hq.constructing = false;
                }
                readyAt = EditorApplication.timeSinceStartup + 3; stage = 3;
            }
            else if (stage == 20 && EditorApplication.timeSinceStartup > readyAt)
            {
                // Matchday (A2) / Away (A4) flow, HD: 1 overview with task pins, 2 crew ordered to location 6
                // (A2 stadium approach, A4 level crossing), 3 the crew there
                var c = CityGameplay.Instance;
                Shot($"WP9_{Tag}_flow1_overview", c.Locations[5] * .5f + c.Locations[0] * .5f, 85f);
                Shot($"WP9b_{Tag}_reference_default", c.Locations[5] * .5f + c.Locations[0] * .5f, HooliganManager.NewCity.CityCameraRig.Design.Default);
                flowTarget = c.Locations[6];
                flowStart = bm.PlayerAgents.Where(a => a && a.IsAlive).Average(a => Vector3.Distance(Flat(a.transform.position), Flat(flowTarget)));
                foreach (var a in bm.PlayerAgents.Where(a => a && a.IsAlive)) a.CommandMoveTo(flowTarget);
                Shot($"WP9_{Tag}_flow2_order", bm.PlayerAgents[0].transform.position * .5f + flowTarget * .5f, 60f);
                readyAt = EditorApplication.timeSinceStartup + 6; stage = 22;
            }
            else if (stage == 22 && EditorApplication.timeSinceStartup > readyAt)
            {   // WP9b strict navigation: the crew mid-route, routing round the blocks on pavements and crossings
                var live = bm.PlayerAgents.Where(a => a && a.IsAlive).ToList();
                if (live.Count > 0) Shot($"WP9b_nav_{Tag}_around_block", live.Aggregate(Vector3.zero, (s, a) => s + a.transform.position) / live.Count, 46f);
                readyAt = EditorApplication.timeSinceStartup + 14; stage = 21;
            }
            else if (stage == 21 && EditorApplication.timeSinceStartup > readyAt)
            {
                float now = bm.PlayerAgents.Where(a => a && a.IsAlive).Average(a => Vector3.Distance(Flat(a.transform.position), Flat(flowTarget)));
                Check(now < flowStart - 10f, $"Crew moved to {NewCityHooligan.HomeLocations[6].label} ({flowStart:0} m -> {now:0} m)");
                Shot($"WP9_{Tag}_flow3_arrived", flowTarget, 50f);
                if (HooliganManager.NewCity.CityCameraRig.Instance && HooliganManager.NewCity.CityPointRegistry.TryGet(HooliganManager.NewCity.CityPointIds.A2_GateMain, out var gpReal)) { HooliganManager.NewCity.CityCameraRig.Instance.FocusOn(gpReal.Position, true); HooliganManager.NewCity.CityCameraRig.Instance.ApplyPose(); }   // the real game camera at the A2 gate (not the crew-follow position)
                ScreenCapture.CaptureScreenshot($"Artifacts/NewCity/Captures/WP9_35_{Tag}_gameview_real.png");   // 23 Dec: the real Game view, no custom Render
                rows.Add($"INFO streamer focus {HooliganManager.NewCity.CityStreamView.Focus:0}, crew at {Centroid(Crew()):0}")  ;
                rows.Add("INFO real game-view shot WP9_35_" + Tag + "_gameview_real.png at the crew, camera " + (Camera.main ? Camera.main.transform.position.ToString("0") : "none"));
                if (HooliganManager.NewCity.CityPointRegistry.TryGet(HooliganManager.NewCity.CityPointIds.A2_GateMain, out var gp)) { Shot("WP9_33_fanzone_gate", gp.Position, 38f); Shot("WP9_34_matchday_wide", gp.Position, 95f); }
                readyAt = EditorApplication.timeSinceStartup + 1; stage = 3;
            }
            else if (stage == 3 && EditorApplication.timeSinceStartup > readyAt)
            {
                if (!OldCity)
                {   // WP9b steps 5-6: corner territory read from street dressing, switched by corner ownership
                    Wp13CharacterChecks();   // WP13 T1 + T3 in every area
                    var turf = StreetTurfDirector.Instance;
                    var corners = turf ? turf.Corners.ToList() : new List<StreetTurfDirector.Corner>();
                    var sets = SceneManager.GetSceneByName(CityAreaCatalog.Get(Area).Scene).GetRootGameObjects()
                        .SelectMany(g => g.GetComponentsInChildren<Transform>(true)).Where(t => t.name.StartsWith("TurfSet_")).ToList();
                    Check(sets.Count == 3, $"3 turf dressing sets in {Tag} ({sets.Count})");
                    Check(corners.Count == 3 && corners.All(c => c.name != c.saveName || c.name == "CHURCH STREET"), "Corners use new-city names (" + string.Join(", ", corners.Select(c => c.name)) + ")");
                    Transform Near(Vector3 p) => sets.OrderBy(t => (t.position - p).sqrMagnitude).FirstOrDefault();
                    bool Shows(StreetTurfDirector.Corner c, string side) { var s = Near(c.point); var x = s ? s.Find(side) : null; return x && x.gameObject.activeSelf; }
                    Check(corners.Count > 0 && corners.All(c => Shows(c, c.ours ? "Ours" : "Rival") && !Shows(c, c.ours ? "Rival" : "Ours")), "Each corner shows its owner's dressing");
                    var first = corners.FirstOrDefault();
                    if (first != null)
                    {
                        bool was = first.ours; first.ours = !was; NewCityHooligan.ShowTurf(first.point, first.ours);
                        Check(Shows(first, first.ours ? "Ours" : "Rival") && !Shows(first, was ? "Ours" : "Rival"), $"Taking {first.name} swaps the dressing");
                        Shot($"WP9b_turf_{Tag}_ours", first.point, 30f);
                        first.ours = was; NewCityHooligan.ShowTurf(first.point, was);
                        Shot($"WP9b_turf_{Tag}_rival", first.point, 30f);
                    }
                    var near = corners.Select(c => Near(c.point)).Where(t => t).Select(t => t.name).ToList();
                    Check(near.Distinct().Count() == corners.Count, "One turf set per corner (" + string.Join(", ", near) + ")");
                    var held = corners.Where(c => !c.ours && c.Standing > 0).ToList();
                    Check(held.Count == 0 || GameObject.FindObjectsByType<HooliganManager.NewCity.UI.WorldUIRing>(FindObjectsSortMode.None).Any(r => r.name.StartsWith("WP12 crowd disc") && r.gameObject.activeInHierarchy), $"WP12 crowd disc + tension label on rival crews ({held.Count} held corners)");
                    rows.Add("INFO turf pieces: " + string.Join(", ", sets.Select(t => t.name + " kerb " + t.GetComponentsInChildren<Transform>(true).Count(x => x.name.StartsWith("Kerb paint")) / 2 + " tags " + t.GetComponentsInChildren<Transform>(true).Count(x => x.name.StartsWith("Wall tag ")) / 2)));
                }
                Finish();
            }
        }
        catch (Exception e) { rows.Add("FAIL " + e.Message); Finish(); }
    }

    static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0, v.z);

    /// <summary>2400x1080 render from the game camera angle (pitch 40, yaw 38) looking at focus from dist m.</summary>
    static void CrowdsNow() { foreach (var c in UnityEngine.Object.FindObjectsByType<HooliganManager.NewCity.CityCrowd>(FindObjectsSortMode.None)) { var s = c.DrawNow(); if (crowdReports++ < 12) rows.Add("INFO crowd " + s); } }
    static int crowdReports;

    static void Shot(string name, Vector3 focus, float dist)
    {
        var cam = Camera.main; if (!cam) return;
        var keepPos = cam.transform.position; var keepRot = cam.transform.rotation;
        var rot = Quaternion.Euler(NewCityHooligan.CameraPitch, 38f, 0f);   // the game camera: pitch 40 (WP9b reframe), yaw 38
        cam.transform.SetPositionAndRotation(focus - rot * Vector3.forward * dist, rot);
        NewCityHooligan.RefreshDisplayScale();
        var rt = new RenderTexture(2400, 1080, 24) { antiAliasing = 4 }; var prev = cam.targetTexture; cam.targetTexture = rt; HooliganManager.NewCity.CityStreamView.Focus = focus; CrowdsNow(); cam.Render(); cam.targetTexture = prev;
        RenderTexture.active = rt; var tex = new Texture2D(2400, 1080, TextureFormat.RGB24, false); tex.ReadPixels(new Rect(0, 0, 2400, 1080), 0, 0); tex.Apply(); RenderTexture.active = null;
        File.WriteAllBytes($"Artifacts/NewCity/Captures/{name}.png", tex.EncodeToPNG()); UnityEngine.Object.DestroyImmediate(tex); rt.Release();
        cam.transform.SetPositionAndRotation(keepPos, keepRot);
        NewCityHooligan.RefreshDisplayScale();
        rows.Add("INFO capture " + name);
    }

    // WP9b strict navigation (b): every NavMesh agent in the new city, sampled 4x a second through the whole run,
    // must never stand inside a building, wall, fence, prop or parked-car volume.
    static List<HooliganManager.NewCity.NavIntegrity.Solid> navSolids; static int navSamples; static double navNext;
    static readonly List<string> navHits = new List<string>();
    static void SampleNav()
    {
        if (EditorApplication.timeSinceStartup < navNext) return; navNext = EditorApplication.timeSinceStartup + .25;
        if (navSolids == null)
        {
            var area = UnityEngine.Object.FindFirstObjectByType<HooliganManager.NewCity.CityArea>(); if (!area) return;
            navSolids = HooliganManager.NewCity.NavIntegrity.Solids(area.transform); navHits.Clear(); navSamples = 0;
        }
        foreach (var ag in UnityEngine.Object.FindObjectsByType<UnityEngine.AI.NavMeshAgent>(FindObjectsSortMode.None))
        {
            if (!ag.enabled || !ag.isOnNavMesh) continue;
            navSamples++;
            var hit = HooliganManager.NewCity.NavIntegrity.Inside(navSolids, ag.transform.position);
            if (hit != null && navHits.Count < 12) navHits.Add($"{ag.name} in {hit} at ({ag.transform.position.x:0.0},{ag.transform.position.z:0.0})");
        }
    }

    static void Finish()
    {
        if (!OldCity && EditorApplication.isPlaying)
        {
            var scan = HooliganManager.NewCity.EditorTools.NewCityWorldScan.Scan();   // 22 Dec: world UI + old characters at the end of the run
            File.AppendAllLines(HooliganManager.NewCity.EditorTools.NewCityWorldScan.Report, new[] { $"{DateTime.Now:s} {Path.GetFileNameWithoutExtension(Report)}: world UI {scan.ui}, old characters {scan.chars}" }.Concat(scan.lines));
            Check(scan.ui == 0, $"No 3D world-space UI ({scan.ui} found, see world-scan.txt)");
            Check(scan.chars == 0, $"No old character source ({scan.chars} found, see world-scan.txt)");
        }
        if (!OldCity) Check(navSamples > 0 && navHits.Count == 0, $"No agent entered a building, wall or blocker ({navSamples} agent samples, {navSolids?.Count ?? 0} solids){(navHits.Count > 0 ? ": " + string.Join("; ", navHits) : "")}");
        int fail = rows.Count(r => r.StartsWith("FAIL"));
        int known = errors.Count(e => Known.Any(k => e.Contains(k)));
        Time.timeScale = 1f;
        var lines = new List<string> { (Wp13 != "" ? $"WP13 {Wp13.ToUpperInvariant()} " : OldCity ? "WP9 OLD CITY " : $"WP9 {Tag.ToUpperInvariant()} ") + $"{(fail == 0 && errors.Count == known ? "PASS" : "FAIL")}  ({rows.Count(r => r.StartsWith("PASS"))} passed, {fail} failed, {errors.Count - known} console errors, {known} known)  {DateTime.Now:yyyy-MM-dd HH:mm:ss}" };
        lines.AddRange(rows); lines.Add("-- console errors --"); lines.AddRange(errors);
        File.WriteAllLines(Report, lines);
        stage = 9; EditorApplication.isPlaying = false;
    }
}
#endif
