#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace HooliganManager.NewCity.EditorTools
{
    /// <summary>
    /// 25 Dec: the backdrop ring (rows of houses 44 m deep around every area, hidden where a neighbour area touches) had also been merged into "Combined static", so
    /// at every seam the fake houses of one area stood on the streets of the next one: people behind walls that belong to nobody, a yard full of roofs.
    /// <c>seam-clean:report</c> counts the triangles that stick out of the area by more than <see cref="Margin"/>; <c>seam-clean:strip</c> takes them out of the combined meshes
    /// on every side where a neighbour touches (other sides keep them). Report: Artifacts/NewCity/seam-clean.txt.
    /// </summary>
    public static class NewCitySeamClean
    {
        const float Margin = 1.5f;
        public static bool Handles(string c) => c.StartsWith("seam-clean:");

        public static void Run(string command)
        {
            bool strip = command.EndsWith("strip"); var sb = new StringBuilder("SEAM CLEAN " + command + "\n");
            foreach (var e in CityAreaCatalog.All)
            {
                if (!CityWorldLayout.Streamed(e.Id)) continue;
                string path = Path.GetDirectoryName(e.ScenePath).Replace('\\', '/') + "/" + e.VisualScene + ".unity"; if (!File.Exists(path)) { sb.AppendLine(e.Id + ": no " + path); continue; }
                var g = CityWorldLayout.Ground(e.Id); var others = CityAreaCatalog.All.Where(o => o.Id != e.Id && CityWorldLayout.Streamed(o.Id)).Select(o => CityWorldLayout.Ground(o.Id)).ToList(); var side = new bool[4];   // E W N S touched by a neighbour
                foreach (var o in CityAreaCatalog.All) if (o.Id != e.Id && CityWorldLayout.Streamed(o.Id) && CityWorldLayout.Touch(g, CityWorldLayout.Ground(o.Id), out _, out _, out var n)) side[n.x > .5f ? 0 : n.x < -.5f ? 1 : n.y > .5f ? 2 : 3] = true;
                var was = UnityEngine.SceneManagement.SceneManager.GetSceneByPath(path); bool open = was.isLoaded; var scene = open ? was : EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
                try
                {
                    var rings = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Transform>(true)).Where(t => t.name.StartsWith("Backdrop ring ") && t.GetComponent<MeshRenderer>()).Select(t => t.name.Substring(14)).ToList();
                    var count = new int[4]; int all = 0, removed = 0; var seen = new HashSet<Mesh>();
                    foreach (var mf in scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<MeshFilter>(true)))
                    {
                        if (!mf.sharedMesh || !Within(mf.transform, "Combined static") || !seen.Add(mf.sharedMesh)) continue;
                        var m = mf.sharedMesh; var v = m.vertices; var l2w = mf.transform.localToWorldMatrix; var outside = new sbyte[v.Length];
                        for (int i = 0; i < v.Length; i++) { var p = l2w.MultiplyPoint3x4(v[i]); outside[i] = (sbyte)(p.x > g.xMax + Margin ? 1 : p.x < g.xMin - Margin ? 2 : p.z > g.yMax + Margin ? 3 : p.z < g.yMin - Margin ? 4 : 0); }
                        bool changed = false; var subs = new List<int[]>();
                        for (int s = 0; s < m.subMeshCount; s++)
                        {
                            var t = m.GetTriangles(s); var keep = new List<int>(t.Length); all += t.Length / 3;
                            for (int i = 0; i < t.Length; i += 3)
                            {
                                sbyte a = outside[t[i]], b = outside[t[i + 1]], c = outside[t[i + 2]]; bool gone = false;
                                if (a > 0 && b > 0 && c > 0) { count[a - 1]++; var mid = l2w.MultiplyPoint3x4((v[t[i]] + v[t[i + 1]] + v[t[i + 2]]) / 3f); gone = side[a - 1] || side[b - 1] || side[c - 1] || others.Any(r => CityWorldLayout.Contains(r, mid)); }
                                if (gone) { removed++; changed = true; } else { keep.Add(t[i]); keep.Add(t[i + 1]); keep.Add(t[i + 2]); }
                            }
                            subs.Add(keep.ToArray());
                        }
                        if (strip && changed) { for (int s = 0; s < subs.Count; s++) m.SetTriangles(subs[s], s, false); m.Optimize(); m.RecalculateBounds(); EditorUtility.SetDirty(m); }
                    }
                    sb.AppendLine($"{e.Id}: ground {g}, neighbours E {side[0]} W {side[1]} N {side[2]} S {side[3]}; ring renderers [{string.Join(" ", rings)}]; combined {all} tris, outside E {count[0]} W {count[1]} N {count[2]} S {count[3]}; {(strip ? "removed" : "to remove")} {removed}");
                }
                finally { if (!open) EditorSceneManager.CloseScene(scene, true); }
            }
            if (strip) AssetDatabase.SaveAssets();
            File.WriteAllText("Artifacts/NewCity/seam-clean.txt", sb.ToString());
        }
        static bool Within(Transform t, string prefix) { for (; t; t = t.parent) if (t.name.StartsWith(prefix)) return true; return false; }
    }
}
#endif
