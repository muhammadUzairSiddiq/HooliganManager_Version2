using System.Collections.Generic;
using UnityEngine;
using HooliganManager.NewCity.Police;

namespace HooliganManager.NewCity
{
    /// <summary>
    /// 23 Dec (developer: "the view is blocked by a big building in the foreground", both modes): a top-down game never hides a unit behind a roof or wall.
    /// 25 Dec: while a crew member, a rival near him, an officer team or a van stands behind a building, that building gets a round see-through window over him
    /// (HC_SeeThrough.hlsl). The city is drawn in merged 64 m cells that hold the ground as well, so a whole renderer can not be faded; the window cuts only what
    /// lies between the camera and the person. Whether he is covered comes from the building boxes (<see cref="NavIntegrity"/>), not from render bounds.
    /// </summary>
    public sealed class NewCityOccluderFade : MonoBehaviour
    {
        static NewCityOccluderFade instance;
        /// <summary>Editor playtests read these: people with an open window, and renderers that carry it right now.</summary>
        public static int HiddenCount => instance ? instance.open.Count : 0;
        public static int CutCount => instance ? instance.solid.Count : 0;

        const int Max = 12, TreeMax = 16; const float Radius = 4.2f, Join = 2.2f, TreeRadius = 3f, TreeJoin = 1.2f;
        static readonly int SeeId = Shader.PropertyToID("_HC_See"), CountId = Shader.PropertyToID("_HC_SeeCount"),
            TreeId = Shader.PropertyToID("_HC_SeeTree"), TreeCountId = Shader.PropertyToID("_HC_SeeTreeCount");

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (instance) return;
            var go = new GameObject("NewCityOccluderFade") { hideFlags = HideFlags.DontSave };
            DontDestroyOnLoad(go); instance = go.AddComponent<NewCityOccluderFade>();
        }

        sealed class Window { public Transform who; public Vector3 at; public float r; public bool covered; }
        readonly List<Renderer> candidates = new List<Renderer>();
        readonly List<Bounds> bounds = new List<Bounds>();
        readonly List<NavIntegrity.Solid> solids = new List<NavIntegrity.Solid>();
        readonly List<Vector3> solidAt = new List<Vector3>();
        /// <summary>25 Dec: the nav boxes end at the walls; the drawn roof hangs over them and its ridge and chimneys stand higher. The sight test uses a box as big as the picture.</summary>
        readonly List<Bounds> grown = new List<Bounds>();
        static Bounds Roofed(NavIntegrity.Solid s)
        {
            float X(int c) => ((Vector3)s.toLocal.GetColumn(c)).magnitude;   // local units per metre
            var b = s.local; b.size += new Vector3(1.4f * X(0), 0, 1.4f * X(2)); b.max += new Vector3(0, 1.8f * X(1), 0); return b;
        }
        readonly List<Transform> targets = new List<Transform>();
        readonly List<Window> open = new List<Window>();
        /// <summary>Trees have no box to test, so everyone who matters keeps his leaves clear all the time: the shader only touches leaves between the camera and him.</summary>
        readonly List<Window> trees = new List<Window>();
        readonly Vector4[] tree = new Vector4[TreeMax];
        readonly Dictionary<Renderer, Material[]> solid = new Dictionary<Renderer, Material[]>();
        readonly List<Renderer> restore = new List<Renderer>();
        static readonly Dictionary<Material, Material> cuts = new Dictionary<Material, Material>();
        readonly Vector4[] see = new Vector4[Max];
        float nextScan, nextTick;

        static Material Cut(Material m)
        {
            if (!m || m.shader.name != "HooliganCity/Lit") return m;
            if (cuts.TryGetValue(m, out var c) && c) return c;
            c = new Material(m) { name = m.name + " window" }; c.EnableKeyword("_SEETHROUGH");
            return cuts[m] = c;
        }
        void Swap(Renderer r)
        {
            if (solid.ContainsKey(r)) return;
            var old = r.sharedMaterials; solid[r] = old; var g = new Material[old.Length]; for (int i = 0; i < g.Length; i++) g[i] = Cut(old[i]);
            r.sharedMaterials = g;
        }

