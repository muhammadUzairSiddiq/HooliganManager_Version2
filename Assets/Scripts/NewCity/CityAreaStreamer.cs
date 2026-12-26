using System;
using System.Collections;
using System.Collections.Generic;
using Unity.AI.Navigation;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

namespace HooliganManager.NewCity
{
    /// <summary>
    /// 23 Dec seamless city. Streams the area scenes (A1..A4, baked at their world offsets, see <see cref="CityWorldLayout"/>)
    /// by camera position: an area loads additively, async, when the camera focus comes within <see cref="preloadRing"/> metres of
    /// its ground, and unloads when the focus is more than <see cref="keepRing"/> away (and none of the player's crew is inside).
    /// - one scene operation at a time, no loading screen, no fade; <c>Application.backgroundLoadingPriority = Low</c> makes Unity
    ///   integrate the loaded scene in small slices over many frames instead of one hitch;
    /// - the camera bounds become the union of the loaded areas, so dragging simply carries on into the next area;
    /// - units are never owned by an area scene: the home (persistent) scene stays active, so crews, rivals and pedestrians walk
    ///   across borders and survive an unload (units left inside an unloading area are rescued into the home scene when they stand
    ///   inside another loaded area, otherwise they go with the area);
    /// - NavMeshLinks are cut along every shared border once both sides are loaded, so units path across;
    /// - the rooftop backdrop ring side facing a loaded neighbour is hidden (so no roofs stand on the neighbour's street).
    /// Lives in NewCity_Persistent (AreaLoader teleports and the first load still go through AreaLoader; the streamer adopts them).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CityAreaStreamer : MonoBehaviour
    {
        // 23 Dec: new field names on purpose (the old preloadRing/keepRing values were serialized into the scene): start loading 120 m before the area is in view, unload at 160 m
        [SerializeField] float preloadMetres = 120f;
        [SerializeField] int renderersPerFrame = 8;   // companion scene: renderers switched on per frame (spreads the mesh upload)
        [SerializeField] float keepMetres = 160f;
        [SerializeField] float tickSeconds = .2f;
        [SerializeField] float linkSpacing = 5f;
        [Tooltip("Seconds the camera must be calm before Resources.UnloadUnusedAssets runs after an unload.")]
        [SerializeField] float cleanupCalm = 1.5f;

        public static CityAreaStreamer Instance { get; private set; }

        public sealed class Loaded
        {
            public CityAreaId id; public CityArea area; public Scene scene, visual; public Rect ground;
            public Transform[] ringSides = new Transform[4];   // E, W, N, S (child "Backdrop ring E" ... under "Backdrop ring (visual only)")
            public List<GameObject> links = new List<GameObject>();
            List<NavIntegrity.Solid> walls; public List<NavIntegrity.Solid> Walls => walls ??= NavIntegrity.Solids(area ? area.transform : null);
        }

        readonly Dictionary<CityAreaId, Loaded> loaded = new Dictionary<CityAreaId, Loaded>();
        readonly List<CityAreaId> ids = new List<CityAreaId>();
        readonly List<Loaded> scratch = new List<Loaded>();
        Scene home;
        CityAreaId busyId; bool busy;
        float nextTick, calmSince, lastCleanup;
        bool cleanupDue;
        CityAreaId focusId;
        Vector3 lastFocus;
        ThreadPriority savedPriority;

        public CityAreaId FocusArea => focusId;
        public int LoadedCount => loaded.Count;
        public bool Busy => busy;
        public event Action<CityArea> AreaStreamedIn;
        public event Action<CityAreaId> AreaStreamedOut;
        public event Action<CityArea> FocusAreaChanged;
        public int Loads, Unloads;
        public float LastActivateMs, LastWorstFrameMs;
        /// <summary>25 Dec: which phase carried the worst frame of the last load (printed by wp13-stream S4), so a hitch can be attributed instead of guessed.</summary>
        public string PhaseReport = "";
        CityAreaId unloadingId = CityAreaId.None;
        string streamingScene, streamingVisual; readonly List<Behaviour> deferred = new List<Behaviour>(); readonly List<Renderer> parkedRenderers = new List<Renderer>();

        /// <summary>Runs after Awake/OnEnable of the new scene and BEFORE any Start(): park the components with the heaviest Start work, the loader re-enables them one per frame.</summary>
        void OnStreamSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (!string.IsNullOrEmpty(streamingVisual) && scene.name == streamingVisual)
            {
                // companion: every renderer starts off, the loader switches them on a few per frame (the first draw uploads the combined meshes)
                foreach (var root in scene.GetRootGameObjects())
                    foreach (var r in root.GetComponentsInChildren<Renderer>(true)) if (r.enabled) { r.enabled = false; parkedRenderers.Add(r); }
                return;
            }
            if (scene.name != streamingScene) return;
            foreach (var root in scene.GetRootGameObjects())
            {
                foreach (var c in root.GetComponentsInChildren<CityCrowd>(true)) if (c.enabled) { c.enabled = false; deferred.Add(c); }
                foreach (var t in root.GetComponentsInChildren<CityTraffic>(true)) if (t.enabled) { t.enabled = false; deferred.Add(t); }
            }
        }

