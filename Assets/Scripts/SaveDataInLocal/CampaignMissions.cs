using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>
/// The five-part firm campaign. Local city operations are optional preparation.
/// </summary>
public static class CampaignMissions
{
    public const int MissionCount = 5;
    public const int AwayStockDelivery = 3;

    public static int AwayFare(PlayerData data,int fullFare) =>
        Math.Max(0,fullFare-Math.Max(0,data?.MatchdayTravelCredit??0));

    public static void ApplyMatchdayResult(PlayerData data,MatchdayStreetState street)
    {
        int travelCredit=150+(street.routeReopened?120:0)+(street.pubTrading?80:0)+(street.gateAdmitted?70:0);
        data.MatchdayTravelCredit=Math.Max(data.MatchdayTravelCredit,travelCredit);
    }

    public readonly struct Mission
    {
        public readonly int number, reward;
        public readonly string title, destination, briefing;
        public Mission(int number, string title, string destination, string briefing, int reward)
        { this.number=number;this.title=title;this.destination=destination;this.briefing=briefing;this.reward=reward; }
    }

    public readonly struct Step
    {
        public readonly string id, title, body;
        public readonly int progress, target;
        public readonly CityOperationType? operation;
        public bool Complete => progress >= target;
        public Step(string id,string title,string body,int progress,int target,CityOperationType? operation=null)
        { this.id=id;this.title=title;this.body=body;this.progress=progress;this.target=target;this.operation=operation; }
    }

    static readonly Mission[] Missions =
    {
        new Mission(1,"TAKE BACK OUR END","HOME","Rival crews run your district. Build HQ, take their street corners for income, grow the firm, and hold your ground when Matchday raids come.",4000),
        new Mission(2,"RIVERSIDE FIRST CONTACT","Riverside","Their ground now. Take one of their corners, beat their firms and get every traveller back to the arrival point.",5200),
        new Mission(3,"NORTH END PRESSURE","North End","Heavy police. Take a corner, pick fights you can win, and regroup before the vans arrive.",6800),
        new Mission(4,"EAST DOCKS LOCKDOWN","East Docks","Split the crew: hold two of their corners while others face the firms, then keep the route home open.",8500),
        new Mission(5,"OLD TOWN FINAL","Old Town","The biggest firm in the league. Take two of their corners, beat four firms, bring everyone home.",12000)
    };

    static readonly CityOperationType[] Operations =
    {
        CityOperationType.ScoutDistrict,CityOperationType.SupporterRally,CityOperationType.GatherSupplies,
        CityOperationType.CollectTickets,CityOperationType.CommunityEvent,CityOperationType.ObservePolice,
        CityOperationType.PrepareTransport,CityOperationType.FirstAid,CityOperationType.PrepareStadium
    };

    public static void Ensure(PlayerData d)
    {
        if(d==null)return;
        d.CurrentLevel=Math.Max(1,Math.Min(MissionCount,d.CurrentLevel));
        d.CompletedCampaignMissions ??= new List<int>();
        d.CompletedCampaignSteps ??= new List<string>();
        d.CampaignRivalKeys ??= new List<string>();
        d.CampaignTerritoryKeys ??= new List<string>();
        d.CampaignActionKeys ??= new List<string>();

        // Startup teaching must not create a crisis. Migration preserves earned
        // heat and never reapplies starting pressure on Continue.
        RecoveryProgression.Ensure(d);

        // Preserve valid progress from Milestones 1-2 without leaving the player
        // with the old disconnected 0/9 presentation.
        for(int i=1;i<d.CurrentLevel;i++)
            if(!d.CompletedCampaignMissions.Contains(i))d.CompletedCampaignMissions.Add(i);
        if(d.CompletedCampaignSteps.Count==0 && d.CompletedCityOperations!=null)
            foreach(var old in d.CompletedCityOperations)
                if(Enum.TryParse(old,out CityOperationType type))d.CompletedCampaignSteps.Add(OperationKey(d.CurrentLevel,type));
        if(d.CampaignTerritoryKeys.Count==0 && d.CityCapturedZones!=null)
            foreach(var zone in d.CityCapturedZones.Take(3))d.CampaignTerritoryKeys.Add($"M{d.CurrentLevel}:{zone}");
    }

