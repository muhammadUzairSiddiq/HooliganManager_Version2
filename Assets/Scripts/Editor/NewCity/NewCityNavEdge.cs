#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;

namespace HooliganManager.NewCity.EditorTools
{
    /// <summary>
    /// 25 Dec: bridge "nav-edge:all" (or :A2). Edit mode. Walks the wall line of every solid in a 0.25 m grid and lists where the baked NavMesh
    /// reaches into it, so a person who follows the mesh stands in the wall. "nav-rebake:A2" bakes the area again with the blockers and reports before / after.
    /// Report Artifacts/NewCity/nav-edge.txt. No save touched.
    /// </summary>
    public static class NewCityNavEdge
    {
        const string Report = "Artifacts/NewCity/nav-edge.txt";
        public static bool Handles(string c) => c.StartsWith("nav-edge:") || c.StartsWith("nav-rebake:");

        public static void Run(string command)
        {
            if (EditorApplication.isPlaying) throw new InvalidOperationException("stop Play first");
            string who = command.Substring(command.IndexOf(':') + 1); bool bake = command.StartsWith("nav-rebake:");
            var o = new List<string> { command + "  " + DateTime.Now.ToString("s") };
            foreach (CityAreaId id in ((CityAreaId[])Enum.GetValues(typeof(CityAreaId))).Where(x => x != CityAreaId.None))
            {
                var e = CityAreaCatalog.Get(id); if (e.Scene == null || !File.Exists(e.ScenePath) || who != "all" && e.Code != who) continue;
                var scene = EditorSceneManager.OpenScene(e.ScenePath, OpenSceneMode.Single);
                var area = scene.GetRootGameObjects().Select(g => g.GetComponent<CityArea>()).FirstOrDefault(a => a); if (!area) { o.Add(e.Code + ": no area"); continue; }
                o.Add($"{e.Code} root at {area.transform.position}  {Measure(area.transform, o)}");
                for (float z = -121.2f; z <= -119.9f; z += .2f) { string row = $"    z {z:0.0}: "; for (float x = 148.6f; x <= 153.4f; x += .2f) row += NavMesh.SamplePosition(new Vector3(x, .1f, z), out var hh, .3f, NavMesh.AllAreas) && Mathf.Abs(hh.position.x - x) + Mathf.Abs(hh.position.z - z) < .03f ? "o" : "."; o.Add(row + "  (x 148.6 .. 153.4)"); }
                if (!bake) continue;
                var surface = area.GetComponent<NavMeshSurface>(); var old = surface.navMeshData; string path = AssetDatabase.GetAssetPath(old);
                o.Add($"  data {path} at {old.position}, voxel {surface.voxelSize} override {surface.overrideVoxelSize}, tris {NavMesh.CalculateTriangulation().indices.Length / 3}");
                var boxes = area.transform.Find("Nav Blockers")?.GetComponentsInChildren<BoxCollider>(true) ?? new BoxCollider[0];
                foreach (var b in boxes) b.enabled = true; Physics.SyncTransforms();
                surface.BuildNavMesh(); foreach (var b in boxes) b.enabled = false;
                if (surface.navMeshData != old) { EditorUtility.CopySerialized(surface.navMeshData, old); surface.RemoveData(); surface.navMeshData = old; surface.AddData(); }
                EditorUtility.SetDirty(old); AssetDatabase.SaveAssets();
                o.Add($"  after: tris {NavMesh.CalculateTriangulation().indices.Length / 3}  {Measure(area.transform, o)}  scene dirty {scene.isDirty}");
            }
            File.WriteAllLines(Report, o);
        }

        static string Measure(Transform root, List<string> o)
        {
            var worst = new Dictionary<string, (int n, float deep, Vector3 at)>(); int bad = 0;
            foreach (var s in NavIntegrity.Solids(root))
            {
                var m = s.toLocal.inverse; float sx = m.GetColumn(0).magnitude, sz = m.GetColumn(2).magnitude, wx = s.local.extents.x * sx, wz = s.local.extents.z * sz;
                if (m.MultiplyPoint3x4(s.local.min).y > 1.2f) continue;
                for (float x = -wx; x <= wx; x += .25f)
                    for (float z = -wz; z <= wz; z += .25f)
                    {
                        var p = m.MultiplyPoint3x4(new Vector3(s.local.center.x + x / sx, s.local.center.y, s.local.center.z + z / sz)); p.y = .1f;
                        if (!NavMesh.SamplePosition(p, out var h, .3f, NavMesh.AllAreas) || (h.position.x - p.x) * (h.position.x - p.x) + (h.position.z - p.z) * (h.position.z - p.z) > .0025f) continue;
                        bad++; float deep = Mathf.Min(wx - Mathf.Abs(x), wz - Mathf.Abs(z)); worst.TryGetValue(s.name, out var w); worst[s.name] = (w.n + 1, Mathf.Max(w.deep, deep), deep >= w.deep ? p : w.at);
                    }
            }
            foreach (var k in worst.OrderByDescending(k => k.Value.deep).Take(12)) o.Add($"    {k.Key}: {k.Value.n} spots, deepest {k.Value.deep:0.00} m at {k.Value.at}");
            return $"mesh inside solids: {bad} spots in {worst.Count} kinds";
        }
    }
}
#endif
