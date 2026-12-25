using System;
using System.Linq;
using HooliganManager.NewCity;

/// <summary>
/// 25 Dec developer: Away is a career of its own that starts at level 1 once the Home chapter is finished. Five trips in a fixed order;
/// the level is read from what the save already holds (finished campaign missions and rival-area chapters), so there is no second counter.
/// Trip 1 is the lesson trip (Riverside, the classic away ground A4); trips 2-5 are the rival areas of <see cref="HooliganCampaign"/>.
/// </summary>
public static class AwayTrips
{
    public sealed class Trip
    {
        public int no, mission, chapter;       // mission = CampaignMissions number (0 = none), chapter = HooliganCampaign level (0 = none)
        public string name, firm, bot, risk, police, line;
        public int fare, reward, minCrew, rivals, strength;
    }

    public static readonly Trip[] All =
    {
        new Trip { no = 1, mission = 2, name = "Riverside", firm = "South City Firm", bot = "South City Firm", risk = "Low", police = "Low", line = "Your first trip. Big Ray shows you how it works.", fare = 0, reward = 5200, minCrew = 3, rivals = 6, strength = 10 },
        new Trip { no = 2, mission = 3, chapter = 8, name = "North End", firm = "Bramley Boys", bot = "Northside Boys", risk = "Medium", police = "High", line = "Scout the estate, then clear the rec ground.", fare = 900, reward = 6800, minCrew = 3, rivals = 9, strength = 20 },
        new Trip { no = 3, mission = 4, chapter = 9, name = "East Docks", firm = "Dock Rats", bot = "East End Crew", risk = "High", police = "Medium", line = "Split the crew and cover three entrances.", fare = 1100, reward = 8500, minCrew = 4, rivals = 13, strength = 32 },
        new Trip { no = 4, mission = 5, chapter = 10, name = "Old Town", firm = "Old Town Elite", bot = "West Lions", risk = "Very high", police = "High", line = "Win the Shambles yard, then settle the square.", fare = 1400, reward = 12000, minCrew = 4, rivals = 17, strength = 42 },
        new Trip { no = 5, chapter = 11, name = "Seafront", firm = "Prom Mob", bot = "", risk = "Very high", police = "Medium", line = "Hit the arcade, then run for the exit.", fare = 1700, reward = 1000, minCrew = 4, rivals = 17, strength = 42 },
    };
    public static int Count => All.Length;

    public static Trip ByName(string destination) => All.FirstOrDefault(t => string.Equals(t.name, destination, StringComparison.OrdinalIgnoreCase));
    public static Trip ByMission(int mission) => mission < 2 ? null : All.FirstOrDefault(t => t.mission == mission);

    static bool ChapterDone(PlayerData d, Trip t) => t.chapter == 0 || d.ProgCampaign > t.chapter - 8;
    public static bool Done(PlayerData d, Trip t) => d != null && t != null && ChapterDone(d, t) && (t.mission == 0 || CampaignMissions.Completed(d, t.mission));

    /// <summary>The trip to play next (null = every trip is won).</summary>
    public static Trip Current(PlayerData d) => d == null ? All[0] : All.FirstOrDefault(t => !Done(d, t));
    /// <summary>Away level 1-5, 6 when all five trips are won.</summary>
    public static int Level(PlayerData d) { var t = Current(d); return t != null ? t.no : Count + 1; }
    public static bool Open(PlayerData d) => PlayerProgression.UnlockAll || d != null && CampaignMissions.HomeCleared(d);
    public static bool CanTravel(PlayerData d, Trip t) => d != null && t != null && Open(d) && t.no == Level(d);

    public static int Fare(PlayerData d, Trip t) => CampaignMissions.AwayFare(d, t.fare);
    public static int Reward(Trip t) => t.mission > 0 ? CampaignMissions.Get(t.mission).reward : t.reward;

    /// <summary>The chapter of the ground the crew stands on now, for the goals list. Null on trip 1, at Home and in full-access playtests.</summary>
    public static HooliganCampaign.Chapter ChapterHere(PlayerData d)
    {
        if (d == null || CityGameplay.HomeMode || PlayerProgression.UnlockAll) return null;
        var t = ByName(d.LastSelectedDestination); return t != null && t.chapter > 0 ? HooliganCampaign.ForLevel(t.chapter) : null;
    }

    /// <summary>"Level 3", "Away level 2" or "Home level 8": what the player reads for a Hooligan progression level.</summary>
    public static string Title(PlayerProgression.Mode mode, int level) =>
        mode == PlayerProgression.Mode.Hooligan && level >= 8 && level <= 11 ? "Away level " + (level - 6) : mode == PlayerProgression.Mode.Hooligan && level == 12 ? "Home level 8" : "Level " + level;
}
