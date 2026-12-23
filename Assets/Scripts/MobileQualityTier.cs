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

        public static void Apply(Tier t)
        {
            Current = t;
            float scale, shadow, lod; int msaa;
            switch (t)
            {
                case Tier.Low:  scale = 0.65f; shadow = 20f; lod = 0.7f; msaa = 1; break;
                case Tier.High: scale = 1.0f;  shadow = 50f; lod = 1.2f; msaa = 4; break;
                default:        scale = 0.8f;  shadow = 35f; lod = 1.0f; msaa = 2; break;
            }
            NewCity.CityCrowd.TierDensity = t == Tier.Low ? 0.5f : t == Tier.Mid ? 0.75f : 1f;   // 23 Dec: fewer people on weak devices
            QualitySettings.lodBias = lod;
            QualitySettings.shadowDistance = shadow;
            var urp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            if (urp != null)
            {
                urp.renderScale = scale;
                urp.shadowDistance = shadow;
                urp.msaaSampleCount = msaa;
            }
            else QualitySettings.antiAliasing = msaa == 1 ? 0 : msaa;
            Debug.Log("[MobileQualityTier] " + t + " ram=" + SystemInfo.systemMemorySize + "MB gpu=" + SystemInfo.graphicsDeviceName);
        }
    }
}
