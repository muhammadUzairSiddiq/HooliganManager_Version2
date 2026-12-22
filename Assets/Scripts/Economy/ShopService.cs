using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public enum OfferAvailability { Available, Owned, Hidden, Unavailable }

/// <summary>One shop entry as data. A UI only reads it and calls <see cref="ShopService.Buy"/>; it never needs rules.</summary>
public sealed class ShopOffer
{
    public IapProduct product;
    public string Key => product.id;
    public IapKind Kind => product.kind;
    public string title, description, price, badge;
    public OfferAvailability availability;
    public long secondsLeft;                 // limited offer window
    public readonly List<KeyValuePair<Currency, int>> grants = new List<KeyValuePair<Currency, int>>();
    public bool CanBuy => availability == OfferAvailability.Available;
}

/// <summary>
/// WP16 UI-agnostic shop facade: catalogue with visibility rules, daily login, rewarded-ad offers, gem exchange.
/// No UI code: ui-design-lane builds any look on top of Offers()/DailyView()/AdOffers()/ExchangeOffers().
/// Real money only ever flows through IapService (idempotent per transaction, Police-safe); ads through AdOfferService.
/// </summary>
public static class ShopService
{
    // ── Catalogue ────────────────────────────────────────────────────────────
    public static IReadOnlyList<ShopOffer> Offers()
    {
        var iap = IapService.Instance; var list = new List<ShopOffer>(); var d = GameManager.Data;
        bool best = false;
        foreach (var p in iap.Catalog.products)
        {
            if (p == null) continue;
            var o = new ShopOffer { product = p, title = p.title, description = p.description, price = iap.PriceOf(p) };
            if (p.cash > 0) o.grants.Add(new KeyValuePair<Currency, int>(Currency.Cash, p.cash));
            if (p.gems > 0) o.grants.Add(new KeyValuePair<Currency, int>(Currency.Gems, p.gems));
            if (p.supplies > 0) o.grants.Add(new KeyValuePair<Currency, int>(Currency.Supplies, p.supplies));
            if (p.intel > 0) o.grants.Add(new KeyValuePair<Currency, int>(Currency.Intel, p.intel));
            o.availability = !IsSellable(p) ? OfferAvailability.Hidden : iap.Owned(p) ? OfferAvailability.Owned : iap.CanBuy(p) ? OfferAvailability.Available : OfferAvailability.Unavailable;
            if (p.limited && o.availability == OfferAvailability.Available) o.secondsLeft = LimitedSecondsLeft();
            o.badge = p.kind == IapKind.StarterBundle ? "ONE TIME" : p.limited ? "LIMITED" : p.kind == IapKind.NoAds ? "NO ADS" : null;
            if (!best && p.id == "gems_medium") { o.badge = "BEST VALUE"; best = true; }
            list.Add(o);
        }
        return list.Where(o => o.availability != OfferAvailability.Hidden).ToList();
    }

    /// <summary>Visibility rules (guardrails and WP16): no-ads only while forced ads exist; starter bundle after Mission 1;
    /// limited offer only inside its saved window; everything else always.</summary>
    public static bool IsSellable(IapProduct p)
    {
        var d = GameManager.Data; if (p == null) return false;
        switch (p.kind)
        {
            case IapKind.NoAds:
                if (GameManager.Data?.RemoveAdsEntitlement == true) return true;     // an owned entitlement may still display as owned
                return AdsService.ForcedAdsEnabled;   // MAX: interstitials/banners are off by config (client: rewarded only), so removal is not sold
            case IapKind.StarterBundle:
                return d != null && (CampaignMissions.Completed(d, 1) || IapService.Instance.OwnedOneTime(p));
            case IapKind.LimitedOffer:
                return IsLimitedOpen();
            default: return true;
        }
    }