        void Awake()
        {
            Instance = this; home = gameObject.scene; CityStreamView.Active = true;
            Underlay();
            if (!GetComponent<CityFarTick>()) gameObject.AddComponent<CityFarTick>();
        }
        /// <summary>25 Dec: one dark ground sheet far under the streets, so an area that is still loading shows asphalt instead of the blue clear colour of the camera.</summary>
        void Underlay()
        {
            var shader = Shader.Find("HooliganCity/Lit"); if (!shader) return;
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad); go.name = "Streaming underlay"; Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(transform, false); go.transform.SetPositionAndRotation(new Vector3(0, -1.6f, 0), Quaternion.Euler(90, 0, 0)); go.transform.localScale = new Vector3(3000, 3000, 1);
            var m = new Material(shader) { name = "Streaming underlay" }; m.SetColor("_BaseColor", new Color(.2f, .2f, .22f)); m.SetFloat("_Smoothness", .15f);
            var r = go.GetComponent<MeshRenderer>(); r.sharedMaterial = m; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
        void OnDestroy()
        {
            SceneManager.sceneLoaded -= OnStreamSceneLoaded;   // a load coroutine dies with this object: never leave the callback behind
            if (busy) Application.backgroundLoadingPriority = savedPriority;
            if (Instance == this) { Instance = null; CityStreamView.Active = false; }
        }

        /// <summary>24 Dec: Hooligan Home has no CityCameraRig (it uses the old pan camera), so the streamer takes the ground point under the screen centre of the main camera.</summary>
        static Vector3? HomeCameraFocus()
        {
            var cam = Camera.main; if (!cam) return null;
            var ray = cam.ViewportPointToRay(new Vector3(.5f, .5f, 0f));
            if (Mathf.Abs(ray.direction.y) < .01f) return null;
            float t = -ray.origin.y / ray.direction.y; if (t < 0f) return null;
            var p = ray.origin + ray.direction * t; p.y = 0f; return p;
        }

        void Update()
        {
            var rig = CityCameraRig.Instance;
            var focusNow = rig ? rig.Focus : HomeCameraFocus(); if (rig || focusNow.HasValue) CityStreamView.Focus = rig ? rig.Focus : focusNow.Value;
            if (Time.unscaledTime < nextTick) return;
            nextTick = Time.unscaledTime + tickSeconds;
            var loader = AreaLoader.Instance;
            if (loader && loader.IsLoading) return;   // a teleport load owns the scenes
            if (!rig && !focusNow.HasValue) return;

            Sync();
            if (loaded.Count == 0) return;
            var focus = rig ? rig.Focus : focusNow.Value;
            UpdateFocusArea(focus);

            if (cleanupDue) CalmCleanup(focus);
            if (busy) return;

            // 1) load the nearest wanted area
            CityAreaId want = CityAreaId.None; float best = float.MaxValue;
            foreach (CityAreaId id in StreamedIds())
            {
                if (loaded.ContainsKey(id) || notInBuild.Contains(id)) continue;
                var g = CityWorldLayout.Ground(id);
                if (!Held(id) && !CityWorldLayout.Contains(CityWorldLayout.Grow(g, Mathf.Max(preloadMetres, 150f)), focus)) continue;   // 24 Dec: the neighbour (core + visual) must be complete before it enters the view
                float d = new Vector2(Mathf.Max(0, Mathf.Abs(focus.x - g.center.x) - g.width * .5f), Mathf.Max(0, Mathf.Abs(focus.z - g.center.y) - g.height * .5f)).magnitude;   // 25 Dec: distance to its EDGE; by its centre a small far area came in before the big one next door
                if (d < best) { best = d; want = id; }
            }
            if (want != CityAreaId.None) { StartCoroutine(LoadRoutine(want)); return; }

            // 2) unload one far area (never the one the crew stands in)
            foreach (var kv in loaded)
            {
                var l = kv.Value;
                if (CityWorldLayout.Contains(CityWorldLayout.Grow(l.ground, Mathf.Max(keepMetres, 190f)), focus)) continue;
                if (CrewInside(l) || Held(kv.Key)) continue;
                if (loaded.Count <= 1) break;
                StartCoroutine(UnloadRoutine(l));
                return;
            }
        }