    /// <summary>What the player reads: "HOME" or "AWAY 2" (Away has its own numbers since 25 Dec).</summary>
    public static string Label(int number)=>number<=1?"HOME":"AWAY "+(number-1);
    public static Mission Get(int number)=>Missions[Math.Max(0,Math.Min(MissionCount-1,number-1))];
    /// <summary>Home tasks always save on mission 1. An away trip saves on that destination's mission.</summary>
    public static int ContextMission(PlayerData d)
    {
        Ensure(d);
        if(d==null)return 1;
        if(CityGameplay.HomeMode)return 1;
        int away=MissionForDestination(d.LastSelectedDestination);
        return away>1?away:Math.Max(1,d.CurrentLevel);
    }
    public static Mission Active(PlayerData d){Ensure(d);return Get(ContextMission(d));}
    public static bool Completed(PlayerData d,int mission){Ensure(d);return d?.CompletedCampaignMissions?.Contains(mission)==true;}
    public static int MissionForDestination(string destination)
    {
        for(int i=1;i<=MissionCount;i++)if(string.Equals(Get(i).destination,destination,StringComparison.OrdinalIgnoreCase))return i;
        return 0;
    }
    public static bool CanEnterDestination(PlayerData d,string destination,out string reason)
    {
        Ensure(d);if(d==null){reason="Campaign data unavailable.";return false;}int mission=MissionForDestination(destination);
        if(mission==0){reason="Unknown campaign destination.";return false;}
        if(d.CompletedCampaignMissions.Count>=MissionCount){reason="Campaign complete. Return to Home or start a new campaign from the main menu.";return false;}
        if(mission!=d.CurrentLevel&&(PlayerProgression.UnlockAll||!AwayTrips.CanTravel(d,AwayTrips.ByMission(mission))))
        {
            reason=mission<d.CurrentLevel?"Mission complete. Continue with the active destination.":$"Locked - complete Mission {d.CurrentLevel:00} first.";
            return false;
        }
        reason=$"Mission {mission:00} ready.";return true;
    }

    public static string OperationKey(int mission,CityOperationType type)=>$"M{mission}:{type}";
    public static bool OperationComplete(PlayerData d,CityOperationType type)
    { Ensure(d);return d?.CompletedCampaignSteps?.Contains(OperationKey(ContextMission(d),type))==true; }
    public static void CompleteOperation(PlayerData d,CityOperationType type)
    { Ensure(d);string key=OperationKey(ContextMission(d),type);if(!d.CompletedCampaignSteps.Contains(key))d.CompletedCampaignSteps.Add(key); }

    public static void RecordRival(PlayerData d,string firm)
    {
        Ensure(d);if(d==null||string.IsNullOrWhiteSpace(firm))return;
        string key=$"M{ContextMission(d)}:{firm}";if(!d.CampaignRivalKeys.Contains(key))d.CampaignRivalKeys.Add(key);
    }
    public static int RivalCount(PlayerData d,int mission)
    { Ensure(d);string prefix=$"M{mission}:";return d?.CampaignRivalKeys?.Count(k=>k.StartsWith(prefix,StringComparison.Ordinal))??0; }
    public static void RecordTerritory(PlayerData d,string zone)
    {
        Ensure(d);if(d==null||string.IsNullOrWhiteSpace(zone))return;
        string key=$"M{ContextMission(d)}:{zone}";if(!d.CampaignTerritoryKeys.Contains(key))d.CampaignTerritoryKeys.Add(key);
    }
    public static int TerritoryCount(PlayerData d,int mission)
    { Ensure(d);string prefix=$"M{mission}:";return d?.CampaignTerritoryKeys?.Count(k=>k.StartsWith(prefix,StringComparison.Ordinal))??0; }

    public static void RecordAction(PlayerData d,string action,string token=null)
    {
        Ensure(d);if(d==null||string.IsNullOrWhiteSpace(action))return;
        string prefix=$"M{ContextMission(d)}:{action}:";
        if(string.IsNullOrWhiteSpace(token))token=(ActionCount(d,ContextMission(d),action)+1).ToString();
        string key=prefix+token;
        if(!d.CampaignActionKeys.Contains(key))d.CampaignActionKeys.Add(key);
    }
    public static int ActionCount(PlayerData d,int mission,string action)
    {
        Ensure(d);string prefix=$"M{mission}:{action}:";
        return d?.CampaignActionKeys?.Count(k=>k.StartsWith(prefix,StringComparison.Ordinal))??0;
    }

