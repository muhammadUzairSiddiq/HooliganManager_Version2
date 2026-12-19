using UnityEngine;
using UnityEngine.Rendering;

namespace HooliganManager.UIKit
{
    /// <summary>
    /// First launch: picks Low/Medium/High from the device and applies it; later launches re-apply the player's choice.
    /// 6 GB+ RAM or a strong GPU -> High; about 4 GB on decent hardware -> Medium (High with a strong GPU); lower -> Low.
    /// Runs automatically before the first scene. The player can change it in the settings popup.
    /// </summary>
    public static class AutoQuality
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Boot()
        {
            SettingsService.ApplyQuality(SettingsService.HasQualityChoice ? SettingsService.Quality : Pick());
            if (!SettingsService.HasQualityChoice) SettingsService.Quality = Pick();   // store the first-launch pick
        }

        public static QualityTier Pick()
        {
            int ram = SystemInfo.systemMemorySize;            // MB
            int vram = SystemInfo.graphicsMemorySize;         // MB (shared on phones, so only a hint)
            bool strongGpu = SystemInfo.graphicsShaderLevel >= 50 && vram >= 3000
                             && SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null;
            bool decent = SystemInfo.graphicsShaderLevel >= 45 && SystemInfo.processorCount >= 6;
            if (ram >= 6000 || strongGpu) return QualityTier.High;
            if (ram >= 3500 && decent) return strongGpu ? QualityTier.High : QualityTier.Medium;
            if (ram >= 3500) return QualityTier.Medium;
            return QualityTier.Low;
        }
    }
}
