using System.Collections.Generic;

namespace HooliganManager.NewCity
{
    /// <summary>
    /// The design list of gameplay points per area (City_Layout_Design.md sections 3 and 5,
    /// HOOLIGAN.md section 4). Gameplay code uses these constants; the new-city checks prove
    /// every id exists in its area scene with the right type.
    /// </summary>
    public static partial class CityPointIds
    {
        public readonly struct Spec
        {
            public readonly string Id; public readonly CityPointType Type; public readonly string Why;
            public Spec(string id, CityPointType type, string why) { Id = id; Type = type; Why = why; }
        }

        // A1 Market Street (Home)
        public const string A1_HQ = "A1.HQ", A1_TrainingYard = "A1.HQ.TrainingYard", A1_SupplyYard = "A1.HQ.SupplyYard",
            A1_CornerChurchStreet = "A1.Corner.ChurchStreet", A1_CornerAlbertRoad = "A1.Corner.AlbertRoad", A1_CornerMarketCross = "A1.Corner.MarketCross",
            A1_PubTheCrown = "A1.Pub.TheCrown",
            A1_ShopPatels = "A1.Shop.PatelsCornerShop", A1_ShopBakery = "A1.Shop.HarbourneBakery", A1_ShopSals = "A1.Shop.SalsPizza",
            A1_ShopGoldenFry = "A1.Shop.GoldenFry", A1_ShopCornerCafe = "A1.Shop.CornerCafe", A1_ShopLadbrook = "A1.Shop.Ladbrook", A1_ShopLaunderette = "A1.Shop.Launderette",
            A1_LaneNorth = "A1.Lane.North", A1_LaneEast = "A1.Lane.East", A1_LaneSouth = "A1.Lane.South",
            A1_PoliceBay = "A1.PoliceBay.HighStreet", A1_Landmark = "A1.Landmark.StMarysChurch",
            A1_RouteShoppers = "A1.Route.HighStreetShoppers", A1_RouteAlbert = "A1.Route.AlbertRoadShoppers", A1_RouteFans = "A1.Route.MatchdayFans",
            A1_CameraStart = "A1.CameraStart";

        // A2 Stadium Quarter (Matchday)
        public const string A2_Stadium = "A2.Landmark.Stadium", A2_GateNorth = "A2.Gate.North", A2_GateMain = "A2.Gate.Main", A2_GateEast = "A2.Gate.East",
            A2_TurnstileA = "A2.Turnstile.A", A2_TurnstileB = "A2.Turnstile.B", A2_FanZone = "A2.FanZone", A2_ShopGrill = "A2.Shop.MatchdayGrill",
            A2_PubFirm = "A2.Pub.TheFirmPub", A2_RaidHQRoute = "A2.Raid.HQRoute", A2_RaidPub = "A2.Raid.Pub", A2_RaidFanRoute = "A2.Raid.FanRoute",
            A2_GuardApproach = "A2.Guard.StadiumApproach",
            A2_BarrierFanZone = "A2.Barrier.FanZoneSplit", A2_BarrierStadiumRoad = "A2.Barrier.StadiumRoad", A2_BarrierAwayPen = "A2.Barrier.AwayPen",
            A2_PoliceBay1 = "A2.PoliceBay.1", A2_PoliceBay2 = "A2.PoliceBay.2", A2_PoliceBay3 = "A2.PoliceBay.3", A2_PoliceBay4 = "A2.PoliceBay.4",
            A2_HoldingMounted = "A2.Holding.MountedUnit",
            A2_LaneWestHome = "A2.Lane.WestHome", A2_LaneWestGate = "A2.Lane.WestGate", A2_LaneNorthAway = "A2.Lane.NorthAway", A2_LaneSouthDocks = "A2.Lane.SouthDocks",
            A2_RouteHomeMain = "A2.Route.HomeFansMainGate", A2_RouteHomeNorth = "A2.Route.HomeFansNorthGate", A2_RouteAway = "A2.Route.AwayFansEastGate", A2_RouteFanZone = "A2.Route.FanZoneLoop",
            A2_CameraStart = "A2.CameraStart";

