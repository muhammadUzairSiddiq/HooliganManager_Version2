#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using HooliganManager.NewCity;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace HooliganManager.NewCity.EditorTools
{
    /// <summary>
    /// 23 Dec seamless city (perf-lane). Bridge commands:
    ///   stream-layout          report only: per area scene current ground rect vs target (CityWorldLayout), ring split state, nav asset
    ///   stream-layout:apply    moves A1..A4 to their world offsets (all root objects), shifts the serialized world vectors (groundRect,
    ///                          CityCrowd groups, CityTraffic lanes), splits the backdrop ring into E/W/N/S meshes, rebakes each NavMesh
    ///                          (same asset, in place), saves the scenes. Run once; running again is a no-op (delta 0).
    /// Edit mode only. Afterwards: re-run the static-batching / occlusion bakes if they are used, and the wp9 checks.
    /// </summary>
    public static class NewCityStreamingLayout
    {
        public static bool Handles(string c) => c.StartsWith("stream-layout");

        public static void Run(string command)
        {
            if (EditorApplication.isPlaying) { Debug.LogError("[stream-layout] edit mode only"); return; }
            bool apply = command.EndsWith(":apply");
            var sb = new StringBuilder("stream-layout " + (apply ? "APPLY" : "report") + System.DateTime.Now.ToString(" HH:mm") + "\n");
            string persistent = SceneManager.GetActiveScene().path;
            if (apply && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            foreach (var e in CityAreaCatalog.All)
            {
                if (float.IsNaN(CityWorldLayout.Planned(e.Id).x)) continue;   // 24 Dec: planned, so A5-A8 can be placed before they go live
                try { Area(e, apply, sb); }
                catch (System.Exception ex) { sb.AppendLine("  " + e.Code + " ERROR " + ex.Message); Debug.LogException(ex); }
            }
            if (!string.IsNullOrEmpty(persistent) && File.Exists(persistent)) EditorSceneManager.OpenScene(persistent, OpenSceneMode.Single);
            Directory.CreateDirectory("Artifacts/NewCity");
            File.WriteAllText("Artifacts/NewCity/stream-layout.txt", sb.ToString());
            Debug.Log(sb.ToString());
        }

        static void Area(CityAreaCatalog.Entry e, bool apply, StringBuilder sb)
        {
            if (!File.Exists(e.ScenePath)) { sb.AppendLine("  " + e.Code + " scene missing " + e.ScenePath); return; }
            var scene = EditorSceneManager.OpenScene(e.ScenePath, OpenSceneMode.Single);
            var area = scene.GetRootGameObjects().Select(r => r.GetComponentInChildren<CityArea>(true)).FirstOrDefault(a => a);
            if (!area) { sb.AppendLine("  " + e.Code + " no CityArea"); return; }
            var target = CityWorldLayout.Ground(e.Id);
            var cur = area.GroundRect;
            var delta = new Vector3(target.center.x - cur.center.x, 0, target.center.y - cur.center.y);
            bool ring = area.transform.Find("Backdrop ring (visual only)/Backdrop ring E");
            sb.AppendLine($"  {e.Code} ground now {cur} target {target} delta {delta} ringSplit {ring}");
            if (!apply) return;

            if (delta.sqrMagnitude > .0001f)
            {
                foreach (var root in scene.GetRootGameObjects()) { Undo.RecordObject(root.transform, "stream"); root.transform.position += delta; }
                var so = new SerializedObject(area);
                var gp = so.FindProperty("groundRect"); gp.rectValue = target; so.ApplyModifiedPropertiesWithoutUndo();
                foreach (var crowd in area.GetComponentsInChildren<CityCrowd>(true))
                {
                    foreach (var g in crowd.groups) { g.a += delta; g.b += delta; if (!g.line) g.face += delta; }
                    EditorUtility.SetDirty(crowd);
                }
                foreach (var t in area.GetComponentsInChildren<CityTraffic>(true))
                {
                    foreach (var l in t.lanes) { l.a += delta; l.b += delta; }
                    EditorUtility.SetDirty(t);
                }
                sb.AppendLine("    moved roots, groundRect, crowd groups, traffic lanes");
            }
            if (!ring && area.transform.Find("Backdrop ring (visual only)")) SplitRing(area.transform, e, target, sb);
            Rebake(area, e, sb);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            VisualPass(e, target, sb);
        }

        /// <summary>stream-split companion scene: its root "A# Visual" follows the core (same delta), and the backdrop ring is split in there when it lives there.</summary>
        static void VisualPass(CityAreaCatalog.Entry e, Rect target, StringBuilder sb)
        {
            if (!File.Exists(e.VisualPath)) return;
            var vs = EditorSceneManager.OpenScene(e.VisualPath, OpenSceneMode.Single);
            var root = vs.GetRootGameObjects().FirstOrDefault();
            if (!root) { sb.AppendLine("    companion has no root"); return; }
            var delta = new Vector3(target.center.x - root.transform.position.x, 0, target.center.y - root.transform.position.z);
            if (delta.sqrMagnitude > .0001f) { root.transform.position += delta; sb.AppendLine("    companion moved " + delta); }
            if (!root.transform.Find("Backdrop ring (visual only)/Backdrop ring E") && root.transform.Find("Backdrop ring (visual only)")) SplitRing(root.transform, e, target, sb);
            EditorSceneManager.MarkSceneDirty(vs); EditorSceneManager.SaveScene(vs);
        }

        static void SplitRing(Transform parent, CityAreaCatalog.Entry e, Rect ground, StringBuilder sb)
        {
            var host = parent ? parent.Find("Backdrop ring (visual only)") : null;
            var whole = host ? host.Find("Backdrop ring") : null;
            var mf = whole ? whole.GetComponent<MeshFilter>() : null; var mr = whole ? whole.GetComponent<MeshRenderer>() : null;
            if (!mf || !mf.sharedMesh) { sb.AppendLine("    no backdrop ring mesh to split"); return; }
            var src = mf.sharedMesh;
            if (!src.isReadable) { sb.AppendLine("    ring mesh not readable"); return; }
            var verts = src.vertices; var norm = src.normals; var uv = src.uv; var uv2 = src.uv2; var col = src.colors; var tan = src.tangents;
            var m = whole.localToWorldMatrix; Vector2 c = ground.center; float hw = ground.width * .5f, hd = ground.height * .5f;
            string[] names = { "E", "W", "N", "S" };
            var tris = new List<int>[4][]; for (int s = 0; s < 4; s++) { tris[s] = new List<int>[src.subMeshCount]; for (int k = 0; k < src.subMeshCount; k++) tris[s][k] = new List<int>(); }
            for (int k = 0; k < src.subMeshCount; k++)
            {
                var idx = src.GetTriangles(k);
                for (int i = 0; i < idx.Length; i += 3)
                {
                    var p = (m.MultiplyPoint3x4(verts[idx[i]]) + m.MultiplyPoint3x4(verts[idx[i + 1]]) + m.MultiplyPoint3x4(verts[idx[i + 2]])) / 3f;
                    float ex = (p.x - c.x) / hw, ez = (p.z - c.y) / hd;
                    int side = Mathf.Abs(ex) > Mathf.Abs(ez) ? (ex > 0 ? 0 : 1) : (ez > 0 ? 2 : 3);
                    tris[side][k].Add(idx[i]); tris[side][k].Add(idx[i + 1]); tris[side][k].Add(idx[i + 2]);
                }
            }
            string folder = "Assets/NewCity/Scenes/" + e.Scene; Directory.CreateDirectory(folder);
            for (int s = 0; s < 4; s++)
            {
                var mesh = new Mesh { name = "Backdrop ring " + names[s], indexFormat = src.indexFormat };
                mesh.vertices = verts; if (norm.Length == verts.Length) mesh.normals = norm; if (uv.Length == verts.Length) mesh.uv = uv;
                if (uv2.Length == verts.Length) mesh.uv2 = uv2; if (col.Length == verts.Length) mesh.colors = col; if (tan.Length == verts.Length) mesh.tangents = tan;
                mesh.subMeshCount = src.subMeshCount;
                for (int k = 0; k < src.subMeshCount; k++) mesh.SetTriangles(tris[s][k], k);
                mesh.RecalculateBounds();
                string path = folder + "/BackdropRing_" + names[s] + ".asset";
                AssetDatabase.DeleteAsset(path); AssetDatabase.CreateAsset(mesh, path);
                var go = new GameObject("Backdrop ring " + names[s]); go.transform.SetParent(host, false);
                go.transform.localPosition = whole.localPosition; go.transform.localRotation = whole.localRotation; go.transform.localScale = whole.localScale;
                go.layer = whole.gameObject.layer; GameObjectUtility.SetStaticEditorFlags(go, GameObjectUtility.GetStaticEditorFlags(whole.gameObject));
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var r = go.AddComponent<MeshRenderer>(); r.sharedMaterials = mr.sharedMaterials; r.shadowCastingMode = mr.shadowCastingMode; r.receiveShadows = mr.receiveShadows;
                sb.AppendLine($"    ring {names[s]}: {tris[s].Sum(l => l.Count) / 3} tris");
            }
            Object.DestroyImmediate(whole.gameObject);
        }

        static void Rebake(CityArea area, CityAreaCatalog.Entry e, StringBuilder sb)
        {
            var surface = area.GetComponent<NavMeshSurface>();
            if (!surface) { sb.AppendLine("    no NavMeshSurface on the area root"); return; }
            var blockers = area.transform.Find("Nav Blockers")?.GetComponentsInChildren<BoxCollider>(true) ?? new BoxCollider[0];
            foreach (var b in blockers) b.enabled = true;
            surface.BuildNavMesh();
            foreach (var b in blockers) b.enabled = false;
            string path = "Assets/NewCity/Scenes/" + e.Scene + "/NavMesh.asset";
            var old = AssetDatabase.LoadAssetAtPath<UnityEngine.AI.NavMeshData>(path);
            if (old) { EditorUtility.CopySerialized(surface.navMeshData, old); surface.navMeshData = old; }
            else { Directory.CreateDirectory(Path.GetDirectoryName(path)); AssetDatabase.CreateAsset(surface.navMeshData, path); }
            EditorUtility.SetDirty(surface); AssetDatabase.SaveAssets();
            sb.AppendLine("    NavMesh rebaked -> " + path);
        }
    }
}
#endif
