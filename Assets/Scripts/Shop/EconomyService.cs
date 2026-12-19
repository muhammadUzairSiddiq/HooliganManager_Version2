using System;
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

    public static ShopState Shop
    {
        get
        {
            var d = GameManager.Data; if (d == null) return null;
            return d.Shop ??= new ShopState();
        }
    }
}
