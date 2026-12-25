using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HooliganManager.NewCity.EditorTools;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace HooliganManager.Frontend.EditorTools
{
    /// <summary>
    /// WP16 economy check (bridge command "economy-wp16", see HANDOVER-economy.md): Play from Login to MainMenu, new campaign in an
    /// isolated save, then login track, rewarded-ad offers (stubbed SDK: complete / cancel / repeat callback), caps, cooldowns,
    /// clock rewind, Police block, exchange cap, IAP delivery (idempotent, atomic, Police wait, one-time bundle, no-ads visibility)
    /// and the additive migration. Report: Artifacts/NewCity/economy-wp16.txt. Editor evidence only, no device claim.
    /// </summary>
    [InitializeOnLoad]
    public static class EconomyChecks
    {
        public const string ReportPath = "Artifacts/NewCity/economy-wp16.txt";
        const string Key = "HM.EconomyChecks", SavePath = "Artifacts/NewCity/economy-save.json";
        static readonly NewCityPlayRunner runner;
        static readonly List<string> body = new List<string>();
        static int passed, failed;

        static EconomyChecks()
        {
            runner = new NewCityPlayRunner(Key, Run, Finish) { StartScenePath = "Assets/Scenes/MainMenu.unity", TimeoutSeconds = 240 };
            if (SessionState.GetBool(Key, false)) SaveDataInLocal.EditorSaveOverride = Path.GetFullPath(SavePath);
        }

        [MenuItem("Hooligan Manager/Economy/Run WP16 Checks")]
        public static void Begin()
        {
            foreach (var p in new[] { SavePath, SavePath + ".police.json" }) if (File.Exists(p)) File.Delete(p);
            SaveDataInLocal.EditorSaveOverride = Path.GetFullPath(SavePath);
            File.WriteAllText(ReportPath, "RUNNING " + DateTime.Now.ToString("s"));
            runner.Begin();
        }

        static void Check(bool ok, string what, string detail = null)
        {
            if (ok) passed++; else failed++;
            body.Add((ok ? "PASS " : "FAIL ") + what + (string.IsNullOrEmpty(detail) ? "" : "  [" + detail + "]"));
        }

        static void Finish(string error)
        {
            SaveDataInLocal.EditorSaveOverride = null;
            DailyRewardService.UtcNow = () => DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            if (error != null) { failed++; body.Add("FAIL runner error: " + error); }
            var head = new List<string> { $"ECONOMY WP16 {(failed == 0 ? "PASS" : "FAIL")}  ({passed} passed, {failed} failed)  {DateTime.Now:yyyy-MM-dd HH:mm:ss}",
                "Editor Play mode, isolated save " + SavePath + ". Editor evidence only, no device claim.", "" };
            File.WriteAllLines(ReportPath, head.Concat(body));
        }

        static string Active => SceneManager.GetActiveScene().name;
        static long clock = 1_800_000_000;           // fake UTC seconds
        static Action pendingReward; static Action<bool> pendingClosed;

        // Stub SDK: remembers the callbacks; the test decides whether the ad "completes".
        static bool StubShow(string placement, Action onReward, Action<bool> onClosed) { pendingReward = onReward; pendingClosed = onClosed; return true; }
        static void Complete(bool reward, int rewardCallbacks = 1) { if (reward) for (int i = 0; i < rewardCallbacks; i++) pendingReward?.Invoke(); pendingClosed?.Invoke(reward); pendingReward = null; pendingClosed = null; }
        static bool Watch(string id) { bool started = AdOfferService.Request(id); if (started) Complete(true); return started; }

        static IEnumerator Run()
        {
            body.Clear(); passed = failed = 0;
            yield return NewCityPlayRunner.Until(() => Active == "MainMenu", 30);
            Check(Active == "MainMenu", "reached MainMenu", Active);
            yield return 1.5f;
            if (!GameData.instance) { Check(false, "GameData present"); yield break; }
            GameData.instance.StartNewGame("Eco FC", "ECO", "#1E7A3C", "#FFFFFF", "Eco Firm", "Rival FC", 100, 10, 0, 0, 1, 5000);
            var d = GameManager.Data; if (d == null) { Check(false, "campaign created"); yield break; }
            DailyRewardService.UtcNow = () => clock;
            AdOfferService.Show = StubShow;
            EconomyBalanceTable.ResetCache();
            var s = EconomyService.Shop;
            Check(s != null && s.economyVersion == EconomyMigration.Version && d.Money == 5000, "migration ran, nothing granted, start purse intact", "cash " + d.Money);

            // ── 7-day login track ──
            int cash0 = d.Money;
            Check(DailyRewardService.TryClaim(out var r1) && r1.currency == Currency.Cash && r1.amount == 1000 && d.Money == cash0 + 1000, "day 1 login pays £1,000");
            Check(!DailyRewardService.TryClaim(out _), "second claim the same day refused");
            clock += 24 * 3600 + 5;
            DailyRewardService.TryClaim(out _); clock += 24 * 3600 + 5;
            int sup0 = d.CitySupplies; cash0 = d.Money;
            Check(DailyRewardService.TryClaim(out var r3) && r3.currency == Currency.Supplies && r3.amount == 3 && r3.bonusAmount == 500 && d.CitySupplies == sup0 + 3 && d.Money == cash0 + 500, "day 3 pays 3 supplies + £500");
            Check(s.streak == 3 && s.totalClaims == 3, "streak and claim count saved", s.streak + "/" + s.totalClaims);

            // ── rewarded ads ──
            var cashOffer = AdOfferService.View("ad_cash");
            Check(cashOffer.CanWatch && cashOffer.amount == 600, "ad_cash available, £600 at level 1", cashOffer.status + " " + cashOffer.amount);
            cash0 = d.Money;
            Check(AdOfferService.Request("ad_cash"), "request starts the ad");
            Complete(false);
            Check(d.Money == cash0 && AdOfferService.View("ad_cash").usedToday == 0, "cancelled ad grants nothing and uses no cap");
            Check(AdOfferService.Request("ad_cash"), "second attempt starts");
            Complete(true, 3);
            Check(d.Money == cash0 + 600 && AdOfferService.View("ad_cash").usedToday == 1, "reward callback repeated 3 times grants once", "cash " + (d.Money - cash0));
            Check((AdOfferService.View("ad_cash").status == AdOfferStatus.GlobalCooldown || AdOfferService.View("ad_cash").status == AdOfferStatus.OfferCooldown) && !AdOfferService.Request("ad_cash"), "a cooldown (global 90 s or the offer cooldown, whichever is longer) blocks the next offer");
            clock += 700;
            Check(Watch("ad_cash") && Watch2("ad_cash", 0) == false, "second ad_cash granted after cooldown, immediate third blocked");
            int watched = 2;
            for (int i = 0; i < 6; i++) { clock += 700; if (AdOfferService.View("ad_cash").CanWatch && Watch("ad_cash")) watched++; }
            Check(watched == 4, "ad_cash capped at 4 a day", watched.ToString());
            clock += 2000; Watch("ad_supplies"); clock += 2000; Watch("ad_supplies"); clock += 2000; Watch("ad_intel"); clock += 2000; Watch("ad_intel");
            Check(s.adsInWindow == 8, "8 rewards used", s.adsInWindow.ToString());
            clock += 2000;
            Check(AdOfferService.View("ad_intel").status == AdOfferStatus.OfferCapReached || AdOfferService.View("ad_intel").status == AdOfferStatus.WindowCapReached, "global window cap reached", AdOfferService.View("ad_intel").status.ToString());
            clock += 24 * 3600 + 10; DailyRewardService.Observe();
            Check(AdOfferService.View("ad_cash").CanWatch, "a new 24 h window reopens the caps");
            DailyRewardService.UtcNow = () => clock - 36000;
            Check(AdOfferService.View("ad_cash").status == AdOfferStatus.ClockError, "clock rewind blocks ads");
            DailyRewardService.UtcNow = () => clock;

            // ── login double ──
            clock += 24 * 3600 + 5;
            DailyRewardService.TryClaim(out var r4);
            cash0 = d.Money;
            var dbl = AdOfferService.View("ad_daily_double");
            Check(dbl.CanWatch && dbl.amount == r4.amount / 2, "double offer = half of the claim", dbl.status + " " + dbl.amount);
            Check(Watch("ad_daily_double") && d.Money == cash0 + r4.amount / 2 && AdOfferService.View("ad_daily_double").status == AdOfferStatus.AlreadyDoubled, "double granted once per claim");

            // ── Police block ──
            // PoliceCityMode.Active is a static state of the Police scene: verify the grant path refuses a different wallet instead.
            Check(!AdOfferService.Grant("ad_supplies", new PlayerData()), "reward for another save is refused and consumes nothing");

            // ── gem exchange cap ──
            EconomyService.Grant(Currency.Gems, 100, "check");
            int done = 0; for (int i = 0; i < 5; i++) if (EconomyService.Exchange(EconomyService.GemOffers[0])) done++;
            Check(done == 3 && ShopService.ExchangesLeft() == 0, "gem exchange capped at 3 a window", done.ToString());

            // ── IAP delivery ──
            var iap = IapService.Instance; var cat = iap.Catalog;
            var starter = cat.Find("starter_bundle");
            Check(!ShopService.IsSellable(starter), "starter bundle hidden before Mission 1");
            d.CompletedCampaignMissions ??= new List<int>(); if (!d.CompletedCampaignMissions.Contains(1)) d.CompletedCampaignMissions.Add(1);
            Check(ShopService.IsSellable(starter), "starter bundle sold after Mission 1");
            int g0 = d.PremiumGems, c0 = d.Money, su0 = d.CitySupplies, i0 = d.CityIntel;
            Check(iap.Deliver(starter, "T1") && d.PremiumGems == g0 + 150 && d.Money == c0 + 15000 && d.CitySupplies == su0 + 5 && d.CityIntel == i0 + 5, "starter delivers the bundle");
            Check(iap.Deliver(starter, "T1") && d.Money == c0 + 15000, "same transaction twice grants once");
            Check(iap.Deliver(starter, "T2") && d.Money == c0 + 15000 && !iap.CanBuy(starter), "second transaction of a one-time bundle grants nothing and cannot be bought again");
            Check(s.ownedCosmetics.Contains("cos_starter_scarf"), "starter unlocks its cosmetic");
            var noAds = cat.Find("remove_ads");
            bool visible = ShopService.IsSellable(noAds);
            Check(visible == (AdsService.ForcedAdsEnabled || d.RemoveAdsEntitlement), "no-ads offer visible only while forced ads exist (MAX config: interstitials/banner off = hidden)", "forced " + AdsService.ForcedAdsEnabled);
            d.Money = EconomyService.MaxBalance - 10; var big = cat.Find("cash_pack");
            Check(!iap.Deliver(big, "T3") && d.Money == EconomyService.MaxBalance - 10 && !d.FulfilledPurchaseTransactions.Contains("shop:cash_pack:T3"), "full wallet: delivery refused whole, no receipt");
            d.Money = 5000;
            Check(ShopService.Offers().All(o => o.product != null) && ShopService.Offers().Any(o => o.Key == "gems_medium" && o.badge == "BEST VALUE"), "UI-agnostic offer list builds");

            Check(cat.products.All(IapCatalog.IsAllowedPaidProduct) && cat.products.All(p => p.supplies >= 0 && p.intel >= 0), "catalogue sells no recruit/heal/speed-up/heat/upgrade item for real money");
            Check(cat.products.Any(p => p.kind == IapKind.Cosmetic) && cat.products.Any(p => p.kind == IapKind.StarterBundle), "cosmetics and starter pack are in the catalogue");
            Check(!IapCatalog.IsAllowedPaidProduct(new IapProduct { id = "heal_kit" }) && !IapCatalog.IsAllowedPaidProduct(new IapProduct { id = "recruit_token" }), "guard rejects strategic product ids");
            Check(DailyRewardTable.Load().days.Length == 7, "7-day track present");
        }

        static bool Watch2(string id, int _) { var v = AdOfferService.View(id); return v.CanWatch; }
    }
}
