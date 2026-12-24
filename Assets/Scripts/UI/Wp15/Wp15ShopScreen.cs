using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace HooliganManager.UIKit.Wp15
{
    public enum Wp15ShopTab { Daily, Offers, Currency, Items }

    /// <summary>One sellable card. The view only reads these; the source owns all economy logic.</summary>
    public sealed class Wp15ShopCard
    {
        public string id, title, subtitle, sprite = "cur_gems", tag;   // tag = "Best value", "Most popular", "-50%"
        public string price;                    // "€4.99", "Free", "250"
        public Currency? priceCurrency;          // set for soft-currency prices (icon in the button)
        public bool owned, locked, adButton, highlight;
        public Wp15Accent accent = Wp15Accent.Firm;
    }

    /// <summary>
    /// Data + actions behind the WP15 shop. ui-crowd-lane's ShopController/catalogue implements this (or wraps it);
    /// <see cref="Wp15EconomyShopSource"/> (WP16) is the default binding. The view never grants or spends anything itself.
    /// </summary>
    public interface IWp15ShopSource
    {
        event Action Changed;
        // Daily tab
        int AdsLeftToday { get; }
        int AdsPerDay { get; }
        long AdCooldownSeconds { get; }           // 0 = an ad can be watched now
        string AdResetText { get; }               // "14:22:10"
        IReadOnlyList<Wp15ShopCard> AdRewards { get; }
        int LoginDayIndex { get; }                // 0..6, the next claimable day
        bool LoginReady { get; }
        string LoginWaitText { get; }
        IReadOnlyList<Wp15ShopCard> LoginDays { get; }
        // Other tabs
        IReadOnlyList<Wp15ShopCard> Cards(Wp15ShopTab tab);
        // Actions (the source shows rewards through Wp15Popups when done)
        void WatchAd(string cardId);
        void ClaimLogin();
        void Buy(string cardId);
        bool RestoreVisible { get; }
        void Restore();
    }

    /// <summary>The WP15 shop: header, currency bar, four tabs, card grid. Open with Wp15ShopScreen.Open("gems").</summary>
    public sealed class Wp15ShopScreen : Wp15Screen
    {
        public static IWp15ShopSource Source;     // set by integration; falls back to Wp15EconomyShopSource
        static Wp15ShopScreen instance;

        Wp15Button[] tabButtons; RectTransform content, page; Wp15ShopTab tab;
        TextMeshProUGUI adCounter, adNote, loginNote; float nextTick;

        public static Wp15ShopScreen Open(string currencyKey = null)
        {
            if (Source == null) Source = new Wp15EconomyShopSource();
            if (!instance)
            {
                instance = Create<Wp15ShopScreen>("WP15 Shop", 400);
                if (Application.isPlaying) DontDestroyOnLoad(instance.gameObject);
            }
            var t = string.IsNullOrEmpty(currencyKey) ? Wp15ShopTab.Daily
                  : currencyKey == "offers" ? Wp15ShopTab.Offers
                  : currencyKey == "items" ? Wp15ShopTab.Items
                  : currencyKey == "daily" ? Wp15ShopTab.Daily : Wp15ShopTab.Currency;
            instance.Show(); instance.SelectTab(t, false);
            return instance;
        }

        protected override void Build()
        {
            var bg = Wp15Ui.Image("Bg", Back, null, T.ink1); Wp15Ui.Fill(bg.rectTransform);
            var hatch = Wp15Ui.Image("Hatch", Back, Wp15Atlas.Get("hatch"), new Color(1, 1, 1, .6f)); hatch.type = Image.Type.Tiled; Wp15Ui.Fill(hatch.rectTransform);
            var back = Wp15Ui.IconButton(Safe, "back", "Back", Wp15Anchor.TopLeft, 48, 28);
            back.Clicked += Hide;
            var title = Wp15Ui.Text(Safe, "Shop", Wp15Anchor.TopLeft, 160, 28, 500, 88, T.h1, T.text, true);
            Wp15CurrencyBar.Create(Safe, Wp15Anchor.TopRight, 48, 28, false);
            Enter(back, Wp15Enter.SlideRight, 0f); Enter(title, Wp15Enter.SlideRight, .04f);

            var tabs = Wp15Ui.Rect("Tabs", Safe, Wp15Anchor.TopLeft, 48, 150, 360, 520); Wp15Ui.Column(tabs, 14);
            string[] names = { "Daily free", "Offers", "Currency", "Items" }; string[] icons = { "ad", "flag", "plus", "medkit" };
            tabButtons = new Wp15Button[4];
            for (int i = 0; i < 4; i++)
            {
                var k = (Wp15ShopTab)i;
                tabButtons[i] = Wp15Ui.Button(tabs, names[i], icons[i], Wp15Accent.Steel, Wp15ButtonSize.Medium, Wp15Anchor.TopLeft, 0, 0, 360);
                Wp15Ui.Size(tabButtons[i], 360, 104);
                tabButtons[i].Clicked += () => SelectTab(k, true);
            }
            Enter(tabs, Wp15Enter.SlideRight, .06f);
            if (Source != null && Source.RestoreVisible)
                Wp15Ui.Button(Safe, "Restore", null, Wp15Accent.Steel, Wp15ButtonSize.Small, Wp15Anchor.BottomLeft, 48, 40, 360).Clicked += () => Source.Restore();

            content = Wp15Ui.Rect("Content", Safe); Wp15Ui.Fill(content, 450, 40, 48, 150);
        }

        protected override void OnShown() { if (Source != null) { Source.Changed -= Rebuild; Source.Changed += Rebuild; } }
        void OnDestroy() { if (Source != null) Source.Changed -= Rebuild; if (instance == this) instance = null; }

        void Rebuild() { if (gameObject.activeInHierarchy) SelectTab(tab, false); }

        public void SelectTab(Wp15ShopTab t, bool animate)
        {
            tab = t;
            for (int i = 0; i < tabButtons.Length; i++) { tabButtons[i].SetAccent(i == (int)t ? Wp15Accent.Firm : Wp15Accent.Steel); }
            for (int i = content.childCount - 1; i >= 0; i--) Destroy(content.GetChild(i).gameObject);
            page = Wp15Ui.Rect("Page", content); Wp15Ui.Fill(page);
            adCounter = adNote = loginNote = null;
            if (Source == null) return;
            if (t == Wp15ShopTab.Daily) BuildDaily(); else BuildGrid(Source.Cards(t), t);
        }

        // ---------------- Daily free ----------------

        void BuildDaily()
        {
            var ads = Wp15Ui.Panel("Ads", page, Wp15Anchor.TopLeft, 0, 0, 1850, 420, "Free rewards · watch an ad", T.firm);
            Wp15Ui.FillWidth(ads.rectTransform, 0, 0, 0, 420);   // stretch: safe-area width differs per device
            adCounter = Wp15Ui.Tag(ads.transform, Source.AdsLeftToday + " / " + Source.AdsPerDay + " left today", T.firm, T.textOnLight, Wp15Anchor.TopRight, 30, 10, 44, 26).GetComponentInChildren<TextMeshProUGUI>();
            adNote = Wp15Ui.Text(ads.transform, "", Wp15Anchor.TopRight, 380, 10, 420, 44, 26, T.textMuted, false, TextAlignmentOptions.MidlineRight);
            var row = Wp15Ui.Rect("Row", ads.transform); Wp15Ui.Fill(row, 30, 30, 30, 90); { var hl = Wp15Ui.Row(row, 24, TextAnchor.MiddleLeft, true); hl.childControlHeight = true; hl.childForceExpandHeight = true; }   // 23 Dec: cards fill the row height (they collapsed to their tiny preferred height)
            var cards = Source.AdRewards; var pops = new RectTransform[cards.Count];
            for (int i = 0; i < cards.Count; i++) pops[i] = Card(row, cards[i], 0, 0).transform as RectTransform;
            Wp15Motion.StaggerPop(pops, .05f, .06f, .85f);

            var login = Wp15Ui.Panel("Login", page, Wp15Anchor.TopLeft, 0, 460, 1850, 400, "7-day login", T.reward);
            Wp15Ui.FillWidth(login.rectTransform, 0, 0, 460, 400);
            loginNote = Wp15Ui.Text(login.transform, "", Wp15Anchor.TopRight, 30, 10, 520, 44, 26, T.textMuted, false, TextAlignmentOptions.MidlineRight);
            var days = Wp15Ui.Rect("Days", login.transform); Wp15Ui.Fill(days, 30, 30, 30, 90); { var hl = Wp15Ui.Row(days, 16, TextAnchor.MiddleLeft, true); hl.childControlHeight = true; hl.childForceExpandHeight = true; }   // 23 Dec: cards fill the row height (they collapsed to their tiny preferred height)
            var list = Source.LoginDays; var dpops = new RectTransform[list.Count];
            for (int i = 0; i < list.Count; i++)
            {
                var d = list[i]; bool today = i == Source.LoginDayIndex;
                var card = Wp15Ui.Panel("Day" + i, days, Wp15Anchor.Center, 0, 0, 220, 260, null, null, today);
                if (today) { var ring = Wp15Ui.Image("Ring", card.transform, Wp15Atlas.Get("frame"), Source.LoginReady ? T.reward : T.steelHi); Wp15Ui.Fill(ring.rectTransform, -4, -4, -4, -4); ring.raycastTarget = false; ring.transform.SetAsFirstSibling(); }
                Wp15Ui.Text(card.transform, "Day " + (i + 1), Wp15Anchor.Top, 0, 14, 200, 40, 26, today ? T.reward : T.textMuted, true, TextAlignmentOptions.Center);
                Wp15Ui.Image("Icon", card.transform, Wp15Anchor.Center, 0, 0, i == 6 ? 120 : 96, i == 6 ? 120 : 96, Wp15Atlas.Get(d.sprite), d.owned ? new Color(1, 1, 1, .35f) : Color.white);
                // 23 Dec: a combined reward ("+3 +£500") wrapped and showed "+3 +£": main amount big, the extra on a small second line
                string main = d.subtitle ?? "", extra = null; int cut = main.IndexOf(" +", 1, System.StringComparison.Ordinal);
                if (cut > 0) { extra = main.Substring(cut + 1).Trim(); main = main.Substring(0, cut).Trim(); }
                var mainText = Wp15Ui.Text(card.transform, main, Wp15Anchor.Bottom, 0, extra != null ? 40 : 14, 200, 46, 32, T.text, true, TextAlignmentOptions.Center);
                mainText.textWrappingMode = TextWrappingModes.NoWrap;
                if (extra != null) { var ex = Wp15Ui.Text(card.transform, extra, Wp15Anchor.Bottom, 0, 12, 200, 30, 22, T.reward, true, TextAlignmentOptions.Center); ex.textWrappingMode = TextWrappingModes.NoWrap; }
                if (d.owned) Wp15Ui.Icon(card.transform, "check", Wp15Anchor.TopRight, 10, 10, 44, T.firm);
                if (today && Source.LoginReady)
                {
                    var b = card.gameObject.AddComponent<Button>(); b.transition = Selectable.Transition.None;
                    b.onClick.AddListener(() => Source.ClaimLogin());
                    card.gameObject.AddComponent<Wp15Breathe>().amount = .03f;
                }
                dpops[i] = card.rectTransform;
            }
            Wp15Motion.StaggerPop(dpops, .2f, .05f, .85f);
            Tick(true);
        }

        protected override void Update()
        {
            base.Update();
            if (Time.unscaledTime >= nextTick) Tick(false);
        }

        /// <summary>Once per second: cooldown and reset texts. SetText with numbers avoids string garbage for the counter.</summary>
        void Tick(bool force)
        {
            nextTick = Time.unscaledTime + 1f;
            if (Source == null || (!force && !adNote)) return;
            if (adCounter) adCounter.SetText("{0} / {1} LEFT TODAY", Source.AdsLeftToday, Source.AdsPerDay);
            if (adNote)
            {
                long cd = Source.AdCooldownSeconds;
                UiText.Set(adNote, Source.AdsLeftToday <= 0 ? "Resets " + Source.AdResetText : cd > 0 ? "Next ad in " + DailyRewardService.Format(cd) : "Ad ready");
            }
            if (loginNote) UiText.Set(loginNote, Source.LoginReady ? "Today's reward is ready" : Source.LoginWaitText);
        }

        // ---------------- Grid tabs ----------------

        void BuildGrid(IReadOnlyList<Wp15ShopCard> cards, Wp15ShopTab t)
        {
            if (cards == null || cards.Count == 0)
            {
                var empty = Wp15Ui.Panel("Empty", page, Wp15Anchor.Center, 0, 0, 1000, 360);
                Wp15Ui.Icon(empty.transform, t == Wp15ShopTab.Items ? "medkit" : "cart", Wp15Anchor.Top, 0, 50, 110, T.textMuted);
                Wp15Ui.Text(empty.transform, t == Wp15ShopTab.Items ? "No outfits on sale right now" : "Nothing on sale right now", Wp15Anchor.Bottom, 0, 70, 900, 90, T.h3, T.text, true, TextAlignmentOptions.Center);
                Wp15Motion.Pop(empty.rectTransform, 0f, .85f);
                return;
            }
            var grid = page.gameObject.AddComponent<GridLayoutGroup>();
            bool wide = t == Wp15ShopTab.Offers;
            grid.cellSize = wide ? new Vector2(900, 400) : new Vector2(440, 400); grid.spacing = new Vector2(30, 30);
            grid.childAlignment = TextAnchor.UpperLeft;
            var pops = new RectTransform[cards.Count];
            for (int i = 0; i < cards.Count; i++) pops[i] = Card(page, cards[i], 0, 0).transform as RectTransform;
            Wp15Motion.StaggerPop(pops, .04f, .06f, .85f);
        }

        Image Card(Transform parent, Wp15ShopCard c, float x, float y)
        {
            var card = Wp15Ui.Panel("Card_" + c.id, parent, Wp15Anchor.TopLeft, x, y, 440, 300, null, null, false);
            if (c.highlight) { var glow = Wp15Ui.Image("Glow", card.transform, Wp15Atlas.Get("glow"), new Color(T.reward.r, T.reward.g, T.reward.b, .35f)); Wp15Ui.Fill(glow.rectTransform, -30, -30, -30, -30); glow.transform.SetAsFirstSibling(); }
            // 23 Dec: stack from the button up (button, gap, subtitle, title); the icon fills what is left above. Ad-row cards are
            // shorter than grid cards, and the old top-anchored labels slid under the WATCH button.
            bool sub = !string.IsNullOrEmpty(c.subtitle);
            float btnTop = 22 + T.buttonSmall + 12, titleY = btnTop + (sub ? 34 : 0), iconBottom = titleY + 50;
            if (sub) Wp15Ui.Text(card.transform, c.subtitle, Wp15Anchor.Bottom, 0, btnTop, 400, 32, 24, T.textMuted, false, TextAlignmentOptions.Center);
            Wp15Ui.Text(card.transform, c.title, Wp15Anchor.Bottom, 0, titleY, 400, 44, 32, T.text, true, TextAlignmentOptions.Center);
            var iconBox = Wp15Ui.Rect("IconBox", card.transform); Wp15Ui.Fill(iconBox, 20, iconBottom, 20, 18);
            if (!c.locked)
            {   // radial plate by type, centred on the icon
                var plate = Wp15Ui.Image("Plate", iconBox, Wp15Atlas.Get("plateRadial"), (c.highlight ? T.reward : T.Accent(c.accent)) * new Color(1, 1, 1, .55f));
                Wp15Ui.Fill(plate.rectTransform, -40, -40, -40, -40); plate.preserveAspect = true;
            }
            var icon = Wp15Ui.Image("Icon", iconBox, Wp15Atlas.Get(c.sprite), c.locked ? new Color(1, 1, 1, .4f) : Color.white);
            Wp15Ui.Fill(icon.rectTransform); icon.preserveAspect = true;
            { var ir = icon.rectTransform; ir.anchorMin = new Vector2(.5f, 0); ir.anchorMax = new Vector2(.5f, 1); ir.pivot = new Vector2(.5f, .5f); ir.sizeDelta = new Vector2(130, 0); ir.anchoredPosition = Vector2.zero; }
            if (!string.IsNullOrEmpty(c.tag)) Wp15Premium.Ribbon(card.transform, c.tag, c.tag.IndexOf("sale", System.StringComparison.OrdinalIgnoreCase) >= 0 ? T.rival : T.reward, Wp15Anchor.TopLeft, -14, -14, 220, 48, 24);   // 23 Dec premium: SALE / BEST VALUE ribbon
            Wp15Button btn;
            if (c.owned)
            {
                btn = Wp15Ui.Button(card.transform, "Owned", "check", Wp15Accent.Steel, Wp15ButtonSize.Small, Wp15Anchor.Bottom, 0, 22, 360); btn.Interactable = false;
            }
            else
            {
                btn = Wp15Ui.Button(card.transform, c.price, c.adButton ? "ad" : null, c.accent, Wp15ButtonSize.Small, Wp15Anchor.Bottom, 0, 22, 360); btn.Primary();
                if (c.priceCurrency.HasValue && btn.icon) { btn.icon.sprite = Wp15Atlas.Currency(c.priceCurrency.Value); btn.icon.color = Color.white; btn.icon.gameObject.SetActive(true); }
                btn.Interactable = !c.locked || c.adButton;   // 23 Dec: a locked ad card stays tappable and answers with a toast instead of a dead button
                string id = c.id; bool ad = c.adButton;
                btn.Clicked += () => { if (ad) Source.WatchAd(id); else Source.Buy(id); };
            }
            return card;
        }
    }

}
