#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using HooliganManager.NewCity;
using Unity.Profiling;
using Unity.Profiling.LowLevel;
using Unity.Profiling.LowLevel.Unsafe;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Profiling;
using UnityEngine.Rendering;

namespace HooliganManager.NewCity.EditorTools
{
    /// <summary>
    /// 22 Dec mobile optimization tooling (perf-lane). Bridge commands (write into .utmp/newcity-command.txt):
    ///   perf-materials[:fix]            SRP-Batcher / GPU-instancing report for character, kit and dressing materials; :fix turns instancing on
    ///   perf-lod[:fix]                  WP6b character LODGroups: triangles per LOD (LOD0 limit 8000), screen sizes, distances; :fix rewrites thresholds
    ///   perf-static:A1..A4[:apply]      static-batching report for an area scene; :apply sets BatchingStatic on safe renderers and saves the scene
    ///   perf-textures[:apply]           Android/iOS ASTC + max-size rules for NewCity textures (report, :apply writes only the platform overrides)
    ///   crowd-atlas-rebake              rebakes the crowd pose libraries with the per-kit texture atlas (uv0 kept) and the impostor atlases
    ///   perf-render:&lt;label&gt;[:A1,A2]       Play-mode render measurement matrix (draw calls, batches, set-pass, tris, shadow casters, ms, GC)
    /// Reports go to Artifacts/NewCity/perf-*.txt. Editor numbers rank costs; they are not device numbers.
    /// </summary>
    public static class NewCityMobilePerf
    {
        const string Out = "Artifacts/NewCity/";
        const int Lod0TriLimit = 8000;

        public static bool Handles(string c) => c.StartsWith("perf-materials") || c.StartsWith("perf-lod") || c.StartsWith("perf-static:") || c.StartsWith("perf-textures")
            || c.StartsWith("perf-render:") || c.StartsWith("perf-gc") || c.StartsWith("perf-cpu") || c == "crowd-atlas-rebake";

        public static void Run(string command)
        {
            Directory.CreateDirectory(Out);
            var p = command.Split(':');
            bool flag = p.Length > 1 && (p[p.Length - 1] == "fix" || p[p.Length - 1] == "apply");
            if (p[0] == "perf-materials") Materials(flag);
            else if (p[0] == "perf-lod") Lods(flag);
            else if (p[0] == "perf-static") Static(p.Length > 1 ? p[1] : "A2", flag);
            else if (p[0] == "perf-textures") Textures(flag);
            else if (p[0] == "crowd-atlas-rebake")
            {
                NewCityCrowdPoses.ForceRebake = true;
                try { File.AppendAllText(Out + "crowd-rebake.txt", DateTime.Now.ToString("s") + " atlas " + NewCityCrowdPoses.Rebake() + "\n"); }
                finally { NewCityCrowdPoses.ForceRebake = false; }
            }
            else if (p[0] == "perf-gc") { SessionState.SetBool(GcKey + ".cpu", false); GcBegin(p.Length > 1 ? p[1] : "A1"); }
            else if (p[0] == "perf-cpu") { SessionState.SetBool(GcKey + ".cpu", true); GcBegin(p.Length > 1 ? p[1] : "A1"); }
            else if (p[0] == "perf-render") RenderBegin(p.Length > 1 ? p[1] : "run", p.Length > 2 ? p[2] : "A1,A2");
        }

        // ------------------------------------------------------------------ materials

        static readonly MethodInfo BatcherCode = typeof(ShaderUtil).GetMethod("GetSRPBatcherCompatibilityCode", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic, null, new[] { typeof(Shader), typeof(int) }, null);

        static string Batcher(Shader s)
        {
            if (!s) return "no shader";
            if (BatcherCode == null) return "unknown (API missing)";
            try { return (int)BatcherCode.Invoke(null, new object[] { s, 0 }) == 0 ? "compatible" : "NOT compatible"; } catch { return "unknown"; }
        }

