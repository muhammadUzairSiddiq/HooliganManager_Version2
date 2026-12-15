using System.Collections;
using System.Collections.Generic;
using System.Linq;
using HooliganManager.NewCity;
using Unity.AI.Navigation;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// WP9: runs the existing Hooligan gameplay (Gameplay scene, BattleManager, CityGameplay...) on the new
/// Harbourne areas. Off by default: only <see cref="Begin"/> (dev entry / editor playtest) turns it on, so the
/// old city keeps its normal path. When active, the old city roots in the Gameplay scene are switched off,
/// the A1 area scene is loaded additively and the backend reads its positions from A1 CityPoints.
/// </summary>
public static class NewCityHooligan
{
    public static bool Active { get; private set; }
    public static bool Ready { get; private set; }
    public static string LastError { get; private set; }
    public static string Stage { get; private set; } = "off";
    /// <summary>Area this run plays in: A1 Home, A2 Matchday, A4 Away arrival.</summary>
    public static CityAreaId Area { get; private set; } = CityAreaId.A1_MarketStreet;
    public static CityAreaId HomeArea => Area;

    /// <summary>Old-city scene roots in Gameplay.unity that the new city replaces (switched off, never deleted).</summary>
    static readonly string[] OldCityRoots = { "Demonstration", "Splines", "Traffic" };

    /// <summary>CityGameplay.Locations order: label shown in the game, CityPoint it maps to. The backend reads
    /// index 1 as the pub, 5 as the stadium and 7 as the rail side; other areas are reached through exit lanes.</summary>
    static readonly (string label, string point)[] Home =
    {
        ("HEADQUARTERS", CityPointIds.A1_HQ), ("THE CROWN", CityPointIds.A1_PubTheCrown), ("RECRUITMENT", CityPointIds.A1_CornerMarketCross),
        ("TRAINING", CityPointIds.A1_TrainingYard), ("RECOVERY", CityPointIds.A1_SupplyYard), ("TO THE STADIUM", CityPointIds.A1_LaneEast),
        ("ST MARY'S", CityPointIds.A1_Landmark), ("TO THE STATION", CityPointIds.A1_LaneSouth), ("ALBERT ROAD", CityPointIds.A1_CornerAlbertRoad),
    };
    static readonly (string label, string point)[] Matchday =
    {
        ("FROM MARKET STREET", CityPointIds.A2_LaneWestHome), ("THE FIRM PUB", CityPointIds.A2_PubFirm), ("FAN ZONE", CityPointIds.A2_FanZone),
        ("MATCHDAY GRILL", CityPointIds.A2_ShopGrill), ("NORTH GATE", CityPointIds.A2_GateNorth), ("RIVERSIDE STADIUM", CityPointIds.A2_GateMain),
        ("STADIUM APPROACH", CityPointIds.A2_GuardApproach), ("TO THE STATION", CityPointIds.A2_LaneNorthAway), ("EAST GATE", CityPointIds.A2_GateEast),
    };
    static readonly (string label, string point)[] Away =
    {
        ("TRAIN ARRIVAL", CityPointIds.A4_Arrival), ("STATION CAFE", CityPointIds.A4_ShopCafe), ("TAXI RANK", CityPointIds.A4_TaxiRank),
        ("PLATFORM 2", CityPointIds.A4_Platform2), ("CLOCK TOWER", CityPointIds.A4_ClockTower), ("TO THE AWAY END", CityPointIds.A4_LaneSouth),
        ("LEVEL CROSSING", CityPointIds.A4_LevelCrossing), ("PLATFORM 1", CityPointIds.A4_Platform1), ("CROSSING CORNER", CityPointIds.A4_Corner),
    };
    public static (string label, string point)[] HomeLocations =>
        Area == CityAreaId.A2_StadiumQuarter ? Matchday : Area == CityAreaId.A4_RailwayStationYard ? Away : Home;
    public static string PlayerEntry =>
        Area == CityAreaId.A2_StadiumQuarter ? CityPointIds.A2_LaneWestHome : Area == CityAreaId.A4_RailwayStationYard ? CityPointIds.A4_Arrival : CityPointIds.A1_HQ;
    public static string RivalEntry =>
        Area == CityAreaId.A2_StadiumQuarter ? CityPointIds.A2_LaneNorthAway : Area == CityAreaId.A4_RailwayStationYard ? CityPointIds.A4_LaneRival : CityPointIds.A1_LaneNorth;
    /// <summary>Location indices that get a WP12 task pin, and which pin.</summary>
    static int[] PinIndices => Area == CityAreaId.A1_MarketStreet ? new[] { 0, 1, 2, 3, 4 } : new[] { 1, 2, 5, 6, 8 };
    static string PinPrefab => "Assets/NewCity/UI/Prefabs/World/UI_TaskPin_" +
        (Area == CityAreaId.A2_StadiumQuarter ? "Matchday" : Area == CityAreaId.A4_RailwayStationYard ? "Away" : "Home") + ".prefab";
    public static readonly List<GameObject> TaskPins = new List<GameObject>();

