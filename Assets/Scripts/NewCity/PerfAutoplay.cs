using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEngine;

namespace HooliganManager.NewCity
{
    /// <summary>
    /// 23 Dec (perf-lane): unattended performance run for a Windows/device development build. Command line:
    ///   HooliganPerf.exe -screen-width 2400 -screen-height 1080 -screen-fullscreen 0 -perfAutoplay A2Matchday -tier Low|Mid|High -seconds 60 [-perfOut path]
    /// It opens the Gameplay scene, loads A2, starts the matchday (PREPARATION, director + pooled fans), waits for the fan groups, pans the camera slowly across the plaza,
    /// records frame ms (avg/p95/p99/worst) plus FrameTiming CPU/GPU, appends the result to perf-autoplay-&lt;tier&gt;.txt next to the exe (or -perfOut) and quits.
    /// Only active with the argument; vsync is off for the run. Editor/dev build numbers, not phone numbers.
    /// </summary>
    public sealed class PerfAutoplay : MonoBehaviour
    {
        static string Arg(string name) { var a = Environment.GetCommandLineArgs(); for (int i = 0; i < a.Length - 1; i++) if (a[i] == name) return a[i + 1]; return null; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Boot()
        {
            if (Arg("-perfAutoplay") == null) return;
            var go = new GameObject("PerfAutoplay"); DontDestroyOnLoad(go); go.AddComponent<PerfAutoplay>();
        }

        string log = ""; string outPath; string tierName;
        void Say(string s) { log += s + "\n"; Debug.Log("[PerfAutoplay] " + s); try { File.WriteAllText(outPath, log); } catch { } }

        IEnumerator Start()
        {
            tierName = Arg("-tier") ?? "Mid";
            float seconds = float.TryParse(Arg("-seconds"), NumberStyles.Float, CultureInfo.InvariantCulture, out var s) ? s : 60f;
            outPath = Arg("-perfOut") ?? Path.Combine(Path.GetDirectoryName(Application.dataPath) ?? ".", $"perf-autoplay-{tierName}.txt");
            QualitySettings.vSyncCount = 0; Application.targetFrameRate = -1;
            Say($"PERF AUTOPLAY {Arg("-perfAutoplay")} tier={tierName} {seconds:0}s {DateTime.Now:s} {Application.platform} {SystemInfo.graphicsDeviceName} {Screen.width}x{Screen.height} dev={Debug.isDebugBuild}");
            if (Enum.TryParse(tierName, true, out MobileQualityTier.Tier tier)) { PlayerPrefs.SetInt("QualityTierOverride", (int)tier); MobileQualityTier.Apply(tier); Application.targetFrameRate = -1; }

            NewCityHooligan.Begin(CityAreaId.A1_MarketStreet);
            float until = Time.realtimeSinceStartup + 120f;
            while ((!NewCityHooligan.Ready || AreaLoader.Instance == null) && NewCityHooligan.LastError == null && Time.realtimeSinceStartup < until) yield return null;
            if (!NewCityHooligan.Ready || AreaLoader.Instance == null) { Say("FAIL: city not ready: " + (NewCityHooligan.LastError ?? "timeout")); Application.Quit(2); yield break; }
            if (Enum.TryParse(tierName, true, out MobileQualityTier.Tier tier2)) { MobileQualityTier.Apply(tier2); Application.targetFrameRate = -1; }   // the scene load may have reset URP values; measure uncapped

            var loader = AreaLoader.Instance; loader.Load(CityAreaId.A2_StadiumQuarter);
            until = Time.realtimeSinceStartup + 90f;
            while ((loader.IsLoading || loader.CurrentId != CityAreaId.A2_StadiumQuarter) && Time.realtimeSinceStartup < until) yield return null;
            yield return new WaitForSeconds(1f);
            if (CityLightingManager.Instance) CityLightingManager.Instance.Apply(CityLightingPresetId.MatchdayDusk);

            var area = loader.CurrentArea; var c2 = area ? area.GroundRect.center : Vector2.zero;
            StadiumMatchdayActivity.Ensure(new Vector3(c2.x, 0, c2.y));
            until = Time.realtimeSinceStartup + 30f;
            while (!FindObjectsByType<CityCrowd>(FindObjectsSortMode.None).Any(c => c.groups.Any(g => g.name.StartsWith("Matchday"))) && Time.realtimeSinceStartup < until) yield return null;
            var crowds = FindObjectsByType<CityCrowd>(FindObjectsSortMode.None).Where(c => c.isActiveAndEnabled).ToList();
            Say($"matchday ready: {crowds.Sum(c => c.groups.Where(g => g.name.StartsWith("Matchday")).Sum(g => g.count))} matchday fans of {crowds.Sum(c => c.groups.Sum(g => g.count))} crowd people, TierDensity {CityCrowd.TierDensity}, phase {StadiumMatchdayActivity.Instance?.CurrentPhase}");
            yield return new WaitForSeconds(8f);   // let the pooled crowd settle and the shadow/streamer work finish

            var rig = CityCameraRig.Instance; var focus0 = new Vector3(-68, 0, 30);
            if (CityWorldLayout.Streamed(CityAreaId.A2_StadiumQuarter)) { var o = CityWorldLayout.Offset(CityAreaId.A2_StadiumQuarter); focus0 += new Vector3(o.x, 0, o.y); }
            if (rig) { rig.SetDistance(rig.DefaultDistance, true); rig.FocusOn(focus0, true); rig.ApplyPose(); }

            var ms = new List<float>(); double cpu = 0, gpu = 0; int tn = 0; var timing = new FrameTiming[1];
            float t0 = Time.realtimeSinceStartup; var dr = Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Render, "Draw Calls Count"); double drawSum = 0;
            while (Time.realtimeSinceStartup - t0 < seconds)
            {
                float k = (Time.realtimeSinceStartup - t0) / seconds;   // slow pan along the plaza and a zoom in/out
                if (rig) { rig.FocusOn(focus0 + new Vector3(Mathf.Sin(k * Mathf.PI * 2f) * 22f, 0, Mathf.Sin(k * Mathf.PI * 4f) * 8f), true); rig.SetDistance(Mathf.Lerp(rig.DefaultDistance, rig.MaxZoom, .5f - .5f * Mathf.Cos(k * Mathf.PI * 2f)), true); rig.ApplyPose(); }
                yield return null;
                ms.Add(Time.unscaledDeltaTime * 1000f); if (dr.Valid) drawSum += dr.LastValue;
                if (FrameTimingManager.IsFeatureEnabled()) { FrameTimingManager.CaptureFrameTimings(); if (FrameTimingManager.GetLatestTimings(1, timing) > 0) { cpu += timing[0].cpuFrameTime; gpu += timing[0].gpuFrameTime; tn++; } }
            }
            dr.Dispose();
            ms.Sort(); float avg = ms.Average(); float P(float q) => ms[Mathf.Min(ms.Count - 1, (int)(ms.Count * q))];
            var ci = CultureInfo.InvariantCulture;
            Say(string.Format(ci, "RESULT tier {0}: {1:0.0} fps avg | frame ms avg {2:0.0} p95 {3:0.0} p99 {4:0.0} worst {5:0.0} | FrameTiming cpu {6:0.0} gpu {7:0.0} | draw calls avg {8:0} | {9} frames in {10:0}s | budget 16 ms: {11}",
                tierName, 1000f / avg, avg, P(.95f), P(.99f), ms[ms.Count - 1], tn > 0 ? cpu / tn : 0, tn > 0 ? gpu / tn : 0, drawSum / Mathf.Max(1, ms.Count), ms.Count, seconds, avg <= 16f ? "PASS" : "FAIL"));
            Application.Quit(0);
        }
    }
}
