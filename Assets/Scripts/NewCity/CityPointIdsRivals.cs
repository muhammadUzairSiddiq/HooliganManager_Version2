using System.Collections.Generic;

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