        void LateUpdate()
        {
            bool on = NewCityHooligan.Active || PoliceMode.Active; var cam = on ? Camera.main : null;
            if (!cam) { if (solid.Count > 0 || open.Count > 0 || trees.Count > 0) RestoreAll(); return; }
            var eye = cam.transform.position;
            if (Time.unscaledTime >= nextTick)
            {
                nextTick = Time.unscaledTime + .12f;
                if (Time.unscaledTime >= nextScan) { Scan(); nextScan = Time.unscaledTime + 6f; }
                Targets(); InView(cam);
                Assign(open, eye, true, Max, Join); Assign(trees, eye, false, TreeMax, TreeJoin, inView);
                Cells(eye);
            }
            Shader.SetGlobalFloat(CountId, Grow(open, Radius, see)); Shader.SetGlobalVectorArray(SeeId, see);
            Shader.SetGlobalFloat(TreeCountId, Grow(trees, TreeRadius, tree)); Shader.SetGlobalVectorArray(TreeId, tree);
        }

        /// <summary>26 Dec: 16 tree windows and up to 40 people. Handed out in list order the officers far away took them all and a chase on the screen ran under a closed crown.
        /// Now only people in the picture count, those nearest to its middle first.</summary>
        readonly List<Transform> inView = new List<Transform>();
        readonly Dictionary<Transform, float> middle = new Dictionary<Transform, float>();
        System.Comparison<Transform> nearer;
        void InView(Camera cam)
        {
            inView.Clear(); middle.Clear();
            for (int i = 0; i < targets.Count; i++)
            {
                var t = targets[i]; if (!t || middle.ContainsKey(t)) continue;
                var v = cam.WorldToViewportPoint(t.position + Vector3.up); if (v.z <= 0f || v.x < -.08f || v.x > 1.08f || v.y < -.08f || v.y > 1.08f) continue;
                middle[t] = (v.x - .5f) * (v.x - .5f) + (v.y - .5f) * (v.y - .5f); inView.Add(t);
            }
            if (nearer == null) nearer = (a, b) => middle[a].CompareTo(middle[b]);
            inView.Sort(nearer);
        }

        void Assign(List<Window> list, Vector3 eye, bool onlyCovered, int max, float join, List<Transform> from = null)
        {
            var targets = from ?? this.targets; int given = 0;
            foreach (var w in list) w.covered = false;
            for (int k = 0; k < targets.Count && given < max; k++)
            {
                var p = targets[k].position; if (onlyCovered && !Covered(eye, p + Vector3.up * 1.1f)) continue;
                Window mine = null, near = null;
                foreach (var w in list) { if (w.who == targets[k]) mine = w; else if (w.covered && (w.at - p).sqrMagnitude < join * join) near = w; }
                if (near != null) continue;          // a mate's window already shows him
                if (mine == null) { if (list.Count >= max) continue; list.Add(mine = new Window { who = targets[k], at = p }); }
                mine.covered = true; given++;
            }
        }
        static int Grow(List<Window> list, float radius, Vector4[] to)
        {
            int n = 0; float dt = Mathf.Min(Time.unscaledDeltaTime, .05f);
            for (int i = list.Count - 1; i >= 0; i--)
            {
                var w = list[i]; if (w.who) w.at = w.who.position; else w.covered = false;
                w.r = Mathf.MoveTowards(w.r, w.covered ? radius : 0f, dt * (w.covered ? 16f : 8f));
                if (w.r <= 0f && !w.covered) { list.RemoveAt(i); continue; }
                to[n++] = new Vector4(w.at.x, w.at.y, w.at.z, w.r);
            }
            return n;
        }

        /// <summary>True when a building box lies on the line from the camera to the point.</summary>
        bool Covered(Vector3 eye, Vector3 p)
        {
            for (int i = 0; i < solids.Count; i++)
            {
                var c = solidAt[i]; if ((c.x - p.x) * (c.x - p.x) + (c.z - p.z) * (c.z - p.z) > 6400f) continue;
                var s = solids[i]; var a = s.toLocal.MultiplyPoint3x4(p); var b = s.toLocal.MultiplyPoint3x4(eye); var d = b - a; float len = d.magnitude;
                if (s.local.Contains(a) || len < .001f) continue;
                var box = grown[i].Contains(a) ? s.local : grown[i];   // a lad on the pavement along the wall stands under the eaves, not behind the house
                if (box.IntersectRay(new Ray(a, d / len), out float hit) && hit < len) return true;
            }
            return false;
        }