    // ── Limited offer window (saved; uses the highest UTC ever seen, never rewinds) ──
    static long Now(ShopState s) => Math.Max(DailyRewardService.UtcNow(), s.highestSeenUtc);
    public static bool IsLimitedOpen()
    {
        var s = EconomyService.Shop; if (s == null) return false;
        return s.limitedStartUtc > 0 && !s.limitedBought && Now(s) < s.limitedStartUtc + EconomyBalanceTable.Load().limitedOfferHours * 3600L;
    }
    public static long LimitedSecondsLeft()
    {
        var s = EconomyService.Shop; if (s == null || !IsLimitedOpen()) return 0;
        return s.limitedStartUtc + EconomyBalanceTable.Load().limitedOfferHours * 3600L - Now(s);
    }
    /// <summary>Call when the shop opens (a player-initiated moment, never mid-play): opens the limited window when it is due.</summary>
    public static void OnShopOpened()
    {
        var d = GameManager.Data; var s = EconomyService.Shop; if (d == null || s == null) return;
        DailyRewardService.Observe();
        long now = Now(s); var bal = EconomyBalanceTable.Load();
        if (s.limitedStartUtc > 0 && now >= s.limitedStartUtc + bal.limitedOfferHours * 3600L)
        {   // window ended: next appearance after the repeat gap
            s.limitedNextUtc = Math.Max(s.limitedNextUtc, s.limitedStartUtc + bal.limitedOfferRepeatDays * 86400L);
            s.limitedStartUtc = 0; s.limitedBought = false;
        }
        if (s.limitedBought && s.limitedStartUtc > 0) { s.limitedNextUtc = Math.Max(s.limitedNextUtc, s.limitedStartUtc + bal.limitedOfferRepeatDays * 86400L); s.limitedStartUtc = 0; s.limitedBought = false; }
        if (s.limitedStartUtc <= 0 && CampaignMissions.Completed(d, 1) && now >= s.limitedNextUtc) { s.limitedStartUtc = now; s.limitedBought = false; GameManager.Save(); }
    }

    public static bool Buy(string key) => IapService.Instance.Buy(key);

    // ── Daily login ──────────────────────────────────────────────────────────
    public sealed class DailyView
    {
        public DailyStatus status; public long secondsUntilReady; public int nextDayIndex, streak;
        public DailyReward[] days;
        public AdOfferView doubleOffer;          // the optional "double today's login" ad after a claim
    }
    public static DailyView Daily()
    {
        var v = new DailyView { days = DailyRewardTable.Load().days, streak = DailyRewardService.VisibleStreak() };
        v.status = DailyRewardService.Status(out v.secondsUntilReady, out v.nextDayIndex);
        v.doubleOffer = AdOfferService.View("ad_daily_double");
        return v;
    }
    public static bool ClaimDaily(out DailyReward reward) => DailyRewardService.TryClaim(out reward);

    public static string RewardText(DailyReward r)
    {
        string main = Text(r.currency, r.amount);
        return r.bonusAmount > 0 ? main + " + " + Text(r.bonusCurrency, r.bonusAmount) : main;
    }
    public static string Text(Currency c, int amount) =>
        c == Currency.Cash ? "£" + amount.ToString("N0") : amount.ToString("N0") + " " + c.ToString().ToUpperInvariant();

    // ── Rewarded ads ─────────────────────────────────────────────────────────
    public static IReadOnlyList<AdOfferView> AdOffers() => AdOfferService.Views();
    public static bool WatchAd(string offerId, Action<bool> done = null) => AdOfferService.Request(offerId, done);

    // ── Gem exchange (strategic sink, capped per rolling window) ──────────────
    public static EconomyService.GemOffer[] ExchangeOffers() => EconomyService.GemOffers;
    public static bool Exchange(EconomyService.GemOffer o) => EconomyService.Exchange(o);

    public static int ExchangesLeft()
    {
        var s = EconomyService.Shop; if (s == null) return 0;
        var bal = EconomyBalanceTable.Load();
        bool fresh = s.exchangeWindowStartUtc <= 0 || Now(s) - s.exchangeWindowStartUtc >= bal.windowSeconds;
        return Mathf.Max(0, bal.exchangesPerWindow - (fresh ? 0 : s.exchangesInWindow));
    }
    public static bool ExchangeAllowed() => EconomyService.Ready && !PoliceCityMode.Active && ExchangesLeft() > 0;
    public static void RecordExchange()
    {
        var s = EconomyService.Shop; if (s == null) return;
        var bal = EconomyBalanceTable.Load(); long now = Now(s);
        if (s.exchangeWindowStartUtc <= 0 || now - s.exchangeWindowStartUtc >= bal.windowSeconds) { s.exchangeWindowStartUtc = now; s.exchangesInWindow = 0; }
        s.exchangesInWindow++;
    }

    public static IReadOnlyList<string> OwnedCosmetics => EconomyService.Shop?.ownedCosmetics ?? new List<string>();
}
