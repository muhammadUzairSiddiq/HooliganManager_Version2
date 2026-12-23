using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Currencies the shop and rewards can grant. Values map onto existing PlayerData fields.</summary>
public enum Currency { Cash, Gems, Supplies, Intel }

/// <summary>Persistent per-save shop data (daily-reward calendar). Optional field on PlayerData, so old saves load unchanged.</summary>
[Serializable]
public sealed class ShopState
{
    public int streak;              // consecutive daily claims (0..n); next reward index = streak % 7
    public long lastClaimUtc;       // unix seconds of the last claim, 0 = never
    public long highestSeenUtc;     // latest UTC the game has ever observed: guards against clock rewinds
    public int totalClaims;
    // ── WP16 economy (all additive; JsonUtility gives old saves the defaults) ──
    public int economyVersion;
    public List<AdOfferRecord> adOffers = new List<AdOfferRecord>();   // per-offer count and last time in the current window
    public long adWindowStartUtc;       // rolling window anchor (first offer after the previous window ended)
    public int adsInWindow;             // rewards granted in the window (all offers)
    public long lastAdUtc;              // last granted ad reward (global cooldown)
    public int lastClaimNo;             // totalClaims at the last daily claim = the claim the double applies to
    public int doubledClaimNo;          // claim already doubled by ad (0 = none)
    public Currency lastClaimCurrency, lastClaimBonusCurrency;
    public int lastClaimAmount, lastClaimBonusAmount;
    public long exchangeWindowStartUtc; // gem exchange cap window
    public int exchangesInWindow;
    public long limitedStartUtc, limitedNextUtc;   // limited offer window and the earliest next appearance
    public bool limitedBought;
    public List<string> ownedCosmetics = new List<string>();
    public string equippedOutfit = "";   // cosmetic id of the outfit tint on the crew, "" = default kit
}

/// <summary>Per-offer counter of the rewarded-ad offers (serializable list instead of a dictionary).</summary>
[Serializable]
public sealed class AdOfferRecord
{
    public string id;
    public int count;
    public long lastUtc;
}

/// <summary>Optional backend mirror (PlayFab). The offline stub is the default and keeps everything local.</summary>
public interface IEconomyBackend
{
    void Push(Currency currency, int balance, string reason);
}

public sealed class OfflineEconomyBackend : IEconomyBackend
{
    public void Push(Currency currency, int balance, string reason) { }
}

#if PLAYFAB_SDK
/// <summary>Mirrors balances into PlayFab user data after login. Local PlayerData stays authoritative.</summary>
public sealed class PlayFabEconomyBackend : IEconomyBackend
{
    public void Push(Currency currency, int balance, string reason)
    {
        if (!PlayFab.PlayFabClientAPI.IsClientLoggedIn()) return;
        PlayFab.PlayFabClientAPI.UpdateUserData(
            new PlayFab.ClientModels.UpdateUserDataRequest
            {
                Data = new System.Collections.Generic.Dictionary<string, string> { { "eco." + currency, balance.ToString() } }
            },
            result => { },
            error => Debug.LogWarning("[Economy] PlayFab sync failed: " + error.GenerateErrorReport()));
    }
}
#endif

/// <summary>
/// One place for all currencies. Works directly on the existing PlayerData (Money = cash, CitySupplies, CityIntel)
/// plus the additive PremiumGems field, and saves through GameManager.Save(). Existing IDs are untouched.
/// </summary>
public static class EconomyService
{
    public const int MaxBalance = 2000000000;
    /// <summary>Raised after every change: currency, delta, new balance, reason.</summary>
    public static event Action<Currency, int, int, string> Changed;

    static IEconomyBackend backend =
#if PLAYFAB_SDK
        new PlayFabEconomyBackend();
#else
        new OfflineEconomyBackend();
#endif
    public static void SetBackend(IEconomyBackend b) { backend = b ?? new OfflineEconomyBackend(); }

    public static bool Ready => GameManager.Data != null;