        /// <summary>The merged cells that reach into the line of a window get the cut material; the others get their own back.</summary>
        void Cells(Vector3 eye)
        {
            restore.Clear(); foreach (var kv in solid) restore.Add(kv.Key);
            if (open.Count > 0)
                for (int i = 0; i < candidates.Count; i++)
                {
                    var r = candidates[i]; if (!r) continue; bool hit = false; var b = bounds[i];
                    for (int k = 0; k < open.Count && !hit; k++)
                    {
                        var head = open[k].at + Vector3.up; var d = head - eye; float len = d.magnitude; if (len < 1f) continue;
                        hit = b.Contains(head) || (b.IntersectRay(new Ray(eye, d / len), out float dist) && dist < len);
                    }
                    if (hit) { Swap(r); restore.Remove(r); }
                }
            foreach (var r in restore) Back(r);
        }
        void Back(Renderer r) { if (r && solid.TryGetValue(r, out var old)) r.sharedMaterials = old; solid.Remove(r); }

        bool Near(Vector3 p) { for (int i = 0; i < targets.Count; i++) if ((targets[i].position - p).sqrMagnitude < 400f) return true; return false; }

        void Targets()
        {
            targets.Clear();
            var spot = HooliganManager.UIKit.Wp15.Wp15Ftue.Current ? HooliganManager.UIKit.Wp15.Wp15Ftue.Current.StreetSpot : null; if (spot) targets.Add(spot);
            var bm = BattleManager.instance;
            if (bm && NewCityHooligan.Active)
            {
                foreach (var a in bm.PlayerAgents) if (a && a.IsAlive && a.gameObject.activeInHierarchy) targets.Add(a.transform);
                foreach (var e in bm.EnemyAgents) if (e && e.IsAlive && e.isHostile && e.gameObject.activeInHierarchy && targets.Count < 24 && Near(e.transform.position)) targets.Add(e.transform);   // the men they face
            }
            var op = PoliceOperation.Instance;
            if (op && PoliceMode.Active)
            {
                foreach (var t in op.Teams) if (t && t.Available > 0) foreach (var o in t.Officers) if (o && o.gameObject.activeInHierarchy) targets.Add(o.transform);
                foreach (var v in op.Vans) if (v && !v.Gone) targets.Add(v.transform);
                // 25 Dec: the man they are after counts as much as the officers: runner, wanted, violent, held or walked to the van
                foreach (var g in PoliceOperation.Groups) if (g) foreach (var p in g.Members)
                    if (p && p.gameObject.activeInHierarchy && targets.Count < 40 && (p.Current != CrowdPerson.State.Free && p.Current < CrowdPerson.State.InVan || p.Current == CrowdPerson.State.Free && (p.Ringleader || p.Mood == PersonMood.Violent))) targets.Add(p.transform);
            }
        }

        /// <summary>Part of the built city (merged cells, buildings, stadium), not a bus, car or other thing that stands on the street.</summary>
        static bool Fixed(Transform t)
        {
            for (; t; t = t.parent)
            {
                var n = t.name; if (n == "Merged body" || n.IndexOf("Bus_") >= 0 || n.IndexOf("Car_") >= 0 || n.IndexOf("Van") >= 0 || n.IndexOf("Traffic") >= 0 || n.IndexOf("Vehicle") >= 0) return false;
                if (n.StartsWith("Combined static") || n == "Buildings" || n == "Dressing") return true;
            }
            return false;
        }

