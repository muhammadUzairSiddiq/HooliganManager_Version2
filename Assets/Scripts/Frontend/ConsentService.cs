using System;
using UnityEngine;

namespace HooliganManager.Frontend
{
    public enum ConsentChoice { Unanswered = 0, Accepted = 1, Custom = 2, Declined = 3 }

    /// <summary>
    /// Device-level GDPR / privacy choice. Stored in PlayerPrefs so it exists before any campaign save is loaded.
    /// Accepted = personalised ads + analytics, Declined = non-personalised ads only (rewarded ads still work), Custom = per toggle.
    /// Bump <see cref="Version"/> to ask everyone again after a policy change.
    /// </summary>
    public static class ConsentService
    {
        public const int Version = 1;
        const string KeyChoice = "HM.Consent.Choice", KeyAds = "HM.Consent.Ads", KeyAnalytics = "HM.Consent.Analytics", KeyVersion = "HM.Consent.Version";

        public static event Action Changed;

        public static ConsentChoice Choice =>
            PlayerPrefs.GetInt(KeyVersion, 0) == Version ? (ConsentChoice)PlayerPrefs.GetInt(KeyChoice, 0) : ConsentChoice.Unanswered;
        public static bool Answered => Choice != ConsentChoice.Unanswered;
        /// <summary>User allows personalised advertising (feeds MaxSdk.SetHasUserConsent).</summary>
        public static bool PersonalisedAds => Answered && PlayerPrefs.GetInt(KeyAds, 0) == 1;
        public static bool Analytics => Answered && PlayerPrefs.GetInt(KeyAnalytics, 0) == 1;

        public static void Set(ConsentChoice choice, bool ads, bool analytics)
        {
            PlayerPrefs.SetInt(KeyChoice, (int)choice);
            PlayerPrefs.SetInt(KeyAds, ads ? 1 : 0);
            PlayerPrefs.SetInt(KeyAnalytics, analytics ? 1 : 0);
            PlayerPrefs.SetInt(KeyVersion, Version);
            PlayerPrefs.Save();
            AdsService.Instance.ApplyConsent();
            Changed?.Invoke();
        }
        public static void AcceptAll() => Set(ConsentChoice.Accepted, true, true);
        public static void DeclineAll() => Set(ConsentChoice.Declined, false, false);

        /// <summary>Settings > Privacy hook: clears nothing, just reopens the popup so the choice can change.</summary>
        public static void Reopen(Action onDone = null) => GdprPopup.Show(onDone);
    }
}
