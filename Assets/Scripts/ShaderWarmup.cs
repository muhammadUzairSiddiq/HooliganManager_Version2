using System.Collections;
using UnityEngine;

namespace HooliganManager
{
    /// <summary>
    /// Progressive shader warm-up from Resources/ShaderWarmup (a ShaderVariantCollection built by the editor command shader-warmup:build,
    /// A1-A4 + UI materials). Runs a few variants per frame (small time budget) while the splash / menus are up, so the first fight, FX or
    /// area load does not compile shaders mid-play. Loading screens may set Boost = true to spend more time per frame while they cover the view.
    /// </summary>
    public static class ShaderWarmup
    {
        public const string ResourcePath = "ShaderWarmup";
        public static bool Done { get; private set; }
        public static bool Running { get; private set; }
        public static float Progress { get; private set; }
        public static bool Boost;
        public static float Milliseconds { get; private set; }
        static ShaderVariantCollection svc;

        /// <summary>Starts once (idempotent). Safe when the collection is missing.</summary>
        public static void Begin(MonoBehaviour host)
        {
            if (Done || Running || !host) return;
            svc = Resources.Load<ShaderVariantCollection>(ResourcePath);
            if (!svc || svc.variantCount == 0) { Done = true; Progress = 1f; return; }
            Running = true; host.StartCoroutine(Run());
        }

        static IEnumerator Run()
        {
            int total = svc.variantCount, step = 4;
            float t0 = Time.realtimeSinceStartup;
            yield return null;   // never in the first frame
            while (true)
            {
                float f = Time.realtimeSinceStartup;
                bool done = svc.WarmUpProgressively(step);
                Progress = svc.warmedUpVariantCount / (float)Mathf.Max(1, total);
                float ms = (Time.realtimeSinceStartup - f) * 1000f;
                // adapt the batch to the frame budget (3 ms normally, 14 ms while a loading screen covers the view)
                float budget = Boost ? 14f : 3f;
                step = ms > budget ? Mathf.Max(1, step / 2) : Mathf.Min(64, step + 2);
                if (done) break;
                yield return null;
            }
            Milliseconds = (Time.realtimeSinceStartup - t0) * 1000f;
            Done = true; Running = false; Progress = 1f;
            Debug.Log("[ShaderWarmup] " + total + " variants warmed in " + Milliseconds.ToString("F0") + " ms (wall, spread over frames)");
        }

        /// <summary>For loading transitions that must not reveal the scene before warm-up ends: yield return ShaderWarmup.WaitUntilDone(maxSeconds).</summary>
        public static IEnumerator WaitUntilDone(float maxSeconds)
        {
            float t = Time.unscaledTime; Boost = true;
            while (!Done && Time.unscaledTime - t < maxSeconds) yield return null;
            Boost = false;
        }
    }
}
