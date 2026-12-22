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
    /// 22 Dec (developer: "characters walk through houses and walls"). Bridge "nav-walls": for each area scene A1-A4, opened
    /// in edit mode with its baked NavMesh, counts:
    /// (a) NavMesh triangles whose centre lies inside a building/fence/prop blocker box (walkable interiors), and
    /// (b) path points inside blocker boxes over many random NavMesh paths (every corner-to-corner segment sampled every 0.25 m).
    /// Target 0 and 0. Report: Artifacts/NewCity/nav-walls.txt. Edit mode only, no Play mode, no save touched.
    /// </summary>
    public static class NewCityNavWallCheck
    {
        const string Report = "Artifacts/NewCity/nav-walls.txt";
        const float Inset = .2f;    // ignore grazing contact at a wall face (the bake keeps 0.5 m agent radius off walls)
        const int Pairs = 400;

        struct Box { public Matrix4x4 toLocal; public Vector3 c, half; public string name; }

        public static void Run()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var lines = new List<string> { "NAV WALL CHECK " + System.DateTime.Now.ToString("yyyy-MM-dd HH:mm") + " (edit mode, baked NavMesh per area; target 0 inside)" };
            int totalBad = 0;
            foreach (var id in new[] { CityAreaId.A1_MarketStreet, CityAreaId.A2_StadiumQuarter, CityAreaId.A3_CivicSquare, CityAreaId.A4_RailwayStationYard })
            {
                var entry = CityAreaCatalog.Get(id);
                if (!File.Exists(entry.ScenePath)) { lines.Add($"{entry.Code}: scene missing {entry.ScenePath}"); continue; }
                var scene = EditorSceneManager.OpenScene(entry.ScenePath, OpenSceneMode.Single);
                var boxes = new List<Box>();
                foreach (var root in scene.GetRootGameObjects())
                    foreach (var group in new[] { "Buildings", "Fences", "Nav Blockers" })
                        foreach (var t in root.GetComponentsInChildren<Transform>(true).Where(x => x.name == group))
                            foreach (var bc in t.GetComponentsInChildren<BoxCollider>(true))
                            {
                                var raw = Vector3.Scale(bc.size, Abs(bc.transform.lossyScale)) * .5f; var half = Vector3.Max(raw - Vector3.one * Inset, raw * .6f);   // thin fences keep 60%
                                if (half.x <= 0 || half.z <= 0) continue;
                                if (bc.transform.TransformPoint(bc.center).y - raw.y > 1.2f) continue;   // overhead pieces (gate signs) stand over walkable ground
                                var m = Matrix4x4.TRS(bc.transform.TransformPoint(bc.center), bc.transform.rotation, Vector3.one).inverse;
                                boxes.Add(new Box { toLocal = m, c = Vector3.zero, half = new Vector3(half.x, Mathf.Max(half.y, 50f), half.z), name = group + "/" + bc.name });
                            }
                var tri = NavMesh.CalculateTriangulation();
                int triIn = 0; var triNames = new Dictionary<string, int>();
                for (int i = 0; i + 2 < tri.indices.Length; i += 3)
                {
                    var c = (tri.vertices[tri.indices[i]] + tri.vertices[tri.indices[i + 1]] + tri.vertices[tri.indices[i + 2]]) / 3f;
                    var hit = Inside(boxes, c); if (hit == null) continue;
                    triIn++; triNames[hit] = triNames.TryGetValue(hit, out var k) ? k + 1 : 1;
                }
                var rng = new System.Random(1234 + (int)id);
                int paths = 0, partial = 0, pointsIn = 0, pathsIn = 0; var pathNames = new Dictionary<string, int>();
                var path = new NavMeshPath();
                for (int p = 0; p < Pairs && tri.vertices.Length > 0; p++)
                {
                    var a = tri.vertices[rng.Next(tri.vertices.Length)]; var b = tri.vertices[rng.Next(tri.vertices.Length)];
                    if (!NavMesh.SamplePosition(a, out var ha, 1f, NavMesh.AllAreas) || !NavMesh.SamplePosition(b, out var hb, 1f, NavMesh.AllAreas)) continue;
                    if (!NavMesh.CalculatePath(ha.position, hb.position, NavMesh.AllAreas, path)) continue;
                    paths++; if (path.status != NavMeshPathStatus.PathComplete) partial++;
                    bool any = false; var cs = path.corners;
                    for (int s = 0; s + 1 < cs.Length; s++)
                    {
                        float len = Vector3.Distance(cs[s], cs[s + 1]); int steps = Mathf.Max(1, Mathf.CeilToInt(len / .25f));
                        for (int q = 0; q <= steps; q++)
                        {
                            var hit = Inside(boxes, Vector3.Lerp(cs[s], cs[s + 1], q / (float)steps)); if (hit == null) continue;
                            pointsIn++; any = true; pathNames[hit] = pathNames.TryGetValue(hit, out var k) ? k + 1 : 1;
                        }
                    }
                    if (any) pathsIn++;
                }
                totalBad += triIn + pointsIn;
                lines.Add($"{entry.Code}: blockers {boxes.Count}; navmesh tris {tri.indices.Length / 3}, inside blockers {triIn}; paths {paths} (partial {partial}), paths through blockers {pathsIn}, path points inside {pointsIn}");
                foreach (var kv in triNames.OrderByDescending(x => x.Value).Take(8)) lines.Add($"    tri in {kv.Key}: {kv.Value}");
                foreach (var kv in pathNames.OrderByDescending(x => x.Value).Take(8)) lines.Add($"    path in {kv.Key}: {kv.Value}");
                // (c) ambient crowd walkers: they move on straight lines (a -> b, plus a side offset), not on the NavMesh
                int walkPts = 0, walkIn = 0, walkOff = 0, linesBad = 0; var walkNames = new List<string>(); int fitPts = 0, fitIn = 0, fitOff = 0, fitHidden = 0, fitLines = 0; float keptLen = 0, rawLen = 0;
                foreach (var crowd in Object.FindObjectsByType<CityCrowd>(FindObjectsInactive.Include))
                    foreach (var g in crowd.groups)
                    {
                        if (!g.walk || !g.line) continue;
                        var dir = g.b - g.a; dir.y = 0; float len = dir.magnitude; if (len < 2f) continue; dir /= len;
                        var side = Vector3.Cross(Vector3.up, dir); int bad = 0;
                        foreach (float lat in new[] { 0f, .25f + g.spread, -(.25f + g.spread) })
                            for (float t = 0; t <= len; t += .5f)
                            {
                                var p = g.a + dir * t + side * lat; walkPts++;
                                if (Inside(boxes, p) != null) { walkIn++; bad++; }
                                else if (!NavMesh.SamplePosition(p, out _, .35f, NavMesh.AllAreas)) { walkOff++; bad++; }
                            }
                        if (bad > 0) { linesBad++; walkNames.Add($"{g.name} ({bad})"); }
                        // the runtime fit (CityCrowd.FitTrack), at the widest keep-left offset
                        float lw = .25f + g.spread; fitLines++; rawLen += len;
                        if (!CityCrowd.FitTrack(g.a, dir, side, ref lw, len, out float s0, out float s1)) { fitHidden++; continue; }
                        keptLen += s1 - s0;
                        foreach (float lat in new[] { lw, -lw, lw * .3f, -lw * .3f })
                            for (float t = s0; t <= s1; t += .25f)
                            {
                                var p = g.a + dir * t + side * lat; fitPts++;
                                if (Inside(boxes, p) != null) fitIn++; else if (!NavMesh.SamplePosition(p, out _, .55f, NavMesh.AllAreas)) fitOff++;
                            }
                    }
                totalBad += fitIn;   // the fitted tracks are what the game draws
                lines.Add($"{entry.Code} crowd walkers: line points {walkPts}, inside blockers {walkIn}, off the NavMesh {walkOff}; lines with problems {linesBad}" + (walkNames.Count > 0 ? ": " + string.Join(", ", walkNames.Take(6)) : ""));
                lines.Add($"{entry.Code} crowd walkers AFTER runtime fit: points {fitPts}, inside blockers {fitIn}, off the NavMesh (0.5 m) {fitOff}; lines {fitLines}, fully hidden {fitHidden}; track length kept {keptLen:0} of {rawLen:0} m");
            }
            lines.Insert(1, totalBad == 0 ? "RESULT PASS (0 inside)" : $"RESULT FAIL ({totalBad} inside)");
            Directory.CreateDirectory("Artifacts/NewCity");
            File.WriteAllLines(Report, lines);
            Debug.Log("[NavWalls] " + lines[1] + " -> " + Report);
        }

        static Vector3 Abs(Vector3 v) => new Vector3(Mathf.Abs(v.x), Mathf.Abs(v.y), Mathf.Abs(v.z));

        static string Inside(List<Box> boxes, Vector3 p)
        {
            for (int i = 0; i < boxes.Count; i++)
            {
                var l = boxes[i].toLocal.MultiplyPoint3x4(p); var h = boxes[i].half;
                if (Mathf.Abs(l.x) < h.x && Mathf.Abs(l.z) < h.z && Mathf.Abs(l.y) < h.y) return boxes[i].name;
            }
            return null;
        }
    }
}
