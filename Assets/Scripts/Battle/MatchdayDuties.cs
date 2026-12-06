using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The three things the player is responsible for on a home Matchday (Assets/HOOLIGAN.md §4-5),
/// read from live world state. The HUD shows them instead of onboarding chores while Matchday runs,
/// and SHOW ME frames the first unmet one.
/// </summary>
public static class MatchdayDuties
{
    public struct Duty
    {
        public string title, progress;
        public bool done, open;
        public Vector3 point;
    }

    const float HqRadius = 16f;
    static readonly List<Duty> duties = new List<Duty>(3);

    public static bool Showing =>
        CityGameplay.HomeMode && StadiumMatchdayActivity.IsMatchdayActive &&
        StadiumMatchdayActivity.Instance.StreetOperations && StadiumMatchdayActivity.Instance.StreetOperations.Automatic &&
        !GuidedCityTutorial.BlocksInput;

    public static IReadOnlyList<Duty> Current()
    {
        duties.Clear();
        var city = CityGameplay.Instance;
        var owner = StadiumMatchdayActivity.Instance;
        var street = owner ? owner.StreetOperations : null;
        var state = GameManager.Data?.MatchdayStreet;
        if (!city || !owner || !street || state == null) return duties;

        // Live raids come first: they are the decisions with a deadline.
        var raidDirector = MatchdayRaidDirector.Instance;
        if (raidDirector)
        {
            foreach (var raid in raidDirector.Raids)
            {
                if (!raid.Active || duties.Count >= 2) continue;
                duties.Add(new Duty
                {
                    title = $"Defend {raid.TargetName} · {raid.firm}",
                    progress = raid.phase == MatchdayRaidDirector.Phase.Marching ? $"{MatchdayRaidDirector.Distance(raid):0}m" :
                        raid.phase == MatchdayRaidDirector.Phase.Occupying ? "!!" : $"{raid.Standing}",
                    open = true,
                    point = raid.point
                });
            }
            duties.Add(new Duty
            {
                title = "Repel the raids",
                progress = $"{state.raidsRepelled}/{MatchdayRaidDirector.Waves + 1}",
                done = state.raidsRepelled + state.raidsLost >= MatchdayRaidDirector.Waves + 1 && state.raidsLost == 0,
                open = false,
                point = city.Home
            });
        }

        var home = city.Home;
        duties.Add(new Duty
        {
            title = "Guard your HQ",
            done = CrewOnOrderNear(home, HqRadius, AgentController.StandingOrder.Guard),
            open = true,
            point = home
        });

        Vector3 closure = owner.StadiumApproach;
        bool covered = false, anyClosure = false;
        if (CityRoadIncidentSystem.Instance)
            foreach (var road in CityRoadIncidentSystem.Instance.ActiveIncidents)
            {
                if (road == null || !road.IsMatchdayCordon || road.IsCleared) continue;
                if (!anyClosure) { closure = road.Location; anyClosure = true; }
                if (MatchdayBarrierLife.CrewOnDutyNear(road.Location)) { covered = true; closure = road.Location; break; }
            }
        duties.Add(new Duty
        {
            title = anyClosure ? "Patrol a police closure" : "Patrol a closure (none yet)",
            done = covered,
            open = anyClosure,
            progress = state.barriersHeld + state.barriersBroken > 0 ? $"{state.barriersHeld}/{state.barriersHeld + state.barriersBroken}" : "",
            point = closure
        });

        bool approachOpen = street.GuardAvailable;
        duties.Add(new Duty
        {
            title = state.guarded ? "Stadium approach held" : state.guardResolved ? "Stadium approach lost" :
                approachOpen ? "Guard the stadium approach" : "Stadium approach (opens soon)",
            done = state.guarded,
            open = approachOpen,
            point = street.GuardPoint
        });
        while (duties.Count > 4) duties.RemoveAt(duties.Count - 1);
        return duties;
    }

    /// <summary>One instruction for the Matchday strip: the first open, unmet duty.</summary>
    public static string Instruction()
    {
        if (MatchdayRaidDirector.Instance)
            foreach (var raid in MatchdayRaidDirector.Instance.Raids)
                if (raid.Active) return raid.phase == MatchdayRaidDirector.Phase.Occupying ? $"YOUR {raid.TargetName} IS UNDER ATTACK · SEND CREW NOW" : $"RAID ON YOUR {raid.TargetName} · {MatchdayRaidDirector.Distance(raid):0}m · SEND CREW";
        foreach (var duty in Current())
            if (duty.open && !duty.done)
                return duty.title.ToUpperInvariant() + (duty.title.StartsWith("Patrol") ? " · PATROL NEAR THE BARRIERS" : " · USE GUARD");
        return null;
    }

    public static bool TryNextPoint(out Vector3 point)
    {
        foreach (var duty in Current())
            if (duty.open && !duty.done) { point = duty.point; return true; }
        point = default;
        return false;
    }

    static bool CrewOnOrderNear(Vector3 point, float radius, AgentController.StandingOrder order)
    {
        if (!BattleManager.instance) return false;
        foreach (var crew in BattleManager.instance.PlayerAgents)
            if (crew && crew.IsAlive && crew.CurrentOrder == order &&
                CityBusinessSystem.HorizontalDistance(crew.transform.position, point) < radius) return true;
        return false;
    }
}
