using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace HooliganManager.UIKit
{
    /// <summary>
    /// Settings popup controller. Assign the controls in the inspector (or from a builder); every control is optional.
    /// Put <see cref="UiPopupAnimator"/> on the same object for the scale-in. Link buttons raise UnityEvents the shop/account
    /// code can subscribe to (privacy policy, GDPR consent, account).
    /// </summary>
    public sealed class SettingsPopup : MonoBehaviour
    {
        [Header("Audio / feel")]
        public Slider musicSlider, sfxSlider;
        public Toggle vibrationToggle;
        [Header("Quality")]
        public Button lowButton, mediumButton, highButton;
        public Color selectedColor = new Color32(97, 193, 116, 255), idleColor = new Color32(18, 27, 34, 255);
        public TextMeshProUGUI qualityNote;
        [Header("Language (placeholder)")]
        public TMP_Dropdown languageDropdown;
        [Header("Links")]
        public Button privacyButton, gdprButton, accountButton, closeButton;
        public UnityEvent onPrivacy, onGdpr, onAccount, onClosed;
        public TextMeshProUGUI accountLabel;

        bool binding;

        void Awake()
        {
            musicSlider?.onValueChanged.AddListener(v => { if (!binding) SettingsService.MusicVolume = v; });
            sfxSlider?.onValueChanged.AddListener(v => { if (!binding) SettingsService.SfxVolume = v; });
            vibrationToggle?.onValueChanged.AddListener(v => { if (binding) return; SettingsService.Vibration = v; if (v) SettingsService.Vibrate(); });
            lowButton?.onClick.AddListener(() => SetQuality(QualityTier.Low));
            mediumButton?.onClick.AddListener(() => SetQuality(QualityTier.Medium));
            highButton?.onClick.AddListener(() => SetQuality(QualityTier.High));
            languageDropdown?.onValueChanged.AddListener(i => { if (!binding && i >= 0 && i < SettingsService.Languages.Length) SettingsService.Language = SettingsService.Languages[i]; });
            privacyButton?.onClick.AddListener(() => onPrivacy?.Invoke());
            gdprButton?.onClick.AddListener(() => onGdpr?.Invoke());
            accountButton?.onClick.AddListener(() => onAccount?.Invoke());
            closeButton?.onClick.AddListener(Close);
        }

        void OnEnable() => Refresh();

        public void Open()
        {
            var anim = GetComponent<UiPopupAnimator>();
            if (anim) anim.Open(); else gameObject.SetActive(true);
            Refresh();
        }

        public void Close()
        {
            var anim = GetComponent<UiPopupAnimator>();
            if (anim && gameObject.activeInHierarchy) anim.Close(() => onClosed?.Invoke());
            else { gameObject.SetActive(false); onClosed?.Invoke(); }
        }

        void SetQuality(QualityTier tier) { SettingsService.Quality = tier; Refresh(); }

        public void Refresh()
        {
            binding = true;
            if (musicSlider) { musicSlider.minValue = 0; musicSlider.maxValue = 1; musicSlider.value = SettingsService.MusicVolume; }
            if (sfxSlider) { sfxSlider.minValue = 0; sfxSlider.maxValue = 1; sfxSlider.value = SettingsService.SfxVolume; }
            if (vibrationToggle) vibrationToggle.isOn = SettingsService.Vibration;
            if (languageDropdown)
            {
                languageDropdown.ClearOptions();
                languageDropdown.AddOptions(new System.Collections.Generic.List<string>(SettingsService.Languages.Length > 0 ? new[] { "English" } : new string[0]));
                languageDropdown.value = Mathf.Max(0, System.Array.IndexOf(SettingsService.Languages, SettingsService.Language));
            }
            binding = false;
            var q = SettingsService.Quality;
            Tint(lowButton, q == QualityTier.Low); Tint(mediumButton, q == QualityTier.Medium); Tint(highButton, q == QualityTier.High);
            if (qualityNote) qualityNote.text = "Quality: " + q.ToString().ToUpperInvariant() + (SettingsService.HasQualityChoice ? "" : " (auto)");
        }

        void Tint(Button b, bool on) { if (b && b.targetGraphic) b.targetGraphic.color = on ? selectedColor : idleColor; }
    }
}
