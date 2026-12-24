using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;

namespace HooliganManager.NewCity.EditorTools
{
    /// <summary>
    /// 24 Dec "area-visibility-audit:&lt;A#&gt;" (developer: buildings must never hide gameplay). Edit mode, no Play mode, no save touched.
    /// Opens the area scene (A1-A8) and, for every zoom (near 26 m, default 54 m, far 60 m) of the default CityCameraRig (yaw 45, pitch curve
    /// 44/37/35), puts the camera on each target (focus centred on it, the way a player frames a task) and sends a ray to the target at chest
    /// height (1.0 m). A target is OCCLUDED when the ray meets a building box (the "Buildings" colliders of the area) before it arrives.
    ///   (a) every key point of the area spec (CityPointIds.Expected; crowd routes and camera starts excluded),
    ///   (b) street samples every 5 m on the walkable street/pavement (NavMesh, else the Roads group), grouped in 25 m cells = street segments,
    ///   (c) the forecourt of each key point: 2 rings (8 m, 12 m) of 8 samples on walkable ground.
    /// FAIL when any key point (its centre + forecourt together) is over 20% occluded at any zoom, or any 25 m street segment over 30%.
    /// Also lists buildings higher than 2 floors (6.5 m) within 25 m of a border the area shares with a neighbour (they hide the seam).
    /// Trigger: write "area-visibility-audit:A3" (or "A1,A2", or "all" = A1-A4) into .utmp/areavis-command.txt (own poller).
    /// Output: Artifacts/NewCity/Areas/&lt;A#&gt;/visibility.txt (RESULT line first) and visibility.png (top-down, occluded streets red, no text).
    /// </summary>
    [InitializeOnLoad]
    public static class NewCityAreaVisibilityAudit
    {
        const string Command = ".utmp/areavis-command.txt";
        const float Chest = 1f, KeyLimit = .20f, StreetLimit = .30f, Cell = 25f, Step = 5f, TallHeight = 6.5f, BorderBand = 25f, Px = 2f;
        static readonly float[] Zooms = { 26f, 54f, 60f };
        static readonly string[] ZoomNames = { "near 26 m", "default 54 m", "far 60 m" };

        struct Box { public Matrix4x4 toLocal; public Vector3 half, centre; public Bounds wb; public string name; }
        sealed class Sample { public Vector3 p; public bool[] occ = new bool[3]; public string[] by = new string[3]; public bool valid = true; }

        static NewCityAreaVisibilityAudit() { EditorApplication.update += Tick; }