        // A3 Civic Square (Police base)
        public const string A3_TownHall = "A3.Landmark.TownHall", A3_PoliceStation = "A3.PoliceStation", A3_Briefing = "A3.Briefing", A3_Custody = "A3.Custody",
            A3_Stable = "A3.Stable", A3_YardGate = "A3.Gate.Yard", A3_BusStation = "A3.BusStation", A3_Square = "A3.Square.Civic",
            A3_LaneNorth = "A3.Lane.North", A3_LaneEast = "A3.Lane.East", A3_LaneSouth = "A3.Lane.South",
            A3_RouteBus = "A3.Route.BusToSquare", A3_RouteSquare = "A3.Route.SquareLoop", A3_RouteProtest = "A3.Route.ProtestMarch",
            A3_CameraStart = "A3.CameraStart";
        public static string A3_PoliceBay(int n) => "A3.PoliceBay." + n;

        // A4 Railway Station Yard (Away arrival)
        public const string A4_ClockTower = "A4.Landmark.ClockTower", A4_Platform1 = "A4.Platform.1", A4_Platform2 = "A4.Platform.2",
            A4_Arrival = "A4.Arrival", A4_Extraction = "A4.Extraction", A4_LevelCrossing = "A4.LevelCrossing", A4_TaxiRank = "A4.TaxiRank",
            A4_ShopCafe = "A4.Shop.StationCafe", A4_Corner = "A4.Corner.CrossingCorner", A4_AwayEnd = "A4.AwayEnd.LevelCrossingRoute",
            A4_PoliceBay = "A4.PoliceBay.Forecourt",
            A4_LaneSouth = "A4.Lane.SouthStadium", A4_LaneWest = "A4.Lane.West", A4_LaneRival = "A4.Lane.RivalNorth",
            A4_RouteAway = "A4.Route.AwayFansToStadium", A4_RouteTaxi = "A4.Route.TaxiRank", A4_RouteCrossing = "A4.Route.CrossingPedestrians",
            A4_CameraStart = "A4.CameraStart";

        static Spec S(string id, CityPointType t, string why) => new Spec(id, t, why);

