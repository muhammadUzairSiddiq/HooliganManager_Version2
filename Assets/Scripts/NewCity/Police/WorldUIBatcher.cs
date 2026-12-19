using System.Collections.Generic;
using UnityEngine;
using HooliganManager.NewCity.UI;

namespace HooliganManager.NewCity.Police
{
    /// <summary>
    /// 20 Dec, Police-mode budget: the WP12 on-map pieces (labels, rings, pins, arrows, tension discs) each build a small
    /// mesh on one of five shared materials. Drawn one renderer each, that is a draw call per piece. This merges, every
    /// frame after they face the camera, all live pieces of a material into one world-space mesh and draws that once.
    /// The pieces keep their components (picking, rebuilds, facing); only their own renderers stop drawing. Material
    /// render queues keep the order (ground 3010, solid 2460, text 2470, overlay 4000/4001). TextMeshPro text is left as is.
    /// </summary>
    [DefaultExecutionOrder(10000)]
    public sealed class WorldUIBatcher : MonoBehaviour
    {
        public int Pieces { get; private set; }
        public int Draws { get; private set; }

        readonly List<WorldUIElement> elements = new List<WorldUIElement>();
        readonly Dictionary<Material, List<CombineInstance>> groups = new Dictionary<Material, List<CombineInstance>>();
        readonly Dictionary<Material, Mesh> meshes = new Dictionary<Material, Mesh>();
        readonly HashSet<MeshRenderer> touched = new HashSet<MeshRenderer>();
        float nextScan;

        public static WorldUIBatcher Ensure(GameObject host) => host.GetComponent<WorldUIBatcher>() ?? host.AddComponent<WorldUIBatcher>();

        void LateUpdate()
        {
            if (Time.unscaledTime >= nextScan)
            {
                nextScan = Time.unscaledTime + .5f;
                elements.Clear();
                elements.AddRange(FindObjectsByType<WorldUIElement>(FindObjectsSortMode.None));
            }
            foreach (var l in groups.Values) l.Clear();
            int pieces = 0, layer = 0;
            foreach (var e in elements)
            {
                if (!e || !e.isActiveAndEnabled) continue;
                var r = e.GetComponent<MeshRenderer>(); var f = e.GetComponent<MeshFilter>();
                if (!r || !f || !f.sharedMesh || !r.sharedMaterial || f.sharedMesh.vertexCount == 0) continue;
                if (!r.enabled) continue;   // hidden by its owner
                if (!groups.TryGetValue(r.sharedMaterial, out var list)) { list = new List<CombineInstance>(); groups[r.sharedMaterial] = list; }
                list.Add(new CombineInstance { mesh = f.sharedMesh, transform = e.transform.localToWorldMatrix });
                r.forceRenderingOff = true; touched.Add(r);
                layer = e.gameObject.layer;
                pieces++;
            }
            int draws = 0;
            foreach (var kv in groups)
            {
                if (kv.Value.Count == 0) continue;
                if (!meshes.TryGetValue(kv.Key, out var m) || !m)
                {
                    m = new Mesh { name = "WorldUI batch " + kv.Key.name, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
                    m.MarkDynamic();
                    meshes[kv.Key] = m;
                }
                m.Clear();
                m.CombineMeshes(kv.Value.ToArray(), true, true);
                Graphics.DrawMesh(m, Matrix4x4.identity, kv.Key, layer, null, 0, null, false, false, false);
                draws++;
            }
            Pieces = pieces; Draws = draws;
        }

        void OnDestroy()
        {
            foreach (var r in touched) if (r) r.forceRenderingOff = false;
            foreach (var m in meshes.Values) if (m) Destroy(m);
        }
    }
}
