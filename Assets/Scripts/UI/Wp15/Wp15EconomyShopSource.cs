using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace HooliganManager.UIKit.Wp15
{
    /// <summary>
    /// WP16 binding of the WP15 shop to the economy: ShopService (catalogue, login track, exchange), AdOfferService (rewarded offers with
    /// caps/cooldowns), IapService (purchases, receipts, restore). This class only maps data to cards and shows result popups;
    /// every rule (caps, grants, one-time, Police block, idempotency) lives in the services.
    /// In the editor with empty IDs, ads and purchases are the labelled simulations (AdsService / IapService), so the shop is fully playable.
    /// </summary>
    public sealed class Wp15EconomyShopSource : IWp15ShopSource
    {
        public event Action Changed;
        readonly List<Wp15ShopCard> adCards = new List<Wp15ShopCard>(), loginCards = new List<Wp15ShopCard>(), scratch = new List<Wp15ShopCard>();

        public Wp15EconomyShopSource()
        {
            EconomyService.Changed += (c, d, b, r) => Changed?.Invoke();
            IapService.Delivered += OnDelivered;
            IapService.Restored += OnRestored;
            AdOfferService.Finished += OnAdFinished;
            IapService.PurchaseFailed += t => Wp15Toast.Show(t);
        }

        // ── Daily: rewarded ads ─────────────────────────────────────────
        static bool IsMedic(string id) => EconomyBalanceTable.Load().Offer(id)?.healsOne ?? false;
        static AdOfferView Any() => AdOfferService.Views().FirstOrDefault();
        public int AdsPerDay => Any()?.windowCap ?? EconomyBalanceTable.Load().adsPerWindow;
        public int AdsLeftToday { get { var v = Any(); return v == null ? 0 : Mathf.Max(0, v.windowCap - v.windowUsed); } }

        public long AdCooldownSeconds
        {
            get
            {
                long best = -1;
                foreach (var v in AdOfferService.Views())
                {
                    if (v.forCrew) continue;
                    if (v.CanWatch) return 0;
                    if ((v.status == AdOfferStatus.GlobalCooldown || v.status == AdOfferStatus.OfferCooldown) && (best < 0 || v.waitSeconds < best)) best = v.waitSeconds;
                }
                return Math.Max(0, best);
            }
        }

        public string AdResetText
        {
            get
            {
                var s = EconomyService.Shop; if (s == null || s.adWindowStartUtc <= 0) return "24:00:00";
                long left = s.adWindowStartUtc + EconomyBalanceTable.Load().windowSeconds - Math.Max(DailyRewardService.UtcNow(), s.highestSeenUtc);
                return DailyRewardService.Format(Math.Max(0, left));
            }
        }

        /// <summary>Display amount before a career exists: the table amount at level 1 (claiming still uses AdOfferService).</summary>
        static int BaseAmount(string id) { var bal = EconomyBalanceTable.Load(); var def = bal.Offer(id); return def == null || def.doublesDailyLogin || def.healsOne ? 0 : bal.AmountFor(def, 1); }

        public IReadOnlyList<Wp15ShopCard> AdRewards
        {
            get
            {
                adCards.Clear();
                foreach (var v in AdOfferService.Views())
                {
                    if (v.forCrew || v.status == AdOfferStatus.NotNeeded) continue;                                   // care offer only when someone is injured
                    if (v.id == "ad_daily_double" && v.status != AdOfferStatus.Available) continue;      // shown only right after a login claim
                    adCards.Add(new Wp15ShopCard
                    {
                        id = v.id, adButton = true, price = "Watch", locked = !v.CanWatch, sprite = Wp15RewardItem.Of(v.currency, 0).sprite,
                        title = v.id == "ad_daily_double" ? "Double login" : IsMedic(v.id) ? "Field medic" : "+" + ShopService.Text(v.currency, v.amount > 0 ? v.amount : BaseAmount(v.id)),   // 23 Dec: no save yet = the level-1 amount from the economy table, not 0
                        subtitle = v.CanWatch ? Math.Max(0, v.capToday - v.usedToday) + " / " + v.capToday + " left" : v.Reason,
                    });
                }
                return adCards;
            }
        }

        // ── Daily: 7-day login ──────────────────────────────────────────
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
                {
                    var d = days[i];
                    loginCards.Add(new Wp15ShopCard { id = "day" + i, sprite = Wp15RewardItem.Of(d.currency, 0).sprite, owned = i < next,
                        subtitle = d.currency == Currency.Cash ? d.amount.ToString("N0") : "+" + d.amount + (d.bonusAmount > 0 ? " +£" + d.bonusAmount.ToString("N0") : "") });   // 23 Dec: the bonus amount was missing ("+3 +£")
                }
                return loginCards;
            }
        }

        // ── Tabs ────────────────────────────────────────────────────────
        public IReadOnlyList<Wp15ShopCard> Cards(Wp15ShopTab tab)
        {
            scratch.Clear();
            ShopService.OnShopOpened();                                  // opens the limited window when due (player-initiated moment)
            var offers = ShopService.Offers(); var iap = IapService.Instance;
            foreach (var o in offers)
            {
                bool offerTab = o.Kind == IapKind.StarterBundle || o.Kind == IapKind.LimitedOffer || o.Kind == IapKind.NoAds;
                bool itemTab = o.Kind == IapKind.Cosmetic;
                if (tab == Wp15ShopTab.Offers && !offerTab) continue;
                if (tab == Wp15ShopTab.Items && !itemTab) continue;
                if (tab == Wp15ShopTab.Currency && (offerTab || itemTab)) continue;
                var c = new Wp15ShopCard
                {
                    id = o.Key, title = o.title, subtitle = GrantText(o), price = o.price, tag = o.badge, owned = o.availability == OfferAvailability.Owned,
                    locked = o.availability == OfferAvailability.Unavailable, highlight = o.badge == "BEST VALUE" || o.Kind == IapKind.StarterBundle,
                    sprite = Sprite(o),
                };
                if (itemTab && OutfitService.IsOutfit(o.Key) && OutfitService.Owned(o.Key))
                {   // owned outfit: tap to equip / unequip (visual tint on the crew, no stat effect)
                    bool on = OutfitService.Equipped == o.Key;
                    c.owned = false; c.locked = false; c.price = on ? "Equipped" : "Equip"; c.tag = on ? "ON CREW" : null; c.subtitle = "Tap to " + (on ? "take off" : "wear");
                }
                if (o.Kind == IapKind.LimitedOffer && o.secondsLeft > 0) c.subtitle = "Ends in " + DailyRewardService.Format(o.secondsLeft);
                scratch.Add(c);
            }
            if (tab == Wp15ShopTab.Currency)
            {
                var ex = ShopService.ExchangeOffers();
                for (int i = 0; i < ex.Length; i++)
                {
                    var o = ex[i];
                    scratch.Add(new Wp15ShopCard { id = "x" + i, title = o.label, subtitle = "+" + o.amount.ToString("N0") + " " + o.to + " · " + ShopService.ExchangesLeft() + " left", sprite = Wp15RewardItem.Of(o.to, 0).sprite,
                        price = o.gems.ToString("N0"), priceCurrency = Currency.Gems, locked = ShopService.ExchangesLeft() <= 0 });
                }
            }
            return scratch;
        }

        static string GrantText(ShopOffer o)
        {
            if (o.Kind == IapKind.Cosmetic || o.Kind == IapKind.NoAds) return o.description;
            if (o.grants.Count == 1) return "+" + ShopService.Text(o.grants[0].Key, o.grants[0].Value);
            return string.Join(" · ", o.grants.Select(g => g.Key == Currency.Cash ? "£" + (g.Value >= 1000 ? g.Value / 1000 + "k" : g.Value.ToString()) : g.Value + " " + g.Key.ToString().Substring(0, 3)));
        }

        static string Sprite(ShopOffer o)
        {
            switch (o.Kind)
            {
                case IapKind.StarterBundle: return "icon_trophy";
                case IapKind.LimitedOffer: return "icon_clock";
                case IapKind.NoAds: return "icon_ad";
                case IapKind.Cosmetic: return "icon_crew";
            }
            var p = o.product;
            return Wp15RewardItem.Of(p.gems > 0 ? Currency.Gems : p.cash > 0 ? Currency.Cash : p.supplies > 0 ? Currency.Supplies : Currency.Intel, 0).sprite;
        }

        // ── Actions ─────────────────────────────────────────────────────
        /// <summary>Toast text for a refused WATCH tap: store/SDK problems read "Ad not available, try later"; cooldowns and caps say when.</summary>
        public static string AdUnavailableText(AdOfferView v)
        {
            switch (v.status)
            {
                case AdOfferStatus.OfferCooldown: case AdOfferStatus.GlobalCooldown: return "Next ad in " + DailyRewardService.Format(v.waitSeconds);
                case AdOfferStatus.OfferCapReached: case AdOfferStatus.WindowCapReached: return "No more ads today. Come back tomorrow.";
                case AdOfferStatus.NotNeeded: return "Not needed right now.";
                case AdOfferStatus.NoSave: return "Start your firm first.";
                case AdOfferStatus.PoliceActive: return "Firm offers are not available in Police mode.";
                case AdOfferStatus.ClockError: return "Check your device clock.";
                default: return "Ad not available, try later";
            }
        }

        public void WatchAd(string cardId)
        {
            var v = AdOfferService.View(cardId);
            if (!AdOfferService.Request(cardId))
                Wp15Toast.Show(AdUnavailableText(v));
            // the reward popup is shown from OnAdFinished, only when the SDK (or the labelled simulation) completed the ad
        }

        void OnAdFinished(AdOfferView v, bool rewarded)
        {
            if (v.forCrew || Wp15CrewScreen.IsUp) { Changed?.Invoke(); return; }   // the Crew page answers for its own ads
            if (!rewarded) { Wp15Toast.Show("Ad not completed. No reward given."); Changed?.Invoke(); return; }   // cancelled / failed / refused grant: nothing was granted, no cap used
            var after = AdOfferService.View(v.id);
            if (IsMedic(v.id))
            {
                Wp15Popups.Reward(new Wp15RewardSpec { ribbon = "Field medic", headline = "Crew member recovered", subline = "Fully healed and back on their feet", primary = "OK",
                    counterTag = Math.Max(0, after.windowCap - after.windowUsed) + " / " + after.windowCap + " left today", counterNote = AdResetText });
                Changed?.Invoke(); return;
            }
            Wp15Popups.AdReward(v.currency, v.amount, Math.Max(0, after.windowCap - after.windowUsed), after.windowCap, AdResetText,
                after.CanWatch ? (Action)(() => WatchAd(v.id)) : null, null);
            Changed?.Invoke();
        }

        public void ClaimLogin()
        {
            if (!ShopService.ClaimDaily(out var reward) || reward == null) return;
            var items = new List<Wp15RewardItem> { Wp15RewardItem.Of(reward.currency, reward.amount) };
            if (reward.bonusAmount > 0) items.Add(Wp15RewardItem.Of(reward.bonusCurrency, reward.bonusAmount));
            var dbl = AdOfferService.View("ad_daily_double");
            Wp15Popups.Reward(new Wp15RewardSpec
            {
                ribbon = "Daily reward", headline = reward.label, items = items.ToArray(), primary = "Collect",
                secondary = dbl.CanWatch ? "Watch ad: +50%" : null, onSecondary = dbl.CanWatch ? (Action)(() => WatchAd("ad_daily_double")) : null,
            });
            Changed?.Invoke();
        }

        public void Buy(string cardId)
        {
            if (cardId != null && cardId.Length > 1 && cardId[0] == 'x' && int.TryParse(cardId.Substring(1), out var i) && i < ShopService.ExchangeOffers().Length)
            {
                var o = ShopService.ExchangeOffers()[i];
                Wp15Popups.Confirm("Exchange?", o.label, "+" + o.amount.ToString("N0") + " " + o.to, "cart", Currency.Gems, o.gems, "Exchange", () =>
                {
                    if (ShopService.Exchange(o)) Wp15Popups.Reward(new Wp15RewardSpec { ribbon = "Exchanged", headline = o.label, items = new[] { Wp15RewardItem.Of(o.to, o.amount) } });
                    Changed?.Invoke();
                });
                return;
            }
            if (OutfitService.IsOutfit(cardId) && OutfitService.Owned(cardId))
            {
                OutfitService.Equip(OutfitService.Equipped == cardId ? "" : cardId);
                Changed?.Invoke();
                return;
            }
            var p = IapService.Instance.Catalog.Find(cardId);
            if (p == null) return;
            if (!IapService.Instance.CanBuy(p)) { Wp15Popups.Confirm("Not available", p.title, IapService.Instance.Status, "cart", Currency.Cash, 0, "OK", null); return; }
            if (IapService.UseSimulator)
                Wp15Popups.Confirm("TEST PURCHASE", p.title, "Simulated store: no money is taken. Price " + IapService.Instance.PriceOf(p), "cart", Currency.Cash, 0, "Buy (test)", () => IapService.Instance.Buy(cardId));
            else IapService.Instance.Buy(cardId);                        // the real store shows its own sheet; delivery arrives through IapService.Delivered
        }

        void OnDelivered(IapProduct p)
        {
            var items = new List<Wp15RewardItem>();
            if (p.cash > 0) items.Add(Wp15RewardItem.Of(Currency.Cash, p.cash));
            if (p.gems > 0) items.Add(Wp15RewardItem.Of(Currency.Gems, p.gems));
            if (p.supplies > 0) items.Add(Wp15RewardItem.Of(Currency.Supplies, p.supplies));
            if (p.intel > 0) items.Add(Wp15RewardItem.Of(Currency.Intel, p.intel));
            var receipts = IapService.Instance.Receipts();
            Wp15Popups.Reward(new Wp15RewardSpec
            {
                ribbon = "Purchase complete", headline = p.title, items = items.Count > 0 ? items.ToArray() : null,
                subline = receipts.Count > 0 ? "Receipt saved · " + receipts[receipts.Count - 1].Split(':').Last().Substring(0, Math.Min(10, receipts[receipts.Count - 1].Split(':').Last().Length)) : null,
                primary = "Nice",
            });
            Changed?.Invoke();
        }

        void OnRestored(int count)
        {
            Wp15Popups.Reward(new Wp15RewardSpec { ribbon = "Restore purchases", headline = count > 0 ? "Restored" : "Nothing to restore", subline = IapService.Instance.Status, primary = "OK" });
            Changed?.Invoke();
        }

        public bool RestoreVisible => IapService.RestoreVisible;
        public void Restore() => IapService.Instance.Restore();
    }
}
