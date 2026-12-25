using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

namespace HooliganManager.NewCity
{
    /// <summary>
    /// 20 Dec mobile render budget for the new city (Hooligan and Police). Runs by itself whenever a NewCity area
    /// scene is loaded; does nothing in the old city or the menus.
    /// - Far clip follows the frame: the camera only reaches a little past the ground under the top of the screen
    ///   (the old Hooligan camera drew to 2500 m, the persistent rig to 700 m).
    /// - Distance culling: static area renderers whose bounds are farther from the ground focus than the frame
    ///   reaches are switched off with <see cref="Renderer.forceRenderingOff"/>, which also drops them from the shadow
    ///   map (frustum culling alone still renders off-screen shadow casters). Small props (lamps, bins, bollards)
    ///   stop a little earlier, where they are only a few pixels high. Everything inside the frame is untouched,
    ///   so close-up quality does not change. forceRenderingOff is separate from Renderer.enabled, so systems that
    ///   hide buildings themselves (camera passing through a roof) keep working.
    /// - Moving things (characters, vehicles, anything with an Animator, NavMeshAgent or Rigidbody), UI, ground and
    ///   road slabs are never touched.
    /// </summary>
    [DefaultExecutionOrder(10000)]
    public sealed class NewCityRenderCuller : MonoBehaviour
    {
        public static NewCityRenderCuller Instance { get; private set; }
        /// <summary>Switch for A/B captures and the perf check.</summary>
        public static bool Enabled = true;

        /// <summary>22 Dec: small props (bins, bollards, lamps, signs: bounds radius below <see cref="ShadowRadius"/>) stop casting shadows; a shadow under 0.6 m is a pixel or two at the game zoom and each caster costs a shadow-pass draw. Runtime only (restored on disable); switch for A/B.</summary>
        public static bool SmallPropShadowsOff = true;
        public const float ShadowRadius = .6f;
        public int ShadowsOff { get; private set; }

        const float SmallRadius = 1.6f, HugeRadius = 45f, Margin = 12f;
        const float SmallShare = .78f;   // small props stop at 78% of the frame reach
        const int Slices = 4;            // a quarter of the list is checked each frame

        readonly List<Renderer> renderers = new List<Renderer>(4096);
        readonly List<Vector3> centres = new List<Vector3>(4096);
        readonly List<float> radii = new List<float>(4096);
        readonly List<UnityEngine.Rendering.ShadowCastingMode> shadowModes = new List<UnityEngine.Rendering.ShadowCastingMode>(4096);
        static readonly Vector3[] Corners = { new Vector3(0, 1), new Vector3(1, 1), new Vector3(0, 0), new Vector3(1, 0) };   // 22 Dec: was a new Vector3[4] every frame
        readonly HashSet<int> scenes = new HashSet<int>(), nowScenes = new HashSet<int>();
        int slice; float nextScan; bool anyArea;

        public int Tracked => renderers.Count;
        public int Culled { get; private set; }
        public float Reach { get; private set; }
        public Vector3 Focus { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (Instance) return;
            var go = new GameObject("NewCity Render Culler");
            DontDestroyOnLoad(go);
            Instance = go.AddComponent<NewCityRenderCuller>();
        }

        static bool IsArea(Scene s) => s.IsValid() && s.isLoaded && s.name.StartsWith("NewCity_A");

        void Update()
        {
            if (Time.unscaledTime < nextScan) return;
            nextScan = Time.unscaledTime + 1.5f;
            var now = nowScenes; now.Clear();   // 23 Dec: reused (a new HashSet every 1.5 s)
            for (int i = 0; i < SceneManager.sceneCount; i++) { var s = SceneManager.GetSceneAt(i); if (IsArea(s)) now.Add(s.GetHashCode()); }
            anyArea = now.Count > 0;
            if (now.SetEquals(scenes)) { PruneDestroyed(); return; }
            scenes.Clear(); scenes.UnionWith(now);
            Rescan();
        }

        void PruneDestroyed()
        {
            for (int i = renderers.Count - 1; i >= 0; i--)
                if (!renderers[i]) { renderers.RemoveAt(i); centres.RemoveAt(i); radii.RemoveAt(i); shadowModes.RemoveAt(i); }
        }