    public static Step[] Steps(PlayerData d,int mission=0)
    {
        Ensure(d);if(d==null)return Array.Empty<Step>();if(mission<=0)mission=ContextMission(d);
        if (mission == 1) return HomeSteps(d);
        // 25 Dec: a rival area has ONE job (its chapter), then the way home. Riverside keeps the classic away day.
        var trip = PlayerProgression.UnlockAll ? null : AwayTrips.ByMission(mission);
        var chapter = mission == ContextMission(d) && AwayTrips.ChapterHere(d) != null ? AwayTrips.ChapterHere(d) : trip != null && trip.chapter > 0 ? HooliganCampaign.ForLevel(trip.chapter) : null;
        if (chapter != null)
            return new[]
            {
                new Step("chapter", chapter.title.ToUpperInvariant(), chapter.objective + ".", d.ProgCampaign > chapter.level - 8 ? 1 : 0, 1),
                chapter.level == 11   // the Seafront run ends at the extraction point, there is no campaign mission behind it
                    ? new Step("extraction", "BRING THE LADS HOME", "Tap EXTRACT. Everybody goes back to ARRIVAL.", 0, 1)
                    : new Step("extraction", "BRING THE LADS HOME", "Tap EXTRACT. Everybody goes back to ARRIVAL.", ActionCount(d, mission, "extraction"), 1)
            };
        int rivalTarget = mission == 2 ? 2 : mission == 5 ? 4 : 3;
        int cornerTarget = mission >= 4 ? 2 : 1;
        return new[]
        {
            new Step("turf", cornerTarget > 1 ? $"TAKE {cornerTarget} OF THEIR CORNERS" : "TAKE ONE OF THEIR CORNERS",
                "Red-labelled corners are held by a local crew. Attack with enough members, then stand on the corner until it is yours.",
                Math.Min(TerritoryCount(d,mission), cornerTarget), cornerTarget),
            new Step("rivals", "FACE THE RIVAL FIRMS",
                "Pick your engagements. Use separate groups to guard the route back or retreat when a crew needs to recover.",
                RivalCount(d,mission), rivalTarget),
            new Step("awaymatchday", "WIN THE AWAY END",
                AwayMatchdayDirector.Instance ? AwayMatchdayDirector.Instance.Instruction :
                    "Matchday away: walk to the away end before kick-off, beat their ambush, then GUARD the end against their pushes.",
                Math.Min(ActionCount(d,mission,"awaymatchday"),1), 1),
            TripLost(d,mission)
                ? new Step("extraction", "TRIP LOST: CREW WIPED",
                    "Every traveller went down. The trip is over and there is nothing to extract. Return to HQ, recover, and replay the mission.",
                    0, 1)
                : new Step("extraction", "BRING THE TRAVELLERS HOME",
                    "Choose EXTRACT at ARRIVAL. Bring all surviving travellers to the clear departure zone and hold for 8 seconds.",
                    ActionCount(d,mission,"extraction"), 1)
        };
    }

    public static int MinimumAwayCrew(int mission) => mission >= 4 ? 4 : 3;
    public static int LivingTravellers(PlayerData d) => d?.RecruitedAgents?.Count(a=>a!=null&&a.IsAlive&&
        (d.ActiveAwayAgentIds??d.SelectedAwayAgentIds)?.Contains(a.AgentId)==true)??0;
    public static int HomeReserves(PlayerData d) => (d?.RecruitedAgents?.Count(a=>a!=null&&a.IsAlive)??0)-LivingTravellers(d);
    public static bool ReadyForHomeDefence(PlayerData d) => d!=null&&!d.HomeDefenceCompleted&&
        Steps(d,1).All(s=>s.id=="defence"||s.Complete);
    /// <summary>The away crew was wiped: the trip is a LOSS. It closes without extraction and without a reward; the mission stays replayable.</summary>
    public static bool TripLost(PlayerData d,int mission=0)
    {
        if(d==null)return false;
        if(mission<=0)mission=ContextMission(d);
        return d.AwayMatchday!=null&&d.AwayMatchday.mission==mission&&d.AwayMatchday.crewWiped;
    }
    public static bool ReadyForExtraction(PlayerData d) => d!=null&&!CityGameplay.HomeMode&&
        (TripLost(d)||Steps(d).Where(s=>s.id!="extraction").All(s=>s.Complete));

