#if UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Splines;

namespace HooliganManager.NewCity.EditorTools
{
    /// <summary>
    /// 18 Dec density pass toward police ref 1 (busy, lived-in streets): kerbside parked cars, pavement trees and
    /// street furniture, pavement walkers (instanced CityCrowd walk groups), tree-lined plaza edges, small green
    /// clusters in open paving, and lanes for moving traffic (<see cref="CityTraffic"/>). Runs at the end of
    /// <see cref="Finish"/> after the hand-placed dressing, so it only fills what is still free. Nothing goes on a
    /// gameplay point, a crowd, a crowd route, a zone (pens, platforms, pitch) or a building; parked cars and props
    /// still become Nav Blockers like the hand-placed ones. Capped per area for the mobile budget.
    /// </summary>
    public sealed partial class Dresser
    {
        public int DenseCars, DenseTrees, DenseProps, DenseWalkers, TrafficLanes;

        const int MaxCars = 34, MaxTrees = 40, MaxProps = 46, MaxWalkers = 46, MaxLanes = 6;
        static readonly string[] CivilianCars = { "Car_Hatchback_Red", "Car_Saloon_Grey", "Car_Estate_Silver", "Car_Hatchback_Blue", "Car_Saloon_Black", "Car_Estate_Green", "Car_Hatchback_Silver", "Car_Saloon_Maroon" };
        static readonly string[] Furniture = { "Post_Box", "Bike_Rack", "Bench", "Bollard", "Phone_Box", "Bench", "A_Board", "Planter" };
        static readonly string[] PlazaZones = { "Civic Square", "Market Cross square", "Station forecourt", "Stadium apron" };
        static readonly string[] DriveThroughZones = { "Level crossing deck", "Zone Track bed" };

        readonly List<Rect> occ = new List<Rect>(), solid = new List<Rect>(), people = new List<Rect>(), zoneRects = new List<Rect>();
        readonly List<(Vector2 c, float r)> spots = new List<(Vector2, float)>();
        readonly List<(Vector2 a, Vector2 b)> routeSegs = new List<(Vector2, Vector2)>();
        Rect groundRect;

        static Rect Around(Vector2 c, float halfX, float halfZ) => Rect.MinMaxRect(c.x - halfX, c.y - halfZ, c.x + halfX, c.y + halfZ);
        static Rect Grow(Rect r, float m) => Rect.MinMaxRect(r.xMin - m, r.yMin - m, r.xMax + m, r.yMax + m);
        static Rect Flat(Bounds b) => Rect.MinMaxRect(b.min.x, b.min.z, b.max.x, b.max.z);

        static float SegmentDistance(Vector2 p, Vector2 a, Vector2 b)
        {
            var ab = b - a; float t = ab.sqrMagnitude < 1e-4f ? 0 : Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
            return Vector2.Distance(p, a + ab * t);
        }

