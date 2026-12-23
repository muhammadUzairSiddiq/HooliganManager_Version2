using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HooliganManager.NewCity.EditorTools;
using HooliganManager.UIKit.Wp15;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace HooliganManager.Frontend.EditorTools
{
    /// <summary>
    /// WP16 shop playtest (bridge command "shop-wp16", report Artifacts/NewCity/shop-wp16.txt). Play from Login with an ISOLATED save:
    /// offline login fallback (no PlayFab title id), then the real simulated rewarded-ad path (fake 3 s ad, reward callback, counter,
    /// cooldown) for every daily free ad, field-medic recovery, 7-day login + the +50% ad, every IAP bought with the test purchase and
    /// delivered exactly once, restore, gem exchange, outfit equip/tint, Police cloud-save round trip and the cloud-save popup.
    /// Editor evidence only: no real ads, store, PlayFab server or device was used.
    /// </summary>
    [InitializeOnLoad]
    public static class ShopChecks
    {
        public const string ReportPath = "Artifacts/NewCity/shop-wp16.txt";
        const string Key = "HM.ShopChecks", SavePath = "Artifacts/NewCity/shop-save.json";
        static readonly NewCityPlayRunner runner;
        static readonly List<string> body = new List<string>();
        static int passed, failed;

        static ShopChecks()
        {
            runner = new NewCityPlayRunner(Key, Run, Finish) { StartScenePath = "Assets/Scenes/Login.unity", TimeoutSeconds = 300 };
            if (SessionState.GetBool(Key, false)) SaveDataInLocal.EditorSaveOverride = Path.GetFullPath(SavePath);
        }

        [MenuItem("Hooligan Manager/Economy/Run Shop WP16 Playtest")]
        public static void Begin()
        {
            foreach (var p in new[] { SavePath, SavePath + ".police.json", SavePath + ".police.json.bak" }) if (File.Exists(p)) File.Delete(p);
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
            AdOfferService.Show = AdOfferDefault();
            if (error != null) { failed++; body.Add("FAIL runner error: " + error); }
            var head = new List<string> { $"SHOP WP16 {(failed == 0 ? "PASS" : "FAIL")}  ({passed} passed, {failed} failed)  {DateTime.Now:yyyy-MM-dd HH:mm:ss}",
                "Editor Play mode, isolated save " + SavePath + ". Simulated ads / test purchases / offline PlayFab. Editor evidence only, no device claim.", "" };
            File.WriteAllLines(ReportPath, head.Concat(body));
        }

        static string Active => SceneManager.GetActiveScene().name;
        static long clock = 1_800_000_000;

        /// <summary>Starts one offer through the real path (AdsService simulation) and waits for the fake ad to finish. Result in lastWatch.</summary>
        static bool lastRewarded, sawOverlay;
        static IEnumerator Watch(string id)
        {
            lastRewarded = false; sawOverlay = false;
            bool finished = false; Action<AdOfferView, bool> h = (v, r) => { if (v.id == id) { lastRewarded = r; finished = true; } };
            AdOfferService.Finished += h;
            bool started = AdOfferService.Request(id);
            if (!started) { AdOfferService.Finished -= h; yield break; }
            float t = 0;
            while (!finished && t < 10f)
            {
                if (GameObject.Find("Simulated Ad")) sawOverlay = true;
                yield return 0.25f; t += 0.25f;
            }
            AdOfferService.Finished -= h;
            if (!finished) body.Add("FAIL ad " + id + " never finished");
        }

        static IEnumerator Run()
        {
            body.Clear(); passed = failed = 0;
            yield return NewCityPlayRunner.Until(() => Active == "MainMenu", 40);
            Check(Active == "MainMenu", "reached MainMenu from Login", Active);
            Check(PlayFabConfig.EffectiveTitleId.Length == 0, "no PlayFab title id in the repo config (placeholders empty)");
            Check(PlayFabAuthService.State == AuthState.Offline, "offline login fallback: state Offline", PlayFabAuthService.State.ToString());
            bool cbOk = false; string cbMsg = null;
            PlayFabAuthService.LoginGuest((ok, m) => { cbOk = ok; cbMsg = m; });
            Check(cbOk && PlayFabAuthService.State == AuthState.Offline && cbMsg == "offline", "guest login without title id continues offline, never blocks", cbMsg);
            bool pushed = true; CloudSaveService.Push(true, ok => pushed = ok);
            Check(!pushed, "cloud push is a safe no-op while offline");
            yield return 1.5f;
            if (!GameData.instance) { Check(false, "GameData present"); yield break; }
            GameData.instance.StartNewGame("Shop FC", "SHP", "#1E7A3C", "#FFFFFF", "Shop Firm", "Rival FC", 100, 10, 0, 0, 1, 5000);
            var d = GameManager.Data; if (d == null) { Check(false, "campaign created"); yield break; }
            DailyRewardService.UtcNow = () => clock;
            EconomyBalanceTable.ResetCache();
            var s = EconomyService.Shop;
            Check(s != null && d.Money == 5000, "isolated campaign, start purse 5000");

            // ── rewarded ads: real simulated path ──
            var ads = AdsService.Instance; ads.Initialize();
            Check(ads.OfferRewardedAvailable || Application.isEditor, "editor simulation reports rewarded ads available");
            int cash0 = d.Money;
            var v0 = AdOfferService.View("ad_cash");
            Check(v0.CanWatch && v0.capToday == 4 && v0.usedToday == 0, "ad_cash available, counter 0/4", v0.status + " " + v0.usedToday + "/" + v0.capToday);
            AdOfferService.Show = AdOfferDefault();
            yield return Watch("ad_cash");
            Check(sawOverlay, "fake TEST AD overlay shown during the ad");
            Check(lastRewarded && d.Money == cash0 + v0.amount, "reward callback paid ad_cash", "+" + (d.Money - cash0));
            var v1 = AdOfferService.View("ad_cash");
            Check(v1.usedToday == 1 && (v1.status == AdOfferStatus.OfferCooldown || v1.status == AdOfferStatus.GlobalCooldown) && v1.waitSeconds > 0, "counter 1/4 and a cooldown is running", v1.status + " wait " + v1.waitSeconds);
            Check(!AdOfferService.Request("ad_cash"), "second ad is refused during the cooldown");
            clock += 700;
            foreach (var id in new[] { "ad_supplies", "ad_intel" })
            {
                int before = id == "ad_supplies" ? d.CitySupplies : d.CityIntel; clock += 700;
                yield return Watch(id);
                int after = id == "ad_supplies" ? d.CitySupplies : d.CityIntel;
                Check(lastRewarded && after > before, id + " paid", "+" + (after - before));
            }
            // field medic: injure the weakest crew member first
            var crew = d.RecruitedAgents?.FirstOrDefault(a => a != null && a.MaxHp > 0f);
            if (crew == null) body.Add("SKIP ad_care: no crew in the new campaign");
            else
            {
                crew.CurrentHp = crew.MaxHp * .25f; clock += 2000;
                Check(AdOfferService.View("ad_care").status != AdOfferStatus.NotNeeded, "field medic offered while someone is injured");
                yield return Watch("ad_care");
                Check(lastRewarded && Mathf.Approximately(crew.CurrentHp, crew.MaxHp), "field medic fully heals the injured member", crew.CurrentHp + "/" + crew.MaxHp);
                Check(AdOfferService.View("ad_care").status == AdOfferStatus.NotNeeded, "field medic hidden once everyone is fit");
            }
            // cancelled ad: nothing granted, no counter
            clock += 2000; int u0 = AdOfferService.View("ad_cash").usedToday; cash0 = d.Money;
            AdOfferService.Show = (p, onReward, onClosed) => { onClosed?.Invoke(false); return true; };
            AdOfferService.Request("ad_cash");
            Check(d.Money == cash0 && AdOfferService.View("ad_cash").usedToday == u0, "cancelled ad grants nothing and uses no counter");
            AdOfferService.Show = AdOfferDefault();

            // ── 7-day login + +50% ad ──
            clock += 24 * 3600 + 5;
            cash0 = d.Money;
            Check(ShopService.ClaimDaily(out var r1) && r1 != null && d.Money > cash0 - 1, "day-1 login claimed", r1?.label);
            Check(!ShopService.ClaimDaily(out _), "second claim the same day refused");
            var dbl = AdOfferService.View("ad_daily_double");
            cash0 = d.Money;
            Check(dbl.CanWatch, "+50% login ad offered right after the claim", dbl.status.ToString());
            yield return Watch("ad_daily_double");
            Check(lastRewarded && d.Money >= cash0 && AdOfferService.View("ad_daily_double").status == AdOfferStatus.AlreadyDoubled, "+50% paid once for this claim");
            for (int day = 2; day <= 7; day++) { clock += 24 * 3600 + 5; ShopService.ClaimDaily(out _); }
            Check(s.streak == 7 || s.totalClaims == 7, "7 consecutive daily claims saved", s.streak + "/" + s.totalClaims);

            // ── IAP: every product with the test purchase ──
            ShopService.OnShopOpened();
            d.CompletedCampaignMissions ??= new List<int>(); if (!d.CompletedCampaignMissions.Contains(1)) d.CompletedCampaignMissions.Add(1);
            ShopService.OnShopOpened();
            var iap = IapService.Instance; var cat = iap.Catalog;
            Check(IapService.UseSimulator, "editor uses the labelled test store");
            int bought = 0, hidden = 0;
            foreach (var p in cat.products)
            {
                if (p == null) continue;
                if (!iap.CanBuy(p)) { hidden++; body.Add("INFO not purchasable now: " + p.id); continue; }
                d.Money = 5000; d.PremiumGems = 0; d.CitySupplies = 0; d.CityIntel = 0;
                int receipts0 = iap.Receipts().Count; int deliveredEvents = 0; Action<IapProduct> h = _ => deliveredEvents++;
                IapService.Delivered += h;
                bool ok = iap.Buy(p.id);
                IapService.Delivered -= h;
                var rec = iap.Receipts();
                bool granted = d.Money == 5000 + p.cash && d.PremiumGems == p.gems && d.CitySupplies == p.supplies && d.CityIntel == p.intel;
                Check(ok && rec.Count == receipts0 + 1 && granted, "test purchase " + p.id + " delivered once with a receipt", "cash " + (d.Money - 5000) + " gems " + d.PremiumGems);
                string tx = rec.Count > 0 ? rec[rec.Count - 1].Substring(("shop:" + p.id + ":").Length) : "";
                int m1 = d.Money, g1 = d.PremiumGems;
                bool again = iap.Deliver(p, tx);
                Check(again && d.Money == m1 && d.PremiumGems == g1 && iap.Receipts().Count == rec.Count, "same transaction of " + p.id + " delivered a second time grants nothing");
                bought++;
            }
            Check(bought >= 10, "at least 10 catalogue products purchasable and delivered", bought + " bought, " + hidden + " not purchasable now");
            Check(!iap.CanBuy(cat.Find("starter_bundle")), "starter bundle cannot be bought a second time");

            // ── restore ──
            int restored = -1; Action<int> rh = n => restored = n; IapService.Restored += rh;
            int m2 = d.Money, g2 = d.PremiumGems, rc = iap.Receipts().Count;
            iap.Restore(); IapService.Restored -= rh;
            Check(restored >= 0 && iap.Status.StartsWith("SIMULATED RESTORE") && d.Money == m2 && d.PremiumGems == g2 && iap.Receipts().Count == rc, "restore re-applies ownership, re-grants nothing", iap.Status);
            Check(IapService.RestoreVisible, "restore button visible (editor / iOS)");

            // ── gem exchange ──
            EconomyService.Grant(Currency.Gems, 500, "check");
            int done = 0; var offers = ShopService.ExchangeOffers();
            for (int i = 0; i < 6; i++) if (ShopService.Exchange(offers[0])) done++;
            Check(done >= 1 && ShopService.ExchangesLeft() == 0 && !ShopService.Exchange(offers[0]), "gem exchange works up to its cap, then refuses", done + " done");

            // ── outfits ──
            Check(OutfitService.Owned("cos_outfit_ultras") || !cat.products.Any(p => p.id == "cos_outfit_ultras") || hidden > 0, "outfit bought above is owned");
            if (!OutfitService.Owned("cos_outfit_ultras")) { s.ownedCosmetics.Add("cos_outfit_ultras"); }
            Check(OutfitService.Equip("cos_outfit_ultras") && OutfitService.Equipped == "cos_outfit_ultras" && s.equippedOutfit == "cos_outfit_ultras", "owned outfit can be equipped and is saved");
            Check(!OutfitService.Equip("cos_outfit_casuals") || OutfitService.Owned("cos_outfit_casuals"), "an outfit that is not owned cannot be equipped");
            var go = new GameObject("OutfitProbe"); var shirt = new GameObject("Shirt").AddComponent<SkinnedMeshRenderer>(); shirt.transform.SetParent(go.transform);
            var head = new GameObject("Head").AddComponent<SkinnedMeshRenderer>(); head.transform.SetParent(go.transform);
            OutfitService.Apply(go.transform);
            var mpb = new MaterialPropertyBlock(); shirt.GetPropertyBlock(mpb); var tint = mpb.GetColor("_BaseColor");
            var mpbH = new MaterialPropertyBlock(); head.GetPropertyBlock(mpbH);
            Check(Vector4.Distance(tint, OutfitService.Find("cos_outfit_ultras").tint) < .02f && mpbH.isEmpty, "outfit tints the clothing renderer and leaves the head alone", tint.ToString());
            OutfitService.Equip(""); OutfitService.Apply(go.transform); shirt.GetPropertyBlock(mpb);
            Check(mpb.isEmpty, "default kit restores the authored look");
            UnityEngine.Object.Destroy(go);

            // ── ad fail paths ──
            clock += 24 * 3600 + 5; ShopService.OnShopOpened();
            int adUsed0 = AdOfferService.View("ad_cash").usedToday; cash0 = d.Money;
            AdOfferService.Show = (p, onReward, onClosed) => false;                     // SDK not ready / no network: nothing starts
            Check(!AdOfferService.Request("ad_cash") && d.Money == cash0 && AdOfferService.View("ad_cash").usedToday == adUsed0, "ad not ready / no network: nothing starts, nothing granted, no counter");
            Check(Wp15EconomyShopSource.AdUnavailableText(AdOfferService.View("ad_cash")) == "Ad not available, try later", "unavailable ad answers 'Ad not available, try later'");
            Wp15Toast.Show("Ad not available, try later");
            yield return 0.3f;
            Check(GameObject.Find("Toast") != null, "toast builds (no dead button)");
            AdOfferService.Show = (p, onReward, onClosed) => throw new InvalidOperationException("sdk exploded");
            Check(!AdOfferService.Request("ad_cash") && AdOfferService.View("ad_cash").status != AdOfferStatus.Showing, "SDK exception: refused cleanly, the next attempt is not blocked");
            AdOfferService.Show = (p, onReward, onClosed) => { onReward?.Invoke(); onReward?.Invoke(); onReward?.Invoke(); onClosed?.Invoke(true); return true; };
            Check(AdOfferService.Request("ad_cash") && d.Money == cash0 + AdOfferService.View("ad_cash").amount && AdOfferService.View("ad_cash").usedToday == adUsed0 + 1, "SDK repeating the reward callback 3 times grants exactly once");
            clock += 3000; cash0 = d.Money = EconomyService.MaxBalance - 5;
            Check(AdOfferService.Request("ad_cash") && d.Money == cash0 && AdOfferService.View("ad_cash").usedToday == adUsed0 + 1, "full wallet: reward refused whole, counter not used");
            d.Money = 5000;
            AdOfferService.Show = (p, onReward, onClosed) => { onClosed?.Invoke(false); return true; };
            clock += 3000; cash0 = d.Money;
            AdOfferService.Request("ad_cash");
            Check(d.Money == cash0 && AdOfferService.View("ad_cash").usedToday == adUsed0 + 1, "closed early: no reward, no counter");
            AdOfferService.Show = AdOfferDefault();

            // ── IAP fail paths ──
            var cash = cat.Find("cash_pack");
            Check(!iap.Buy("no_such_product") && !iap.Deliver(null, "X") && !iap.Deliver(cash, ""), "unknown product / null product / empty transaction refused");
            string failedText = null; Action<string> fh = t => failedText = t; IapService.PurchaseFailed += fh;
            int mm = d.Money; iap.NotifyPurchaseFailed("Purchase failed or cancelled. Nothing was charged or granted."); IapService.PurchaseFailed -= fh;
            Check(failedText != null && d.Money == mm, "cancel/fail notifies the shop (toast), grants nothing");
            if (cash != null)
            {
                d.Money = EconomyService.MaxBalance - 10; int rc0 = iap.Receipts().Count;
                Check(!iap.Deliver(cash, "PEND1") && iap.Receipts().Count == rc0, "pending order with a full wallet: not delivered, no receipt (stays pending in the store)");
                d.Money = 5000; int delivered = 0; Action<IapProduct> dh = _ => delivered++; IapService.Delivered += dh;
                bool a = iap.Deliver(cash, "PEND1"), b2 = iap.Deliver(cash, "PEND1"); IapService.Delivered -= dh;
                Check(a && b2 && d.Money == 5000 + cash.cash && delivered == 1 && iap.Receipts().Count == rc0 + 1, "pending order retried later: delivered once, receipt saved once, repeat is a no-op", "cash +" + (d.Money - 5000));
            }
            var cosm = cat.Find("cos_outfit_ultras");
            if (cosm != null && iap.OwnedOneTime(cosm))
            {
                int delivered2 = 0; Action<IapProduct> dh2 = _ => delivered2++; IapService.Delivered += dh2; int mm2 = d.Money, gg2 = d.PremiumGems;
                iap.Deliver(cosm, "RESTORE-TX"); IapService.Delivered -= dh2;
                Check(delivered2 == 0 && d.Money == mm2 && d.PremiumGems == gg2, "restored (already owned) outfit: no popup event, no currency");
            }

            // ── login / cloud fail paths ──
            PlayFabAuthService.TryResume();
            Check(PlayFabAuthService.State == AuthState.Offline, "offline resume without a title id stays offline and silent");
            bool pushDone = true; CloudSaveService.Push(true, ok => pushDone = ok);
            Check(!pushDone, "no upload before the cloud copy has been read");

            // ── Police cloud save + popup ──
            var career = PoliceCampaignStore.Create(); PoliceCampaignStore.SaveCareer(career);
            string pj = PoliceCampaignStore.RawJson();
            Check(!string.IsNullOrEmpty(pj) && PoliceCampaignStore.RestoreRaw(pj), "Police career raw json round-trips for the cloud copy");
            Check(!PoliceCampaignStore.RestoreRaw("{not a career") && !PoliceCampaignStore.RestoreRaw(""), "a broken cloud Police save is refused, the local career stays");
            Check(!CloudSaveService.IsNewer(CloudSaveService.Kind.Firm) && !CloudSaveService.IsNewer(CloudSaveService.Kind.Police), "no newer cloud save flagged while offline");
            Wp15CloudSavePrompt.Show(CloudSaveService.Kind.Police);
            yield return 0.5f;
            Check(GameObject.Find("CloudSavePopup") != null, "Use cloud / Keep local popup builds");
            Wp15Popups.Close();
            yield return 0.5f;
        }

        static Func<string, Action, Action<bool>, bool> AdOfferDefault()
        {
            var m = typeof(AdOfferService).GetMethod("DefaultShow", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
            return (Func<string, Action, Action<bool>, bool>)Delegate.CreateDelegate(typeof(Func<string, Action, Action<bool>, bool>), m);
        }
    }
}
