using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace HooliganManager
{
    /// <summary>
    /// 24 Dec: adaptive quality for phones (replaces the old render-scale-only DynamicResolution).
    /// If the average frame time stays above the target (1000 / targetFrameRate: 33.3 ms at 30 fps, 16.7 at 60) for 8 s it steps ONE notch down, in this order:
    /// render scale -0.05 (floor 0.6) > crowd density (x0.75, x0.5) > shadow distance (x0.75, x0.5) > quality tier (High > Mid > Low).
    /// It steps back up one notch only after 30 s of headroom (frame time under 80% of target, no heat), in reverse order. Hysteresis: a step down within 60 s of a step up doubles the wait for the next
    /// step up (30 > 60 > 120 > 240 s max), so it never flips back and forth. Hitch frames (> 250 ms) and the 3 s after a scene load are ignored.
    /// Graphics = Auto in Settings: all four notches. Manual Low/Medium/High: only the render scale notches (floor 0.6).
    /// Heat: Android PowerManager thermal status (API 29+) and iOS NSProcessInfo.thermalState (HMThermal.mm) are polled every 5 s; "serious" or worse counts as over target after 4 s and any heat blocks stepping up.
    /// Device builds only; in the editor it is off unless the dev overlay toggle (or PlayerPrefs HM.Adaptive=1) turns it on, and the asset values are restored when it is switched off or play stops.
    /// Every change is logged with Debug.Log("[Adaptive] ..."), which DevLog writes to hm-log.txt.
    /// </summary>
    public sealed class AdaptiveQuality : MonoBehaviour
    {
        public const string Pref = "HM.Adaptive";
        public const float OverSeconds = 8f, HeadroomSeconds = 30f, ScaleFloor = 0.6f, ScaleStep = 0.05f;
        static AdaptiveQuality instance;
        static bool selfApply;

        public static bool Enabled
        {
            get => PlayerPrefs.GetInt(Pref, Application.isEditor ? 0 : 1) == 1;
            set { PlayerPrefs.SetInt(Pref, value ? 1 : 0); PlayerPrefs.Save(); }
        }
        /// <summary>Current notch (0 = nothing reduced) and the total available, for the dev overlay.</summary>
        public static string Status => instance == null ? "off" : instance.StatusText();

        // ---- notches -------------------------------------------------------------------------------------------------------------------
        enum Kind { Scale, Crowd, Shadow, Tier }
        struct Notch { public Kind kind; public float value; }
        readonly List<Notch> notches = new List<Notch>();
        UniversalRenderPipelineAsset urp;
        int level;                 // number of notches currently applied
        bool needBase = true, manual;
        float baseScale, baseCrowd, baseShadow, baseQsShadow;
        float acc, sampleStart, overTime, headTime, ignoreUntil, lastStepAt = -999f, lastUpAt = -999f, upWait = HeadroomSeconds, nextHeatPoll;
        int frames, heat;
        MobileQualityTier.Tier startTier; int tierDrops;

        public static void Begin(UniversalRenderPipelineAsset asset)
        {
            if (!instance)
            {
                var go = new GameObject("AdaptiveQuality"); DontDestroyOnLoad(go); instance = go.AddComponent<AdaptiveQuality>();
                SceneManager.sceneLoaded += (s, m) => { if (instance) instance.ignoreUntil = Time.unscaledTime + 3f; };
            }
            instance.urp = asset;
            if (!selfApply) { instance.tierDrops = 0; instance.startTier = MobileQualityTier.Current; }
            instance.level = 0; instance.needBase = true; instance.notches.Clear();
            instance.acc = 0; instance.frames = 0; instance.sampleStart = Time.unscaledTime; instance.overTime = 0; instance.headTime = 0;
            instance.ignoreUntil = Time.unscaledTime + 3f;
        }

        void CaptureBase()
        {
            needBase = false;
            manual = UserSettings.QualityChoice != 0;
            baseScale = urp.renderScale; baseCrowd = NewCity.CityCrowd.TierDensity; baseShadow = urp.shadowDistance; baseQsShadow = QualitySettings.shadowDistance;
            notches.Clear();
            for (float s = baseScale - ScaleStep; s >= ScaleFloor - 0.001f; s -= ScaleStep) notches.Add(new Notch { kind = Kind.Scale, value = Mathf.Max(ScaleFloor, s) });
            if (!manual)
            {
                notches.Add(new Notch { kind = Kind.Crowd, value = baseCrowd * 0.75f }); notches.Add(new Notch { kind = Kind.Crowd, value = baseCrowd * 0.5f });
                notches.Add(new Notch { kind = Kind.Shadow, value = 0.75f }); notches.Add(new Notch { kind = Kind.Shadow, value = 0.5f });
                if (MobileQualityTier.Current != MobileQualityTier.Tier.Low) notches.Add(new Notch { kind = Kind.Tier, value = 0 });
            }
        }

        string StatusText() => !Enabled ? "off" : "notch " + level + "/" + notches.Count + (tierDrops > 0 ? " (tier -" + tierDrops + ")" : "") + (manual ? " manual: scale only" : " auto") + " heat " + heat
            + " over " + overTime.ToString("F0") + "s head " + headTime.ToString("F0") + "s";

        void Update()
        {
            if (!urp) return;
            if (!Enabled) { if (level > 0 || tierDrops > 0) RestoreBase("switched off"); return; }
            if (needBase) { CaptureBase(); }
            float dt = Time.unscaledDeltaTime;
            if (Time.unscaledTime < ignoreUntil || dt > 0.25f) { sampleStart = Time.unscaledTime; acc = 0; frames = 0; return; }
            if (Time.unscaledTime >= nextHeatPoll) { nextHeatPoll = Time.unscaledTime + 5f; heat = Thermal.Read(); }
            acc += dt * 1000f; frames++;
            if (Time.unscaledTime - sampleStart < 1f) return;
            float avg = acc / Mathf.Max(1, frames); acc = 0; frames = 0; sampleStart = Time.unscaledTime;
            float target = Application.targetFrameRate > 0 ? 1000f / Application.targetFrameRate : 16.7f;
            bool over = avg > target * 1.05f, hot = heat >= 2;
            bool head = avg < target * 0.8f && heat == 0;
            overTime = (over || hot) ? overTime + 1f : 0f;
            headTime = head ? headTime + 1f : 0f;
            float t = Time.unscaledTime;
            if (overTime >= (hot ? 4f : OverSeconds) && t - lastStepAt >= (hot ? 15f : 2f) && level < notches.Count) { StepDown(avg, target); overTime = 0; headTime = 0; }
            else if (headTime >= upWait && t - lastStepAt >= upWait && (level > 0 || tierDrops > 0)) { StepUp(avg, target); headTime = 0; overTime = 0; }
        }

        void StepDown(float avg, float target)
        {
            var n = notches[level]; level++; lastStepAt = Time.unscaledTime;
            if (Time.unscaledTime - lastUpAt < 60f) upWait = Mathf.Min(upWait * 2f, 240f);   // flipped back soon after a step up: wait longer next time
            Debug.Log("[Adaptive] DOWN notch " + level + "/" + notches.Count + " (" + n.kind + " " + n.value.ToString("F2") + ")  avg " + avg.ToString("F1") + " ms vs target " + target.ToString("F1") + " heat " + heat + "  next up after " + upWait + " s");
            Apply(n, true);
        }

        void StepUp(float avg, float target)
        {
            lastStepAt = Time.unscaledTime; lastUpAt = Time.unscaledTime;
            if (level == 0) { Debug.Log("[Adaptive] UP tier  avg " + avg.ToString("F1") + " ms vs target " + target.ToString("F1") + " ms"); ChangeTier(+1); return; }
            level--; var n = notches[level];
            Debug.Log("[Adaptive] UP notch " + level + "/" + notches.Count + " (undo " + n.kind + ")  avg " + avg.ToString("F1") + " ms vs target " + target.ToString("F1") + " ms");
            Apply(n, false);
        }

        // down: apply the notch; up: undo it by re-applying the previous state of that kind.
        void Apply(Notch n, bool down)
        {
            switch (n.kind)
            {
                case Kind.Scale: urp.renderScale = down ? n.value : Mathf.Min(baseScale, n.value + ScaleStep); break;
                case Kind.Crowd: NewCity.CityCrowd.TierDensity = down ? n.value : (level >= 1 && notches[level - 1].kind == Kind.Crowd ? notches[level - 1].value : baseCrowd); break;
                case Kind.Shadow:
                    float f = down ? n.value : (level >= 1 && notches[level - 1].kind == Kind.Shadow ? notches[level - 1].value : 1f);
                    urp.shadowDistance = baseShadow * f; QualitySettings.shadowDistance = baseQsShadow * f; break;
                case Kind.Tier: ChangeTier(down ? -1 : +1); break;
            }
        }

        void ChangeTier(int delta)
        {
            int fps = Application.targetFrameRate;
            tierDrops -= delta;
            var tier = (MobileQualityTier.Tier)Mathf.Clamp((int)MobileQualityTier.Current + delta, 0, 2);
            selfApply = true;
            try { MobileQualityTier.Apply(tier); } finally { selfApply = false; }
            Application.targetFrameRate = fps;                 // keep the user's frame rate; Apply resets it per tier
            if (UserSettings.BatterySaver) { QualitySettings.shadowDistance *= 0.6f; NewCity.CityCrowd.TierDensity = Mathf.Min(NewCity.CityCrowd.TierDensity, 0.5f); }
            // Apply restarted this controller (Begin): rebuild the notch list from the new tier's values and keep the tier notch count.
            level = 0; needBase = true;
        }

        void RestoreBase(string why)
        {
            if (!urp) return;
            urp.renderScale = baseScale; NewCity.CityCrowd.TierDensity = baseCrowd; urp.shadowDistance = baseShadow; QualitySettings.shadowDistance = baseQsShadow;
            level = 0; upWait = HeadroomSeconds; Debug.Log("[Adaptive] restored base values (" + why + ")");
            if (tierDrops > 0) { int fps = Application.targetFrameRate; selfApply = true; try { MobileQualityTier.Apply(startTier); } finally { selfApply = false; } Application.targetFrameRate = fps; tierDrops = 0; needBase = true; }
        }

        void OnApplicationQuit() { if (Application.isEditor && (level > 0 || tierDrops > 0)) RestoreBase("play stopped"); }

        // ---- heat ----------------------------------------------------------------------------------------------------------------------
        static class Thermal
        {
#if UNITY_IOS && !UNITY_EDITOR
            [System.Runtime.InteropServices.DllImport("__Internal")] static extern int HM_ThermalState();
            public static int Read() { try { return HM_ThermalState(); } catch { return 0; } }
#elif UNITY_ANDROID && !UNITY_EDITOR
            static AndroidJavaObject power; static bool failed;
            public static int Read()
            {
                if (failed) return 0;
                try
                {
                    if (power == null)
                    {
                        using (var up = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                        using (var act = up.GetStatic<AndroidJavaObject>("currentActivity"))
                            power = act.Call<AndroidJavaObject>("getSystemService", "power");
                    }
                    int s = power.Call<int>("getCurrentThermalStatus");   // 0 none .. 3 severe .. 6 shutdown (API 29+)
                    return s <= 1 ? 0 : s == 2 ? 1 : s == 3 ? 2 : 3;
                }
                catch { failed = true; return 0; }
            }
#else
            public static int Read() => 0;
#endif
        }
    }
}