        public static IReadOnlyList<Spec> Expected(CityAreaId area)
        {
            switch (area)
            {
                case CityAreaId.A1_MarketStreet:
                    return new[]
                    {
                        S(A1_HQ, CityPointType.HQ, "Home: build HQ, recruit, defend HQ"),
                        S(A1_TrainingYard, CityPointType.Yard, "Home: training ground upgrade"),
                        S(A1_SupplyYard, CityPointType.Yard, "Home: supply yard upgrade"),
                        S(A1_CornerChurchStreet, CityPointType.Corner, "Home: take/hold corner 1"),
                        S(A1_CornerAlbertRoad, CityPointType.Corner, "Home: take/hold corner 2"),
                        S(A1_CornerMarketCross, CityPointType.Corner, "Home: take/hold corner 3"),
                        S(A1_PubTheCrown, CityPointType.Pub, "Firm local; Police pub fights"),
                        S(A1_ShopPatels, CityPointType.Shop, "High street business"),
                        S(A1_ShopBakery, CityPointType.Shop, "High street business"),
                        S(A1_ShopSals, CityPointType.Shop, "High street business"),
                        S(A1_ShopGoldenFry, CityPointType.Shop, "High street business"),
                        S(A1_ShopCornerCafe, CityPointType.Shop, "High street business"),
                        S(A1_ShopLadbrook, CityPointType.Shop, "High street business"),
                        S(A1_ShopLaunderette, CityPointType.Shop, "High street business"),
                        S(A1_LaneNorth, CityPointType.SpawnLane, "Rival retakes from North End"),
                        S(A1_LaneEast, CityPointType.SpawnLane, "Rival retakes from East Docks"),
                        S(A1_LaneSouth, CityPointType.SpawnLane, "Police arrive from Civic Square"),
                        S(A1_PoliceBay, CityPointType.PoliceBay, "Police city shift: patrol car stop"),
                        S(A1_Landmark, CityPointType.Landmark, "St Mary's church tower, seen from anywhere in A1"),
                        S(A1_RouteShoppers, CityPointType.CrowdRoute, "Shoppers along the High Street"),
                        S(A1_RouteAlbert, CityPointType.CrowdRoute, "Shoppers on Albert Road"),
                        S(A1_RouteFans, CityPointType.CrowdRoute, "Matchday fans leave for the stadium"),
                        S(A1_CameraStart, CityPointType.CameraStart, "Camera focus on arrival"),
                    };
                case CityAreaId.A2_StadiumQuarter:
                    return new[]
                    {
                        S(A2_Stadium, CityPointType.Landmark, "Riverside Stadium"),
                        S(A2_GateNorth, CityPointType.Gate, "Home end"),
                        S(A2_GateMain, CityPointType.Gate, "Main gate, fan zone"),
                        S(A2_GateEast, CityPointType.Gate, "Away end (penned approach)"),
                        S(A2_TurnstileA, CityPointType.Turnstile, "Away end turnstile A"),
                        S(A2_TurnstileB, CityPointType.Turnstile, "Away end turnstile B"),
                        S(A2_FanZone, CityPointType.FanZone, "Fan zone square"),
                        S(A2_ShopGrill, CityPointType.Shop, "Matchday Grill"),
                        S(A2_PubFirm, CityPointType.Pub, "The Firm Pub (home pub)"),
                        S(A2_RaidHQRoute, CityPointType.RaidTarget, "Matchday raid: HQ route"),
                        S(A2_RaidPub, CityPointType.RaidTarget, "Matchday raid: pub"),
                        S(A2_RaidFanRoute, CityPointType.RaidTarget, "Matchday raid: fan route"),
                        S(A2_GuardApproach, CityPointType.GuardPost, "Guard the stadium approach"),
                        S(A2_BarrierFanZone, CityPointType.BarrierLine, "Steel barriers: home/away split"),
                        S(A2_BarrierStadiumRoad, CityPointType.BarrierLine, "Steel barriers: Stadium Road"),
                        S(A2_BarrierAwayPen, CityPointType.BarrierLine, "Steel barriers: away pen"),
                        S(A2_PoliceBay1, CityPointType.PoliceBay, "Police van bay"),
                        S(A2_PoliceBay2, CityPointType.PoliceBay, "Police van bay"),
                        S(A2_PoliceBay3, CityPointType.PoliceBay, "Police van bay"),
                        S(A2_PoliceBay4, CityPointType.PoliceBay, "Police van bay"),
                        S(A2_HoldingMounted, CityPointType.Holding, "Mounted unit holding area"),
                        S(A2_LaneWestHome, CityPointType.SpawnLane, "Home fans from Market Street"),
                        S(A2_LaneWestGate, CityPointType.SpawnLane, "Home fans to the North Gate"),
                        S(A2_LaneNorthAway, CityPointType.SpawnLane, "Away fans from the station"),
                        S(A2_LaneSouthDocks, CityPointType.SpawnLane, "Raiders from East Docks"),
                        S(A2_RouteHomeMain, CityPointType.CrowdRoute, "Home fans to the Main Gate"),
                        S(A2_RouteHomeNorth, CityPointType.CrowdRoute, "Home fans past the pub to the North Gate"),
                        S(A2_RouteAway, CityPointType.CrowdRoute, "Away fans down Station Road to the East Gate"),
                        S(A2_RouteFanZone, CityPointType.CrowdRoute, "Fan zone milling loop"),
                        S(A2_CameraStart, CityPointType.CameraStart, "Camera focus on arrival"),
                    };
                case CityAreaId.A3_CivicSquare:
                {
                    var list = new List<Spec>
                    {
                        S(A3_TownHall, CityPointType.Landmark, "Town hall"),
                        S(A3_PoliceStation, CityPointType.PoliceStation, "Harbourne Police Station front"),
                        S(A3_Briefing, CityPointType.Briefing, "Shift start, station upgrades"),
                        S(A3_Custody, CityPointType.Custody, "Arrests are booked here"),
                        S(A3_Stable, CityPointType.Stable, "Stable block, 4 horses"),
                        S(A3_YardGate, CityPointType.Gate, "Station yard vehicle gate"),
                        S(A3_BusStation, CityPointType.BusStop, "Bus station"),
                        S(A3_Square, CityPointType.Square, "Civic square (protest/clash event later)"),
                        S(A3_LaneNorth, CityPointType.SpawnLane, "From Market Street"),
                        S(A3_LaneEast, CityPointType.SpawnLane, "From East Docks"),
                        S(A3_LaneSouth, CityPointType.SpawnLane, "From the Seafront"),
                        S(A3_RouteBus, CityPointType.CrowdRoute, "Bus passengers to the square"),
                        S(A3_RouteSquare, CityPointType.CrowdRoute, "Square loop"),
                        S(A3_RouteProtest, CityPointType.CrowdRoute, "Protest march into the square"),
                        S(A3_CameraStart, CityPointType.CameraStart, "Camera focus on arrival"),
                    };
                    for (int i = 1; i <= 6; i++) list.Add(S(A3_PoliceBay(i), CityPointType.PoliceBay, "Station yard van bay " + i));
                    return list;
                }
                case CityAreaId.A4_RailwayStationYard:
                    return new[]
                    {
                        S(A4_ClockTower, CityPointType.Landmark, "Station clock tower"),
                        S(A4_Platform1, CityPointType.Platform, "Platform 1 (at grade)"),
                        S(A4_Platform2, CityPointType.Platform, "Platform 2 (at grade)"),
                        S(A4_Arrival, CityPointType.Arrival, "Away arrival: train doors"),
                        S(A4_Extraction, CityPointType.Extraction, "Away extraction: station forecourt"),
                        S(A4_LevelCrossing, CityPointType.LevelCrossing, "Level crossing on Station Road"),
                        S(A4_TaxiRank, CityPointType.TaxiRank, "Taxi rank"),
                        S(A4_ShopCafe, CityPointType.Shop, "Station cafe"),
                        S(A4_Corner, CityPointType.Corner, "Away ch2: their corner"),
                        S(A4_AwayEnd, CityPointType.AwayEnd, "Away Matchday: level-crossing route (was BRIDGE ROUTE)"),
                        S(A4_PoliceBay, CityPointType.PoliceBay, "Police escort van"),
                        S(A4_LaneSouth, CityPointType.SpawnLane, "Station Road south to the stadium"),
                        S(A4_LaneWest, CityPointType.SpawnLane, "From Market Street"),
                        S(A4_LaneRival, CityPointType.SpawnLane, "Rival firm from across the tracks"),
                        S(A4_RouteAway, CityPointType.CrowdRoute, "Away fans: platform to Station Road"),
                        S(A4_RouteTaxi, CityPointType.CrowdRoute, "Forecourt to taxi rank"),
                        S(A4_RouteCrossing, CityPointType.CrowdRoute, "Pedestrians over the level crossing"),
                        S(A4_CameraStart, CityPointType.CameraStart, "Camera focus on arrival"),
                    };
                default: return RivalExpected(area);   // 24 Dec A5-A8 (CityPointIdsRivals.cs)
            }
        }

