using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace HooliganManager.UIKit
{
    /// <summary>
    /// Wallet strip: kit icon + live balance for cash, gems, supplies and intel from EconomyService. Builds its chips under its own
    /// RectTransform (1600x900 top-left authored units like LandscapeUI) and refreshes on EconomyService.Changed. Shows 0 when no save is loaded.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CurrencyBar : MonoBehaviour
    {
        public float chipWidth = 176f, chipHeight = 44f, gap = 8f;
        readonly TextMeshProUGUI[] labels = new TextMeshProUGUI[4];
        static readonly Currency[] Order = { Currency.Cash, Currency.Gems, Currency.Supplies, Currency.Intel };
        static readonly string[] IconKey = { "cash", "gems", "supplies", "intel" };
        float next;

        void Awake() => Build();
        void OnEnable() { EconomyService.Changed += OnChanged; Refresh(); }
        void OnDisable() => EconomyService.Changed -= OnChanged;
        void OnChanged(Currency c, int delta, int balance, string reason) => Refresh();
        void Update() { if (Time.unscaledTime < next) return; next = Time.unscaledTime + 1f; Refresh(); }   // save loads after the scene starts

        void Build()
        {
            if (labels[0]) return;
            var theme = UiKitTheme.Current;
            for (int i = 0; i < 4; i++)
            {
                var chip = LandscapeUI.Panel("Chip" + IconKey[i], transform, i * (chipWidth + gap), 0, chipWidth, chipHeight);
                var o = chip.GetComponent<Outline>(); if (o) { if (Application.isPlaying) Destroy(o); else DestroyImmediate(o); }
                if (theme && theme.panelGlass) UiKitSkin.Panel(chip);
                var icon = theme ? theme.Icon(IconKey[i]) : null;
                if (icon)
                {
                    var img = LandscapeUI.Image("Icon", chip.transform, 6, 4, chipHeight - 8, chipHeight - 8, icon, Color.white, true); img.raycastTarget = false;
                }
                labels[i] = LandscapeUI.Text("Value", chip.transform, "0", chipHeight, 2, chipWidth - chipHeight - 8, chipHeight - 4, 22, LandscapeUI.White, true, TextAlignmentOptions.MidlineLeft);
                labels[i].enableAutoSizing = true; labels[i].fontSizeMin = 12; labels[i].fontSizeMax = 24;
                if (!icon) labels[i].text = IconKey[i].ToUpperInvariant() + " 0";
            }
        }

        public void Refresh()
        {
            if (!labels[0]) Build();
            for (int i = 0; i < 4; i++)
            {
                if (!labels[i]) continue;
                int v = EconomyService.Ready ? EconomyService.Balance(Order[i]) : 0;
                string text = (i == 0 ? "£" : "") + v.ToString("N0");
                if (!UiKitTheme.Current || !UiKitTheme.Current.Icon(IconKey[i])) text = IconKey[i].ToUpperInvariant() + " " + text;
                UiText.Set(labels[i], text);
            }
        }
    }
}
