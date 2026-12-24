using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using HooliganManager.Frontend;

namespace HooliganManager.UIKit.Wp15
{
    /// <summary>
    /// Full settings screen (replaces the earlier popup as the router's "settings" handler): tabs Audio, Graphics, Controls, Account, Privacy, About.
    /// Everything persists in PlayerPrefs (GameFeedback, UserSettings, ConsentService) and applies immediately. Rows are 120 canvas units tall
    /// (48 dp or more on a phone), the popup frame is inside the safe area. Reachable from the main menu and the in-match pause panel.
    /// </summary>
    public static partial class Wp15Popups
    {
        /// <summary>Set by the privacy-policy owner when the real URL exists; empty = the button says "not available yet".</summary>
        public static string PrivacyPolicyUrl = "";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void RegisterSettingsPro() => SettingsOpener = SettingsPro;   // runs after the SubsystemRegistration of the old popup

        const float RowH = 120f, BodyW = 1450f;
        static readonly string[] ProTabs = { "Audio", "Graphics", "Controls", "Account", "Privacy", "About" };
        static readonly string[] ProIcons = { "sound", "monitor", "move", "user", "shield", "info" };   // 24 Dec: own icon per tab

        public static void SettingsPro() => SettingsPro(0);

        public static void SettingsPro(int tab)
        {
            var panel = Frame("SettingsPopup", 2000, 980, 20, false);
            if (!MobileLifecycle.InMatch && panel.transform.parent && panel.transform.parent.parent is Transform popupRoot)
            {   // 24 Dec: blurred key art + dim behind the card, like the shop (in a match the game stays visible under the dim)
                var cover = Wp15CoverImage.Create(popupRoot, Resources.Load<Texture2D>(Wp15CoverImage.MenuBackgroundPath), "SettingsBackdrop");
                cover.image.color = new Color(.36f, .38f, .42f, 1f); cover.transform.SetAsFirstSibling();
                if (popupRoot.Find("Dim") is Transform d && d.GetComponent<Image>() is Image di) di.color = new Color(.02f, .03f, .06f, .62f);
            }
            Wp15Ui.Ribbon(panel.transform, "Settings", Wp15Accent.Reward, Wp15Anchor.Top, 0, -38, 640, 84, 52);
            CloseButton(panel);
            var tabs = Wp15Ui.Rect("Tabs", panel.transform, Wp15Anchor.TopLeft, 36, 70, 400, 860);
            var body = Wp15Ui.Rect("Body", panel.transform, Wp15Anchor.TopLeft, 480, 70, BodyW, 860);
            int current = Mathf.Clamp(tab, 0, ProTabs.Length - 1);
            Action show = null;
            show = () =>
            {
                foreach (Transform c in tabs) UnityEngine.Object.Destroy(c.gameObject);
                foreach (Transform c in body) UnityEngine.Object.Destroy(c.gameObject);
                var tcol = Wp15Ui.Column(tabs, 10); tcol.childControlHeight = false; tcol.childForceExpandHeight = false;
                for (int i = 0; i < ProTabs.Length; i++)
                {
                    int idx = i;
                    var tb = Wp15Ui.Button(tabs, ProTabs[i], ProIcons[i], i == current ? Wp15Accent.Firm : Wp15Accent.Steel, Wp15ButtonSize.Small, Wp15Anchor.TopLeft, 0, 0, 400);
                    Wp15Ui.Size(tb, 400, 124);
                    tb.Clicked += () => { current = idx; show(); };
                }
                var sr = Wp15Ui.ScrollList(body, out var bc);   // 25 Dec: pages taller than the body scroll
                var col = Wp15Ui.Column(bc, 12); col.childControlHeight = false; col.childForceExpandHeight = false;
                switch (current)
                {
                    case 0: AudioPage(bc); break;
                    case 1: GraphicsPage(bc, show); break;
                    case 2: ControlsPage(bc); break;
                    case 3: AccountPage(bc); break;
                    case 4: PrivacyPage(bc); break;
                    default: AboutPage(bc); break;
                }
                Wp15Ui.ScrollRefresh(sr, true);
            };
            show();
        }

        // ---- rows -------------------------------------------------------------------------------------------------

        static RectTransform ProRow(Transform parent, string label, string sub = null)
        {
            var card = Wp15Ui.Panel("Row_" + label, parent, Wp15Anchor.TopLeft, 0, 0, BodyW, RowH, null, null, true);
            Wp15Ui.Size(card, BodyW, RowH);
            Wp15Ui.Text(card.transform, label, Wp15Anchor.Left, 30, sub != null ? 16 : 0, 520, 60, 34, T.text, true);
            if (sub != null) Wp15Ui.Text(card.transform, sub, Wp15Anchor.Left, 30, -26, 560, 40, 24, T.textMuted);
            return card.rectTransform;
        }

