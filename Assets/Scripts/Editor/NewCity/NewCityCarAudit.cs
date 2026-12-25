using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace HooliganManager.NewCity.EditorTools
{
    /// <summary>25 Dec developer: "cars look bad and are sunk into the road". Bridge "car-audit": every kit vehicle in the 8 areas, wheel bottom against the visible road
    /// under it, plus the pivots of the models, the lane heights and close-up pictures of A1. Reads only; no scene is saved.</summary>
    static class NewCityCarAudit
    {
        public const string Report = "Artifacts/NewCity/car-audit.txt";
        static bool IsCar(string n) => n.StartsWith("Car_") || n.StartsWith("Van_") || n.StartsWith("Taxi") || n.StartsWith("PoliceCar");
        static Bounds Box(GameObject g) { var rs = g.GetComponentsInChildren<Renderer>(); var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds); return b; }

        public static string Run()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return "car-audit: stop Play mode first";
            for (int i = 0; i < SceneManager.sceneCount; i++) if (SceneManager.GetSceneAt(i).isDirty) return "car-audit: unsaved scene open, nothing done";
            var log = new List<string>(); var setup = EditorSceneManager.GetSceneManagerSetup(); int all = 0, sunk = 0, high = 0;
            foreach (var p in Directory.GetFiles("Assets/NewCity/Art/Models/Vehicles", "*.fbx"))
            {
                var m = AssetDatabase.LoadAssetAtPath<GameObject>(p.Replace('\\', '/')); var b = Box(m);
                log.Add($"MODEL {m.name} pivot to wheel bottom {b.min.y:0.000} size {b.size.x:0.00} x {b.size.y:0.00} x {b.size.z:0.00} parts {m.GetComponentsInChildren<Renderer>().Length} tris {m.GetComponentsInChildren<MeshFilter>().Sum(f => f.sharedMesh.triangles.Length / 3)} mats {string.Join(",", m.GetComponentsInChildren<Renderer>().SelectMany(r => r.sharedMaterials).Where(x => x).Select(x => x.name).Distinct())}");
            }
            try
            {
                foreach (var path in Directory.GetFiles("Assets/NewCity/Scenes", "NewCity_A*.unity").Select(p => p.Replace('\\', '/')).Where(p => !p.Contains("_Visual")).OrderBy(p => p))
                {
                    EditorSceneManager.OpenScene(path, OpenSceneMode.Single); var v = path.Replace(".unity", "_Visual.unity"); if (File.Exists(v)) EditorSceneManager.OpenScene(v, OpenSceneMode.Additive);
                    string area = Path.GetFileNameWithoutExtension(path).Substring(8, 2);
                    var cars = Object.FindObjectsByType<Transform>(FindObjectsSortMode.None).Where(t => IsCar(t.name) && !(t.parent && IsCar(t.parent.name)) && t.GetComponentInChildren<Renderer>()).ToList();
                    var temp = new List<GameObject>();   // the visible ground itself, not the greybox colliders
                    foreach (var f in Object.FindObjectsByType<MeshFilter>(FindObjectsSortMode.None))
                    {
                        var r = f.GetComponent<Renderer>(); if (!r || !r.enabled || !f.sharedMesh || r.bounds.size.x * r.bounds.size.z < 60 || r.bounds.min.y > .6f || cars.Any(c => f.transform.IsChildOf(c))) continue;
                        var g = new GameObject("g") { layer = 31 }; g.transform.SetPositionAndRotation(f.transform.position, f.transform.rotation); g.transform.localScale = f.transform.lossyScale; g.AddComponent<MeshCollider>().sharedMesh = f.sharedMesh; temp.Add(g);
                    }
                    Physics.SyncTransforms(); int n = 0; float worst = 0; string worstName = "";
                    foreach (var c in cars)
                    {
                        var b = Box(c.gameObject); if (!Physics.Raycast(new Vector3(b.center.x, b.min.y + 1f, b.center.z), Vector3.down, out var hit, 6f, 1 << 31)) { log.Add($"  {area} {c.name} at {b.center} no ground"); continue; }
                        float gap = b.min.y - hit.point.y; n++; all++; if (gap < -.03f) sunk++; if (gap > .05f) high++; if (Mathf.Abs(gap) > Mathf.Abs(worst)) { worst = gap; worstName = c.name + " " + b.center + " ground " + hit.point.y.ToString("0.000"); }
                        if (n <= 4) log.Add($"  {area} {c.name} wheels {b.min.y:0.000} ground {hit.point.y:0.000} gap {gap:0.000} scale {c.lossyScale.x:0.00} parent {(c.parent ? c.parent.name : "-")}");
                    }
                    foreach (var tr in Object.FindObjectsByType<CityTraffic>(FindObjectsInactive.Include, FindObjectsSortMode.None)) foreach (var l in tr.lanes.Take(3))
                    {
                        string g = Physics.Raycast(Vector3.Lerp(tr.transform.TransformPoint(l.a), tr.transform.TransformPoint(l.b), .5f) + Vector3.up * 2, Vector3.down, out var h2, 6, 1 << 31) ? h2.point.y.ToString("0.000") : "none"; string w = Physics.Raycast(Vector3.Lerp(l.a, l.b, .5f) + Vector3.up * 2, Vector3.down, out var h3, 6, 1 << 31) ? h3.point.y.ToString("0.000") + " " + h3.collider.sharedMesh() : "none";
                        log.Add($"  {area} lane y {l.a.y:0.000} -> {l.b.y:0.000} ground under it {w} (as local {g})");
                    }
                    log.Add($"{area}: {n} parked, worst gap {worst:0.000} ({worstName})");
                    if (area == "A1") Pictures(cars);
                }
            }
            finally { if (setup.Length > 0) EditorSceneManager.RestoreSceneManagerSetup(setup); }
            log.Insert(0, $"CAR AUDIT: {all} vehicles, {sunk} sunk more than 3 cm, {high} floating more than 5 cm"); File.WriteAllLines(Report, log); return log[0];
        }
        /// <summary>Play mode: which streamed city textures are not at their wanted mip, and three close-up pictures of the moving cars as the game draws them.</summary>
        public static void PlayShots(string tag)
        {
            var log = new List<string> { $"budget {QualitySettings.streamingMipmapsMemoryBudget} MB, desired {Texture.desiredTextureMemory / 1048576f:0} MB, target {Texture.targetTextureMemory / 1048576f:0} MB, current {Texture.currentTextureMemory / 1048576f:0} MB, non-streaming {Texture.nonStreamingTextureMemory / 1048576f:0} MB, total {Texture.totalTextureMemory / 1048576f:0} MB" };
            foreach (var t in Resources.FindObjectsOfTypeAll<Texture2D>().Where(t => t.streamingMipmaps && t.width >= 512).OrderByDescending(t => t.loadedMipmapLevel).ThenBy(t => t.name)) log.Add($"{t.name} {t.width}: loaded mip {t.loadedMipmapLevel}, calculated {t.calculatedMipmapLevel}, desired {t.desiredMipmapLevel}");
            File.WriteAllLines("Artifacts/NewCity/car-textures.txt", log);
            double at = EditorApplication.timeSinceStartup + 5; void Later() { if (!EditorApplication.isPlaying) { EditorApplication.update -= Later; return; } if (EditorApplication.timeSinceStartup < at) return; EditorApplication.update -= Later; ScreenCapture.CaptureScreenshot("Artifacts/NewCity/Captures/minimap_play_" + tag + ".png", 2); }
            EditorApplication.update += Later;   // the real screen once the title has faded
            var main0 = Camera.main; var cars = Object.FindObjectsByType<CityTraffic>(FindObjectsSortMode.None).SelectMany(c => c.transform.Cast<Transform>()).Where(t => t.GetComponentInChildren<Renderer>()).OrderBy(t => (t.position - (main0 ? main0.transform.position : Vector3.zero)).sqrMagnitude).Take(6).ToList(); var main = Camera.main; if (cars.Count == 0 || !main) return;
            const int W = 640, H = 420; var go = new GameObject("CarShot"); var cam = go.AddComponent<Camera>(); cam.CopyFrom(main); cam.fieldOfView = 30; var rt = new RenderTexture(W, H, 24); cam.targetTexture = rt; var data = go.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>(); data.renderPostProcessing = true; var sheet = new Texture2D(W * 3, H * 2, TextureFormat.RGB24, false);
            for (int i = 0; i < cars.Count; i++)
            {
                var c = cars[i].position + Vector3.up * .7f; go.transform.position = c - Quaternion.Euler(52, main.transform.eulerAngles.y, 0) * Vector3.forward * 11; go.transform.LookAt(c); cam.Render();
                var old = RenderTexture.active; RenderTexture.active = rt; sheet.ReadPixels(new Rect(0, 0, W, H), i % 3 * W, (1 - i / 3) * H); RenderTexture.active = old;
            }
            File.WriteAllBytes("Artifacts/NewCity/Captures/cars_play_" + tag + ".png", sheet.EncodeToPNG()); cam.targetTexture = null; Object.Destroy(go); rt.Release();
        }

        static string sharedMesh(this Collider c) => c is MeshCollider m && m.sharedMesh ? m.sharedMesh.name : c.name;

        static void Pictures(List<Transform> cars)
        {
            RenderSettings.fog = false; RenderSettings.ambientMode = AmbientMode.Flat; RenderSettings.ambientLight = new Color(.45f, .48f, .56f);
            var sun = new GameObject("sun").AddComponent<Light>(); sun.type = LightType.Directional; sun.intensity = 1.4f; sun.shadows = LightShadows.Soft; sun.transform.rotation = Quaternion.Euler(48, 100, 0);
            const int W = 640, H = 420; var cam = new GameObject("cam").AddComponent<Camera>(); cam.fieldOfView = 30; var rt = new RenderTexture(W, H, 24) { antiAliasing = 4 }; cam.targetTexture = rt; var sheet = new Texture2D(W * 3, H * 2, TextureFormat.RGB24, false);
            var pick = cars.GroupBy(c => c.name.Split('_')[0] + c.name.Split('_').ElementAtOrDefault(1)).Select(g => g.First()).Take(6).ToList();
            for (int i = 0; i < pick.Count; i++)
            {
                var b = Box(pick[i].gameObject); cam.transform.position = b.center + Quaternion.Euler(-22, 45, 0) * Vector3.forward * 12; cam.transform.LookAt(b.center); cam.Render();
                var old = RenderTexture.active; RenderTexture.active = rt; sheet.ReadPixels(new Rect(0, 0, W, H), i % 3 * W, (1 - i / 3) * H); RenderTexture.active = old;
            }
            File.WriteAllBytes("Artifacts/NewCity/Captures/car_audit.png", sheet.EncodeToPNG()); Object.DestroyImmediate(sheet); cam.targetTexture = null; rt.Release();
        }
    }
}
