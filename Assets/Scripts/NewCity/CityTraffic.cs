using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace HooliganManager.NewCity
{
    /// <summary>
    /// Moving traffic (18 Dec density pass): a few kit cars driving two-way lanes on the roads that cross an area edge
    /// to edge. Visual only and cheap: kinematic, no physics, no NavMesh. Cars keep their distance, stop for anyone
    /// on foot in front of them (NavMeshAgents: fans, police, suspects), for cars on a higher-priority lane at a
    /// junction, and inside <see cref="StopZones"/> (Police mode adds the closed level crossing). A car that reaches
    /// the end of its lane re-enters at the start, at the area edge outside the camera bounds.
    /// High tier 5 cars, Medium 3.
    /// </summary>
    public sealed class CityTraffic : MonoBehaviour
    {
        [Serializable] public class Lane { public Vector3 a, b; public int priority; }

        public List<Lane> lanes = new List<Lane>();
        public GameObject[] models = new GameObject[0];
        public int carsHigh = 5, carsMedium = 3;   // 19 Dec budget: ~7 draw calls per car
        /// <summary>23 Dec: tier share of the cars (MobileRenderBudget): Low 0.6, Mid 0.8.</summary>
        public static float CarScale = 1f;
        public float speed = 8.5f;

        /// <summary>Areas cars must not enter (world bounds; y ignored). Owners add and remove their own entries.</summary>
        public static readonly List<Bounds> StopZones = new List<Bounds>();
        public static CityTraffic Active { get; private set; }

        class Car { public Transform t; public int lane; public float s, v; public float length; }
        readonly List<Car> cars = new List<Car>();
        readonly List<Vector3> walkers = new List<Vector3>();
        float nextScan;

        public int Cars => cars.Count;
        public int Stopped { get; private set; }
        public float Driven { get; private set; }

        static readonly List<CityTraffic> all = new List<CityTraffic>();
        /// <summary>24 Dec: cars that drove from one area into the next (seamless city), for the seam check.</summary>
        public static int Handovers;
        readonly List<Car> leaving = new List<Car>(); readonly List<CityTraffic> leavingTo = new List<CityTraffic>(); readonly List<int> leavingLane = new List<int>();
        void OnEnable() { Active = this; if (!all.Contains(this)) all.Add(this); }
        void OnDisable() { if (Active == this) Active = null; all.Remove(this); }

        System.Collections.IEnumerator Start()   // 23 Dec: cars are spawned and merged over several frames (4 ms budget per frame), not in one spike
        {
            if (lanes.Count == 0 || models.Length == 0) { enabled = false; yield break; }
            var sw = System.Diagnostics.Stopwatch.StartNew();
            bool medium = CityQualityTiers.Instance && CityQualityTiers.Instance.Current == CityQualityTier.Medium;
            int n = Mathf.Max(1, Mathf.RoundToInt((medium ? carsMedium : carsHigh) * CarScale));
            var random = new System.Random(gameObject.scene.name.GetHashCode());
            for (int i = 0; i < n; i++)
            {
                int lane = i % lanes.Count;
                float len = Vector3.Distance(lanes[lane].a, lanes[lane].b);
                float s = (float)random.NextDouble() * len;
                bool tooClose = false;
                foreach (var c in cars) if (c.lane == lane && Mathf.Abs(c.s - s) < 14f) tooClose = true;
                if (tooClose) s = (s + len * .5f) % len;
                var model = models[(i * 3 + random.Next(models.Length)) % models.Length];
                if (!model) continue;
                var go = Instantiate(model, transform);
                go.name = "Traffic " + model.name;
                foreach (var col in go.GetComponentsInChildren<Collider>()) Destroy(col);
                VehicleSizing.Apply(go);   // 23 Dec: realistic car length before the mesh merge and the length measure below
                if (Application.isPlaying) NewCityMeshMerge.Merge(go.transform, model.name);   // 20 Dec: one mesh per car (draw calls)
                var r = go.GetComponentsInChildren<Renderer>();
                float length = 4.5f;
                if (r.Length > 0) { var b = r[0].bounds; foreach (var x in r) b.Encapsulate(x.bounds); length = Mathf.Max(b.size.x, b.size.z); }
                var car = new Car { t = go.transform, lane = lane, s = s, v = speed, length = length }; cars.Add(car); Pose(car);
                if (sw.Elapsed.TotalMilliseconds > 4.0) { yield return null; sw.Restart(); }
            }
        }

        /// <summary>24 Dec seamless city: a car that reaches the end of a lane which meets the start of a lane in a loaded neighbour area (within 8 m, same heading) drives on into that
        /// area instead of wrapping back; it is queued and moved after the update loop.</summary>
        bool HandOver(Car c, Lane l, float len)
        {
            if (!CityStreamView.Active || leaving.Contains(c)) return false;
            var dirL = (l.b - l.a).normalized;
            foreach (var o in all)
            {
                if (o == this || !o.isActiveAndEnabled || o.cars.Count >= 12) continue;
                for (int j = 0; j < o.lanes.Count; j++)
                {
                    var m = o.lanes[j];
                    if (Vector3.SqrMagnitude(new Vector3(m.a.x - l.b.x, 0, m.a.z - l.b.z)) > 64f || Vector3.Dot(dirL, (m.b - m.a).normalized) < .8f) continue;
                    leaving.Add(c); leavingTo.Add(o); leavingLane.Add(j); return true;
                }
            }
            return false;
        }

        const float RoadLift = .025f;   // 25 Dec: the asphalt lies at 0.02 m, the lanes at 0: tyres stand on the road, not in it
        void Pose(Car c)
        {
            var l = lanes[c.lane]; var dir = (l.b - l.a).normalized;
            c.t.SetPositionAndRotation(l.a + dir * c.s + Vector3.up * RoadLift, Quaternion.LookRotation(-dir, Vector3.up));   // kit vehicles: headlights at -Z
        }

        CityArea ownArea;
        void Update()
        {
            float dt = Time.deltaTime; if (dt <= 0f) return;
            if (CityStreamView.Active) { if (!ownArea) ownArea = GetComponentInParent<CityArea>(); if (!CityStreamView.InView(ownArea, 100f)) return; }   // 23 Dec: a far area's cars sleep
            if (Time.time >= nextScan)
            {
                nextScan = Time.time + .8f; walkers.Clear();   // 23 Dec: 0.8 s (was 0.4): FindObjectsByType allocates
                foreach (var a in FindObjectsByType<NavMeshAgent>(FindObjectsSortMode.None)) if (a.isActiveAndEnabled) walkers.Add(a.transform.position);
            }
            int stopped = 0;
            foreach (var c in cars)
            {
                var l = lanes[c.lane]; float len = Vector3.Distance(l.a, l.b); var dir = (l.b - l.a) / Mathf.Max(.01f, len);
                var pos = l.a + dir * c.s; var right = Vector3.Cross(Vector3.up, dir);
                float target = speed, reach = c.length * .5f + 7f;
                foreach (var o in cars)
                {
                    if (o == c) continue;
                    var to = o.t.position - pos; float ahead = Vector3.Dot(to, dir), side = Mathf.Abs(Vector3.Dot(to, right));
                    if (ahead <= .5f || ahead > reach + o.length * .5f) continue;
                    bool sameLane = o.lane == c.lane;
                    if (sameLane || (side < 2.6f && lanes[o.lane].priority < l.priority))
                    {
                        float gap = ahead - (c.length + o.length) * .5f;
                        target = Mathf.Min(target, gap < 2.5f ? 0f : speed * Mathf.Clamp01((gap - 2.5f) / 6f));
                    }
                }
                foreach (var w in walkers)
                {
                    var to = w - pos; float ahead = Vector3.Dot(to, dir);
                    if (ahead > c.length * .5f - .5f && ahead < reach && Mathf.Abs(Vector3.Dot(to, right)) < 2.3f) { target = 0f; break; }
                }
                var nose = pos + dir * (c.length * .5f + 2.5f);
                foreach (var z in StopZones)
                {
                    var flat = new Bounds(new Vector3(z.center.x, 0, z.center.z), new Vector3(z.size.x, 10f, z.size.z));
                    if (flat.Contains(new Vector3(nose.x, 0, nose.z)) && !flat.Contains(new Vector3(pos.x, 0, pos.z))) { target = 0f; break; }
                }
                c.v = Mathf.MoveTowards(c.v, target, (target < c.v ? 14f : 3.5f) * dt);
                if (c.v < .05f) stopped++;
                c.s += c.v * dt; Driven += c.v * dt;
                if (c.s > len) { if (!HandOver(c, l, len)) c.s -= len; }
                Pose(c);
            }
            for (int i = 0; i < leaving.Count; i++)   // 24 Dec: cars that left through a seam join the neighbour area traffic
            {
                var c = leaving[i]; var o = leavingTo[i]; cars.Remove(c); c.lane = leavingLane[i]; c.s = 0f; c.v = Mathf.Min(c.v, o.speed);
                c.t.SetParent(o.transform, true); o.cars.Add(c); Handovers++;
            }
            leaving.Clear(); leavingTo.Clear(); leavingLane.Clear();
            Stopped = stopped;
        }
    }
}