        static void SliderPro(Transform parent, string label, float value, Action<float> set, string suffix = "%", float min = 0f, float max = 1f)
        {
            var row = ProRow(parent, label);
            float norm = Mathf.InverseLerp(min, max, value);
            var pct = Wp15Ui.Text(row, Mathf.RoundToInt(value * 100) + suffix, Wp15Anchor.Right, 30, 0, 130, 60, 34, T.text, true, TextAlignmentOptions.MidlineRight);
            var s = Wp15Ui.Slider(row, norm, v => { float real = Mathf.Lerp(min, max, v); set(real); pct.SetText(Mathf.RoundToInt(real * 100) + suffix); });
            Wp15Ui.Place((RectTransform)s.transform, Wp15Anchor.Right, 180, 0, 700, 112);   // whole 112-unit strip is the touch area
        }

        static void TogglePro(Transform parent, string label, string sub, bool on, Action<bool> set)
        {
            var row = ProRow(parent, label, sub);
            var tg = Wp15Ui.Toggle(row, on, set);
            Wp15Ui.Place((RectTransform)tg.transform, Wp15Anchor.Right, 40, 0, 100, 54);
            var hit = row.GetComponent<Image>();   // the whole row toggles: 120 units tall, not just the 54-unit switch
            var btn = row.gameObject.GetComponent<Button>(); if (!btn) btn = row.gameObject.AddComponent<Button>();
            btn.transition = Selectable.Transition.None; btn.targetGraphic = hit;
            btn.onClick.AddListener(() => tg.isOn = !tg.isOn);
        }

        static void SegmentedPro(Transform parent, string label, string[] options, int selected, Action<int> set)
        {
            var row = ProRow(parent, label);
            var seg = Wp15Ui.Segmented(row, options, selected, set);
            Wp15Ui.Place((RectTransform)seg.transform, Wp15Anchor.Right, 30, 0, Mathf.Min(900, options.Length * 230), 100);
        }

        static void InfoPro(Transform parent, string label, string value)
        {
            var row = ProRow(parent, label);
            var v = Wp15Ui.Text(row, value, Wp15Anchor.Right, 30, 0, 820, 80, 30, T.textMuted, false, TextAlignmentOptions.MidlineRight);
            v.textWrappingMode = TextWrappingModes.NoWrap; v.overflowMode = TextOverflowModes.Ellipsis;
        }

        static void ButtonPro(Transform parent, string label, string sub, string button, Action click)
        {
            var row = ProRow(parent, label, sub);
            var b = Wp15Ui.Button(row, button, null, Wp15Accent.Steel, Wp15ButtonSize.Small, Wp15Anchor.Right, 30, 0, 460);
            Wp15Ui.Size(b, 460, 100);
            b.Clicked += click;
        }

        // ---- pages ------------------------------------------------------------------------------------------------

        static void AudioPage(Transform p)
        {
            SliderPro(p, "Music", GameFeedback.MusicVolume, v => GameFeedback.MusicVolume = v);
            SliderPro(p, "Sound effects", GameFeedback.SfxVolume, v => GameFeedback.SfxVolume = v);
            SliderPro(p, "Crowd", UserSettings.CrowdVolume, v => UserSettings.CrowdVolume = v);
            TogglePro(p, "Mute everything", "Music and effects", GameFeedback.MusicMuted && GameFeedback.SfxMuted, on => { GameFeedback.MusicMuted = on; GameFeedback.SfxMuted = on; PlayerPrefs.Save(); });
        }

        static void GraphicsPage(Transform p, Action refresh)
        {
            SegmentedPro(p, "Quality", new[] { "Auto", "Low", "Medium", "High" }, UserSettings.QualityChoice, i => UserSettings.QualityChoice = i);
            SegmentedPro(p, "Frame rate", new[] { "30 fps", "60 fps" }, UserSettings.Fps >= 60 ? 1 : 0, i => UserSettings.Fps = i == 1 ? 60 : 30);
            TogglePro(p, "Battery saver", "30 fps, shorter shadows, fewer people", UserSettings.BatterySaver, on => UserSettings.BatterySaver = on);
            TogglePro(p, "Reduce motion", "Fewer animations, no shake or drifting", GameFeedback.ReducedMotion, on => { GameFeedback.ReducedMotion = on; GameFeedback.SavePreferences(); });   // 24 Dec motion pass 2
            InfoPro(p, "Current tier", MobileQualityTier.Current + "  ·  " + SystemInfo.systemMemorySize + " MB RAM");
        }

        static void ControlsPage(Transform p)
        {
            SliderPro(p, "Camera pan speed", UserSettings.PanSensitivity, v => UserSettings.PanSensitivity = v, "%", 0.5f, 2f);
            TogglePro(p, "Invert pinch zoom", "Pinch out zooms out", UserSettings.InvertPinch, on => UserSettings.InvertPinch = on);
            TogglePro(p, "Haptics", "Vibration on taps and hits", Haptics.Enabled, on => { Haptics.Enabled = on; if (on) Haptics.Medium(); });
            ButtonPro(p, "Replay basics", "Practise the first lesson again; progress is kept", "Replay basics", ReplayBasics);
        }

