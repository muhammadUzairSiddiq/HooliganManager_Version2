#if UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace HooliganManager.NewCity.EditorTools
{
    /// <summary>
    /// Build-time draw-call reduction for a dressed area (WP8 part 3).
    /// The kit pieces are about 2,600 small LODGroups over only about 22 materials. Static batching
    /// interleaves their LOD levels in the shared buffers, so the visible pieces of one material split
    /// into hundreds of draw runs (A2: about 380 batches).
    /// This merges every static MeshRenderer into square cells:
    /// - per cell and LOD level, one mesh with a submesh per material, under one cell LODGroup;
    /// - the cell switches at the median distance of the pieces it replaced;
    /// - the cells start at the pieces' LOD1, because the pieces leave LOD0 within about 25-30 m,
    ///   closer than the RTS zoom;
    /// - plus one LOD-less mesh for the static pieces that had no LODGroup;
    /// - plus one shadow-only proxy per cell, built from the pieces' lowest LOD, so shadows cost one draw
    ///   per cascade instead of one per material.
    /// The replaced renderers are removed. Transforms, colliders and filters stay, so NavMesh, triggers
    /// and gameplay points are untouched. Meshes are saved to Assets/NewCity/Dressing/Combined/&lt;scene&gt;.asset.
    /// </summary>
    public static class NewCityCombine
    {
        public const string Folder = "Assets/NewCity/Dressing/Combined/";
        const int First = 1;
        const float RefSize = .25f;     // LODGroup.size as a fraction of the cell (see the thresholds)
        const float NearFactor = .2f;
        const float SmallProp = 2.5f;   // m, bounds size below which a prop leaves the far level
        const float FarFlat = 140f;     // m, 19 Dec: beyond this a cell draws flat (fog starts at 130 m at dusk)
        static readonly HashSet<string> FarKeep = new HashSet<string> { "M_Window_Glass", "M_Emissive_Lights", "M_Floodlight" };

        struct Piece { public Mesh mesh; public int sub; public Matrix4x4 m; }

        // Low-detail materials share one vertex-colour material in the merged meshes: average texture
        // colour x tint (x the piece's own vertex colour where the material uses it). Textured hero
        // materials (brick, slate, glass, window lights, signage, livery, paving) keep their own.
        static readonly HashSet<string> Flat = new HashSet<string> { "M_Metal_Dark", "M_Metal_Galvanised", "M_Concrete", "M_Roof_Flat", "GB_Marking", "M_Stadium_Red", "M_Fabric_Awning", "M_Grass", "M_Flag_White", "M_Asphalt", "M_Character", "M_Stone_Trim", "M_Wood_Paint" };
        static bool Hero(Renderer r) { for (var t = r.transform; t; t = t.parent) if (t.name.StartsWith("Church_")) return true; return false; }
        static bool IsFlat(Material m) => Flat.Contains(m.name) || m.name.StartsWith("M_Sign") || m.name == "M_Firm_Red" || m.name == "M_Police_Navy";   // plain sign boards too
        static readonly Dictionary<Material, Color> average = new Dictionary<Material, Color>();
        static readonly Dictionary<(Mesh, int, Material), Mesh> flatCache = new Dictionary<(Mesh, int, Material), Mesh>();
        static Material flatMat;

        static Material FlatMaterial()
        {
            if (flatMat) return flatMat;
            string p = Folder + "M_Combined_Flat.mat";
            flatMat = AssetDatabase.LoadAssetAtPath<Material>(p);
            if (!flatMat)
            {
                flatMat = new Material(Shader.Find("HooliganCity/Lit")) { name = "M_Combined_Flat", enableInstancing = true };
                flatMat.SetColor("_BaseColor", Color.white); flatMat.SetFloat("_VertexTint", 1); flatMat.SetFloat("_Smoothness", .25f); flatMat.SetFloat("_Metallic", 0);
                AssetDatabase.CreateAsset(flatMat, p);
            }
            return flatMat;
        }

        static Color Average(Material m)
        {
            if (average.TryGetValue(m, out var c)) return c;
            c = m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor") : Color.white;
            var tex = m.HasProperty("_BaseMap") ? m.GetTexture("_BaseMap") as Texture2D : null;
            string path = tex ? AssetDatabase.GetAssetPath(tex) : null;
            if (!string.IsNullOrEmpty(path) && (path.EndsWith(".png") || path.EndsWith(".jpg")))
            {
                var t = new Texture2D(2, 2);
                if (t.LoadImage(System.IO.File.ReadAllBytes(path)))
                {
                    var px = t.GetPixels32(); double r = 0, g = 0, b = 0; int step = Mathf.Max(1, px.Length / 65536), n = 0;
                    for (int i = 0; i < px.Length; i += step) { var lin = ((Color)px[i]).linear; r += lin.r; g += lin.g; b += lin.b; n++; }
                    c *= new Color((float)(r / n), (float)(g / n), (float)(b / n), 1).gamma;
                }
                Object.DestroyImmediate(t);
            }
            c.a = 1; average[m] = c; return c;
        }

        /// <summary>One submesh of a piece as its own mesh with the flat colour baked into vertex colours.</summary>
        static Mesh FlatPiece(Mesh mesh, int sub, Material mat)
        {
            if (flatCache.TryGetValue((mesh, sub, mat), out var m)) return m;
            var tris = mesh.GetTriangles(sub); var v = mesh.vertices; var n = mesh.normals; var col = mesh.colors;
            bool useOwn = col.Length == v.Length && mat.HasProperty("_VertexTint") && mat.GetFloat("_VertexTint") > .5f;
            var avg = Average(mat);
            var map = new Dictionary<int, int>(); var nv = new List<Vector3>(); var nn = new List<Vector3>(); var nc = new List<Color>(); var nt = new int[tris.Length];
            for (int i = 0; i < tris.Length; i++)
            {
                if (!map.TryGetValue(tris[i], out int k))
                {
                    k = nv.Count; map[tris[i]] = k; nv.Add(v[tris[i]]); nn.Add(n.Length == v.Length ? n[tris[i]] : Vector3.up);
                    var own = useOwn ? col[tris[i]] : Color.white;
                    nc.Add(new Color(avg.r * own.r, avg.g * own.g, avg.b * own.b, 1));
                }
                nt[i] = k;
            }
            m = new Mesh { indexFormat = nv.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            m.SetVertices(nv); m.SetNormals(nn); m.SetColors(nc); m.SetUVs(0, new Vector2[nv.Count]); m.SetTriangles(nt, 0);
            flatCache[(mesh, sub, mat)] = m; return m;
        }

        public static string Run(GameObject root, string sceneName, float cell = 64f)
        {
            var groups = root.GetComponentsInChildren<LODGroup>(false).Where(g => g.enabled).ToList();
            var handled = new HashSet<Renderer>();
            var buckets = new Dictionary<(int, int, int), Dictionary<Material, List<Piece>>>();   // (cx, cz, level) -> material -> pieces; level -1 = no LOD
            var shadows = new Dictionary<(int, int), List<Piece>>();
            var distances = new Dictionary<(int, int), List<float>[]>();
            Material shadowMat = null;
            int levels = Mathf.Clamp(groups.Count == 0 ? 1 : groups.Max(g => g.lodCount) - First, 1, 3);
            int removedGroups = 0;

            bool Ring(Transform t) { for (; t; t = t.parent) if (t.name.StartsWith("Backdrop ring")) return true; return false; }   // 25 Dec: never merged, the streamer hides its sides at a neighbour
            bool Usable(Renderer r) => !Ring(r.transform) && r is MeshRenderer && r.enabled && r.gameObject.activeInHierarchy &&
                GameObjectUtility.AnyStaticEditorFlagsSet(r.gameObject, StaticEditorFlags.BatchingStatic) &&
                r.TryGetComponent<MeshFilter>(out var f) && f.sharedMesh;
            (int, int) CellOf(Vector3 p) => (Mathf.FloorToInt(p.x / cell), Mathf.FloorToInt(p.z / cell));

            void Add(Renderer r, (int, int) c, int level)
            {
                if (r.shadowCastingMode == ShadowCastingMode.ShadowsOnly) return;
                var mesh = r.GetComponent<MeshFilter>().sharedMesh; var mats = r.sharedMaterials;
                bool hero = Hero(r);   // landmarks keep every texture
                var key = (c.Item1, c.Item2, level);
                if (!buckets.TryGetValue(key, out var byMat)) buckets[key] = byMat = new Dictionary<Material, List<Piece>>();
                for (int s = 0; s < mesh.subMeshCount; s++)
                {
                    var mat = mats[Mathf.Min(s, mats.Length - 1)]; if (!mat) continue;
                    if (IsFlat(mat) && !hero) { var fm = FlatMaterial(); if (!byMat.TryGetValue(fm, out var fl)) byMat[fm] = fl = new List<Piece>(); fl.Add(new Piece { mesh = FlatPiece(mesh, s, mat), sub = 0, m = r.localToWorldMatrix }); continue; }
                    if (!byMat.TryGetValue(mat, out var list)) byMat[mat] = list = new List<Piece>();
                    list.Add(new Piece { mesh = mesh, sub = s, m = r.localToWorldMatrix });
                }
            }
            void Shadow(Renderer r, (int, int) c, bool force = false)
            {
                if ((!force && r.shadowCastingMode == ShadowCastingMode.Off) || r.bounds.size.y < 3f) return;   // props under 3 m: no shadow proxy (bollards, benches, kerbs, cars)
                var mesh = r.GetComponent<MeshFilter>().sharedMesh;
                if (!shadows.TryGetValue(c, out var list)) shadows[c] = list = new List<Piece>();
                for (int s = 0; s < mesh.subMeshCount; s++) list.Add(new Piece { mesh = mesh, sub = s, m = r.localToWorldMatrix });
                if (!shadowMat) shadowMat = r.sharedMaterial;
            }

            foreach (var g in groups)
            {
                var lods = g.GetLODs(); if (lods.Length == 0) continue;
                var all = lods.SelectMany(l => l.renderers).Where(r => r).ToList();
                if (all.Count == 0 || !all.All(Usable)) continue;   // skinned / dynamic groups stay as they are
                var c = CellOf(g.transform.TransformPoint(g.localReferencePoint));
                if (!distances.TryGetValue(c, out var d)) distances[c] = d = Enumerable.Range(0, levels).Select(_ => new List<float>()).ToArray();
                var s3 = g.transform.lossyScale;
                float size = g.size * Mathf.Max(Mathf.Abs(s3.x), Mathf.Abs(s3.y), Mathf.Abs(s3.z));
                for (int level = 0; level < levels; level++)
                {
                    int src = Mathf.Min(level + First, lods.Length - 1);
                    // small props (bins, bollards, benches, cones) are culled from the far level (triangle budget)
                    if (!(level == levels - 1 && levels > 1 && size < SmallProp)) foreach (var r in lods[src].renderers) if (r) Add(r, c, level);
                    d[level].Add(size / Mathf.Max(1e-4f, lods[src].screenRelativeTransitionHeight));   // where the piece leaves this level
                }
                // shadow proxy from the lowest LOD that still casts (some tree LODs do not)
                int sl = lods.Length - 1;
                bool force = !lods[sl].renderers.Any(r => r && r.shadowCastingMode != ShadowCastingMode.Off);
                // e.g. trees: the low LOD has shadows off in the prefab; force its (cheap) shadow anyway
                foreach (var r in lods[sl].renderers) if (r) Shadow(r, c, force);
                foreach (var r in all) handled.Add(r);
                Object.DestroyImmediate(g); removedGroups++;
            }
            foreach (var r in root.GetComponentsInChildren<MeshRenderer>(false))
            {
                if (handled.Contains(r) || !Usable(r)) continue;
                var c = CellOf(r.bounds.center);
                // pieces without LODs go into every LOD mesh of their cell (one draw per material, not two)
                if (distances.ContainsKey(c)) { for (int level = 0; level < levels; level++) if (!(level == levels - 1 && levels > 1 && r.bounds.size.magnitude < SmallProp)) Add(r, c, level); }
                else Add(r, c, -1);
                Shadow(r, c); handled.Add(r);
            }

            // 19 Dec budget pass: one more cell level beyond FarFlat metres (past the dusk fog start). It is the last level's
            // geometry with every material except the emissive ones (lit windows, lamp heads, floodlights) flattened into
            // the vertex-colour material: a far cell costs 2-3 draws instead of ~9. Nearer cells are unchanged.
            int farLevel = levels;
            foreach (var k in buckets.Keys.Where(k => k.Item3 == levels - 1).ToList())
            {
                var far = new Dictionary<Material, List<Piece>>(); var fm = FlatMaterial();
                foreach (var kv in buckets[k])
                {
                    if (FarKeep.Contains(kv.Key.name)) { far[kv.Key] = kv.Value; continue; }
                    if (!far.TryGetValue(fm, out var fl)) far[fm] = fl = new List<Piece>();
                    if (kv.Key == fm) fl.AddRange(kv.Value);
                    else foreach (var p in kv.Value) fl.Add(new Piece { mesh = FlatPiece(p.mesh, p.sub, kv.Key), sub = 0, m = p.m });
                }
                buckets[(k.Item1, k.Item2, farLevel)] = far;
            }
            int meshLevels = levels + 1;

            var host = new GameObject($"Combined static ({cell:0} m cells)").transform; host.SetParent(root.transform, false);
            string path = Folder + sceneName + ".asset";
            System.IO.Directory.CreateDirectory(Folder);
            if (AssetDatabase.LoadMainAssetAtPath(path)) AssetDatabase.DeleteAsset(path);
            Mesh container = null; int meshes = 0, draws = 0; string lodSample = null;
            void Save(Mesh m) { if (!container) { container = m; AssetDatabase.CreateAsset(m, path); } else AssetDatabase.AddObjectToAsset(m, container); meshes++; }
            Mesh Merge(IEnumerable<Piece> pieces, string name)
            {
                var m = new Mesh { indexFormat = IndexFormat.UInt32, name = name };
                m.CombineMeshes(pieces.Select(p => new CombineInstance { mesh = p.mesh, subMeshIndex = p.sub, transform = p.m }).ToArray(), true, true, false);
                return m;
            }

            foreach (var cellKey in buckets.Keys.Select(k => (k.Item1, k.Item2)).Concat(shadows.Keys).Distinct().ToList())
            {
                var cellGo = new GameObject($"Cell {cellKey.Item1},{cellKey.Item2}"); cellGo.transform.SetParent(host, false);
                var lodRenderers = new List<Renderer>[meshLevels];
                for (int level = -1; level < meshLevels; level++)
                {
                    if (!buckets.TryGetValue((cellKey.Item1, cellKey.Item2, level), out var byMat)) continue;
                    var mats = byMat.Keys.ToList();
                    var parts = mats.Select(mat => new CombineInstance { mesh = Merge(byMat[mat], "part"), transform = Matrix4x4.identity }).ToArray();
                    var merged = new Mesh { indexFormat = IndexFormat.UInt32, name = $"{sceneName}_{cellKey.Item1}_{cellKey.Item2}_{(level < 0 ? "base" : "lod" + level)}" };
                    merged.CombineMeshes(parts, false, false, false);
                    foreach (var p in parts) Object.DestroyImmediate(p.mesh);
                    merged.RecalculateBounds(); Save(merged);
                    var go = new GameObject(level < 0 ? "Base" : "LOD" + level); go.transform.SetParent(cellGo.transform, false);
                    go.AddComponent<MeshFilter>().sharedMesh = merged;
                    var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterials = mats.ToArray();
                    mr.shadowCastingMode = ShadowCastingMode.Off; mr.reflectionProbeUsage = ReflectionProbeUsage.BlendProbes;
                    draws += mats.Count;
                    if (level >= 0) lodRenderers[level] = new List<Renderer> { mr };
                }
                if (shadows.TryGetValue(cellKey, out var casters) && shadowMat)
                {
                    var sm = Merge(casters, $"{sceneName}_{cellKey.Item1}_{cellKey.Item2}_shadow"); sm.RecalculateBounds(); Save(sm);
                    var sgo = new GameObject("Shadow caster (lowest LOD)"); sgo.transform.SetParent(cellGo.transform, false);
                    sgo.AddComponent<MeshFilter>().sharedMesh = sm;
                    var smr = sgo.AddComponent<MeshRenderer>(); smr.sharedMaterial = shadowMat; smr.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
                }
                if (lodRenderers[0] == null) continue;
                var lg = cellGo.AddComponent<LODGroup>();
                var used = lodRenderers.Where(x => x != null).SelectMany(x => x).ToList();
                var b = used.Select(r => r.bounds).Aggregate((x, y) => { x.Encapsulate(y); return x; });
                float cellSize = Mathf.Max(b.size.x, b.size.y, b.size.z);
                var d = distances[cellKey]; var lodArr = new List<LOD>(); float prev = 1f;
                for (int level = 0; level < levels; level++)
                {
                    if (lodRenderers[level] == null || d[level].Count == 0) break;
                    float median = d[level].OrderBy(x => x).ElementAt(d[level].Count / 2);
                    // the cell switches where its pieces switched (median distance). LOD heights cannot exceed 1, so the
                    // group's reference size is a quarter of the cell: thresholds stay in range under the narrow RTS field of view
                    // near level only to NearFactor of that distance: a whole cell switches at once, where its far part was culled piece by piece before
                    float h = Mathf.Min(RefSize * cellSize / Mathf.Max(1f, median * (level < levels - 1 ? NearFactor : 1f)), prev * .9f);
                    lodArr.Add(new LOD(h, lodRenderers[level].ToArray())); prev = h;
                }
                if (lodRenderers[farLevel] != null)
                {
                    if (lodArr.Count == levels)
                    {
                        // relative height at FarFlat metres under the game camera (vFOV 40, High LOD bias 1)
                        float hFar = RefSize * cellSize / (FarFlat * 2f * Mathf.Tan(20f * Mathf.Deg2Rad));
                        var last = lodArr[lodArr.Count - 1]; float before = lodArr.Count > 1 ? lodArr[lodArr.Count - 2].screenRelativeTransitionHeight : 1f;
                        hFar = Mathf.Min(hFar, before * .9f);
                        float lastH = last.screenRelativeTransitionHeight;
                        if (hFar > lastH * 1.1f) { lodArr[lodArr.Count - 1] = new LOD(hFar, last.renderers); lodArr.Add(new LOD(lastH, lodRenderers[farLevel].ToArray())); }
                        else lodArr.Add(new LOD(lastH * .9f, lodRenderers[farLevel].ToArray()));
                    }
                    else foreach (var r in lodRenderers[farLevel]) Object.DestroyImmediate(r.gameObject);   // never outside the LODGroup
                }
                lg.SetLODs(lodArr.ToArray()); lg.RecalculateBounds(); lg.size = RefSize * cellSize;
                lodSample ??= string.Join("/", lodArr.Select(l => l.screenRelativeTransitionHeight.ToString("0.000")));
            }
            foreach (var r in handled) Object.DestroyImmediate(r);
            foreach (var m in flatCache.Values) Object.DestroyImmediate(m); flatCache.Clear(); average.Clear();
            AssetDatabase.SaveAssets();
            return $"combine: {handled.Count} renderers / {removedGroups} LODGroups -> {meshes} cell meshes ({cell:0} m cells, {draws} material draws in total, cell LODs e.g. {lodSample})";
        }
    }
}
#endif