        void Rescan()
        {
            RestoreShadows();
            foreach (var r in renderers) if (r) r.forceRenderingOff = false;
            renderers.Clear(); centres.Clear(); radii.Clear(); shadowModes.Clear();
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                var s = SceneManager.GetSceneAt(i);
                if (!IsArea(s)) continue;
                foreach (var root in s.GetRootGameObjects())
                    foreach (var r in root.GetComponentsInChildren<MeshRenderer>(true))
                    {
                        if (!Eligible(r)) continue;
                        var b = r.bounds;
                        renderers.Add(r); centres.Add(b.center); radii.Add(b.extents.magnitude); shadowModes.Add(r.shadowCastingMode);
                    }
            }
        }

        static bool Eligible(Renderer r)
        {
            if (r.gameObject.layer == 5) return false;                       // UI
            if (r.GetComponentInParent<CityTraffic>(true)) return false;     // 25 Dec: moving cars were hidden by the distance of their START position
            if (r.bounds.extents.magnitude > HugeRadius) return false;       // ground, road slabs, merged blocks
            if (r.GetComponentInParent<Animator>(true) || r.GetComponentInParent<NavMeshAgent>(true) || r.GetComponentInParent<Rigidbody>(true)) return false;
            if (r.GetComponentInParent<UI.WorldUIElement>(true)) return false;
            return true;
        }

        void LateUpdate()
        {
            var cam = Camera.main;
            if (!anyArea || !cam) return;
            // ground under the screen centre and how far the frame reaches beyond it (top corners)
            if (!Ground(cam, new Vector3(.5f, .5f), out var focus)) focus = cam.transform.position + Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up).normalized * 40f;
            focus.y = 0; Focus = focus;
            float reach = 0, farthest = 0;
            foreach (var v in Corners)
            {
                if (Ground(cam, v, out var hit))
                {
                    reach = Mathf.Max(reach, Flat(hit - focus));
                    farthest = Mathf.Max(farthest, Vector3.Distance(cam.transform.position, hit));
                }
                else { reach = Mathf.Max(reach, 260f); farthest = Mathf.Max(farthest, 300f); }
            }
            Reach = reach;
            if (Enabled) cam.farClipPlane = Mathf.Clamp(farthest * 1.1f + 25f, 80f, 320f);

            if (renderers.Count == 0) return;
            ApplySmallShadows();
            int n = renderers.Count, per = (n + Slices - 1) / Slices, start = slice * per, end = Mathf.Min(n, start + per);
            slice = (slice + 1) % Slices;
            float bigReach = reach + Margin, smallReach = reach * SmallShare + Margin;
            int culled = 0;
            for (int i = start; i < end; i++)
            {
                var r = renderers[i]; if (!r) continue;
                float rad = radii[i];
                float d = Flat(centres[i] - focus) - rad;
                bool off = Enabled && d > (rad < SmallRadius ? smallReach : bigReach);
                if (r.forceRenderingOff != off) r.forceRenderingOff = off;
            }
            if (slice == 0) { for (int i = 0; i < n; i++) if (renderers[i] && renderers[i].forceRenderingOff) culled++; Culled = culled; }
        }

        bool shadowsApplied;
        /// <summary>Applies or restores the small-prop shadow switch when <see cref="SmallPropShadowsOff"/> changes (cheap bool compare per frame).</summary>
        void ApplySmallShadows()
        {
            bool want = SmallPropShadowsOff;
            if (want == shadowsApplied) return;
            shadowsApplied = want; int n = 0;
            for (int i = 0; i < renderers.Count; i++)
            {
                var r = renderers[i]; if (!r || radii[i] >= ShadowRadius) continue;
                if (want && shadowModes[i] != UnityEngine.Rendering.ShadowCastingMode.Off) { r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; n++; }
                else if (!want) r.shadowCastingMode = shadowModes[i];
            }
            ShadowsOff = want ? n : 0;
        }

        void RestoreShadows()
        {
            for (int i = 0; i < renderers.Count; i++) if (renderers[i] && radii[i] < ShadowRadius) renderers[i].shadowCastingMode = shadowModes[i];
            shadowsApplied = false; ShadowsOff = 0;
        }

        static float Flat(Vector3 v) { v.y = 0; return v.magnitude; }

        static bool Ground(Camera cam, Vector3 viewport, out Vector3 hit)
        {
            var ray = cam.ViewportPointToRay(viewport);
            hit = default;
            if (ray.direction.y > -.02f) return false;
            float t = -ray.origin.y / ray.direction.y;
            if (t < 0 || t > 2000f) return false;
            hit = ray.origin + ray.direction * t;
            return true;
        }

        void OnDisable()
        {
            RestoreShadows();
            foreach (var r in renderers) if (r) r.forceRenderingOff = false;
        }
    }
}