        void Scan()
        {
            candidates.Clear(); bounds.Clear(); solids.Clear(); solidAt.Clear(); grown.Clear();
            foreach (var area in FindObjectsByType<CityArea>(FindObjectsSortMode.None))
            {
                if (!area.gameObject.activeInHierarchy) continue;
                foreach (var s in NavIntegrity.Solids(area.transform)) if (s.toLocal.inverse.MultiplyVector(new Vector3(0, s.local.size.y, 0)).magnitude > 2.5f) { solids.Add(s); grown.Add(Roofed(s)); solidAt.Add(s.toLocal.inverse.MultiplyPoint3x4(s.local.center)); }
            }
            foreach (var r in FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
            {
                if (!r.enabled || r.shadowCastingMode == UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly || !r.gameObject.scene.name.StartsWith("NewCity_A")) continue;
                var b = r.bounds; if (b.size.y < 2.5f || !r.GetComponentInParent<CityArea>() && !r.gameObject.scene.name.EndsWith("_Visual")) continue;
                if (r.GetComponentInParent<CityTraffic>() || r.GetComponentInParent<Rigidbody>() || r.GetComponentInParent<Animator>() || r.GetComponentInParent<UnityEngine.AI.NavMeshAgent>()) continue;   // buses and cars stay whole
                if (!solid.ContainsKey(r)) { var m = r.sharedMaterial; bool city = false; foreach (var x in r.sharedMaterials) if (x && x.shader.name == "HooliganCity/Lit") { city = true; break; } if (!city) continue; }
                if (!Fixed(r.transform)) continue;
                candidates.Add(r); bounds.Add(b);
            }
        }

#if UNITY_EDITOR
        /// <summary>Editor check: everything drawn between the camera and this point, and whether the window code knows it.</summary>
        public static string Why(Vector3 p)
        {
            var cam = Camera.main; if (!instance || !cam) return "no camera"; var eye = cam.transform.position; p += Vector3.up; var d = p - eye; float len = d.magnitude; var ray = new Ray(eye, d / len);
            var s = new System.Text.StringBuilder($"covered {instance.Covered(eye, p)} windows {instance.open.Count} targets {instance.targets.Count} solids {instance.solids.Count}: ");
            foreach (var t in instance.targets)
            {   // boxes under the line of sight, whatever their height
                if (!t) continue; var q = t.position + Vector3.up * 1.1f; s.Append($"\n        {t.name} {t.position:F0} covered {instance.Covered(eye, q)}:"); int n = 0;
                foreach (var b in instance.solids)
                    for (float k = .06f; k < .95f && n < 6; k += .06f)
                    { var m = Vector3.Lerp(q, eye, k); var l = b.toLocal.MultiplyPoint3x4(m); if (Mathf.Abs(l.x - b.local.center.x) > b.local.extents.x || Mathf.Abs(l.z - b.local.center.z) > b.local.extents.z) continue; var top = b.toLocal.inverse.MultiplyPoint3x4(b.local.center + Vector3.up * b.local.extents.y).y; s.Append($" [{b.name} top {top:0.0} line {m.y:0.0}]"); n++; break; }
            }
            foreach (var r in FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
            {
                if (!r.enabled || !r.isVisible || r.bounds.size.y < 2f || !r.bounds.IntersectRay(ray, out float at) || at > len) continue; var f = r.GetComponent<MeshFilter>(); if (!f || !f.sharedMesh || !f.sharedMesh.isReadable && r.isPartOfStaticBatch) continue;
                s.Append($"\n        {r.gameObject.scene.name}/{(r.transform.parent ? r.transform.parent.name + "/" : "")}{r.name} at {at:0} m, {string.Join("+", System.Array.ConvertAll(r.sharedMaterials, m => m ? m.name + "(" + m.shader.name + ")" : "-"))} known {instance.candidates.Contains(r)} cut {instance.solid.ContainsKey(r)} size {r.bounds.size:F0}");
            }
            return s.ToString();
        }
#endif

        void RestoreAll()
        {
            foreach (var kv in solid) if (kv.Key) kv.Key.sharedMaterials = kv.Value;
            solid.Clear(); open.Clear(); trees.Clear(); Shader.SetGlobalFloat(CountId, 0); Shader.SetGlobalFloat(TreeCountId, 0);
        }

        void OnDestroy() { RestoreAll(); if (instance == this) instance = null; }
    }
}
