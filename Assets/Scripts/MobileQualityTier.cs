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
                case Tier.Low:  scale = 0.65f; shadow = 45f; lod = 0.6f; msaa = 1; break;
                case Tier.High: scale = 0.9f;  shadow = 100f; lod = 1.2f; msaa = 4; break;
                default:        scale = 0.8f;  shadow = 75f;   // 25 Dec: shadow distance is measured from the camera; the RTS camera sits 40-70 m from the ground, so 35 m left the street without any cast shadow lod = 0.85f; msaa = 2; break;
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
                AdaptiveQuality.Begin(urp);   // 24 Dec: replaces DynamicResolution (render scale, crowd, shadows, tier)
                MobileRenderBudget.Apply(t, urp);
            }
            else QualitySettings.antiAliasing = msaa == 1 ? 0 : msaa;
            Application.targetFrameRate = t == Tier.Low ? 30 : 60;          // 23 Dec: Low is capped at 30 fps (fill-bound, saves battery and heat)
            Debug.Log("[MobileQualityTier] " + t + " ram=" + SystemInfo.systemMemorySize + "MB gpu=" + SystemInfo.graphicsDeviceName);
        }
    }
}
