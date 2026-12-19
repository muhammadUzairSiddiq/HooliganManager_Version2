using System;
using UnityEngine;

[Serializable]
public sealed class DailyReward
{
    public string label = "Day";
    public Currency currency = Currency.Cash;
    [Min(1)] public int amount = 500;
}

/// <summary>Seven-day reward calendar. Create via Assets > Create > Hooligan Manager > Daily Rewards, or let the shop builder make the default.</summary>
[CreateAssetMenu(menuName = "Hooligan Manager/Daily Rewards", fileName = "DailyRewards")]
public sealed class DailyRewardTable : ScriptableObject
{
    public const string ResourcePath = "Shop/DailyRewards";
    public DailyReward[] days = Defaults();

    public static DailyReward[] Defaults() => new[]
    {
        new DailyReward { label = "DAY 1", currency = Currency.Cash,     amount = 500 },
        new DailyReward { label = "DAY 2", currency = Currency.Cash,     amount = 750 },
        new DailyReward { label = "DAY 3", currency = Currency.Supplies, amount = 3 },
        new DailyReward { label = "DAY 4", currency = Currency.Cash,     amount = 1000 },
        new DailyReward { label = "DAY 5", currency = Currency.Intel,    amount = 3 },
        new DailyReward { label = "DAY 6", currency = Currency.Cash,     amount = 1500 },
        new DailyReward { label = "DAY 7", currency = Currency.Gems,     amount = 20 },
    };

    static DailyRewardTable cached;
    public static DailyRewardTable Load()
    {
        if (cached) return cached;
        cached = Resources.Load<DailyRewardTable>(ResourcePath);
        if (!cached) cached = CreateInstance<DailyRewardTable>(); // in-memory defaults when no asset exists
        if (cached.days == null || cached.days.Length != 7) cached.days = Defaults();
        return cached;
    }
}

public enum DailyStatus { Ready, Waiting, ClockError, NoSave }

/// <summary>
/// 7-day streak, claimable once per 24 h, UTC only. The streak resets after 48 h without a claim.
/// The latest UTC ever seen is stored; if the device clock reads earlier than that the claim is refused
/// (clock rewind), and elapsed time is always measured from the later of the two.
/// </summary>
public static class DailyRewardService
{
    public const long ClaimIntervalSeconds = 24L * 3600;
    public const long StreakBreakSeconds = 48L * 3600;
    const long ClockToleranceSeconds = 300; // allow small drift between sessions

    /// <summary>Override in tests. Unix seconds, UTC.</summary>
    public static Func<long> UtcNow = () => DateTimeOffset.UtcNow.ToUnixTimeSeconds();

    public static DailyStatus Status(out long secondsUntilReady, out int nextDayIndex)
    {
        secondsUntilReady = 0; nextDayIndex = 0;
        var s = EconomyService.Shop;
        if (s == null) return DailyStatus.NoSave;
        long raw = UtcNow();
        if (raw + ClockToleranceSeconds < s.highestSeenUtc) { nextDayIndex = s.streak % 7; secondsUntilReady = s.highestSeenUtc - raw; return DailyStatus.ClockError; }
        long now = Math.Max(raw, s.highestSeenUtc);
        int streak = s.streak;
        if (s.lastClaimUtc > 0 && now - s.lastClaimUtc >= StreakBreakSeconds) streak = 0; // would reset on claim
        nextDayIndex = streak % 7;
        if (s.lastClaimUtc <= 0 || now - s.lastClaimUtc >= ClaimIntervalSeconds) return DailyStatus.Ready;
        secondsUntilReady = s.lastClaimUtc + ClaimIntervalSeconds - now;
        return DailyStatus.Waiting;
    }

    /// <summary>Streak the player currently shows (0 after a lapse of 48 h or more).</summary>
    public static int VisibleStreak()
    {
        var s = EconomyService.Shop; if (s == null) return 0;
        long now = Math.Max(UtcNow(), s.highestSeenUtc);
        return s.lastClaimUtc > 0 && now - s.lastClaimUtc >= StreakBreakSeconds ? 0 : s.streak;
    }

    /// <summary>Record the observed time (call on shop open). Never moves backwards.</summary>
    public static void Observe()
    {
        var s = EconomyService.Shop; if (s == null) return;
        long raw = UtcNow();
        if (raw > s.highestSeenUtc) s.highestSeenUtc = raw;
    }

    public static bool TryClaim(out DailyReward reward)
    {
        reward = null;
        var status = Status(out _, out int index);
        if (status != DailyStatus.Ready) return false;
        var s = EconomyService.Shop;
        long now = Math.Max(UtcNow(), s.highestSeenUtc);
        if (s.lastClaimUtc > 0 && now - s.lastClaimUtc >= StreakBreakSeconds) s.streak = 0;
        index = s.streak % 7;
        reward = DailyRewardTable.Load().days[index];
        if (!EconomyService.Grant(reward.currency, reward.amount, "daily:" + (index + 1), false)) { reward = null; return false; }
        s.streak++; s.totalClaims++; s.lastClaimUtc = now; s.highestSeenUtc = now;
        GameManager.Save();
        return true;
    }

    public static string Format(long seconds)
    {
        if (seconds < 0) seconds = 0;
        return (seconds / 3600).ToString("00") + ":" + (seconds / 60 % 60).ToString("00") + ":" + (seconds % 60).ToString("00");
    }
}
