using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace HooliganManager.NewCity.Police
{
    /// <summary>
    /// WP10 entry (design section 11): Police mode in the new city, behind a flag like WP9. Off by default: only the
    /// dev entry (NewCityHud "POLICE" button in development builds / the editor) or the editor playtest
    /// (<see cref="Run"/>) turns it on. It runs on NewCity_Persistent with the AreaLoader, CityCameraRig, lighting and
    /// quality tiers; the old Police mode, the old Gameplay scene and the Hooligan save are never touched.
    /// </summary>
    public static class PoliceMode
    {
        public static bool Active { get; private set; }
        /// <summary>23 Dec: the nearest NavMesh point on the street. A point more than 1.5 m above the street (a roof, a deck) is never accepted: the search is retried from street level, and failing that the point drops to the street.</summary>
        public const float StreetY = 0f, MaxAboveStreet = 1.5f;
        static GameObject standingBarrier;
        /// <summary>23 Dec: the barrier to carry, plant or topple. A standing barrier of the street dressing is cloned when there is one, so a moved barrier has exactly the same materials and LODs as the standing ones (the bare kit model rendered as flat red blocks); the kit model is the fallback.</summary>
        public static GameObject BarrierModel()
        {
            if (!standingBarrier)
                foreach (var area in Object.FindObjectsByType<CityArea>(FindObjectsSortMode.None))
                {
                    var props = area.transform.Find("Dressing/Props"); if (!props) continue;
                    for (int i = 0; i < props.childCount && !standingBarrier; i++) if (props.GetChild(i).name.StartsWith("Barrier_Crowd_Police")) standingBarrier = props.GetChild(i).gameObject;
                }
            return standingBarrier ? standingBarrier : NewCityHooligan.KitModel("Props/Barrier_Crowd_Police");
        }
        public static Vector3 StreetSnap(Vector3 p, float radius)
        {
            bool found = UnityEngine.AI.NavMesh.SamplePosition(p, out var h, radius, UnityEngine.AI.NavMesh.AllAreas); var first = h.position;
            if (found && h.position.y <= StreetY + MaxAboveStreet) return h.position;
            var low = new Vector3(p.x, StreetY, p.z);
            for (float r = 1.5f; r <= radius + 6f; r += 1.5f)
                if (UnityEngine.AI.NavMesh.SamplePosition(low, out h, r, UnityEngine.AI.NavMesh.AllAreas) && h.position.y <= StreetY + MaxAboveStreet) return h.position;
            return found ? first : p;   // no street-level NavMesh near it (a genuinely raised area): keep the old behaviour, never invent a point
        }
        public static CityAreaId Area { get; private set; } = CityAreaId.A3_CivicSquare;
        public static PoliceOperation Op { get; private set; }
        public static PoliceHud Hud { get; private set; }
        public static string LastError { get; private set; }
        public static int Runs { get; private set; }
        static GameObject host;
        static AreaLoader hooked;
        static readonly List<GameObject> tracked = new List<GameObject>();
        static readonly Dictionary<Color, Material> flats = new Dictionary<Color, Material>();

        /// <summary>From outside the new city (dev menu): open NewCity_Persistent on `area` with Police mode on.</summary>
        public static void Begin(CityAreaId area = CityAreaId.A3_CivicSquare)
        {
            Area = area; Active = true;
            NewCityBootstrap.RequestedStartArea = area;
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            GameManager.LoadScene("NewCity_Persistent");   // 23 Dec: through the loading transition + shader warmup (falls back to a plain load without a SceneTransitionManager), as NewCityHooligan.Begin
        }

        static void OnSceneLoaded(Scene s, LoadSceneMode mode)
        {
            if (s.name != "NewCity_Persistent") return;
            SceneManager.sceneLoaded -= OnSceneLoaded;
            Hook();
        }

        /// <summary>Inside NewCity_Persistent: start Police mode on `area` (loads it if it is not the current area).</summary>
        public static void Run(CityAreaId area) { var m = PoliceCampaign.Pick(area); RunPicked(m != null && m.Lesson > 0 ? m.Area : area); }

        /// <summary>22 Dec: play a campaign mission (replay of any unlocked one) or an endless shift (no = 0).</summary>
        public static bool RunMission(int no)
        {
            if (no == 0) { PoliceCampaign.SelectEndless(); RunPicked(Area == CityAreaId.None ? CityAreaId.A1_MarketStreet : Area, true); return true; }
            if (!PoliceCampaign.Select(no)) return false;
            // 25 Dec: from one lesson to the next on the same streets nothing has to load again (it took up to 50 s); the lesson's own people and vans go with its host object
            bool sameStreets = Op && Op.MissionNo >= PoliceLessons.First && PoliceCampaign.Current.Lesson > 0 && PoliceCampaign.Current.Lesson <= 6;
            RunPicked(PoliceCampaign.Current.Area, !sameStreets); return true;
        }

        public static void RunPicked(CityAreaId area, bool reload = false)
        {
            Area = area; Active = true; LastError = null;
            if (!Hook()) return;
            var loader = AreaLoader.Instance;
            if (!reload && loader.CurrentArea && loader.CurrentArea.Id == area && !loader.IsLoading) Build(loader.CurrentArea);
            else loader.Load(area);
        }

        static bool Hook()
        {
            var loader = AreaLoader.Instance;
            if (!loader) { LastError = "No AreaLoader (open NewCity_Persistent)"; return false; }
            if (hooked != loader)
            {
                if (hooked) { hooked.AreaShown -= OnShown; hooked.AreaLoading -= OnLoading; }
                loader.AreaShown += OnShown; loader.AreaLoading += OnLoading;
                hooked = loader;
            }
            return true;
        }

        public static void End()
        {
            Active = false;
            Teardown();
            if (hooked) { hooked.AreaShown -= OnShown; hooked.AreaLoading -= OnLoading; hooked = null; }
        }

        /// <summary>Retry from the checkpoint (the operation fails at Public Order 0, lose rule pending client): the area
        /// reloads, so the adopted vans and crossing arms are fresh.</summary>
        public static void Retry()
        {
            Teardown();
            if (AreaLoader.Instance) AreaLoader.Instance.Load(Area);
        }

        static void OnLoading(CityAreaId id) => Teardown();

        static void OnShown(CityArea area)
        {
            if (!Active || !area) return;
            Area = area.Id;
            if (!PoliceCampaign.EndlessRequested && (PoliceCampaign.Current == null || PoliceCampaign.Current.Area != area.Id)) PoliceCampaign.Pick(area.Id);   // 22 Dec: menu entry (Begin) and area changes pick the mission of this area
            if (PoliceCampaign.Current != null && PoliceCampaign.Current.Lesson > 0 && PoliceCampaign.Current.Area != area.Id && AreaLoader.Instance) { AreaLoader.Instance.Load(PoliceCampaign.Current.Area); return; }   // 23 Dec: the lesson plays in its own area
            Build(area);
        }

        static void Build(CityArea area)
        {
            Teardown();
            try
            {
                host = new GameObject("Police Mode (WP10)");
                var persistent = AreaLoader.Instance ? AreaLoader.Instance.gameObject.scene : SceneManager.GetActiveScene();
                if (persistent.IsValid()) SceneManager.MoveGameObjectToScene(host, persistent);
                var op = host.AddComponent<PoliceOperation>();
                op.Area = area.Id;
                op.Career = PoliceSave.Load();
                PoliceStation.Apply(op.Career); op.CuffSeconds *= PoliceStation.CuffFactor(op.Career); PoliceVanUnit.SpeedFactor = PoliceStation.VanFactor(op.Career);   // 22 Dec: station upgrades
                Op = op;
                PoliceScenarios.Setup(op, area, host.transform);
                Hud = host.AddComponent<PoliceHud>();
                Hud.Bind(op);
                PoliceRenderBudget.Attach(op);   // 20 Dec: near-set shadows, blob shadows, baked-pose crowd beyond the near set
                WorldUIBatcher.Ensure(host);      // 20 Dec: on-map labels drawn per material, not per label
                op.Begin();
                HooliganManager.UIKit.Wp15.Wp15PoliceLevels.Attach(op);   // 25 Dec: lessons 1-7 step by step (hand, one line, only the shown step reacts)
                if (PoliceTutorial.Wanted(op)) { op.Beats.Clear(); PoliceTutorial.Attach(op, host.transform); }   // 22 Dec: first-time tutorial in mission 1 (the authored beats would bury the lesson)
                Runs++;
            }
            catch (System.Exception e)
            {
                LastError = e.ToString();
                Debug.LogException(e);
            }
        }

        static void Teardown()
        {
            foreach (var g in tracked) if (g) Object.Destroy(g);
            tracked.Clear();
            if (host) Object.Destroy(host);
            host = null; Op = null; Hud = null;
            PoliceOperation.Groups.Clear(); PoliceOperation.Lines.Clear(); CityCrowd.ClearNothing();
        }

        // ------------------------------------------------------------------ shared helpers

        /// <summary>A WP12 world-UI prefab instance (pooled per owner; destroyed with the mode).</summary>
        public static GameObject WorldUI(string prefabName, Transform parent)
        {
            var prefab = NewCityHooligan.WorldUI(prefabName);
            if (!prefab) return null;
            var go = Object.Instantiate(prefab, parent, false);
            if (!parent) Track(go);
            return go;
        }

        public static void Track(GameObject go) { if (go && !tracked.Contains(go)) tracked.Add(go); }

        public static Material FlatMaterial(Color c)
        {
            if (flats.TryGetValue(c, out var m) && m) return m;
            // 26 Dec: the phone build had no URP Unlit (nothing referenced it): this threw inside PutOnCuffs, the arrest stopped and no van came. Resources/ShaderKeep keeps
            // the shader in every build; Sprites/Default is in "Always Included Shaders", so a missing shader can never stop an arrest again
            var shader = Shader.Find("Universal Render Pipeline/Unlit"); if (!shader) shader = Shader.Find("Sprites/Default");
            m = new Material(shader) { name = "WP10 flat " + ColorUtility.ToHtmlStringRGB(c) };
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            if (m.HasProperty("_Color")) m.SetColor("_Color", c);
            flats[c] = m;
            return m;
        }

        public static Vector3 Point(string id, Vector3 fallback) => CityPointRegistry.TryGet(id, out var p) ? p.Position : fallback;
        public static CityPoint PointOf(string id) => CityPointRegistry.Get(id);

        /// <summary>Waypoints along a CrowdRoute spline point (every ~8 m).</summary>
        public static List<Vector3> RoutePoints(string id, bool reverse = false)
        {
            var list = new List<Vector3>();
            var p = CityPointRegistry.Get(id);
            if (!p) return list;
            if (p.Spline == null) { list.Add(p.Position); return list; }
            float len = 0; Vector3 prev = p.RoutePosition(0);
            for (int i = 1; i <= 20; i++) { var q = p.RoutePosition(i / 20f); len += Vector3.Distance(prev, q); prev = q; }
            int n = Mathf.Clamp(Mathf.CeilToInt(len / 8f), 2, 40);
            for (int i = 0; i <= n; i++) list.Add(p.RoutePosition((float)i / n));
            if (reverse) list.Reverse();
            return list;
        }
    }
}
