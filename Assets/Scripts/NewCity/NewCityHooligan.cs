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
