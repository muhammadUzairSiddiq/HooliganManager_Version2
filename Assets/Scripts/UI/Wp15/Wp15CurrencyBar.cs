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
        public bool showAdd = true;

        /// <summary>Builds the bar as a right-aligned row; width ≈ 4 x 262 + gaps.</summary>
        public static Wp15CurrencyBar Create(Transform parent, Wp15Anchor a, float x, float y, bool showAdd = true)
        {
            var rt = Wp15Ui.Rect("CurrencyBar", parent, a, x, y, 1100, 72);
            var bar = rt.gameObject.AddComponent<Wp15CurrencyBar>(); bar.showAdd = showAdd; bar.Build();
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
                var chip = Wp15Ui.Image("Chip_" + Keys[i], transform, Wp15Atlas.Get("pillFrame"), new Color(th.steel.r * .6f, th.steel.g * .6f, th.steel.b * .6f, .95f));
                chip.pixelsPerUnitMultiplier = 1f;
                float w = showAdd ? 262 : 206;
                Wp15Ui.Size(chip, w, 72);
                chips[i] = chip.rectTransform;
                // 23 Dec premium: chunky pill (inner gloss band + dark lip), glossy plate behind the currency icon
                var gloss = Wp15Ui.Image("Gloss", chip.transform, Wp15Atlas.Get("pill"), new Color(1, 1, 1, .1f)); gloss.type = Image.Type.Sliced; Wp15Ui.FillWidth(gloss.rectTransform, 6, 6, 5, 30);
                chip.gameObject.AddComponent<Shadow>().effectDistance = new Vector2(0, -5);
                Wp15Premium.Plate(chip.transform, Wp15Anchor.Left, -34, 0, 120, Color.white);
                var icon = Wp15Ui.Image("Icon", chip.transform, Wp15Anchor.Left, -14, 0, 80, 80, Wp15Atlas.Currency(Order[i]), Color.white);
                values[i] = Wp15Ui.Text(chip.transform, "0", Wp15Anchor.Left, 74, 0, w - 74 - (showAdd ? 70 : 16), 72, 36, th.text, true);
                values[i].fontStyle = values[i].font == Wp15Fonts.Display ? FontStyles.Normal : FontStyles.Bold; values[i].characterSpacing = 1; values[i].enableAutoSizing = true; values[i].fontSizeMin = 24;
                if (showAdd)
                {
                    var add = Wp15Ui.IconButton(chip.transform, "plus", "Add_" + Keys[i], Wp15Anchor.Right, 9, 0, 54, Wp15Accent.Firm);
                    add.body.sprite = Wp15Atlas.Get("pill"); add.body.type = Image.Type.Sliced; add.body.color = th.firm;   // 23 Dec premium: bevelled glossy "+"
                    add.gameObject.AddComponent<Shadow>().effectDistance = new Vector2(0, -4);
                    add.icon.color = th.textOnLight;
                    string action = "shop:" + Keys[i];
                    add.Clicked += () => Wp15Router.Request(action);
                }
            }
        }

        void OnEnable() { EconomyService.Changed += OnChanged; Snap(); }
        void OnDisable() => EconomyService.Changed -= OnChanged;

        void OnChanged(Currency c, int delta, int balance, string reason)
        {
            int i = System.Array.IndexOf(Order, c); if (i < 0) return;
            target[i] = balance; countStart[i] = Time.unscaledTime;
            Wp15Motion.Punch(chips[i], 1.15f);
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
                if (k >= 1f) { shown[i] = target[i]; Write(i, v, true); Wp15Motion.Punch(values[i].rectTransform, 1.22f, .22f); }   // number bounce on landing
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
