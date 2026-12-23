using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace HooliganManager.UIKit.Wp15
{
    /// <summary>
    /// 23 Dec developer: "the minimap is too dark". A LITTLE lighter in both modes, frame kept:
    /// - Lift(feed): a soft light layer over the map texture (+~20% on the dark tones, contrast kept);
    /// - Register(cam): the walkable streets (NavMesh) are drawn light-grey and unlit, ONLY for the minimap cameras
    ///   (enabled in beginCameraRendering, off again after), so roads read lighter than blocks at night;
    /// - Outline(iconLayer): every unit dot / icon gets a 1 px dark outline (checked once a second, no per-frame allocation).
    /// </summary>
    public static class Wp15MinimapLook
    {
        public static bool Enabled = true;
        public static readonly Color RoadColor = new Color(.40f, .44f, .48f, 1f);

        static readonly List<Camera> cams = new List<Camera>();
        static MeshRenderer roads; static Mesh mesh; static int builtVerts = -1; static float nextCheck; static bool hooked;

        public static void Lift(RectTransform feed)
        {
            if (!Enabled || !feed || feed.Find("WP15 Lift")) return;
            var img = Wp15Ui.Image("WP15 Lift", feed, null, new Color(.82f, .88f, .95f, .13f)); Wp15Ui.Fill(img.rectTransform);
            img.raycastTarget = false;
        }

        public static void Outline(RectTransform iconLayer)
        {
            if (!Enabled || !iconLayer) return;
            if (!iconLayer.GetComponent<OutlineWatcher>()) iconLayer.gameObject.AddComponent<OutlineWatcher>();
        }

        public static void Register(Camera cam)
        {
            if (!Enabled || !cam) return;
            if (!cams.Contains(cam)) cams.Add(cam);
            if (!hooked) { hooked = true; RenderPipelineManager.beginCameraRendering += Begin; RenderPipelineManager.endCameraRendering += End; }
            EnsureRoads();
        }

        static void Begin(ScriptableRenderContext ctx, Camera cam)
        {
            bool mine = false;
            for (int i = cams.Count - 1; i >= 0; i--) { if (!cams[i]) { cams.RemoveAt(i); continue; } if (cams[i] == cam) mine = true; }
            if (!mine) return;
            EnsureRoads();
            if (roads) roads.enabled = true;
        }

        static void End(ScriptableRenderContext ctx, Camera cam) { if (roads && roads.enabled) roads.enabled = false; }

        static void EnsureRoads()
        {
            if (roads && Time.unscaledTime < nextCheck) return;
            nextCheck = Time.unscaledTime + 8f;   // the streamed city adds areas: rebuild when the NavMesh grew (8 s cadence, event-time allocation only)
            var tri = NavMesh.CalculateTriangulation();
            if (tri.vertices == null || tri.vertices.Length == 0) return;
            if (roads && tri.vertices.Length == builtVerts) return;
            builtVerts = tri.vertices.Length;
            if (!roads)
            {
                var go = new GameObject("WP15 Minimap roads"); Object.DontDestroyOnLoad(go); go.hideFlags = HideFlags.DontSave;
                mesh = new Mesh { name = "WP15 minimap roads", indexFormat = IndexFormat.UInt32 };
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                roads = go.AddComponent<MeshRenderer>();
                var sh = Shader.Find("Universal Render Pipeline/Unlit"); if (!sh) sh = Shader.Find("Sprites/Default");
                var mat = new Material(sh) { name = "WP15 minimap roads" };
                if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", RoadColor); mat.color = RoadColor;
                roads.sharedMaterial = mat; roads.shadowCastingMode = ShadowCastingMode.Off; roads.receiveShadows = false;
                roads.enabled = false;
            }
            var v = tri.vertices; for (int i = 0; i < v.Length; i++) v[i].y += .25f;   // just above the asphalt, under cars and people
            mesh.Clear(); mesh.vertices = v; mesh.triangles = tri.indices; mesh.RecalculateBounds();
        }

        sealed class OutlineWatcher : MonoBehaviour
        {
            readonly List<Graphic> list = new List<Graphic>(64);
            readonly HashSet<Graphic> done = new HashSet<Graphic>();
            float next;
            void Update()
            {
                if (Time.unscaledTime < next) return; next = Time.unscaledTime + 1f;
                GetComponentsInChildren(true, list);
                for (int i = 0; i < list.Count; i++)
                {
                    var g = list[i];
                    if (!g || !done.Add(g) || !(g is Image) || g.GetComponent<UnityEngine.UI.Outline>()) continue;
                    var o = g.gameObject.AddComponent<UnityEngine.UI.Outline>();
                    o.effectColor = new Color(0, 0, 0, .85f); o.effectDistance = new Vector2(1, -1);
                }
            }
        }
    }
}
