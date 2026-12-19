#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Unity.Profiling;
using Unity.Profiling.LowLevel.Unsafe;
using UnityEditor;
using UnityEngine;

namespace HooliganManager.NewCity.EditorTools
{
    /// <summary>
    /// 19 Dec (developer: "gameplay is very laggy"): an editor Play-mode CPU sample at the default view. Records the main
    /// thread frame time, GC allocation per frame and every Scripts / Animation / AI / Physics marker for a window of
    /// frames (ProfilerRecorder, no Profiler window needed), then writes Artifacts/NewCity/perf-{label}.txt with the
    /// frame-time average / p95 / max, spikes over 33 ms and the 15 most expensive markers. Editor numbers include
    /// editor overhead: they rank costs, they are not device frame times.
    /// </summary>
    public static class NewCityPerf
    {
        const int Frames = 300;
        static readonly List<(string name, ProfilerRecorder rec)> markers = new List<(string, ProfilerRecorder)>();
        static ProfilerRecorder mainThread, gcAlloc, gcCount;
        static string label; static int startFrame, lastFrame; static bool running;
        // 20 Dec: the recorder ring returned only ~5 samples at Stop, so the core numbers are now read every frame (LastValue).
        static readonly List<double> ftLive = new List<double>(), gcLive = new List<double>(), gcnLive = new List<double>();

        public static bool Running => running;

        public static void Begin(string name)
        {
            if (running || !EditorApplication.isPlaying) return;
            label = name; running = true; startFrame = lastFrame = Time.frameCount; ftLive.Clear(); gcLive.Clear(); gcnLive.Clear();
            mainThread = ProfilerRecorder.StartNew(ProfilerCategory.Internal, "Main Thread", Frames);
            gcAlloc = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame", Frames);
            gcCount = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocation In Frame Count", Frames);
            var handles = new List<ProfilerRecorderHandle>();
            ProfilerRecorderHandle.GetAvailable(handles);
            var wanted = new HashSet<ushort> { (ushort)ProfilerCategory.Scripts, (ushort)ProfilerCategory.Animation, (ushort)ProfilerCategory.Ai, (ushort)ProfilerCategory.Physics };
            foreach (var h in handles)
            {
                var d = ProfilerRecorderHandle.GetDescription(h);
                if (!wanted.Contains((ushort)d.Category) || d.UnitType != ProfilerMarkerDataUnit.TimeNanoseconds) continue;
                markers.Add((d.Name, ProfilerRecorder.StartNew(d.Category, d.Name, Frames)));
                if (markers.Count >= 2500) break;
            }
            EditorApplication.update += Tick;
        }

        static void Tick()
        {
            if (!EditorApplication.isPlaying) { Stop(false); return; }
            if (Time.frameCount != lastFrame)
            {
                lastFrame = Time.frameCount;
                if (mainThread.Valid && mainThread.LastValue > 0) ftLive.Add(mainThread.LastValue);
                if (gcAlloc.Valid) gcLive.Add(gcAlloc.LastValue);
                if (gcCount.Valid) gcnLive.Add(gcCount.LastValue);
            }
            if (Time.frameCount - startFrame < Frames + 5) return;
            Stop(true);
        }

        static List<double> Samples(ProfilerRecorder r)
        {
            var l = new List<double>(r.Count);
            for (int i = 0; i < r.Count; i++) l.Add(r.GetSample(i).Value);
            return l;
        }

        static void Stop(bool write)
        {
            EditorApplication.update -= Tick;
            running = false;
            if (write)
            {
                var sb = new StringBuilder();
                var ft = (ftLive.Count > Samples(mainThread).Count ? ftLive : Samples(mainThread)).Select(v => v * 1e-6).OrderBy(v => v).ToList();
                var gc = gcLive.Count > 0 ? gcLive : Samples(gcAlloc); var gcn = gcnLive.Count > 0 ? gcnLive : Samples(gcCount);
                double avg = ft.Count > 0 ? ft.Average() : 0, p95 = ft.Count > 0 ? ft[(int)(ft.Count * .95f)] : 0, max = ft.Count > 0 ? ft[ft.Count - 1] : 0;
                sb.AppendLine($"PERF {label}  {System.DateTime.Now:s}  {ft.Count} frames (editor Play mode, editor overhead included; ranks costs, not a device frame time)");
                sb.AppendLine($"main thread ms: avg {avg:0.00}  p95 {p95:0.00}  max {max:0.00}  spikes >33 ms: {ft.Count(v => v > 33)}");
                sb.AppendLine($"GC alloc per frame: avg {(gc.Count > 0 ? gc.Average() / 1024 : 0):0.0} KB  max {(gc.Count > 0 ? gc.Max() / 1024 : 0):0.0} KB  allocations avg {(gcn.Count > 0 ? gcn.Average() : 0):0}");
                sb.AppendLine("top markers (avg ms per frame, max ms):");
                foreach (var m in markers.Select(m => (m.name, s: Samples(m.rec))).Where(x => x.s.Count > 0)
                             .Select(x => (x.name, avg: x.s.Average() * 1e-6, mx: x.s.Max() * 1e-6)).Where(x => x.avg > .01)
                             .OrderByDescending(x => x.avg).Take(25))
                    sb.AppendLine($"  {m.avg,7:0.000}  {m.mx,7:0.00}  {m.name}");
                Directory.CreateDirectory("Artifacts/NewCity");
                File.WriteAllText($"Artifacts/NewCity/perf-{label}.txt", sb.ToString());
                Debug.Log($"[NewCityPerf] {label}: avg {avg:0.00} ms p95 {p95:0.00} max {max:0.00}");
            }
            mainThread.Dispose(); gcAlloc.Dispose(); gcCount.Dispose();
            foreach (var m in markers) m.rec.Dispose();
            markers.Clear();
        }
    }
}
#endif
