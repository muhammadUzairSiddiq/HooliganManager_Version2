using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace HooliganManager
{
    /// <summary>
    /// Runtime Low/Mid/High quality tier chosen at startup from RAM and GPU, so ProjectSettings/QualitySettings.asset
    /// can stay untouched. Sets render scale, shadow distance, LOD bias and MSAA. Device only; editor is left alone.
    /// PlayerPrefs "QualityTierOverride" (0 Low, 1 Mid, 2 High) forces a tier.
    /// </summary>
    public static class MobileQualityTier
    {
        public enum Tier { Low = 0, Mid = 1, High = 2 }
        public static Tier Current { get; private set; } = Tier.Mid;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Boot()
        {
            if (Application.isEditor) return;
            Apply(Detect());
        }

        public static Tier Detect()
        {
            int o = PlayerPrefs.GetInt("QualityTierOverride", -1);
            if (o >= 0 && o <= 2) return (Tier)o;
            int ram = SystemInfo.systemMemorySize;               // MB
            string gpu = (SystemInfo.graphicsDeviceName ?? "").ToLowerInvariant();
            bool weakGpu = gpu.Contains("mali-g5") || gpu.Contains("mali-t") || gpu.Contains("mali-g31") || gpu.Contains("mali-g52")
                || gpu.Contains("adreno (tm) 5") || gpu.Contains("adreno 5") || gpu.Contains("powervr") || gpu.Contains("sgx") || gpu.Contains("videocore");
            bool strongGpu = gpu.Contains("adreno (tm) 7") || gpu.Contains("adreno 7") || gpu.Contains("adreno (tm) 8") || gpu.Contains("immortalis")
                || gpu.Contains("mali-g7") || gpu.Contains("mali-g9") || gpu.Contains("apple");
            if (ram < 3500 || weakGpu || SystemInfo.processorCount <= 4 && ram < 5000) return Tier.Low;
            if (ram >= 7000 && strongGpu) return Tier.High;
            return Tier.Mid;
        }

        internal static void SetUrpField(object asset, string field, object value)
        {
            try
            {
                var f = typeof(UniversalRenderPipelineAsset).GetField(field, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                if (f != null) f.SetValue(asset, value);
            }
            catch (System.Exception e) { Debug.LogWarning("[MobileQualityTier] " + field + ": " + e.Message); }
        }

        public static void Apply(Tier t)
        {
            Current = t;
            float scale, shadow, lod; int msaa;
            switch (t)
            {
                case Tier.Low:  scale = 0.65f; shadow = 18f; lod = 0.6f; msaa = 1; break;
                case Tier.High: scale = 0.9f;  shadow = 50f; lod = 1.2f; msaa = 4; break;
                default:        scale = 0.8f;  shadow = 35f; lod = 0.85f; msaa = 2; break;
            }
            NewCity.CityCrowd.TierDensity = t == Tier.Low ? 0.5f : t == Tier.Mid ? 0.75f : 1f;   // 23 Dec: fewer people on weak devices
            NewCity.CityCrowd.MeshDistanceScale = t == Tier.Low ? 0.6f : t == Tier.Mid ? 0.8f : 1f;   // 23 Dec: full 3D crowd only close up on weak devices, impostors beyond
            QualitySettings.lodBias = lod;
            QualitySettings.shadowDistance = shadow;
            var urp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            if (urp != null)
            {
                urp.renderScale = scale;
                urp.shadowDistance = shadow;
                urp.msaaSampleCount = msaa;
                SetUrpField(urp, "m_SoftShadowsSupported", t != Tier.Low);   // 23 Dec: soft shadows off on Low (property is read-only in this URP)
                SetUrpField(urp, "m_ShadowCascadeCount", t == Tier.Low ? 1 : t == Tier.Mid ? 2 : 3);
                DynamicResolution.Begin(urp, t, scale);
                MobileRenderBudget.Apply(t, urp);
            }
            else QualitySettings.antiAliasing = msaa == 1 ? 0 : msaa;
            Application.targetFrameRate = t == Tier.Low ? 30 : 60;          // 23 Dec: Low is capped at 30 fps (fill-bound, saves battery and heat)
            Debug.Log("[MobileQualityTier] " + t + " ram=" + SystemInfo.systemMemorySize + "MB gpu=" + SystemInfo.graphicsDeviceName);
        }
    }
}

namespace HooliganManager
{
    /// <summary>
    /// 23 Dec: adaptive render scale. The frame is fill-bound (perf-render: render scale 0.7 halves the frame), so on device the scale follows the frame time:
    /// every 1.5 s the average frame ms is compared with the tier target (Low 33 ms, Mid/High 17 ms); over target steps the scale down 0.05, well under target steps it back up,
    /// always within [tier scale - 0.2, tier scale]. Device builds only (the editor keeps the asset untouched).
    /// </summary>
    public sealed class DynamicResolution : MonoBehaviour
    {
        static DynamicResolution instance;
        UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset urp;
        float max, min, targetMs, acc, since; int frames;

        public static void Begin(UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset asset, MobileQualityTier.Tier tier, float tierScale)
        {
            if (Application.isEditor) return;
            if (!instance) { var go = new GameObject("DynamicResolution"); DontDestroyOnLoad(go); instance = go.AddComponent<DynamicResolution>(); }
            instance.urp = asset; instance.max = tierScale; instance.min = Mathf.Max(.45f, tierScale - .2f);
            instance.targetMs = tier == MobileQualityTier.Tier.Low ? 33.3f : 16.7f; instance.acc = 0; instance.frames = 0; instance.since = Time.unscaledTime;
        }

        void Update()
        {
            if (!urp) return;
            acc += Time.unscaledDeltaTime * 1000f; frames++;
            if (Time.unscaledTime - since < 1.5f) return;
            float avg = acc / Mathf.Max(1, frames); acc = 0; frames = 0; since = Time.unscaledTime;
            float s = urp.renderScale;
            if (avg > targetMs * 1.08f) s -= .05f; else if (avg < targetMs * .8f) s += .05f; else return;
            s = Mathf.Clamp(s, min, max);
            if (!Mathf.Approximately(s, urp.renderScale)) urp.renderScale = s;
        }
    }
}