        // 25 Dec: an order across a border may be given while the next area is not (or no longer) loaded. The agent asks the streamer to hold the area
        // loaded for a while, then retries until the seam link exists.
        readonly Dictionary<CityAreaId, float> holds = new Dictionary<CityAreaId, float>();
        /// <summary>Keeps the area loaded (loads it when it is not) for <paramref name="seconds"/>; refreshed by every call.</summary>
        public void Hold(CityAreaId id, float seconds) { if (id != CityAreaId.None) holds[id] = Mathf.Max(holds.TryGetValue(id, out var t) ? t : 0f, Time.unscaledTime + seconds); }
        bool Held(CityAreaId id) => holds.TryGetValue(id, out var t) && t > Time.unscaledTime;
        /// <summary>True when the area is loaded and its seam links are cut (no load or unload in progress).</summary>
        public bool IsReady(CityAreaId id) => loaded.ContainsKey(id) && !busy;

        readonly HashSet<CityAreaId> notInBuild = new HashSet<CityAreaId>();   // 26 Dec: a phone build without A5-A8 retried them five times a second; asked once now

        IEnumerable<CityAreaId> StreamedIds()
        {
            if (ids.Count == 0)
                foreach (var e in CityAreaCatalog.All) if (CityWorldLayout.Streamed(e.Id)) ids.Add(e.Id);
            return ids;
        }

        // ------------------------------------------------------------------ registry (derived from the loaded scenes)

