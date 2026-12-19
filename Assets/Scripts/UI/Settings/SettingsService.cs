using System;
using UnityEngine;

namespace HooliganManager.UIKit
{
    public enum QualityTier { Low = 0, Medium = 1, High = 2 }

    /// <summary>
    /// Player settings in PlayerPrefs. Music and SFX volume go through the existing <c>GameFeedback</c> so the whole game's audio
    /// honours them. Quality uses three tiers mapped onto the project's QualitySettings levels. Language is a placeholder (code only).
    /// </summary>
    public static class SettingsService
    {
        const string VibrationKey = "HM.Vibration", QualityKey = "HM.QualityTier", LanguageKey = "HM.Language";
        public static readonly string[] Languages = { "en" };      // placeholder: more codes later
        public static event Action Changed;

        public static bool Vibration
        {
            get => PlayerPrefs.GetInt(VibrationKey, 1) == 1;
            set { PlayerPrefs.SetInt(VibrationKey, value ? 1 : 0); PlayerPrefs.Save(); Changed?.Invoke(); }
        }
        public static float MusicVolume
        {
            get => GameFeedback.MusicVolume;
            set { GameFeedback.MusicVolume = value; PlayerPrefs.Save(); Changed?.Invoke(); }
        }
        public static float SfxVolume
        {
            get => GameFeedback.SfxVolume;
            set { GameFeedback.SfxVolume = value; PlayerPrefs.Save(); Changed?.Invoke(); }
        }
        public static string Language
        {
            get => PlayerPrefs.GetString(LanguageKey, "en");
            set { PlayerPrefs.SetString(LanguageKey, value ?? "en"); PlayerPrefs.Save(); Changed?.Invoke(); }
        }

        public static bool HasQualityChoice => PlayerPrefs.HasKey(QualityKey);
        public static QualityTier Quality
        {
            get => (QualityTier)Mathf.Clamp(PlayerPrefs.GetInt(QualityKey, (int)QualityTier.Medium), 0, 2);
            set { PlayerPrefs.SetInt(QualityKey, (int)value); PlayerPrefs.Save(); ApplyQuality(value); Changed?.Invoke(); }
        }

        /// <summary>Applies the tier to QualitySettings: Low = first level, High = last, Medium = middle of the project's levels.</summary>
        public static void ApplyQuality(QualityTier tier)
        {
            int n = QualitySettings.names.Length; if (n == 0) return;
            int level = tier == QualityTier.Low ? 0 : tier == QualityTier.High ? n - 1 : n / 2;
            QualitySettings.SetQualityLevel(Mathf.Clamp(level, 0, n - 1), true);
        }

        /// <summary>Vibrate if the player allows it (handheld only).</summary>
        public static void Vibrate()
        {
#if UNITY_ANDROID || UNITY_IOS
            if (Vibration) Handheld.Vibrate();
#endif
        }
    }
}
