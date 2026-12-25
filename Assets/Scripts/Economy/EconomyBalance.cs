using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>One rewarded-ad offer (all values tunable in the balance table asset).</summary>
[Serializable]
public sealed class AdOfferDef
{
    public string id = "ad_cash";
    public string label = "COLLECTION MONEY";
    public Currency currency = Currency.Cash;
    [Min(1)] public int amount = 600;
    [Tooltip("Cash-style offers grow with the campaign level: amount x (1 + levelScale x (level-1)). 0 = fixed.")]
    [Min(0)] public float levelScale = .2f;
    [Min(1)] public int dailyCap = 4;
    [Min(0)] public int cooldownSeconds = 600;
    [Tooltip("Only offered while someone in the roster is injured (recovery itself is never gated).")]
    public bool needsInjured;
    [Tooltip("Reward is a free full recovery of the most injured crew member instead of currency (speeds up recovery).")]
    public bool healsOne;
    [Tooltip("Reward is a share of the last claimed login reward instead of a fixed amount.")]
    public bool doublesDailyLogin;
    [Tooltip("Reward is one crew power-up (CrewBoosts id) instead of currency.")]
    public string boost;
    [Tooltip("Reward is one free upgrade on the Crew page.")]
    public bool training;
    /// <summary>Lives on the Crew page (recovery, power-ups, upgrades), not in the shop list.</summary>
    public bool ForCrew => training || !string.IsNullOrEmpty(boost);
}

/// <summary>
/// WP16: the central balance table. Code defaults are used when no asset exists; to tune, create
/// Assets/Resources/Economy/EconomyBalance.asset (Hooligan Manager > Economy > Create Balance Table) and edit it.
/// Design and rationale: Docs/Recovery/New_City/WP16_Economy_Design.md. All numbers are development defaults.
/// </summary>
[CreateAssetMenu(menuName = "Hooligan Manager/Economy Balance", fileName = "EconomyBalance")]
public sealed class EconomyBalanceTable : ScriptableObject
{
    public const string ResourcePath = "Economy/EconomyBalance";
    /// <summary>Raise when the defaults change: an older asset on disk is then ignored in memory (never rewritten).</summary>
    public const int CurrentVersion = 1;
    public int version = CurrentVersion;

    [Header("Rewarded ads (optional, player-initiated)")]
    public List<AdOfferDef> adOffers = DefaultAdOffers();
    [Min(1)] public int adsPerWindow = 12;
    [Min(0)] public int adGlobalCooldownSeconds = 60;
    [Tooltip("Rolling window for the daily caps, seconds from the first offer.")]
    [Min(3600)] public int windowSeconds = 24 * 3600;
    [Range(0, 1)] public float dailyDoubleShare = .5f;

    [Header("Login track")]
    [Range(0, .5f)] public float weekBonusPerWeek = .1f;
    [Range(0, 10)] public int weekBonusMaxWeeks = 5;

    [Header("Gem exchange (strategic sink)")]
    public int exchangeGems = 10;
    public int exchangeCash = 1000, exchangeSupplies = 5, exchangeIntel = 5;
    [Min(0)] public int exchangesPerWindow = 3;

    [Header("Limited offer")]
    [Min(1)] public int limitedOfferHours = 48;
    [Min(1)] public int limitedOfferRepeatDays = 14;

