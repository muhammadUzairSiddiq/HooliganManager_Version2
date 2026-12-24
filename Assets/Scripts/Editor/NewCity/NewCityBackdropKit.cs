#if UNITY_EDITOR
using System.Collections.Generic;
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
    /// 24 Dec (perf-lane): the outer-edge backdrop ring built from the REAL kit buildings instead of procedural blocks.
    /// Terrace modules (2S near row, 3S far row) of the kit, taken at their lowest LOD, are combined per side into one mesh with one
    /// submesh per kit material (the shared brick / render / slate / glass atlas-style materials), plus a ground submesh (pavement,
    /// ring street, road exits) with the old vertex-colour material. Four renderers per area, named "Backdrop ring E/W/N/S" so the
    /// streamer's seam hiding keeps working. Sides are vertex-tinted slightly toward the haze colour with distance, so the ring melts
    /// into the fog. Generic: works for any area (A1-A8) from its ground rect and road exits; A5-A8 get it when their scenes are built.
    /// Bridge: ring-kit (report) / ring-kit:apply rebuilds the ring of every existing area scene in place, taking the road exits from
    /// the ring that is there. Result: Artifacts/NewCity/ring-kit.txt. Edit mode only.
    /// </summary>
    public static class NewCityBackdropKit
    {
        public static bool Handles(string c) => c.StartsWith("ring-kit");
        const string Folder = "Assets/NewCity/Art/Models/Buildings/";
        static readonly string[] Near = { "Terrace_2S_W5_Plain", "Terrace_2S_W5_Bay", "Terrace_2S_W4_Plain", "Terrace_2S_W6_Plain", "Terrace_2S_W5_Render", "Terrace_2S_W6_Bay", "Terrace_2S_W4_Render", "Terrace_2S_W5_Plain" };
        static readonly string[] Far = { "Terrace_3S_W5_Plain", "Terrace_3S_W5_Bay", "Terrace_3S_W6_Plain", "Terrace_3S_W4_Plain", "Terrace_3S_W5_Render", "Terrace_3S_W6_Bay", "Terrace_3S_W6_Render" };
        static readonly string[] Sides = { "W", "E", "S", "N" };   // sides 0..3, as the old ring: west, east, south, north
        static readonly Color Haze = new Color(.80f, .84f, .92f);

        public static bool Available => File.Exists(Folder + "Terrace_2S_W5_Plain.fbx") && File.Exists(Folder + "Terrace_3S_W5_Plain.fbx");

        sealed class Part { public Mesh mesh; public Material[] mats; public Matrix4x4 m; }
        static readonly Dictionary<string, List<Part>> cache = new Dictionary<string, List<Part>>();

        sealed class Bucket
        {
            public readonly List<Vector3> v = new List<Vector3>(); public readonly List<Vector3> n = new List<Vector3>();
            public readonly List<Vector2> uv = new List<Vector2>(); public readonly List<Color> c = new List<Color>(); public readonly List<int> t = new List<int>();
        }

        sealed class SideData
        {
            public readonly Bucket ground = new Bucket();
            public readonly Dictionary<Material, Bucket> kit = new Dictionary<Material, Bucket>();
            public int modules, kitTris;
        }

        static uint Hash(int a, int b) { unchecked { uint h = 2166136261u; h = (h ^ (uint)a) * 16777619u; h = (h ^ (uint)b) * 16777619u; h ^= h >> 13; h *= 0x5bd1e995u; h ^= h >> 15; return h; } }

        /// <summary>The lowest LOD that still has renderers, as (mesh, materials, matrix in model space).</summary>
        static List<Part> LowLod(string name)
        {
            if (cache.TryGetValue(name, out var cached)) return cached;
            var parts = new List<Part>();
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(Folder + name + ".fbx");
            if (model)
            {
                Renderer[] rs = null;
                var lg = model.GetComponentInChildren<LODGroup>(true);
                if (lg && lg.lodCount > 0)
                {
                    var lods = lg.GetLODs();
                    for (int i = lods.Length - 1; i >= 0 && (rs == null || rs.Length == 0); i--) rs = lods[i].renderers?.Where(r => r).ToArray();
                }
                if (rs == null || rs.Length == 0) rs = model.GetComponentsInChildren<MeshRenderer>(true).Where(r => !r.name.Contains("_LOD1") && !r.name.Contains("_LOD2")).Cast<Renderer>().ToArray();
                var inv = model.transform.worldToLocalMatrix;
                foreach (var r in rs)
                {
                    var mf = r.GetComponent<MeshFilter>(); if (!mf || !mf.sharedMesh) continue;
                    parts.Add(new Part { mesh = mf.sharedMesh, mats = r.sharedMaterials, m = inv * r.transform.localToWorldMatrix });
                }
            }
            cache[name] = parts; return parts;
        }

        static void AddQuad(Bucket b, Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, Color col)
        {
            var nn = Vector3.Cross(p1 - p0, p3 - p0); if (nn.y < 0) { var t = p1; p1 = p3; p3 = t; nn = -nn; }
            nn.Normalize(); int i = b.v.Count;
            b.v.Add(p0); b.v.Add(p1); b.v.Add(p2); b.v.Add(p3);
            for (int k = 0; k < 4; k++) { b.n.Add(Vector3.up); b.uv.Add(Vector2.zero); b.c.Add(col); }
            b.t.Add(i); b.t.Add(i + 2); b.t.Add(i + 1); b.t.Add(i); b.t.Add(i + 3); b.t.Add(i + 2);
        }

        static void AddPart(SideData sd, Part p, Matrix4x4 world, Color tint)
        {
            var mesh = p.mesh; var verts = mesh.vertices; var norm = mesh.normals; var uv = mesh.uv; var col = mesh.colors;
            for (int sm = 0; sm < mesh.subMeshCount; sm++)
            {
                var mat = p.mats[Mathf.Min(sm, p.mats.Length - 1)]; if (!mat) continue;
                if (!sd.kit.TryGetValue(mat, out var b)) { b = new Bucket(); sd.kit[mat] = b; }
                var idx = mesh.GetTriangles(sm); var map = new Dictionary<int, int>();
                foreach (int o in idx)
                {
                    if (!map.TryGetValue(o, out int ni))
                    {
                        ni = b.v.Count; map[o] = ni;
                        b.v.Add(world.MultiplyPoint3x4(verts[o]));
                        b.n.Add(norm.Length == verts.Length ? world.MultiplyVector(norm[o]).normalized : Vector3.up);
                        b.uv.Add(uv.Length == verts.Length ? uv[o] : Vector2.zero);
                        b.c.Add((col.Length == verts.Length ? col[o] : Color.white) * tint);
                    }
                    b.t.Add(ni);
                }
                sd.kitTris += idx.Length / 3;
            }
        }

        /// <summary>
        /// Builds the four ring renderers under <paramref name="host"/> (children of it, existing "Backdrop ring*" children removed first).
        /// exits: (side 0 W / 1 E / 2 S / 3 N, from, to) along the side. Returns a one-line summary.
        /// </summary>
        public static string Build(Transform host, Rect g, List<(int side, float a, float b)> exits, Material groundMat, string meshFolder, string meshPrefix, out int modules, out int tris)
        {
            modules = 0; tris = 0;
            for (int i = host.childCount - 1; i >= 0; i--) if (host.GetChild(i).name.StartsWith("Backdrop ring")) Object.DestroyImmediate(host.GetChild(i).gameObject);
            float depth = CityArea.BackdropDepth;
            Color pave = new Color(.42f, .41f, .40f), asphalt = new Color(.20f, .20f, .22f);
            var data = new SideData[4];
            for (int side = 0; side < 4; side++)
            {
                var sd = data[side] = new SideData();
                bool alongZ = side < 2;
                float s0 = alongZ ? g.yMin : g.xMin - depth, s1 = alongZ ? g.yMax : g.xMax + depth;
                float inner = side == 0 ? g.xMin : side == 1 ? g.xMax : side == 2 ? g.yMin : g.yMax, dir = side == 0 || side == 2 ? -1f : 1f;
                Vector3 P(float along, float outward) => alongZ ? new Vector3(inner + dir * outward, 0, along) : new Vector3(along, 0, inner + dir * outward);
                void Ground(float a0, float a1, float o0, float o1, Color col, float y)
                {
                    var p0 = P(a0, o0); var p1 = P(a1, o0); var p2 = P(a1, o1); var p3 = P(a0, o1); p0.y = p1.y = p2.y = p3.y = y;
                    AddQuad(sd.ground, p0, p1, p2, p3, col);
                }
                Ground(s0, s1, 0, depth + 6f, pave, -.01f);
                var mine = exits.Where(e => e.side == side).ToList();
                var gaps = mine.Select(e => (a: e.a - 3f, b: e.b + 3f)).ToList();
                foreach (var e in mine) Ground(e.a, e.b, -16f, depth + 6f, asphalt, .012f);
                Ground(s0, s1, 16f, 23f, asphalt, .006f);
                // kit rows: near row frontage at 3 m out (2 storeys), far row frontage at 24 m out (3 storeys), all facing the area
                foreach (var (front, names) in new[] { (3f, Near), (24f, Far) })
                {
                    float a = s0; int k = 0;
                    while (a < s1 - 4f)
                    {
                        var name = names[(int)(Hash(side * 100 + (int)front, k / 4) % (uint)names.Length)];
                        int w = name.Contains("_W4_") ? 4 : name.Contains("_W6_") ? 6 : 5;
                        float b = a + w; k++;
                        int gi = gaps.FindIndex(x => x.b > a && x.a < b);
                        if (gi >= 0) { a = Mathf.Max(b, gaps[gi].b); continue; }
                        var parts = LowLod(name);
                        if (parts.Count > 0)
                        {
                            // frame of the footprint rect: frontage on its inner (area-facing) edge, as NewCityDressing.Frame
                            Rect r; Vector3 origin, d; float yaw;
                            float o0 = front, o1 = front + (front < 10f ? 12f : 20f);
                            if (side == 0) { r = Rect.MinMaxRect(inner - o1, s0, inner - o0, s1); origin = new Vector3(r.xMax, 0, r.yMin); d = Vector3.forward; yaw = -90f; }
                            else if (side == 1) { r = Rect.MinMaxRect(inner + o0, s0, inner + o1, s1); origin = new Vector3(r.xMin, 0, r.yMax); d = Vector3.back; yaw = 90f; }
                            else if (side == 2) { r = Rect.MinMaxRect(s0, inner - o1, s1, inner - o0); origin = new Vector3(r.xMax, 0, r.yMax); d = Vector3.left; yaw = 180f; }
                            else { r = Rect.MinMaxRect(s0, inner + o0, s1, inner + o1); origin = new Vector3(r.xMin, 0, r.yMin); d = Vector3.right; yaw = 0f; }
                            var pos = origin + d * (d.x < 0f || d.z < 0f ? s1 - b : a - s0);
                            var rot = Quaternion.Euler(0, yaw + 180f, 0);
                            float far = Mathf.InverseLerp(0f, depth, front + 6f);
                            var tint = Color.Lerp(Color.white, Haze, .12f + .30f * far);
                            var world = Matrix4x4.TRS(pos, rot, Vector3.one);
                            foreach (var p in parts) AddPart(sd, p, world * p.m, tint);
                            sd.modules++;
                        }
                        bool alley = Hash(side, k) % 9 == 0;
                        a = b + (alley ? 6f : 0f);
                    }
                }
                modules += sd.modules;
            }
            Directory.CreateDirectory(meshFolder);
            var sbLog = new StringBuilder();
            for (int side = 0; side < 4; side++)
            {
                // 24 Dec draw-call budget (wp10-a3 285 calls): the ring is a far backdrop, so every kit material is flattened to its average
                // colour and merged with the ground into ONE submesh on the vertex-colour backdrop material = 1 draw call per ring side.
                var sd = data[side]; var mats = new List<Material> { groundMat };
                var merged = new Bucket();
                void Append(Bucket src, Color mul)
                {
                    int o = merged.v.Count; merged.v.AddRange(src.v); merged.n.AddRange(src.n); merged.uv.AddRange(src.uv);
                    foreach (var cc in src.c) merged.c.Add(cc * mul);
                    foreach (int i in src.t) merged.t.Add(i + o);
                }
                Append(sd.ground, Color.white);
                foreach (var kv in sd.kit.OrderBy(x => x.Key.name)) Append(kv.Value, AverageColour(kv.Key));
                var buckets = new List<Bucket> { merged };
                var mesh = new Mesh { name = "Backdrop ring " + Sides[side], indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
                var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var c = new List<Color>();
                foreach (var b in buckets) { v.AddRange(b.v); n.AddRange(b.n); uv.AddRange(b.uv); c.AddRange(b.c); }
                mesh.SetVertices(v); mesh.SetNormals(n); mesh.SetUVs(0, uv); mesh.SetColors(c);
                mesh.subMeshCount = buckets.Count; int baseV = 0;
                for (int s = 0; s < buckets.Count; s++)
                {
                    mesh.SetTriangles(buckets[s].t.Select(i => i + baseV).ToList(), s); baseV += buckets[s].v.Count;
                }
                mesh.RecalculateBounds();
                string path = meshFolder + "/" + meshPrefix + Sides[side] + ".asset";
                AssetDatabase.DeleteAsset(path); AssetDatabase.CreateAsset(mesh, path);
                var go = new GameObject("Backdrop ring " + Sides[side]); go.transform.SetParent(host, false);
                GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic | StaticEditorFlags.ReflectionProbeStatic);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterials = mats.ToArray();
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; mr.receiveShadows = true;
                mr.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off; mr.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
                int tr = buckets.Sum(b => b.t.Count) / 3; tris += tr;
                sbLog.Append($"{Sides[side]}: {sd.modules} modules, {tr / 1000.0:0.0}k tris, 1 draw call; ");
            }
            return sbLog.ToString();
        }

        static readonly Dictionary<Material, Color> avg = new Dictionary<Material, Color>();
        /// <summary>Material base colour times the average colour of its albedo texture (GPU downsample), for the flattened far ring.</summary>
        static Color AverageColour(Material m)
        {
            if (avg.TryGetValue(m, out var c)) return c;
            c = m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor") : Color.white; c.a = 1f;
            var tex = m.HasProperty("_BaseMap") ? m.GetTexture("_BaseMap") : m.HasProperty("_MainTex") ? m.GetTexture("_MainTex") : null;
            if (tex)
            {
                var rt = RenderTexture.GetTemporary(8, 8, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
                var prev = RenderTexture.active;
                Graphics.Blit(tex, rt); RenderTexture.active = rt;
                var t2 = new Texture2D(8, 8, TextureFormat.RGBA32, false, true); t2.ReadPixels(new Rect(0, 0, 8, 8), 0, 0); t2.Apply();
                RenderTexture.active = prev; RenderTexture.ReleaseTemporary(rt);
                Color s = Color.black; foreach (var p in t2.GetPixels()) s += p; s /= 64f; s.a = 1f;
                Object.DestroyImmediate(t2);
                c *= s;
            }
            avg[m] = c; return c;
        }

        static Material GroundMaterial()
        {
            string path = "Assets/NewCity/Dressing/M_Backdrop.mat";
            return AssetDatabase.LoadAssetAtPath<Material>(path);
        }

        // ------------------------------------------------------------------ bridge: rebuild existing scenes

        /// <summary>Road exits taken from the ring that is in the scene: asphalt quads at y 0.012 that reach out beyond the area.</summary>
        static List<(int side, float a, float b)> ExitsFrom(Transform host, Rect g)
        {
            var found = new List<float>[4]; for (int i = 0; i < 4; i++) found[i] = new List<float>();
            float hw = g.width * .5f, hd = g.height * .5f; var c = g.center;
            foreach (var mf in host.GetComponentsInChildren<MeshFilter>(true))
            {
                if (!mf.sharedMesh) continue;
                var mesh = mf.sharedMesh; var verts = mesh.vertices; var m = mf.transform.localToWorldMatrix; var seen = new HashSet<int>();
                for (int s = 0; s < mesh.subMeshCount; s++) foreach (int i in mesh.GetTriangles(s)) seen.Add(i);
                foreach (int i in seen)
                {
                    var p = m.MultiplyPoint3x4(verts[i]);
                    if (p.y < .0115f || p.y > .0125f) continue;
                    float ex = (p.x - c.x) / hw, ez = (p.z - c.y) / hd;
                    if (Mathf.Max(Mathf.Abs(ex), Mathf.Abs(ez)) < 1.15f) continue;
                    int side = Mathf.Abs(ex) > Mathf.Abs(ez) ? (ex > 0 ? 1 : 0) : (ez > 0 ? 3 : 2);
                    float along = side < 2 ? p.z : p.x;
                    if (!found[side].Any(x => Mathf.Abs(x - along) < .05f)) found[side].Add(along);
                }
            }
            var exits = new List<(int, float, float)>();
            for (int s = 0; s < 4; s++) { found[s].Sort(); for (int i = 0; i + 1 < found[s].Count; i += 2) exits.Add((s, found[s][i], found[s][i + 1])); }
            return exits;
        }

        public static void Run(string command)
        {
            if (EditorApplication.isPlaying) { Debug.LogError("[ring-kit] edit mode only"); return; }
            bool apply = command.EndsWith(":apply");
            var sb = new StringBuilder("ring-kit " + (apply ? "APPLY" : "report") + System.DateTime.Now.ToString(" HH:mm") + $" (kit available: {Available})\n");
            if (!Available) { sb.AppendLine("  kit buildings missing, nothing to do"); Finish(sb); return; }
            string back = SceneManager.GetActiveScene().path;
            if (apply && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var gm = GroundMaterial();
            foreach (var e in CityAreaCatalog.All)
            {
                if (!File.Exists(e.ScenePath)) { sb.AppendLine("  " + e.Code + " scene missing"); continue; }
                var core = EditorSceneManager.OpenScene(e.ScenePath, OpenSceneMode.Single);
                var area = core.GetRootGameObjects().Select(r => r.GetComponentInChildren<CityArea>(true)).FirstOrDefault(a => a);
                if (!area) { sb.AppendLine("  " + e.Code + " no CityArea"); continue; }
                var g = area.GroundRect;
                var scenes = new List<string> { e.ScenePath }; if (File.Exists(e.VisualPath)) scenes.Add(e.VisualPath);
                bool done = false;
                foreach (var sp in scenes)
                {
                    var sc = sp == e.ScenePath ? core : EditorSceneManager.OpenScene(sp, OpenSceneMode.Single);
                    Transform host = null;
                    host = sc.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Transform>(true)).FirstOrDefault(t => t.name == "Backdrop ring (visual only)");
                    if (!host) continue;
                    var exits = ExitsFrom(host, g);
                    sb.AppendLine($"  {e.Code} ({System.IO.Path.GetFileName(sp)}): ring found, {exits.Count} road exits read from it");
                    done = true;
                    if (!apply) continue;
                    string folder = "Assets/NewCity/Scenes/" + e.Scene;
                    sb.AppendLine("    " + Build(host, g, exits, gm, folder, "BackdropRing_", out int mod, out int tris) + $"total {mod} modules, {tris / 1000}k tris");
                    EditorSceneManager.MarkSceneDirty(sc); EditorSceneManager.SaveScene(sc);
                }
                if (!done) sb.AppendLine("  " + e.Code + " no backdrop ring host found");
            }
            if (apply) AssetDatabase.SaveAssets();
            if (!string.IsNullOrEmpty(back) && File.Exists(back)) EditorSceneManager.OpenScene(back, OpenSceneMode.Single);
            Finish(sb);
        }

        static void Finish(StringBuilder sb)
        {
            Directory.CreateDirectory("Artifacts/NewCity");
            File.WriteAllText("Artifacts/NewCity/ring-kit.txt", sb.ToString());
            Debug.Log(sb.ToString());
        }
    }
}
#endif