    // ---- WP9b step 4: WP6 characters for every Hooligan unit in the new city
    public static readonly string[] HomeFans = { "Fan_Home_A", "Fan_Home_B", "Fan_Home_C", "Fan_Home_F" };
    public static readonly string[] RivalFans = { "Fan_Rival_A", "Fan_Rival_B" };
    /// <summary>WP6 characters are authored at real scale; the old 2.25x gameplay scale makes them giants next to the kit.</summary>
    public const float CharacterScale = 1.1f;
    /// <summary>Controllers of the WP6 characters; any other Animator in a new-city scene is an old-city character.</summary>
    public static readonly string[] Wp6Controllers = { "AC_Fan", "AC_Police", "AC_Rider", "AC_Horse" };

    public static GameObject Character(string prefabName)
    {
#if UNITY_EDITOR
        return UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/NewCity/Art/Prefabs/Characters/" + prefabName + ".prefab");
#else
        return null;   // player builds: WP9 step 7
#endif
    }
    static int StableHash(string s) { unchecked { int h = 23; foreach (char c in s ?? "") h = h * 31 + c; return h & 0x7fffffff; } }
    /// <summary>The same member always gets the same WP6 home fan.</summary>
    /// <summary>A kit model by path under Assets/NewCity/Art/Models (editor: AssetDatabase; player builds: WP9 step 7).</summary>
    public static GameObject KitModel(string path)
    {
#if UNITY_EDITOR
        return UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/NewCity/Art/Models/" + path + ".fbx");
#else
        return null;
#endif
    }
    public static GameObject HomeFan(string key) => Character(HomeFans[StableHash(key) % HomeFans.Length]);
    public static GameObject RivalFan(string key) => Character(RivalFans[StableHash(key) % RivalFans.Length]);

    // ---- WP9b camera option A (Camera_Match.md): zoom-dependent character DISPLAY scale, visual only.
    // Registered transforms are the visual model children (and their team rings); the agent roots, colliders and
    // NavMesh agents keep true scale. One update per frame for all, and only when the factor changes.
    public const float DisplayNear = 38f, DisplayFar = 60f, DisplayMax = 1.7f;
    public static float DisplayScale { get; private set; } = 1f;
    static readonly List<(Transform t, float baseScale)> displayed = new List<(Transform, float)>();
    static readonly HashSet<Transform> displayedSet = new HashSet<Transform>();
    static float nextDiscover;
    /// <summary>Once a second: any body animating with a WP6 controller (crowds, extras, horses, riders, whatever spawned
    /// it) joins the display scale at its current scale. Survives the WP6b prefab swap (same controllers/names).</summary>
    static void DiscoverDisplayBodies()
    {
        if (Time.unscaledTime < nextDiscover) return; nextDiscover = Time.unscaledTime + 1f;
        foreach (var a in Object.FindObjectsByType<Animator>(FindObjectsSortMode.None))
            if (a.runtimeAnimatorController && !displayedSet.Contains(a.transform) && System.Array.IndexOf(Wp6Controllers, a.runtimeAnimatorController.name) >= 0)
                RegisterDisplay(a.transform, a.transform.localScale.x);   // found at true scale
    }
    /// <summary>Register a character, horse, rider or ring visual; its local scale becomes baseScale x DisplayScale.</summary>
    public static void RegisterDisplay(Transform visual, float baseScale)
    {
        if (!visual || !displayedSet.Add(visual)) return;
        displayed.Add((visual, baseScale)); visual.localScale = Vector3.one * baseScale * DisplayScale;
    }
    /// <summary>1.0 at 38 m, easing to 1.7 at 60 m and beyond (camera distance to the ground along the view axis).</summary>
    /// <summary>Off = true scale everywhere (used for before/after captures).</summary>
    public static bool DisplayEnabled = true;
    public static float DisplayFactor(float distance) => !DisplayEnabled ? 1f : 1f + (DisplayMax - 1f) * Mathf.SmoothStep(0f, 1f, (distance - DisplayNear) / (DisplayFar - DisplayNear));
    /// <summary>Re-evaluate now (captures move the camera and render in the same frame).</summary>
    public static void RefreshDisplayScale() => UpdateDisplayScale();
    static void UpdateDisplayScale()
    {
        var cam = Camera.main; if (!cam) return;
        var f = cam.transform.forward; if (f.y > -.05f) return;
        float factor = DisplayFactor(cam.transform.position.y / -f.y);
        if (Mathf.Abs(factor - DisplayScale) < .004f) return;
        DisplayScale = factor;
        for (int i = displayed.Count - 1; i >= 0; i--)
        {
            var (t, s) = displayed[i];
            if (!t) { displayed.RemoveAt(i); displayedSet.Remove(t); continue; }
            t.localScale = Vector3.one * s * factor;
        }
    }

