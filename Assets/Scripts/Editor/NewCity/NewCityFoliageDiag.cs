#if UNITY_EDITOR
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace HooliganManager.NewCity.EditorTools
{
    /// <summary>25 Dec (perf-lane, foliage owner).
    /// foliage-debug:N sets the global _HCFoliageDebug used by HC_FoliagePass: 0 off, 1 atlas albedo unlit, 2 vertex tint, 3 solid green, 4 ambient SH only, 5 world normal, 6 UV.
    /// foliage-mesh: reads every foliage mesh (the Nature prefabs on disk, and every renderer in the loaded scenes that uses a HooliganCity/Foliage material)
    /// and reports vertex layout (attribute formats), colour min/max, normal length min/max and NaN/Inf counts, to Artifacts/NewCity/foliage-mesh.txt:
    /// tells source-mesh garbage (import) from garbage made later (combine / batching / shader).</summary>
    public static class NewCityFoliageDiag
    {
        public static bool Handles(string c) => c.StartsWith("foliage-debug") || c == "foliage-mesh";

        public static void Run(string command)
        {
            if (command == "foliage-mesh") { Mesh(); return; }
            int n = 0; int i = command.IndexOf(':'); if (i > 0) int.TryParse(command.Substring(i + 1), out n);
            Shader.SetGlobalFloat("_HCFoliageDebug", n);
            Debug.Log("[foliage-debug] mode " + n);
            System.IO.Directory.CreateDirectory("Artifacts/NewCity");
            System.IO.File.WriteAllText("Artifacts/NewCity/foliage-debug.txt", "mode " + n + " " + System.DateTime.Now.ToString("HH:mm:ss") + "\n");
        }

        static string Stats(Mesh m)
        {
            var sb = new StringBuilder();
            sb.Append($"verts {m.vertexCount}, readable {m.isReadable}, attrs [");
            sb.Append(string.Join(", ", m.GetVertexAttributes().Select(a => $"{a.attribute}:{a.format}x{a.dimension}s{a.stream}")));
            sb.Append("]");
            try
            {
                var col = m.colors; var nor = m.normals;
                if (col.Length > 0)
                {
                    float lo = float.MaxValue, hi = float.MinValue; int bad = 0; float bLo = 9, bHi = -9;
                    foreach (var c in col) { foreach (float v in new[] { c.r, c.g, c.b, c.a }) { if (float.IsNaN(v) || float.IsInfinity(v)) bad++; else { lo = Mathf.Min(lo, v); hi = Mathf.Max(hi, v); } } bLo = Mathf.Min(bLo, c.b); bHi = Mathf.Max(bHi, c.b); }
                    sb.Append($"; colour min {lo:0.###} max {hi:0.###} (B {bLo:0.###}..{bHi:0.###}), nan/inf {bad}");
                }
                else sb.Append("; NO colour");
                if (nor.Length > 0)
                {
                    float lo = float.MaxValue, hi = float.MinValue; int bad = 0;
                    foreach (var v in nor) { float l = v.magnitude; if (float.IsNaN(l) || float.IsInfinity(l)) bad++; else { lo = Mathf.Min(lo, l); hi = Mathf.Max(hi, l); } }
                    sb.Append($"; normal length {lo:0.###}..{hi:0.###}, nan/inf {bad}");
                }
                else sb.Append("; NO normals");
                var uv = m.uv; if (uv.Length > 0) { var mn = uv[0]; var mx = uv[0]; foreach (var u in uv) { mn = Vector2.Min(mn, u); mx = Vector2.Max(mx, u); } sb.Append($"; uv0 {mn}..{mx}"); }
            }
            catch (System.Exception e) { sb.Append("; stats failed: " + e.Message); }
            return sb.ToString();
        }

        static void Mesh()
        {
            var sb = new StringBuilder("foliage-mesh " + System.DateTime.Now.ToString("HH:mm:ss") + "\n== Nature prefabs on disk\n");
            foreach (var guid in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/NewCity/Art/Prefabs/Nature" }))
            {
                string p = AssetDatabase.GUIDToAssetPath(guid); var go = AssetDatabase.LoadAssetAtPath<GameObject>(p);
                sb.AppendLine(p);
                foreach (var mf in go.GetComponentsInChildren<MeshFilter>(true))
                {
                    if (!mf.sharedMesh) continue;
                    var mr = mf.GetComponent<MeshRenderer>();
                    sb.AppendLine($"  {mf.name} mesh {mf.sharedMesh.name} mats [{(mr ? string.Join(",", mr.sharedMaterials.Select(m => m ? m.name + "/" + (m.shader ? m.shader.name : "?") : "null")) : "")}] {Stats(mf.sharedMesh)}");
                }
            }
            sb.AppendLine("== Models/Nature importers");
            foreach (var guid in AssetDatabase.FindAssets("t:Model", new[] { "Assets/NewCity/Art/Models/Nature" }))
            {
                string p = AssetDatabase.GUIDToAssetPath(guid);
                if (AssetImporter.GetAtPath(p) is ModelImporter mi) sb.AppendLine($"  {System.IO.Path.GetFileName(p)}: meshCompression {mi.meshCompression}, importNormals {mi.importNormals}, importTangents {mi.importTangents}, optimizeVertices {mi.optimizeMeshVertices}, optimizePolygons {mi.optimizeMeshPolygons}, weld {mi.weldVertices}, secondaryUV {mi.generateSecondaryUV}");
            }
            sb.AppendLine("== loaded scenes: renderers with a HooliganCity/Foliage material");
            int shown = 0, total = 0;
            foreach (var r in Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include))
            {
                if (!r.sharedMaterials.Any(m => m && m.shader && m.shader.name == "HooliganCity/Foliage")) continue;
                total++;
                var mf = r.GetComponent<MeshFilter>(); if (!mf || !mf.sharedMesh || shown >= 12) continue;
                shown++;
                sb.AppendLine($"  {r.gameObject.scene.name}/{r.name} static {r.gameObject.isStatic} mesh {mf.sharedMesh.name}: {Stats(mf.sharedMesh)}");
            }
            sb.AppendLine($"  (total foliage renderers in loaded scenes: {total}, first 12 shown)");
            System.IO.Directory.CreateDirectory("Artifacts/NewCity");
            System.IO.File.WriteAllText("Artifacts/NewCity/foliage-mesh.txt", sb.ToString());
            Debug.Log(sb.ToString());
        }
    }
}
#endif
