using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public enum AdOfferStatus
{
    Available, NoSave, PoliceActive, AdsDisabled, AdNotReady, Showing, UnknownOffer, NotNeeded,
    OfferCapReached, WindowCapReached, OfferCooldown, GlobalCooldown, ClockError, NeedsLoginClaim, AlreadyDoubled
}

/// <summary>What a UI needs to draw one rewarded-ad offer (no UI code here).</summary>
public sealed class AdOfferView
{
    public string id, label;
    public Currency currency;
    public int amount;              // reward for the player right now
    public int bonusAmount; public Currency bonusCurrency;   // second part of a login double
    public AdOfferStatus status;
    public long waitSeconds;        // for the cooldown statuses
    public int usedToday, capToday, windowUsed, windowCap;
    public bool forCrew;            // power-up or free upgrade: drawn on the Crew page only
    public bool CanWatch => status == AdOfferStatus.Available;
    public string Reason => AdOfferService.Describe(this);
}

/// <summary>
/// WP16 rewarded-ad offers: per-offer daily caps, a global cap and cooldown, saved in ShopState (rolling window).
/// Rules (guardrails + client message 9 Dec): the player starts every offer; the reward is granted ONLY inside the SDK
/// reward callback, once per attempt, to the save that started it; nothing runs in Police mode; a cancelled, failed or
/// unready ad grants nothing and uses no cap; recovery, commands and save/retry are never gated by an offer.
/// The ad itself is shown by AdsService (AppLovin MAX, developer decision 22 Dec): consent is applied before init, the reward comes only from MAX (or the labelled editor simulation), and a build without the SDK or real keys shows the offers as unavailable.
/// </summary>
public static class AdOfferService
{
    const long ClockToleranceSeconds = 300;
    /// <summary>Tests replace the SDK: (placement, onReward, onClosed) -> started. Default = AdsService (MAX).</summary>
    public static Func<string, Action, Action<bool>, bool> Show = DefaultShow;
    public static event Action<AdOfferView, bool> Finished;   // view at request time, rewarded

    static bool attemptOpen;      // one fullscreen attempt at a time

    /// <summary>MAX path (AdsService). The reward callback fires only when MAX reports the reward earned (or in the labelled editor simulation).</summary>
    static bool DefaultShow(string placement, Action onReward, Action<bool> onClosed)
    {
        var ads = AdsService.Instance; ads.Initialize();
        if (!ads.OfferRewardedAvailable) return false;
        ads.ShowRewarded(placement, earned => { if (earned) onReward?.Invoke(); onClosed?.Invoke(earned); });
        return true;
    }

    static long Now(ShopState s) => Math.Max(DailyRewardService.UtcNow(), s.highestSeenUtc);

    public static IReadOnlyList<AdOfferView> Views()
    {
        var list = new List<AdOfferView>();
        foreach (var def in EconomyBalanceTable.Load().adOffers) if (def != null) list.Add(View(def.id));
        return list;
    }

    public static AdOfferView View(string id)
    {
        var bal = EconomyBalanceTable.Load();
        var def = bal.Offer(id);
        var v = new AdOfferView { id = id, label = def?.label ?? id, currency = def?.currency ?? Currency.Cash, windowCap = bal.adsPerWindow };
        if (def == null) { v.status = AdOfferStatus.UnknownOffer; return v; }
        var d = GameManager.Data; var s = EconomyService.Shop;
        v.capToday = def.dailyCap; v.forCrew = def.ForCrew;
        if (d == null || s == null) { v.status = AdOfferStatus.NoSave; return v; }
        v.amount = def.doublesDailyLogin || def.ForCrew ? 0 : bal.AmountFor(def, d.CurrentLevel);
        if (def.doublesDailyLogin)
        {
            v.currency = s.lastClaimCurrency; v.amount = Mathf.RoundToInt(s.lastClaimAmount * bal.dailyDoubleShare);
            v.bonusCurrency = s.lastClaimBonusCurrency; v.bonusAmount = Mathf.RoundToInt(s.lastClaimBonusAmount * bal.dailyDoubleShare);
            if (v.currency == Currency.Gems) { v.amount = 0; }                      // gems are never doubled
            if (v.bonusCurrency == Currency.Gems) { v.bonusAmount = 0; }
        }
        long now = Now(s);
        bool newWindow = s.adWindowStartUtc <= 0 || now - s.adWindowStartUtc >= bal.windowSeconds;
        var rec = newWindow ? null : s.adOffers?.FirstOrDefault(r => r != null && r.id == id);
        v.usedToday = rec?.count ?? 0; v.windowUsed = newWindow ? 0 : s.adsInWindow;
        v.status = Evaluate(def, bal, d, s, now, rec, newWindow, v, out v.waitSeconds);
        return v;
    }

