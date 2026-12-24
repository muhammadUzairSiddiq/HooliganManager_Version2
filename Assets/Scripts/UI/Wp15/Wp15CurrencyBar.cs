using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace HooliganManager.UIKit.Wp15
{
    /// <summary>
    /// WP15 currency bar: Cash, Supplies, Intel, Gems chips (oversized icon, tabular number, green +). Each + routes "shop:&lt;currency&gt;".
    /// Live from EconomyService.Changed; a changed chip punches and its number counts up. Shown on every screen after login.
    /// </summary>
    public sealed class Wp15CurrencyBar : MonoBehaviour
    {
        static readonly Currency[] Order = { Currency.Cash, Currency.Supplies, Currency.Intel, Currency.Gems };
        static readonly string[] Keys = { "cash", "supplies", "intel", "gems" };
        readonly TextMeshProUGUI[] values = new TextMeshProUGUI[4];
        readonly RectTransform[] chips = new RectTransform[4];
        readonly int[] shown = new int[4], target = new int[4];
        readonly float[] countStart = new float[4];
        bool built; float nextPoll;
        public bool showAdd = true, compact;

        /// <summary>Builds the bar as a right-aligned row; width ≈ 4 x 262 + gaps.</summary>
        public static Wp15CurrencyBar Create(Transform parent, Wp15Anchor a, float x, float y, bool showAdd = true, bool compact = false)
        {   // 24 Dec menu pass: compact = cash + gems only (the main menu top bar; supplies / intel live in the shop and the HUD)
            var rt = Wp15Ui.Rect("CurrencyBar", parent, a, x, y, compact ? 560 : 1100, 72);
            // 25 Dec: AddComponent runs OnEnable -> Snap -> Build at once, before compact was set, so every "compact" bar built all four
            // chips (cash, supplies crate, intel envelope cut at the right edge). Configure while inactive, then enable.
            rt.gameObject.SetActive(false);
            var bar = rt.gameObject.AddComponent<Wp15CurrencyBar>(); bar.showAdd = showAdd; bar.compact = compact;
            rt.gameObject.SetActive(true); bar.Build();
            return bar;
        }

        void Build()
        {
            if (built) return; built = true;
            var th = Wp15Theme.Current;
            var row = Wp15Ui.Row((RectTransform)transform, 16, TextAnchor.MiddleRight);
            row.reverseArrangement = false;
            for (int i = 0; i < 4; i++)
            {
                if (compact && (Order[i] == Currency.Supplies || Order[i] == Currency.Intel)) continue;
                var glassPill = Wp15Glass.Pill;
                var chip = Wp15Ui.Image("Chip_" + Keys[i], transform, glassPill ? glassPill : Wp15Atlas.Get("pillFrame"), glassPill ? Color.white : new Color(th.steel.r * .6f, th.steel.g * .6f, th.steel.b * .6f, .95f));
                chip.type = Image.Type.Sliced; chip.pixelsPerUnitMultiplier = 1f;
                float w = showAdd ? 262 : 206;
                Wp15Ui.Size(chip, w, 72);
                chips[i] = chip.rectTransform;
                chip.gameObject.AddComponent<Shadow>().effectDistance = new Vector2(0, -5);
                if (!glassPill)
                {   // 23 Dec premium: chunky pill (inner gloss band + dark lip), glossy plate behind the currency icon
                    var gloss = Wp15Ui.Image("Gloss", chip.transform, Wp15Atlas.Get("pill"), new Color(1, 1, 1, .1f)); gloss.type = Image.Type.Sliced; Wp15Ui.FillWidth(gloss.rectTransform, 6, 6, 5, 30);
                    Wp15Premium.Plate(chip.transform, Wp15Anchor.Left, -34, 0, 120, Color.white);
                }
                var icon = Wp15Ui.Image("Icon", chip.transform, Wp15Anchor.Left, -18, 0, glassPill ? 96 : 80, glassPill ? 96 : 80, Wp15Atlas.Currency(Order[i]), Color.white);   // 24 Dec theme: 3D currency icon overhangs the glass pill
                values[i] = Wp15Ui.Text(chip.transform, "0", Wp15Anchor.Left, 74, 0, w - 74 - (showAdd ? 70 : 16), 72, 36, th.text, true);
                values[i].fontStyle = values[i].font == Wp15Fonts.Display ? FontStyles.Normal : FontStyles.Bold; values[i].characterSpacing = 1; values[i].enableAutoSizing = true; values[i].fontSizeMin = 24;
                if (showAdd)
                {
                    var add = Wp15Ui.IconButton(chip.transform, "plus", "Add_" + Keys[i], Wp15Anchor.Right, 9, 0, 54, Wp15Accent.Firm);
                    if (!Wp15Style.Enabled)   // 24 Dec flair: the style layer already makes it a chunky green 3D button
                    {
                        add.body.sprite = Wp15Atlas.Get("pill"); add.body.type = Image.Type.Sliced; add.body.color = th.firm;   // 23 Dec premium: bevelled glossy "+"
                        add.gameObject.AddComponent<Shadow>().effectDistance = new Vector2(0, -4);
                        add.icon.color = th.textOnLight;
                    }
                    string action = "shop:" + Keys[i];
                    add.Clicked += () => Wp15Router.Request(action);
                }
            }
        }

        static Wp15CurrencyBar active;
        /// <summary>25 Dec: true while a bar is already on screen (a popup then adds none).</summary>
        public static bool AnyVisible => active && active.isActiveAndEnabled;
        /// <summary>24 Dec flair: the pill of <paramref name="c"/> on the newest visible bar (Wp15Juice.FlyToPill target). Null when none.</summary>
        public static RectTransform ChipFor(Currency c)
        {
            int i = System.Array.IndexOf(Order, c);
            return active && active.isActiveAndEnabled && i >= 0 ? active.chips[i] : null;
        }

        void OnEnable() { EconomyService.Changed += OnChanged; Snap(); active = this; }
        void OnDisable() { EconomyService.Changed -= OnChanged; if (active == this) active = null; }

        void OnChanged(Currency c, int delta, int balance, string reason)
        {
            int i = System.Array.IndexOf(Order, c); if (i < 0 || !chips[i]) return;
            target[i] = balance; countStart[i] = Time.unscaledTime;
            Wp15Motion.Punch(chips[i], 1.15f);
            if (delta > 0) { Wp15Motion.Burst(chips[i], Wp15Theme.Current.reward, 10, .05f, 140f); Wp15Sfx.CoinCascade(); HooliganManager.Haptics.Light(); }   // 24 Dec flair: purchase / reward burst
        }

        void Snap()
        {
            if (!built) Build();
            for (int i = 0; i < 4; i++) { int v = EconomyService.Ready ? EconomyService.Balance(Order[i]) : 0; target[i] = shown[i] = v; Write(i, v, true); }
        }

        void Update()
        {
            if (Time.unscaledTime >= nextPoll)   // the save can load after the scene starts
            {
                nextPoll = Time.unscaledTime + 1f;
                for (int i = 0; i < 4; i++) { int v = EconomyService.Ready ? EconomyService.Balance(Order[i]) : 0; if (v != target[i]) { target[i] = v; countStart[i] = Time.unscaledTime; } }
            }
            for (int i = 0; i < 4; i++)
            {
                if (shown[i] == target[i]) continue;
                float k = Wp15Motion.Reduced ? 1f : Mathf.Clamp01((Time.unscaledTime - countStart[i]) / .6f);
                int v = k >= 1f ? target[i] : Mathf.RoundToInt(Mathf.Lerp(shown[i], target[i], k * k * (3f - 2f * k)));
                if (k >= 1f) { shown[i] = target[i]; Write(i, v, true); if (values[i]) Wp15Motion.Punch(values[i].rectTransform, 1.22f, .22f); }   // number bounce on landing
                else Write(i, v, false);
            }
        }

        void Write(int i, int v, bool final)
        {
            if (!values[i]) return;
            if (final) UiText.Set(values[i], "<mspace=.56em>" + v.ToString("N0"));   // tabular digits: the bar does not jitter while counting
            else values[i].SetText("<mspace=.56em>{0}", v);   // allocation-free while counting
        }
    }
}