    public static int Balance(Currency c)
    {
        var d = GameManager.Data; if (d == null) return 0;
        switch (c)
        {
            case Currency.Cash: return d.Money;
            case Currency.Gems: return d.PremiumGems;
            case Currency.Supplies: return d.CitySupplies;
            default: return d.CityIntel;
        }
    }
    static void Set(PlayerData d, Currency c, int v)
    {
        switch (c)
        {
            case Currency.Cash: d.Money = v; break;
            case Currency.Gems: d.PremiumGems = v; break;
            case Currency.Supplies: d.CitySupplies = v; break;
            default: d.CityIntel = v; break;
        }
    }

    public static bool CanAfford(Currency c, int amount) => amount >= 0 && Balance(c) >= amount;

    /// <summary>Add currency. Returns false for a negative amount, no save loaded, or a balance overflow.</summary>
    public static bool Grant(Currency c, int amount, string reason = "grant", bool save = true)
    {
        var d = GameManager.Data;
        if (d == null || amount < 0) return false;
        int cur = Balance(c);
        if (cur > MaxBalance - amount) return false;
        Set(d, c, cur + amount);
        Commit(c, amount, cur + amount, reason, save);
        return true;
    }

    /// <summary>Spend currency. Returns false (and changes nothing) if the balance is too low.</summary>
    public static bool TrySpend(Currency c, int amount, string reason = "spend", bool save = true)
    {
        var d = GameManager.Data;
        if (d == null || amount < 0 || Balance(c) < amount) return false;
        int now = Balance(c) - amount;
        Set(d, c, now);
        Commit(c, -amount, now, reason, save);
        return true;
    }

    /// <summary>Tell listeners that other code changed a balance directly (for example SquadCare spending Money).</summary>
    public static void NotifyExternalChange(string reason = "external")
    {
        foreach (Currency c in Enum.GetValues(typeof(Currency))) Changed?.Invoke(c, 0, Balance(c), reason);
    }

    static void Commit(Currency c, int delta, int balance, string reason, bool save)
    {
        if (save) GameManager.Save();
        try { backend.Push(c, balance, reason); } catch (Exception e) { Debug.LogWarning("[Economy] backend: " + e.Message); }
        Changed?.Invoke(c, delta, balance, reason);
    }

    /// <summary>WP14 step 3: the gem sink. Gems (IAP packs, day-7 reward) convert into the earned currencies the campaign uses.</summary>
    public readonly struct GemOffer
    {
        public readonly int gems, amount; public readonly Currency to; public readonly string label;
        public GemOffer(int gems, Currency to, int amount, string label) { this.gems = gems; this.to = to; this.amount = amount; this.label = label; }
    }
    /// <summary>Gem exchange offers; rates come from the balance table (WP16: 10 gems = £1,000 / 5 supplies / 5 intel, max 3 a day).</summary>
    public static GemOffer[] GemOffers => EconomyBalanceTable.Load().BuildGemOffers();

    /// <summary>Spend gems for one offer and grant its currency in one save. Changes nothing if either side fails.</summary>
    public static bool Exchange(GemOffer o)
    {
        var d = GameManager.Data;
        if (!ShopService.ExchangeAllowed()) return false;   // WP16: daily cap
        if (d == null || o.gems <= 0 || o.amount <= 0 || Balance(Currency.Gems) < o.gems || Balance(o.to) > MaxBalance - o.amount) return false;
        if (!TrySpend(Currency.Gems, o.gems, "exchange:" + o.to, false)) return false;
        if (!Grant(o.to, o.amount, "exchange:" + o.to, false)) { Grant(Currency.Gems, o.gems, "exchange-refund", false); return false; }
        ShopService.RecordExchange();
        GameManager.Save();
        return true;
    }

    public static ShopState Shop
    {
        get
        {
            var d = GameManager.Data; if (d == null) return null;
            var s = d.Shop ??= new ShopState();
            if (s.economyVersion < EconomyMigration.Version) EconomyMigration.Run(d, s);   // WP16 additive migration, grants nothing
            return s;
        }
    }
}
