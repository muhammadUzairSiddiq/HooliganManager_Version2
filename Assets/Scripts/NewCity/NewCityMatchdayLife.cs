using UnityEngine;

namespace HooliganManager.NewCity
{
    /// <summary>
    /// 23 Dec: the matchday crowd in the new city follows the Hooligan Matchday phases (client, 19 Sep: pubs and streets fill up,
    /// rival fans arrive, police presence rises, the crowd heads for the stadium at kick-off and pours out at full time).
    /// It only drives CityCrowd.KitDensity (share of each kit on the street) and CityCrowd.WalkSpeedScale; the phase comes from
    /// StadiumMatchdayActivity. Chants, flags and the arrival actions already come from that director (CityCrowd.Play).
    /// No allocations: a 0.4 s tick eases five floats. Outside a matchday (no director) everything stays at 1.
    /// </summary>
    public sealed class NewCityMatchdayLife : MonoBehaviour
    {
        static NewCityMatchdayLife instance;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (instance) return;
            var go = new GameObject("NewCityMatchdayLife");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<NewCityMatchdayLife>();
        }

        // Kit order: Home, Rival, Police, Steward, Mounted. Targets per phase (share of the people on the street).
        static readonly float[] Preparation = { .85f, .15f, .60f, .8f, .8f };
        static readonly float[] Arrival = { .70f, 0f, .50f, .7f, .6f };
        static readonly float[] BuildUp = { 1f, 0f, .65f, .85f, .8f };      // pubs and pavements full
        static readonly float[] Pressure = { 1f, 1f, .90f, 1f, 1f };         // rival groups walk in from the station, police up
        static readonly float[] Kickoff = { .30f, .30f, 1f, 1f, 1f };        // the street empties into the stadium, police hold the routes
        static readonly float[] Dispersal = { 1f, 1f, 1f, 1f, 1f };          // pour out
        static readonly float[] Aftermath = { .60f, .40f, .75f, .8f, .8f };
        static readonly float[] Normal = { 1f, 1f, 1f, 1f, 1f };

        float next;

        // 23 Dec: the authored A2 crowd is thin (about 6 fans at the forecourt). When a matchday starts, add dense groups around the
        // fan zone, pub, gates and grill, a rival column from the station side and police at the gates. They are ordinary CityCrowd
        // groups (pooled instanced meshes, impostors beyond meshDistance), thinned and raised by KitDensity per phase. The crowd is
        // rebuilt once (enabled off/on), never per frame.
        readonly System.Collections.Generic.HashSet<CityCrowd> boosted = new System.Collections.Generic.HashSet<CityCrowd>();
        float nextScan;
        readonly System.Collections.Generic.HashSet<CityCrowd> baked = new System.Collections.Generic.HashSet<CityCrowd>();
        readonly System.Collections.Generic.Dictionary<CityCrowd, int> tries = new System.Collections.Generic.Dictionary<CityCrowd, int>();
        static string Lib(CityCrowd c, int i) { var l = c.kitLibraries != null && i < c.kitLibraries.Length ? c.kitLibraries[i] : null; return l ? (l.variants != null ? l.variants.Length.ToString() : "0") : (c.poseLibrary ? "pose" : "none"); }

