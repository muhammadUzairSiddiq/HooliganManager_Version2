using System.Globalization;
using System.IO;
using Unity.Profiling;
using UnityEngine;

namespace HooliganManager.NewCity
{
    /// <summary>
    /// 23 Dec: frame-time log for DEVELOPMENT builds (Windows dev build, Android/iOS dev build) and the editor when started with -perflog.
    /// Every 5 seconds it appends one line to Application.persistentDataPath/perf-frames.txt (and Debug.Log): fps, avg/p95/max frame ms,
    /// FrameTiming CPU/GPU ms, draw calls, triangles, GC KB/frame, the area under the camera and the crowd size. Allocation-free after start.
    /// F9 (or a 4-finger tap) toggles a small on-screen readout. Not created in release builds unless the command line has -perflog.
    /// </summary>
    public sealed class PerfFrameLog : MonoBehaviour
    {
        const int Window = 300;
        readonly float[] ms = new float[Window]; readonly float[] sorted = new float[Window];
        int n; float windowStart; string path; string line = ""; bool show;
        ProfilerRecorder draw, tris, gc;
        readonly FrameTiming[] timing = new FrameTiming[1];
        double cpuSum, gpuSum; int timingN;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            bool wanted = Debug.isDebugBuild;
            foreach (var a in System.Environment.GetCommandLineArgs()) if (a == "-perflog") wanted = true;
            if (!wanted || FindFirstObjectByType<PerfFrameLog>()) return;
            var go = new GameObject("PerfFrameLog"); DontDestroyOnLoad(go); go.AddComponent<PerfFrameLog>();
        }

        void OnEnable()
        {
            path = Path.Combine(Application.persistentDataPath, "perf-frames.txt");
            draw = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Draw Calls Count");
            tris = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Triangles Count");
            gc = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame");
            windowStart = Time.unscaledTime;
            try { File.AppendAllText(path, $"--- {System.DateTime.Now:s} {Application.platform} {SystemInfo.graphicsDeviceName} {Screen.width}x{Screen.height} q{QualitySettings.GetQualityLevel()} ---\n"); } catch { }
        }

        void OnDisable() { draw.Dispose(); tris.Dispose(); gc.Dispose(); }

        void Update()
        {
            if (TogglePressed()) show = !show;
            ms[n++] = Time.unscaledDeltaTime * 1000f;
            if (FrameTimingManager.IsFeatureEnabled())
            {
                FrameTimingManager.CaptureFrameTimings();
                if (FrameTimingManager.GetLatestTimings(1, timing) > 0) { cpuSum += timing[0].cpuFrameTime; gpuSum += timing[0].gpuFrameTime; timingN++; }
            }
            if (n < Window && Time.unscaledTime - windowStart < 5f) return;
            System.Array.Copy(ms, sorted, n); System.Array.Sort(sorted, 0, n);
            float sum = 0; for (int i = 0; i < n; i++) sum += ms[i];
            float avg = sum / n, p95 = sorted[Mathf.Min(n - 1, (int)(n * .95f))], max = sorted[n - 1];
            var area = CityArea.Current;
            var ci = CultureInfo.InvariantCulture;
            line = string.Format(ci, "{0:HH:mm:ss} {1:0} fps  avg {2:0.0} p95 {3:0.0} max {4:0.0} ms  cpu {5:0.0} gpu {6:0.0}  draw {7} tris {8}k  GC {9:0.0} KB/f  area {10}",
                System.DateTime.Now, 1000f / avg, avg, p95, max, timingN > 0 ? cpuSum / timingN : 0, timingN > 0 ? gpuSum / timingN : 0,
                draw.Valid ? draw.LastValue : 0, tris.Valid ? tris.LastValue / 1000 : 0, gc.Valid ? gc.LastValue / 1024.0 : 0, area ? area.Code : "-");
            try { File.AppendAllText(path, line + "\n"); } catch { }
            Debug.Log("[PerfFrameLog] " + line);
            n = 0; windowStart = Time.unscaledTime; cpuSum = gpuSum = 0; timingN = 0;
        }

        // The project uses the Input System package only (legacy UnityEngine.Input throws): F9 or a 4-finger touch toggles the readout.
        static bool TogglePressed()
        {
#if ENABLE_INPUT_SYSTEM
            var kb = UnityEngine.InputSystem.Keyboard.current; if (kb != null && kb.f9Key.wasPressedThisFrame) return true;
            var ts = UnityEngine.InputSystem.Touchscreen.current;
            if (ts != null) { int down = 0; foreach (var t in ts.touches) if (t.press.isPressed) down++; if (down >= 4 && ts.touches[3].press.wasPressedThisFrame) return true; }
#endif
            return false;
        }

        void OnGUI()
        {
            if (!show || string.IsNullOrEmpty(line)) return;
            GUI.Label(new Rect(8, 8, Screen.width - 16, 24), line);
        }
    }
}
