using HooliganManager.NewCity;
using UnityEngine;

/// <summary>
/// Hooligan campaign levels L8-L12 (24 Dec): one rival firm per new area, one new mechanic per level, rising difficulty.
/// Data only: the level steps live in Wp15HooliganCampaignLevels, the lines in StoryLines (rows 8-12), the unlocks in PlayerProgression.
/// Every chapter is dormant until its area is streamed (CityWorldLayout.LiveLaterAreas), so nothing changes before the areas are built.
/// L8 North End (A6) estate rec ground, new: SCOUT. L9 East Docks (A7) container-yard ambush, new: split the crew over 3 entrances.
/// L10 Old Town (A8) Shambles yard then market square, new: PAY (settle). L11 Seafront (A5) arcade, then run to the extraction.
/// L12 the home finale (A1): every firm raids the HQ.
/// </summary>
public static class HooliganCampaign
{
    public sealed class Chapter
    {
        public int level;                       // 8..12
        public CityAreaId area;
        public string destination;              // name used by the away planner (PlayerData.LastSelectedDestination)
        public string firm, leader, taunt;      // taunt: leader line, at most 10 words
        public Color colour;
        public string title, objective;         // objective: one instruction line
        public string mechanic;                 // the one new thing
        public string[] points;                 // key CityPointIds of the level
        public int rivals; public float hp, dmg;
        public int cash, gems, reputation;
    }

    public static readonly Chapter[] All =
    {
        new Chapter { level = 8, area = CityAreaId.A6_NorthEnd, destination = "North End", firm = "Bramley Boys", leader = "Dean Cutler", taunt = "This is Bramley. Walk in, limp out.",
            colour = new Color(.20f, .55f, .30f), title = "The estate", objective = "Scout the estate, then clear the rec ground", mechanic = "Scout",
            points = new[] { CityPointIds.A6_CornerEstateYard, CityPointIds.A6_CornerRecGround }, rivals = 4, hp = 55f, dmg = 4f, cash = 400, gems = 10, reputation = 5 },
        new Chapter { level = 9, area = CityAreaId.A7_EastDocks, destination = "East Docks", firm = "Dock Rats", leader = "Mac Doyle", taunt = "Docks are ours. Nobody leaves without paying.",
            colour = new Color(.85f, .55f, .15f), title = "The ambush", objective = "Guard all three yard entrances, then hold the yard", mechanic = "Split the crew",
            points = new[] { CityPointIds.A7_CornerContainerYard, CityPointIds.A7_CornerCraneQuay }, rivals = 6, hp = 60f, dmg = 4.5f, cash = 600, gems = 10, reputation = 6 },
        new Chapter { level = 10, area = CityAreaId.A8_OldTown, destination = "Old Town", firm = "Old Town Elite", leader = "Lord Harcourt", taunt = "Old Town has manners. You clearly don't.",
            colour = new Color(.55f, .25f, .65f), title = "The square", objective = "Win the Shambles yard, then settle the square", mechanic = "Settle (PAY)",
            points = new[] { CityPointIds.A8_CornerShambles, CityPointIds.A8_Square }, rivals = 6, hp = 70f, dmg = 5f, cash = 800, gems = 15, reputation = 8 },
        new Chapter { level = 11, area = CityAreaId.A5_Seafront, destination = "Seafront", firm = "Prom Mob", leader = "Shelley Voss", taunt = "Catch us on the prom if you can.",
            colour = new Color(.15f, .55f, .85f), title = "The run", objective = "Hit the arcade, then run for the extraction", mechanic = "Run (retreat under chase)",
            points = new[] { CityPointIds.A5_CornerArcade, CityPointIds.A5_Extraction }, rivals = 5, hp = 70f, dmg = 5f, cash = 1000, gems = 15, reputation = 8 },
        new Chapter { level = 12, area = CityAreaId.A1_MarketStreet, destination = "", firm = "The Four Firms", leader = "All four leaders", taunt = "Your HQ, your problem. We're coming.",
            colour = new Color(.80f, .15f, .15f), title = "The siege", objective = "Hold the HQ against every firm", mechanic = "none (everything so far)",
            points = new[] { CityPointIds.A1_HQ }, rivals = 8, hp = 75f, dmg = 5.5f, cash = 2000, gems = 30, reputation = 15 },
    };

    public static Chapter ForLevel(int level) { for (int i = 0; i < All.Length; i++) if (All[i].level == level) return All[i]; return null; }

    /// <summary>The next campaign level (null when done). Shown level = 8 + PlayerProgression.CampaignStage().</summary>
    public static Chapter Current { get { int s = PlayerProgression.CampaignStage(); return s >= 0 && s < All.Length ? All[s] : null; } }

    /// <summary>A chapter is playable only when its area is streamed (areas A5-A8 are dormant until LiveLaterAreas lists them); the finale needs the four before it.</summary>
    public static bool Live(Chapter c)
    {
        if (c == null) return false;
        if (c.level == 12) return PlayerProgression.CampaignStage() >= 4;
        return CityWorldLayout.Streamed(c.area);
    }

    /// <summary>The chapter that is playable now, or null.</summary>
    public static Chapter Next() { var c = Current; return Live(c) ? c : null; }

    /// <summary>Away area for the session: the campaign level's area when it is live and the player picked its destination, else the classic A4.</summary>
    public static CityAreaId AwayArea(PlayerData d)
    {
        // 25 Dec: the ground follows the destination (a won chapter too: the crew still has to bring the trip home)
        if (d != null && !string.IsNullOrEmpty(d.LastSelectedDestination))
            for (int i = 0; i < All.Length; i++)
            {
                var c = All[i]; if (c.level == 12 || c.level - 8 > PlayerProgression.CampaignStage()) continue;
                if (string.Equals(d.LastSelectedDestination, c.destination, System.StringComparison.OrdinalIgnoreCase) && Live(c)) return c.area;
            }
        return CityAreaId.A4_RailwayStationYard;
    }
}