    // ---- WP9b: crowds in the approved WP12 style (soft team disc + compact "Name (count)" label with a tension bar)
    static readonly Dictionary<object, (GameObject disc, HooliganManager.NewCity.UI.WorldUILabel label)> crowds = new Dictionary<object, (GameObject, HooliganManager.NewCity.UI.WorldUILabel)>();
    public static void ShowCrowd(object key, bool show, Vector3 centre, string title, int count, bool rival, float tension, float radius = 4.5f)
    {
        crowds.TryGetValue(key, out var c);
        if (!show) { if (c.disc) c.disc.SetActive(false); if (c.label) c.label.gameObject.SetActive(false); return; }
        var team = rival ? HooliganManager.NewCity.UI.WorldUITeam.Rival : HooliganManager.NewCity.UI.WorldUITeam.Home;
        if (!c.disc && WorldUI("UI_TroubleZone") is GameObject dp) { c.disc = Object.Instantiate(dp); c.disc.name = "WP12 crowd disc " + title; }
        if (!c.label && WorldUI("UI_Label_Crowd") is GameObject lp) { var go = Object.Instantiate(lp); go.name = "WP12 crowd label " + title; c.label = go.GetComponent<HooliganManager.NewCity.UI.WorldUILabel>(); }
        crowds[key] = c;
        if (c.disc)
        {
            c.disc.SetActive(true); c.disc.transform.position = centre + Vector3.up * .03f;
            var ring = c.disc.GetComponent<HooliganManager.NewCity.UI.WorldUIRing>();
            if (ring && (ring.team != team || Mathf.Abs(ring.radius - radius) > .05f)) ring.Set(team, radius);
        }
        if (c.label)
        {
            c.label.gameObject.SetActive(true); c.label.transform.position = centre + Vector3.up * (2.4f * DisplayScale);
            c.label.Set(title, count, team, "icon_people"); c.label.SetMeter(Mathf.Clamp01(tension));
        }
    }

    // ---- WP9b steps 5-6: turf dressing per corner, switched by the existing corner ownership (no new save data)
    static readonly string[][] CornerNames =
    {
        new[] { "MARKET CROSS", "CHURCH STREET", "ALBERT ROAD" },          // A1 Home
        new[] { "FAN ZONE", "STADIUM APPROACH", "EAST GATE" },             // A2 Matchday
        new[] { "TAXI RANK", "LEVEL CROSSING", "CROSSING CORNER" },        // A4 Away
    };
    /// <summary>New-city display name of turf corner i (save keys keep the old names), or null outside the new city.</summary>
    public static string CornerName(int i)
    {
        if (!Active || i < 0 || i > 2) return null;
        return CornerNames[Area == CityAreaId.A2_StadiumQuarter ? 1 : Area == CityAreaId.A4_RailwayStationYard ? 2 : 0][i];
    }
    static readonly List<Transform> turfSets = new List<Transform>();
    /// <summary>Show "Ours" or "Rival" dressing on the TurfSet nearest the corner point (within 25 m).</summary>
    public static void ShowTurf(Vector3 point, bool ours)
    {
        if (turfSets.Count == 0 || turfSets.Exists(t => !t))
        {
            turfSets.Clear();
            for (int s = 0; s < UnityEngine.SceneManagement.SceneManager.sceneCount; s++)
            {
                var scene = UnityEngine.SceneManagement.SceneManager.GetSceneAt(s); if (!scene.isLoaded) continue;
                foreach (var r in scene.GetRootGameObjects())
                    foreach (var t in r.GetComponentsInChildren<Transform>(true))
                        if (t.name.StartsWith("TurfSet_")) turfSets.Add(t);
            }
            if (turfSets.Count == 0) return;
        }
        Transform best = null; float bestD = 25f * 25f;
        foreach (var t in turfSets) { var dv = t.position - point; dv.y = 0; if (dv.sqrMagnitude < bestD) { bestD = dv.sqrMagnitude; best = t; } }
        if (!best) return;
        var o = best.Find("Ours"); var r2 = best.Find("Rival");
        if (o && o.gameObject.activeSelf != ours) o.gameObject.SetActive(ours);
        if (r2 && r2.gameObject.activeSelf == ours) r2.gameObject.SetActive(!ours);
    }
    /// <summary>True when the model (or its children) animates with a WP6 controller.</summary>
    public static bool IsWp6(Transform model) { foreach (var a in model.GetComponentsInChildren<Animator>(true)) if (a.runtimeAnimatorController && System.Array.IndexOf(Wp6Controllers, a.runtimeAnimatorController.name) >= 0) return true; return false; }

