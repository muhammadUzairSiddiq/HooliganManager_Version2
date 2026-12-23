using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;

namespace HooliganManager.NewCity.EditorTools
{
    /// <summary>
    /// 23 Dec "nav-wall-all" (developer: "characters pass through walls"). Edit mode, no Play mode, no save touched.
    /// Opens A1 (single) + A2, A3, A4 (additive) so the four baked NavMeshes sit together at their stream offsets, then reports:
    ///  1. layout: every area root / CityArea ground rect against CityWorldLayout.Offset (wrong offset after stream-layout:apply),
    ///  2. NavMesh triangles (centroid + edge midpoints) inside a building/fence/Nav Blocker box,
    ///  3. NavMesh paths, within each area and across every touching border: every corner segment is tested EXACTLY against the
    ///     boxes (slab test, no sampling gaps) = segments that cross or run inside a wall,
    ///  4. parked cars (Dressing/Vehicles) with no Nav Blocker box under them, and NavMeshObstacle count,
    ///  5. agent radius: the bake radius against every agent prefab radius.
    /// Trigger: write "nav-wall-all" into .utmp/navwallall-command.txt (own poller: the shared bridge file is edited by other lanes).
    /// Report: Artifacts/NewCity/nav-wall-all.txt (RESULT line first). Fix list is in Docs section of the report footer.
    /// </summary>
    [InitializeOnLoad]
    public static class NewCityNavWallAll
    {
        const string Command = ".utmp/navwallall-command.txt", Report = "Artifacts/NewCity/nav-wall-all.txt";
        const float Inset = .2f; const int PairsPerArea = 300, CrossPairs = 120;
        static readonly CityAreaId[] Areas = { CityAreaId.A1_MarketStreet, CityAreaId.A2_StadiumQuarter, CityAreaId.A3_CivicSquare, CityAreaId.A4_RailwayStationYard };

        struct Box { public Matrix4x4 toLocal; public Vector3 half; public string name; public CityAreaId area; public bool blocker; public Vector3 centre; }

        static NewCityNavWallAll() { EditorApplication.update += Tick; }