        void Boost()
        {
            if (Time.unscaledTime < nextScan) return; nextScan = Time.unscaledTime + 4f;
            foreach (var crowd in FindObjectsByType<CityCrowd>(FindObjectsSortMode.None))
            {
                var area = crowd.GetComponentInParent<CityArea>();
                if (!area || area.Id != CityAreaId.A2_StadiumQuarter) continue;
                bool fresh = boosted.Add(crowd);
                if (!fresh && (baked.Contains(crowd) || !tries.TryGetValue(crowd, out var tn) || tn >= 5)) continue;
                tries[crowd] = fresh ? 1 : tries[crowd] + 1;
                int seed = 9100;
                if (fresh) {
                Area(crowd, CityPointIds.A2_FanZone, CityCrowd.Kit.Home, 7f, 26, ref seed);
                Area(crowd, CityPointIds.A2_PubFirm, CityCrowd.Kit.Home, 5f, 20, ref seed);
                Area(crowd, CityPointIds.A2_GateMain, CityCrowd.Kit.Home, 7f, 24, ref seed);
                Area(crowd, CityPointIds.A2_GateNorth, CityCrowd.Kit.Home, 5f, 12, ref seed);
                Area(crowd, CityPointIds.A2_ShopGrill, CityCrowd.Kit.Home, 4f, 12, ref seed);
                Area(crowd, CityPointIds.A2_GateEast, CityCrowd.Kit.Rival, 5f, 14, ref seed);
                Area(crowd, CityPointIds.A2_LaneNorthAway, CityCrowd.Kit.Rival, 4f, 12, ref seed);
                Line(crowd, CityPointIds.A2_LaneNorthAway, CityPointIds.A2_GateMain, CityCrowd.Kit.Rival, 14, ref seed);
                Line(crowd, CityPointIds.A2_LaneWestHome, CityPointIds.A2_FanZone, CityCrowd.Kit.Home, 16, ref seed);
                // the plaza and the crew's route to the stadium (client: matchday must feel full where the action is); flanking groups, visual only, no colliders
                Area(crowd, CityPointIds.A2_GuardApproach, CityCrowd.Kit.Home, 5f, 18, ref seed, false, new Vector3(-10f, 0, 0));
                Area(crowd, CityPointIds.A2_GuardApproach, CityCrowd.Kit.Home, 5f, 18, ref seed, false, new Vector3(10f, 0, 0));
                Area(crowd, CityPointIds.A2_Stadium, CityCrowd.Kit.Home, 7f, 24, ref seed, false, new Vector3(0, 0, -9f));   // the flag and chant group
                Line(crowd, CityPointIds.A2_GuardApproach, CityPointIds.A2_GateMain, CityCrowd.Kit.Home, 12, ref seed);
                Area(crowd, CityPointIds.A2_GateMain, CityCrowd.Kit.Police, 3f, 6, ref seed, true);
                Area(crowd, CityPointIds.A2_GateNorth, CityCrowd.Kit.Police, 3f, 4, ref seed, true);
                }
                int before = crowd.Population; bool wasOn = crowd.enabled, active = crowd.gameObject.activeInHierarchy;
                if (!wasOn || !active) { Debug.Log($"[MatchdayLife] crowd not running (enabled {wasOn}, active {active}, groups {crowd.groups.Count}); will retry"); continue; }
                crowd.enabled = false; crowd.enabled = true;   // OnEnable bakes the groups (once)
                Debug.Log($"[MatchdayLife] phase {(StadiumMatchdayActivity.Instance != null ? StadiumMatchdayActivity.Instance.CurrentPhase : "NO-DIRECTOR")}, spawned {crowd.Population - before} fans in {crowd.groups.Count} groups (population {before} -> {crowd.Population}; libs home {Lib(crowd, 0)} rival {Lib(crowd, 1)} police {Lib(crowd, 2)}; try {tries[crowd]})");
                if (crowd.Population > 0) baked.Add(crowd);
            }
        }

        static readonly int[] HomeActions = { 0, 1, 5, 7 }, RivalActions = { 2, 3, 6 }, WalkActions = { 9 }, HoldActions = { 0 };

        static void Area(CityCrowd crowd, string id, CityCrowd.Kit kit, float half, int count, ref int seed, bool still = false, Vector3 shift = default)
        {
            if (!CityPointRegistry.TryGet(id, out var p)) return;
            var c = p.Position + shift;
            crowd.groups.Add(new CityCrowd.Group
            {
                name = "Matchday " + kit + " " + id, kit = kit, count = count, still = still, seed = seed++,
                a = c + new Vector3(-half, 0, -half), b = c + new Vector3(half, 0, half), face = c + new Vector3(0, 0, 12f),
                actions = still ? HoldActions : kit == CityCrowd.Kit.Rival ? RivalActions : HomeActions
            });
        }

        static void Line(CityCrowd crowd, string from, string to, CityCrowd.Kit kit, int count, ref int seed)
        {
            if (!CityPointRegistry.TryGet(from, out var a) || !CityPointRegistry.TryGet(to, out var b)) return;
            crowd.groups.Add(new CityCrowd.Group
            {
                name = "Matchday walkers " + kit, kit = kit, count = count, line = true, walk = true, seed = seed++, speed = 1.3f, spread = 1.2f,
                a = a.Position, b = b.Position, face = b.Position, actions = WalkActions
            });
        }

        void Update()
        {
            if (Time.unscaledTime < next) return; next = Time.unscaledTime + .4f;
            var act = StadiumMatchdayActivity.Instance;
            float[] target = Normal; float walk = 1f;
            bool hooliganA2 = NewCityHooligan.Active && NewCityHooligan.Area == CityAreaId.A2_StadiumQuarter;   // the Hooligan Matchday area (not Police mode)
            if (act == null && hooliganA2) { Boost(); target = Arrival; }   // no director yet: the pavements are still busy
            else if (act != null && !act.HasStarted) { Boost(); target = Arrival; }   // matchday day but not begun
            else if (act != null)
            {
                Boost();
                switch (act.CurrentPhase)
                {
                    case "ARRIVAL": target = Arrival; break;
                    case "BUILDUP": target = BuildUp; break;
                    case "RIVALPRESSURE": target = Pressure; walk = 1.15f; break;
                    case "KICKOFF": target = Kickoff; walk = 1.6f; break;
                    case "DISPERSAL": target = Dispersal; walk = 1.5f; break;
                    case "AFTERMATH": target = Aftermath; break;
                    default: target = Preparation; break;
                }
            }
            var d = CityCrowd.KitDensity; float step = .4f * .12f;   // about 8 s from empty to full
            for (int i = 0; i < d.Length; i++) d[i] = Mathf.MoveTowards(d[i], target[i], step);
            CityCrowd.WalkSpeedScale = Mathf.MoveTowards(CityCrowd.WalkSpeedScale, walk, .05f);
        }
    }
}
