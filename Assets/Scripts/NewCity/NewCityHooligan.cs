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
    public static readonly string[] OldCityRoots = { "Demonstration", "Splines", "Traffic" };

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
    // 24 Dec (areas-lane): away areas A5-A8 for Hooligan campaign levels L8-L11 (HooliganCampaign). Same 9-slot shape as
    // Away: index 0 arrival, 1 pub, 5 the way to the stadium / home, 7 the extraction side.
    static readonly (string label, string point)[] NorthEnd =
    {
        ("AWAY ARRIVAL", CityPointIds.A6_Arrival), ("NORTH END ARMS", CityPointIds.A6_PubNorthEnd), ("BRAMLEY SHOPS", CityPointIds.A6_CornerBramley),
        ("CORNER SHOP", CityPointIds.A6_ShopCorner), ("TOWER BLOCK", CityPointIds.A6_TowerBlock), ("TO THE STADIUM", CityPointIds.A6_LaneSouth),
        ("ESTATE YARD", CityPointIds.A6_CornerEstateYard), ("STATION ROAD", CityPointIds.A6_Extraction), ("REC GROUND", CityPointIds.A6_CornerRecGround),
    };
    static readonly (string label, string point)[] EastDocks =
    {
        ("AWAY ARRIVAL", CityPointIds.A7_Arrival), ("DOCKERS' REST", CityPointIds.A7_PubDocks), ("CRANE QUAY", CityPointIds.A7_CornerCraneQuay),
        ("BONDED GATE", CityPointIds.A7_GateBonded), ("THE CRANES", CityPointIds.A7_Cranes), ("TO THE STADIUM", CityPointIds.A7_LaneNorth),
        ("CONTAINER YARD", CityPointIds.A7_CornerContainerYard), ("STADIUM ROAD", CityPointIds.A7_Extraction), ("DOCK GATE", CityPointIds.A7_GateDockGate),
    };
    static readonly (string label, string point)[] OldTown =
    {
        ("AWAY ARRIVAL", CityPointIds.A8_Arrival), ("THE OLD BELL", CityPointIds.A8_CornerChurchLane), ("MARKET CROSS", CityPointIds.A8_CornerMarketCross),
        ("CHURCH SQUARE", CityPointIds.A8_Square), ("ST MARK'S", CityPointIds.A8_Church), ("TO MARKET STREET", CityPointIds.A8_LaneEast),
        ("THE SHAMBLES", CityPointIds.A8_CornerShambles), ("MILL LANE", CityPointIds.A8_Extraction), ("FRIAR STREET", CityPointIds.A8_LaneNorth),
    };
    static readonly (string label, string point)[] Seafront =
    {
        ("AWAY ARRIVAL", CityPointIds.A5_Arrival), ("BEACH BAR", CityPointIds.A5_PubBeachBar), ("ARCADE CORNER", CityPointIds.A5_CornerArcade),
        ("THE CHIPPY", CityPointIds.A5_ShopChippy), ("BIG WHEEL", CityPointIds.A5_BigWheel), ("TO EAST DOCKS", CityPointIds.A5_LaneEast),
        ("PROMENADE", CityPointIds.A5_CornerPromenade), ("BRUNEL STREET", CityPointIds.A5_Extraction), ("THE BEACH", CityPointIds.A5_CornerBeach),
    };

    /// <summary>True in an away area (A4 and the campaign areas A5-A8).</summary>
    public static bool AwayArea => Area != CityAreaId.A1_MarketStreet && Area != CityAreaId.A2_StadiumQuarter;

    public static (string label, string point)[] HomeLocations
    {
        get
        {
            switch (Area)
            {
                case CityAreaId.A2_StadiumQuarter: return Matchday;
                case CityAreaId.A4_RailwayStationYard: return Away;
                case CityAreaId.A6_NorthEnd: return NorthEnd;
                case CityAreaId.A7_EastDocks: return EastDocks;
                case CityAreaId.A8_OldTown: return OldTown;
                case CityAreaId.A5_Seafront: return Seafront;
                default: return Home;
            }
        }
    }

    /// <summary>Where the crew starts (the crew van / train drop in away areas).</summary>
    public static string PlayerEntry
    {
        get
        {
            if (!string.IsNullOrEmpty(arrivalLane)) return arrivalLane;
            switch (Area)
            {
                case CityAreaId.A2_StadiumQuarter: return CityPointIds.A2_PubFirm;   // 25 Dec: matchday opens outside the firm's own pub (the west lane start lay behind a dark house wall)
                case CityAreaId.A4_RailwayStationYard: return CityPointIds.A4_Arrival;
                case CityAreaId.A6_NorthEnd: return CityPointIds.A6_Arrival;
                case CityAreaId.A7_EastDocks: return CityPointIds.A7_Arrival;
                case CityAreaId.A8_OldTown: return CityPointIds.A8_Arrival;
                case CityAreaId.A5_Seafront: return CityPointIds.A5_Arrival;
                default: return CityPointIds.A1_HQ;
            }
        }
    }

    /// <summary>Where the rival firm first appears.</summary>
    public static string RivalEntry
    {
        get
        {
            switch (Area)
            {
                case CityAreaId.A2_StadiumQuarter: return CityPointIds.A2_LaneNorthAway;
                case CityAreaId.A4_RailwayStationYard: return CityPointIds.A4_LaneRival;
                case CityAreaId.A6_NorthEnd: return CityPointIds.A6_LaneRival;
                case CityAreaId.A7_EastDocks: return CityPointIds.A7_LaneRival;
                case CityAreaId.A8_OldTown: return CityPointIds.A8_LaneRival;
                case CityAreaId.A5_Seafront: return CityPointIds.A5_LaneWest;
                default: return CityPointIds.A1_LaneNorth;
            }
        }
    }

    /// <summary>Entries for rival reinforcements (first = RivalEntry, then the other streets into the area).</summary>
    public static string[] RivalReinforcements
    {
        get
        {
            switch (Area)
            {
                case CityAreaId.A6_NorthEnd: return new[] { CityPointIds.A6_LaneRival, CityPointIds.A6_LaneEast };
                case CityAreaId.A7_EastDocks: return new[] { CityPointIds.A7_LaneRival, CityPointIds.A7_LaneSouthWest };
                case CityAreaId.A8_OldTown: return new[] { CityPointIds.A8_LaneRival, CityPointIds.A8_LaneNorth };
                case CityAreaId.A5_Seafront: return new[] { CityPointIds.A5_LaneWest, CityPointIds.A5_LaneEast };
                default: return new[] { RivalEntry };
            }
        }
    }

    /// <summary>Away extraction point, or null in A1/A2.</summary>
    public static string ExtractionPoint
    {
        get
        {
            switch (Area)
            {
                case CityAreaId.A4_RailwayStationYard: return CityPointIds.A4_Extraction;
                case CityAreaId.A6_NorthEnd: return CityPointIds.A6_Extraction;
                case CityAreaId.A7_EastDocks: return CityPointIds.A7_Extraction;
                case CityAreaId.A8_OldTown: return CityPointIds.A8_Extraction;
                case CityAreaId.A5_Seafront: return CityPointIds.A5_Extraction;
                default: return null;
            }
        }
    }

    /// <summary>Police staging spot (van bay at the kerb) of the current area; police lessons L8-L10 use the same ids.</summary>
    public static string PoliceStaging
    {
        get
        {
            switch (Area)
            {
                case CityAreaId.A2_StadiumQuarter: return CityPointIds.A2_PoliceBay2;
                case CityAreaId.A4_RailwayStationYard: return CityPointIds.A4_PoliceBay;
                case CityAreaId.A6_NorthEnd: return CityPointIds.A6_PoliceBayEstate;
                case CityAreaId.A7_EastDocks: return CityPointIds.A7_PoliceBayDockGate;
                case CityAreaId.A8_OldTown: return CityPointIds.A8_PoliceBayWestgate;
                case CityAreaId.A5_Seafront: return CityPointIds.A5_PoliceBayParade;
                default: return null;
            }
        }
    }

    /// <summary>Camera start point of the current area.</summary>
    public static string CameraStartPoint
    {
        get
        {
            switch (Area)
            {
                case CityAreaId.A2_StadiumQuarter: return CityPointIds.A2_CameraStart;
                case CityAreaId.A4_RailwayStationYard: return CityPointIds.A4_CameraStart;
                case CityAreaId.A6_NorthEnd: return CityPointIds.A6_CameraStart;
                case CityAreaId.A7_EastDocks: return CityPointIds.A7_CameraStart;
                case CityAreaId.A8_OldTown: return CityPointIds.A8_CameraStart;
                case CityAreaId.A5_Seafront: return CityPointIds.A5_CameraStart;
                default: return CityPointIds.A1_CameraStart;
            }
        }
    }

    /// <summary>L9: the three real container-yard entrances in A7 (fence gaps), empty elsewhere.</summary>
    public static string[] YardEntrances => Area == CityAreaId.A7_EastDocks
        ? new[] { CityPointIds.A7_GateBonded, CityPointIds.A7_GateStadiumRoad, CityPointIds.A7_GateDockGate } : new string[0];

    /// <summary>L11: the run route from the arcade to the extraction in A5 (null elsewhere).</summary>
    public static string RunRoute => Area == CityAreaId.A5_Seafront ? CityPointIds.A5_RouteRun : null;

    /// <summary>Location indices that get a WP12 task pin, and which pin.</summary>
    static int[] PinIndices => Area == CityAreaId.A1_MarketStreet ? new[] { 0, 1, 2, 3, 4 } : new[] { 1, 2, 5, 6, 8 };
    public static readonly List<GameObject> TaskPins = new List<GameObject>();

    // ---- WP9b step 4: WP6 characters for every Hooligan unit in the new city
    // 20 Dec: WP6b Mixamo civilians in the Home / Rival kit (WP6b_Characters_Anims.md section 3); Josh is the leader look
    public static readonly string[] HomeFans = { "WP6b_Remy_Home", "WP6b_Brian_Home", "WP6b_Megan_Home", "WP6b_Remy_Home", "WP6b_Brian_Home" };
    public static readonly string[] RivalFans = { "WP6b_Remy_Rival", "WP6b_Brian_Rival", "WP6b_Megan_Rival", "WP6b_Remy_Rival", "WP6b_Brian_Rival" };
    public static readonly string[] Neutral = { "WP6b_Remy_Neutral", "WP6b_Brian_Neutral", "WP6b_Josh_Neutral", "WP6b_Megan_Neutral" };
    public const string HomeLeader = "WP6b_Josh_Home", RivalLeader = "WP6b_Josh_Rival";
    public const string PoliceFoot = "WP6b_Police_Foot", PoliceRiot = "WP6b_Police_Riot", PoliceHandler = "WP6b_Police_Handler";
    public const string Steward = "WP6b_Brian_Steward";
    /// <summary>22 Dec (GLOBAL_HANDOFF 5.1): cell order of Resources/NewCityPortraits/CrewFaces (built by the editor bridge "wp6b-portraits").</summary>
    public static readonly string[] PortraitLooks = { "WP6b_Josh_Home", "WP6b_Remy_Home", "WP6b_Brian_Home", "WP6b_Megan_Home", "WP6b_Josh_Rival", "WP6b_Remy_Rival", "WP6b_Brian_Rival", "WP6b_Megan_Rival" };
    /// <summary>Atlas cell of the body this crew member wears in the new city, or -1.</summary>
    public static int PortraitSlot(string name) { var body = CrewMember(name); return body ? System.Array.IndexOf(PortraitLooks, body.name) : -1; }
    /// <summary>WP6 characters are authored at real scale; the old 2.25x gameplay scale makes them giants next to the kit.</summary>
    public const float CharacterScale = 1.1f;
    /// <summary>Controllers of the WP6 characters; any other Animator in a new-city scene is an old-city character.</summary>
    public static readonly string[] Wp6Controllers = { "AC_Fan", "AC_Police", "AC_Rider", "AC_Horse" };

    public static GameObject Character(string prefabName)
    {
        var prefab = NewCityPrefabLibrary.Get("char/" + prefabName, "Assets/NewCity/Art/Prefabs/Characters/" + prefabName + ".prefab");
        if (!prefab && Active) Debug.LogError("[NewCityHooligan] WP6b character prefab missing: " + prefabName);   // WP13 T1: no old-city fallback
        return prefab;
    }
    static int StableHash(string s) { unchecked { int h = 23; foreach (char c in s ?? "") h = h * 31 + c; return h & 0x7fffffff; } }
    /// <summary>The same member always gets the same WP6 home fan.</summary>
    /// <summary>A kit model by path under Assets/NewCity/Art/Models (editor: AssetDatabase; player builds: WP9 step 7).</summary>
    public static GameObject KitModel(string path)
    {
        return NewCityPrefabLibrary.Get("kit/" + path, "Assets/NewCity/Art/Models/" + path + ".fbx");
    }
    public static GameObject HomeFan(string key) => Character(HomeFans[StableHash(key) % HomeFans.Length]);
    public static GameObject RivalFan(string key) => Character(RivalFans[StableHash(key) % RivalFans.Length]);
    // WP13 T1 (WP6b section 3 roles): the body is decided by who the person is, never by a random roll
    /// <summary>Crew: the firm leader (first member of the roster) is Josh Home; every other member keeps one Home body by name.</summary>
    public static GameObject CrewMember(string key)
    {
        var roster = GameManager.Data != null ? GameManager.Data.RecruitedAgents : null;
        return CrewMember(roster?.Find(a => a != null && a.AgentName == key), key);
    }
    /// <summary>24 Dec: the body of the lad's own look (LadLooks); someone outside the roster keeps the body by name.</summary>
    public static GameObject CrewMember(AgentData lad, string key)
    {
        int look = LadLooks.Of(lad);
        return look >= 0 ? Character(LadLooks.BodyName(look)) : HomeFan(lad != null ? lad.AgentName : key);
    }
    static readonly Dictionary<string, EnemyController> rivalLeaders = new Dictionary<string, EnemyController>();
    /// <summary>Rival firms: the first live member of each firm is its leader (Josh Rival); when he is gone, the next to spawn leads.</summary>
    public static bool ClaimRivalLeader(EnemyController lad)
    {
        if (!lad || string.IsNullOrEmpty(lad.firmName)) return false;
        if (rivalLeaders.TryGetValue(lad.firmName, out var lead) && lead && lead != lad && lead.isActiveAndEnabled && lead.IsAlive && lead.firmName == lad.firmName) return false;
        rivalLeaders[lad.firmName] = lad;
        return true;
    }
    /// <summary>Hooligan-mode police: foot officers; on the matchday area every second officer is in riot kit.</summary>
    public static GameObject PoliceOfficer(string key) => Character(Area == CityAreaId.A2_StadiumQuarter && StableHash(key) % 2 == 1 ? PoliceRiot : PoliceFoot);
    /// <summary>Pedestrians: a steward role wears the Brian steward kit; matchday supporters are Home or Rival fans,
    /// half and half (stable per body); everyone else is a townsperson in Neutral.</summary>
    public static GameObject Pedestrian(GameObject person)
    {
        var npc = person.GetComponent<SocialNpc>();
        if (npc && npc.DisplayName.Contains("STEWARD")) return Character(Steward);
        int h = StableHash(person.name + person.StableId());
        if (person.name == "Matchday Supporter") return Character((h & 1) == 0 ? HomeFans[(h >> 1) % HomeFans.Length] : RivalFans[(h >> 1) % RivalFans.Length]);
        return Character(Neutral[h % Neutral.Length]);
    }

    // ---- WP9b camera option A (Camera_Match.md): zoom-dependent DISPLAY scale, visual only.
    // Registered transforms are visual model children (people, horses, riders, rings) or vehicle models; agent roots,
    // colliders and NavMesh agents keep true scale. One update for all, and only when the zoom blend changes.
    public const float DisplayNear = 18f, DisplayFar = 44f, DisplayMax = 1.75f, VehicleMax = 1.0f;   // 25 Dec developer: people too small, 1.3 -> 1.55 for everyone alike
       /* 24 Dec: ALL vehicles keep true scale (parked cars are static batches and cannot grow, so no vehicle does) */ //   // 20 Dec: follows the 26-60 m zoom (was 38-84)
    /// <summary>Hooligan-mode camera pitch (CityCameraRig.Design default pitch).</summary>
    public const float CameraPitch = 40f;
    public static float DisplayScale { get; private set; } = 1f;
    public static float DisplayBlend { get; private set; }
    static readonly List<(Transform t, float baseScale, float max)> displayed = new List<(Transform, float, float)>();
    static readonly HashSet<Transform> displayedSet = new HashSet<Transform>();
    static float nextDiscover;
    static Transform parkedRoot;
    /// <summary>Off: parked kit cars are merged into static batches (draw-call budget at the 72 m camera), so they stay
    /// true scale (per-bay cap 1.0). RegisterParked is kept for when they move to GPU instancing.</summary>
    public static bool ScaleParkedCars = false;
    /// <summary>Once a second: any body animating with a WP6 controller (crowds, extras, horses, riders, whatever spawned
    /// it) joins the display scale at its current scale; survives the WP6b prefab swap (same controllers/names).
    /// Vehicles (parked kit cars, police cars/vans, the mission cab) join at <see cref="VehicleMax"/>.</summary>
    /// <summary>24 Dec: a mounted officer carries the rider (AC_Rider animator) as a child of the horse model; the horse is registered, so the rider must not be registered again (it would grow by the zoom factor twice).</summary>
    static bool HasRegisteredAncestor(Transform t) { for (var p = t.parent; p; p = p.parent) if (displayedSet.Contains(p)) return true; return false; }
    static void DiscoverDisplayBodies()
    {
        if (Time.unscaledTime < nextDiscover) return; nextDiscover = Time.unscaledTime + 1f;
        foreach (var a in Object.FindObjectsByType<Animator>(FindObjectsSortMode.None))
            if (a.runtimeAnimatorController && !displayedSet.Contains(a.transform) && !HasRegisteredAncestor(a.transform) && System.Array.IndexOf(Wp6Controllers, a.runtimeAnimatorController.name) >= 0)
            {
                RegisterDisplay(a.transform, a.transform.localScale.x);   // found at true scale
                // 20 Dec mobile budget: off-screen bodies stop updating bones (paired police arrests set their own mode)
                if (a.cullingMode == AnimatorCullingMode.AlwaysAnimate && !a.GetComponentInParent<HooliganManager.NewCity.Police.PoliceBody>()) a.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
            }
        foreach (var v in Object.FindObjectsByType<PolicePatrolVehicle>(FindObjectsSortMode.None))
            foreach (Transform c in v.transform)
                if (c.name.EndsWith(" model") && !displayedSet.Contains(c)) RegisterDisplay(c, c.localScale.x, VehicleMax);
        foreach (var v in Object.FindObjectsByType<PoliceRecoveryVehicle>(FindObjectsSortMode.None))
            foreach (Transform c in v.transform)
                if (c.GetComponentInChildren<Renderer>() && !c.GetComponentInChildren<Collider>() && !displayedSet.Contains(c)) RegisterDisplay(c, c.localScale.x, VehicleMax);
        var cab = GameObject.Find("MISSION TAXI");
        if (cab && !displayedSet.Contains(cab.transform)) RegisterDisplay(cab.transform, cab.transform.localScale.x, VehicleMax);
        if (!parkedRoot && ScaleParkedCars)
            foreach (var area in Object.FindObjectsByType<HooliganManager.NewCity.CityArea>(FindObjectsSortMode.None))
                if (area.transform.Find("Dressing/Vehicles") is Transform vr) { parkedRoot = vr; RegisterParked(vr); }
    }

    /// <summary>Parked kit cars: each gets the largest factor up to <see cref="VehicleMax"/> at which its grown box clears
    /// its neighbours, walls, buildings and kerbs (greybox colliders), so bays never visibly overlap.</summary>
    static void RegisterParked(Transform root)
    {
        var cars = new List<(Transform t, Bounds b, float cap)>();
        foreach (Transform c in root)
        {
            var rs = c.GetComponentsInChildren<Renderer>(); if (rs.Length == 0) continue;
            var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
            cars.Add((c, b, VehicleMax));
        }
        Bounds Grown(Transform t, Bounds b, float f)
        {   // scaled about the pivot, horizontal only matters for overlap
            var p = t.position; var min = p + (b.min - p) * f; var max = p + (b.max - p) * f;
            var g = new Bounds(); g.SetMinMax(min, max); return g;
        }
        bool Clear(Transform t, Bounds g)
        {
            var c = g.center; var e = g.extents; e.x = Mathf.Max(.05f, e.x - .08f); e.z = Mathf.Max(.05f, e.z - .08f);
            float bottom = .32f, top = g.max.y; c.y = (bottom + top) * .5f; e.y = Mathf.Max(.05f, (top - bottom) * .5f);
            foreach (var hit in Physics.OverlapBox(c, e, Quaternion.identity, ~0, QueryTriggerInteraction.Ignore))
                if (!hit.transform.IsChildOf(t) && !hit.transform.IsChildOf(root)) return false;
            return true;
        }
        for (int i = 0; i < cars.Count; i++)
        {
            var (t, b, cap) = cars[i];
            while (cap > 1.001f && !Clear(t, Grown(t, b, cap))) cap = Mathf.Max(1f, cap - .05f);
            cars[i] = (t, b, cap);
        }
        for (int pass = 0; pass < 8; pass++)
            for (int i = 0; i < cars.Count; i++)
                for (int j = i + 1; j < cars.Count; j++)
                {
                    var gi = Grown(cars[i].t, cars[i].b, cars[i].cap); var gj = Grown(cars[j].t, cars[j].b, cars[j].cap);
                    gi.Expand(new Vector3(-.1f, 0, -.1f));
                    if (!gi.Intersects(gj) || cars[i].cap <= 1.001f && cars[j].cap <= 1.001f) continue;
                    cars[i] = (cars[i].t, cars[i].b, Mathf.Max(1f, cars[i].cap - .05f));
                    cars[j] = (cars[j].t, cars[j].b, Mathf.Max(1f, cars[j].cap - .05f));
                }
        ParkedCaps.Clear();
        foreach (var (t, _, cap) in cars) { ParkedCaps.Add(cap); RegisterDisplay(t, t.localScale.x, cap); }
    }
    /// <summary>Per-bay factor caps of the parked cars in the loaded area (checks/report).</summary>
    public static readonly List<float> ParkedCaps = new List<float>();

    /// <summary>Register a visual; its local scale becomes baseScale x (1 + (max - 1) x zoom blend).</summary>
    public static bool IsDisplayRegistered(Transform visual) => displayedSet.Contains(visual);
    public static void RegisterDisplay(Transform visual, float baseScale, float max = DisplayMax)
    {
        if (!visual || !displayedSet.Add(visual)) return;
        displayed.Add((visual, baseScale, max)); visual.localScale = Vector3.one * baseScale * (1f + (max - 1f) * DisplayBlend);
    }
    /// <summary>Off = true scale everywhere (used for before/after captures).</summary>
    public static bool DisplayEnabled = true;
    /// <summary>0 at 38 m easing (smoothstep) to 1 at 84 m and beyond, camera distance to the ground along the view axis.</summary>
    public static float DisplayBlendAt(float distance) => !DisplayEnabled ? 0f : Mathf.SmoothStep(0f, 1f, (distance - DisplayNear) / (DisplayFar - DisplayNear));
    /// <summary>People: 1.0 at 38 m, 2.0 at 84 m (the default) and beyond.</summary>
    public static float DisplayFactor(float distance) => 1f + (DisplayMax - 1f) * DisplayBlendAt(distance);
    /// <summary>Vehicles: 1.0 at 28 m, 1.4 at 60 m and beyond.</summary>
    public static float VehicleFactor(float distance) => 1f + (VehicleMax - 1f) * DisplayBlendAt(distance);
    /// <summary>Re-evaluate now (captures move the camera and render in the same frame).</summary>
    public static void RefreshDisplayScale() => UpdateDisplayScale();
    static void UpdateDisplayScale()
    {
        var cam = Camera.main; if (!cam) return;
        var f = cam.transform.forward; if (f.y > -.05f) return;
        float blend = DisplayBlendAt(cam.transform.position.y / -f.y);
        if (Mathf.Abs(blend - DisplayBlend) < .006f) return;
        DisplayBlend = blend; DisplayScale = 1f + (DisplayMax - 1f) * blend;
        for (int i = displayed.Count - 1; i >= 0; i--)
        {
            var (t, s, max) = displayed[i];
            if (!t) { displayed.RemoveAt(i); displayedSet.Remove(t); continue; }
            t.localScale = Vector3.one * s * (1f + (max - 1f) * blend);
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
        new[] { "ESTATE YARD", "REC GROUND", "BRAMLEY SHOPS" },           // A6 North End
        new[] { "CONTAINER YARD", "CRANE QUAY", "DOCKERS' REST" },     // A7 East Docks
        new[] { "MARKET CROSS", "THE SHAMBLES", "CHURCH LANE" },          // A8 Old Town
        new[] { "ARCADE CORNER", "PROMENADE", "THE BEACH" },              // A5 Seafront
    };
    /// <summary>New-city display name of turf corner i (save keys keep the old names), or null outside the new city.</summary>
    public static string CornerName(int i)
    {
        if (!Active || i < 0 || i > 2) return null;
        return CornerNames[Area == CityAreaId.A2_StadiumQuarter ? 1 : Area == CityAreaId.A4_RailwayStationYard ? 2 : Area == CityAreaId.A6_NorthEnd ? 3
            : Area == CityAreaId.A7_EastDocks ? 4 : Area == CityAreaId.A8_OldTown ? 5 : Area == CityAreaId.A5_Seafront ? 6 : 0][i];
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
        return NewCityPrefabLibrary.Get("ui/" + prefabName, "Assets/NewCity/UI/Prefabs/World/" + prefabName + ".prefab");
    }

    public static string TaskPinPrefabName =>
        "UI_TaskPin_" + (Area == CityAreaId.A2_StadiumQuarter ? "Matchday" : AwayArea ? "Away" : "Home");

    /// <summary>WP9b: each Home operation at its real place in A1 (pavement in front of the door it uses).
    /// False outside the new city / other areas, so the old landmark placement stays as it was.</summary>
    public static bool OperationSpot(CityOperationType type, out Vector3 spot)
    {
        spot = default;
        if (!Active) return false;
        if (Area == CityAreaId.A2_StadiumQuarter) return A2Spot(type, out spot);   // WP13 T4
        if (Area == CityAreaId.A4_RailwayStationYard) return A4Spot(type, out spot);
        if (AwayArea) return LaterSpot(type, out spot);   // A5-A8 campaign areas
        if (Area != CityAreaId.A1_MarketStreet) return false;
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
        if (!Active) return false;
        if (Area == CityAreaId.A2_StadiumQuarter) return A2Copy(type, out title, out body);   // WP13 T4
        if (Area == CityAreaId.A4_RailwayStationYard) return A4Copy(type, out title, out body);
        if (Area != CityAreaId.A1_MarketStreet) return false;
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

    // ---- WP13 T4: A2 Matchday and A4 Away task places (WP9b section 4 tables; ids in CityPointIds). A missing point
    // returns false so the old landmark placement is used instead.
    static bool PointSpot(string id, out Vector3 spot)
    {
        var p = CityPointRegistry.Get(id);
        spot = p ? p.Position : default;
        return p;
    }

    static bool A2Spot(CityOperationType type, out Vector3 spot)
    {
        string id;
        switch (type)
        {
            case CityOperationType.ScoutDistrict: id = CityPointIds.A2_GateNorth; break;           // read the home end from the North Gate
            case CityOperationType.SupporterRally: id = CityPointIds.A2_PubFirm; break;            // The Firm Pub
            case CityOperationType.GatherSupplies: id = CityPointIds.A2_ShopGrill; break;          // Matchday Grill stall
            case CityOperationType.CollectTickets: id = CityPointIds.A2_GateMain; break;           // ticket windows at the Main Gate
            case CityOperationType.CommunityEvent: id = CityPointIds.A2_FanZone; break;            // fan zone gathering
            case CityOperationType.ObservePolice: id = CityPointIds.A2_GuardApproach; break;       // police checkpoint, stadium approach
            case CityOperationType.PrepareTransport: id = CityPointIds.A2_LaneNorthAway; break;    // station-side lane exit (rail side)
            case CityOperationType.FirstAid: id = CityPointIds.A2_PoliceBay2; break;               // beside the police vans
            default: id = CityPointIds.A2_GateEast; break;                                         // away end approach
        }
        return PointSpot(id, out spot);
    }

    /// <summary>A5-A8: operations at the area's key points (same slots as the 9-entry location table).</summary>
    static bool LaterSpot(CityOperationType type, out Vector3 spot)
    {
        var t = HomeLocations;
        string id;
        switch (type)
        {
            case CityOperationType.ScoutDistrict: id = t[6].point; break;      // the main fight spot
            case CityOperationType.SupporterRally: id = t[1].point; break;     // the pub
            case CityOperationType.GatherSupplies: id = t[3].point; break;
            case CityOperationType.CollectTickets: id = t[0].point; break;     // arrival
            case CityOperationType.CommunityEvent: id = t[2].point; break;
            case CityOperationType.ObservePolice: case CityOperationType.FirstAid: id = PoliceStaging; break;
            case CityOperationType.PrepareTransport: id = t[7].point; break;   // extraction side
            default: id = t[8].point; break;
        }
        return PointSpot(id, out spot);
    }

    static bool A4Spot(CityOperationType type, out Vector3 spot)
    {
        string id;
        switch (type)
        {
            case CityOperationType.ScoutDistrict: id = CityPointIds.A4_Corner; break;              // crossing corner
            case CityOperationType.SupporterRally: id = CityPointIds.A4_ShopCafe; break;           // station cafe
            case CityOperationType.GatherSupplies: id = CityPointIds.A4_TaxiRank; break;           // taxi rank
            case CityOperationType.CollectTickets: id = CityPointIds.A4_Arrival; break;            // Platform 2 arrival
            case CityOperationType.CommunityEvent: id = CityPointIds.A4_ClockTower; break;         // under the clock
            case CityOperationType.ObservePolice: id = CityPointIds.A4_LevelCrossing; break;       // level crossing, police van
            case CityOperationType.PrepareTransport: id = CityPointIds.A4_Platform1; break;        // the train home
            case CityOperationType.FirstAid: id = CityPointIds.A4_PoliceBay; break;                // escort van on the forecourt
            default: id = CityPointIds.A4_AwayEnd; break;                                          // route to the away end
        }
        return PointSpot(id, out spot);
    }

    static bool A2Copy(CityOperationType type, out string title, out string body)
    {
        switch (type)
        {
            case CityOperationType.ScoutDistrict: title = "NORTH GATE LOOKOUT"; body = "Walk to the North Gate and read the home end before the crowds arrive."; break;
            case CityOperationType.SupporterRally: title = "FIRM PUB MEET"; body = "Fill The Firm Pub and get the home end singing before kick-off."; break;
            case CityOperationType.GatherSupplies: title = "MATCHDAY GRILL RUN"; body = "Queue at the Matchday Grill and carry the supplies back to the crew."; break;
            case CityOperationType.CollectTickets: title = "MAIN GATE TICKETS"; body = "Work the ticket windows at the Main Gate and get the crew through the turnstiles."; break;
            case CityOperationType.CommunityEvent: title = "FAN ZONE GATHERING"; body = "Gather the home crowd in the fan zone and keep the mood up."; break;
            case CityOperationType.ObservePolice: title = "APPROACH CHECKPOINT WATCH"; body = "Watch the police vans and barrier line on the stadium approach."; break;
            case CityOperationType.PrepareTransport: title = "STATION LANE WATCH"; body = "Cover the lane to the station where the rival firm arrives."; break;
            case CityOperationType.FirstAid: title = "VAN BAY FIRST AID"; body = "Patch up the hurt beside the police van bay at the stadium."; break;
            default: title = "EAST GATE PREP"; body = "Walk the crew to the East Gate and size up the away end approach."; break;
        }
        return true;
    }

    static bool A4Copy(CityOperationType type, out string title, out string body)
    {
        switch (type)
        {
            case CityOperationType.ScoutDistrict: title = "CROSSING CORNER SCOUT"; body = "Check their corner by the level crossing before you take it."; break;
            case CityOperationType.SupporterRally: title = "STATION CAFE MEET"; body = "Meet the travellers at the station cafe and keep their heads together."; break;
            case CityOperationType.GatherSupplies: title = "TAXI RANK RUN"; body = "Use the taxi rank as the drop and gather what the travellers need."; break;
            case CityOperationType.CollectTickets: title = "PLATFORM 2 ARRIVAL"; body = "Meet the regional train on Platform 2 and collect the travellers' tickets."; break;
            case CityOperationType.CommunityEvent: title = "CLOCK TOWER MEETING"; body = "Gather the travelling crew under the station clock."; break;
            case CityOperationType.ObservePolice: title = "LEVEL CROSSING WATCH"; body = "Watch the police van and barriers at the level crossing."; break;
            case CityOperationType.PrepareTransport: title = "PLATFORM 1 HOME TRAIN"; body = "Check Platform 1 so the crew can board the train home."; break;
            case CityOperationType.FirstAid: title = "FORECOURT FIRST AID"; body = "Patch the hurt beside the escort van on the forecourt."; break;
            default: title = "AWAY END ROUTE"; body = "Walk the level crossing route the travellers take to the away end."; break;
        }
        return true;
    }

    /// <summary>HomeTerritorySystem plots: 0 HQ (kit Supporters Club), 1 supply yard, 2 training yard.</summary>
    public static Vector3 HomeSite(int site, Vector3 fallback) =>
        Point(site == 0 ? CityPointIds.A1_HQ : site == 1 ? CityPointIds.A1_SupplyYard : CityPointIds.A1_TrainingYard, fallback);

    /// <summary>Turns the mode on and opens the Gameplay scene (Home). Call instead of loading "Gameplay" directly.</summary>
    public static void Begin(CityAreaId area = CityAreaId.A1_MarketStreet)
    {
        picked = true; Area = area; Active = true; Ready = false; LastError = null; Stage = "begin"; TaskPins.Clear(); arrivalLane = null;
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
        GameManager.LoadScene("Gameplay");   // 23 Dec: through the loading transition (real progress bar)
    }

    /// <summary>WP13 T7: player-facing entry. Turns the mode on for a Gameplay scene that is ALREADY loaded (the normal
    /// game flow loaded it), instead of reloading it. Area follows CityGameplay.HomeMode, which every entry
    /// sets before the load (25 Dec: it asked for an ACTIVE saved session, a new trip has none yet, so every trip from the menu opened Home).</summary>
    public static void BeginInScene(Scene scene)
    {
        var d = GameManager.Data;
        Area = d != null && !CityGameplay.HomeMode ? HooliganCampaign.AwayArea(d) : CityAreaId.A1_MarketStreet;   // A4 unless a campaign level 8-12 area is live
        Active = true; Ready = false; LastError = null; Stage = "begin"; TaskPins.Clear(); arrivalLane = null;
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
        Setup(scene);
    }

    /// <summary>WP13 T7: area travel (A1 Home <-> A2 Matchday). Saves first, then reopens the Gameplay scene on the target
    /// area. Crew, cash, reputation, morale and heat live in PlayerData, so they carry over; only the world is rebuilt.</summary>
    public static bool Travel(CityAreaId target)
    {
        if (!Active || !Ready || travelling || target == Area || target == CityAreaId.None) return false;
        travelling = true;
        TravelFade.Run(TravelRoutine(target));
        return true;
    }
    static bool travelling;
    /// <summary>Entry lane of the area being travelled to (null = the area's default entry). A1 from A2 -> East lane, A2 from A1 -> West (home) lane.</summary>
    static string arrivalLane;
    static IEnumerator TravelRoutine(CityAreaId target)
    {
        yield return TravelFade.To(1f, .3f);                       // short fade out, crew keeps playing until black
        GameManager.Save();                                        // crew, money, reputation, morale, heat live in PlayerData
        Begin(target);                                             // old area scene unloads with Gameplay; the new one streams in additively
        arrivalLane = target == CityAreaId.A1_MarketStreet ? CityPointIds.A1_LaneEast
                    : target == CityAreaId.A2_StadiumQuarter ? CityPointIds.A2_LaneWestHome : null;
        SceneManager.sceneLoaded += ClearTravel;
        float until = Time.realtimeSinceStartup + 90f;             // fail-safe: never leave the screen black
        while (Active && !Ready && LastError == null && Time.realtimeSinceStartup < until) yield return null;
        float settle = Time.realtimeSinceStartup + .8f;            // let BattleManager place the crew on the lane
        while (Time.realtimeSinceStartup < settle) yield return null;
        yield return TravelFade.To(0f, .35f);
    }
    static void ClearTravel(Scene scene, LoadSceneMode mode)
    {
        if (scene.name != "Gameplay") return;
        SceneManager.sceneLoaded -= ClearTravel; travelling = false;
    }

    /// <summary>Full-screen black overlay that survives the Gameplay reload (own canvas, unscaled time).</summary>
    sealed class TravelFade : MonoBehaviour
    {
        static TravelFade inst; CanvasGroup group;
        static TravelFade Get()
        {
            if (inst) return inst;
            var go = new GameObject("NewCityTravelFade"); DontDestroyOnLoad(go);
            var canvas = go.AddComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 32000;
            inst = go.AddComponent<TravelFade>(); inst.group = go.AddComponent<CanvasGroup>(); inst.group.alpha = 0; inst.group.blocksRaycasts = false;
            var img = new GameObject("Black").AddComponent<UnityEngine.UI.Image>(); img.color = Color.black; img.raycastTarget = false;
            img.transform.SetParent(go.transform, false);
            var rt = img.rectTransform; rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;
            return inst;
        }
        public static void Run(IEnumerator routine) => Get().StartCoroutine(routine);
        public static IEnumerator To(float alpha, float seconds)
        {
            var g = Get().group; float from = g.alpha; g.blocksRaycasts = true;
            for (float t = 0; t < seconds; t += Time.unscaledDeltaTime) { g.alpha = Mathf.Lerp(from, alpha, Mathf.SmoothStep(0, 1, t / seconds)); yield return null; }
            g.alpha = alpha; g.blocksRaycasts = alpha > .01f;
        }
    }

    /// <summary>Exit lanes: the crew walks to the lane point to travel. Armed only after the crew has been 25 m away from
    /// it since the area became ready (the crew spawns on the entry lane), 8 s cool-down, one travel at a time.</summary>
    static (string point, CityAreaId target)[] ExitLanes =>
        Area == CityAreaId.A1_MarketStreet ? new[] { (CityPointIds.A1_LaneEast, CityAreaId.A2_StadiumQuarter) }
        : Area == CityAreaId.A2_StadiumQuarter ? new[] { (CityPointIds.A2_LaneWestHome, CityAreaId.A1_MarketStreet) }
        : new (string, CityAreaId)[0];

    sealed class AreaExit : MonoBehaviour
    {
        readonly HashSet<string> armed = new HashSet<string>();
        float readyAt = -1f, next;
        void Update()
        {
            if (!Active || !Ready || travelling) return;
            if (readyAt < 0) readyAt = Time.time;
            if (Time.time < next || Time.time < readyAt + 8f) return;
            next = Time.time + .4f;
            var bm = BattleManager.instance; if (!bm) return;
            foreach (var (id, target) in ExitLanes)
            {
                var p = CityPointRegistry.Get(id); if (!p) continue;
                bool anyNear = false, allFar = true;
                foreach (var a in bm.PlayerAgents)
                {
                    if (!a || !a.IsAlive) continue;
                    var dv = a.transform.position - p.Position; dv.y = 0;
                    float m = dv.magnitude;
                    if (m < 7f) anyNear = true;
                    if (m < 25f) allFar = false;
                }
                if (allFar) armed.Add(id);
                else if (anyNear && armed.Contains(id) && Travel(target)) return;
            }
        }
    }

    /// <summary>25 Dec: called for every normal load of the city (menu, trip, back home, try again). The mode stays on for the whole run of the app, so
    /// without this the city reopened on the LAST ground: a trip after a visit Home showed Home, and Home after a trip showed the away ground.</summary>
    static bool picked;
    public static void Retarget(bool fromMenu)
    {
        if (picked) { picked = false; return; }   // Begin(area) chose it
        if (!Active) return;   // first load: BeginInScene picks the ground
        if (!CityGameplay.HomeMode) Area = HooliganCampaign.AwayArea(GameManager.Data);
        else if (fromMenu || AwayArea) Area = CityAreaId.A1_MarketStreet;   // a reload in the stadium quarter (matchday) stays there
        Ready = false; LastError = null; TaskPins.Clear(); arrivalLane = null;
    }

    public static void End()
    {
        Active = false; Ready = false; arrivalLane = null;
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
            var visualLoad = CityAreaCatalog.LoadVisual(entry);   // 23 Dec: companion scene (combined meshes, ring) of a split area
            while (visualLoad != null && !visualLoad.isDone) yield return null;
            Stage = "area loaded";
            yield return null;   // CityPoints register in OnEnable; NavMeshSurface adds its data
            var missing = HomeLocations.Where(l => !CityPointRegistry.Get(l.point)).Select(l => l.point).ToList();
            if (missing.Count > 0) { LastError = "Missing CityPoints: " + string.Join(", ", missing); yield break; }
            LightArea();
            AddTaskPins();
            Ready = true; Stage = "ready";
            if (!gameObject.GetComponent<CityAreaStreamer>()) gameObject.AddComponent<CityAreaStreamer>();   // 23 Dec: Home streams A1-A4 too
            if (!gameObject.GetComponent<AreaExit>()) gameObject.AddComponent<AreaExit>();   // WP13 T7
        }


        /// <summary>WP9b: hooligan mode has no persistent new-city scene, so it lights the area itself with the same
        /// presets: Matchday Dusk (bright evening) by default, Day if the player chose it. The old city's sun is reused
        /// and our global volume outranks its post stack.</summary>
        void LightArea()
        {
            if (HooliganManager.NewCity.CityLightingManager.Instance) return;
            var area = Object.FindFirstObjectByType<HooliganManager.NewCity.CityArea>();
            if (!area || area.Presets == null || area.Presets.Length == 0) return;
            if (area.RenderAsset)
            {   // same render settings and AA as the city framework High tier (MSAA 4x, soft shadows, aniso); restored on exit
                previousPipeline = HooliganManager.NewCity.CityQualityTiers.ProjectPipeline(); previousAniso = UnityEngine.QualitySettings.anisotropicFiltering; swappedPipeline = true;
                UnityEngine.QualitySettings.renderPipeline = area.RenderAsset;
                UnityEngine.QualitySettings.anisotropicFiltering = AnisotropicFiltering.ForceEnable;
            }
            Light sun = RenderSettings.sun;
            if (!sun) foreach (var l in Object.FindObjectsByType<Light>(FindObjectsSortMode.None)) if (l.type == LightType.Directional) { sun = l; break; }
            if (!sun) { var s = new GameObject("New city sun"); s.transform.SetParent(transform, false); sun = s.AddComponent<Light>(); sun.type = LightType.Directional; }
            HooliganManager.NewCity.ContactShade.Ensure(transform, true);
            var go = new GameObject("New city lighting"); go.transform.SetParent(transform, false);
            var volume = go.AddComponent<UnityEngine.Rendering.Volume>(); volume.isGlobal = true; volume.priority = 100;
            var mgr = go.AddComponent<HooliganManager.NewCity.CityLightingManager>();
            mgr.Configure(sun, volume, Camera.main, area.Presets);
            mgr.Apply(HooliganManager.NewCity.CityLightingManager.Preferred);
        }
        UnityEngine.Rendering.RenderPipelineAsset previousPipeline; AnisotropicFiltering previousAniso; bool swappedPipeline;
        void OnDestroy()
        {
            if (swappedPipeline) { UnityEngine.QualitySettings.renderPipeline = previousPipeline; UnityEngine.QualitySettings.anisotropicFiltering = previousAniso; }
            if (Active) { Ready = false; Stage += " (host destroyed)"; }
        }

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
            if (HooliganManager.NewCity.UI.WorldUILabel.HideInGame) return;   // 20 Dec: no floating 3D markers; tasks live in the objectives panel
            GameObject prefab = WorldUI(TaskPinPrefabName);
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