        void CollectObstacles()
        {
            occ.Clear(); solid.Clear(); people.Clear(); zoneRects.Clear(); spots.Clear(); routeSegs.Clear();
            var areaRoot = root.parent;
            var area = areaRoot.GetComponent<CityArea>();
            groundRect = area ? area.GroundRect : new Rect(-100, -100, 200, 200);
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                if (r.transform.IsChildOf(pools)) continue;
                string top = r.transform.parent ? r.transform.GetComponentsInParent<Transform>(true).Reverse().Skip(2).FirstOrDefault()?.name ?? "" : "";
                if (top == "Kerbs" || top == "Crossings" || top == "Buildings (kit)" || top == "Signs") continue;   // kit facades and signs: the greybox footprints below are the solid part (awnings overhang the pavement)
                bool landmark = top == "Stadium" || top == "Station" || top == "PoliceStation";
                var b = r.bounds;
                if (!landmark && b.size.y < .35f) continue;   // road paint, slabs: walkable
                occ.Add(Flat(b));
                if (landmark) solid.Add(Flat(b));
            }
            foreach (var group in new[] { "Buildings", "Fences", "Props" })
            {
                var g = areaRoot.Find(group); if (!g) continue;
                foreach (var c in g.GetComponentsInChildren<Collider>(true)) { occ.Add(Flat(c.bounds)); if (group != "Props") solid.Add(Flat(c.bounds)); }
            }
            var zones = areaRoot.Find("Zones");
            if (zones) foreach (Transform z in zones)
                {
                    var rend = z.GetComponent<Renderer>(); var col = z.GetComponent<Collider>();
                    var b = rend ? rend.bounds : col ? col.bounds : new Bounds(z.position, Vector3.zero);
                    if (DriveThroughZones.Any(n => z.name.StartsWith(n) || z.name.StartsWith("Zone " + n))) continue;
                    if (z.name == "Zone Track bed walkway" || !z.name.StartsWith("Zone ")) { zoneRects.Add(Flat(b)); continue; }
                    zoneRects.Add(Flat(b));
                }
            if (crowd)
                foreach (var g in crowd.groups)
                {
                    var r = Rect.MinMaxRect(Mathf.Min(g.a.x, g.b.x), Mathf.Min(g.a.z, g.b.z), Mathf.Max(g.a.x, g.b.x), Mathf.Max(g.a.z, g.b.z));
                    people.Add(Grow(r, g.line ? 1.5f + g.rows * 1.1f : 1.2f));
                }
            foreach (var p in areaRoot.GetComponentsInChildren<CityPoint>(true))
            {
                if (p.Type == CityPointType.CrowdRoute)
                {
                    var sc = p.GetComponent<SplineContainer>(); if (!sc) continue;
                    var knots = sc.Spline.Knots.Select(k => sc.transform.TransformPoint((Vector3)k.Position)).Select(v => new Vector2(v.x, v.z)).ToList();
                    for (int i = 1; i < knots.Count; i++) routeSegs.Add((knots[i - 1], knots[i]));
                    continue;
                }
                var e = p.Extent; float r0 = Mathf.Max(p.Radius, e.x * .5f, e.z * .5f);
                spots.Add((new Vector2(p.transform.position.x, p.transform.position.z), r0));
            }
        }

        /// <summary>A footprint is free: in the ground, off zones, crowds, points, routes and anything already there.</summary>
        bool Free(Rect r, float routeClear = 2.5f, bool zonesOk = false)
        {
            if (!Grow(groundRect, -2f).Overlaps(r) || r.xMin < groundRect.xMin + 2 || r.xMax > groundRect.xMax - 2 || r.yMin < groundRect.yMin + 2 || r.yMax > groundRect.yMax - 2) return false;
            foreach (var o in occ) if (o.Overlaps(r)) return false;
            foreach (var o in people) if (o.Overlaps(r)) return false;
            if (!zonesOk) foreach (var z in zoneRects) if (z.Overlaps(r)) return false;
            var c = r.center; float half = Mathf.Max(r.width, r.height) * .5f;
            foreach (var s in spots) if (Vector2.Distance(c, s.c) < s.r + half + 1f) return false;
            foreach (var seg in routeSegs) if (SegmentDistance(c, seg.a, seg.b) < routeClear + half) return false;
            return true;
        }

        bool NearSolid(Rect r) { foreach (var s in solid) if (s.Overlaps(r)) return true; return false; }

        /// <summary>Road side segments between crossing roads, trimmed by <paramref name="clear"/> at each junction.</summary>
        IEnumerable<(int road, float side, float edge, float from, float to, bool ax)> KerbRuns(float clear)
        {
            for (int i = 0; i < roads.Count; i++)
            {
                var r = roads[i]; bool ax = roadAlongX[i];
                foreach (float side in new[] { -1f, 1f })
                {
                    float edge = ax ? (side < 0 ? r.yMin : r.yMax) : (side < 0 ? r.xMin : r.xMax);
                    float a0 = ax ? r.xMin : r.yMin, a1 = ax ? r.xMax : r.yMax;
                    var cuts = new List<Vector2>();
                    for (int j = 0; j < roads.Count; j++)
                    {
                        if (j == i) continue;
                        var o = roads[j];
                        bool crosses = ax ? (o.yMin <= edge + 6f && o.yMax >= edge - 6f) : (o.xMin <= edge + 6f && o.xMax >= edge - 6f);
                        if (crosses) cuts.Add(ax ? new Vector2(o.xMin, o.xMax) : new Vector2(o.yMin, o.yMax));
                    }
                    cuts.Sort((p, q) => p.x.CompareTo(q.x));
                    float cur = a0;
                    foreach (var c in cuts.Concat(new[] { new Vector2(a1 + clear, a1 + clear) }))
                    {
                        float from = cur + (cur > a0 ? clear : 0), to = Mathf.Min(c.x - clear, a1);
                        if (to - from > 6f) yield return (i, side, edge, from, to, ax);
                        cur = Mathf.Max(cur, c.y);
                    }
                }
            }
        }