    static AdOfferStatus Evaluate(AdOfferDef def, EconomyBalanceTable bal, PlayerData d, ShopState s, long now, AdOfferRecord rec, bool newWindow, AdOfferView v, out long wait)
    {
        wait = 0;
        if (PoliceCityMode.Active) return AdOfferStatus.PoliceActive;
        if (DailyRewardService.UtcNow() + ClockToleranceSeconds < s.highestSeenUtc) { wait = s.highestSeenUtc - DailyRewardService.UtcNow(); return AdOfferStatus.ClockError; }
        if (def.needsInjured && !(d.RecruitedAgents?.Any(a => a != null && a.CurrentHp < a.MaxHp) ?? false)) return AdOfferStatus.NotNeeded;
        if (!string.IsNullOrEmpty(def.boost) && !CrewBoosts.CanAdd(CrewBoosts.IndexOf(def.boost))) return AdOfferStatus.NotNeeded;
        if (def.doublesDailyLogin)
        {
            if (s.lastClaimNo <= 0 || s.lastClaimNo != s.totalClaims) return AdOfferStatus.NeedsLoginClaim;
            if (s.doubledClaimNo == s.lastClaimNo) return AdOfferStatus.AlreadyDoubled;
            if (v.amount <= 0 && v.bonusAmount <= 0) return AdOfferStatus.NotNeeded;
            long sinceClaim = now - s.lastClaimUtc;
            if (sinceClaim >= 24 * 3600) return AdOfferStatus.NeedsLoginClaim;      // double only the claim of the last 24 h
        }
        if (rec != null && rec.count >= def.dailyCap) return AdOfferStatus.OfferCapReached;
        if (!newWindow && s.adsInWindow >= bal.adsPerWindow) return AdOfferStatus.WindowCapReached;
        if (rec != null && rec.lastUtc > 0 && now - rec.lastUtc < def.cooldownSeconds) { wait = def.cooldownSeconds - (now - rec.lastUtc); return AdOfferStatus.OfferCooldown; }
        if (!newWindow && s.lastAdUtc > 0 && now - s.lastAdUtc < bal.adGlobalCooldownSeconds) { wait = bal.adGlobalCooldownSeconds - (now - s.lastAdUtc); return AdOfferStatus.GlobalCooldown; }
        var ads = AdsService.Instance;
        if (ads.RewardedBusy || attemptOpen) return AdOfferStatus.Showing;
        if (Show == (Func<string, Action, Action<bool>, bool>)DefaultShow)
        {
            ads.Initialize();
            if (!Application.isEditor && !ads.RealRewardedActive) return AdOfferStatus.AdsDisabled;   // no MAX SDK / keys yet: a device build never fakes a completed ad
            if (!ads.RewardedReady) return AdOfferStatus.AdNotReady;
        }
        return AdOfferStatus.Available;
    }

    public static string Describe(AdOfferView v)
    {
        switch (v.status)
        {
            case AdOfferStatus.Available: return "OPTIONAL · WATCH A SHORT AD";
            case AdOfferStatus.NoSave: return "ENTER YOUR FIRM FIRST";
            case AdOfferStatus.PoliceActive: return "FIRM OFFER · NOT IN POLICE MODE";
            case AdOfferStatus.AdsDisabled: return "ADS NOT AVAILABLE ON THIS BUILD";
            case AdOfferStatus.AdNotReady: return "AD NOT READY · TRY AGAIN SOON";
            case AdOfferStatus.Showing: return "AD IN PROGRESS";
            case AdOfferStatus.NotNeeded: return "NOT NEEDED RIGHT NOW";
            case AdOfferStatus.OfferCapReached: return "DONE FOR TODAY";
            case AdOfferStatus.WindowCapReached: return "DAILY AD LIMIT REACHED";
            case AdOfferStatus.OfferCooldown: case AdOfferStatus.GlobalCooldown: return "AGAIN IN " + DailyRewardService.Format(v.waitSeconds);
            case AdOfferStatus.ClockError: return "DEVICE CLOCK IS BEHIND";
            case AdOfferStatus.NeedsLoginClaim: return "CLAIM TODAY'S LOGIN FIRST";
            case AdOfferStatus.AlreadyDoubled: return "TODAY'S LOGIN ALREADY DOUBLED";
            default: return "";
        }
    }

