using System.Linq;
using UnityEngine;

/// <summary>
/// 24 Dec: one recruiting rule for the Crew page in the menu and in Home territory: pay the price, one lad joins straight away.
/// In a live Home match he also walks onto the street. The HQ level only lowers the price (HomeTerritorySystem.RecruitCost).
/// </summary>
public static class CrewRecruitment
{
    static readonly string[] Names =
    {
        "Dex", "Mace", "Tiny", "Bruiser", "Kev", "Sully", "Roach", "Tommo", "Baz", "Nash", "Fitz", "Gaz",
        "Mick", "Deano", "Smudge", "Woody", "Jonah", "Robbo", "Macca", "Stan", "Lenny", "Col", "Trev", "Archie"
    };

    public static int Cap => BattleManager.instance ? BattleManager.instance.maxPlayerAgents : 12;
    public static int Living(PlayerData d) => d?.RecruitedAgents?.Count(a => a != null && a.IsAlive) ?? 0;
    public static bool Full(PlayerData d) => Living(d) >= Cap;

    /// <summary>Recruits one lad. Null = nothing changed and <paramref name="error"/> says why.</summary>
    public static AgentData Recruit(PlayerData d, out string error, Vector3? spawnAt = null)
    {
        error = null;
        if (d == null || !GameData.instance) { error = "Press PLAY to start your firm first"; return null; }
        if (Full(d)) { error = "Crew is full"; return null; }
        int price = HomeTerritorySystem.RecruitCost(d);
        if (!EconomyService.CanAfford(Currency.Cash, price)) { error = $"You need £{price:N0}"; return null; }
        d.RecruitedAgents ??= new System.Collections.Generic.List<AgentData>();
        string name = Names.FirstOrDefault(n => d.RecruitedAgents.All(a => a == null || a.AgentName != n)) ?? "Recruit " + (d.RecruitedAgents.Count + 1);

        AgentData lad;
        if (BattleManager.instance)
        {
            if (!CityGameplay.HomeMode || !CityGameplay.Instance) { error = "Recruit back at Home, not on an away trip"; return null; }
            var actor = BattleManager.instance.SpawnRecruitedAgentAt(spawnAt ?? CityGameplay.Instance.Home, name);   // adds to the roster, saves and counts the recruit
            if (!actor) { error = "Crew is full"; return null; }
            lad = actor.Data;
        }
        else
        {
            lad = new AgentData(name, Random.Range(0, 4));
            d.RecruitedAgents.Add(lad);
            if (!d.DeploymentSelectionCustomized) GameData.instance.AddAgentToAwaySelection(lad, Cap);
            GameData.instance.SyncFanCountWithAgents();
            RivalGrowthSystem.NotePlayerRecruits(1);
            NoteJoined(d);
        }
        EconomyService.TrySpend(Currency.Cash, price, "crew_recruit");
        if (CityGameplay.Instance) CityGameplay.Instance.CheckCampaignCompletion(false);
        return lad;
    }

    /// <summary>Counts lads who joined on the spot this matchday (daily objective "Bring in new blood").</summary>
    public static void NoteJoined(PlayerData d)
    {
        if (d == null) return;
        if (d.RecruitDay != d.MatchDay) { d.RecruitDay = d.MatchDay; d.RecruitsToday = 0; }
        d.RecruitsToday++;
    }
    public static int JoinedToday(PlayerData d) => d != null && d.RecruitDay == d.MatchDay ? d.RecruitsToday : 0;
}