        /// <summary>Pairs that must be joined by a complete NavMesh path (checks: "reachable between key points").</summary>
        public static IReadOnlyList<(string from, string to)> ReachablePairs(CityAreaId area)
        {
            switch (area)
            {
                case CityAreaId.A1_MarketStreet:
                    return new[] { (A1_HQ, A1_CornerChurchStreet), (A1_HQ, A1_CornerAlbertRoad), (A1_HQ, A1_CornerMarketCross), (A1_HQ, A1_PubTheCrown),
                        (A1_LaneNorth, A1_CornerChurchStreet), (A1_LaneEast, A1_CornerAlbertRoad), (A1_LaneEast, A1_HQ), (A1_LaneSouth, A1_HQ),
                        (A1_HQ, A1_TrainingYard), (A1_HQ, A1_SupplyYard), (A1_HQ, A1_ShopLaunderette) };
                case CityAreaId.A2_StadiumQuarter:
                    return new[] { (A2_LaneWestHome, A2_GateMain), (A2_LaneWestGate, A2_GateNorth), (A2_LaneNorthAway, A2_GateEast), (A2_LaneSouthDocks, A2_RaidPub),
                        (A2_LaneSouthDocks, A2_RaidHQRoute), (A2_LaneSouthDocks, A2_RaidFanRoute), (A2_FanZone, A2_PubFirm), (A2_HoldingMounted, A2_GateEast),
                        (A2_PoliceBay1, A2_GuardApproach), (A2_GateEast, A2_TurnstileA) };
                case CityAreaId.A3_CivicSquare:
                    return new[] { (A3_LaneNorth, A3_PoliceStation), (A3_PoliceStation, A3_Custody), (A3_YardGate, A3_Custody), (A3_YardGate, A3_PoliceBay(1)),
                        (A3_Stable, A3_Square), (A3_BusStation, A3_Square), (A3_LaneEast, A3_Square), (A3_LaneSouth, A3_Briefing) };
                case CityAreaId.A4_RailwayStationYard:
                    return new[] { (A4_Arrival, A4_Extraction), (A4_Arrival, A4_LaneSouth), (A4_Platform2, A4_Platform1), (A4_LaneRival, A4_Corner),
                        (A4_LaneRival, A4_Extraction), (A4_Extraction, A4_TaxiRank), (A4_LaneWest, A4_Extraction), (A4_LevelCrossing, A4_AwayEnd) };
                default: return RivalPairs(area);
            }
        }
    }
}