    public static (int complete,int total) Progress(PlayerData d,int mission=0)
    { var s=Steps(d,mission);return(s.Count(x=>x.Complete),s.Length); }

    static Step[] HomeSteps(PlayerData d)
    {
        int crew = d.RecruitedAgents?.Count(a => a != null && a.IsAlive) ?? 0;
        bool trained = d.HomeTrainingLevel > 0 || HomeTerritorySystem.Built(d,2);
        int corners = StreetTurfDirector.OwnedCount(d, 1);
        return new[] {
            new Step("orientation", "LEARN DIRECT CREW CONTROL", RecoveryProgression.OrientationHint(d), RecoveryProgression.OrientationComplete(d) ? 1 : 0, 1),
            new Step("homebuild", "ESTABLISH YOUR HOME HEADQUARTERS", "Open HOME and assign selected crew to build the free headquarters.", HomeTerritorySystem.Built(d,0)?1:0,1),
            new Step("turf", "TAKE A STREET CORNER", "A rival crew holds each red-labelled corner. Send enough members to beat them, then stand on the corner. Each corner pays £" + StreetTurfDirector.Income + " a minute.", Math.Min(TerritoryCount(d, 1), 1), 1),
            new Step("crew", "GROW THE FIRM TO 6", "Spend corner income on recruits at HQ. More members means you can guard HQ, hold corners and fight at once.", Math.Min(crew, 6), 6),
            new Step("training", "TRAIN YOUR CREW", "Build the training ground: every member gains health and strength.", trained ? 1 : 0, 1),
            new Step("matchday", "SURVIVE YOUR FIRST MATCHDAY", "Matchday starts by itself. Rival raids hit your HQ, pub and fan route: get crew there before they arrive.", Math.Min(ActionCount(d, 1, "matchday"), 1), 1),
            new Step("hold", "HOLD 2 CORNERS", "Rivals come back for corners you leave empty. Put a member on GUARD or PATROL at each one you want to keep.", Math.Min(corners, 2), 2),
            new Step("repel", "REPEL 3 RAIDS", "Beat raiding crews before they wreck the target. Raids come every Matchday.", Math.Min(ActionCount(d, 1, "repel"), 3), 3),
            new Step("defence", "DEFEND HEADQUARTERS", "The rival firms make their big push on your HQ. Hold it to unlock Riverside.", d.HomeDefenceCompleted ? 1 : 0, 1)
        };
    }
    public static bool TryComplete(PlayerData d,out Mission completed)
    {
        completed=default;Ensure(d);if(d==null)return false;
        int finished=ContextMission(d);
        if(Completed(d,finished)||Steps(d,finished).Any(s=>!s.Complete))return false;
        completed=Get(finished);d.CompletedCampaignMissions.Add(finished);d.Money+=completed.reward;
        if(finished>1)
        {
            d.CitySupplies+=AwayStockDelivery;
            d.LastAwayStockMission=finished;
        }
        if(finished==d.CurrentLevel&&finished<MissionCount)d.CurrentLevel=finished+1;
        return true;
    }

    public static bool HomeCleared(PlayerData d)
    {
        Ensure(d);
        if(d==null)return false;
        return Completed(d,1)||d.CurrentLevel>1;
    }

    public static int JobFlavor(string destination)
    {
        if(string.Equals(destination,"Riverside",StringComparison.OrdinalIgnoreCase))return 1;
        if(string.Equals(destination,"North End",StringComparison.OrdinalIgnoreCase))return 2;
        if(string.Equals(destination,"East Docks",StringComparison.OrdinalIgnoreCase))return 3;
        if(string.Equals(destination,"Old Town",StringComparison.OrdinalIgnoreCase))return 4;
        return 0;
    }