        static void Materials(bool fix)
        {
            var folders = new[] { "Assets/NewCity" }.Where(Directory.Exists).ToArray();
            var mats = AssetDatabase.FindAssets("t:Material", folders).Select(AssetDatabase.GUIDToAssetPath).Select(AssetDatabase.LoadAssetAtPath<Material>).Where(m => m).ToList();
            var sb = new StringBuilder($"MATERIALS {DateTime.Now:s}  {mats.Count} under Assets/NewCity (fix={fix})\n");
            int notBatcher = 0, changed = 0, off = 0;
            foreach (var g in mats.GroupBy(m => m.shader ? m.shader.name : "none").OrderByDescending(g => g.Count()))
            {
                string bat = Batcher(g.First().shader);
                int inst = g.Count(m => m.enableInstancing);
                sb.AppendLine($"  {g.Count(),4} x {g.Key,-50} SRP Batcher {bat}; instancing {inst}/{g.Count()}");
                if (bat.StartsWith("NOT")) notBatcher += g.Count();
                foreach (var m in g)
                {
                    if (m.enableInstancing) continue; off++;
                    if (!fix || g.Key.StartsWith("Hidden") || g.Key == "none") continue;
                    m.enableInstancing = true; EditorUtility.SetDirty(m); changed++;
                }
            }
            sb.AppendLine($"materials with instancing off: {off}; changed: {changed}; on shaders that are NOT SRP Batcher compatible: {notBatcher}");
            sb.AppendLine("note: when the SRP Batcher accepts a material it batches by shader variant and ignores instancing; instancing helps only the incompatible shaders and DrawMeshInstanced crowds.");
            // renderers with a MaterialPropertyBlock break the SRP Batcher: scan loaded scenes
            var mpb = new Dictionary<string, int>();
            foreach (var r in UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (r.HasPropertyBlock()) { var k = r.GetType().Name + " " + (r.sharedMaterial ? r.sharedMaterial.name : "-"); mpb[k] = mpb.TryGetValue(k, out var n) ? n + 1 : 1; }
            sb.AppendLine($"renderers with a MaterialPropertyBlock in the open scenes (excluded from the SRP Batcher): {mpb.Values.Sum()}");
            foreach (var kv in mpb.OrderByDescending(x => x.Value).Take(15)) sb.AppendLine($"  {kv.Value,4} {kv.Key}");
            if (changed > 0) AssetDatabase.SaveAssets();
            File.WriteAllText(Out + "perf-materials.txt", sb.ToString());
        }

        // ------------------------------------------------------------------ character LODs

        static int Tris(Renderer r)
        {
            Mesh m = r is SkinnedMeshRenderer s ? s.sharedMesh : r.GetComponent<MeshFilter>() ? r.GetComponent<MeshFilter>().sharedMesh : null;
            if (!m) return 0;
            long n = 0; for (int i = 0; i < m.subMeshCount; i++) n += m.GetIndexCount(i) / 3;
            return (int)n;
        }

        // vertical FOV 40 (CityCameraRig.Design); characters are drawn at the crowd display scale (1.5)
        static float Rel(float height, float distance) => height * 1.5f / (2f * distance * Mathf.Tan(CityCameraRig.Design.Fov * .5f * Mathf.Deg2Rad));

        static void Lods(bool fix)
        {
            const string dir = "Assets/NewCity/Art/Prefabs/Characters/";
            var sb = new StringBuilder($"CHARACTER LODS {DateTime.Now:s} (LOD0 limit {Lod0TriLimit} tris; fix={fix}); camera distances min {CityCameraRig.Design.Min}, default {CityCameraRig.Design.Default}, max {CityCameraRig.Design.Max}\n");
            foreach (var path in Directory.GetFiles(dir, "WP6b_*.prefab").Select(f => f.Replace('\\', '/')))
            {
                var root = PrefabUtility.LoadPrefabContents(path);
                try
                {
                    var group = root.GetComponentInChildren<LODGroup>(true);
                    var all = root.GetComponentsInChildren<Renderer>(true);
                    if (!group) { sb.AppendLine($"{Path.GetFileName(path)}: NO LODGroup ({all.Length} renderers, {all.Sum(Tris)} tris)"); continue; }
                    var lods = group.GetLODs();
                    var tris = lods.Select(l => l.renderers.Where(r => r).Sum(Tris)).ToArray();
                    var b = new Bounds(); bool any = false;
                    foreach (var r in lods[0].renderers) if (r) { if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds); }
                    float h = Mathf.Max(b.size.y, 1.7f);
                    string state = string.Join(" / ", lods.Select((l, i) => $"LOD{i} {tris[i]} tris @{l.screenRelativeTransitionHeight:0.000}"));
                    string flag = tris[0] > Lod0TriLimit ? $"  <-- LOD0 over {Lod0TriLimit}" : "";
                    string at = $"screen height at {CityCameraRig.Design.Min:0}/{CityCameraRig.Design.Default:0}/{CityCameraRig.Design.Max:0} m: {Rel(h, CityCameraRig.Design.Min):0.000}/{Rel(h, CityCameraRig.Design.Default):0.000}/{Rel(h, CityCameraRig.Design.Max):0.000}";
                    sb.AppendLine($"{Path.GetFileName(path)}: {state}{flag}; height {h:0.0} m; {at}");
                    if (fix && lods.Length == 3)
                    {   // LOD0 only while closer than 34 m (tight zoom), LOD1 to 66 m, LOD2 to 140 m, culled beyond
                        lods[0].screenRelativeTransitionHeight = Rel(h, 34f); lods[1].screenRelativeTransitionHeight = Rel(h, 66f); lods[2].screenRelativeTransitionHeight = Rel(h, 140f);
                        group.SetLODs(lods); group.fadeMode = LODFadeMode.None; group.RecalculateBounds();
                        PrefabUtility.SaveAsPrefabAsset(root, path);
                        sb.AppendLine($"   -> thresholds set to {lods[0].screenRelativeTransitionHeight:0.000} / {lods[1].screenRelativeTransitionHeight:0.000} / {lods[2].screenRelativeTransitionHeight:0.000}");
                    }
                }
                finally { PrefabUtility.UnloadPrefabContents(root); }
            }
            File.WriteAllText(Out + "perf-lod.txt", sb.ToString());
        }

        // ------------------------------------------------------------------ static batching

        static void Static(string area, bool apply)
        {
            var path = Directory.GetFiles(NewCityBuilder.ScenesFolder, "NewCity_" + area + "_*.unity").First().Replace(Path.DirectorySeparatorChar, '/');
            if (EditorApplication.isPlaying) throw new InvalidOperationException("Stop Play mode first.");
            var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
            var sb = new StringBuilder($"STATIC BATCHING {area} {DateTime.Now:s} apply={apply}  {path}\n");
            var skip = new Dictionary<string, int>(); int already = 0, set = 0, eligible = 0; var verts = 0L;
            foreach (var r in scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<MeshRenderer>(true)))
            {
                string why = null;
                var go = r.gameObject; var mf = r.GetComponent<MeshFilter>();
                if (GameObjectUtility.AnyStaticEditorFlagsSet(go, StaticEditorFlags.BatchingStatic)) { already++; continue; }
                if (!mf || !mf.sharedMesh) why = "no mesh";
                else if (!mf.sharedMesh.isReadable && false) why = "unreadable";
                else if (go.layer == 5) why = "UI layer";
                else if (r.GetComponentInParent<Animator>(true) || r.GetComponentInParent<Animation>(true)) why = "animated";
                else if (r.GetComponentInParent<NavMeshAgent>(true) || r.GetComponentInParent<Rigidbody>(true)) why = "moves (agent/rigidbody)";
                else if (r.GetComponentInParent<UI.WorldUIElement>(true)) why = "world UI";
                else if (mf.sharedMesh.vertexCount > 20000) why = "mesh over 20k vertices (static batch limit 64k per batch)";
                else if (r.HasPropertyBlock()) why = "property block";
                else if (r.GetComponentInParent<CityCrowd>(true) || r.GetComponentInParent<CityTraffic>(true)) why = "crowd/traffic";
                else if (r.sharedMaterials.Any(m => !m)) why = "missing material";
                if (why != null) { skip[why] = skip.TryGetValue(why, out var n) ? n + 1 : 1; continue; }
                eligible++; verts += mf.sharedMesh.vertexCount;
                if (!apply) continue;
                GameObjectUtility.SetStaticEditorFlags(go, GameObjectUtility.GetStaticEditorFlags(go) | StaticEditorFlags.BatchingStatic); set++;
            }
            sb.AppendLine($"already BatchingStatic {already}; eligible to add {eligible} ({verts / 1000}k vertices; static batching copies meshes into combined buffers: memory +{verts * 32 / 1048576f:0.0} MB, check the APK/RAM budget); set now {set}");
            foreach (var kv in skip.OrderByDescending(x => x.Value)) sb.AppendLine($"  skipped {kv.Value,5}: {kv.Key}");
            sb.AppendLine("PlayerSettings static batching for Android is the bridge command static-batching-android (run it once).");
            if (apply && set > 0) EditorSceneManager.SaveScene(scene);
            EditorSceneManager.CloseScene(scene, true);
            File.WriteAllText(Out + "perf-static-" + area + ".txt", sb.ToString());
        }

