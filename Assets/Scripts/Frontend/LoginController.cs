using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace HooliganManager.Frontend
{
    /// <summary>
    /// First scene. Starts the guest login, shows its status and moves on to MainMenu. Offline (no SDK / no title id)
    /// continues after a short beat. Optional email sign-in. Built by Editor/Frontend/FrontendSceneBuilder.
    /// </summary>
    public sealed class LoginController : MonoBehaviour
    {
        public string nextScene = "MainMenu";
        public TextMeshProUGUI statusText;
        public Button guestButton, emailButton, skipButton;
        public GameObject emailPanel;
        public TMP_InputField emailField, passwordField;

        bool leaving;

        void Start()
        {
            if (Application.isPlaying) { enabled = false; return; }   // 25 Dec: the WP15 Login screen (Wp15LoginScreen) owns the sign-in flow; this legacy controller auto-advanced (guest login, timeout) without any tap
            var config = PlayFabConfig.Load();
            bool configured = PlayFabConfig.EffectiveTitleId.Length > 0;
            bool email = config != null && config.allowEmail && configured;
            if (emailPanel) emailPanel.SetActive(email);
            if (emailButton) { emailButton.gameObject.SetActive(email); emailButton.onClick.AddListener(OnEmail); }
            if (guestButton) guestButton.onClick.AddListener(OnGuest);
            if (skipButton) skipButton.onClick.AddListener(() => { PlayFabAuthService.GoOffline("skipped"); Leave(); });
            PlayFabAuthService.Changed += OnChanged;
            Show(PlayFabAuthService.Caption);
            if (!configured) { Show("OFFLINE · GUEST (PlayFab not configured)"); OnGuest(); }
            else if (config == null || config.autoGuestLogin) OnGuest();
            StartCoroutine(Timeout((config != null ? config.timeoutSeconds : 8f) + 6f));   // covers login + cloud-save check
        }

        void OnDestroy() => PlayFabAuthService.Changed -= OnChanged;
        void OnChanged(AuthState s) => Show(PlayFabAuthService.Caption);
        void Show(string text) { if (statusText) statusText.text = text; }

        void OnGuest() => PlayFabAuthService.LoginGuest((ok, info) => { if (ok) Leave(); });

        void OnEmail()
        {
            PlayFabAuthService.LoginEmail(emailField ? emailField.text : "", passwordField ? passwordField.text : "", (ok, info) =>
            {
                if (ok) Leave(); else Show(info);
            });
        }

        IEnumerator Timeout(float seconds)
        {
            float until = Time.realtimeSinceStartup + Mathf.Max(2f, seconds);
            while (!leaving && Time.realtimeSinceStartup < until) yield return null;
            if (!leaving) { PlayFabAuthService.GoOffline("timeout"); Leave(); }
        }

        void Leave()
        {
            if (leaving) return;
            leaving = true;
            StartCoroutine(Go());
        }

        IEnumerator Go()
        {
            float t = Time.realtimeSinceStartup + (PlayFabAuthService.Online ? .3f : .9f);   // let the status be read
            while (Time.realtimeSinceStartup < t) yield return null;
            if (Application.CanStreamedLevelBeLoaded(nextScene)) HooliganManager.UIKit.UiScreenTransition.Load(nextScene);
            else Debug.LogError("[Login] scene '" + nextScene + "' is not in Build Settings");
        }
    }
}