    /// <summary>A WP12 world prefab by name (Assets/NewCity/UI/Prefabs/World). Editor: AssetDatabase; player builds
    /// need these referenced (WP9 step 7) and get null until then.</summary>
    public static GameObject WorldUI(string prefabName)
    {
#if UNITY_EDITOR
        return UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/NewCity/UI/Prefabs/World/" + prefabName + ".prefab");
#else
        return null;
#endif
    }

    public static string TaskPinPrefabName =>
        "UI_TaskPin_" + (Area == CityAreaId.A2_StadiumQuarter ? "Matchday" : Area == CityAreaId.A4_RailwayStationYard ? "Away" : "Home");

    /// <summary>WP9b: each Home operation at its real place in A1 (pavement in front of the door it uses).
    /// False outside the new city / other areas, so the old landmark placement stays as it was.</summary>
    public static bool OperationSpot(CityOperationType type, out Vector3 spot)
    {
        spot = default;
        if (!Active || Area != CityAreaId.A1_MarketStreet) return false;
        switch (type)
        {
            case CityOperationType.ScoutDistrict: spot = Point(CityPointIds.A1_Landmark, new Vector3(-49, 0, 71.5f)); break;   // St Mary's churchyard gate
            case CityOperationType.SupporterRally: spot = Point(CityPointIds.A1_PubTheCrown, new Vector3(12.5f, 0, 8.5f)); break;   // The Crown
            case CityOperationType.GatherSupplies: spot = Point(CityPointIds.A1_ShopPatels, new Vector3(-49, 0, 8.5f)); break;   // Patel's Corner Shop
            case CityOperationType.CollectTickets: spot = Point(CityPointIds.A1_ShopLadbrook, new Vector3(56.5f, 0, 8.5f)); break;   // Ladbrook counter
            case CityOperationType.CommunityEvent: spot = new Vector3(-12f, 0, -14f); break;   // Market Cross square
            case CityOperationType.ObservePolice: spot = Point(CityPointIds.A1_ShopLaunderette, new Vector3(-27.5f, 0, 8.5f)); break;   // launderette doorway, police stop opposite
            case CityOperationType.PrepareTransport: spot = new Vector3(-13f, 0, -40f); break;   // Firm Yard lane by the lock-ups
            case CityOperationType.FirstAid: spot = new Vector3(-30f, 0, 68.5f); break;   // St Mary's church hall, Mill Lane
            default: spot = new Vector3(-34f, 0, -28f); break;   // yard training, between the pads
        }
        return true;
    }

