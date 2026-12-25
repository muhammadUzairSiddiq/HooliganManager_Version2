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

        const int Max = 12; const float Radius = 4.2f, Join = 2.2f;
        static readonly int SeeId = Shader.PropertyToID("_HC_See"), CountId = Shader.PropertyToID("_HC_SeeCount");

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
        readonly List<Transform> targets = new List<Transform>();
        readonly List<Window> open = new List<Window>();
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
            if (!cam) { if (solid.Count > 0 || open.Count > 0) RestoreAll(); return; }
            var eye = cam.transform.position;
            if (Time.unscaledTime >= nextTick)
            {
                nextTick = Time.unscaledTime + .12f;
                if (Time.unscaledTime >= nextScan) { Scan(); nextScan = Time.unscaledTime + 6f; }
                Targets();
                foreach (var w in open) w.covered = false;
                for (int k = 0; k < targets.Count; k++)
                {
                    var p = targets[k].position; if (!Covered(eye, p + Vector3.up * 1.1f)) continue;
                    Window mine = null, near = null;
                    foreach (var w in open) { if (w.who == targets[k]) mine = w; else if (w.covered && (w.at - p).sqrMagnitude < Join * Join) near = w; }
                    if (near != null) continue;          // a mate's window already shows him
                    if (mine == null) { if (open.Count >= Max) continue; open.Add(mine = new Window { who = targets[k], at = p }); }
                    mine.covered = true;
                }
                Cells(eye);
            }
            int n = 0; float dt = Mathf.Min(Time.unscaledDeltaTime, .05f);
            for (int i = open.Count - 1; i >= 0; i--)
            {
                var w = open[i]; if (w.who) w.at = w.who.position; else w.covered = false;
                w.r = Mathf.MoveTowards(w.r, w.covered ? Radius : 0f, dt * (w.covered ? 16f : 8f));
                if (w.r <= 0f && !w.covered) open.RemoveAt(i);
            }
            foreach (var w in open) see[n++] = new Vector4(w.at.x, w.at.y, w.at.z, w.r);
            Shader.SetGlobalVectorArray(SeeId, see); Shader.SetGlobalFloat(CountId, n);
        }

        /// <summary>True when a building box lies on the line from the camera to the point.</summary>
        bool Covered(Vector3 eye, Vector3 p)
        {
            for (int i = 0; i < solids.Count; i++)
            {
                var c = solidAt[i]; if ((c.x - p.x) * (c.x - p.x) + (c.z - p.z) * (c.z - p.z) > 6400f) continue;
                var s = solids[i]; var a = s.toLocal.MultiplyPoint3x4(p); var b = s.toLocal.MultiplyPoint3x4(eye); var d = b - a; float len = d.magnitude;
                if (s.local.Contains(a) || len < .001f) continue;
                if (s.local.IntersectRay(new Ray(a, d / len), out float hit) && hit < len) return true;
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
            candidates.Clear(); bounds.Clear(); solids.Clear(); solidAt.Clear();
            foreach (var area in FindObjectsByType<CityArea>(FindObjectsSortMode.None))
            {
                if (!area.gameObject.activeInHierarchy) continue;
                foreach (var s in NavIntegrity.Solids(area.transform)) if (s.toLocal.inverse.MultiplyVector(new Vector3(0, s.local.size.y, 0)).magnitude > 2.5f) { solids.Add(s); solidAt.Add(s.toLocal.inverse.MultiplyPoint3x4(s.local.center)); }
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

        void RestoreAll()
        {
            foreach (var kv in solid) if (kv.Key) kv.Key.sharedMaterials = kv.Value;
            solid.Clear(); open.Clear(); Shader.SetGlobalFloat(CountId, 0);
        }

        void OnDestroy() { RestoreAll(); if (instance == this) instance = null; }
    }
}
