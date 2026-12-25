using System;
using System.Collections.Generic;
using UnityEngine;
using System.Linq;
using UnityEngine.Rendering;
using UnityEngine.AI;

namespace HooliganManager.NewCity
{
    /// <summary>
    /// Visual idle crowds for dressed areas (WP7). It reuses the project's baked supporter poses
    /// (Resources/FloreswaCrowd/Poses, built by NewCharacterCrowdBuilder from the role character
    /// models and animations) and the "Hooligan/Supplied Instanced Supporter" kit-tint shader.
    /// - People are drawn with GPU instancing in three phase cohorts per action, so neighbours do
    ///   not move in step.
    /// - Level of detail: only the nearest <see cref="maxMeshPeople"/> people inside the frustum and
    ///   within <see cref="meshDistance"/> are drawn as meshes. Everyone else in frame is a
    ///   camera-facing billboard from a baked impostor atlas (2 triangles per person). People
    ///   outside the frustum are not drawn.
    /// - There is no Animator, NavMeshAgent or collider per person: this is scenery, not gameplay.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CityCrowd : MonoBehaviour
    {
        public enum Kit { Home, Rival, Police, Steward, Mounted }

        [Serializable]
        public class Group
        {
            public string name;
            public Kit kit;
            [Tooltip("Area: opposite corners of the rectangle. Line: start and end of the line.")]
            public Vector3 a, b;
            public bool line;
            public int rows = 1;
            public int count;
            [Tooltip("Area: point people turn towards. Line: facing direction.")]
            public Vector3 face;
            [Tooltip("Pose library variants: 0 Cheering, 1 Clapping, 2 Taunt, 3 Taunt Gesture, 4 Rallying, 5 Fist Pump, 6 Hand Gesture, 7 Cheering 2, 8 Clapping, 9 Walking")]
            public int[] actions = { 0 };
            [Tooltip("Hold one pose instead of animating (police lines).")]
            public bool still;
            public int seed = 1;
            [Tooltip("Line groups only: people walk along the line (both ways, turning at the ends) instead of standing in it.")]
            public bool walk;
            [Tooltip("Walking speed in metres per second.")]
            public float speed = 1.3f;
            [Tooltip("Walkers spread across this width either side of the line (pavement).")]
            public float spread = .8f;
        }

        [Tooltip("Pose library to draw (the dressing assigns a low-poly copy); empty = Resources/FloreswaCrowd/Poses.")]
        public CrowdPoseLibrary poseLibrary;
        public float displayScale = 1.5f;
        /// <summary>Scale drawn this frame: follows the zoom-dependent character display scale in the new city.</summary>
        public float Scale { get; private set; } = 1.5f;
        // 24 Dec: one body height. crowdBase = scale that makes a pose mesh 1.8 m tall; bakedScale = the scale all stored matrices carry right now (they follow the zoom display scale like every body)
        float crowdBase = -1f, bakedScale = 1.5f;
        float TargetScale() => NewCityHooligan.Active && crowdBase > 0f ? crowdBase * NewCityHooligan.DisplayScale : displayScale;
        void RescaleBaked()
        {
            float r = Scale / Mathf.Max(.01f, bakedScale); if (Mathf.Abs(r - 1f) < .004f) return;
            foreach (var bk in buckets)
            {
                var l = bk.list;
                for (int i = 0; i < l.Count; i++) { var m = l[i]; m.m00 *= r; m.m01 *= r; m.m02 *= r; m.m10 *= r; m.m11 *= r; m.m12 *= r; m.m20 *= r; m.m21 *= r; m.m22 *= r; l[i] = m; }
            }
            bakedScale = Scale;
        }
        public Color home = new Color(.80f, .07f, .08f), rival = new Color(.10f, .24f, .78f), police = new Color(.86f, .95f, .10f), steward = new Color(.95f, .45f, .08f);
        [Tooltip("Per-kit pose libraries (WP6 characters, index = Kit); empty entries fall back to poseLibrary.")]
        public CrowdPoseLibrary[] kitLibraries = new CrowdPoseLibrary[0];
        [Tooltip("Per-kit impostor materials baked from kitLibraries; a kit with its own library but no impostor is always drawn as meshes.")]
        public Material[] kitImpostors = new Material[0];
        public List<Group> groups = new List<Group>();

        [Header("Distant people as billboard impostors")]
        [Tooltip("Impostor material (Hooligan/NewCity Crowd Impostor) with the baked atlas; empty = meshes only.")]
        public Material impostorMaterial;
        [Tooltip("Most people drawn as meshes (the High-tier budget allows 120 animated characters on screen).")]
        public int maxMeshPeople = 48;   // WP8 part 5: triangle budget (48 x ~740 = 36k at the closest zoom)
        [Tooltip("People farther from the camera than this are always impostors (metres).")]
        public float meshDistance = 40f;
        [Tooltip("Camera that decides mesh or impostor; empty = Camera.main.")]
        public Camera viewCamera;

        class Bucket
        {
            public Material mat, impostor; public CrowdPoseLibrary.Variant variant; public int kit, action, phase; public bool still;
            public readonly List<Matrix4x4> list = new List<Matrix4x4>(), near = new List<Matrix4x4>(), far = new List<Matrix4x4>();
            public readonly MaterialPropertyBlock block = new MaterialPropertyBlock();
            public readonly HashSet<int> walkerIdx = new HashSet<int>();   // indices in list that are pavement walkers
        }
        struct Candidate { public float distance; public int bucket, person; }
        /// <summary>A pavement walker: moves along its group's line, turning at the ends (matrix rewritten each frame).</summary>
        class Walker { public int bucket, person; public Vector3 a, dir, side; public float length, t, speed, lateral, sign; public bool hidden; }
        bool walkersFitted;
        readonly List<Walker> walkers = new List<Walker>();
        public int Walkers => walkers.Count;

        /// <summary>22 Dec perf tuning (runtime only, never serialised): scales meshDistance (0 = impostors only, for A/B), caps mesh people (-1 = field value).</summary>
        public static float MeshDistanceScale = 1f;
        /// <summary>23 Dec matchday life: share of each kit (index = Kit) that is on the street right now (1 = all). Driven by NewCityMatchdayLife; people are thinned by a fixed per-person hash, so nobody flickers.</summary>
        public static readonly float[] KitDensity = { 1f, 1f, 1f, 1f, 1f };
        /// <summary>23 Dec: device tier cap on the share of people drawn (Low 0.5, Mid 0.75, High 1), set by MobileQualityTier. Applied on top of KitDensity with the same stable per-person hash.</summary>
        public static float TierDensity = 1f;
        /// <summary>Walkers go faster when the crowd is on the move (towards the stadium, away from it).</summary>
        public static float WalkSpeedScale = 1f;
        public static int MeshPeopleCap = -1;
        /// <summary>25 Dec: circles (x, z, radius squared) without background people. A Police call has to be readable at a glance: the people it is about never stand in a sea of scenery fans.</summary>
        static readonly List<Vector3> keepClear = new List<Vector3>();
        public static void KeepClear(Vector3 at, float radius) { if (keepClear.Count < 40) keepClear.Add(new Vector3(at.x, at.z, radius * radius)); }
        public static void ClearNothing() => keepClear.Clear();
        static bool Cleared(Vector3 p)
        {
            for (int i = 0; i < keepClear.Count; i++) { var c = keepClear[i]; float dx = c.x - p.x, dz = c.y - p.z; if (dx * dx + dz * dz < c.z) return true; }
            return false;
        }
        /// <summary>Background people within a radius (to pick a quiet place).</summary>
        public static int CountNear(Vector3 at, float radius)
        {
            int n = 0; foreach (var c in active) if (c) foreach (var b in c.buckets) foreach (var m in b.list) { float dx = m.m03 - at.x, dz = m.m23 - at.z; if (dx * dx + dz * dz < radius * radius) n++; }
            return n;
        }
        /// <summary>People drawn as meshes / as impostors in the last Update (perf report).</summary>
        public int LastMesh { get; private set; }
        public int LastImpostor { get; private set; }
        static readonly int AtlasId = Shader.PropertyToID("_Atlas"), MainTexId = Shader.PropertyToID("_MainTex");

        static readonly Comparison<Candidate> ByDistance = (x, y) => x.distance.CompareTo(y.distance);
        static readonly int CellId = Shader.PropertyToID("_Cell"), ColourId = Shader.PropertyToID("_BaseColor"), GridId = Shader.PropertyToID("_Grid");
        readonly List<Bucket> buckets = new List<Bucket>();
        readonly List<Candidate> candidates = new List<Candidate>();
        readonly Plane[] planes = new Plane[6];
        readonly Matrix4x4[] batch = new Matrix4x4[1023];
        readonly Vector4[] cellBatch = new Vector4[1023];
        readonly List<Matrix4x4>[] farMatrices = Enumerable.Range(0, 5).Select(_ => new List<Matrix4x4>()).ToArray();
        readonly List<Vector4>[] farCells = Enumerable.Range(0, 5).Select(_ => new List<Vector4>()).ToArray();
        MaterialPropertyBlock farBlock;
        const int Kits = 5;
        readonly Material[] mats = new Material[Kits], impostorMats = new Material[Kits];
        readonly CrowdPoseLibrary[] libraries = new CrowdPoseLibrary[Kits];
        Mesh quad;

        public int Population { get; private set; }
        public int VerticesPerPerson { get; private set; }
        public int TrianglesPerPerson { get; private set; }
        bool hasImpostors;   // 22 Dec: cached (the LINQ Any() allocated every frame)
        public bool HasImpostors => hasImpostors;

        /// <summary>People inside the camera frustum (for budget reports).</summary>
        public int VisibleIn(Camera cam) { Split(cam); return candidates.Count; }

        /// <summary>How a camera draws the crowd: people in frame as meshes and as impostors.</summary>
        public (int mesh, int impostor) DrawnIn(Camera cam) { int mesh = Split(cam); return (mesh, candidates.Count - mesh); }

        /// <summary>Collects the people inside the frustum, nearest first, into <see cref="candidates"/>;
        /// returns how many of them are drawn as meshes.</summary>
        int Split(Camera cam)
        {
            candidates.Clear();
            GeometryUtility.CalculateFrustumPlanes(cam, planes);
            var eye = cam.transform.position;
            Scale = TargetScale(); RescaleBaked();   // WP9b option A, 24 Dec: the crowd follows the same display scale as every body
            var size = new Vector3(Scale, Scale * 2f, Scale);
            for (int b = 0; b < buckets.Count; b++)
            {
                var list = buckets[b].list;
                for (int i = 0; i < list.Count; i++)
                {
                    Vector3 p = list[i].GetColumn(3); if (keepClear.Count > 0 && Cleared(p)) continue;
                    if (GeometryUtility.TestPlanesAABB(planes, new Bounds(p + Vector3.up * (Scale * .9f), size)))
                        candidates.Add(new Candidate { distance = (p - eye).sqrMagnitude, bucket = b, person = i });
                }
            }
            if (!HasImpostors) return candidates.Count;
            candidates.Sort(ByDistance);
            float md = meshDistance * MeshDistanceScale, limit = md * md; int mesh = 0, cap = MeshPeopleCap >= 0 ? Mathf.Min(MeshPeopleCap, maxMeshPeople) : maxMeshPeople;
            while (mesh < candidates.Count && mesh < cap && candidates[mesh].distance < limit) mesh++;
            return mesh;
        }

        static readonly List<CityCrowd> active = new List<CityCrowd>();

        void OnEnable()
        {
            if (!active.Contains(this)) active.Add(this);
            revealStart = Time.unscaledTime;   // 23 Dec: people appear progressively over 0.8 s instead of popping in with the area
            var fallback = poseLibrary;   // 19 Dec: never the old Resources FloreswaCrowd poses in the new city; a kit with no WP6b library draws nobody
            var shader = Shader.Find("Hooligan/Supplied Instanced Supporter");
            if (!shader || !SystemInfo.supportsInstancing) { Debug.LogWarning($"[CityCrowd] {name} disabled: shader {(shader ? "ok" : "MISSING")}, instancing {SystemInfo.supportsInstancing}"); enabled = false; return; }
            var colours = new[] { home, rival, police, steward, police };
            bool anyImpostor = false;
            for (int i = 0; i < Kits; i++)
            {
                var own = i < kitLibraries.Length && kitLibraries[i] && kitLibraries[i].variants != null && kitLibraries[i].variants.Length > 0 ? kitLibraries[i] : null;
                libraries[i] = own ? own : fallback;
                mats[i] = new Material(shader) { enableInstancing = true, name = "CityCrowd " + (Kit)i }; mats[i].SetColor(ColourId, colours[i]);
                if (libraries[i] && libraries[i].atlas) { mats[i].SetTexture(MainTexId, libraries[i].atlas); mats[i].SetFloat(AtlasId, 1f); }   // 22 Dec: kit atlas on uv0
                // an impostor atlas must come from the same library the meshes use
                var imp = own ? (i < kitImpostors.Length ? kitImpostors[i] : null) : impostorMaterial;
                if (imp) { impostorMats[i] = new Material(imp) { enableInstancing = true, name = "CityCrowd impostor " + (Kit)i }; impostorMats[i].SetColor(ColourId, colours[i]); anyImpostor = true; }
            }
            hasImpostors = anyImpostor;
            if (anyImpostor)
            {
                quad = new Mesh { name = "CityCrowd impostor quad" };
                quad.SetVertices(new[] { new Vector3(-.5f, -.5f), new Vector3(.5f, -.5f), new Vector3(.5f, .5f), new Vector3(-.5f, .5f) });
                quad.SetUVs(0, new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) });
                quad.SetTriangles(new[] { 0, 2, 1, 0, 3, 2 }, 0);
                quad.bounds = new Bounds(Vector3.zero, Vector3.one * 4f);
            }
            var first = libraries.FirstOrDefault(l => l && l.variants != null && l.variants.Length > 0 && l.variants[0] != null && l.variants[0].poses != null && l.variants[0].poses.Length > 0 && l.variants[0].poses[0]);
            if (!first) { Debug.LogWarning($"[CityCrowd] {name} disabled: no pose library with poses (kitLibraries {kitLibraries?.Length ?? 0}, poseLibrary {(poseLibrary ? poseLibrary.name : "none")})"); enabled = false; return; }
            { float ph = first.variants[0].poses[0].bounds.size.y; crowdBase = ph > .3f ? HooliganManager.NewCity.CharacterSizing.TargetHeight / ph : -1f; Scale = bakedScale = TargetScale(); }   // 24 Dec: a crowd person is the same 1.8 m as a body
            VerticesPerPerson = first.variants[0].poses[0].vertexCount;
            TrianglesPerPerson = (int)(first.variants[0].poses[0].GetIndexCount(0) / 3);
            Population = 0;
            bakeRoutine = StartCoroutine(Bake());   // 23 Dec: time-sliced (4 ms per frame), nearest groups first, so an area enabling never costs one big frame
        }

        Coroutine bakeRoutine;
        const double BakeBudgetMs = 4.0;

        /// <summary>Groups ordered by distance of their centre to the camera focus (the streamer focus, else the main camera).</summary>
        List<Group> GroupsNearestFirst()
        {
            Vector3 f = CityStreamView.Active ? CityStreamView.Focus : (Camera.main ? Camera.main.transform.position : Vector3.zero);
            var list = new List<Group>(groups);
            list.Sort((p, q) => ((p.a + p.b) * .5f - f).sqrMagnitude.CompareTo(((q.a + q.b) * .5f - f).sqrMagnitude));
            return list;
        }

        System.Collections.IEnumerator Bake()
        {
            var map = new Dictionary<(int, int, int), Bucket>();
            for (float until = Time.unscaledTime + 3f; NewCityHooligan.Active && !CityPointRegistry.Get(NewCityHooligan.PlayerEntry) && Time.unscaledTime < until;) yield return null;   // the entry point loads with its area
            var sw = System.Diagnostics.Stopwatch.StartNew();
            foreach (var g in GroupsNearestFirst())
            {
                // 25 Dec: on our own away trip the travelling fans at the station are OURS (green); in Home and Police they stay the visitors (blue)
                bool ours = NewCityHooligan.Active && NewCityHooligan.Area == CityAreaId.A4_RailwayStationYard && !CityGameplay.HomeMode && g.kit == Kit.Rival && g.name != null && g.name.StartsWith("Away:");
                int kit = ours ? (int)Kit.Home : (int)g.kit;
                var clear = NewCityHooligan.Active && !g.walk ? CityPointRegistry.Get(NewCityHooligan.PlayerEntry) : null;   // the crew steps out here: nobody of the crowd stands inside them
                var library = libraries[kit];
                if (!library || library.variants == null || library.variants.Length == 0) continue;
                var random = new System.Random(g.seed);
                if (g.walk && g.line)
                {
                    var dir = g.b - g.a; dir.y = 0; float length = dir.magnitude; if (length < 2f) continue; dir /= length;
                    var side = Vector3.Cross(Vector3.up, dir);
                    for (int i = 0; i < g.count; i++)
                    {
                        int action = g.actions[random.Next(g.actions.Length)] % library.variants.Length;
                        int phase = random.Next(3);
                        var key = ((int)g.kit, action, phase);
                        if (!map.TryGetValue(key, out var wb))
                        {
                            wb = new Bucket { kit = (int)g.kit, mat = mats[(int)g.kit], impostor = impostorMats[(int)g.kit], variant = library.variants[action], action = action, phase = phase };
                            map.Add(key, wb); buckets.Add(wb);
                        }
                        wb.walkerIdx.Add(wb.list.Count);
                        var w = new Walker { bucket = buckets.IndexOf(wb), person = wb.list.Count, a = g.a, dir = dir, side = side, length = length,
                            t = (float)random.NextDouble() * length, speed = g.speed * (.85f + (float)random.NextDouble() * .3f), sign = random.Next(2) == 0 ? 1f : -1f };
                        w.lateral = (w.sign > 0 ? 1f : -1f) * (.25f + (float)random.NextDouble() * g.spread);   // keep left: opposite flows pass
                        walkers.Add(w);
                        wb.list.Add(WalkerMatrix(w));
                        Population++;
                        if (sw.Elapsed.TotalMilliseconds > BakeBudgetMs) { yield return null; sw.Restart(); }
                    }
                    continue;
                }
                foreach (var (pos, rot) in Spots(g, random))
                {
                    if (clear && (pos.x - clear.transform.position.x) * (pos.x - clear.transform.position.x) + (pos.z - clear.transform.position.z) * (pos.z - clear.transform.position.z) < 64f) continue;
                    int action = g.actions[random.Next(g.actions.Length)] % library.variants.Length;
                    int phase = g.still ? 0 : random.Next(3);
                    var key = (kit, action, g.still ? -1 : phase);
                    if (!map.TryGetValue(key, out var bucket))
                    {
                        bucket = new Bucket { kit = kit, mat = mats[kit], impostor = impostorMats[kit], variant = library.variants[action], action = action, phase = phase, still = g.still };
                        map.Add(key, bucket); buckets.Add(bucket);
                    }
                    bucket.list.Add(Matrix4x4.TRS(pos, rot, Vector3.one * bakedScale));
                    Population++;
                    if (sw.Elapsed.TotalMilliseconds > BakeBudgetMs) { yield return null; sw.Restart(); }
                }
            }
        }

        // ── Crowd actions with a purpose (22 Dec) ───────────────────────────────────────────────────────────────────────
        // Directors call CityCrowd.Play(kit, action, seconds[, centre, radius]) when something happens (rival group arrives in
        // range, goal/win, kick-off, police charge). It swaps the pose variant of the people of that kit (everyone, or only those
        // within radius metres of centre) for the given time, then they fall back to their authored action. No allocations per
        // frame, no Animator: the override only picks another baked variant (by clip name) for the same instanced draw.
        public enum CrowdAction { Cheer, Clap, Taunt, TauntGesture, Walk, Run }

        sealed class Override
        {
            public Kit kit; public CrowdAction action; public float start, until, radius; public Vector3 centre; public int[] variants;
            public readonly Dictionary<int, float> reach = new Dictionary<int, float>();   // per person: how far the flee may go on the NavMesh
            public bool Local => radius > 0f;
        }
        readonly List<Override> overrides = new List<Override>();
        readonly Override[] activeOverride = new Override[Kits];
        readonly Dictionary<(int kit, int variant, int phase), OverrideBucket> overrideBuckets = new Dictionary<(int, int, int), OverrideBucket>();
        sealed class OverrideBucket { public Mesh[] poses; public float duration; public int kit, variant, phase; public readonly List<Matrix4x4> near = new List<Matrix4x4>(), far = new List<Matrix4x4>(); }
        const float FleeDistance = 5f;

        static string ClipOf(CrowdAction a) =>
            a == CrowdAction.Cheer ? "MX_Cheer" : a == CrowdAction.Clap ? "MX_Clap" : a == CrowdAction.Taunt ? "MX_Taunt" :
            a == CrowdAction.TauntGesture ? "MX_Taunt_Gesture" : a == CrowdAction.Walk ? "MX_Walk" : "MX_Run";

        /// <summary>Variant indices of a library whose clip is the action (variant names are "look / clip").</summary>
        public static int[] VariantsFor(CrowdPoseLibrary library, CrowdAction action)
        {
            var list = new List<int>();
            if (library && library.variants != null)
            {
                string tail = "/ " + ClipOf(action);
                for (int i = 0; i < library.variants.Length; i++)
                    if (library.variants[i] != null && library.variants[i].name != null && library.variants[i].name.EndsWith(tail, StringComparison.Ordinal)) list.Add(i);
            }
            return list.ToArray();
        }

        /// <summary>Event API for the directors: every active crowd plays <paramref name="action"/> for <paramref name="seconds"/> on
        /// the people of <paramref name="kit"/>; with a <paramref name="radius"/> above zero only the people within it of
        /// <paramref name="centre"/> (ground distance). Run makes them run away from the centre (and back). Same kit/action/place again
        /// just extends the time. Returns how many crowds had that action baked (0 = rebake the pose libraries with crowd-rebake).</summary>
        public static int Play(Kit kit, CrowdAction action, float seconds, Vector3? centre = null, float radius = 0f)
        {
            int n = 0;
            for (int i = 0; i < active.Count; i++) if (active[i] && active[i].Begin(kit, action, seconds, centre, radius)) n++;
            return n;
        }

        /// <summary>Stops every override of the kit right away (scene change, full-time card closed ...).</summary>
        public static void Stop(Kit kit) { for (int i = 0; i < active.Count; i++) if (active[i]) active[i].overrides.RemoveAll(o => o.kit == kit); }

        /// <summary>True while any crowd plays an override for this kit (QA fixtures).</summary>
        public static bool IsPlaying(Kit kit, CrowdAction action)
        {
            for (int i = 0; i < active.Count; i++)
                if (active[i] && active[i].overrides.Exists(o => o.kit == kit && o.action == action && o.until > Time.time)) return true;
            return false;
        }

        bool Begin(Kit kit, CrowdAction action, float seconds, Vector3? centre, float radius)
        {
            var library = libraries[(int)kit];
            if (!library) return false;
            var variants = VariantsFor(library, action);
            if (variants.Length == 0 && action == CrowdAction.Run) variants = VariantsFor(library, CrowdAction.Walk);   // library not rebaked with MX_Run yet
            if (variants.Length == 0) return false;
            var at = centre ?? Vector3.zero; at.y = 0;
            if (radius > 0f && !AnyPersonWithin(kit, at, radius + 4f)) return false;       // nobody of that kit near: this crowd stays out of it
            foreach (var o in overrides)
                if (o.kit == kit && o.action == action && o.Local == radius > 0f && (!o.Local || (o.centre - at).sqrMagnitude < 9f)) { o.until = Mathf.Max(o.until, Time.time + seconds); return true; }
            overrides.Add(new Override { kit = kit, action = action, start = Time.time, until = Time.time + Mathf.Max(.5f, seconds), radius = radius, centre = at, variants = variants });
            return true;
        }

        bool AnyPersonWithin(Kit kit, Vector3 at, float radius)
        {
            float r2 = radius * radius;
            foreach (var b in buckets)
            {
                if (b.kit != (int)kit) continue;
                for (int i = 0; i < b.list.Count; i++)
                {
                    Vector3 p = b.list[i].GetColumn(3); float dx = p.x - at.x, dz = p.z - at.z;
                    if (dx * dx + dz * dz <= r2) return true;
                }
            }
            return false;
        }

        /// <summary>The override that applies to this person, or null (latest started wins; walkers only react to Run).</summary>
        Override OverrideFor(Bucket b, int person, Vector3 p)
        {
            var o = activeOverride[b.kit];
            if (o == null) return null;
            if (o.action != CrowdAction.Run && b.walkerIdx.Contains(person)) return null;
            if (o.Local) { float dx = p.x - o.centre.x, dz = p.z - o.centre.z; if (dx * dx + dz * dz > o.radius * o.radius) return null; }
            return o;
        }

        void UpdateOverrides()
        {
            for (int k = 0; k < Kits; k++) activeOverride[k] = null;
            for (int i = overrides.Count - 1; i >= 0; i--)
            {
                var o = overrides[i];
                if (o.until <= Time.time) { overrides.RemoveAt(i); continue; }
                activeOverride[(int)o.kit] = activeOverride[(int)o.kit] ?? o;     // newest first (list is walked backwards)
            }
            foreach (var kv in overrideBuckets) { kv.Value.near.Clear(); kv.Value.far.Clear(); }
        }

        /// <summary>0..1 share of FleeDistance this person may run: the flee ray is checked once against the NavMesh (walls and
        /// buildings are holes in it), so fleeing never goes through a building. Off the NavMesh (or no NavMesh) = stays put.</summary>
        float FleeReach(Override o, Bucket b, int person, Vector3 p, Vector3 away)
        {
            int key = System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(b) * 31 + person;
            if (o.reach.TryGetValue(key, out var r)) return r;
            r = 0f;
            if (NavMesh.SamplePosition(p, out var start, 1.5f, NavMesh.AllAreas))
            {
                var end = start.position + away * FleeDistance;
                r = NavMesh.Raycast(start.position, end, out var hit, NavMesh.AllAreas) ? Mathf.Clamp01((hit.distance - .4f) / FleeDistance) : 1f;
            }
            o.reach[key] = r;
            return r;
        }

        /// <summary>Sends one person to the override pool; returns false when it should be drawn normally.</summary>
        bool TryOverride(Bucket b, int person, bool far)
        {
            Vector3 p = b.list[person].GetColumn(3);
            var o = OverrideFor(b, person, p); if (o == null) return false;
            int variant = o.variants[(person + b.phase + (int)b.action) % o.variants.Length];
            var key = (b.kit, variant, b.phase);
            if (!overrideBuckets.TryGetValue(key, out var ob))
            {
                var v = libraries[b.kit].variants[variant];
                ob = new OverrideBucket { poses = v.poses, duration = v.duration, kit = b.kit, variant = variant, phase = b.phase };
                overrideBuckets.Add(key, ob);
            }
            var m = b.list[person];
            if (o.action == CrowdAction.Run)
            {
                float t = Mathf.Clamp01((Time.time - o.start) / Mathf.Max(.5f, o.until - o.start));
                var away = p - o.centre; away.y = 0; if (away.sqrMagnitude < .01f) away = new Vector3(Mathf.Sin(person * 2.4f), 0, Mathf.Cos(person * 2.4f));
                away.Normalize();
                float out01 = Mathf.Sin(t * Mathf.PI) * FleeReach(o, b, person, p, away);   // run away and come back: no pop; never through a wall
                bool coming = t > .5f;
                m = Matrix4x4.TRS(p + away * (FleeDistance * out01), Quaternion.LookRotation(coming ? -away : away, Vector3.up), Vector3.one * Scale);
            }
            (far ? ob.far : ob.near).Add(m);
            return true;
        }

        Matrix4x4 WalkerMatrix(Walker w)
        {
            var p = w.a + w.dir * w.t + w.side * w.lateral;
            return Matrix4x4.TRS(p, Quaternion.LookRotation(w.dir * w.sign, Vector3.up), Vector3.one * Scale);
        }

        /// <summary>22 Dec (developer: "characters walk through houses"): walker lines were straight a-b tracks with a side offset,
        /// and 12% of their points lay inside buildings (nav-walls check). Once the area NavMesh is loaded, each walker keeps only
        /// the longest stretch of its track that is on the NavMesh on both of its keep-left sides (the NavMesh has no building
        /// interiors and keeps the agent radius off walls). A walker with under 2 m left is hidden.</summary>
        void FitWalkersToNavMesh()
        {
            if (!UnityEngine.AI.NavMesh.SamplePosition(walkers[0].a, out _, 60f, UnityEngine.AI.NavMesh.AllAreas)) return;   // area NavMesh not registered yet
            walkersFitted = true;
            int hidden = 0;
            foreach (var w in walkers)
            {
                if (!FitTrack(w.a, w.dir, w.side, ref w.lateral, w.length, out float bestStart, out float bestEnd)) { w.hidden = true; hidden++; buckets[w.bucket].list[w.person] = Matrix4x4.TRS(w.a + Vector3.down * 500f, Quaternion.identity, Vector3.zero); continue; }
                w.a += w.dir * bestStart; w.length = bestEnd - bestStart; w.t = Mathf.Clamp(w.t - bestStart, 0, w.length);
            }
            WalkersHidden = hidden;
        }
        /// <summary>Longest stretch [start, end] of the track a + dir*t (t in 0..length) that is on the NavMesh at both side offsets
        /// +-lateral. False when it is under 2 m. Shared with the editor check NewCityNavWallCheck.</summary>
        public static bool FitTrack(Vector3 a, Vector3 dir, Vector3 side, ref float lateral, float length, out float bestStart, out float bestEnd)
        {
            // narrow the keep-left offset when the pavement is tight: take the scale that keeps the longest stretch
            float bestLat = lateral, keepS = 0, keepE = -1;
            foreach (float k in new[] { 1f, .6f, .3f, 0f })
            {
                if (Run(a, dir, side, lateral * k, length, out float s, out float e) && e - s > keepE - keepS + .5f) { keepS = s; keepE = e; bestLat = lateral * k; }
            }
            bestStart = keepS; bestEnd = keepE; lateral = bestLat;
            return keepE - keepS >= 2f;
        }
        static bool Run(Vector3 a, Vector3 dir, Vector3 side, float lateral, float length, out float bestStart, out float bestEnd)
        {
            const float step = .75f;
            bestStart = 0; bestEnd = -1; float runStart = -1;
            for (float t = 0; ; t += step)
            {
                bool last = t >= length; if (last) t = length;
                bool ok = OnNav(a + dir * t + side * lateral) && OnNav(a + dir * t - side * lateral);
                if (ok && runStart < 0) runStart = t;
                if (ok && t - runStart > bestEnd - bestStart) { bestStart = runStart; bestEnd = t; }
                if (!ok) runStart = -1;
                if (last) break;
            }
            return bestEnd - bestStart >= 2f;
        }
        static bool OnNav(Vector3 p) => UnityEngine.AI.NavMesh.SamplePosition(p, out var hit, .5f, UnityEngine.AI.NavMesh.AllAreas) && Mathf.Abs(hit.position.y - p.y) < 1f;
        public int WalkersHidden { get; private set; }

        void MoveWalkers()
        {
            float dt = Time.deltaTime;
            foreach (var w in walkers)
            {
                if (w.hidden) continue;
                w.t += w.sign * w.speed * WalkSpeedScale * dt;
                if (w.t > w.length) { w.t = w.length; w.sign = -1f; w.lateral = -w.lateral; }
                else if (w.t < 0f) { w.t = 0f; w.sign = 1f; w.lateral = -w.lateral; }
                buckets[w.bucket].list[w.person] = WalkerMatrix(w);
            }
        }

        void OnDisable()
        {
            if (bakeRoutine != null) { StopCoroutine(bakeRoutine); bakeRoutine = null; }
            active.Remove(this); overrides.Clear();
            walkers.Clear();
            buckets.Clear();
            for (int i = 0; i < Kits; i++)
            {
                if (mats[i]) { Destroy(mats[i]); mats[i] = null; }
                if (impostorMats[i]) { Destroy(impostorMats[i]); impostorMats[i] = null; }
            }
            if (quad) { Destroy(quad); quad = null; }
        }

        IEnumerable<(Vector3, Quaternion)> Spots(Group g, System.Random random)
        {
            float Jitter(float s) => ((float)random.NextDouble() - .5f) * s;
            if (g.line)
            {
                var dir = g.b - g.a; float length = dir.magnitude; dir /= Mathf.Max(.01f, length);
                var back = -g.face.normalized;
                int perRow = Mathf.CeilToInt(g.count / (float)Mathf.Max(1, g.rows));
                var rot = Quaternion.LookRotation(g.face.normalized, Vector3.up);
                for (int i = 0; i < g.count; i++)
                {
                    int row = i / perRow, k = i % perRow;
                    float t = perRow > 1 ? k / (float)(perRow - 1) : .5f;
                    var p = g.a + dir * (t * length + (row % 2) * .45f) + back * (row * 1.1f);
                    yield return (p + new Vector3(Jitter(.15f), 0, Jitter(.15f)), rot * Quaternion.Euler(0, Jitter(8f), 0));
                }
                yield break;
            }
            float x0 = Mathf.Min(g.a.x, g.b.x), x1 = Mathf.Max(g.a.x, g.b.x), z0 = Mathf.Min(g.a.z, g.b.z), z1 = Mathf.Max(g.a.z, g.b.z);
            float spacing = Mathf.Max(.75f, Mathf.Sqrt((x1 - x0) * (z1 - z0) / Mathf.Max(1, g.count)));
            int cols = Mathf.Max(1, Mathf.FloorToInt((x1 - x0) / spacing)), rowsN = Mathf.Max(1, Mathf.FloorToInt((z1 - z0) / spacing));
            var cells = new List<int>(); for (int i = 0; i < cols * rowsN; i++) cells.Add(i);
            for (int i = cells.Count - 1; i > 0; i--) { int j = random.Next(i + 1); (cells[i], cells[j]) = (cells[j], cells[i]); }
            for (int n = 0; n < Mathf.Min(g.count, cells.Count); n++)
            {
                int c = cells[n] % cols, r = cells[n] / cols;
                var p = new Vector3(x0 + (c + .5f) * (x1 - x0) / cols + Jitter(spacing * .6f), g.a.y, z0 + (r + .5f) * (z1 - z0) / rowsN + Jitter(spacing * .6f));
                var to = g.face - p; to.y = 0;
                var rot = to.sqrMagnitude > .01f ? Quaternion.LookRotation(to.normalized) : Quaternion.Euler(0, (float)random.NextDouble() * 360f, 0);
                yield return (p, rot * Quaternion.Euler(0, Jitter(50f), 0));
            }
        }

        /// <summary>23 Dec: editor captures move the camera and call Camera.Render() outside the player loop, so the draws queued by the last Update never reach that render; this re-splits for the camera where it is now and queues the draws again.</summary>
        int drawnInstances;
        string FirstBucketInfo()
        {
            foreach (var b in buckets)
            {
                if (b.list.Count == 0) continue;
                var m = b.variant != null && b.variant.poses != null && b.variant.poses.Length > 0 ? b.variant.poses[0] : null;
                Vector3 p0 = b.list[0].GetColumn(3);
                return $"first bucket kit {b.kit}: {b.list.Count} instances, first at {p0.ToString("0")} (area offset {(ownArea ? ownArea.transform.position.ToString("0") : "?")}), mesh {(m ? m.name + " " + m.vertexCount + "v" : "NULL")}, material {(b.mat ? b.mat.name : "NULL")}, shader {(b.mat && b.mat.shader ? b.mat.shader.name + " supported " + b.mat.shader.isSupported + " instancing " + b.mat.enableInstancing : "NULL")}, scale {Scale:0.00}";
            }
            return "no buckets";
        }
        public string DrawNow()
        {
            if (!isActiveAndEnabled) return $"{name}: not running";
            drawnInstances = 0; bool streamSkip = false;
            if (CityStreamView.Active) { if (!ownArea) ownArea = GetComponentInParent<CityArea>(); streamSkip = !CityStreamView.InView(ownArea, 100f); }
            Update();
            var cam = viewCamera ? viewCamera : Camera.main;
            return $"{name} [{(ownArea ? ownArea.Id.ToString() : "no area")}]: pop {Population}, streamSkip {streamSkip}, cam {(cam ? cam.name + " " + cam.transform.position.ToString("0") : "none")}, in frustum {candidates.Count}, mesh {LastMesh}, impostor {LastImpostor}, instances queued {drawnInstances}, impostor mats {impostorMats.Count(m => m)}, layer {gameObject.layer}, {FirstBucketInfo()}";
        }

        CityArea ownArea; float revealStart;
        /// <summary>0..1 over the first 0.8 s after the crowd is enabled (area handover): scales the share of people drawn.</summary>
        float Reveal => Mathf.Clamp01((Time.unscaledTime - revealStart) / .8f);
        void Update()
        {
            if (CityStreamView.Active) { if (!ownArea) ownArea = GetComponentInParent<CityArea>(); if (!CityStreamView.InView(ownArea, 100f)) return; }   // 23 Dec: an area the camera cannot see neither moves nor draws its crowd
if (farBlock == null) farBlock = new MaterialPropertyBlock();
            var cam = viewCamera ? viewCamera : Camera.main;
            if (walkers.Count > 0) { if (!walkersFitted) FitWalkersToNavMesh(); MoveWalkers(); }
            foreach (var b in buckets) { b.near.Clear(); b.far.Clear(); }
            UpdateOverrides();
            int meshCount = 0, farCount = 0;
            if (cam)
            {
                int mesh = Split(cam);
                for (int i = 0; i < candidates.Count; i++)
                {
                    var c = candidates[i]; var b = buckets[c.bucket];
                    bool far = !(i < mesh || !b.impostor);
                    if (far) farCount++; else meshCount++;
                    float dens = KitDensity[b.kit] * TierDensity * Reveal; if (dens < .999f && ((c.person * 2654435761u + (uint)c.bucket * 40503u) >> 8 & 255u) > dens * 255f) continue;   // thinned for the matchday phase
                    if (overrides.Count > 0 && TryOverride(b, c.person, far)) continue;   // crowd action in play for this person
                    (far ? b.far : b.near).Add(b.list[c.person]);   // kits without an impostor (mounted) stay meshes
                }
            }
            else foreach (var b in buckets) b.near.AddRange(b.list);
            LastMesh = meshCount; LastImpostor = farCount;

            for (int k = 0; k < Kits; k++) { farMatrices[k].Clear(); farCells[k].Clear(); }
            foreach (var b in buckets)
            {
                var poses = b.variant.poses;
                int pose = b.still ? 0 : (Mathf.FloorToInt(Time.time * poses.Length / Mathf.Max(.2f, b.variant.duration)) + b.phase * 5) % poses.Length;
                Draw(poses[pose], b.mat, b.near, null);
                if (b.far.Count == 0 || !b.impostor) continue;
                int frames = Mathf.Max(1, Mathf.RoundToInt(b.impostor.GetVector(GridId).w));
                var cell = new Vector4(b.action, pose * frames / poses.Length, 0, 0);
                farMatrices[b.kit].AddRange(b.far);
                for (int i = 0; i < b.far.Count; i++) farCells[b.kit].Add(cell);
            }
            // crowd actions in play (CityCrowd.Play): same instanced draws, other baked variant
            foreach (var kv in overrideBuckets)
            {
                var ob = kv.Value; if (ob.near.Count == 0 && ob.far.Count == 0) continue;
                int pose = (Mathf.FloorToInt(Time.time * ob.poses.Length / Mathf.Max(.2f, ob.duration)) + ob.phase * 5) % ob.poses.Length;
                Draw(ob.poses[pose], mats[ob.kit], ob.near, null);
                if (ob.far.Count == 0 || !impostorMats[ob.kit]) continue;
                int frames = Mathf.Max(1, Mathf.RoundToInt(impostorMats[ob.kit].GetVector(GridId).w));
                var cell = new Vector4(ob.variant, pose * frames / ob.poses.Length, 0, 0);
                farMatrices[ob.kit].AddRange(ob.far);
                for (int i = 0; i < ob.far.Count; i++) farCells[ob.kit].Add(cell);
            }
            // impostors: one instanced draw per kit (per-instance _Cell), not one per variant/phase bucket
            for (int k = 0; k < Kits; k++)
            {
                var list = farMatrices[k]; if (list.Count == 0 || !impostorMats[k]) continue;
                for (int start = 0; start < list.Count; start += batch.Length)
                {
                    int n = Mathf.Min(batch.Length, list.Count - start);
                    list.CopyTo(start, batch, 0, n); farCells[k].CopyTo(start, cellBatch, 0, n);
                    farBlock.SetVectorArray(CellId, cellBatch);
                    drawnInstances += n;
                    Graphics.DrawMeshInstanced(quad, 0, impostorMats[k], batch, n, farBlock, ShadowCastingMode.Off, false, gameObject.layer, null, LightProbeUsage.Off);
                }
            }
        }

        void Draw(Mesh mesh, Material mat, List<Matrix4x4> list, MaterialPropertyBlock block)
        {
            for (int start = 0; start < list.Count; start += batch.Length)
            {
                int n = Mathf.Min(batch.Length, list.Count - start);
                list.CopyTo(start, batch, 0, n);
                drawnInstances += n;
                Graphics.DrawMeshInstanced(mesh, 0, mat, batch, n, block, ShadowCastingMode.Off, false, gameObject.layer, null, LightProbeUsage.Off);
            }
        }
    }
}