        static Vector3 At(bool ax, float along, float across) => ax ? new Vector3(along, 0, across) : new Vector3(across, 0, along);

        void Densify()
        {
            CollectObstacles();
            int seed = 0;

            // 1. parked cars at the kerb of roads 10 m and wider: runs of 2-4 with gaps, clear of junctions
            foreach (var run in KerbRuns(11f))
            {
                var road = roads[run.road]; float width = run.ax ? road.height : road.width;
                if (width < 9.5f) continue;
                float across = run.edge - run.side * 1.25f;
                int inRun = 0, runLen = 2 + (int)(Hash("runlen", seed) % 3);
                for (float d = run.from + 3f; d < run.to - 3f && DenseCars < MaxCars; d += 6.2f, seed++)
                {
                    if (inRun >= runLen) { inRun = 0; runLen = 2 + (int)(Hash("runlen", seed) % 3); d += 6.2f * (1 + Hash("gap", seed) % 2); continue; }
                    var p = At(run.ax, d, across); var c = new Vector2(p.x, p.z);
                    var fp = run.ax ? Around(c, 2.4f, 1.0f) : Around(c, 1.0f, 2.4f);
                    if (!OnRoad(c) || Blocked(c, 1.2f) || !Free(Grow(fp, .5f), 1.2f)) { inRun = runLen; continue; }
                    float yaw = run.ax ? (run.side > 0 ? -90f : 90f) : (run.side > 0 ? 180f : 0f);
                    if (Vehicle(CivilianCars[Hash("car", seed) % CivilianCars.Length], p.x, p.z, yaw)) { occ.Add(fp); DenseCars++; inRun++; }
                }
            }

            // 2. pavement trees (1.8 m behind the kerb) and street furniture (1.0 m, between the lamps)
            foreach (var run in KerbRuns(8f))
            {
                float treeAcross = run.edge + run.side * 1.8f, propAcross = run.edge + run.side * 1.0f;
                for (float d = run.from + 7f + (run.side > 0 ? 0 : 7f); d < run.to - 2f && DenseTrees < MaxTrees; d += 15f, seed++)
                {
                    var p = At(run.ax, d, treeAcross); var c = new Vector2(p.x, p.z);
                    if (OnRoad(c, 1.0f) || Blocked(c, 1f) || !Free(Around(c, 1.1f, 1.1f), 2f) || NearSolid(Around(c, 2.4f, 2.4f))) continue;
                    Tree(p.x, p.z, .9f, 500 + seed); occ.Add(Around(c, 1.1f, 1.1f)); DenseTrees++;
                }
                for (float d = run.from + 11f; d < run.to - 2f && DenseProps < MaxProps; d += 22f, seed++)
                {
                    var p = At(run.ax, d, propAcross); var c = new Vector2(p.x, p.z);
                    string name = Furniture[Hash("furn", seed) % Furniture.Length];
                    if (OnRoad(c, .5f) || Blocked(c, .6f) || !Free(Around(c, .9f, .9f), 1.5f)) continue;
                    float yaw = run.ax ? (run.side > 0 ? 0 : 180) : (run.side > 0 ? 90 : -90);
                    if (name == "Bollard")
                    {
                        for (int k = -1; k <= 1; k++) { var q = At(run.ax, d + k * 1.4f, propAcross); if (Prop("Bollard", q.x, q.z, yaw)) DenseProps++; }
                        occ.Add(run.ax ? Around(c, 2.2f, .5f) : Around(c, .5f, 2.2f));
                        continue;
                    }
                    if (Prop(name, p.x, p.z, yaw)) { occ.Add(Around(c, .9f, .9f)); DenseProps++; }
                }
            }

            // 3. tree-lined edges of the big squares (the middle stays open for crowds and police lines)
            var zonesRoot = root.parent.Find("Zones");
            if (zonesRoot)
                foreach (Transform z in zonesRoot)
                {
                    if (!PlazaZones.Any(n => z.name == "Zone " + n)) continue;
                    var rend = z.GetComponent<Renderer>(); if (!rend) continue;
                    var r = Grow(Flat(rend.bounds), -2.2f);
                    var ring = new List<Vector2>();
                    for (float x = r.xMin; x <= r.xMax; x += 9f) { ring.Add(new Vector2(x, r.yMin)); ring.Add(new Vector2(x, r.yMax)); }
                    for (float y = r.yMin + 9f; y < r.yMax; y += 9f) { ring.Add(new Vector2(r.xMin, y)); ring.Add(new Vector2(r.xMax, y)); }
                    foreach (var c in ring)
                    {
                        if (DenseTrees >= MaxTrees && DenseProps >= MaxProps) break;
                        seed++;
                        if (OnRoad(c, 1f) || !Free(Around(c, 1.2f, 1.2f), 2.5f, true) || NearSolid(Around(c, 2.4f, 2.4f))) continue;
                        bool tree = Hash("plaza", seed) % 3 != 2;
                        if (tree && DenseTrees < MaxTrees) { Tree(c.x, c.y, 1f, 700 + seed); DenseTrees++; }
                        else if (DenseProps < MaxProps && Prop("Bench", c.x, c.y, Mathf.Abs(c.y - r.yMin) < .1f ? 180f : 0f)) DenseProps++;
                        occ.Add(Around(c, 1.2f, 1.2f));
                    }
                }

            // 4. small green clusters (tree + bench, or planters) in open paving that nothing else uses
            for (float x = groundRect.xMin + 8; x < groundRect.xMax - 8; x += 12f)
                for (float z = groundRect.yMin + 8; z < groundRect.yMax - 8; z += 12f)
                {
                    if (DenseTrees >= MaxTrees) break;
                    var c = new Vector2(x + (Hash("gx", seed) % 5) - 2f, z + (Hash("gz", seed) % 5) - 2f); seed++;
                    if (OnRoad(c, 3f) || Blocked(c, 2f) || !Free(Around(c, 4f, 4f), 3.5f) || NearSolid(Around(c, 5f, 5f))) continue;
                    if (Hash("cluster", seed) % 2 == 0)
                    {
                        Tree(c.x, c.y, 1f, 900 + seed); DenseTrees++;
                        if (DenseProps < MaxProps && Prop("Bench", c.x, c.y - 2.2f, 0f)) DenseProps++;
                    }
                    else
                    {
                        if (Nature("Planter_Tree", c.x, c.y, 0f)) DenseTrees++;
                        if (DenseProps < MaxProps && Nature("Planter_Bush", c.x + 2.4f, c.y, 0f)) DenseProps++;
                    }
                    occ.Add(Around(c, 3f, 3f));
                }

            // 5. pavement walkers: lines 3 m behind the kerb wherever the pavement is clear for 16 m or more
            var walkHost = CrowdHost();
            foreach (var run in KerbRuns(4f))
            {
                if (DenseWalkers >= MaxWalkers) break;
                float across = run.edge + run.side * 2.0f;   // pavements are ~3 m kerb to facade; lamps and bins stand at 1 m
                float start = float.NaN;
                for (float d = run.from; d <= run.to + .01f; d += 1f)
                {
                    var c = At(run.ax, d, across); var c2 = new Vector2(c.x, c.z);
                    bool ok = d < run.to && !OnRoad(c2, .4f) && !Blocked(c2, .5f)
                              && Free(run.ax ? Around(c2, .5f, .45f) : Around(c2, .45f, .5f), .3f) && !NearSolid(run.ax ? Around(c2, .5f, .5f) : Around(c2, .5f, .5f));
                    if (ok && float.IsNaN(start)) start = d;
                    if (!ok && !float.IsNaN(start))
                    {
                        float len = d - 1f - start;
                        if (len >= 16f && DenseWalkers < MaxWalkers)
                        {
                            int n = Mathf.Clamp(Mathf.RoundToInt(len / 16f), 1, 4);
                            n = Mathf.Min(n, MaxWalkers - DenseWalkers);
                            walkHost.groups.Add(new CityCrowd.Group
                            {
                                name = "Walkers: pavement", kit = CityCrowd.Kit.Home, a = At(run.ax, start, across), b = At(run.ax, d - 1f, across),
                                line = true, walk = true, count = n, face = run.ax ? Vector3.right : Vector3.forward, actions = new[] { 8, 9 }, seed = 1000 + seed++, speed = 1.3f, spread = .3f
                            });
                            DenseWalkers += n;
                        }
                        start = float.NaN;
                    }
                }
            }

            // 6. moving traffic: two-way lanes on edge-to-edge roads whose lanes are clear end to end
            var lanes = new List<CityTraffic.Lane>();
            for (int i = 0; i < roads.Count && lanes.Count < MaxLanes; i++)
            {
                var r = roads[i]; bool ax = roadAlongX[i];
                float width = ax ? r.height : r.width, a0 = ax ? r.xMin : r.yMin, a1 = ax ? r.xMax : r.yMax, mid = ax ? r.center.y : r.center.x;
                float g0 = ax ? groundRect.xMin : groundRect.yMin, g1 = ax ? groundRect.xMax : groundRect.yMax;
                if (width < 8f || a1 - a0 < 70f || a0 > g0 + 16f || a1 < g1 - 16f) { laneLog.Add($"road {i} not edge to edge"); continue; }
                float off = Mathf.Max(1.4f, width * .5f - 3.6f);
                foreach (float s in new[] { 1f, -1f })
                {
                    float across = mid + s * off; bool clear = true;
                    for (float d = a0 + 1f; d < a1 - 1f && clear; d += 1.5f)
                    {
                        var c = At(ax, d, across); var c2 = new Vector2(c.x, c.z);
                        var fp = ax ? Around(c2, 2.4f, 1.1f) : Around(c2, 1.1f, 2.4f);
                        foreach (var o in occ) if (o.Overlaps(fp)) { clear = false; laneLog.Add($"road {i} lane {s:+0;-0} blocked by an object at {o.center.x:0},{o.center.y:0}"); break; }
                        if (clear) foreach (var o in people) if (o.Overlaps(fp)) { clear = false; laneLog.Add($"road {i} lane {s:+0;-0} blocked by a crowd at {o.center.x:0},{o.center.y:0}"); break; }
                        if (clear) foreach (var z in zoneRects) if (z.Overlaps(fp)) { clear = false; laneLog.Add($"road {i} lane {s:+0;-0} blocked by a zone at {z.center.x:0},{z.center.y:0}"); break; }
                    }
                    if (!clear) continue;
                    // keep left: along +X the left side is +Z, along +Z the left side is -X
                    bool forward = ax ? s > 0 : s < 0;
                    var a = At(ax, forward ? a0 + .5f : a1 - .5f, across); var b = At(ax, forward ? a1 - .5f : a0 + .5f, across);
                    lanes.Add(new CityTraffic.Lane { a = a, b = b, priority = lanes.Count });
                }
            }
            TrafficLanes = lanes.Count;
            if (lanes.Count > 0)
            {
                var host = new GameObject("Traffic (moving, visual only)").AddComponent<CityTraffic>();
                host.transform.SetParent(root, false);
                host.lanes = lanes;
                host.models = CivilianCars.Concat(new[] { "Taxi_Cab", "Bus_SingleDeck" }).Select(n => Model("Vehicles", n)).Where(m => m).ToArray();
            }
            BuildBackdrop();
            dense = $"backdrop ring: {BackdropBlocks} blocks, {BackdropTris / 1000}k tris, 1 draw call; density pass: {DenseCars} parked cars, {DenseTrees} trees, {DenseProps} props, {DenseWalkers} pavement walkers, {TrafficLanes} traffic lanes" + (laneLog.Count > 0 ? " (" + string.Join("; ", laneLog) + ")" : "");
        }

