using System;
using TMPro;
using UnityEngine;

namespace HooliganManager.UIKit.Wp15
{
    /// <summary>WP15 part 2: Settings popup (screen 05). Registers itself as the router's "settings" handler at startup.</summary>
    public static partial class Wp15Popups
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void RegisterSettings() => SettingsOpener = Settings;

        // ---------------- Settings ----------------

        public static void Settings()
        {
            var panel = Frame("SettingsPopup", 1400, 880, 40);
            Wp15Ui.Ribbon(panel.transform, "Settings", Wp15Accent.Reward, Wp15Anchor.Top, 0, -38, 640, 84, 52);
            CloseButton(panel);
            var tabs = Wp15Ui.Rect("Tabs", panel.transform, Wp15Anchor.TopLeft, 40, 80, 300, 360); Wp15Ui.Column(tabs, 12);
            string[] tabNames = { "Game", "Graphics", "Controls", "Account" }; string[] tabIcons = { "sound", "gear", "move", "user" };
            for (int i = 0; i < 4; i++)
            {
                var tb = Wp15Ui.Button(tabs, tabNames[i], tabIcons[i], i == 0 ? Wp15Accent.Firm : Wp15Accent.Steel, Wp15ButtonSize.Small, Wp15Anchor.TopLeft, 0, 0, 300);
                Wp15Ui.Size(tb, 300, 80);
            }
            var body = Wp15Ui.Rect("Body", panel.transform, Wp15Anchor.TopLeft, 372, 80, 990, 760);
            var col = Wp15Ui.Column(body, 26); col.childControlHeight = false;
            SliderRow(body, "Music", SettingsService.MusicVolume, v => SettingsService.MusicVolume = v);
            SliderRow(body, "Sound FX", SettingsService.SfxVolume, v => SettingsService.SfxVolume = v);
            var toggles = Wp15Ui.Rect("Toggles", body); Wp15Ui.Size(toggles, 990, 90); { var hl = Wp15Ui.Row(toggles, 20, TextAnchor.MiddleLeft, true); hl.childControlHeight = true; hl.childForceExpandHeight = true; }   // 23 Dec: cards fill the row height (they collapsed to their tiny preferred height)
            ToggleCard(toggles, "vibrate", "Vibration", SettingsService.Vibration, v => SettingsService.Vibration = v);
            ToggleCard(toggles, "special", "Reduced motion", GameFeedback.ReducedMotion, v => GameFeedback.ReducedMotion = v);
            var qLabel = Wp15Ui.Text(body, "Graphics quality", Wp15Anchor.TopLeft, 0, 0, 600, 34, 26, T.textMuted, true); Wp15Ui.Size(qLabel, 990, 34);
            var seg = Wp15Ui.Segmented(body, new[] { "Battery", "Balanced", "High" }, (int)SettingsService.Quality, i => SettingsService.ApplyQuality((QualityTier)i));
            Wp15Ui.Size(seg, 990, 76);
            var lang = Wp15Ui.Rect("Language", body); Wp15Ui.Size(lang, 990, 72);
            Wp15Ui.Text(lang, "Language", Wp15Anchor.Left, 0, 0, 230, 72, 30, T.text, true);
            var langBtn = Wp15Ui.Button(lang, (SettingsService.Language ?? "en").ToUpperInvariant(), "globe", Wp15Accent.Steel, Wp15ButtonSize.Small, Wp15Anchor.Right, 0, 0, 740);
            langBtn.Clicked += () => Wp15Router.Request("language");
            var links = Wp15Ui.Rect("Links", body); Wp15Ui.Size(links, 990, 72); Wp15Ui.Row(links, 16, TextAnchor.MiddleLeft);
            if (IapService.RestoreVisible) Wp15Ui.Button(links, "Restore purchases", null, Wp15Accent.Steel, Wp15ButtonSize.Small, Wp15Anchor.Left, 0, 0, 290).Clicked += () => IapService.Instance.Restore();
            Wp15Ui.Button(links, "Privacy", null, Wp15Accent.Steel, Wp15ButtonSize.Small, Wp15Anchor.Left, 0, 0, 190).Clicked += () => Wp15Router.Request("privacy");
            Wp15Ui.Button(links, "Support", null, Wp15Accent.Steel, Wp15ButtonSize.Small, Wp15Anchor.Left, 0, 0, 190).Clicked += () => Wp15Router.Request("support");
            // 23 Dec FTUE: replay the tutorial of the mode you are in (Police in the Police city, else Hooligan).
            Wp15Ui.Button(links, "Replay tutorial", null, Wp15Accent.Steel, Wp15ButtonSize.Small, Wp15Anchor.Left, 0, 0, 272).Clicked += () => { Close(); if (HooliganManager.NewCity.Police.PoliceOperation.Instance) Wp15PoliceFtue.Replay(); else if (PoliceCityMode.Active) GuidedCityTutorial.Replay(true); else Wp15HooliganFtue.Replay(); };
        }

        static void SliderRow(Transform parent, string label, float value, Action<float> set)
        {
            var row = Wp15Ui.Rect(label, parent); Wp15Ui.Size(row, 990, 56);
            Wp15Ui.Text(row, label, Wp15Anchor.Left, 0, 0, 230, 56, 30, T.text, true);
            var pct = Wp15Ui.Text(row, Mathf.RoundToInt(value * 100).ToString(), Wp15Anchor.Right, 0, 0, 80, 56, 32, T.text, true, TextAlignmentOptions.MidlineRight);
            var s = Wp15Ui.Slider(row, value, v => { set(v); pct.SetText("{0}", Mathf.RoundToInt(v * 100)); });
            Wp15Ui.Place((RectTransform)s.transform, Wp15Anchor.Left, 250, 0, 640, 48);
        }

        static void ToggleCard(Transform parent, string icon, string label, bool on, Action<bool> set)
        {
            var card = Wp15Ui.Panel("Toggle_" + label, parent, Wp15Anchor.Left, 0, 0, 485, 90, null, null, false);
            Wp15Ui.Icon(card.transform, icon, Wp15Anchor.Left, 20, 0, 44);
            Wp15Ui.Text(card.transform, label, Wp15Anchor.Left, 80, 0, 260, 90, 30, T.text);
            var tg = Wp15Ui.Toggle(card.transform, on, set);
            Wp15Ui.Place((RectTransform)tg.transform, Wp15Anchor.Right, 20, 0, 100, 54);
        }
    }
}
