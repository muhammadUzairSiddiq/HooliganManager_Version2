#if UNITY_EDITOR
using System.IO;
using System.Linq;
using System.Text;
using HooliganManager.NewCity;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace HooliganManager.NewCity.EditorTools
{
    /// <summary>
    /// 23 Dec seamless city (perf-lane). Splits every area scene into a CORE scene (ground, roads, NavMesh, dressing shells with colliders, gameplay
    /// objects, crowds, traffic) and a COMPANION scene "&lt;scene&gt;_Visual" holding the heavy visual-only content: "Combined static (...)" (the combined
    /// meshes, over 100 MB for the four areas), "Backdrop ring (visual only)" and "Dusk light pools". The streamer loads the core first and the companion
    /// afterwards with its renderers parked, then switches them on a few per frame, so the mesh upload is not one hitch.
    /// Bridge: stream-split (report) / stream-split:apply. Idempotent. Order: stream-split:apply, stream-layout:apply, streamer-setup, wp10-stream.
    /// The companion root "A# Visual" sits at the core area root's position, children keep their world positions; stream-layout moves it with the core.
    /// </summary>
    public static class NewCityStreamSplit
    {
        public static bool Handles(string c) => c.StartsWith("stream-split");
        static readonly string[] MovePrefixes = { "Combined static", "Backdrop ring", "Dusk light pools" };

        public static void Run(string command)
        {
            if (EditorApplication.isPlaying) { Debug.LogError("[stream-split] edit mode only"); return; }
            bool apply = command.EndsWith(":apply");
            var sb = new StringBuilder("stream-split " + (apply ? "APPLY" : "report") + System.DateTime.Now.ToString(" HH:mm") + "\n");
            string back = SceneManager.GetActiveScene().path;
            if (apply && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            foreach (var e in CityAreaCatalog.All)
            {
                if (float.IsNaN(CityWorldLayout.Planned(e.Id).x)) continue;   // 24 Dec: planned, so A5-A8 can be placed before they go live
                try { Split(e, apply, sb); }
                catch (System.Exception ex) { sb.AppendLine("  " + e.Code + " ERROR " + ex.Message); Debug.LogException(ex); }
            }
            if (!string.IsNullOrEmpty(back) && File.Exists(back)) EditorSceneManager.OpenScene(back, OpenSceneMode.Single);
            Directory.CreateDirectory("Artifacts/NewCity");
            File.WriteAllText("Artifacts/NewCity/stream-split.txt", sb.ToString());
            Debug.Log(sb.ToString());
        }

        static void Split(CityAreaCatalog.Entry e, bool apply, StringBuilder sb)
        {
            if (!File.Exists(e.ScenePath)) { sb.AppendLine("  " + e.Code + " core scene missing"); return; }
            var core = EditorSceneManager.OpenScene(e.ScenePath, OpenSceneMode.Single);
            var area = core.GetRootGameObjects().Select(r => r.GetComponentInChildren<CityArea>(true)).FirstOrDefault(a => a);
            if (!area) { sb.AppendLine("  " + e.Code + " no CityArea"); return; }
            var movers = area.transform.Cast<Transform>().Where(t => MovePrefixes.Any(p => t.name.StartsWith(p))).ToList();
            long tris = 0; int renderers = 0;
            foreach (var t in movers) foreach (var mf in t.GetComponentsInChildren<MeshFilter>(true)) if (mf.sharedMesh) { renderers++; for (int s = 0; s < mf.sharedMesh.subMeshCount; s++) tris += mf.sharedMesh.GetIndexCount(s) / 3; }
            bool exists = File.Exists(e.VisualPath);
            sb.AppendLine($"  {e.Code}: {movers.Count} children to move ({string.Join(", ", movers.Select(m => m.name))}), {renderers} mesh renderers, {tris / 1000}k tris; companion {(exists ? "exists" : "missing")}");
            if (!apply || movers.Count == 0) return;

            var visual = exists ? EditorSceneManager.OpenScene(e.VisualPath, OpenSceneMode.Additive) : EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            var root = visual.GetRootGameObjects().FirstOrDefault(r => r.name == $"{e.Code} Visual");
            if (!root) { root = new GameObject($"{e.Code} Visual"); SceneManager.MoveGameObjectToScene(root, visual); }
            root.transform.SetPositionAndRotation(area.transform.position, Quaternion.identity); root.transform.localScale = Vector3.one;
            foreach (var m in movers)
            {
                m.SetParent(null, true);
                SceneManager.MoveGameObjectToScene(m.gameObject, visual);
                m.SetParent(root.transform, true);
            }
            if (!Directory.Exists(SceneFolderOf(e))) Directory.CreateDirectory(SceneFolderOf(e));
            EditorSceneManager.SaveScene(visual, e.VisualPath);
            EditorSceneManager.MarkSceneDirty(core); EditorSceneManager.SaveScene(core);
            EditorSceneManager.CloseScene(visual, true);
            AddToBuildSettings(e.VisualPath);
            sb.AppendLine("    moved to " + e.VisualPath + " (core saved, companion added to Build Settings)");
        }

        static string SceneFolderOf(CityAreaCatalog.Entry e) => Path.GetDirectoryName(e.VisualPath);

        static void AddToBuildSettings(string path)
        {
            var list = EditorBuildSettings.scenes.ToList();
            if (list.Any(s => s.path == path)) return;
            list.Add(new EditorBuildSettingsScene(path, true));
            EditorBuildSettings.scenes = list.ToArray();
        }
    }
}
#endif
