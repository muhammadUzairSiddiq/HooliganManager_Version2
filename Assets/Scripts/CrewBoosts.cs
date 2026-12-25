using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 25 Dec developer: power-ups for the whole crew. Each one runs for 10 minutes of real play (the clock stands still in menus and pauses),
/// is bought with earned cash, or comes from an optional rewarded ad (AdOfferService). The remaining seconds live in the save.
/// Nothing here writes to a lad's own stats, so a boost that runs out leaves nobody weaker than before.
/// </summary>
public static class CrewBoosts
{
    public const int Health = 0, Stamina = 1, Punch = 2, Speed = 3, Count = 4;
    public const float Seconds = 600f, MaxSeconds = 1800f;
    public const int PackGems = 15;
    public static readonly string[] Ids = { "health", "stamina", "punch", "speed" };
    public static readonly string[] Names = { "Double health", "Double stamina", "Hard hitters", "Quick feet" };
    public static readonly string[] Lines = { "Every hit on your lads hurts half as much.", "Jobs cost half the stamina. Nobody gets tired.", "Your lads hit 50% harder.", "Your lads run 20% faster." };
    public static readonly string[] Icons = { "medkit", "clock", "attack", "run" };
    public static readonly int[] Price = { 300, 200, 300, 200 };

    static readonly bool[] on = new bool[Count];   // read by the fight code many times a frame

    static List<float> Store(PlayerData d, bool make)
    {
        if (d == null) return null;
        if (d.CrewBoostSeconds == null && make) d.CrewBoostSeconds = new List<float>();
        if (make) while (d.CrewBoostSeconds.Count < Count) d.CrewBoostSeconds.Add(0f);
        return d.CrewBoostSeconds;
    }
    public static float Left(int i) { var l = Store(GameManager.Data, false); return l != null && i < l.Count ? Mathf.Max(0f, l[i]) : 0f; }
    public static int IndexOf(string id) => System.Array.IndexOf(Ids, id);

    public static float DamageTaken => on[Health] ? .5f : 1f;
    public static float DamageDealt => on[Punch] ? 1.5f : 1f;
    public static float Pace => on[Speed] ? 1.2f : 1f;
    public static float StaminaUse => on[Stamina] ? .5f : 1f;
    public static bool NeverTired => on[Stamina];

    public static bool CanAdd(int i) => i >= 0 && i < Count && GameManager.Data != null && Left(i) <= MaxSeconds - Seconds;
    public static bool Add(int i) { if (!CanAdd(i)) return false; var l = Store(GameManager.Data, true); l[i] = Mathf.Min(MaxSeconds, Mathf.Max(0f, l[i]) + Seconds); Sync(); GameManager.Save(); return true; }
    public static bool Buy(int i) => CanAdd(i) && EconomyService.TrySpend(Currency.Cash, Price[i], "boost_" + Ids[i]) && Add(i);
    public static bool CanBuyPack { get { for (int i = 0; i < Count; i++) if (!CanAdd(i)) return false; return true; } }
    public static bool BuyPack()
    {
        if (!CanBuyPack || !EconomyService.TrySpend(Currency.Gems, PackGems, "boost_pack")) return false;
        for (int i = 0; i < Count; i++) Add(i); return true;
    }

    static void Sync() { bool play = !PoliceCityMode.Active && !HooliganManager.NewCity.Police.PoliceMode.Active; for (int i = 0; i < Count; i++) on[i] = play && Left(i) > 0f; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot() { for (int i = 0; i < Count; i++) on[i] = false; var go = new GameObject("Crew boosts"); Object.DontDestroyOnLoad(go); go.AddComponent<Clock>(); }

    sealed class Clock : MonoBehaviour
    {
        void Update()
        {
            Sync(); var bm = BattleManager.instance; if (!bm || !bm.BattleActive || Time.deltaTime <= 0f) return;
            for (int i = 0; i < Count; i++)
            {
                if (!on[i]) continue;
                var l = Store(GameManager.Data, true); l[i] = Mathf.Max(0f, l[i] - Time.deltaTime);
                if (l[i] <= 0f) { on[i] = false; HooliganManager.UIKit.Wp15.Wp15Toast.Show(Names[i] + " is over"); GameManager.Save(); }
            }
        }
    }
}