        static void Tick()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode || !File.Exists(Command)) return;
            string cmd;
            try { cmd = File.ReadAllText(Command).Trim(); File.Delete(Command); } catch (IOException) { return; }
            if (!cmd.StartsWith("area-visibility-audit:")) return;
            try { RunList(cmd.Substring("area-visibility-audit:".Length)); } catch (System.Exception e) { Debug.LogError("[AreaVisibility] " + e); }
        }

        [MenuItem("Hooligan/New City/Area visibility audit (A1-A4)")]
        public static void RunMenu() => RunList("all");

        static void RunList(string arg)
        {
            if (EditorApplication.isPlaying) { Debug.LogWarning("[AreaVisibility] edit mode only"); return; }
            var codes = arg.Trim().ToLowerInvariant() == "all" ? new[] { "A1", "A2", "A3", "A4" } : arg.Split(new[] { ',', ';', ' ' }, System.StringSplitOptions.RemoveEmptyEntries).Select(s => s.Trim().ToUpperInvariant()).ToArray();
            foreach (var code in codes)
            {
                var e = CityAreaCatalog.All.FirstOrDefault(x => x.Code == code);
                if (e.Code != code) { Debug.LogWarning("[AreaVisibility] unknown area " + code); continue; }
                Run(e);
            }
        }

        static float PitchFor(float d)
        {
            var p = CityCameraRig.Design.Pitch; float min = CityCameraRig.Design.Min, def = CityCameraRig.Design.Default, max = CityCameraRig.Design.Max;
            return d <= def ? Mathf.Lerp(p.x, p.y, Mathf.InverseLerp(min, def, d)) : Mathf.Lerp(p.y, p.z, Mathf.InverseLerp(def, max, d));
        }

        static List<Box> Boxes(Transform root, string group)
        {
            var list = new List<Box>();
            foreach (var g in root.GetComponentsInChildren<Transform>(true).Where(t => t.name == group))
                foreach (var bc in g.GetComponentsInChildren<BoxCollider>(true))
                    list.Add(new Box { toLocal = bc.transform.worldToLocalMatrix, half = bc.size * .5f, centre = bc.center, wb = bc.bounds, name = bc.transform.name == group ? bc.name : bc.transform.name });
            return list;
        }

        static bool Inside(List<Box> boxes, Vector3 p)
        {
            foreach (var b in boxes)
            {
                var l = b.toLocal.MultiplyPoint3x4(p) - b.centre;
                if (Mathf.Abs(l.x) <= b.half.x && Mathf.Abs(l.y) <= b.half.y && Mathf.Abs(l.z) <= b.half.z) return true;
            }
            return false;
        }

        /// <summary>Nearest box the segment o to o+d*len enters (slab test in the box's own space); null = clear.</summary>
        static string FirstHit(List<Box> boxes, Vector3 o, Vector3 dir, float len)
        {
            string name = null; float best = len - .05f;
            foreach (var b in boxes)
            {
                var lo = b.toLocal.MultiplyPoint3x4(o) - b.centre; var ld = b.toLocal.MultiplyVector(dir);
                float t0 = 0f, t1 = best; bool ok = true;
                for (int a = 0; a < 3 && ok; a++)
                {
                    float oa = lo[a], da = ld[a], h = b.half[a];
                    if (Mathf.Abs(da) < 1e-7f) { if (Mathf.Abs(oa) > h) ok = false; continue; }
                    float ta = (-h - oa) / da, tb = (h - oa) / da; if (ta > tb) { var s = ta; ta = tb; tb = s; }
                    t0 = Mathf.Max(t0, ta); t1 = Mathf.Min(t1, tb); if (t0 > t1) ok = false;
                }
                if (ok && t0 < best) { best = t0; name = b.name; }
            }
            return name;
        }

        static void Test(List<Box> boxes, Sample s)
        {
            for (int z = 0; z < Zooms.Length; z++)
            {
                var rot = Quaternion.Euler(PitchFor(Zooms[z]), CityCameraRig.Design.Yaw, 0);
                var cam = new Vector3(s.p.x, 0, s.p.z) - rot * Vector3.forward * Zooms[z]; cam.y += s.p.y;
                var tgt = s.p + Vector3.up * Chest; var d = tgt - cam; float len = d.magnitude;
                var hit = FirstHit(boxes, cam, d / len, len);
                s.occ[z] = hit != null; s.by[z] = hit;
            }
        }

        static float Pct(IEnumerable<Sample> set, int zoom) { var v = set.Where(s => s.valid).ToList(); return v.Count == 0 ? 0f : v.Count(s => s.occ[zoom]) / (float)v.Count; }

        static void Run(CityAreaCatalog.Entry e)
        {
            if (!File.Exists(e.ScenePath)) { Write(e.Code, "RESULT FAIL area-visibility-audit " + e.Code + ": scene missing " + e.ScenePath + "\n"); return; }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var scene = EditorSceneManager.OpenScene(e.ScenePath, OpenSceneMode.Single);
            CityArea area = null; foreach (var r in scene.GetRootGameObjects()) { area = r.GetComponentInChildren<CityArea>(true); if (area) break; }
            if (!area) { Write(e.Code, "RESULT FAIL area-visibility-audit " + e.Code + ": no CityArea in the scene\n"); return; }
            var ground = area.GroundRect; var rootT = area.transform;
            var buildings = Boxes(rootT, "Buildings"); var blockers = buildings.Concat(Boxes(rootT, "Fences")).Concat(Boxes(rootT, "Props")).ToList();
            bool hasNav = NavMesh.CalculateTriangulation().vertices.Length > 0;
            var roads = rootT.GetComponentsInChildren<Transform>(true).Where(t => t.name == "Roads").SelectMany(t => t.GetComponentsInChildren<Renderer>(true)).Select(r => r.bounds).ToList();

            bool Walkable(Vector3 p)
            {
                if (Inside(blockers, p + Vector3.up * .5f)) return false;
                if (hasNav) return NavMesh.SamplePosition(p, out var h, .7f, NavMesh.AllAreas) && (new Vector2(h.position.x - p.x, h.position.z - p.z)).sqrMagnitude < .5f;
                foreach (var b in roads) if (p.x >= b.min.x && p.x <= b.max.x && p.z >= b.min.z && p.z <= b.max.z) return true;
                return false;
            }

            // (a)+(c) key points and their forecourts
            var specs = CityPointIds.Expected(e.Id).Where(s => s.Type != CityPointType.CrowdRoute && s.Type != CityPointType.CameraStart).ToList();
            var pts = rootT.GetComponentsInChildren<CityPoint>(true).GroupBy(p => p.Id).ToDictionary(g => g.Key, g => g.First());
            var keyRows = new List<(string id, CityPointType type, Sample centre, List<Sample> court)>(); var missing = new List<string>();
            foreach (var sp in specs)
            {
                if (!pts.TryGetValue(sp.Id, out var cp)) { missing.Add(sp.Id); continue; }
                var c = new Sample { p = cp.Position }; var court = new List<Sample>();
                foreach (float r in new[] { 8f, 12f })
                    for (int k = 0; k < 8; k++)
                    {
                        float a = k * Mathf.PI * .25f + (r > 10f ? Mathf.PI * .125f : 0f);
                        var p = cp.Position + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * r;
                        court.Add(new Sample { p = p, valid = Walkable(p) });
                    }
                c.valid = !Inside(buildings, c.p + Vector3.up * .5f);
                Test(buildings, c); foreach (var s in court) if (s.valid) Test(buildings, s);
                keyRows.Add((sp.Id, sp.Type, c, court));
            }

            // (b) street samples
            var streets = new List<Sample>();
            for (float x = ground.xMin + Step * .5f; x < ground.xMax; x += Step)
                for (float z = ground.yMin + Step * .5f; z < ground.yMax; z += Step)
                {
                    var p = new Vector3(x, rootT.position.y, z);
                    if (hasNav && NavMesh.SamplePosition(p, out var h, 1.5f, NavMesh.AllAreas)) p = h.position;
                    if (!Walkable(p)) continue;
                    var s = new Sample { p = p }; Test(buildings, s); streets.Add(s);
                }
            int cx = Mathf.CeilToInt(ground.width / Cell), cz = Mathf.CeilToInt(ground.height / Cell);
            var cells = new List<Sample>[cx * cz]; foreach (var s in streets) { int i = Mathf.Clamp((int)((s.p.x - ground.xMin) / Cell), 0, cx - 1) + cx * Mathf.Clamp((int)((s.p.z - ground.yMin) / Cell), 0, cz - 1); (cells[i] ?? (cells[i] = new List<Sample>())).Add(s); }

            // verdicts
            var sb = new StringBuilder(); int keyFail = 0, streetFail = 0;
            var keyLines = new List<string>(); var badKeys = new HashSet<string>();
            foreach (var row in keyRows)
            {
                var all = new List<Sample> { row.centre }; all.AddRange(row.court);
                var per = Enumerable.Range(0, 3).Select(z => Pct(all, z)).ToArray(); float worst = per.Max();
                var by = all.Where(s => s.valid).SelectMany(s => Enumerable.Range(0, 3).Where(z => s.occ[z]).Select(z => s.by[z])).GroupBy(n => n).OrderByDescending(g => g.Count()).Take(3).Select(g => g.Key + " x" + g.Count());
                bool fail = worst > KeyLimit; if (fail) { keyFail++; badKeys.Add(row.id); }
                keyLines.Add($"  {row.id,-34} {row.type,-12} near {per[0] * 100:0}%  default {per[1] * 100:0}%  far {per[2] * 100:0}%  centre {(row.centre.valid ? (row.centre.occ[1] ? "HIDDEN" : "visible") : "inside a building")}{(fail ? "   <-- FAIL" : "")}{(by.Any() ? "   hidden by: " + string.Join(", ", by) : "")}");
            }
            var cellLines = new List<string>(); var badCells = new HashSet<int>();
            for (int i = 0; i < cells.Length; i++)
            {
                if (cells[i] == null || cells[i].Count < 3) continue;
                var per = Enumerable.Range(0, 3).Select(z => Pct(cells[i], z)).ToArray(); float worst = per.Max();
                if (worst <= StreetLimit) continue;
                streetFail++; badCells.Add(i);
                var by = cells[i].SelectMany(s => Enumerable.Range(0, 3).Where(z => s.occ[z]).Select(z => s.by[z])).GroupBy(n => n).OrderByDescending(g => g.Count()).Take(3).Select(g => g.Key + " x" + g.Count());
                float x0 = ground.xMin + (i % cx) * Cell, z0 = ground.yMin + (i / cx) * Cell;
                cellLines.Add($"  street segment x {x0:0}..{x0 + Cell:0}, z {z0:0}..{z0 + Cell:0}: near {per[0] * 100:0}%  default {per[1] * 100:0}%  far {per[2] * 100:0}%   <-- FAIL   hidden by: {string.Join(", ", by)}");
            }

            // tall buildings near a shared border (planned world rects give the sides; shifted onto where this scene actually sits)
            var tall = new List<string>(); var planned = CityWorldLayout.Ground(e.Id); var shift = ground.center - planned.center;
            foreach (var other in CityAreaCatalog.All)
            {
                if (other.Id == e.Id) continue;
                if (!CityWorldLayout.Touch(planned, CityWorldLayout.Ground(other.Id), out var f, out var t, out var n)) continue;
                var a0 = f + shift; var a1 = t + shift;
                foreach (var b in buildings)
                {
                    float h = b.wb.size.y; if (h <= TallHeight) continue;
                    var c2 = new Vector2(b.wb.center.x, b.wb.center.z); var ext = new Vector2(b.wb.extents.x, b.wb.extents.z);
                    float dist = Mathf.Abs(n.x) > .5f ? Mathf.Max(0f, Mathf.Abs(c2.x - a0.x) - ext.x) : Mathf.Max(0f, Mathf.Abs(c2.y - a0.y) - ext.y);
                    float lo = Mathf.Min(a0.x, a1.x) - ext.x, hi = Mathf.Max(a0.x, a1.x) + ext.x, zl = Mathf.Min(a0.y, a1.y) - ext.y, zh = Mathf.Max(a0.y, a1.y) + ext.y;
                    bool along = Mathf.Abs(n.x) > .5f ? c2.y >= zl && c2.y <= zh : c2.x >= lo && c2.x <= hi;
                    if (along && dist <= BorderBand) tall.Add($"  {b.name}  {h:0.0} m ({h / 3f:0.0} floors) {dist:0} m from the {other.Code} border");
                }
            }

            bool pass = keyFail == 0 && streetFail == 0;
            sb.AppendLine($"{(pass ? "RESULT PASS" : "RESULT FAIL")} area-visibility-audit {e.Code}: key points over {KeyLimit * 100:0}% hidden {keyFail}/{keyRows.Count}, street segments over {StreetLimit * 100:0}% hidden {streetFail}, tall buildings by a border {tall.Count} ({System.DateTime.Now:s})");
            sb.AppendLine($"Camera: CityCameraRig yaw {CityCameraRig.Design.Yaw:0}, pitch {PitchFor(Zooms[0]):0.0}/{PitchFor(Zooms[1]):0.0}/{PitchFor(Zooms[2]):0.0} at {Zooms[0]:0}/{Zooms[1]:0}/{Zooms[2]:0} m, focus centred on each target, ray to 1.0 m above ground; occluders = {buildings.Count} building boxes. Walkable source: {(hasNav ? "NavMesh" : "Roads group (no NavMesh in this scene)")}, {streets.Count} street samples at {Step:0} m, 25 m segments.");
            sb.AppendLine($"Rules (areas-lane design to pass): every key point and its 8-12 m forecourt at most 20% hidden at near/default/far zoom; every 25 m street segment at most 30% hidden; no building over {TallHeight:0.0} m (2 floors) within {BorderBand:0} m of a shared border.");
            if (!hasNav && roads.Count == 0) sb.AppendLine("WARNING: no NavMesh and no Roads renderers: street samples are empty, only key points were tested.");
            sb.AppendLine(); sb.AppendLine("KEY POINTS (centre + 16 forecourt samples, % hidden per zoom)"); foreach (var l in keyLines) sb.AppendLine(l);
            if (missing.Count > 0) { sb.AppendLine(); sb.AppendLine("SPEC POINTS NOT IN THE SCENE (not judged): " + string.Join(", ", missing)); }
            sb.AppendLine(); sb.AppendLine("STREET SEGMENTS OVER LIMIT"); if (cellLines.Count == 0) sb.AppendLine("  none"); foreach (var l in cellLines) sb.AppendLine(l);
            sb.AppendLine(); sb.AppendLine("BUILDINGS OVER 2 FLOORS WITHIN 25 m OF A SHARED BORDER"); if (tall.Count == 0) sb.AppendLine("  none"); foreach (var l in tall.Distinct()) sb.AppendLine(l);
            Write(e.Code, sb.ToString());

            // overlay: top-down, 2 px per metre, no text
            int w = Mathf.CeilToInt(ground.width * Px), hgt = Mathf.CeilToInt(ground.height * Px);
            var tex = new Texture2D(w, hgt, TextureFormat.RGBA32, false); var px = new Color32[w * hgt]; var bg = new Color32(24, 28, 34, 255);
            for (int i = 0; i < px.Length; i++) px[i] = bg;
            void Dot(Vector3 p, int r, Color32 c)
            {
                int ix = (int)((p.x - ground.xMin) * Px), iz = (int)((p.z - ground.yMin) * Px);
                for (int dx = -r; dx <= r; dx++) for (int dz = -r; dz <= r; dz++)
                    { if (dx * dx + dz * dz > r * r) continue; int X = ix + dx, Z = iz + dz; if (X >= 0 && X < w && Z >= 0 && Z < hgt) px[Z * w + X] = c; }
            }
            foreach (var b in buildings)
            {
                int x0 = Mathf.Max(0, (int)((b.wb.min.x - ground.xMin) * Px)), x1 = Mathf.Min(w - 1, (int)((b.wb.max.x - ground.xMin) * Px));
                int z0 = Mathf.Max(0, (int)((b.wb.min.z - ground.yMin) * Px)), z1 = Mathf.Min(hgt - 1, (int)((b.wb.max.z - ground.yMin) * Px));
                var col = b.wb.size.y > TallHeight ? new Color32(150, 120, 200, 255) : new Color32(90, 96, 104, 255);
                for (int z = z0; z <= z1; z++) for (int x = x0; x <= x1; x++) px[z * w + x] = col;
            }
            foreach (var s in streets) Dot(s.p, 2, s.occ[1] ? new Color32(230, 50, 50, 255) : new Color32(70, 190, 100, 255));
            foreach (var i in badCells) { float x0 = ground.xMin + (i % cx) * Cell, z0 = ground.yMin + (i / cx) * Cell; for (float t = 0; t <= Cell; t += .5f) { Dot(new Vector3(x0 + t, 0, z0), 0, new Color32(255, 200, 0, 255)); Dot(new Vector3(x0 + t, 0, z0 + Cell), 0, new Color32(255, 200, 0, 255)); Dot(new Vector3(x0, 0, z0 + t), 0, new Color32(255, 200, 0, 255)); Dot(new Vector3(x0 + Cell, 0, z0 + t), 0, new Color32(255, 200, 0, 255)); } }
            foreach (var row in keyRows) { foreach (var s in row.court) if (s.valid) Dot(s.p, 1, s.occ[1] ? new Color32(255, 140, 140, 255) : new Color32(140, 200, 255, 255)); Dot(row.centre.p, 5, badKeys.Contains(row.id) ? new Color32(255, 220, 0, 255) : new Color32(60, 140, 255, 255)); }
            tex.SetPixels32(px); tex.Apply();
            File.WriteAllBytes($"Artifacts/NewCity/Areas/{e.Code}/visibility.png", tex.EncodeToPNG()); Object.DestroyImmediate(tex);
            Debug.Log($"[AreaVisibility] {e.Code} {(pass ? "PASS" : "FAIL")}: keys {keyFail}/{keyRows.Count}, street segments {streetFail}, tall {tall.Count}");
        }

        static void Write(string code, string text)
        {
            Directory.CreateDirectory($"Artifacts/NewCity/Areas/{code}");
            File.WriteAllText($"Artifacts/NewCity/Areas/{code}/visibility.txt", text);
        }
    }
}