    /// <summary>The player tapped WATCH. Returns false (nothing shown, nothing counted) unless the offer is available and the SDK started.</summary>
    public static bool Request(string id, Action<bool> done = null)
    {
        var view = View(id);
        if (!view.CanWatch) return false;
        var wallet = GameManager.Data;                  // reward goes to the save that started the attempt
        bool granted = false;
        attemptOpen = true;
        bool started;
        try
        {
            started = Show("offer:" + id, () =>
            {
                if (granted) return;                    // one grant per attempt, even if the SDK repeats the callback
                granted = Grant(id, wallet);
            }, rewarded =>
            {
                attemptOpen = false;
                Finished?.Invoke(view, granted);
                done?.Invoke(granted);
            });
        }
        catch (Exception e) { Debug.LogWarning("[AdOffer] " + e.Message); started = false; }
        if (!started) attemptOpen = false;
        return started;
    }

    /// <summary>Rewarded "field medic": fully recovers the crew member who needs it most, a knocked-out one first (the care offer speeds recovery up for real).</summary>
    static bool HealMostInjured(PlayerData d)
    {
        var worst = d.RecruitedAgents?.Where(a => a != null && a.MaxHp > 0f && a.CurrentHp < a.MaxHp)
            .OrderBy(a => a.CurrentHp / a.MaxHp).FirstOrDefault();
        if (worst == null) return false;
        BattleManager.instance?.PersistBattleProgress();
        worst.FullHeal();
        BattleManager.instance?.RestoreRecoveredAgent(worst);
        GameData.instance?.SyncFanCountWithAgents();
        GameAudio.Play("recovery");
        return true;
    }

    /// <summary>Applies one offer to the wallet (SDK callback, or a test). Re-checks every rule at grant time.</summary>
    public static bool Grant(string id, PlayerData wallet)
    {
        var bal = EconomyBalanceTable.Load(); var def = bal.Offer(id);
        var d = GameManager.Data; var s = EconomyService.Shop;
        if (def == null || d == null || s == null || !ReferenceEquals(d, wallet) || PoliceCityMode.Active) return false;   // other save or Police: nothing is granted, nothing consumed
        long now = Now(s);
        bool newWindow = s.adWindowStartUtc <= 0 || now - s.adWindowStartUtc >= bal.windowSeconds;
        if (newWindow) { s.adWindowStartUtc = now; s.adsInWindow = 0; s.adOffers.Clear(); }
        var rec = s.adOffers.FirstOrDefault(r => r != null && r.id == id);
        if (rec != null && rec.count >= def.dailyCap) return false;
        if (s.adsInWindow >= bal.adsPerWindow) return false;
        int amount, bonus = 0; Currency bonusCurrency = Currency.Cash, currency = def.currency;
        if (def.doublesDailyLogin)
        {
            if (s.lastClaimNo <= 0 || s.doubledClaimNo == s.lastClaimNo || s.lastClaimNo != s.totalClaims) return false;
            currency = s.lastClaimCurrency; amount = currency == Currency.Gems ? 0 : Mathf.RoundToInt(s.lastClaimAmount * bal.dailyDoubleShare);
            bonusCurrency = s.lastClaimBonusCurrency; bonus = bonusCurrency == Currency.Gems ? 0 : Mathf.RoundToInt(s.lastClaimBonusAmount * bal.dailyDoubleShare);
            if (amount <= 0 && bonus <= 0) return false;
        }
        else if (def.healsOne) { amount = 0; if (!HealMostInjured(d)) return false; }
        else if (def.training) { amount = 0; d.FreeTraining++; }
        else if (!string.IsNullOrEmpty(def.boost)) { amount = 0; if (!CrewBoosts.Add(CrewBoosts.IndexOf(def.boost))) return false; }
        else amount = bal.AmountFor(def, d.CurrentLevel);
        if (amount > 0 && EconomyService.Balance(currency) > EconomyService.MaxBalance - amount) return false;
        if (bonus > 0 && EconomyService.Balance(bonusCurrency) > EconomyService.MaxBalance - bonus - (bonusCurrency == currency ? amount : 0)) return false;
        if (amount > 0) EconomyService.Grant(currency, amount, "ad:" + id, false);
        if (bonus > 0) EconomyService.Grant(bonusCurrency, bonus, "ad:" + id, false);
        if (rec == null) s.adOffers.Add(rec = new AdOfferRecord { id = id });
        rec.count++; rec.lastUtc = now; s.adsInWindow++; s.lastAdUtc = now;
        if (def.doublesDailyLogin) s.doubledClaimNo = s.lastClaimNo;
        s.highestSeenUtc = Math.Max(s.highestSeenUtc, now);
        GameManager.Save();                       // grant, caps and the doubled-claim mark share one save
        EconomyService.NotifyExternalChange("ad:" + id);
        return true;
    }
}