        // ------------------------------------------------------------------ textures (Android / iOS ASTC)

        static float Bpp(TextureImporterFormat f) => f == TextureImporterFormat.ASTC_4x4 ? 8f : f == TextureImporterFormat.ASTC_5x5 ? 5.12f : f == TextureImporterFormat.ASTC_6x6 ? 3.56f : f == TextureImporterFormat.ASTC_8x8 ? 2f : f == TextureImporterFormat.ASTC_10x10 ? 1.28f : 4f;

        static void Textures(bool apply)
        {
            var sb = new StringBuilder($"TEXTURES (Android ASTC rules) {DateTime.Now:s} apply={apply}\n");
            sb.AppendLine("rules: character kit textures max 1024 ASTC 6x6; env base colour max 1024 ASTC 6x6; normals max 1024 ASTC 5x5; masks/AO max 512 ASTC 8x8; UI sprites untouched (ASTC 4x4 kept); lightmaps/others untouched. Only lowers sizes, never raises.");
            double before = 0, after = 0; int changed = 0;
            foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets/NewCity" }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                if (path.StartsWith("Assets/NewCity/UI") || path.Contains("/Downloads/") || path.Contains("/Dressing/Crowd/")) continue;
                var imp = AssetImporter.GetAtPath(path) as TextureImporter; if (!imp || imp.textureType == TextureImporterType.Sprite || imp.textureType == TextureImporterType.Lightmap) continue;
                var lower = Path.GetFileName(path).ToLowerInvariant();
                bool normal = imp.textureType == TextureImporterType.NormalMap || lower.Contains("normal");
                bool mask = lower.Contains("mask") || lower.Contains("_ao") || lower.Contains("rough") || lower.Contains("metal");
                int cap = mask && !normal ? 512 : 1024;
                var fmt = normal ? TextureImporterFormat.ASTC_5x5 : mask ? TextureImporterFormat.ASTC_8x8 : TextureImporterFormat.ASTC_6x6;
                var cur = imp.GetPlatformTextureSettings("Android");
                var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(path); if (!tex) continue;
                int curMax = cur.overridden ? cur.maxTextureSize : imp.maxTextureSize;
                int srcMax = Mathf.Max(tex.width, tex.height);   // imported size
                int newMax = Mathf.Min(curMax, cap);
                float curBpp = cur.overridden ? Bpp(cur.format) : 4f;   // default Android compression is ASTC-ish ~4 bpp when not overridden (estimate)
                double b = Math.Pow(Mathf.Min(srcMax, curMax), 2) * curBpp / 8 * 1.33, a = Math.Pow(Mathf.Min(srcMax, newMax), 2) * Bpp(fmt) / 8 * 1.33;
                before += b; after += Math.Min(a, b);
                if (a >= b && cur.overridden && cur.format == fmt) continue;
                changed++; sb.AppendLine($"  {path}: {srcMax}px, Android {(cur.overridden ? cur.format + " " + cur.maxTextureSize : "default")} -> {fmt} {newMax}  ({b / 1048576:0.00} -> {Math.Min(a, b) / 1048576:0.00} MB)");
                if (!apply) continue;
                cur.name = "Android"; cur.overridden = true; cur.maxTextureSize = newMax; cur.format = fmt; cur.textureCompression = TextureImporterCompression.Compressed;
                imp.SetPlatformTextureSettings(cur);
                var ios = imp.GetPlatformTextureSettings("iPhone"); ios.name = "iPhone"; ios.overridden = true; ios.maxTextureSize = newMax; ios.format = fmt; ios.textureCompression = TextureImporterCompression.Compressed;
                imp.SetPlatformTextureSettings(ios);
                imp.SaveAndReimport();
            }
            sb.AppendLine($"textures needing a change: {changed}; estimated GPU size {before / 1048576:0.0} MB -> {after / 1048576:0.0} MB (estimate, device APK size comes from a real build report)");
            File.WriteAllText(Out + "perf-textures.txt", sb.ToString());
        }

        // ------------------------------------------------------------------ render measurement (Play mode)

        const string RunKey = "HM.NewCityPerfRender.Run";
        static NewCityPlayRunner runner;
        static readonly List<string> rows = new List<string>();

        [InitializeOnLoadMethod]
        static void Init() { runner = new NewCityPlayRunner(RunKey, Measure, error => { if (error != null) rows.Add("ERROR " + error); Write(); }) { TimeoutSeconds = 1200 }; }

        static void RenderBegin(string label, string areas)
        {
            SessionState.SetString(RunKey + ".label", label); SessionState.SetString(RunKey + ".areas", areas);
            File.WriteAllText(Out + $"perf-render-{label}.txt", "RUNNING " + DateTime.Now.ToString("s"));
            runner.Begin();
        }

        static void Write()
        {
            var label = SessionState.GetString(RunKey + ".label", "run");
            File.WriteAllLines(Out + $"perf-render-{label}.txt", rows);
        }

        static readonly Dictionary<string, (CityAreaId id, Vector3 focus)> AreaTable = new Dictionary<string, (CityAreaId, Vector3)>
        {
            { "A1", (CityAreaId.A1_MarketStreet, new Vector3(-10, 0, 4)) },
            { "A2", (CityAreaId.A2_StadiumQuarter, new Vector3(-68, 0, 30)) },
            { "A3", (CityAreaId.A3_CivicSquare, new Vector3(10, 0, -6)) },
            { "A4", (CityAreaId.A4_RailwayStationYard, new Vector3(4, 0, 4)) },
        };

        sealed class Rec
        {
            public ProfilerRecorder draw, batches, setPass, tris, shadow, verts, gc, playerLoop, present;
            public Rec()
            {
                draw = Start("Draw Calls Count"); batches = Start("Batches Count"); setPass = Start("SetPass Calls Count"); tris = Start("Triangles Count");
                shadow = Start("Shadow Casters Count"); verts = Start("Vertices Count");
                gc = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame");
                // 23 Dec: "Main Thread" includes the vsync wait (it read a flat 16.5 ms); PlayerLoop is the CPU work, the present wait is reported apart
                playerLoop = ProfilerRecorder.StartNew(ProfilerCategory.Internal, "PlayerLoop");
                present = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Gfx.WaitForPresentOnGfxThread");
            }
            static ProfilerRecorder Start(string name) => ProfilerRecorder.StartNew(ProfilerCategory.Render, name);
            public void Dispose() { draw.Dispose(); batches.Dispose(); setPass.Dispose(); tris.Dispose(); shadow.Dispose(); verts.Dispose(); gc.Dispose(); playerLoop.Dispose(); present.Dispose(); }
        }

        // UnityStats (the Game view statistics: what the project's own budget checks use). Read by reflection so a missing property in a Unity version prints n/a, never a compile error.
        static readonly Dictionary<string, PropertyInfo> StatProps = new[] { "drawCalls", "batches", "triangles", "vertices", "shadowCasters", "setPassCalls" }
            .ToDictionary(n => n, n => typeof(UnityStats).GetProperty(n, BindingFlags.Public | BindingFlags.Static));
        static double Stat(string name) { var p = StatProps[name]; if (p == null) return double.NaN; try { return Convert.ToDouble(p.GetValue(null)); } catch { return double.NaN; } }

        /// <summary>Averages over <paramref name="frames"/> rendered frames after a settle. Two independent sources per row: UnityStats (Game view) and the ProfilerRecorder Render counters;
        /// a row is flagged SUSPECT when they disagree by more than 3x or the draw count is implausibly low (the 22 Dec run read 17 draw calls with the recorders alone).</summary>
        static int EmptyFrames; static double LastDraw, LastMainMs, LastFrameMs; static bool CaptureMarkers;
        static IEnumerator Sample(string name, int frames = 120)
        {
            for (int i = 0; i < 20; i++) yield return null;   // settle: culler slices (4 frames), LODs, animators
            var rec = new Rec();
            var markers = CaptureMarkers ? StartMarkers(frames + 12) : null;   // 23 Dec: every Scripts/Animation/UI/Physics/Particles/Render marker that exists now, one value per frame
            var l = new Dictionary<string, List<double>>();
            List<double> L(string k) { if (!l.TryGetValue(k, out var v)) l[k] = v = new List<double>(frames); return v; }
            var timings = new FrameTiming[1];
            // 23 Dec: independent of the Game view. The main camera is switched off and rendered explicitly into a 2400x1080 RenderTexture once per frame,
            // so the counters describe exactly those renders (the Game view stats read 15 draws / 12 tris when the view was hidden).
            var rigCam = CityCameraRig.Instance ? CityCameraRig.Instance.GetComponentInChildren<Camera>(true) : null; var cam = rigCam ? rigCam : Camera.main; var rt = new RenderTexture(2400, 1080, 24, RenderTextureFormat.Default) { name = "perf-render RT" }; rt.Create();
            bool camWas = cam && cam.enabled; var texWas = cam ? cam.targetTexture : null; if (cam) { cam.enabled = true; cam.targetTexture = rt; }   // 23 Dec r4: the camera keeps rendering through the normal player loop, into an RT, so a hidden Game view cannot starve it (manual Camera.Render gave an empty frame under URP)
            var sw = new System.Diagnostics.Stopwatch(); double renderCallMs = 0;
            var mainT = ProfilerRecorder.StartNew(ProfilerCategory.Internal, "Main Thread"); var renderT = ProfilerRecorder.StartNew(ProfilerCategory.Internal, "Render Thread");
            var camCount = new Dictionary<string, int>(); void OnCam(UnityEngine.Rendering.ScriptableRenderContext _, Camera c) { if (!c) return; string k = c.name + (c.targetTexture ? "->" + c.targetTexture.name : "->screen"); camCount[k] = camCount.TryGetValue(k, out var q) ? q + 1 : 1; }
            UnityEngine.Rendering.RenderPipelineManager.endCameraRendering += OnCam;
            int last = Time.frameCount, n = 0, skip = 1, retargeted = 0;
            while (n < frames)
            {
                renderCallMs = 0; if (cam && cam.targetTexture != rt) { retargeted++; cam.targetTexture = rt; }
                yield return null;
                if (Time.frameCount == last) continue; last = Time.frameCount;
                if (skip > 0) { skip--; continue; }   // the first frame after switching the camera off still holds the Game view's own render
                n++;
                if (mainT.Valid && mainT.Count > 0) L("mt").Add(mainT.LastValue);
                if (renderT.Valid && renderT.Count > 0) L("rt").Add(renderT.LastValue);
                L("rcall").Add(renderCallMs);
                L("dt").Add(Time.unscaledDeltaTime * 1000.0);
                void Add(string k, ProfilerRecorder r) { if (r.Valid && r.Count > 0) L(k).Add(r.LastValue); }
                Add("rdraw", rec.draw); Add("rbat", rec.batches); Add("rsp", rec.setPass); Add("rtri", rec.tris); Add("rsh", rec.shadow); Add("rver", rec.verts); Add("gc", rec.gc); Add("pl", rec.playerLoop); Add("pr", rec.present);
                foreach (var k in StatProps.Keys) { double v = Stat(k); if (!double.IsNaN(v)) L("u" + k).Add(v); }
                if (FrameTimingManager.IsFeatureEnabled())
                {
                    FrameTimingManager.CaptureFrameTimings();
                    if (FrameTimingManager.GetLatestTimings(1, timings) > 0) { if (timings[0].cpuFrameTime > 0) L("ftcpu").Add(timings[0].cpuFrameTime); if (timings[0].gpuFrameTime > 0) L("ftgpu").Add(timings[0].gpuFrameTime); }
                }
            }
            UnityEngine.Rendering.RenderPipelineManager.endCameraRendering -= OnCam;
            rec.Dispose(); mainT.Dispose(); renderT.Dispose();
            if (markers != null) rows.AddRange(SummariseMarkers(markers, name));
            if (cam) { cam.targetTexture = texWas; cam.enabled = camWas; }
            rt.Release(); UnityEngine.Object.DestroyImmediate(rt);
            string Avg(string k, double div = 1, string f = "0") => l.TryGetValue(k, out var v) && v.Count > 0 ? (v.Average() / div).ToString(f) : "n/a";
            double A(string k) => l.TryGetValue(k, out var v) && v.Count > 0 ? v.Average() : double.NaN;
            var dt = l["dt"].OrderBy(x => x).ToList();
            double ud = A("udrawCalls"), rd = A("rdraw"); LastDraw = rd; LastMainMs = A("mt") / 1e6; LastFrameMs = l["dt"].Average();
            bool suspect = (!double.IsNaN(ud) && !double.IsNaN(rd) && (ud > rd * 3 || rd > ud * 3)) || rd < 40;
            double triNow = A("rtri"); if (double.IsNaN(triNow) || triNow < 10000) { EmptyFrames++; rows.Add($"FAIL EMPTY FRAME: {name}: {(double.IsNaN(triNow) ? 0 : triNow):0} triangles (< 10000). Camera {(cam ? cam.name : "none")} enabled={(cam && cam.enabled)} mask={(cam ? cam.cullingMask : 0)} target={(cam && cam.targetTexture ? cam.targetTexture.name : "none")} pos={(cam ? cam.transform.position.ToString("0") : "-")}; areas loaded {AreaLoader.LoadedAreaSceneCount()}"); }
            var culler = NewCityRenderCuller.Instance; var crowd = UnityEngine.Object.FindObjectsByType<CityCrowd>(FindObjectsSortMode.None).FirstOrDefault(c => c.isActiveAndEnabled);
            var tiers = CityQualityTiers.Instance;
            rows.Add($"{name,-46} | GAMEVIEW draw {Avg("udrawCalls"),5} batches {Avg("ubatches"),5} setpass {Avg("usetPassCalls"),4} tris {Avg("utriangles", 1000),6}k verts {Avg("uvertices", 1000),6}k shadowCasters {Avg("ushadowCasters"),5} | " +
                     $"RECORDERS(explicit 2400x1080 render) draw {Avg("rdraw"),5} batches {Avg("rbat"),5} setpass {Avg("rsp"),4} tris {Avg("rtri", 1000),6}k shadowCasters {Avg("rsh"),5} | " +
                     $"CPU main thread {Avg("mt", 1e6, "0.0")} ms, render thread {Avg("rt", 1e6, "0.0")} ms, Camera.Render call {Avg("rcall", 1, "0.0")} ms; frame ms avg {dt.Average():0.0} p95 {dt[(int)(dt.Count * .95f)]:0.0}; CPU PlayerLoop {Avg("pl", 1e6, "0.0")} ms, present wait {Avg("pr", 1e6, "0.0")} ms, FrameTiming cpu {Avg("ftcpu", 1, "0.0")} gpu {Avg("ftgpu", 1, "0.0")} | GC {Avg("gc", 1024, "0.0")} KB/frame | " +
                     $"culler {(culler ? culler.Culled + "/" + culler.Tracked : "-")} reach {(culler ? culler.Reach.ToString("0") : "-")} m, smallShadowsOff {(culler ? culler.ShadowsOff : 0)}, shadowDist {(tiers ? tiers.ShadowDistanceNow.ToString("0") : "-")} m, " +
                     $"crowd mesh/impostor {(crowd ? crowd.LastMesh + "/" + crowd.LastImpostor : "-")}" + (suspect ? "  <-- SUSPECT: sources disagree or draw calls implausibly low (Game view hidden / other camera?)" : ""));
            rows.Add("      cameras the pipeline rendered in the window: " + (camCount.Count == 0 ? "NONE" : string.Join(", ", camCount.Select(kv => kv.Key + " x" + kv.Value))) + $"; target re-set {retargeted}x; pipeline {UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline?.name}; all cameras: " + string.Join(", ", Camera.allCameras.Select(c => c.name + (c.enabled ? "" : "(off)") + " d" + c.depth)));
            rows.Add("      " + FrustumEstimate(cam));
        }

        /// <summary>The focus table is area-local; areas baked at a world offset (CityWorldLayout) need it added.</summary>
        /// <summary>Independent of every profiler counter: walks the renderers that the camera frustum contains (enabled, not force-off, shadows excluded) and adds up
        /// triangles, renderers, distinct materials and distinct meshes. GPU-instanced crowds (Graphics.DrawMeshInstanced) are not renderers and are not counted. If the profiler counters
        /// say 15 draws but this says 800 renderers, the counters are wrong; if both agree, the merged/instanced city really is that cheap.</summary>
        static string FrustumEstimate(Camera cam)
        {
            if (!cam) return "FRUSTUM ESTIMATE: no camera";
            var planes = GeometryUtility.CalculateFrustumPlanes(cam);
            var rig = CityCameraRig.Instance;
            var sb = new StringBuilder();
            sb.Append($"FRUSTUM ESTIMATE cam pos {cam.transform.position:0} fwd {cam.transform.forward:0.00} far {cam.farClipPlane:0} focus {(rig ? rig.Focus.ToString("0") : "-")} bounds {(rig ? rig.Bounds.ToString() : "-")}");
            // per group (scene : first child under the area root): total / inactive / disabled / forceOff / in frustum + triangles
            var groups = new SortedDictionary<string, int[]>(); long tris = 0; var mats = new HashSet<Material>(); var meshes = new HashSet<Mesh>();
            foreach (var r in UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (!r) continue;
                var t = r.transform; while (t.parent && !t.parent.GetComponent<CityArea>() && t.parent.parent) t = t.parent;
                string key = r.gameObject.scene.name + " : " + t.name; if (!groups.TryGetValue(key, out var g)) groups[key] = g = new int[6];
                g[0]++;
                if (!r.gameObject.activeInHierarchy) { g[1]++; continue; }
                if (!r.enabled) { g[2]++; continue; }
                if (r.forceRenderingOff) { g[3]++; continue; }
                if (!GeometryUtility.TestPlanesAABB(planes, r.bounds)) continue;
                Mesh m = r is SkinnedMeshRenderer sk ? sk.sharedMesh : r.TryGetComponent<MeshFilter>(out var mf) ? mf.sharedMesh : null;
                if (!m) continue;
                long tc = 0; for (int s = 0; s < m.subMeshCount; s++) tc += m.GetIndexCount(s) / 3;
                g[4]++; g[5] += (int)(tc / 1000); tris += tc; meshes.Add(m); foreach (var mt in r.sharedMaterials) if (mt) mats.Add(mt);
            }
            sb.Append($"\n      visible total {groups.Values.Sum(v => v[4])} renderers, {tris / 1000}k tris, {meshes.Count} meshes, {mats.Count} materials (instanced crowd/impostors not included). per group [total inactive disabled forceOff | in frustum, k tris]:");
            foreach (var kv in groups.OrderByDescending(k => k.Value[0]).Take(24))
                sb.Append($"\n        {kv.Key,-60} {kv.Value[0],4} {kv.Value[1],4} {kv.Value[2],4} {kv.Value[3],4} | {kv.Value[4],4} {kv.Value[5],4}k");
            return sb.ToString();
        }
        /// <summary>One recorder per profiler marker of the interesting categories (MonoBehaviour updates are "Class.Update()" in Scripts). Editor-only overhead markers are ranked too; read the
        /// project ones (CityCrowd, NewCity*, Police*, AgentController...). SumAllSamplesInFrame so a marker called per unit adds up to its frame total.</summary>
        static List<(string cat, string name, ProfilerRecorder rec)> StartMarkers(int capacity)
        {
            var handles = new List<ProfilerRecorderHandle>(); ProfilerRecorderHandle.GetAvailable(handles);
            var keep = new HashSet<string> { "Scripts", "Animation", "Gui", "UI", "Physics", "Ai", "Particles", "Render", "Lighting", "Loading", "Internal", "Memory", "Video", "Audio" };
            var list = new List<(string, string, ProfilerRecorder)>();
            foreach (var h in handles)
            {
                var d = ProfilerRecorderHandle.GetDescription(h);
                if (d.UnitType != ProfilerMarkerDataUnit.TimeNanoseconds || !keep.Contains(d.Category.Name) || d.Category.Name == "Internal" && !d.Name.StartsWith("PlayerLoop")) continue;
                if (list.Count >= 900) break;
                list.Add((d.Category.Name, d.Name, new ProfilerRecorder(h, capacity, ProfilerRecorderOptions.Default | ProfilerRecorderOptions.SumAllSamplesInFrame)));
            }
            foreach (var m in list) m.Item3.Start();
            return list;
        }

        static List<string> SummariseMarkers(List<(string cat, string name, ProfilerRecorder rec)> markers, string sample)
        {
            var res = new List<(double avg, double max, string cat, string name)>(); var buf = new List<ProfilerRecorderSample>();
            foreach (var m in markers)
            {
                buf.Clear(); if (m.rec.Valid && m.rec.Count > 0) { m.rec.CopyTo(buf); if (buf.Count > 0) res.Add((buf.Average(s => s.Value) / 1e6, buf.Max(s => s.Value) / 1e6, m.cat, m.name)); }
                m.rec.Dispose();
            }
            var rows2 = new List<string> { $"      TOP MARKERS for '{sample}' (ms per frame, avg / max; nested markers overlap their parents, editor-only entries included, project ones are the class names):" };
            foreach (var r in res.OrderByDescending(x => x.avg).Take(40)) rows2.Add($"        {r.avg,7:0.00} / {r.max,7:0.00}  [{r.cat}] {r.name}");
            return rows2;
        }


        static Vector3 WorldFocus(CityAreaId id, Vector3 local) { if (!CityWorldLayout.Streamed(id)) return local; var o = CityWorldLayout.Offset(id); return local + new Vector3(o.x, 0, o.y); }

        static IEnumerator Measure()
        {
            EmptyFrames = 0;
            rows.Clear();
            var label = SessionState.GetString(RunKey + ".label", "run");
            var areas = SessionState.GetString(RunKey + ".areas", "A1,A2").Split(',');
            bool md = label.StartsWith("matchday"); if (md) areas = new[] { "A2" };
            rows.Add($"PERF RENDER '{label}' {DateTime.Now:s} (editor Play mode; the main camera is rendered explicitly into a 2400x1080 RenderTexture, the Game view is not needed; counters are ProfilerRecorder Render category; NOT device numbers)");
            rows.Add($"culler default: Enabled={NewCityRenderCuller.Enabled}, SmallPropShadowsOff={NewCityRenderCuller.SmallPropShadowsOff}, shadow follows zoom={CityQualityTiers.ShadowFollowsZoom} x{CityQualityTiers.ShadowZoomFactor}");
            yield return NewCityPlayRunner.Until(() => AreaLoader.Instance && !AreaLoader.Instance.IsLoading && AreaLoader.Instance.LoadsCompleted > 0, 30f);
            var loader = AreaLoader.Instance; var rig = CityCameraRig.Instance; var lighting = CityLightingManager.Instance;
            int vsyncWas = QualitySettings.vSyncCount, fpsWas = Application.targetFrameRate; QualitySettings.vSyncCount = 0; Application.targetFrameRate = -1;   // 23 Dec: frame ms was a flat vsync 16.7
            rows.Add("vsync off, targetFrameRate -1 during the run (restored at the end)");
            bool cullerWas = NewCityRenderCuller.Enabled, smallWas = NewCityRenderCuller.SmallPropShadowsOff, followWas = CityQualityTiers.ShadowFollowsZoom;
            foreach (var tag in areas)
            {
                if (!AreaTable.TryGetValue(tag.Trim(), out var a)) { rows.Add("unknown area " + tag); continue; }
                loader.Load(a.id);
                yield return NewCityPlayRunner.Until(() => !loader.IsLoading && loader.CurrentId == a.id, 90f);
                yield return .6f;
                lighting.Apply(CityLightingPresetId.MatchdayDusk);
                rows.Add("");
                if (md)
                {
                    // 23 Dec worst case: the matchday director exists (NewCityMatchdayLife adds ~110 pooled fans), every kit on the street (BuildUp/Pressure density)
                    var ar = loader.CurrentArea; var ctr = ar ? ar.GroundRect.center : Vector2.zero;
                    StadiumMatchdayActivity.Ensure(new Vector3(ctr.x, 0, ctr.y));
                    yield return NewCityPlayRunner.Until(() => UnityEngine.Object.FindObjectsByType<CityCrowd>(FindObjectsSortMode.None).Any(c => c.groups.Any(g => g.name.StartsWith("Matchday"))), 25f);
                    yield return 2f;
                    var life = UnityEngine.Object.FindFirstObjectByType<NewCityMatchdayLife>(); if (life) life.enabled = false;
                    var dens = CityCrowd.KitDensity; for (int i = 0; i < dens.Length; i++) dens[i] = 1f;
                    CityCrowd.WalkSpeedScale = 1.15f;
                    yield return 2.5f;
                    var crowds = UnityEngine.Object.FindObjectsByType<CityCrowd>(FindObjectsSortMode.None).Where(c => c.isActiveAndEnabled).ToList();
                    int fans = crowds.Sum(c => c.groups.Where(g => g.name.StartsWith("Matchday")).Sum(g => g.count)), total = crowds.Sum(c => c.groups.Sum(g => g.count));
                    rows.Add($"MATCHDAY WORST CASE: director on, KitDensity all 1, {fans} matchday fans of {total} crowd people, {crowds.Count} crowd component(s). Budget: draw calls < 250 and CPU main thread < 16 ms (editor, 2400x1080).");
                    foreach (var zoom in new[] { "default", "max" })
                    {
                        rig.SetDistance(zoom == "default" ? rig.DefaultDistance : rig.MaxZoom, true); rig.FocusOn(WorldFocus(a.id, a.focus), true); rig.ApplyPose(); NewCityHooligan.RefreshDisplayScale();
                        yield return .6f;
                        string zz = $"{tag} MATCHDAY {zoom} {rig.Distance:0}m"; CaptureMarkers = true;
                        yield return Sample(zz);
                        CaptureMarkers = false; bool ok = LastDraw < 250 && LastMainMs < 16;
                        rows.Add($"      BUDGET {(ok ? "PASS" : "FAIL")}: draw calls {LastDraw:0} (< 250), CPU main thread {LastMainMs:0.0} ms (< 16), frame {LastFrameMs:0.0} ms");
                        CityCrowd.MeshDistanceScale = 0f; yield return .3f; yield return Sample(zz + " + crowd impostors only");
                        rows.Add($"      with impostors only: draw calls {LastDraw:0}, CPU main thread {LastMainMs:0.0} ms");
                        CityCrowd.MeshDistanceScale = 1f;
                    }
                    if (life) life.enabled = true;
                    continue;
                }
                foreach (var zoom in new[] { "default", "max" })
                {
                    rig.SetDistance(zoom == "default" ? rig.DefaultDistance : rig.MaxZoom, true); rig.FocusOn(WorldFocus(a.id, a.focus), true); rig.ApplyPose(); NewCityHooligan.RefreshDisplayScale();
                    yield return .4f;
                    string z = $"{tag} {zoom} {rig.Distance:0}m";
                    foreach (var on in new[] { true, false })
                    {
                        NewCityRenderCuller.Enabled = on; if (!on) yield return .4f;
                        yield return Sample($"{z} culler {(on ? "ON " : "OFF")}");
                    }
                    NewCityRenderCuller.Enabled = true;
                    // single-switch probes (culler on): what each optimisation is worth at this view
                    NewCityRenderCuller.SmallPropShadowsOff = false; yield return .3f; yield return Sample($"{z} + small-prop shadows ON (old)");
                    NewCityRenderCuller.SmallPropShadowsOff = smallWas;
                    CityQualityTiers.ShadowFollowsZoom = false; yield return .3f; yield return Sample($"{z} + shadow distance fixed (old)");
                    CityQualityTiers.ShadowFollowsZoom = followWas;
                    CityCrowd.MeshDistanceScale = 0f; yield return .3f; yield return Sample($"{z} + crowd impostors only");
                    CityCrowd.MeshDistanceScale = 1f;
                    // 23 Dec GPU-vs-CPU probes (editor, URP runtime copy): if frame ms barely moves with a cheaper pixel path, the cost is CPU; if it drops, it is GPU fill/MSAA/shadows
                    if (zoom == "default" && GraphicsSettings.currentRenderPipeline is UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset urp)
                    {
                        int msWas = urp.msaaSampleCount; float rsWas = urp.renderScale, sdWas = urp.shadowDistance;
                        float pbWas = NewCityOutlines.PasserByDistance; NewCityOutlines.PasserByDistance = 0f; yield return .8f; yield return Sample($"{z} + passer-by rims off (probe)"); NewCityOutlines.PasserByDistance = 999f; yield return .8f; yield return Sample($"{z} + passer-by rims everywhere (probe)"); NewCityOutlines.PasserByDistance = pbWas;
                        NewCityOutlines.Enabled = false; yield return .8f; yield return Sample($"{z} + all outlines off (probe)"); NewCityOutlines.Enabled = true; yield return .8f;
                        urp.msaaSampleCount = 1; yield return .3f; yield return Sample($"{z} + MSAA off (GPU probe)"); urp.msaaSampleCount = msWas;
                        urp.renderScale = .7f; yield return .3f; yield return Sample($"{z} + render scale 0.7 (GPU probe)"); urp.renderScale = rsWas;
                        urp.shadowDistance = 0f; yield return .3f; yield return Sample($"{z} + shadows off (GPU probe)"); urp.shadowDistance = sdWas;
                    }
                }
            }
            QualitySettings.vSyncCount = vsyncWas; Application.targetFrameRate = fpsWas;
            NewCityRenderCuller.Enabled = cullerWas; NewCityRenderCuller.SmallPropShadowsOff = smallWas; CityQualityTiers.ShadowFollowsZoom = followWas; CityCrowd.MeshDistanceScale = 1f;
            rows.Add("");
            rows.Add(EmptyFrames > 0 ? $"FAILED: {EmptyFrames} sample(s) rendered an empty frame (see FAIL lines); the numbers above are not valid" : "done (every sample rendered > 10k triangles)");
        }

        // ------------------------------------------------------------------ GC attribution (Play mode)

        const string GcKey = "HM.NewCityPerfGc.Run";
        static NewCityPlayRunner gcRunner;
        static readonly List<string> gcRows = new List<string>();

        [InitializeOnLoadMethod]
        static void InitGc() { gcRunner = new NewCityPlayRunner(GcKey, GcMeasure, error => { if (error != null) gcRows.Add("ERROR " + error); File.WriteAllLines(Out + GcFile, gcRows.Select(x => CpuMode ? x.Replace("KB/frame", "ms PlayerLoop CPU/frame") : x)); }) { TimeoutSeconds = 1500 }; }

        static void GcBegin(string area)
        {
            SessionState.SetString(GcKey + ".area", area);
            File.WriteAllText(Out + GcFile, "RUNNING " + DateTime.Now.ToString("s"));
            gcRunner.Begin();
        }

        static bool CpuMode => SessionState.GetBool(GcKey + ".cpu", false);
        static string GcFile => CpuMode ? "perf-cpu.txt" : "perf-gc.txt";

        static IEnumerator GcWindow(Action<double> result, int frames = 45)
        {
            for (int i = 0; i < 12; i++) yield return null;
            bool cpu = CpuMode; var r = cpu ? ProfilerRecorder.StartNew(ProfilerCategory.Internal, "PlayerLoop") : ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame");
            var v = new List<double>(); int last = Time.frameCount;
            while (v.Count < frames) { yield return null; if (Time.frameCount == last) continue; last = Time.frameCount; if (r.Valid && r.Count > 0) v.Add(r.LastValue); }
            r.Dispose();
            result(v.Count == 0 ? double.NaN : cpu ? v.Average() / 1e6 : v.Average() / 1024.0);   // perf-cpu: PlayerLoop ns -> ms
        }

        /// <summary>Which script types allocate per frame? Switches every instance of one MonoBehaviour type off at a time (0.75 s), measures GC KB/frame, and ranks the saving against the baseline. Editor allocations stay in the baseline; the ranking is what matters. Types in UnityEngine.*, Unity.*, TMPro and the audio/camera rig are skipped.</summary>
        static IEnumerator GcMeasure()
        {
            gcRows.Clear();
            var tag = SessionState.GetString(GcKey + ".area", "A1");
            gcRows.Add($"GC ATTRIBUTION {tag} {DateTime.Now:s} (editor Play mode; KB/frame by switching one script type off at a time)");
            yield return NewCityPlayRunner.Until(() => AreaLoader.Instance && !AreaLoader.Instance.IsLoading && AreaLoader.Instance.LoadsCompleted > 0, 30f);
            if (AreaTable.TryGetValue(tag, out var a))
            {
                var loader = AreaLoader.Instance; loader.Load(a.id);
                yield return NewCityPlayRunner.Until(() => !loader.IsLoading && loader.CurrentId == a.id, 90f);
                var rig = CityCameraRig.Instance; rig.SetDistance(rig.DefaultDistance, true); rig.FocusOn(WorldFocus(a.id, a.focus), true); rig.ApplyPose();
                yield return 1f;
            }
            double baseline = double.NaN, baseline2 = double.NaN;
            yield return GcWindow(x => baseline = x);
            gcRows.Add($"baseline {baseline:0.0} KB/frame");
            var all = UnityEngine.Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Exclude, FindObjectsSortMode.None).Where(m => m && m.enabled).ToList();
            var skipNs = new[] { "UnityEngine", "Unity.", "TMPro", "UnityEditor" };
            var skipNames = new[] { "AudioListener", "GameFeedback", "MusicDirector", "CityCameraRig", "AreaLoader", "GameManager" };
            var groups = all.GroupBy(m => m.GetType()).Where(g => !skipNs.Any(s => (g.Key.Namespace ?? "").StartsWith(s)) && !skipNames.Contains(g.Key.Name)).ToList();
            var results = new List<(string type, int count, double saved)>();
            foreach (var g in groups)
            {
                var list = g.ToList();
                foreach (var m in list) if (m) m.enabled = false;
                double v = double.NaN;
                yield return GcWindow(x => v = x, 30);
                foreach (var m in list) if (m) m.enabled = true;
                results.Add((g.Key.FullName, list.Count, baseline - v));
            }
            // 23 Dec: the FLOOR. Every listed script type off at once: what is left is the engine, the editor (IMGUI, inspector, profiler), UI canvases and animators,
            // i.e. the part no project script can remove; baseline minus floor is what the project's own scripts allocate (spread wide, so single types stay small).
            double floor = double.NaN;
            var every = groups.SelectMany(g => g).Where(m => m).ToList();
            foreach (var m in every) m.enabled = false;
            yield return GcWindow(x => floor = x, 30);
            foreach (var m in every) if (m) m.enabled = true;
            gcRows.Add($"FLOOR (all {every.Count} project scripts off) {floor:0.0} KB/frame -> project scripts together allocate {baseline - floor:0.0} KB/frame; editor + engine {floor:0.0}");
            yield return GcWindow(x => baseline2 = x);
            gcRows.Add($"baseline after the sweep {baseline2:0.0} KB/frame (drift shows the noise floor; savings under ~0.3 KB are noise)");
            gcRows.Add("type | instances | KB/frame saved when switched off");
            foreach (var r in results.OrderByDescending(x => x.saved).Take(40)) gcRows.Add($"  {r.saved,7:0.00}  x{r.count,-4} {r.type}");
            gcRows.Add("done");
        }
    }
}
#endif