        // ------------------------------------------------------------------ 19 Dec: backdrop ring

        public int BackdropBlocks, BackdropTris;

        static Material BackdropMaterial()
        {
            string path = DressFolder + "M_Backdrop.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m) return m;
            m = new Material(Shader.Find("HooliganCity/Lit")) { name = "M_Backdrop", enableInstancing = false };
            m.SetFloat("_VertexTint", 1f); m.SetFloat("_VertexAO", 0f); m.SetFloat("_Smoothness", .12f); m.SetColor("_BaseColor", Color.white);
            System.IO.Directory.CreateDirectory(DressFolder);
            AssetDatabase.CreateAsset(m, path);
            return m;
        }

        sealed class MeshBuild
        {
            public readonly List<Vector3> v = new List<Vector3>(); public readonly List<Vector3> n = new List<Vector3>();
            public readonly List<Color> c = new List<Color>(); public readonly List<int> t = new List<int>();
            public void Quad(Vector3 a, Vector3 b, Vector3 cc, Vector3 d, Color col)
            {
                int i = v.Count; var nn = Vector3.Cross(b - a, d - a).normalized;
                v.Add(a); v.Add(b); v.Add(cc); v.Add(d); for (int k = 0; k < 4; k++) { n.Add(nn); c.Add(col); }
                t.Add(i); t.Add(i + 2); t.Add(i + 1); t.Add(i); t.Add(i + 3); t.Add(i + 2);
            }
            public void Tri(Vector3 a, Vector3 b, Vector3 cc, Color col)
            {
                int i = v.Count; var nn = Vector3.Cross(b - a, cc - a).normalized;
                v.Add(a); v.Add(b); v.Add(cc); for (int k = 0; k < 3; k++) { n.Add(nn); c.Add(col); }
                t.Add(i); t.Add(i + 2); t.Add(i + 1);
            }
            /// <summary>A terrace block x0..x1 by z0..z1 (world), walls to h, a gable roof along the longer side, window bands.</summary>
            public void Block(float x0, float z0, float x1, float z1, float h, Color wall, Color roof, Color win, bool flat)
            {
                var A = new Vector3(x0, 0, z0); var B = new Vector3(x1, 0, z0); var C = new Vector3(x1, 0, z1); var D = new Vector3(x0, 0, z1); var up = Vector3.up * h;
                Quad(A, A + up, B + up, B, wall); Quad(B, B + up, C + up, C, wall); Quad(C, C + up, D + up, D, wall); Quad(D, D + up, A + up, A, wall);
                // window bands on all four faces, one per storey, set 3 cm proud
                for (float y = 1.4f; y + 1.2f < h; y += 3f)
                {
                    float y0 = y, y1 = y + 1.25f, e = .03f;
                    Quad(new Vector3(x0 + .8f, y0, z0 - e), new Vector3(x0 + .8f, y1, z0 - e), new Vector3(x1 - .8f, y1, z0 - e), new Vector3(x1 - .8f, y0, z0 - e), win);
                    Quad(new Vector3(x1 - .8f, y0, z1 + e), new Vector3(x1 - .8f, y1, z1 + e), new Vector3(x0 + .8f, y1, z1 + e), new Vector3(x0 + .8f, y0, z1 + e), win);
                    Quad(new Vector3(x1 + e, y0, z0 + .8f), new Vector3(x1 + e, y1, z0 + .8f), new Vector3(x1 + e, y1, z1 - .8f), new Vector3(x1 + e, y0, z1 - .8f), win);
                    Quad(new Vector3(x0 - e, y0, z1 - .8f), new Vector3(x0 - e, y1, z1 - .8f), new Vector3(x0 - e, y1, z0 + .8f), new Vector3(x0 - e, y0, z0 + .8f), win);
                }
                if (flat) { Quad(A + up, D + up, C + up, B + up, roof); return; }
                float ridge = Mathf.Min(x1 - x0, z1 - z0) * .32f;
                if (x1 - x0 >= z1 - z0)
                {
                    float zm = (z0 + z1) * .5f; var r0 = new Vector3(x0, h + ridge, zm); var r1 = new Vector3(x1, h + ridge, zm);
                    Quad(A + up, r0, r1, B + up, roof); Quad(C + up, r1, r0, D + up, roof);
                    Tri(D + up, r0, A + up, wall); Tri(B + up, r1, C + up, wall);
                }
                else
                {
                    float xm = (x0 + x1) * .5f; var r0 = new Vector3(xm, h + ridge, z0); var r1 = new Vector3(xm, h + ridge, z1);
                    Quad(D + up, r1, r0, A + up, roof); Quad(B + up, r0, r1, C + up, roof);
                    Tri(A + up, r0, B + up, wall); Tri(C + up, r1, D + up, wall);
                }
            }
        }