    /// <summary>WP9b: Home task display names that match their new places (backend ids and save keys unchanged).</summary>
    public static bool JobCopy(CityOperationType type, out string title, out string body)
    {
        title = body = null;
        if (!Active || Area != CityAreaId.A1_MarketStreet) return false;
        switch (type)
        {
            case CityOperationType.ScoutDistrict: title = "ST MARY'S LOOKOUT"; body = "Walk St Mary's churchyard, then Church Street, and mark who is watching."; break;
            case CityOperationType.SupporterRally: title = "CROWN PUB MEET"; body = "Fill The Crown and chant until the High Street answers."; break;
            case CityOperationType.GatherSupplies: title = "BACK-ALLEY RUN"; body = "Use Patel's back door as the drop and carry three loads through the alley."; break;
            case CityOperationType.CollectTickets: title = "BOOKIES WINDOW"; body = "Queue at Ladbrook's window, then walk the High Street with the crew."; break;
            case CityOperationType.CommunityEvent: title = "MARKET CROSS GATHERING"; body = "Gather at the Market Cross and work the crowd in the open."; break;
            case CityOperationType.ObservePolice: title = "LAUNDERETTE WATCH"; body = "Wait in the launderette doorway and watch the police car stop across the street."; break;
            case CityOperationType.PrepareTransport: title = "LOCK-UP RUN"; body = "Check the van in the Firm Yard lock-ups, then walk the departure route."; break;
            case CityOperationType.FirstAid: title = "CHURCH HALL FIRST AID"; body = "Walk the crew to St Mary's church hall and patch whoever is hurt."; break;
            default: title = "YARD TRAINING"; body = "Three stations in the Firm Yard. The crew punches through each one."; break;
        }
        return true;
    }

    /// <summary>HomeTerritorySystem plots: 0 HQ (kit Supporters Club), 1 supply yard, 2 training yard.</summary>
    public static Vector3 HomeSite(int site, Vector3 fallback) =>
        Point(site == 0 ? CityPointIds.A1_HQ : site == 1 ? CityPointIds.A1_SupplyYard : CityPointIds.A1_TrainingYard, fallback);

    /// <summary>Turns the mode on and opens the Gameplay scene (Home). Call instead of loading "Gameplay" directly.</summary>
    public static void Begin(CityAreaId area = CityAreaId.A1_MarketStreet)
    {
        Area = area; Active = true; Ready = false; LastError = null; Stage = "begin"; TaskPins.Clear();
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
        SceneManager.LoadScene("Gameplay");
    }

    public static void End()
    {
        Active = false; Ready = false;
        SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (!Active || scene.name != "Gameplay") return;
        Setup(scene);
    }

    static void Setup(Scene scene)
    {
        if (!scene.IsValid() || scene.GetRootGameObjects().Any(g => g.name == "NewCityHooliganHost")) return;
        Stage = "gameplay loaded";
        foreach (var root in scene.GetRootGameObjects())
            if (OldCityRoots.Contains(root.name)) root.SetActive(false);
        var host = new GameObject("NewCityHooliganHost");
        SceneManager.MoveGameObjectToScene(host, scene);
        host.AddComponent<Host>();
    }

    /// <summary>BattleManager waits on this before it places spawn roots.</summary>
    public static IEnumerator WaitReady()
    {
        if (Active) Setup(SceneManager.GetSceneByName("Gameplay"));   // in case sceneLoaded was missed
        float until = Time.realtimeSinceStartup + 60f;
        while (Active && !Ready && LastError == null && Time.realtimeSinceStartup < until) yield return null;
        if (Active && !Ready && LastError == null) LastError = "A1 did not load in 60 s";
        if (LastError != null) Debug.LogError("[NewCityHooligan] " + LastError);
    }

    public static Vector3 Point(string id, Vector3 fallback)
    {
        var p = CityPointRegistry.Get(id);
        return p ? p.Position : fallback;
    }

    /// <summary>Home locations from A1 CityPoints (CityGameplay.ConfigureLocations).</summary>
    public static bool Fill(out string[] names, out Vector3[] locations)
    {
        names = HomeLocations.Select(l => l.label).ToArray();
        locations = HomeLocations.Select(l => Point(l.point, Vector3.zero)).ToArray();
        return Ready && HomeLocations.All(l => CityPointRegistry.Get(l.point));
    }

    /// <summary>Spawn roots: crew at the HQ, rivals at the North End lane (BattleManager.ApplyCityModeSpawnProfile).</summary>
    public static void PlaceSpawnRoots(Transform player, Transform enemy)
    {
        if (player) player.position = Point(PlayerEntry, player.position);
        if (enemy) enemy.position = Point(RivalEntry, enemy.position);
    }