    public static void JobCopy(string destination,CityOperationType type,out string title,out string body)
    {
        if(NewCityHooligan.JobCopy(type,out title,out body))return;   // WP9b: names that match the new-city places
        int flavor=JobFlavor(destination);
        switch(type)
        {
            case CityOperationType.ScoutDistrict:
                title=flavor switch{1=>"PROMENADE SCOUT",2=>"ESTATE SCOUT",3=>"WAREHOUSE SCOUT",4=>"CATHEDRAL LANE",_=>"CHURCH LOOKOUT"};
                body=flavor switch{
                    1=>"Walk the river edge, then the far wall, and clock the boats.",
                    2=>"Cross the estate yard and mark who is watching the arches.",
                    3=>"Check the warehouse mouth, then the far wall, before the crew commits.",
                    4=>"Move through cathedral lane and read the square.",
                    _=>"Walk the church yard, then the school wall, and mark the streets."};
                return;
            case CityOperationType.SupporterRally:
                title=flavor switch{1=>"RIVER PUB CHANT",2=>"SOCIAL CLUB",3=>"DOCK PUB",4=>"CROWN PUB",_=>"PUB MEET"};
                body=flavor switch{
                    1=>"Take the riverside bar and run three chants with the crew.",
                    2=>"Hold the social club and pull the north-end crowd in.",
                    3=>"Use the dock bar to keep the firms from splitting.",
                    4=>"Fill the Crown and chant until the square answers.",
                    _=>"Stand in the pub and chant until the room joins in."};
                return;
            case CityOperationType.GatherSupplies:
                title=flavor switch{1=>"BOATYARD STOCK",2=>"MARKET CUT",3=>"CONTAINER PICK",4=>"BACK MARKET",_=>"BARBER RUN"};
                body=flavor switch{
                    1=>"Pick up stock along the boatyard, one stop at a time.",
                    2=>"Work the market cut and carry the bags back.",
                    3=>"Clear four pickup points around the containers.",
                    4=>"Buy through the back market without lingering.",
                    _=>"Use the barber shop as the drop and pick up three loads."};
                return;
            case CityOperationType.CollectTickets:
                title=flavor switch{1=>"FERRY TICKETS",2=>"RAIL ARCH TICKETS",3=>"FERRY ROAD WINDOW",4=>"TOWN GATE TICKETS",_=>"STATION WINDOW"};
                body="Queue at the window, then walk the platform with the crew.";
                return;
            case CityOperationType.CommunityEvent:
                title=flavor switch{1=>"WATERFRONT GATHERING",2=>"NORTH END MEET",3=>"LOCK-GATE MEET",4=>"SQUARE GATHERING",_=>"DOLPHINARIUM MEET"};
                body=flavor switch{
                    1=>"Gather on the waterfront and hold the crowd for four beats.",
                    2=>"Meet the north-end locals in the open and keep them there.",
                    3=>"Pull a crowd at the lock gate before the vans roll.",
                    4=>"Take the square and make the gathering visible.",
                    _=>"Gather by the dolphinarium and work the crowd in the open."};
                return;
            case CityOperationType.ObservePolice:
                title=flavor switch{1=>"BRIDGE WATCH",2=>"PATROL SHADOW",3=>"DOCK POLICE WATCH",4=>"OLD WATCH",_=>"YARD WATCH"};
                body=flavor switch{
                    2=>"Stand across from the yard and track five patrol turns.",
                    _=>"Hold the open ground opposite the police building and watch the yard."};
                return;
            case CityOperationType.PrepareTransport:
                title=flavor switch{1=>"BOAT CREW",2=>"BUS CREW",3=>"CLEAR THE LANE",4=>"ESCAPE VANS",_=>"FIREHOUSE RUN"};
                body=flavor switch{
                    1=>"Walk the crew from the mooring to the departure point.",
                    2=>"Stage at the bus bay, then move to the departure mark.",
                    3=>"Clear the lane outside the firehouse, then move to departure.",
                    4=>"Check the escape vans and walk the departure route.",
                    _=>"Check the firehouse bay, then walk the departure point."};
                return;
            case CityOperationType.FirstAid:
                title=flavor switch{1=>"RIVERSIDE PATCH",2=>"ESTATE CLINIC",3=>"DOCK INFIRMARY",4=>"LANE CLINIC",_=>"HOSPITAL WARD"};
                body="Walk the crew into the hospital approach and patch whoever is hurt.";
                return;
            default:
                title=flavor switch{1=>"AWAY-END WARMUP",2=>"HEAVY GYM",3=>"YARD CIRCUIT",4=>"OLD STAND DRILL",_=>"GYM CIRCUIT"};
                body=flavor switch{
                    2=>"Four gym stations. Punch through each one.",
                    3=>"Run the yard circuit and hit every station.",
                    _=>"Three gym stations. The crew punches through each one."};
                return;
        }
    }

    public static string OperationTitle(CityOperationType type)
    {
        JobCopy("HOME",type,out string title,out _);
        return title;
    }
}