        /// <summary>24 Dec: the ring is built from the real kit buildings (lowest LOD, combined per side, see NewCityBackdropKit); the procedural blocks stay as the fallback when the kit is not imported.</summary>
        void BuildBackdrop()
        {
            if (!NewCityBackdropKit.Available) { BuildBackdropBlocks(); return; }
            var g = groundRect;
            var host = new GameObject("Backdrop ring (visual only)").transform; host.SetParent(root, false);
            var exits = new List<(int side, float a, float b)>();
            for (int i = 0; i < roads.Count; i++)
            {
                var r = roads[i];
                if (roadAlongX[i]) { if (r.xMin <= g.xMin + 16f) exits.Add((0, r.yMin, r.yMax)); if (r.xMax >= g.xMax - 16f) exits.Add((1, r.yMin, r.yMax)); }
                else { if (r.yMin <= g.yMin + 16f) exits.Add((2, r.xMin, r.xMax)); if (r.yMax >= g.yMax - 16f) exits.Add((3, r.xMin, r.xMax)); }
            }
            NewCityBackdropKit.Build(host, g, exits, BackdropMaterial(), DressFolder + "Backdrop", root.parent.name.Replace(" ", "_") + "_", out int mod, out int tris);
            BackdropBlocks += mod; BackdropTris += tris;
        }