        void Sync()
        {
            bool changed = false;
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                var s = SceneManager.GetSceneAt(i);
                if (!s.isLoaded || !CityAreaCatalog.TryParse(s.name, out var id) || !CityAreaCatalog.IsAreaScene(s.name)) continue;
                if (unloadingId == id) continue;   // being unloaded: do not re-register it as a fresh area
                if (loaded.TryGetValue(id, out var have) && have.scene == s)
                {
                    if (!have.visual.IsValid()) { var v = SceneManager.GetSceneByName(CityAreaCatalog.Get(id).VisualScene); if (v.IsValid() && v.isLoaded) { have.visual = v; CacheRing(have); changed = true; } }
                    continue;
                }
                var area = FindArea(s); if (!area) continue;
                var l = new Loaded { id = id, area = area, scene = s, ground = area.GroundRect, visual = SceneManager.GetSceneByName(CityAreaCatalog.Get(id).VisualScene) };
                CacheRing(l); loaded[id] = l; changed = true;
                if (!home.IsValid()) home = gameObject.scene;
                if (SceneManager.GetActiveScene() != home && home.isLoaded) KeepHomeActive();
                AreaStreamedIn?.Invoke(area);
            }
            scratch.Clear(); foreach (var kv in loaded) if (!kv.Value.scene.isLoaded || !kv.Value.area) scratch.Add(kv.Value);
            foreach (var l in scratch) { loaded.Remove(l.id); DestroyLinks(l); AreaStreamedOut?.Invoke(l.id); changed = true; }
            if (changed) OnSetChanged();
        }

        static CityArea FindArea(Scene s)
        {
            foreach (var root in s.GetRootGameObjects()) { var a = root.GetComponentInChildren<CityArea>(true); if (a) return a; }
            return null;
        }

        static Transform Deep(Transform t, string name)
        {
            if (t.name == name) return t;
            if (t.name.StartsWith("Combined static") || t.name == "Buildings") return null;   // thousands of children, never the ring
            for (int i = 0; i < t.childCount; i++) { var f = Deep(t.GetChild(i), name); if (f) return f; }
            return null;
        }

        static void CacheRing(Loaded l)
        {
            Transform host = Deep(l.area.transform.root, "Backdrop ring (visual only)");   // 25 Dec: it sits under "Dressing", a plain Find never saw it and the fake houses stood on the neighbour's streets
            if (!host && l.visual.IsValid() && l.visual.isLoaded)
                foreach (var root in l.visual.GetRootGameObjects()) { host = Deep(root.transform, "Backdrop ring (visual only)"); if (host) break; }
            if (!host) return;
            string[] names = { "Backdrop ring E", "Backdrop ring W", "Backdrop ring N", "Backdrop ring S" };
            for (int i = 0; i < 4; i++) l.ringSides[i] = host.Find(names[i]);
        }

        /// <summary>RenderSettings (skybox, ambient) follow the active scene; keep one stable scene active so crossing a border never pops the light.</summary>
        void KeepHomeActive()
        {
            SceneManager.SetActiveScene(home);
            var lighting = CityLightingManager.Instance;
            if (lighting) { if (lighting.Current) lighting.Apply(lighting.Current); else lighting.Apply(CityLightingManager.Preferred); }
        }

        void OnSetChanged()
        {
            RebuildBounds();
            HideFacingRings();
            RebuildLinks();
        }

        // ------------------------------------------------------------------ load / unload

        IEnumerator LoadRoutine(CityAreaId id)
        {
            busy = true; busyId = id;
            var entry = CityAreaCatalog.Get(id);
            savedPriority = Application.backgroundLoadingPriority;
            Application.backgroundLoadingPriority = ThreadPriority.Low;   // integrate the scene in ~2 ms slices, not one hitch
            AsyncOperation op = null;
            if (UnityEngine.SceneManagement.SceneUtility.GetBuildIndexByScenePath(entry.ScenePath) >= 0)
                op = SceneManager.LoadSceneAsync(entry.ScenePath, LoadSceneMode.Additive);
#if UNITY_EDITOR
            else if (System.IO.File.Exists(entry.ScenePath))
                op = UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(entry.ScenePath, new LoadSceneParameters(LoadSceneMode.Additive));
#endif
            streamingScene = entry.Scene; deferred.Clear(); SceneManager.sceneLoaded += OnStreamSceneLoaded;
            if (op == null) { notInBuild.Add(id); Debug.LogWarning("[CityAreaStreamer] cannot stream " + entry.ScenePath + " (not in Build Settings?)"); }
            else
            {
                float t0 = Time.realtimeSinceStartup;
                float worst = 0f;
                while (!op.isDone) { yield return null; worst = Mathf.Max(worst, Time.unscaledDeltaTime); }
                LastActivateMs = (Time.realtimeSinceStartup - t0) * 1000f;
                yield return null;   // CityPoints register in OnEnable, NavMeshSurface adds its data
                Loads++;
                var swSync = System.Diagnostics.Stopwatch.StartNew(); Sync(); float syncMs = (float)swSync.Elapsed.TotalMilliseconds;   // 24 Dec: measured so the final round shows whether Sync (link cutting, ring, lighting) is part of a hitch
                // 23 Dec: the heavy Start() work (crowd mesh build, traffic mesh merge) was deferred in OnStreamSceneLoaded; start one component per frame so no frame carries more than one
                // 24 Dec: the companion (the visible buildings) starts loading NOW, in parallel with the component stagger, so a neighbour is never a bare core for long
                streamingVisual = entry.VisualScene; parkedRenderers.Clear();
                var vop = CityAreaCatalog.LoadVisual(entry);
                float worstStagger = 0f;
                while (deferred.Count > 0)
                {
                    var b = deferred[0]; deferred.RemoveAt(0); if (b) b.enabled = true;
                    yield return null; worstStagger = Mathf.Max(worstStagger, Time.unscaledDeltaTime);
                }
                LastWorstFrameMs = Mathf.Max(worst, worstStagger) * 1000f;
                PhaseReport = $"{id}: scene load {worst * 1000f:0} (integrate total {LastActivateMs:0}), Sync {syncMs:0}, component start {worstStagger * 1000f:0}";
                Debug.Log($"[CityAreaStreamer] {id}: integrate {LastActivateMs:0} ms, Sync {syncMs:0.0} ms, worst frame while loading {worst * 1000f:0} ms, worst frame while starting components {worstStagger * 1000f:0} ms");
                // 23 Dec: companion scene (combined meshes, dressing visuals, ring), only after the core is running: loaded with its renderers parked, then
                // switched on a few per frame so the mesh upload is spread over many frames
                if (vop != null)
                {
                    float vworst = 0f;
                    while (!vop.isDone) { yield return null; vworst = Mathf.Max(vworst, Time.unscaledDeltaTime); }
                    yield return null;
                    Sync();
                    HideFacingRings();   // 24 Dec: the seam sides must be off before any renderer of the ring is switched on
                    {   // distance computed ONCE per renderer (the comparison sort called .bounds twice per compare: ~100k calls in one frame for a big area)
                        var fp = CityStreamView.Focus; var keyed = new List<(float d, Renderer r)>(parkedRenderers.Count);
                        foreach (var pr in parkedRenderers) if (pr) keyed.Add(((pr.bounds.center - fp).sqrMagnitude, pr));
                        keyed.Sort((x, y) => y.d.CompareTo(x.d));
                        parkedRenderers.Clear(); foreach (var k in keyed) parkedRenderers.Add(k.r);
                    }   // popped from the end: nearest first
                    int per = Mathf.Max(1, renderersPerFrame), frames = 0; float vstagger = 0f;
                    while (parkedRenderers.Count > 0)
                    {
                        for (int k = 0; k < per && parkedRenderers.Count > 0; k++) { var r = parkedRenderers[parkedRenderers.Count - 1]; parkedRenderers.RemoveAt(parkedRenderers.Count - 1); if (r) r.enabled = true; }
                        yield return null; frames++; vstagger = Mathf.Max(vstagger, Time.unscaledDeltaTime);
                    }
                    OnSetChanged();   // the ring sides now exist: hide the ones facing a neighbour
                    LastWorstFrameMs = Mathf.Max(LastWorstFrameMs, vworst * 1000f, vstagger * 1000f);
                    PhaseReport += $", companion load {vworst * 1000f:0}, renderer enable {vstagger * 1000f:0} ({frames} frames)";
                    Debug.Log($"[CityAreaStreamer] {id} companion: worst frame while loading {vworst * 1000f:0} ms, worst frame while enabling renderers {vstagger * 1000f:0} ms over {frames} frames ({per} per frame)");
                }
                streamingVisual = null;
            }
            SceneManager.sceneLoaded -= OnStreamSceneLoaded; deferred.Clear(); parkedRenderers.Clear(); streamingVisual = null;
            Application.backgroundLoadingPriority = savedPriority;
            busy = false; busyId = CityAreaId.None;
        }

        IEnumerator UnloadRoutine(Loaded l)
        {
            busy = true; busyId = l.id; unloadingId = l.id;
            RescueUnits(l);
            DestroyLinks(l);
            var id = l.id;
            loaded.Remove(id);
            OnSetChanged();   // bounds and rings first, so nothing refers to the dying scene
            if (l.visual.IsValid() && l.visual.isLoaded) { var vop = SceneManager.UnloadSceneAsync(l.visual); while (vop != null && !vop.isDone) yield return null; }
            var op = SceneManager.UnloadSceneAsync(l.scene);
            while (op != null && !op.isDone) yield return null;
            Unloads++; unloadingId = CityAreaId.None;
            AreaStreamedOut?.Invoke(id);
            cleanupDue = true; calmSince = Time.unscaledTime;
            busy = false; busyId = CityAreaId.None;
        }

        /// <summary>Units standing inside another loaded area leave the dying scene; the rest are destroyed with it.</summary>
        void RescueUnits(Loaded l)
        {
            Rescue(FindObjectsByType<AgentController>(FindObjectsSortMode.None), l);
            Rescue(FindObjectsByType<EnemyController>(FindObjectsSortMode.None), l);
            Rescue(FindObjectsByType<PedestrianController>(FindObjectsSortMode.None), l);
        }

        void Rescue<T>(T[] units, Loaded dying) where T : Component
        {
            foreach (var u in units)
            {
                if (!u || u.gameObject.scene != dying.scene) continue;
                var p = u.transform.position; bool inside = false;
                foreach (var kv in loaded) if (kv.Value != dying && CityWorldLayout.Contains(kv.Value.ground, p)) { inside = true; break; }
                if (!inside) continue;
                var go = u.gameObject;
                if (go.transform.parent) go.transform.SetParent(null, true);
                SceneManager.MoveGameObjectToScene(go, home);
            }
        }

        bool CrewInside(Loaded l)
        {
            var g = CityWorldLayout.Grow(l.ground, 8f);
            foreach (var a in FindObjectsByType<AgentController>(FindObjectsSortMode.None))
                if (a && a.isActiveAndEnabled && (CityWorldLayout.Contains(g, a.transform.position) || a.gameObject.scene == l.scene)) return true;
            return false;
        }

        void CalmCleanup(Vector3 focus)
        {
            // Resources.UnloadUnusedAssets can stall a frame: run it only when the camera has been still for a moment
            if ((focus - lastFocus).sqrMagnitude > .05f) { lastFocus = focus; calmSince = Time.unscaledTime; return; }
            if (busy || Time.unscaledTime - calmSince < cleanupCalm || Time.unscaledTime - lastCleanup < 20f) return;
            cleanupDue = false; lastCleanup = Time.unscaledTime;
            Resources.UnloadUnusedAssets();
        }

        // ------------------------------------------------------------------ camera, focus area

        void RebuildBounds()
        {
            var rig = CityCameraRig.Instance; if (!rig || loaded.Count == 0) return;
            bool first = true; Rect cam = default, view = default;
            foreach (var kv in loaded)
            {
                var a = kv.Value.area; if (!a) continue;
                if (first) { cam = a.CameraRect; view = a.ViewRect; first = false; }
                else { cam = Union(cam, a.CameraRect); view = Union(view, a.ViewRect); }
            }
            if (first) return;
            rig.SetBounds(cam); rig.SetViewBounds(view);
        }

        static Rect Union(Rect a, Rect b)
        {
            float x0 = Mathf.Min(a.xMin, b.xMin), y0 = Mathf.Min(a.yMin, b.yMin), x1 = Mathf.Max(a.xMax, b.xMax), y1 = Mathf.Max(a.yMax, b.yMax);
            return new Rect(x0, y0, x1 - x0, y1 - y0);
        }

        void UpdateFocusArea(Vector3 focus)
        {
            CityAreaId inside = CityAreaId.None;
            foreach (var kv in loaded) if (CityWorldLayout.Contains(kv.Value.ground, focus)) { inside = kv.Key; break; }
            if (inside == CityAreaId.None || inside == focusId) return;
            focusId = inside;
            var area = loaded[inside].area;
            CityArea.SetCurrent(area);
            var loader = AreaLoader.Instance; if (loader) loader.StreamSetCurrent(area);
            FocusAreaChanged?.Invoke(area);
        }

        // ------------------------------------------------------------------ borders: rings and NavMesh links

        void HideFacingRings()
        {
            foreach (var kv in loaded) foreach (var t in kv.Value.ringSides) if (t) t.gameObject.SetActive(true);
            // 24 Dec: a seam side never shows a backdrop, even while the neighbour is still unloaded or preloading (no grey boxes between two streamed areas)
            foreach (var a in loaded.Values)
                foreach (var e in CityAreaCatalog.All)
                {
                    if (e.Id == a.id || !CityWorldLayout.Streamed(e.Id) || !CityWorldLayout.Touch(a.ground, CityWorldLayout.Ground(e.Id), out _, out _, out var n0)) continue;
                    int s0 = n0.x > .5f ? 0 : n0.x < -.5f ? 1 : n0.y > .5f ? 2 : 3;
                    if (a.ringSides[s0]) a.ringSides[s0].gameObject.SetActive(false);
                }
            foreach (var a in loaded.Values)
                foreach (var b in loaded.Values)
                {
                    if (a == b || !CityWorldLayout.Touch(a.ground, b.ground, out _, out _, out var n)) continue;
                    int side = n.x > .5f ? 0 : n.x < -.5f ? 1 : n.y > .5f ? 2 : 3;   // E W N S of a, facing b
                    if (a.ringSides[side]) a.ringSides[side].gameObject.SetActive(false);
                }
        }

        void RebuildLinks()
        {
            foreach (var l in loaded.Values) DestroyLinks(l);
            foreach (var a in loaded.Values)
                foreach (var b in loaded.Values)
                {
                    if (a.id >= b.id || !CityWorldLayout.Touch(a.ground, b.ground, out var from, out var to, out var n)) continue;
                    CutLinks(a, b, from, to, n);
                }
        }

        void CutLinks(Loaded a, Loaded b, Vector2 from, Vector2 to, Vector2 nAtoB)
        {
            float len = Vector2.Distance(from, to); int count = Mathf.Max(1, Mathf.FloorToInt(len / linkSpacing));
            var n3 = new Vector3(nAtoB.x, 0, nAtoB.y); borderWalls.Clear();
            foreach (var side in new[] { a.Walls, b.Walls }) foreach (var s in side)
            {   // only the walls that can touch a link of this border
                var m = s.toLocal.inverse; var c = m.MultiplyPoint3x4(s.local.center) - new Vector3(from.x, 0f, from.y);
                float reach = m.MultiplyVector(s.local.extents).magnitude + 3f; if (Mathf.Abs(Vector3.Dot(c, n3)) < reach) borderWalls.Add(s);
            }
            for (int i = 0; i < count; i++)
            {
                var p2 = Vector2.Lerp(from, to, (i + .5f) / count); var p = new Vector3(p2.x, 0, p2.y);
                // pavement/road both count; reach back 2.5 m into each side to find the eroded NavMesh edge
                if (!NavMesh.SamplePosition(p - n3 * 1.2f, out var ha, 2.2f, NavMesh.AllAreas)) continue;
                if (!NavMesh.SamplePosition(p + n3 * 1.2f, out var hb, 2.2f, NavMesh.AllAreas)) continue;
                // 25 Dec: a link is a straight bridge as wide as its spacing. Beside the corner house on the A1/A2 border it ran through the bay window and
                // people brushed through the wall. Only the strips that are clear of walls (plus a shoulder) become links.
                var flat = hb.position - ha.position; flat.y = 0f; var across = flat.sqrMagnitude > .01f ? Vector3.Cross(Vector3.up, flat.normalized) : new Vector3(-n3.z, 0f, n3.x);
                int strips = Mathf.Max(1, Mathf.RoundToInt(linkSpacing * .9f / .5f)); float w = linkSpacing * .9f / strips; int run = -1;
                for (int k = 0; k <= strips; k++)
                {
                    bool open = k < strips && StripClear(ha.position, hb.position, across * ((k + .5f) * w - linkSpacing * .45f));
                    if (open) { if (run < 0) run = k; continue; }
                    if (run >= 0) AddLink(a, b, ha.position, hb.position, across * ((run + k) * .5f * w - linkSpacing * .45f), (k - run) * w);
                    run = -1;
                }
            }
        }

        readonly List<NavIntegrity.Solid> borderWalls = new List<NavIntegrity.Solid>();
        bool StripClear(Vector3 from, Vector3 to, Vector3 off)
        {
            int n = Mathf.Max(2, Mathf.CeilToInt(Vector3.Distance(from, to) / .3f));
            for (int i = 0; i <= n; i++)
            {
                var p = Vector3.Lerp(from, to, i / (float)n) + off;
                if (NavIntegrity.Inside(borderWalls, p, -.3f) != null) return false;
            }
            return true;
        }

        void AddLink(Loaded a, Loaded b, Vector3 from, Vector3 to, Vector3 off, float width)
        {
            var go = new GameObject("Seam link " + a.id + "-" + b.id);
            go.transform.SetParent(transform, false); go.transform.position = (from + to) * .5f + off;
            var link = go.AddComponent<NavMeshLink>();
            link.startPoint = go.transform.InverseTransformPoint(from + off);
            link.endPoint = go.transform.InverseTransformPoint(to + off);
            link.width = width; link.bidirectional = true; link.area = 0; link.agentTypeID = 0; link.autoUpdate = false;
            link.UpdateLink();
            a.links.Add(go); b.links.Add(go);
        }

        void DestroyLinks(Loaded l)
        {
            foreach (var go in l.links) if (go) Destroy(go);
            l.links.Clear();
        }

        /// <summary>Hand the streamer the area AreaLoader just loaded (teleport/first load): other areas are already unloaded by it.</summary>
        public void Adopt() { Sync(); }

    }
}