        static void Tick()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode || !File.Exists(Command)) return;
            string cmd;
            try { cmd = File.ReadAllText(Command).Trim(); File.Delete(Command); } catch (IOException) { return; }
            if (cmd != "nav-wall-all") return;
            try { Run(); } catch (System.Exception e) { Debug.LogError("[NavWallAll] " + e); }
        }

        [MenuItem("Hooligan/New City/Nav wall check (all areas)")]
        public static void Run()
        {
            if (EditorApplication.isPlaying) { Debug.LogWarning("[NavWallAll] edit mode only"); return; }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var lines = new List<string>(); int bad = 0;
            var scenes = new Dictionary<CityAreaId, UnityEngine.SceneManagement.Scene>();
            for (int i = 0; i < Areas.Length; i++)
            {
                var e = CityAreaCatalog.Get(Areas[i]);
                if (!File.Exists(e.ScenePath)) { lines.Add($"{e.Code}: scene missing {e.ScenePath}"); bad++; continue; }
                scenes[Areas[i]] = EditorSceneManager.OpenScene(e.ScenePath, i == 0 ? OpenSceneMode.Single : OpenSceneMode.Additive);
            }

            // 1) layout
            var boxes = new List<Box>(); var cars = new List<(CityAreaId id, Transform t, Bounds b)>(); int obstacles = 0;
            foreach (var kv in scenes)
            {
                var e = CityAreaCatalog.Get(kv.Key); var off = CityWorldLayout.Offset(kv.Key); var want = CityWorldLayout.Ground(kv.Key);
                CityArea area = null; foreach (var r in kv.Value.GetRootGameObjects()) { area = r.GetComponentInChildren<CityArea>(true); if (area) break; }
                if (!area) { lines.Add($"{e.Code}: no CityArea in scene"); bad++; continue; }
                var g = area.GroundRect; float dc = Vector2.Distance(g.center, want.center), ds = Vector2.Distance(g.size, want.size);
                bool ok = dc < .5f && ds < .5f && Mathf.Abs(area.transform.position.x - off.x) < .5f;
                lines.Add($"{e.Code} layout: groundRect centre {g.center} want {want.center}, size {g.size} want {want.size}, root pos {area.transform.position:0.0} offset {off}" + (ok ? "" : "   <-- WRONG OFFSET"));
                if (!ok) bad++;
                foreach (var grp in new[] { "Buildings", "Fences", "Nav Blockers" })
                    foreach (var t in area.GetComponentsInChildren<Transform>(true).Where(x => x.name == grp))
                        foreach (var bc in t.GetComponentsInChildren<BoxCollider>(true))
                        {
                            var raw = Vector3.Scale(bc.size, Abs(bc.transform.lossyScale)) * .5f; var half = Vector3.Max(raw - Vector3.one * Inset, raw * .6f);
                            if (half.x <= 0 || half.z <= 0) continue;
                            var wc = bc.transform.TransformPoint(bc.center);
                            if (wc.y - raw.y > 1.2f) continue;
                            boxes.Add(new Box { toLocal = Matrix4x4.TRS(wc, bc.transform.rotation, Vector3.one).inverse, half = new Vector3(half.x, Mathf.Max(half.y, 50f), half.z), name = e.Code + ":" + grp + "/" + bc.name, area = kv.Key, blocker = grp == "Nav Blockers", centre = wc });
                        }
                var veh = area.transform.Find("Dressing/Vehicles");
                if (veh) foreach (Transform c in veh)
                    {
                        var rs = c.GetComponentsInChildren<Renderer>(true); if (rs.Length == 0) continue;
                        var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds); cars.Add((kv.Key, c, b));
                    }
                obstacles += area.GetComponentsInChildren<NavMeshObstacle>(true).Length;
            }

            // 2) triangles
            var tri = NavMesh.CalculateTriangulation(); int triIn = 0; var triNames = new Dictionary<string, int>();
            for (int i = 0; i + 2 < tri.indices.Length; i += 3)
            {
                var a = tri.vertices[tri.indices[i]]; var b = tri.vertices[tri.indices[i + 1]]; var c = tri.vertices[tri.indices[i + 2]];
                foreach (var p in new[] { (a + b + c) / 3f, (a + b) * .5f, (b + c) * .5f, (a + c) * .5f })
                { var hit = InsideName(boxes, p); if (hit != null) { triIn++; Count(triNames, hit); break; } }
            }
            lines.Add($"NavMesh (all areas): tris {tri.indices.Length / 3}, tris touching a blocker interior {triIn}");
            foreach (var kv in triNames.OrderByDescending(x => x.Value).Take(10)) lines.Add($"    tri in {kv.Key}: {kv.Value}");
            bad += triIn;

            // 3) paths: inside every area and across borders; exact segment-vs-box test
            var rng = new System.Random(4321); var path = new NavMeshPath(); int paths = 0, partial = 0, crossing = 0, segBad = 0; var segNames = new Dictionary<string, int>();
            var byArea = new Dictionary<CityAreaId, List<Vector3>>();
            for (int i = 0; i < tri.indices.Length; i += 3)
            {
                var c = (tri.vertices[tri.indices[i]] + tri.vertices[tri.indices[i + 1]] + tri.vertices[tri.indices[i + 2]]) / 3f;
                foreach (var id in Areas) if (CityWorldLayout.Contains(CityWorldLayout.Ground(id), c)) { if (!byArea.TryGetValue(id, out var l)) byArea[id] = l = new List<Vector3>(); l.Add(c); break; }
            }
            void TestPair(Vector3 a, Vector3 b, ref int made)
            {
                if (!NavMesh.SamplePosition(a, out var ha, 1f, NavMesh.AllAreas) || !NavMesh.SamplePosition(b, out var hb, 1f, NavMesh.AllAreas)) return;
                if (!NavMesh.CalculatePath(ha.position, hb.position, NavMesh.AllAreas, path)) return;
                paths++; made++; if (path.status != NavMeshPathStatus.PathComplete) partial++;
                bool any = false; var cs = path.corners;
                for (int s = 0; s + 1 < cs.Length; s++)
                    foreach (var bx in boxes)
                        if (SegmentHits(bx, cs[s], cs[s + 1])) { segBad++; any = true; Count(segNames, bx.name); }
                if (any) crossing++;
            }
            foreach (var id in Areas)
            {
                if (!byArea.TryGetValue(id, out var pts) || pts.Count < 2) { lines.Add($"{CityAreaCatalog.Get(id).Code}: no NavMesh triangles in its ground rect"); bad++; continue; }
                int made = 0; for (int k = 0; k < PairsPerArea; k++) TestPair(pts[rng.Next(pts.Count)], pts[rng.Next(pts.Count)], ref made);
            }
            int crossMade = 0;
            foreach (var kv in byArea.Where(x => x.Key != CityAreaId.A1_MarketStreet))
                if (byArea.TryGetValue(CityAreaId.A1_MarketStreet, out var a1)) for (int k = 0; k < CrossPairs; k++) TestPair(a1[rng.Next(a1.Count)], kv.Value[rng.Next(kv.Value.Count)], ref crossMade);
            lines.Add($"Paths: {paths} (partial {partial}; cross-border pairs {crossMade}); paths with a corner segment through a blocker {crossing}; offending segments {segBad}");
            foreach (var kv in segNames.OrderByDescending(x => x.Value).Take(12)) lines.Add($"    segment through {kv.Key}: {kv.Value}");
            bad += segBad;

            // 4) parked cars
            int carsOpen = 0; var openNames = new List<string>();
            foreach (var (id, t, b) in cars)
            {
                bool covered = boxes.Any(x => x.area == id && x.blocker && (Mathf.Abs(x.centre.x - b.center.x) < b.extents.x + 1f && Mathf.Abs(x.centre.z - b.center.z) < b.extents.z + 1f));
                if (!covered) { carsOpen++; if (openNames.Count < 10) openNames.Add(t.name); }
            }
            lines.Add($"Parked cars {cars.Count}: without a Nav Blocker box nearby {carsOpen}" + (openNames.Count > 0 ? " (" + string.Join(", ", openNames) + ")" : "") + $"; NavMeshObstacle components in areas: {obstacles}");
            bad += carsOpen;

            // 5) agent radius
            var settings = NavMesh.GetSettingsByID(0); lines.Add($"Bake agent radius {settings.agentRadius:0.00}, height {settings.agentHeight:0.00}");
            var radiusRows = new List<string>(); int radiusBad = 0;
            foreach (var guid in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets" }))
            {
                var pth = AssetDatabase.GUIDToAssetPath(guid);
                if (!(pth.Contains("Agent") || pth.Contains("Enemy") || pth.Contains("Pedestrian") || pth.Contains("Police") || pth.Contains("Crowd") || pth.Contains("Character"))) continue;
                var go = AssetDatabase.LoadAssetAtPath<GameObject>(pth); var na = go ? go.GetComponentInChildren<NavMeshAgent>(true) : null; if (!na) continue;
                if (na.radius > settings.agentRadius + .01f) { radiusBad++; if (radiusRows.Count < 10) radiusRows.Add($"{Path.GetFileName(pth)} r={na.radius:0.00}"); }
            }
            lines.Add($"Agent prefabs wider than the bake radius: {radiusBad}" + (radiusRows.Count > 0 ? " (" + string.Join(", ", radiusRows) + ")" : ""));
            bad += radiusBad;

            lines.Insert(0, bad == 0 ? "RESULT PASS (0 problems)" : $"RESULT FAIL ({bad} problems)");
            lines.Insert(0, "NAV WALL ALL " + System.DateTime.Now.ToString("yyyy-MM-dd HH:mm") + " (edit mode, A1-A4 open together at their stream offsets)");
            lines.Add("FIX GUIDE: wrong offset -> stream-layout:apply then re-bake; tris/segments in a Nav Blocker -> raise bake agent radius or add a carving NavMeshObstacle on that fence; parked car without box -> rebuild Nav Blockers (BuildAll) then re-bake; wide prefab -> lower NavMeshAgent.radius to the bake radius.");
            Directory.CreateDirectory("Artifacts/NewCity"); File.WriteAllLines(Report, lines);
            Debug.Log("[NavWallAll] " + lines[1] + " -> " + Report);
        }

        static void Count(Dictionary<string, int> d, string k) { d.TryGetValue(k, out var n); d[k] = n + 1; }
        static Vector3 Abs(Vector3 v) => new Vector3(Mathf.Abs(v.x), Mathf.Abs(v.y), Mathf.Abs(v.z));

        static string InsideName(List<Box> boxes, Vector3 p)
        {
            for (int i = 0; i < boxes.Count; i++)
            {
                var l = boxes[i].toLocal.MultiplyPoint3x4(p); var h = boxes[i].half;
                if (Mathf.Abs(l.x) < h.x && Mathf.Abs(l.z) < h.z && Mathf.Abs(l.y) < h.y) return boxes[i].name;
            }
            return null;
        }

        /// <summary>Slab test of the segment (ground plane, at walking height) against the box; true when any part is inside.</summary>
        static bool SegmentHits(Box bx, Vector3 a, Vector3 b)
        {
            var la = bx.toLocal.MultiplyPoint3x4(a + Vector3.up * .3f); var lb = bx.toLocal.MultiplyPoint3x4(b + Vector3.up * .3f);
            float t0 = 0, t1 = 1;
            for (int ax = 0; ax < 3; ax++)
            {
                float o = la[ax], d = lb[ax] - la[ax], h = bx.half[ax];
                if (Mathf.Abs(d) < 1e-6f) { if (Mathf.Abs(o) >= h) return false; continue; }
                float ta = (-h - o) / d, tb = (h - o) / d; if (ta > tb) { var s = ta; ta = tb; tb = s; }
                t0 = Mathf.Max(t0, ta); t1 = Mathf.Min(t1, tb); if (t0 > t1) return false;
            }
            return true;
        }
    }
}