namespace HooliganManager.NewCity
{
    /// <summary>
    /// 24 Dec: gameplay points for the four later areas (City_Layout_Design.md step 7, order A6, A7, A8, A5).
    /// Authored by NewCityLayoutsRivals.cs. The areas are greyboxed from the kit; gameplay for them comes later
    /// (Away ch3-ch5, Seafront chapter, later Police shifts), so the points cover corners, pubs, arrival/extraction,
    /// police bays, spawn lanes and crowd routes.
    /// </summary>
    public static partial class CityPointIds
    {
        // A6 North End (rival): poorer terraces, estate blocks, tower block landmark
        public const string A6_TowerBlock = "A6.Landmark.TowerBlock", A6_PubNorthEnd = "A6.Pub.NorthEndArms",
            A6_CornerEstateYard = "A6.Corner.EstateYard", A6_CornerRecGround = "A6.Corner.RecGround", A6_CornerBramley = "A6.Corner.BramleyShops",
            A6_ShopCorner = "A6.Shop.BramleyCornerShop", A6_Arrival = "A6.Arrival", A6_Extraction = "A6.Extraction",
            A6_PoliceBayEstate = "A6.PoliceBay.EstateRoad", A6_PoliceBayStation = "A6.PoliceBay.StationRoad",
            A6_LaneSouth = "A6.Lane.SouthStadium", A6_LaneRival = "A6.Lane.RivalNorth", A6_LaneEast = "A6.Lane.East",
            A6_RouteLocals = "A6.Route.LocalsToPub", A6_RouteEstate = "A6.Route.EstateLoop", A6_CameraStart = "A6.CameraStart";

