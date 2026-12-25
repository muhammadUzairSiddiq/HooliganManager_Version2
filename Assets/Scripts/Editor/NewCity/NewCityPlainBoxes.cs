#if UNITY_EDITOR
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>25 Dec: bridge "plain-boxes": opens every area (rules + visual scene, never saved) and lists big visible things a player would read as an unfinished block: a building sized renderer whose
/// material has no picture and no paint name, and a building collider with nothing drawn over it. Report: Artifacts/NewCity/plain-boxes.txt.</summary>
public static class NewCityPlainBoxes
{
    public static void Run()
    {
        var sb = new StringBuilder("PLAIN BOXES " + System.DateTime.Now.ToString("s") + "\nEdit mode, scenes opened and closed without saving.\n");
        foreach (var guid in AssetDatabase.FindAssets("t:Scene NewCity_A", new[] { "Assets/NewCity/Scenes" }))
        {
            var path = AssetDatabase.GUIDToAssetPath(guid); if (path.Contains("_Visual")) continue;
            var visual = path.Replace(".unity", "_Visual.unity");
            var a = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
            var hasV = File.Exists(visual); var v = hasV ? EditorSceneManager.OpenScene(visual, OpenSceneMode.Additive) : default;
            var all = a.GetRootGameObjects().Concat(hasV ? v.GetRootGameObjects() : new GameObject[0]).SelectMany(r => r.GetComponentsInChildren<MeshRenderer>(false)).Where(r => r.enabled).ToArray();
            sb.AppendLine($"\n== {Path.GetFileNameWithoutExtension(path)}  visual {hasV}  renderers {all.Length}");
            foreach (var r in all)
            {
                var s = r.bounds.size; if (s.y < 2.5f || Mathf.Min(s.x, s.z) < 4f || Mathf.Max(s.x, s.z) > 90f) continue;
                var mats = r.sharedMaterials; if (mats.Length == 0) continue;
                bool plain = mats.All(m => !m || !m.GetTexturePropertyNames().Any(n => m.GetTexture(n)));
                var mf = r.GetComponent<MeshFilter>(); int tris = mf && mf.sharedMesh ? (int)(mf.sharedMesh.GetIndexCount(0) / 3) : 0;
                if (plain && tris <= 400 || tris <= 12) sb.AppendLine($"  PLAIN {Full(r.transform)}  at {r.bounds.center:F0} size {s:F0} tris {tris} mats {string.Join(",", mats.Select(m => m ? m.name + "/" + m.shader.name : "none"))}");
            }
            foreach (var c in a.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<BoxCollider>(false)))
            {
                var s = c.bounds.size; if (c.isTrigger || s.y < 3f || Mathf.Min(s.x, s.z) < 5f) continue;
                var b = c.bounds; b.Expand(new Vector3(-2f, 0, -2f));
                var over = all.Where(r => r.bounds.Intersects(b) && r.bounds.size.y > 2f).ToArray();
                if (c.name == "Station Cafe" || over.Length == 0) sb.AppendLine($"  {(over.Length == 0 ? "NOTHING DRAWN" : "covered")} {Full(c.transform)} at {c.bounds.center:F0} size {s:F0}: {string.Join("; ", over.OrderBy(r => r.bounds.size.magnitude).Take(6).Select(r => Full(r.transform) + " " + r.bounds.size.ToString("F0") + " " + (r.sharedMaterial ? r.sharedMaterial.name : "none")))}");
            }
            if (hasV) EditorSceneManager.CloseScene(v, true); EditorSceneManager.CloseScene(a, true);
            EditorUtility.UnloadUnusedAssetsImmediate(true);   // 8 GB PC: one area at a time
        }
        File.WriteAllText("Artifacts/NewCity/plain-boxes.txt", sb.ToString());
    }
    static string Full(Transform t) { var n = t.name; for (var p = t.parent; p; p = p.parent) n = p.name + "/" + n; return n.Length > 110 ? "…" + n.Substring(n.Length - 110) : n; }
}
#endif