        static float replayArmedAt = -10f;
        /// <summary>Two taps within 4 s. Starts the first lesson of the current mode as practice (no features are re-locked, no level changes).</summary>
        static void ReplayBasics()
        {
            if (Time.unscaledTime - replayArmedAt > 4f) { replayArmedAt = Time.unscaledTime; Wp15Toast.Show("Tap again to restart the basics"); return; }
            replayArmedAt = -10f;
            bool police = HooliganManager.NewCity.Police.PoliceOperation.Instance || PoliceCityMode.Active;
            // Practice run of the first lesson: nothing is re-locked and no level changes. Hooligan = ui-crowd-lane levels, Police = its tutorial replay.
            Close();
            if (police) HooliganManager.NewCity.Police.PoliceLessons.ReplayAsPractice(); else Wp15HooliganLevels.Replay(1);
            Wp15Toast.Show(police ? "Police basics started" : "Hooligan basics started");
        }

        static void AccountPage(Transform p)
        {
            string id = PlayFabAuthService.Online && !string.IsNullOrEmpty(PlayFabAuthService.PlayFabId) ? PlayFabAuthService.PlayFabId : PlayFabAuthService.GuestId;
            id = string.IsNullOrEmpty(id) ? "-" : id.Substring(0, Mathf.Min(8, id.Length)).ToUpperInvariant();
            InfoPro(p, "Player ID", id + "  ·  " + PlayFabAuthService.Caption);
            InfoPro(p, "Cloud save", CloudSaveService.Status);
            ButtonPro(p, "Purchases", "Bring back items bought before", "Restore purchases", () =>
            {
                if (IapService.Instance) IapService.Instance.Restore();
                Wp15Toast.Show(IapService.Instance && !string.IsNullOrEmpty(IapService.Instance.Status) ? IapService.Instance.Status : "Restore requested");
            });
            // 25 Dec (developer): account actions here too, same dialogs as the Profile page. Cancel / done reopens this tab.
            string mail = Wp15Account.Masked(Wp15Account.Email);
            InfoPro(p, "Account", Wp15Account.Status + (mail.Length > 0 ? "  \u00B7  " + mail : ""));
            if (Wp15Account.IsGuest)
                ButtonPro(p, "Link email", "Keep your progress if you change phone", "Link email", () => { if (Busy()) return; Wp15ProfileScreen.LinkPopup(() => SettingsPro(3)); });
            ButtonPro(p, "Log out", Wp15Account.IsGuest ? "Guest progress stays only on this device" : "Sign back in with your email", "Log out", () => { if (Busy()) return; Wp15ProfileScreen.AskLogOut(() => SettingsPro(3)); });
        }

        /// <summary>Account changes only from the menus, never in the middle of a match.</summary>
        static bool Busy() { if (!MobileLifecycle.InMatch) return false; Wp15Toast.Show("Open this from the main menu"); return true; }

        static void PrivacyPage(Transform p)
        {
            TogglePro(p, "Personalised ads", "Off = ads are not tailored to you", ConsentService.PersonalisedAds, on => ConsentService.Set(ConsentChoice.Custom, on, ConsentService.Analytics));
            TogglePro(p, "Analytics", "Anonymous usage data", ConsentService.Analytics, on => ConsentService.Set(ConsentChoice.Custom, ConsentService.PersonalisedAds, on));
            if (!string.IsNullOrEmpty(PrivacyPolicyUrl))   // 24 Dec: the row only shows once a policy URL is set
                ButtonPro(p, "Privacy policy", "Opens in your browser", "Read policy", () => Application.OpenURL(PrivacyPolicyUrl));
            ButtonPro(p, "Consent screen", MobileLifecycle.InMatch ? "Available from the main menu" : "Show the full consent choices again", "Review", () =>
            {
                if (MobileLifecycle.InMatch) { Wp15Toast.Show("Open this from the main menu"); return; }
                Close(); GameManager.LoadScene("Gdpr");
            });
        }

        static void AboutPage(Transform p)
        {
            string guid = Application.buildGUID ?? ""; string build = guid.Length >= 6 ? guid.Substring(0, 6).ToUpperInvariant() : "dev";
            InfoPro(p, "Version", Application.version + "  (build " + build + ")");
            InfoPro(p, "Unity", Application.unityVersion + "  ·  " + Application.platform);
            var row = ProRow(p, "Credits");
            var t = Wp15Ui.Text(row, "Design, art and code by the Hooligan Manager team.  Barlow font: The Barlow Project Authors, SIL Open Font License 1.1.", Wp15Anchor.Right, 30, 0, 860, 100, 24, T.textMuted, false, TextAlignmentOptions.MidlineRight);
            t.textWrappingMode = TextWrappingModes.Normal;
        }
    }
}