        // A7 East Docks (rival): dock basin, quay cranes, warehouses, containers, rail sidings
        public const string A7_Cranes = "A7.Landmark.Cranes", A7_PubDocks = "A7.Pub.DockersRest",
            A7_CornerCraneQuay = "A7.Corner.CraneQuay", A7_CornerContainerYard = "A7.Corner.ContainerYard",
            A7_Arrival = "A7.Arrival", A7_Extraction = "A7.Extraction",
            A7_PoliceBayQuay = "A7.PoliceBay.QuayRoad", A7_PoliceBayDockGate = "A7.PoliceBay.DockGate",
            A7_LaneRival = "A7.Lane.RivalEast", A7_LaneSouthWest = "A7.Lane.SouthWest", A7_LaneNorth = "A7.Lane.North",
            A7_RouteDockers = "A7.Route.DockersToPub", A7_RouteQuay = "A7.Route.QuayWalk", A7_CameraStart = "A7.CameraStart";
        // container-yard entrances (Hooligan L9: split the crew over three gates)
        public const string A7_GateBonded = "A7.Gate.BondedStreet", A7_GateStadiumRoad = "A7.Gate.StadiumRoad", A7_GateDockGate = "A7.Gate.DockGate";

        // A8 Old Town (rival): cobbled lanes, church square, market cross, the Shambles alley
        public const string A8_Church = "A8.Landmark.StMarksChurch", A8_Square = "A8.Square.ChurchSquare",
            A8_CornerMarketCross = "A8.Corner.MarketCross", A8_CornerShambles = "A8.Corner.Shambles", A8_CornerChurchLane = "A8.Corner.ChurchLane",
            A8_Arrival = "A8.Arrival", A8_Extraction = "A8.Extraction",
            A8_PoliceBayWestgate = "A8.PoliceBay.Westgate", A8_PoliceBaySouthgate = "A8.PoliceBay.Southgate",
            A8_LaneEast = "A8.Lane.East", A8_LaneRival = "A8.Lane.RivalWest", A8_LaneNorth = "A8.Lane.North",
            A8_RouteSquare = "A8.Route.ChurchSquareLoop", A8_RouteWestgate = "A8.Route.Westgate", A8_CameraStart = "A8.CameraStart";

        // A5 Seafront: promenade, sunken beach, big wheel, arcades, beach bars
        public const string A5_BigWheel = "A5.Landmark.BigWheel", A5_PubBeachBar = "A5.Pub.BeachBar",
            A5_CornerPromenade = "A5.Corner.Promenade", A5_CornerArcade = "A5.Corner.Arcade", A5_CornerBeach = "A5.Corner.Beach",
            A5_ShopChippy = "A5.Shop.Chippy", A5_Arrival = "A5.Arrival", A5_Extraction = "A5.Extraction",
            A5_PoliceBayParade = "A5.PoliceBay.MarineParade", A5_PoliceBayWheel = "A5.PoliceBay.Wheel",
            A5_LaneEast = "A5.Lane.EastDocks", A5_LaneWest = "A5.Lane.West",
            A5_RoutePromenade = "A5.Route.Promenade", A5_RouteParade = "A5.Route.MarineParade", A5_CameraStart = "A5.CameraStart";
        public const string A5_RouteRun = "A5.Route.RunToExtraction";   // Hooligan L11: arcade to the Brunel Street extraction