        /// <summary>
        /// Cheap city all round the area (developer 19 Dec: no borders, void or mesh ends in frame): rows of terraces
        /// and rooftops on a pavement/road ground, one vertex-coloured mesh and one material per side (4 draw calls,
        /// no shadows cast, no colliders, under the NavMesh-ignored Dressing root). Roads that reach the area edge run
        /// on through gaps in the ring into the distance fog.
        /// </summary>
        void BuildBackdropBlocks()
        {
            var g = groundRect; float depth = CityArea.BackdropDepth;
            var host = new GameObject("Backdrop ring (visual only)").transform; host.SetParent(root, false);
            var mat = BackdropMaterial();
            Color pave = new Color(.42f, .41f, .40f), asphalt = new Color(.20f, .20f, .22f), slate = new Color(.23f, .25f, .29f), red = new Color(.42f, .20f, .16f);
            Color[] walls = { new Color(.52f, .26f, .19f), new Color(.60f, .36f, .26f), new Color(.46f, .29f, .23f), new Color(.68f, .60f, .49f), new Color(.55f, .30f, .22f), new Color(.64f, .58f, .52f) };
            Color win = new Color(.10f, .11f, .14f), warm = new Color(.62f, .48f, .30f);
            // road exits: (side, from, to) along the side, from the area's road list
            var exits = new List<(int side, float a, float b)>();
            for (int i = 0; i < roads.Count; i++)
            {
                var r = roads[i];
                if (roadAlongX[i]) { if (r.xMin <= g.xMin + 16f) exits.Add((0, r.yMin, r.yMax)); if (r.xMax >= g.xMax - 16f) exits.Add((1, r.yMin, r.yMax)); }
                else { if (r.yMin <= g.yMin + 16f) exits.Add((2, r.xMin, r.xMax)); if (r.yMax >= g.yMax - 16f) exits.Add((3, r.xMin, r.xMax)); }
            }
            // sides: 0 west, 1 east (z span = ground), 2 south, 3 north (x span = ground + corners)
            // 19 Dec budget pass: all four sides go into ONE mesh (one draw call per area; ~5k tris, culling gains nothing)
            var mb = new MeshBuild();
            for (int side = 0; side < 4; side++)
            {
                bool alongZ = side < 2;
                float s0 = alongZ ? g.yMin : g.xMin - depth, s1 = alongZ ? g.yMax : g.xMax + depth;
                float inner = side == 0 ? g.xMin : side == 1 ? g.xMax : side == 2 ? g.yMin : g.yMax, dir = side == 0 || side == 2 ? -1f : 1f;
                Vector3 P(float along, float outward) => alongZ ? new Vector3(inner + dir * outward, 0, along) : new Vector3(along, 0, inner + dir * outward);
                void Ground(float a0, float a1, float o0, float o1, Color col, float y)
                {
                    var p0 = P(a0, o0); var p1 = P(a1, o0); var p2 = P(a1, o1); var p3 = P(a0, o1); p0.y = p1.y = p2.y = p3.y = y;
                    var nrm = Vector3.Cross(p1 - p0, p3 - p0); if (nrm.y < 0) mb.Quad(p0, p1, p2, p3, col); else mb.Quad(p0, p3, p2, p1, col);
                }
                Ground(s0, s1, 0, depth + 6f, pave, -.01f);
                var gaps = exits.Where(e => e.side == side).Select(e => (a: e.a - 3f, b: e.b + 3f)).ToList();
                foreach (var e in exits.Where(e => e.side == side)) Ground(e.a, e.b, -16f, depth + 6f, asphalt, .012f);
                // ring streets parallel to the edge at 16-24 m out, crossing alleys every ~46 m
                Ground(s0, s1, 16f, 23f, asphalt, .006f);
                int seed = side * 1000;
                foreach (var (o0, o1) in new[] { (3f, 15f), (24f, depth + 4f) })
                {
                    float a = s0;
                    while (a < s1 - 4f)
                    {
                        float len = 7f + Hash("bdlen", seed) % 9;   // 7-15 m blocks, terraced
                        float b = Mathf.Min(a + len, s1);
                        bool inGap = gaps.Any(gp => gp.b > a && gp.a < b);
                        bool alley = Hash("alley", seed) % 6 == 0;
                        if (!inGap && !alley && b - a > 4f)
                        {
                            float h = 6.5f + Hash("bdh", seed) % 7 + (o0 > 20f ? 2f : 0f);
                            bool flat = Hash("flat", seed) % 5 == 0;
                            var wall = walls[Hash("wall", seed) % walls.Length];
                            var w = Hash("win", seed) % 4 == 0 ? warm : win;
                            var q0 = P(a + .2f, o0); var q1 = P(b - .2f, o1);
                            mb.Block(Mathf.Min(q0.x, q1.x), Mathf.Min(q0.z, q1.z), Mathf.Max(q0.x, q1.x), Mathf.Max(q0.z, q1.z), h, wall, flat ? slate * 1.1f : (Hash("roof", seed) % 3 == 0 ? red : slate), w, flat);
                            BackdropBlocks++;
                        }
                        else if (inGap) { var gp = gaps.First(x => x.b > a && x.a < b); b = Mathf.Max(b, gp.b); }
                        a = b + (alley ? 6f : 0f); seed++;
                    }
                }
            }
            {
                var mesh = new Mesh { name = "Backdrop ring", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
                mesh.SetVertices(mb.v); mesh.SetNormals(mb.n); mesh.SetColors(mb.c); mesh.SetTriangles(mb.t, 0); mesh.RecalculateBounds();
                string stem = DressFolder + "Backdrop/" + root.parent.name.Replace(" ", "_");
                foreach (char s in "WESN") AssetDatabase.DeleteAsset(stem + "_" + s + ".asset");   // the 4-side meshes of the first pass
                string mpath = stem + ".asset";
                System.IO.Directory.CreateDirectory(DressFolder + "Backdrop");
                AssetDatabase.DeleteAsset(mpath); AssetDatabase.CreateAsset(mesh, mpath);
                var go = new GameObject("Backdrop ring"); go.transform.SetParent(host, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = mat;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; mr.receiveShadows = true;
                mr.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off; mr.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
                BackdropTris += mb.t.Count / 3;
            }
        }

        string dense = "";
        readonly List<string> laneLog = new List<string>();
        public string DensitySummary => dense;
    }
}
#endif
