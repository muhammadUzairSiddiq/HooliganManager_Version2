using UnityEngine;

namespace HooliganManager
{
    /// <summary>
    /// Player-facing settings that are not audio volumes (those live in GameFeedback), persisted in PlayerPrefs and applied live:
    /// graphics quality override (Auto/Low/Medium/High -> MobileQualityTier), 30/60 fps, battery saver, camera pan sensitivity, invert pinch, crowd volume.
    /// Reapply() is idempotent and is also run after scene loads (some scenes set their own frame rate).
    /// </summary>
    public static class UserSettings
    {
        const string KQuality = "QualityTierOverride";   // shared with the dev overlay and PerfAutoplay; absent = Auto
        const string KFps = "HM.FrameRate";               // shared with the legacy front-end settings
        const string KBattery = "HM.BatterySaver", KPan = "HM.PanSens", KPinch = "HM.InvertPinch", KCrowd = "HM.CrowdVolume";

        public static event System.Action Changed;

        /// <summary>0 Auto, 1 Low, 2 Medium, 3 High.</summary>
        public static int QualityChoice
        {
            get { int o = PlayerPrefs.GetInt(KQuality, -1); return o < 0 || o > 2 ? 0 : o + 1; }
            set { if (value <= 0) PlayerPrefs.DeleteKey(KQuality); else PlayerPrefs.SetInt(KQuality, value - 1); Save(); Reapply(); }
        }
        public static int Fps
        {
            get { int f = PlayerPrefs.GetInt(KFps, 0); if (f == 30 || f == 60) return f; return MobileQualityTier.Current == MobileQualityTier.Tier.Low ? 30 : 60; }
            set { PlayerPrefs.SetInt(KFps, value >= 60 ? 60 : 30); Save(); Reapply(); }
        }
        public static bool BatterySaver
        {
            get => PlayerPrefs.GetInt(KBattery, 0) == 1;
            set { PlayerPrefs.SetInt(KBattery, value ? 1 : 0); Save(); Reapply(); }
        }
        /// <summary>Camera pan sensitivity multiplier, 0.5 to 2 (1 = default).</summary>
        public static float PanSensitivity
        {
            get => Mathf.Clamp(PlayerPrefs.GetFloat(KPan, 1f), 0.5f, 2f);
            set { PlayerPrefs.SetFloat(KPan, Mathf.Clamp(value, 0.5f, 2f)); Save(); }
        }
        public static bool InvertPinch
        {
            get => PlayerPrefs.GetInt(KPinch, 0) == 1;
            set { PlayerPrefs.SetInt(KPinch, value ? 1 : 0); Save(); }
        }
        /// <summary>Stadium/crowd ambience volume 0 to 1 (multiplied with the SFX volume).</summary>
        public static float CrowdVolume
        {
            get => Mathf.Clamp01(PlayerPrefs.GetFloat(KCrowd, 1f));
            set { PlayerPrefs.SetFloat(KCrowd, Mathf.Clamp01(value)); Save(); }
        }
        public static float CrowdGain => GameFeedback.SfxGain * CrowdVolume;

        static void Save() { PlayerPrefs.Save(); Changed?.Invoke(); }

        /// <summary>Applies quality tier, battery saver and frame rate from the saved choices.</summary>
        public static void Reapply()
        {
            if (!Application.isPlaying) return;
            var tier = QualityChoice == 0 ? MobileQualityTier.Detect() : (MobileQualityTier.Tier)(QualityChoice - 1);
            MobileQualityTier.Apply(tier);
            if (BatterySaver)
            {
                QualitySettings.shadowDistance *= 0.6f;
                NewCity.CityCrowd.TierDensity = Mathf.Min(NewCity.CityCrowd.TierDensity, 0.5f);
            }
            if (Application.isMobilePlatform || PlayerPrefs.HasKey(KFps) || BatterySaver) Application.targetFrameRate = BatterySaver ? 30 : Fps;
        }
    }
}