        static IReadOnlyList<Spec> RivalExpected(CityAreaId area)
        {
            switch (area)
            {
                case CityAreaId.A6_NorthEnd:
                    return new[]
                    {
                        S(A6_TowerBlock, CityPointType.Landmark, "Tower block (12 storeys)"),
                        S(A6_PubNorthEnd, CityPointType.Pub, "Their firm pub; Police raid target later"),
                        S(A6_CornerEstateYard, CityPointType.Corner, "Away ch3: their corner 1 (estate yard)"),
                        S(A6_CornerRecGround, CityPointType.Corner, "Away ch3: their corner 2 (rec ground)"),
                        S(A6_CornerBramley, CityPointType.Corner, "Away ch3: their corner 3 (Bramley Street shops)"),
                        S(A6_ShopCorner, CityPointType.Shop, "Corner shop"),
                        S(A6_Arrival, CityPointType.Arrival, "Away arrival from the stadium"),
                        S(A6_Extraction, CityPointType.Extraction, "Away extraction: Station Road south"),
                        S(A6_PoliceBayEstate, CityPointType.PoliceBay, "Heavy police: Estate Road vans"),
                        S(A6_PoliceBayStation, CityPointType.PoliceBay, "Heavy police: Station Road vans"),
                        S(A6_LaneSouth, CityPointType.SpawnLane, "Stadium Road from the Stadium Quarter"),
                        S(A6_LaneRival, CityPointType.SpawnLane, "Their firm from the north"),
                        S(A6_LaneEast, CityPointType.SpawnLane, "Station Road north"),
                        S(A6_RouteLocals, CityPointType.CrowdRoute, "Locals to the pub"),
                        S(A6_RouteEstate, CityPointType.CrowdRoute, "Estate yard loop"),
                        S(A6_CameraStart, CityPointType.CameraStart, "Camera focus on arrival"),
                    };
                case CityAreaId.A7_EastDocks:
                    return new[]
                    {
                        S(A7_Cranes, CityPointType.Landmark, "Quay cranes"),
                        S(A7_PubDocks, CityPointType.Pub, "Their firm pub (dock pub)"),
                        S(A7_CornerCraneQuay, CityPointType.Corner, "Away ch4: split corner 1 (crane quay)"),
                        S(A7_CornerContainerYard, CityPointType.Corner, "Away ch4: split corner 2 (container yard)"),
                        S(A7_Arrival, CityPointType.Arrival, "Away arrival from the station (Bonded Street)"),
                        S(A7_Extraction, CityPointType.Extraction, "Away extraction: Stadium Road north"),
                        S(A7_PoliceBayQuay, CityPointType.PoliceBay, "Quay Road vans"),
                        S(A7_PoliceBayDockGate, CityPointType.PoliceBay, "Dock Gate Road vans"),
                        S(A7_LaneRival, CityPointType.SpawnLane, "Their firm along Quay Road"),
                        S(A7_LaneSouthWest, CityPointType.SpawnLane, "Dock Gate Road from the Seafront"),
                        S(A7_LaneNorth, CityPointType.SpawnLane, "Terrace Road from the Stadium Quarter"),
                        S(A7_RouteDockers, CityPointType.CrowdRoute, "Dockers to the pub"),
                        S(A7_RouteQuay, CityPointType.CrowdRoute, "Quay walk"),
                        S(A7_CameraStart, CityPointType.CameraStart, "Camera focus on arrival"),
                        S(A7_GateBonded, CityPointType.Gate, "Container yard gate (Bonded Street)"),
                        S(A7_GateStadiumRoad, CityPointType.Gate, "Container yard gap (Stadium Road)"),
                        S(A7_GateDockGate, CityPointType.Gate, "Container yard gate (Dock Gate Road gatehouse)"),
                    };
                case CityAreaId.A8_OldTown:
                    return new[]
                    {
                        S(A8_Church, CityPointType.Landmark, "St Mark's church spire"),
                        S(A8_Square, CityPointType.Square, "Church square"),
                        S(A8_CornerMarketCross, CityPointType.Corner, "Away ch5: their corner 1 (market cross)"),
                        S(A8_CornerShambles, CityPointType.Corner, "Away ch5: their corner 2 (the Shambles)"),
                        S(A8_CornerChurchLane, CityPointType.Corner, "Away ch5: their corner 3 (Church Lane)"),
                        S(A8_Arrival, CityPointType.Arrival, "Away arrival from Market Street (Southgate)"),
                        S(A8_Extraction, CityPointType.Extraction, "Away extraction: Mill Lane east"),
                        S(A8_PoliceBayWestgate, CityPointType.PoliceBay, "Westgate vans"),
                        S(A8_PoliceBaySouthgate, CityPointType.PoliceBay, "Southgate vans"),
                        S(A8_LaneEast, CityPointType.SpawnLane, "Westgate from Market Street"),
                        S(A8_LaneRival, CityPointType.SpawnLane, "Their firm from the west"),
                        S(A8_LaneNorth, CityPointType.SpawnLane, "Friar Street north"),
                        S(A8_RouteSquare, CityPointType.CrowdRoute, "Church square loop"),
                        S(A8_RouteWestgate, CityPointType.CrowdRoute, "Westgate through route"),
                        S(A8_CameraStart, CityPointType.CameraStart, "Camera focus on arrival"),
                    };
                case CityAreaId.A5_Seafront:
                    return new[]
                    {
                        S(A5_BigWheel, CityPointType.Landmark, "Big wheel"),
                        S(A5_PubBeachBar, CityPointType.Pub, "Beach bar (drunk groups, weekend shift)"),
                        S(A5_CornerPromenade, CityPointType.Corner, "Derby day: promenade fight"),
                        S(A5_CornerArcade, CityPointType.Corner, "Arcade corner"),
                        S(A5_CornerBeach, CityPointType.Corner, "Beach disorder"),
                        S(A5_ShopChippy, CityPointType.Shop, "Fish and chips"),
                        S(A5_Arrival, CityPointType.Arrival, "Arrival from the station (Station Road)"),
                        S(A5_Extraction, CityPointType.Extraction, "Extraction: Brunel Street to the station"),
                        S(A5_PoliceBayParade, CityPointType.PoliceBay, "Marine Parade vans"),
                        S(A5_PoliceBayWheel, CityPointType.PoliceBay, "Promenade vans by the wheel"),
                        S(A5_LaneEast, CityPointType.SpawnLane, "Harbour Road from East Docks"),
                        S(A5_LaneWest, CityPointType.SpawnLane, "Marine Parade west"),
                        S(A5_RoutePromenade, CityPointType.CrowdRoute, "Promenade stroll"),
                        S(A5_RouteParade, CityPointType.CrowdRoute, "Marine Parade shoppers"),
                        S(A5_CameraStart, CityPointType.CameraStart, "Camera focus on arrival"),
                        S(A5_RouteRun, CityPointType.CrowdRoute, "Run from the arcade to the extraction"),
                    };
                default: return new Spec[0];
            }
        }

