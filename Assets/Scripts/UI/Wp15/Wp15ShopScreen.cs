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
    /// until then <see cref="LegacyShopSource"/> binds the current services. The view never grants or spends anything itself.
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
        public static IWp15ShopSource Source;     // set by integration; falls back to LegacyShopSource
        static Wp15ShopScreen instance;

        Wp15Button[] tabButtons; RectTransform content, page; Wp15ShopTab tab;
        TextMeshProUGUI adCounter, adNote, loginNote; float nextTick;

        public static Wp15ShopScreen Open(string currencyKey = null)
        {
            if (Source == null) Source = new LegacyShopSource();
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
            var row = Wp15Ui.Rect("Row", ads.transform); Wp15Ui.Fill(row, 30, 30, 30, 90); Wp15Ui.Row(row, 24, TextAnchor.MiddleLeft, true).childControlHeight = true;
            var cards = Source.AdRewards; var pops = new RectTransform[cards.Count];
            for (int i = 0; i < cards.Count; i++) pops[i] = Card(row, cards[i], 0, 0).transform as RectTransform;
            Wp15Motion.StaggerPop(pops, .05f, .06f, .85f);

            var login = Wp15Ui.Panel("Login", page, Wp15Anchor.TopLeft, 0, 460, 1850, 400, "7-day login", T.reward);
            Wp15Ui.FillWidth(login.rectTransform, 0, 0, 460, 400);
            loginNote = Wp15Ui.Text(login.transform, "", Wp15Anchor.TopRight, 30, 10, 520, 44, 26, T.textMuted, false, TextAlignmentOptions.MidlineRight);
            var days = Wp15Ui.Rect("Days", login.transform); Wp15Ui.Fill(days, 30, 30, 30, 90); Wp15Ui.Row(days, 16, TextAnchor.MiddleLeft, true).childControlHeight = true;
            var list = Source.LoginDays; var dpops = new RectTransform[list.Count];
            for (int i = 0; i < list.Count; i++)
            {
                var d = list[i]; bool today = i == Source.LoginDayIndex;
                var card = Wp15Ui.Panel("Day" + i, days, Wp15Anchor.Center, 0, 0, 220, 260, null, null, today);
                if (today) { var ring = Wp15Ui.Image("Ring", card.transform, Wp15Atlas.Get("frame"), Source.LoginReady ? T.reward : T.steelHi); Wp15Ui.Fill(ring.rectTransform, -4, -4, -4, -4); }
                Wp15Ui.Text(card.transform, "Day " + (i + 1), Wp15Anchor.Top, 0, 14, 200, 40, 26, today ? T.reward : T.textMuted, true, TextAlignmentOptions.Center);
                Wp15Ui.Image("Icon", card.transform, Wp15Anchor.Center, 0, 0, i == 6 ? 120 : 96, i == 6 ? 120 : 96, Wp15Atlas.Get(d.sprite), d.owned ? new Color(1, 1, 1, .35f) : Color.white);
                Wp15Ui.Text(card.transform, d.subtitle, Wp15Anchor.Bottom, 0, 14, 200, 46, 32, T.text, true, TextAlignmentOptions.Center);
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
                Wp15Ui.Text(empty.transform, t == Wp15ShopTab.Items ? "Strategic items arrive with the economy update" : "Nothing on sale right now", Wp15Anchor.Bottom, 0, 70, 900, 90, T.h3, T.text, true, TextAlignmentOptions.Center);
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
            var icon = Wp15Ui.Image("Icon", card.transform, Wp15Anchor.Top, 0, 46, 130, 130, Wp15Atlas.Get(c.sprite), c.locked ? new Color(1, 1, 1, .4f) : Color.white);
            Wp15Ui.Text(card.transform, c.title, Wp15Anchor.Top, 0, 184, 400, 44, 32, T.text, true, TextAlignmentOptions.Center);
            if (!string.IsNullOrEmpty(c.subtitle)) Wp15Ui.Text(card.transform, c.subtitle, Wp15Anchor.Top, 0, 226, 400, 36, 24, T.textMuted, false, TextAlignmentOptions.Center);
            if (!string.IsNullOrEmpty(c.tag)) Wp15Ui.Tag(card.transform, c.tag, T.reward, T.textOnGold, Wp15Anchor.TopLeft, -8, -12, 44, 24);
            Wp15Button btn;
            if (c.owned)
            {
                btn = Wp15Ui.Button(card.transform, "Owned", "check", Wp15Accent.Steel, Wp15ButtonSize.Small, Wp15Anchor.Bottom, 0, 22, 360); btn.Interactable = false;
            }
            else
            {
                btn = Wp15Ui.Button(card.transform, c.price, c.adButton ? "ad" : null, c.accent, Wp15ButtonSize.Small, Wp15Anchor.Bottom, 0, 22, 360);
                if (c.priceCurrency.HasValue && btn.icon) { btn.icon.sprite = Wp15Atlas.Currency(c.priceCurrency.Value); btn.icon.color = Color.white; btn.icon.gameObject.SetActive(true); }
                btn.Interactable = !c.locked;
                string id = c.id; bool ad = c.adButton;
                btn.Clicked += () => { if (ad) Source.WatchAd(id); else Source.Buy(id); };
            }
            return card;
        }
    }

    /// <summary>
    /// Binds the WP15 shop to the services that exist today: IapService/IapCatalog (packs, No-Ads), DailyRewardService
    /// (7-day login), EconomyService.GemOffers (currency exchange) and AdsService (rewarded ads).
    /// PLACEHOLDER: the 5-per-day ad quota and ad reward amounts live here in PlayerPrefs until WP16 economy values land.
    /// </summary>
    public sealed class LegacyShopSource : IWp15ShopSource
    {
        public event Action Changed;
        const string QuotaKey = "HM.Wp15.AdQuota", DayKey = "HM.Wp15.AdQuotaDay", LastKey = "HM.Wp15.AdLast";
        public const int PerDay = 5; public const long Cooldown = 120;
        static readonly (Currency c, int amount)[] AdTable = { (Currency.Gems, 5), (Currency.Cash, 1000), (Currency.Supplies, 25), (Currency.Intel, 10) };

        readonly List<Wp15ShopCard> adCards = new List<Wp15ShopCard>(), loginCards = new List<Wp15ShopCard>(), scratch = new List<Wp15ShopCard>();

        public LegacyShopSource()
        {
            EconomyService.Changed += (c, d, b, r) => Changed?.Invoke();
            IapService.Delivered += p => Changed?.Invoke();
        }

        static long Now => DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        static int Today => (int)(Now / 86400);
        static int Used { get { if (PlayerPrefs.GetInt(DayKey, -1) != Today) return 0; return PlayerPrefs.GetInt(QuotaKey, 0); } }

        public int AdsLeftToday => Mathf.Max(0, PerDay - Used);
        public int AdsPerDay => PerDay;
        public long AdCooldownSeconds { get { long last = long.TryParse(PlayerPrefs.GetString(LastKey, "0"), out var l) ? l : 0; return Math.Max(0, last + Cooldown - Now); } }
        public string AdResetText => DailyRewardService.Format((Today + 1) * 86400L - Now);

        public IReadOnlyList<Wp15ShopCard> AdRewards
        {
            get
            {
                adCards.Clear(); bool can = AdsLeftToday > 0 && AdCooldownSeconds == 0;
                for (int i = 0; i < AdTable.Length; i++)
                {
                    var r = AdTable[i];
                    adCards.Add(new Wp15ShopCard { id = "ad_" + i, title = "+" + r.amount.ToString("N0") + " " + r.c, sprite = Wp15RewardItem.Of(r.c, 0).sprite, price = "Watch", adButton = true, locked = !can, accent = Wp15Accent.Firm });
                }
                return adCards;
            }
        }

        public int LoginDayIndex { get { DailyRewardService.Status(out _, out var d); return Mathf.Clamp(d, 0, 6); } }
        public bool LoginReady => DailyRewardService.Status(out _, out _) == DailyStatus.Ready;
        public string LoginWaitText
        {
            get
            {
                var s = DailyRewardService.Status(out var secs, out _);
                return s == DailyStatus.Waiting ? "Next reward in " + DailyRewardService.Format(secs) : s == DailyStatus.ClockError ? "Check your device clock" : s == DailyStatus.NoSave ? "Start a career to claim" : "";
            }
        }

        public IReadOnlyList<Wp15ShopCard> LoginDays
        {
            get
            {
                loginCards.Clear(); var days = DailyRewardTable.Load().days; int next = LoginDayIndex;
                for (int i = 0; i < 7 && days != null && i < days.Length; i++)
                    loginCards.Add(new Wp15ShopCard { id = "day" + i, sprite = Wp15RewardItem.Of(days[i].currency, 0).sprite, subtitle = days[i].amount.ToString("N0"), owned = i < next });
                return loginCards;
            }
        }

        public IReadOnlyList<Wp15ShopCard> Cards(Wp15ShopTab tab)
        {
            scratch.Clear();
            if (tab == Wp15ShopTab.Items) return scratch;   // WP16: strategic items (recruit tokens, medkits, speed-ups, heat reducer)
            var iap = IapService.Instance; var cat = IapCatalog.Load();
            if (tab == Wp15ShopTab.Offers)
            {
                foreach (var p in cat.products)
                    if (p != null && p.removeAds) scratch.Add(new Wp15ShopCard { id = p.id, title = p.title, subtitle = p.description, sprite = "icon_ad", price = iap ? iap.PriceOf(p) : p.fallbackPrice, owned = iap && iap.Owned(p), locked = iap && !iap.CanBuy(p) && !iap.Owned(p), accent = Wp15Accent.Reward, highlight = true, tag = "No ads" });
                return scratch;
            }
            int best = -1, bestGems = 0;
            foreach (var p in cat.products)
            {
                if (p == null || p.removeAds) continue;
                if (p.gems > bestGems) { bestGems = p.gems; best = scratch.Count; }
                scratch.Add(new Wp15ShopCard { id = p.id, title = p.gems > 0 ? p.gems.ToString("N0") + " Gems" : p.title, subtitle = p.cash > 0 ? "+" + p.cash.ToString("N0") + " Cash" : p.description, sprite = p.gems > 0 ? "cur_gems" : "cur_cash", price = iap ? iap.PriceOf(p) : p.fallbackPrice, locked = iap && !iap.CanBuy(p), accent = Wp15Accent.Firm });
            }
            if (best >= 0) { scratch[best].tag = "Best value"; scratch[best].highlight = true; }
            var offers = EconomyService.GemOffers;
            for (int i = 0; i < offers.Length; i++)
            {
                var o = offers[i];
                scratch.Add(new Wp15ShopCard { id = "x" + i, title = o.label, subtitle = "+" + o.amount.ToString("N0") + " " + o.to, sprite = Wp15RewardItem.Of(o.to, 0).sprite, price = o.gems.ToString("N0"), priceCurrency = Currency.Gems, locked = !EconomyService.CanAfford(Currency.Gems, o.gems), accent = Wp15Accent.Steel });
            }
            return scratch;
        }

        public void WatchAd(string cardId)
        {
            if (AdsLeftToday <= 0 || AdCooldownSeconds > 0) return;
            int idx = cardId != null && cardId.StartsWith("ad_") && int.TryParse(cardId.Substring(3), out var k) ? Mathf.Clamp(k, 0, AdTable.Length - 1) : 0;
            var ads = AdsService.Instance;
            if (!ads) return;
            ads.ShowRewarded("shop_" + idx, ok =>
            {
                if (!ok) return;
                int used = Used + 1;
                PlayerPrefs.SetInt(DayKey, Today); PlayerPrefs.SetInt(QuotaKey, used); PlayerPrefs.SetString(LastKey, Now.ToString()); PlayerPrefs.Save();
                var r = AdTable[idx];
                EconomyService.Grant(r.c, r.amount, "shop_ad");
                Wp15Popups.AdReward(r.c, r.amount, AdsLeftToday, PerDay, AdResetText, () => WatchAd(cardId), null);
                Changed?.Invoke();
            });
        }

        public void ClaimLogin()
        {
            if (!DailyRewardService.TryClaim(out var reward) || reward == null) return;
            Wp15Popups.Reward(new Wp15RewardSpec { ribbon = "Daily reward", headline = reward.label, items = new[] { Wp15RewardItem.Of(reward.currency, reward.amount) }, primary = "Collect" });
            Changed?.Invoke();
        }

        public void Buy(string cardId)
        {
            if (cardId != null && cardId.Length > 1 && cardId[0] == 'x' && int.TryParse(cardId.Substring(1), out var i) && i < EconomyService.GemOffers.Length)
            {
                var o = EconomyService.GemOffers[i];
                Wp15Popups.Confirm("Exchange?", o.label, "+" + o.amount.ToString("N0") + " " + o.to, "cart", Currency.Gems, o.gems, "Exchange", () =>
                {
                    if (EconomyService.Exchange(o)) Wp15Popups.Reward(new Wp15RewardSpec { ribbon = "Exchanged", headline = o.label, items = new[] { Wp15RewardItem.Of(o.to, o.amount) } });
                });
                return;
            }
            var iap = IapService.Instance; if (iap) iap.Buy(cardId);   // IapService delivers and raises Delivered → Changed
        }

        public bool RestoreVisible => IapService.RestoreVisible;
        public void Restore() { var iap = IapService.Instance; if (iap) iap.Restore(); }
    }
}
