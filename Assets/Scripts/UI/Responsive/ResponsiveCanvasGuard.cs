using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace HooliganManager.UIKit
{
    /// <summary>
    /// 24 Dec developer: "on my phone buttons go off screen". One rule for every screen-space canvas, whoever built it (scene
    /// prefabs, old HUDs, popups): ScaleWithScreenSize, a 16:9 reference frame (Android landscape, as the Game view at 1920x1080 shows it)
    /// and Expand, so that frame is never cropped (WP15 2400x1350, LandscapeUI 1600x900, the rest 1920x1080: one 16:9 look). Wide phones scale by height, 4:3 tablets by width; the spare axis
    /// grows instead of cutting. Runs after each scene load and a few times after (HUDs build late). No per-frame cost.
    /// </summary>
    public static class ResponsiveCanvasGuard
    {
        static Host host;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Init()
        {
            SceneManager.sceneLoaded -= OnScene; SceneManager.sceneLoaded += OnScene;
            Kick();
        }

        static void OnScene(Scene s, LoadSceneMode m) => Kick();

        static void Kick()
        {
            if (!host) { var go = new GameObject("Responsive canvas guard"); Object.DontDestroyOnLoad(go); host = go.AddComponent<Host>(); }
            host.Schedule();
        }

        /// <summary>Applies the rule to every canvas scaler now. Returns how many were changed.</summary>
        public static int Sweep()
        {
            int n = 0;
            foreach (var s in Object.FindObjectsByType<CanvasScaler>(FindObjectsInactive.Include, FindObjectsSortMode.None)) if (Fix(s)) n++;
            return n;
        }

        public static bool Fix(CanvasScaler s)
        {
            if (!s) return false;
            var c = s.GetComponent<Canvas>();
            if (!c || !c.isRootCanvas || c.renderMode == RenderMode.WorldSpace) return false;
            bool changed = false;
            if (s.uiScaleMode != CanvasScaler.ScaleMode.ScaleWithScreenSize)   // ConstantPixelSize / PhysicalSize: same look at 1920x1080, scales with the phone
            { s.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; s.referenceResolution = CanvasScalerSetup.Reference; changed = true; }
            var r = CanvasScalerSetup.Frame169(s.referenceResolution);
            if ((r - s.referenceResolution).sqrMagnitude > .5f) { s.referenceResolution = r; changed = true; }
            if (s.screenMatchMode != CanvasScaler.ScreenMatchMode.Expand) { s.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand; changed = true; }
            return changed;
        }

        sealed class Host : MonoBehaviour
        {
            static readonly float[] After = { 0f, 1f, 3f, 8f };
            float start = -1f; int next;
            public void Schedule() { start = Time.unscaledTime; next = 0; }
            void Update()
            {
                if (start < 0f || next >= After.Length || Time.unscaledTime - start < After[next]) return;
                next++;
                int n = Sweep();
                if (n > 0 && Debug.isDebugBuild) Debug.Log("[Responsive] " + n + " canvas scaler(s) set to 16:9 Expand");
            }
        }
    }
}