    sealed class Host : MonoBehaviour
    {
        IEnumerator Start()
        {
            // the old city's NavMesh goes with its roots; drop any other surface that is not in the area
            foreach (var s in NavMeshSurface.activeSurfaces.ToList())
                if (s && s.gameObject.scene.name == "Gameplay") s.enabled = false;
            var entry = CityAreaCatalog.Get(Area);
            AsyncOperation load = null;
            if (SceneUtility.GetBuildIndexByScenePath(entry.ScenePath) >= 0)
                load = SceneManager.LoadSceneAsync(entry.ScenePath, LoadSceneMode.Additive);
#if UNITY_EDITOR
            else if (System.IO.File.Exists(entry.ScenePath))
                load = UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(entry.ScenePath,
                    new LoadSceneParameters(LoadSceneMode.Additive));
#endif
            if (load == null) { LastError = "Area scene " + entry.ScenePath + " not loadable (not in Build Settings)"; yield break; }
            Stage = "loading area";
            while (!load.isDone) yield return null;
            Stage = "area loaded";
            yield return null;   // CityPoints register in OnEnable; NavMeshSurface adds its data
            var missing = HomeLocations.Where(l => !CityPointRegistry.Get(l.point)).Select(l => l.point).ToList();
            if (missing.Count > 0) { LastError = "Missing CityPoints: " + string.Join(", ", missing); yield break; }
            AddTaskPins();
            Ready = true; Stage = "ready";
        }

        void OnDestroy() { if (Active) { Ready = false; Stage += " (host destroyed)"; } }

        // WP9b step 4: compact WP12 group label over the crew, "Firm name (count)" (selected members, else all living)
        HooliganManager.NewCity.UI.WorldUILabel squadLabel; int lastCount = -1; float nextSquad;
        void LateUpdate()
        {
            DiscoverDisplayBodies();
            UpdateDisplayScale();
            SquadAndLabels();
        }
        void SquadAndLabels()
        {
            if (!Ready || Time.unscaledTime < nextSquad) { FollowSquad(); return; }
            nextSquad = Time.unscaledTime + .25f;
            var bm = BattleManager.instance; if (!bm) return;
            if (!squadLabel)
            {
                var prefab = WorldUI("UI_Label_Group"); if (!prefab) return;
                var go = Instantiate(prefab, transform); go.name = "WP12 squad label";
                squadLabel = go.GetComponent<HooliganManager.NewCity.UI.WorldUILabel>(); lastCount = -1;
            }
            int count = SquadMembers().Count();
            if (count != lastCount)
            {
                lastCount = count;
                var firm = GameManager.Data != null && !string.IsNullOrEmpty(GameManager.Data.FirmName) ? GameManager.Data.FirmName : "Your Firm";
                squadLabel.Set(firm, count, HooliganManager.NewCity.UI.WorldUITeam.Home, "icon_people");
                squadLabel.gameObject.SetActive(count > 0);
            }
            FollowSquad();
        }
        IEnumerable<AgentController> SquadMembers()
        {
            var bm = BattleManager.instance; if (!bm) return Enumerable.Empty<AgentController>();
            var selected = AgentSelectionManager.instance ? AgentSelectionManager.instance.SelectedAgents.Where(a => a && a.IsAlive).ToList() : new List<AgentController>();
            return selected.Count > 0 ? selected : bm.PlayerAgents.Where(a => a && a.IsAlive);
        }
        void FollowSquad()
        {
            if (!squadLabel || !squadLabel.gameObject.activeSelf) return;
            Vector3 sum = Vector3.zero; int n = 0;
            foreach (var a in SquadMembers()) { sum += a.transform.position; n++; }
            if (n > 0) squadLabel.transform.position = sum / n + Vector3.up * (3.6f * DisplayScale);
        }

        /// <summary>WP12 task pins over the Home task points (HQ, The Crown, recruitment, training, recovery).
        /// Prefabs load through the AssetDatabase in the editor; player builds need them referenced (WP9 step 7).</summary>
        void AddTaskPins()
        {
            GameObject prefab = null;
#if UNITY_EDITOR
            prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(PinPrefab);
#endif
            if (!prefab) { Debug.LogWarning("[NewCityHooligan] WP12 task pin prefab not available in this build"); return; }
            var root = new GameObject("WP12 task pins").transform; root.SetParent(transform, false);
            foreach (int i in PinIndices)
            {
                var p = CityPointRegistry.Get(HomeLocations[i].point); if (!p) continue;
                var pin = Instantiate(prefab, p.Position + Vector3.up * 7f, Quaternion.identity, root);
                pin.name = "TaskPin " + HomeLocations[i].label;
                TaskPins.Add(pin);
            }
        }
    }
}