    public static List<AdOfferDef> DefaultAdOffers() => new List<AdOfferDef>
    {
        new AdOfferDef { id = "ad_cash",     label = "COLLECTION MONEY", currency = Currency.Cash,     amount = 600, levelScale = .2f, dailyCap = 4, cooldownSeconds = 600 },
        new AdOfferDef { id = "ad_care",     label = "FIELD MEDIC",      currency = Currency.Cash,     amount = 1,   levelScale = 0,   dailyCap = 4, cooldownSeconds = 300, needsInjured = true, healsOne = true },
        new AdOfferDef { id = "ad_supplies", label = "SUPPLY RUN",       currency = Currency.Supplies, amount = 2,   levelScale = 0,   dailyCap = 2, cooldownSeconds = 1200 },
        new AdOfferDef { id = "ad_intel",    label = "STREET INTEL",     currency = Currency.Intel,    amount = 2,   levelScale = 0,   dailyCap = 2, cooldownSeconds = 1200 },
        new AdOfferDef { id = "ad_gems",     label = "FREE GEMS",        currency = Currency.Gems,     amount = 3,   levelScale = 0,   dailyCap = 3, cooldownSeconds = 1200 },
        // 25 Dec developer: the Crew page (power-ups and a free upgrade)
        new AdOfferDef { id = "ad_boost_health",  label = "DOUBLE HEALTH",  amount = 1, levelScale = 0, dailyCap = 2, cooldownSeconds = 600, boost = "health" },
        new AdOfferDef { id = "ad_boost_stamina", label = "DOUBLE STAMINA", amount = 1, levelScale = 0, dailyCap = 2, cooldownSeconds = 600, boost = "stamina" },
        new AdOfferDef { id = "ad_boost_punch",   label = "HARD HITTERS",   amount = 1, levelScale = 0, dailyCap = 2, cooldownSeconds = 600, boost = "punch" },
        new AdOfferDef { id = "ad_boost_speed",   label = "QUICK FEET",     amount = 1, levelScale = 0, dailyCap = 2, cooldownSeconds = 600, boost = "speed" },
        new AdOfferDef { id = "ad_training",      label = "FREE TRAINING",  amount = 1, levelScale = 0, dailyCap = 2, cooldownSeconds = 900, training = true },
        new AdOfferDef { id = "ad_daily_double", label = "DOUBLE TODAY'S LOGIN", currency = Currency.Cash, amount = 0, levelScale = 0, dailyCap = 1, cooldownSeconds = 0, doublesDailyLogin = true },
    };

    public AdOfferDef Offer(string id) => adOffers?.FirstOrDefault(o => o != null && o.id == id);

    /// <summary>Reward of an offer for the given campaign level (login double is computed from the claim, not here).</summary>
    public int AmountFor(AdOfferDef o, int level)
    {
        if (o == null) return 0;
        float scale = 1f + o.levelScale * Mathf.Max(0, level - 1);
        return Mathf.Max(1, Mathf.RoundToInt(o.amount * scale));
    }

    EconomyService.GemOffer[] gemOffers;
    public EconomyService.GemOffer[] BuildGemOffers()
    {
        if (gemOffers != null) return gemOffers;
        return gemOffers = new[]
        {
            new EconomyService.GemOffer(exchangeGems, Currency.Cash, exchangeCash, "£" + exchangeCash.ToString("N0") + " CASH"),
            new EconomyService.GemOffer(exchangeGems, Currency.Supplies, exchangeSupplies, exchangeSupplies + " SUPPLIES"),
            new EconomyService.GemOffer(exchangeGems, Currency.Intel, exchangeIntel, exchangeIntel + " INTEL"),
        };
    }

    static EconomyBalanceTable cached;
    public static EconomyBalanceTable Load()
    {
        if (cached) return cached;
        var asset = Resources.Load<EconomyBalanceTable>(ResourcePath);
        cached = asset && asset.version >= CurrentVersion ? asset : CreateInstance<EconomyBalanceTable>();   // old asset: in-memory defaults
        if (cached.adOffers == null || cached.adOffers.Count == 0) cached.adOffers = DefaultAdOffers();
        return cached;
    }
    /// <summary>Tests and the editor menu reload the table after changes.</summary>
    public static void ResetCache() { cached = null; }
}

/// <summary>Additive save migration for the WP16 economy. Grants nothing and never resets cash, roster, streak or receipts.</summary>
public static class EconomyMigration
{
    public const int Version = 1;

    public static void Run(PlayerData d, ShopState s)
    {
        if (d == null || s == null || s.economyVersion >= Version) return;
        d.FulfilledPurchaseTransactions ??= new List<string>();
        s.adOffers ??= new List<AdOfferRecord>();
        s.ownedCosmetics ??= new List<string>();
        if (d.PremiumGems < 0) d.PremiumGems = 0;
        if (s.streak < 0) s.streak = 0;
        if (s.totalClaims < 0) s.totalClaims = 0;
        s.economyVersion = Version;
    }
}