        static IReadOnlyList<(string from, string to)> RivalPairs(CityAreaId area)
        {
            switch (area)
            {
                case CityAreaId.A6_NorthEnd:
                    return new[] { (A6_Arrival, A6_CornerEstateYard), (A6_Arrival, A6_PubNorthEnd), (A6_Arrival, A6_CornerRecGround), (A6_LaneRival, A6_CornerBramley),
                        (A6_CornerEstateYard, A6_Extraction), (A6_LaneEast, A6_PubNorthEnd) };
                case CityAreaId.A7_EastDocks:
                    return new[] { (A7_Arrival, A7_CornerContainerYard), (A7_Arrival, A7_CornerCraneQuay), (A7_CornerContainerYard, A7_CornerCraneQuay),
                        (A7_LaneRival, A7_PubDocks), (A7_Arrival, A7_Extraction), (A7_LaneSouthWest, A7_CornerContainerYard) };
                case CityAreaId.A8_OldTown:
                    return new[] { (A8_Arrival, A8_CornerMarketCross), (A8_Arrival, A8_CornerShambles), (A8_Arrival, A8_CornerChurchLane),
                        (A8_LaneRival, A8_Square), (A8_CornerShambles, A8_Extraction), (A8_LaneNorth, A8_CornerMarketCross) };
                case CityAreaId.A5_Seafront:
                    return new[] { (A5_Arrival, A5_CornerPromenade), (A5_Arrival, A5_CornerBeach), (A5_CornerBeach, A5_CornerArcade),
                        (A5_LaneEast, A5_PubBeachBar), (A5_LaneWest, A5_CornerPromenade), (A5_Extraction, A5_CornerArcade) };
                default: return new (string, string)[0];
            }
        }
    }
}
