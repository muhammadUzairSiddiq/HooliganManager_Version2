#if DEVELOPMENT_BUILD || UNITY_EDITOR
// Development builds only (the whole file is compiled out of release builds). 3-finger tap (F10 in the editor) toggles a small panel:
// FPS avg / 1% low, frame ms (CPU main / GPU when frame timing is available), quality tier, crowd count, memory, scene, tier + crowd buttons, Share log.
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Profiling;
using UnityEngine.SceneManagement;

namespace HooliganManager
{
    public sealed class DevOverlay : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Boot() { var go = new GameObject("DevOverlay") { hideFlags = HideFlags.DontSave }; DontDestroyOnLoad(go); go.AddComponent<DevOverlay>(); }

        bool open; float lastToggle = -10f;
        readonly float[] frames = new float[300]; int fi, fcount;
        float avgFps, lowFps, cpuMs, gpuMs; float nextStat; int crowd; string scenes = "";
        readonly FrameTiming[] timings = new FrameTiming[1];
        GUIStyle label, button;
        float scale = 1f;

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            frames[fi] = dt; fi = (fi + 1) % frames.Length; if (fcount < frames.Length) fcount++;
            var ts = Touchscreen.current; int down = 0;
            if (ts != null) foreach (var t in ts.touches) if (t.isInProgress) down++;
            bool key = Keyboard.current != null && Keyboard.current.f10Key.wasPressedThisFrame;
            if ((down >= 3 || key) && Time.unscaledTime - lastToggle > 0.7f) { open = !open; lastToggle = Time.unscaledTime; }
            if (open && Time.unscaledTime >= nextStat) { nextStat = Time.unscaledTime + 1f; Refresh(); }
        }

        void Refresh()
        {
            var list = new List<float>(fcount); for (int i = 0; i < fcount; i++) list.Add(frames[i]);
            float sum = 0; foreach (var f in list) sum += f;
            avgFps = list.Count > 0 && sum > 0 ? list.Count / sum : 0;
            list.Sort(); int worst = Mathf.Max(1, list.Count / 100);          // slowest 1% of the last 300 frames
            float w = 0; for (int i = 0; i < worst && i < list.Count; i++) w += list[list.Count - 1 - i];
            lowFps = w > 0 ? worst / w : 0;
            cpuMs = gpuMs = -1;
            try { FrameTimingManager.CaptureFrameTimings(); if (FrameTimingManager.GetLatestTimings(1, timings) > 0) { cpuMs = (float)timings[0].cpuMainThreadFrameTime; gpuMs = (float)timings[0].gpuFrameTime; } } catch { }
            crowd = 0; foreach (var c in FindObjectsByType<NewCity.CityCrowd>(FindObjectsSortMode.None)) crowd += c.Walkers;
            var sb = new StringBuilder(); for (int i = 0; i < SceneManager.sceneCount; i++) { if (i > 0) sb.Append(", "); sb.Append(SceneManager.GetSceneAt(i).name); }
            scenes = sb.ToString();
        }

        void OnGUI()
        {
            if (!open) return;
            scale = Mathf.Max(1f, TouchDp.PixelsPerDp * 0.6f);
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1));
            if (label == null) { label = new GUIStyle(GUI.skin.label) { fontSize = 15, richText = true }; button = new GUIStyle(GUI.skin.button) { fontSize = 16 }; }
            float sw = Screen.width / scale, sh = Screen.height / scale;
            float w = Mathf.Min(420, sw * 0.45f), h = Mathf.Min(372, sh - 20);
            GUI.Box(new Rect(10, 10, w, h), "DEV  (3-finger tap closes)");
            float y = 36; float lh = 22;
            void Line(string s) { GUI.Label(new Rect(18, y, w - 16, lh), s, label); y += lh; }
            Line("FPS <b>" + avgFps.ToString("F0") + "</b> avg  |  1% low <b>" + lowFps.ToString("F0") + "</b>   (" + (avgFps > 0 ? (1000f / avgFps).ToString("F1") : "-") + " ms)");
            Line("CPU main " + (cpuMs >= 0 ? cpuMs.ToString("F1") + " ms" : "n/a") + "   GPU " + (gpuMs >= 0 ? gpuMs.ToString("F1") + " ms" : "n/a (enable Frame Timing Stats)"));
            Line("Tier <b>" + MobileQualityTier.Current + "</b>   crowd <b>" + crowd + "</b> (density " + (NewCity.CityCrowd.TierDensity * 100f).ToString("F0") + "%)");
            Line("Mem " + (Profiler.GetTotalAllocatedMemoryLong() >> 20) + " MB alloc / " + (Profiler.GetTotalReservedMemoryLong() >> 20) + " MB reserved   RAM " + SystemInfo.systemMemorySize + " MB");
            Line("Adaptive: <b>" + (AdaptiveQuality.Enabled ? "on" : "off") + "</b>  " + AdaptiveQuality.Status);
            Line("Scenes: " + scenes);
            Line("Warm-up: " + (ShaderWarmup.Done ? "done" : ShaderWarmup.Running ? (ShaderWarmup.Progress * 100f).ToString("F0") + "%" : "-") + "   " + Screen.width + "x" + Screen.height);
            y += 4; float bh = 46f, bw = (w - 36) / 3f;
            if (GUI.Button(new Rect(18, y, bw, bh), "Low", button)) SetTier(MobileQualityTier.Tier.Low);
            if (GUI.Button(new Rect(18 + bw + 6, y, bw, bh), "Mid", button)) SetTier(MobileQualityTier.Tier.Mid);
            if (GUI.Button(new Rect(18 + 2 * (bw + 6), y, bw, bh), "High", button)) SetTier(MobileQualityTier.Tier.High);
            y += bh + 6;
            if (GUI.Button(new Rect(18, y, bw * 1.5f, bh), "Crowd 50%", button)) NewCity.CityCrowd.TierDensity = 0.5f;
            if (GUI.Button(new Rect(18 + bw * 1.5f + 6, y, bw * 1.5f, bh), "Crowd 100%", button)) NewCity.CityCrowd.TierDensity = 1f;
            y += bh + 6;
            if (GUI.Button(new Rect(18, y, bw * 1.5f, bh), "Share log", button)) DevLog.Share();
            if (GUI.Button(new Rect(18 + bw * 1.5f + 6, y, bw * 1.5f, bh), "Adaptive on/off", button)) { AdaptiveQuality.Enabled = !AdaptiveQuality.Enabled; UserSettings.Reapply(); }
        }

        static void SetTier(MobileQualityTier.Tier t) { PlayerPrefs.SetInt("QualityTierOverride", (int)t); MobileQualityTier.Apply(t); }
    }
}
#endif
