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
    /// 23 Dec (perf-lane). Per-area Light Probe grid so characters/vehicles are lit by baked probes instead of extra realtime lights.
    /// Bridge: probes-setup (report) / probes-setup:apply: adds "Light probes (perf)" under each area root with a LightProbeGroup (24 m grid over the ground rect at
    /// 1.2 m and 4 m height, at most 400 probes), saves the scene. Idempotent (rebuilt). It does NOT bake: the probes are baked with the lighting generation of the final round
    /// (Window > Rendering > Lighting > Generate Lighting, Baked Indirect with lightmaps off / probes only; or Lightmapping.BakeAsync from the bridge).
    /// Result: Artifacts/NewCity/probes-setup.txt. Edit mode only.
    /// </summary>
    public static class NewCityLightProbes
    {
        public static bool Handles(string c) => c.StartsWith("probes-setup");
        const string Name = "Light probes (perf)";

        public static void Run(string command)
        {
            if (EditorApplication.isPlaying) { Debug.LogError("[probes-setup] edit mode only"); return; }
            bool apply = command.EndsWith(":apply");
            var sb = new StringBuilder("probes-setup " + (apply ? "APPLY" : "report") + System.DateTime.Now.ToString(" HH:mm") + "\n");
            string back = SceneManager.GetActiveScene().path;
            if (apply && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            foreach (var e in CityAreaCatalog.All)
            {
                if (!File.Exists(e.ScenePath)) { sb.AppendLine("  " + e.Code + " scene missing"); continue; }
                var scene = EditorSceneManager.OpenScene(e.ScenePath, OpenSceneMode.Single);
                var area = scene.GetRootGameObjects().Select(r => r.GetComponentInChildren<CityArea>(true)).FirstOrDefault(a => a);
                if (!area) { sb.AppendLine("  " + e.Code + " no CityArea"); continue; }
                var old = area.transform.Find(Name);
                var rect = area.GroundRect;
                int nx = Mathf.Max(2, Mathf.CeilToInt(rect.width / 24f) + 1), nz = Mathf.Max(2, Mathf.CeilToInt(rect.height / 24f) + 1);
                int total = nx * nz * 2; float step = total > 400 ? Mathf.Sqrt(total / 400f) : 1f;
                sb.AppendLine($"  {e.Code}: ground {rect.width:0}x{rect.height:0}, grid {nx}x{nz}x2 = {total} probes{(step > 1 ? " (thinned to ~400)" : "")}, existing group {(old ? "yes" : "no")}");
                if (!apply) continue;
                if (old) Object.DestroyImmediate(old.gameObject);
                var go = new GameObject(Name); go.transform.SetParent(area.transform, false); go.isStatic = true;
                var pos = new System.Collections.Generic.List<Vector3>();
                float sx = rect.width / (nx - 1) * step, sz = rect.height / (nz - 1) * step;
                for (float z = rect.yMin; z <= rect.yMax + .01f; z += sz) for (float x = rect.xMin; x <= rect.xMax + .01f; x += sx) { pos.Add(new Vector3(x, 1.2f, z)); pos.Add(new Vector3(x, 4f, z)); }
                var group = go.AddComponent<LightProbeGroup>();
                group.probePositions = pos.Select(p => go.transform.InverseTransformPoint(p)).ToArray();
                EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
                sb.AppendLine($"    -> {pos.Count} probes added and saved");
            }
            if (!string.IsNullOrEmpty(back) && File.Exists(back)) EditorSceneManager.OpenScene(back, OpenSceneMode.Single);
            Directory.CreateDirectory("Artifacts/NewCity");
            File.WriteAllText("Artifacts/NewCity/probes-setup.txt", sb.ToString());
            Debug.Log(sb.ToString());
        }
    }
}
#endif
