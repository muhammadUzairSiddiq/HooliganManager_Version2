using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;

namespace HooliganManager.NewCity
{
    /// <summary>
    /// 20 Dec draw-call budget: merges the static parts of a live kit model (a traffic car) into one mesh with one
    /// submesh per material, built once per model and shared by every copy. A car becomes a few draws instead of one
    /// per part plus one shadow per part; it looks the same. Parts that move or toggle are left out by the caller.
    /// </summary>
    public static class NewCityMeshMerge
    {
        static readonly Dictionary<string, (Mesh mesh, Material[] mats)> cache = new Dictionary<string, (Mesh, Material[])>();

        public static int Merge(Transform root, string key, System.Func<MeshRenderer, bool> keepApart = null)
        {
            var parts = root.GetComponentsInChildren<MeshRenderer>().Where(r => r.enabled && (keepApart == null || !keepApart(r))).ToList();
            // 25 Dec: only the nearest detail level goes into the merged body (all three used to lie inside each other); an unreadable mesh would merge into nothing, so then the model stays in parts
            var lower = LowerLods(root); parts.RemoveAll(lower.Contains);
            if (parts.Count < 2 || !Readable(parts)) return 0;
            key += ":" + parts.Count;
            if (!cache.TryGetValue(key, out var built))
            {
                var byMat = new Dictionary<Material, List<CombineInstance>>();
                var toLocal = root.worldToLocalMatrix;
                foreach (var r in parts)
                {
                    var f = r.GetComponent<MeshFilter>(); if (!f || !f.sharedMesh) continue;
                    var mats = r.sharedMaterials;
                    for (int s = 0; s < f.sharedMesh.subMeshCount && s < mats.Length; s++)
                    {
                        if (!mats[s]) continue;
                        if (!byMat.TryGetValue(mats[s], out var l)) { l = new List<CombineInstance>(); byMat[mats[s]] = l; }
                        l.Add(new CombineInstance { mesh = f.sharedMesh, subMeshIndex = s, transform = toLocal * r.localToWorldMatrix });
                    }
                }
                var perMat = new List<CombineInstance>(); var matList = new List<Material>();
                foreach (var kv in byMat)
                {
                    var part = new Mesh { indexFormat = IndexFormat.UInt32 };
                    part.CombineMeshes(kv.Value.ToArray(), true, true);
                    perMat.Add(new CombineInstance { mesh = part, transform = Matrix4x4.identity }); matList.Add(kv.Key);
                }
                var mesh = new Mesh { name = "Merged " + key, indexFormat = IndexFormat.UInt32 };
                mesh.CombineMeshes(perMat.ToArray(), false, true);
                mesh.RecalculateUVDistributionMetrics();   // 25 Dec: without it texture streaming keeps the blurriest mip (cars showed the atlas neighbours' green and white)
                foreach (var c in perMat) Object.Destroy(c.mesh);
                built = (mesh, matList.ToArray());
                cache[key] = built;
            }
            var go = new GameObject("Merged body");
            go.transform.SetParent(root, false);
            go.layer = root.gameObject.layer;
            go.AddComponent<MeshFilter>().sharedMesh = built.mesh;
            var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterials = built.mats;
            mr.shadowCastingMode = parts.Any(p => p.shadowCastingMode != ShadowCastingMode.Off) ? ShadowCastingMode.On : ShadowCastingMode.Off;
            foreach (var r in parts) r.enabled = false;
            foreach (var r in lower) r.enabled = false;
            foreach (var g in root.GetComponentsInChildren<LODGroup>()) g.enabled = false;
            return parts.Count;
        }

        /// <summary>Renderers that belong only to the lower detail levels (LOD1 and further).</summary>
        public static HashSet<Renderer> LowerLods(Transform root)
        {
            var low = new HashSet<Renderer>(); var near = new HashSet<Renderer>();
            foreach (var g in root.GetComponentsInChildren<LODGroup>())
            {
                var lods = g.GetLODs();
                for (int i = 0; i < lods.Length; i++) foreach (var r in lods[i].renderers) if (r) (i == 0 ? near : low).Add(r);
            }
            low.ExceptWith(near);
            return low;
        }

        static readonly HashSet<string> warned = new HashSet<string>();
        public static bool Readable(List<MeshRenderer> parts)
        {
            foreach (var r in parts)
            {
                var f = r.GetComponent<MeshFilter>();
                if (!f || !f.sharedMesh || f.sharedMesh.isReadable) continue;
                if (warned.Add(f.sharedMesh.name)) Debug.LogWarning($"[NewCity] {f.sharedMesh.name} has Read/Write off: not merged, stays in parts");
                return false;
            }
            return true;
        }
    }
}
