#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;

namespace HooliganManager.NewCity.EditorTools
{
    /// <summary>
    /// 23 Dec (perf-lane). Bridge: perf-build-win -> Windows 64 DEVELOPMENT build (no autoconnect profiler, no deep profiling, scripts debugging off) at
    /// Artifacts/Builds/PerfWin/HooliganPerf.exe from the enabled Build Settings scenes. PerfFrameLog (runtime) then writes fps / ms / CPU / GPU / draw calls / GC
    /// every 5 s to %USERPROFILE%/AppData/LocalLow/&lt;company&gt;/&lt;product&gt;/perf-frames.txt; F9 shows the last line on screen. Play A2 matchday and read the file.
    /// Result in Artifacts/Builds/perf-build-win.txt. Edit mode only, can take several minutes (run it in the background).
    /// </summary>
    public static class NewCityPerfBuild
    {
        public static bool Handles(string c) => c == "perf-build-win";

        public static void Run(string command)
        {
            if (EditorApplication.isPlaying) throw new InvalidOperationException("Stop play mode before building.");
            Directory.CreateDirectory("Artifacts/Builds/PerfWin");
            File.WriteAllText("Artifacts/Builds/perf-build-win.txt", "BUILDING " + DateTime.Now.ToString("s"));
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray(),
                locationPathName = "Artifacts/Builds/PerfWin/HooliganPerf.exe",
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.Development   // no ConnectWithProfiler, no EnableDeepProfilingSupport, no AllowDebugging
            });
            File.WriteAllText("Artifacts/Builds/perf-build-win.txt", $"{report.summary.result}\nErrors: {report.summary.totalErrors}\nWarnings: {report.summary.totalWarnings}\nSize: {report.summary.totalSize / (1024 * 1024)} MB\nOutput: {report.summary.outputPath}\n");
            if (report.summary.result != BuildResult.Succeeded) throw new InvalidOperationException("Windows perf build failed; see Editor.log");
        }
    }
}
#endif
