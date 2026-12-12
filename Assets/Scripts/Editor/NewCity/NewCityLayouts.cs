#if UNITY_EDITOR
using HooliganManager.NewCity;
using UnityEngine;
using static HooliganManager.NewCity.CityPointIds;
using GB = HooliganManager.NewCity.EditorTools.GreyboxMaterials;
using P = HooliganManager.NewCity.CityPointType;

namespace HooliganManager.NewCity.EditorTools
{
    /// <summary>
    /// Authored greybox layouts for A1-A4 (City_Layout_Design.md sections 3-5). Area space: X east,
    /// Z north, centred on the origin. Camera looks north-east, so landmarks sit north/east and the
    /// named facades the player must read (shops, HQ, pubs, gates, station, police station) face
    /// south or west. Streets 10-14 m between kerbs, 3 m pavements, junctions 58-73 m apart.
    /// </summary>
    public static class NewCityLayouts
    {
        static Vector2 V(float x, float z) => new Vector2(x, z);
        const float S2 = 2 * Greybox.Storey + .4f, S3 = 3 * Greybox.Storey + .4f, Shop3 = Greybox.ShopStorey + 2 * Greybox.Storey;

        public static Rect Ground(CityAreaId id)
        {
            var size = CityAreaCatalog.Get(id).Size;
            return new Rect(-size.x * .5f, -size.y * .5f, size.x, size.y);
        }

        public static string CameraStartId(CityAreaId id)
        {
            switch (id)
            {
                case CityAreaId.A1_MarketStreet: return A1_CameraStart;
                case CityAreaId.A2_StadiumQuarter: return A2_CameraStart;
                case CityAreaId.A3_CivicSquare: return A3_CameraStart;
                case CityAreaId.A4_RailwayStationYard: return A4_CameraStart;
                default: return "";
            }
        }

        public static void Build(CityAreaId id, Greybox g)
        {
            g.Ground(Ground(id));
            switch (id)
            {
                case CityAreaId.A1_MarketStreet: MarketStreet(g); break;
                case CityAreaId.A2_StadiumQuarter: StadiumQuarter(g); break;
                case CityAreaId.A3_CivicSquare: CivicSquare(g); break;
                case CityAreaId.A4_RailwayStationYard: RailwayStationYard(g); break;
                default: throw new System.ArgumentException("No greybox layout for " + id);
            }
        }

        // =====================================================================================
        // A1 MARKET STREET (Home) 240 x 200. Ground x -120..120, z -100..100.
        // Streets: High Street z=0 (14 m), Mill Lane z=62 (10 m), Victoria Street z=-58 (12 m),
        // Church Street x=-62, Market Street x=5 (z -58..62), Albert Road x=70 (12 m each).
        // =====================================================================================
        static void MarketStreet(Greybox g)
        {
            g.Road("High Street", -120, 0, 120, 0, 14);
            g.Road("Mill Lane", -120, 62, 120, 62, 10);
            g.Road("Victoria Street", -120, -58, 120, -58, 12);
            g.Road("Church Street", -62, -100, -62, 100, 12);
            g.Road("Market Street", 5, -58, 5, 62, 12);
            g.Road("Albert Road", 70, -100, 70, 100, 12);

            // West column (x -120..-71) and east column (x 79..120): closed edge blocks.
            g.PerimeterBlock("W1", -120, 70, -71, 100);
            g.PerimeterBlock("W2", -120, 10, -71, 54);
            g.PerimeterBlock("W3", -120, -49, -71, -10);
            g.PerimeterBlock("W4", -120, -100, -71, -67);
            g.PerimeterBlock("E1", 79, 70, 120, 100);
            g.PerimeterBlock("E2", 79, 10, 120, 54);
            g.PerimeterBlock("E3", 79, -49, 120, -10);
            g.PerimeterBlock("E4", 79, -100, 120, -67);
            g.PerimeterBlock("S", -53, -100, 61, -67);

            // North band: St Mary's church (landmark, far side) and terraces.
            g.Zone("Churchyard", -53, 70, -18, 100, GB.Grass, .05f);
            g.Building("St Mary's nave", -48, 78, -24, 92, 13f, GB.Church, "ST MARY'S CHURCH");
            g.Building("St Mary's tower", -53, 74, -45, 82, 34f, GB.Church);
            g.Row("N1 S", -16, 70, 61, 79, 3);
            g.Row("N1 N", -53, 91, -16, 100, 2);
            g.Row("N1 N2", -16, 91, 61, 100, 2);

            // Upper mid-west (x -53..-4, z 10..54): shops face south onto High Street.
            g.Building("Patel's Corner Shop", -53, 10, -45, 22, Shop3, GB.Shop, "PATEL'S");
            g.Building("Harbourne Bakery", -45, 10, -38, 22, Shop3 - .4f, GB.Shop, "BAKERY");
            g.Building("Sal's Pizza", -38, 10, -31, 22, Shop3 + .3f, GB.Shop, "SAL'S PIZZA");
            g.Building("Launderette", -31, 10, -24, 22, Shop3, GB.Shop, "LAUNDERETTE");
            g.Row("UMW S", -24, 10, -4, 19, 3);
            g.Row("UMW W", -53, 22, -44, 45, 3);
            g.Row("UMW E", -13, 19, -4, 45, 2);
            g.Row("UMW N", -53, 45, -4, 54, 2);

            // Upper mid-east (x 14..61, z 10..54): The Crown on the Market Cross corner, more shops.
            g.Building("The Crown", 14, 10, 30, 24, 8.6f, GB.Pub, "THE CROWN");
            g.Zone("Crown beer garden", 30, 10, 38, 22, GB.Grass, .05f);
            g.Fence("Beer garden S", 30, 10.2f, 38, 10.2f, 1f);
            g.Building("The Golden Fry", 38, 10, 45, 22, Shop3, GB.Shop, "GOLDEN FRY");
            g.Building("Corner Cafe", 45, 10, 52, 22, Shop3 - .3f, GB.Shop, "CORNER CAFE");
            g.Building("Ladbrook", 52, 10, 61, 22, Shop3 + .2f, GB.Shop, "LADBROOK");
            g.Row("UME W", 14, 24, 23, 45, 3);
            g.Row("UME E", 52, 22, 61, 45, 2);
            g.Row("UME N", 14, 45, 61, 54, 2);

            // Lower mid-west (x -53..-4, z -49..-10): Firm HQ faces Victoria Street, yards behind.
            g.Row("LMW N", -53, -19, -15, -10, 2);
            g.Zone("Market Cross square", -15, -25, -4, -10, GB.Plaza, .05f);
            g.Prop("Market cross", -9.5f, -19.5f, new Vector3(2.2f, 7.5f, 2.2f), GB.Church);
            g.Building("Firm HQ (Riverside Supporters Club)", -46, -49, -16, -37, 7.2f, GB.HQ, "FIRM HQ");
            g.Zone("Training yard", -50, -35, -32, -21, GB.Yard, .05f, true);
            g.Zone("Supply yard", -31, -35, -16, -21, GB.Yard, .05f, true);
            g.Fence("Yard wall W", -52, -36, -52, -21, 2f);
            g.Row("LMW S2", -15, -49, -4, -40, 3);
            g.Row("LMW E", -13, -38, -4, -27, 2);

            // Lower mid-east (x 14..61, z -49..-10).
            g.PerimeterBlock("LME", 14, -49, 61, -10);

            // ---- gameplay points
            g.Point(A1_HQ, P.HQ, "FIRM HQ", -31, -51, 6f, Vector3.zero, 0, A1_TrainingYard, A1_SupplyYard);
            g.Point(A1_TrainingYard, P.Yard, "Training yard", -41, -28, 6f, new Vector3(17, 0, 13));
            g.Point(A1_SupplyYard, P.Yard, "Supply yard", -23.5f, -28, 6f, new Vector3(14, 0, 13));
            g.Point(A1_CornerChurchStreet, P.Corner, "CHURCH STREET corner", -54.5f, 55.5f, 5f);
            g.Point(A1_CornerAlbertRoad, P.Corner, "ALBERT ROAD corner", 62.5f, -50.5f, 5f);
            g.Point(A1_CornerMarketCross, P.Corner, "MARKET CROSS corner", -8f, -14f, 5f);
            g.Point(A1_PubTheCrown, P.Pub, "The Crown", 12.5f, 8.5f, 4f);
            g.Point(A1_ShopPatels, P.Shop, "Patel's Corner Shop", -49, 8.5f, 2.5f);
            g.Point(A1_ShopBakery, P.Shop, "Harbourne Bakery", -41.5f, 8.5f, 2.5f);
            g.Point(A1_ShopSals, P.Shop, "Sal's Pizza", -34.5f, 8.5f, 2.5f);
            g.Point(A1_ShopLaunderette, P.Shop, "Launderette", -27.5f, 8.5f, 2.5f);
            g.Point(A1_ShopGoldenFry, P.Shop, "The Golden Fry", 41.5f, 8.5f, 2.5f);
            g.Point(A1_ShopCornerCafe, P.Shop, "Corner Cafe", 48.5f, 8.5f, 2.5f);
            g.Point(A1_ShopLadbrook, P.Shop, "Ladbrook", 56.5f, 8.5f, 2.5f);
            g.Point(A1_LaneNorth, P.SpawnLane, "From NORTH END", -62, 95, 6f);
            g.Point(A1_LaneEast, P.SpawnLane, "From EAST DOCKS", 115, 0, 6f);
            g.Point(A1_LaneSouth, P.SpawnLane, "From CIVIC SQUARE", 70, -95, 6f);
            g.Point(A1_PoliceBay, P.PoliceBay, "Police car stop", -20, 4.6f, 3f, new Vector3(8, 0, 2.6f));
            g.Point(A1_Landmark, P.Landmark, "St Mary's", -49, 71.5f, 5f);
            g.Point(A1_CameraStart, P.CameraStart, "Camera start", -10, -22, 2f);

            g.Route(A1_RouteShoppers, "High Street shoppers", true,
                new[] { V(-55, 8.5f), V(60, 8.5f), V(60, -8.5f), V(-55, -8.5f) });
            g.Route(A1_RouteAlbert, "Albert Road shoppers", true,
                new[] { V(62.5f, 50), V(62.5f, -44), V(77.5f, -44), V(77.5f, 50) });
            g.Route(A1_RouteFans, "Matchday fans to the stadium", false,
                new[] { V(-31, -52), V(-10, -55), V(4, -50), V(5, -8), V(20, -3), V(115, -3) }, A1_HQ, A1_LaneEast);
        }

        // =====================================================================================
        // A2 STADIUM QUARTER (Matchday) 260 x 240. Ground x -130..130, z -120..120.
        // Riverside Road z=-20 (14 m), Dock Street z=-80 (12 m), Gate Street z=57 (10 m, west),
        // Stadium Road x=-58 (12 m), Terrace Road x=20 (10 m, south), Station Road x=100 (12 m).
        // Riverside Stadium x -42..82, z 22..112 (far side). Visible faces are south and west, so
        // the North Gate (home end, by The Firm Pub) is on the west face, Main and East Gates on
        // the south face; the East Gate (away end) has a fenced pen from Station Road.
        // =====================================================================================
        static void StadiumQuarter(Greybox g)
        {
            g.Road("Riverside Road", -130, -20, 130, -20, 14);
            g.Road("Dock Street", -130, -80, 130, -80, 12);
            g.Road("Gate Street", -130, 57, -52, 57, 10);
            g.Road("Stadium Road", -58, -120, -58, 120, 12);
            g.Road("Terrace Road", 20, -120, 20, -27, 10);
            g.Road("Station Road", 100, -120, 100, 120, 12);

            var d = g.Dress;   // WP7 dressing (null = plain greybox)
            if (d != null) d.ShopRows.UnionWith(new[] { "WM S", "SM2 W", "SM3 W", "East edge", "Pub row S" });

            // Riverside Stadium: four stands round the pitch, floodlights at the corners.
            g.Zone("Stadium apron", -49, 15, 91, 120, GB.Plaza, .03f);
            var stands = new[]
            {
                g.Building("Main Stand (south)", -42, 22, 82, 38, 16f, GB.Stadium, "RIVERSIDE STADIUM"),
                g.Building("North Stand", -42, 96, 82, 112, 20f, GB.Stadium),
                g.Building("West Stand (home end)", -42, 38, -26, 96, 16f, GB.Stadium),
                g.Building("East Stand (away end)", 66, 38, 82, 96, 16f, GB.Stadium),
            };
            g.Zone("Pitch", -26, 38, 66, 96, GB.Grass, .05f);
            var floodlights = new[] { V(-46, 18), V(86, 18), V(-46, 116), V(86, 116) };
            foreach (var c in floodlights)
            {
                var mast = g.Building("Floodlight", c.x - 1, c.y - 1, c.x + 1, c.y + 1, 36f, GB.Industrial);
                if (d != null)
                {
                    Greybox.StripVisual(mast);
                    if (d.HasStadiumKit) d.KitFloodlight(new Vector3(c.x, 0, c.y), new Vector3(20, 0, 67));
                    else d.Floodlight(new Vector3(c.x, 0, c.y), new Vector3(20, 0, 67), 36f);
                }
            }
            if (d != null && d.HasStadiumKit)
            {
                // WP4b Riverside Stadium kit on the same outline; depth scaled 24 -> 16 m so the greybox
                // stand colliders and the pitch keep their size
                foreach (var s in stands) Greybox.StripVisual(s);
                d.KitStands(Rect.MinMaxRect(-42, 22, 82, 112), 16f);
                d.StadiumPiece("Gate_Main", new Vector3(10, 0, 17), 0, Vector3.one);
                d.StadiumPiece("Gate_East", new Vector3(65, 0, 17.5f), 0, Vector3.one);
                d.StadiumPiece("Gate_North", new Vector3(-46.5f, 0, 89), 90, Vector3.one);
                d.Sign("RIVERSIDE STADIUM", new Vector3(20, 14.2f, 21.85f), 0, 2.2f, Color.white, Vector2.zero, null);
                d.Sign("MAIN GATE", new Vector3(20, 7.5f, 14.45f), 0, .8f, Color.white, Vector2.zero, null);
                d.Sign("EAST GATE", new Vector3(70, 4.9f, 16.3f), 0, .6f, Color.white, Vector2.zero, null);
                d.Sign("NORTH GATE", new Vector3(-47.7f, 4.9f, 84), 90, .6f, Color.white, Vector2.zero, null);
                foreach (var x in new[] { -2f, 42f }) d.KitCrest(new Vector3(x, 12.45f, 22), 0);
                d.KitCrest(new Vector3(-42, 12.45f, 60), 90);
                foreach (var x in new[] { -30f, -18f, 40f, 52f }) d.KitBanner(new Vector3(x, 4.9f, 22), 0);
                foreach (var z in new[] { 46f, 58f, 70f }) d.KitBanner(new Vector3(-42, 4.9f, z), 90);
                d.KitFence(new Vector3(90, 0, 119.5f), new Vector3(-48, 0, 119.5f));
                d.KitFence(new Vector3(90.5f, 0, 60), new Vector3(90.5f, 0, 118));
            }
            else if (d != null)
            {
                // greybox-plus stadium: same collider footprints, visual stands with rakes, roofs, banners
                foreach (var s in stands) Greybox.StripVisual(s);
                d.Stand("Main Stand", Rect.MinMaxRect(-42, 22, 82, 38), 16f, Facing.North);
                d.Stand("North Stand", Rect.MinMaxRect(-42, 96, 82, 112), 20f, Facing.South);
                d.Stand("West Stand (home end)", Rect.MinMaxRect(-42, 38, -26, 96), 16f, Facing.East);
                d.Stand("East Stand (away end)", Rect.MinMaxRect(66, 38, 82, 96), 16f, Facing.West);
                var red = d.Own("M_Stadium_Red", new Color(.70f, .08f, .09f), .3f);
                d.Sign("RIVERSIDE STADIUM", new Vector3(20, 11.6f, 21.4f), 0, 2.4f, Color.white, new Vector2(44f, 3.4f), red);
                d.Banners(new Vector3(-40, 0, 21.55f), new Vector3(-4, 0, 21.55f), 12f, 9f, 0);
                d.Banners(new Vector3(44, 0, 21.55f), new Vector3(64, 0, 21.55f), 10f, 9f, 0);
                d.Banners(new Vector3(-42.55f, 0, 40), new Vector3(-42.55f, 0, 78), 12.5f, 9f, 90);
                d.Sign("MAIN GATE", new Vector3(20, 7.4f, 19.85f), 0, .8f, Color.white, Vector2.zero, null);
                d.Sign("EAST GATE - AWAY", new Vector3(70, 7.4f, 19.85f), 0, .7f, Color.white, Vector2.zero, null);
                d.Sign("NORTH GATE", new Vector3(-44.15f, 7.4f, 84), 90, .8f, Color.white, Vector2.zero, null);
            }
            GatePillars(g, "North Gate", -42, 84, true);
            GatePillars(g, "Main Gate", 20, 22, false);
            GatePillars(g, "East Gate", 70, 22, false);

            // Away pen: fenced corridor from Station Road to the East Gate turnstiles.
            g.Fence("Away pen south", 58, 8, 94, 8, 1.4f);
            g.Fence("Away pen west", 58, 8, 58, 22, 1.4f);
            g.Fence("East concourse closed", 82, 22, 94, 22, 1.4f);
            g.Zone("Away pen", 58.2f, 8.2f, 94, 22, GB.Yard, .04f);

            // Fan zone square in front of the Main Gate, Matchday Grill and stalls.
            g.Zone("Fan zone", -20, -10, 56, 18, GB.Plaza, .05f, true);
            g.Prop("Matchday Grill", 0, 5, new Vector3(5, 3, 3), GB.Shop);
            g.Prop("Stall", 32, -1, new Vector3(3, 2.6f, 2.2f), GB.Shop);
            g.Prop("Stall", 46, -1, new Vector3(3, 2.6f, 2.2f), GB.Shop);
            g.Zone("Mounted unit holding", -48, -8, -24, 14, GB.Grass, .05f);

            // West of Stadium Road: The Firm Pub on the corner opposite the North Gate.
            var pub = g.Building("The Firm Pub", -86, 65, -67, 84, 8.8f, GB.Pub, "THE FIRM PUB");
            if (d != null) { Greybox.StripVisual(pub); d.FirmPub(-87f, 65f); }
            g.Row("Pub row S", -130, 65, -88, 74, 3);
            g.Row("Pub row E", -76, 86, -67, 111, 2);
            g.Row("Edge N", -130, 111, -67, 120, 3);
            g.Row("Edge W", -130, 74, -121, 111, 3);
            g.PerimeterBlock("WM", -130, -10, -67, 49);

            // South of Riverside Road: police lay-by, terraces to Dock Street, edge rows.
            g.Zone("Police lay-by", -49, -33, 12, -27, GB.Asphalt, .03f);
            g.PerimeterBlock("SM1", -130, -71, -67, -30);
            g.PerimeterBlock("SM2", -49, -71, 12, -33);
            g.PerimeterBlock("SM3", 28, -71, 91, -30);
            g.PerimeterBlock("SM4", 109, -71, 130, -30);
            g.PerimeterBlock("SS1", -130, -120, -67, -89);
            g.PerimeterBlock("SS2", -49, -120, 12, -89);
            g.PerimeterBlock("SS3", 28, -120, 91, -89);
            g.PerimeterBlock("SS4", 109, -120, 130, -89);
            g.Row("East edge", 109, -10, 118, 120, 3);
            g.Row("East edge back", 121, -10, 130, 120, 2);

            // ---- gameplay points
            g.Point(A2_Stadium, P.Landmark, "Riverside Stadium", 20, 40, 8f);
            g.Point(A2_GateNorth, P.Gate, "NORTH GATE (home end)", -45, 84, 4f);
            g.Point(A2_GateMain, P.Gate, "MAIN GATE", 20, 18.5f, 4f);
            g.Point(A2_GateEast, P.Gate, "EAST GATE (away end)", 70, 18.5f, 4f, Vector3.zero, 0, A2_TurnstileA, A2_TurnstileB);
            g.Point(A2_TurnstileA, P.Turnstile, "Turnstile A", 67.5f, 20.3f, 1.2f);
            g.Point(A2_TurnstileB, P.Turnstile, "Turnstile B", 72.5f, 20.3f, 1.2f);
            g.Point(A2_FanZone, P.FanZone, "FAN ZONE", 18, 4, 12f, new Vector3(76, 0, 28));
            g.Point(A2_ShopGrill, P.Shop, "Matchday Grill", 0, 2.2f, 2.5f);
            g.Point(A2_PubFirm, P.Pub, "The Firm Pub", -66, 63.5f, 4f);
            g.Point(A2_RaidHQRoute, P.RaidTarget, "RAID: HQ route", -100, -16, 8f);
            g.Point(A2_RaidPub, P.RaidTarget, "RAID: pub", -60, 66, 7f);
            g.Point(A2_RaidFanRoute, P.RaidTarget, "RAID: fan route", -30, -12, 8f);
            g.Point(A2_GuardApproach, P.GuardPost, "STADIUM APPROACH", 20, -6, 10f);
            g.Point(A2_BarrierFanZone, P.BarrierLine, "Barriers: home/away split", 50, 4, 3f, new Vector3(26, 1.2f, 0), 90);
            g.Point(A2_BarrierStadiumRoad, P.BarrierLine, "Barriers: Stadium Road", -50.5f, 84, 3f, new Vector3(28, 1.2f, 0), 90);
            g.Point(A2_BarrierAwayPen, P.BarrierLine, "Barriers: away channel", 92.5f, 41, 3f, new Vector3(36, 1.2f, 0), 90);
            g.Point(A2_PoliceBay1, P.PoliceBay, "Van bay 1", -42, -30, 3f, new Vector3(7.5f, 0, 3.2f));
            g.Point(A2_PoliceBay2, P.PoliceBay, "Van bay 2", -33, -30, 3f, new Vector3(7.5f, 0, 3.2f));
            g.Point(A2_PoliceBay3, P.PoliceBay, "Van bay 3", -24, -30, 3f, new Vector3(7.5f, 0, 3.2f));
            g.Point(A2_PoliceBay4, P.PoliceBay, "Van bay 4", -15, -30, 3f, new Vector3(7.5f, 0, 3.2f));
            g.Point(A2_HoldingMounted, P.Holding, "Mounted unit", -36, 3, 8f, new Vector3(22, 0, 20));
            g.Point(A2_LaneWestHome, P.SpawnLane, "From MARKET STREET", -125, -20, 6f);
            g.Point(A2_LaneWestGate, P.SpawnLane, "Gate Street west", -125, 57, 5f);
            g.Point(A2_LaneNorthAway, P.SpawnLane, "From the STATION", 100, 115, 6f);
            g.Point(A2_LaneSouthDocks, P.SpawnLane, "From EAST DOCKS", 100, -115, 6f);
            g.Point(A2_CameraStart, P.CameraStart, "Camera start", 12, 6, 2f);

            g.Route(A2_RouteHomeMain, "Home fans to the Main Gate", false,
                new[] { V(-125, -15), V(-60, -15), V(-25, -14), V(0, -4), V(20, 12), V(20, 18) }, A2_LaneWestHome, A2_GateMain);
            g.Route(A2_RouteHomeNorth, "Home fans to the North Gate", false,
                new[] { V(-125, 57), V(-72, 57), V(-58, 64), V(-58, 80), V(-46, 84) }, A2_LaneWestGate, A2_GateNorth);
            g.Route(A2_RouteAway, "Away fans to the East Gate", false,
                new[] { V(100, 115), V(97, 70), V(97, 26), V(96, 15), V(85, 14), V(72, 16), V(70, 18) }, A2_LaneNorthAway, A2_GateEast);
            g.Route(A2_RouteFanZone, "Fan zone loop", true,
                new[] { V(-12, -5), V(40, -5), V(40, 12), V(-12, 12) });

            if (d != null) DressStadiumQuarter(d);
        }

        /// <summary>WP7 visual-only dressing for A2 (no colliders, so points, routes and NavMesh stay as designed).</summary>
        static void DressStadiumQuarter(Dresser d)
        {
            // police: vans in the four lay-by bays, more units on Station Road and Stadium Road
            foreach (var x in new[] { -42f, -33f, -24f, -15f }) d.Vehicle("PoliceVan", x, -30f, 90f);
            d.Vehicle("PoliceRiotVan", 103.6f, 34f, 0f);
            d.Vehicle("PoliceWaterCannon", 103.6f, 6f, 0f);
            d.Vehicle("PoliceCar", 96.4f, -4f, 180f);
            d.Vehicle("PoliceVan", -54.6f, 104f, 180f);
            d.Vehicle("PoliceCar", -61.4f, 40f, 0f);

            // parked cars on Dock Street and the south side of Riverside Road
            string[] cars = { "Car_Hatchback_Red", "Car_Saloon_Grey", "Car_Estate_Silver", "Car_Hatchback_Blue", "Car_Saloon_Black", "Car_Estate_Green", "Car_Hatchback_Silver", "Car_Saloon_Maroon" };
            int k = 0;
            for (float x = -122f; x < 126f; x += 11.5f, k++)
            {
                if (Mathf.Abs(x + 58f) < 10f || Mathf.Abs(x - 20f) < 9f || Mathf.Abs(x - 100f) < 10f || k % 4 == 3) continue;
                d.Vehicle(cars[k % cars.Length], x, -84.6f, k % 2 == 0 ? 90f : -90f);
            }
            for (float x = 30f; x < 90f; x += 12f, k++) d.Vehicle(cars[k % cars.Length], x, -25.6f, 90f);
            d.Vehicle("Taxi_Cab", 96.4f, -40f, 180f);
            d.Vehicle("Bus_SingleDeck", -104f, -24.2f, 90f);

            // steel crowd barriers on the three barrier lines and round the fan zone / stand front
            d.Line("Barrier_Crowd", new Vector3(50, 0, -9), new Vector3(50, 0, 17), "Barrier_Crowd_Police");
            d.Line("Barrier_Crowd", new Vector3(-50.5f, 0, 70), new Vector3(-50.5f, 0, 98), "Barrier_Crowd_Police");
            d.Line("Barrier_Crowd", new Vector3(92.5f, 0, 23), new Vector3(92.5f, 0, 59), "Barrier_Crowd_Police");
            d.Line("Barrier_Crowd", new Vector3(8, 0, -10.6f), new Vector3(46, 0, -10.6f));
            d.Line("Barrier_Crowd", new Vector3(-38, 0, 19.4f), new Vector3(9, 0, 19.4f));
            d.Line("Barrier_Crowd", new Vector3(31, 0, 19.4f), new Vector3(62, 0, 19.4f));

            // fan zone and guard post
            d.Prop("Police_Tent", 4f, -7f, 0f);
            // fan zone, tighter (manager review 12 Dec): queue pen to the Main Gate, holding pen, lamps,
            // trees, planters, club flags in front of the stand, police vans inside the zone
            d.Line("Barrier_Crowd", new Vector3(14, 0, 4), new Vector3(14, 0, 14f), "Barrier_Crowd_Police");
            d.Line("Barrier_Crowd", new Vector3(26, 0, 4), new Vector3(26, 0, 14f), "Barrier_Crowd_Police");
            d.Line("Barrier_Crowd", new Vector3(20, 0, 6), new Vector3(20, 0, 13.5f));
            d.Line("Barrier_Crowd", new Vector3(-18, 0, -2), new Vector3(-6, 0, -2));
            d.Line("Barrier_Crowd", new Vector3(-6, 0, -2), new Vector3(-6, 0, 10));
            d.Line("Barrier_Crowd", new Vector3(-6, 0, 10), new Vector3(-18, 0, 10));
            d.Line("Barrier_Crowd", new Vector3(-50.5f, 0, 40), new Vector3(-50.5f, 0, 66), "Barrier_Crowd_Police");
            foreach (var p in new[] { V(30, 9), V(36, 9), V(42, 9), V(30, 3), V(36, 3), V(42, 3), V(-2, 12), V(4, 12) }) d.Prop("Picnic_Bench", p.x, p.y, 0f);
            foreach (var p in new[] { V(-14, 14), V(-3, 15), V(36, 14), V(-14, -6) }) d.Prop("Market_Stall", p.x, p.y, p.y > 10 ? 180f : 0f);
            foreach (var p in new[] { V(-2, -8), V(30, -8), V(52, -6), V(12, 14), V(28, 14) }) d.Prop("Bin", p.x, p.y, 0f);
            foreach (var p in new[] { V(-18, -9), V(-12, -9), V(54, 12), V(8, 16.5f), V(32, 16.5f), V(47, 16.5f) }) d.Prop("Planter", p.x, p.y, 0f);
            foreach (var x in new[] { -16f, -2f, 12f, 26f, 40f }) d.Lamp(x, -8.6f);
            foreach (var x in new[] { -16f, -2f, 6f, 34f, 44f }) d.Lamp(x, 16.6f);
            foreach (var x in new[] { -36f, -24f, -12f, 0f, 8f, 32f, 40f, 52f, 60f }) d.Flag(x, 18.4f);
            d.Vehicle("PoliceVan", 10f, -4f, 0f);
            d.Vehicle("PoliceVan", 53f, 9f, 180f);
            d.Vehicle("PoliceCar", -30f, -16.2f, 90f);
            int ft = 100;
            foreach (var p in new[] { V(-9, -9), V(19, -9.2f), V(33, -9.2f), V(47, -9.2f), V(-9, 17), V(3, 17), V(37, 17), V(51, 17), V(-19, 0), V(-19, 8) })
                d.Tree(p.x, p.y, .9f, ft++);

            // the Firm Pub junction (Stadium Road x Gate Street), framed like police_ref_3
            d.Vehicle("PoliceVan", -54.6f, 72f, 180f);
            d.Vehicle("PoliceVan", -61.4f, 44f, 0f);
            d.Vehicle("PoliceCar", -74f, 54.6f, 90f);
            foreach (var p in new[] { V(-50.5f, 33), V(-62, 66.5f), V(-48, 60) }) d.Tree(p.x, p.y, 1f, ft++);

            // first crowds (visual, instanced): red home fans at the Main and North gates, the fan zone
            // and the pub; the blue away support penned at the East Gate; hi-vis police lines by the vans
            var H = CityCrowd.Kit.Home; int[] cheer = { 0, 1, 4, 5, 6, 7 }, taunt = { 2, 3, 5, 4 };
            var mainGate = new Vector3(20, 0, 22);
            d.Crowd("Home: Main Gate queue pen", H, Rect.MinMaxRect(14.7f, 4.5f, 25.3f, 13.8f), 70, mainGate, cheer, 11);
            d.Crowd("Home: fan zone", H, Rect.MinMaxRect(-4, -2, 12, 13), 80, mainGate, cheer, 12);
            d.Crowd("Home: Main Gate forecourt", H, Rect.MinMaxRect(27, 11.5f, 48, 14.2f), 30, mainGate, cheer, 13);
            d.Crowd("Home: North Gate apron", H, Rect.MinMaxRect(-50, 70, -47.8f, 97), 45, new Vector3(-42, 0, 84), cheer, 14);
            d.Crowd("Home: West Stand apron", H, Rect.MinMaxRect(-49.8f, 40, -46.5f, 66), 50, new Vector3(-42, 0, 60), cheer, 15);
            d.Crowd("Home: The Firm Pub", H, Rect.MinMaxRect(-86, 62.3f, -68, 64.6f), 35, new Vector3(-77, 0, 50), cheer, 16);
            d.Crowd("Away: East Gate pen", CityCrowd.Kit.Rival, Rect.MinMaxRect(60, 9, 90, 15.5f), 140, new Vector3(70, 0, 22), taunt, 21);
            d.PoliceLine("Police: away pen south fence", new Vector3(60, 0, 6.6f), new Vector3(92, 0, 6.6f), 24, Vector3.forward, 1, 31);
            d.PoliceLine("Police: fan zone split", new Vector3(51.4f, 0, -8), new Vector3(51.4f, 0, 15), 18, Vector3.left, 1, 32);
            d.PoliceLine("Police: lay-by vans", new Vector3(-46, 0, -26.2f), new Vector3(-11, 0, -26.2f), 24, Vector3.forward, 1, 33);
            d.PoliceLine("Police: Stadium Road at the pub junction", new Vector3(-63, 0, 68), new Vector3(-53, 0, 68), 20, Vector3.back, 2, 34);
            d.PoliceLine("Police: fan zone van", new Vector3(12.5f, 0, -8), new Vector3(17, 0, -8), 6, Vector3.forward, 1, 35);
            d.PoliceLine("Police: North Gate barrier", new Vector3(-51.4f, 0, 72), new Vector3(-51.4f, 0, 96), 12, Vector3.right, 1, 36);
            if (!d.HasStadiumKit) foreach (var p in new[] { V(18, 20.6f), V(20, 20.6f), V(22, 20.6f), V(67.5f, 20.3f), V(72.5f, 20.3f) }) d.Prop("Turnstile", p.x, p.y, 0f);
            foreach (var p in new[] { V(-49, -28), V(-49, -32) }) d.Prop("Cordon_Post", p.x, p.y, 0f);
            foreach (var p in new[] { V(-46, -27.2f), V(-37.5f, -27.2f), V(-28.5f, -27.2f), V(-19.5f, -27.2f), V(-11, -27.2f) }) d.Prop("Cone", p.x, p.y, 0f);
            d.Prop("Bus_Stop", -100f, -11.4f, 0f);
            d.Prop("Phone_Box", -95f, 63.6f, 0f);
            d.Prop("Post_Box", -92f, 63.6f, 0f);
            foreach (var p in new[] { V(-84, 68.5f), V(-81, 71.5f), V(-84, 73.5f) })
            {
                d.Prop("Cafe_TableSet", p.x, p.y, 0f);
                d.Prop("Cafe_Parasol", p.x, p.y, 0f);
            }

            // street trees where the pavement is wide enough
            int t = 0;
            foreach (var p in new[] { V(-50, -4), V(-50, 5), V(-50, 13), V(-18, -11.6f), V(-6, -11.6f), V(-47, 28), V(-47, 50), V(-47, 66), V(88, 30), V(88, 48), V(60, -11.6f) })
                d.Tree(p.x, p.y, 1f, t++);
        }

        static void GatePillars(Greybox g, string name, float x, float z, bool westFace)
        {
            // Two pillars and a lintel just outside the facade, so the gate reads from the camera.
            // With the WP4b stadium kit the kit gate blocks replace them visually (colliders stay).
            bool kit = g.Dress != null && g.Dress.HasStadiumKit;
            GameObject Gb(GameObject go) { if (kit) Greybox.StripVisual(go); return go; }
            if (westFace)
            {
                Gb(g.Building(name + " pillar", x - 2f, z - 4.5f, x, z - 3.5f, 7f, GB.Civic));
                Gb(g.Building(name + " pillar", x - 2f, z + 3.5f, x, z + 4.5f, 7f, GB.Civic));
                Gb(g.Building(name + " sign", x - 2f, z - 4.5f, x, z + 4.5f, 1.2f, GB.Civic)).transform.localPosition = new Vector3(x - 1f, 7.4f, z);
                g.Label(name.ToUpperInvariant(), new Vector3(x - 3f, 9.5f, z), 2f, Color.white);
            }
            else
            {
                Gb(g.Building(name + " pillar", x - 4.5f, z - 2f, x - 3.5f, z, 7f, GB.Civic));
                Gb(g.Building(name + " pillar", x + 3.5f, z - 2f, x + 4.5f, z, 7f, GB.Civic));
                Gb(g.Building(name + " sign", x - 4.5f, z - 2f, x + 4.5f, z, 1.2f, GB.Civic)).transform.localPosition = new Vector3(x, 7.4f, z - 1f);
                g.Label(name.ToUpperInvariant(), new Vector3(x, 9.5f, z - 3f), 2f, Color.white);
            }
        }

        // =====================================================================================
        // A3 CIVIC SQUARE (Police base) 200 x 180. Ground x -100..100, z -90..90.
        // Hall Street z=30, Union Street z=-34, West Road x=-40, Court Road x=34 (12 m each).
        // Town hall north (far side, faces south). Police station east of Court Road, front faces
        // west onto the square; yard behind it with 6 van bays, custody door, stables (4 horses).
        // =====================================================================================
        static void CivicSquare(Greybox g)
        {
            g.Road("Hall Street", -100, 30, 100, 30, 12);
            g.Road("Union Street", -100, -34, 100, -34, 12);
            g.Road("West Road", -40, -90, -40, 90, 12);
            g.Road("Court Road", 34, -90, 34, 90, 12);

            g.Zone("Civic Square", -31, -25, 25, 21, GB.Plaza, .06f, true);
            g.Prop("War memorial", -3, -2, new Vector3(3, 5, 3), GB.Civic);
            g.Building("Town Hall", -30, 39, 26, 62, 14f, GB.Civic, "TOWN HALL");
            g.Building("Town Hall clock tower", -6, 50, 2, 58, 31f, GB.Civic);

            g.Building("Harbourne Police Station", 43, -22, 66, 20, 11.5f, GB.Police, "POLICE STATION");
            g.Zone("Station yard", 66, -25, 100, 21, GB.Yard, .04f);
            g.Building("Custody block", 68, 12, 86, 21, 6.2f, GB.Police, "CUSTODY");
            g.Building("Stable block", 88, -20, 100, 10, 6.2f, GB.Station, "STABLES");
            g.Fence("Yard wall S west", 66, -25, 79, -25, 2.4f);
            g.Fence("Yard wall S east", 87, -25, 100, -25, 2.4f);
            g.Fence("Yard wall N", 86, 21, 100, 21, 2.4f);
            g.Fence("Yard wall W south", 66, -25, 66, -22, 2.4f);
            g.Fence("Yard wall NW", 66, 21, 68, 21, 2.4f);
            for (int i = 0; i < 3; i++)
            {
                g.Decal("Bay line", 70 + i * 4.5f - .1f, -18, 70 + i * 4.5f + .1f, -11, .06f, GB.Marking);
                g.Decal("Bay line", 70 + i * 4.5f - .1f, -4, 70 + i * 4.5f + .1f, 3, .06f, GB.Marking);
            }

            g.Zone("Bus station", -88, -22, -49, 18, GB.Asphalt, .04f, true);
            g.Prop("Bus shelter", -70, 12, new Vector3(14, 3, 2), GB.Industrial);
            g.Prop("Bus island", -70, -2, new Vector3(16, .25f, 2.4f), GB.Plaza);
            g.Prop("Bus island", -70, -14, new Vector3(16, .25f, 2.4f), GB.Plaza);
            g.Row("Bus station edge", -100, -22, -91, 18, 3);

            g.PerimeterBlock("NW", -100, 39, -49, 90);
            g.PerimeterBlock("N", -31, 65, 25, 90, Greybox.Side.South);
            g.PerimeterBlock("NE", 43, 39, 100, 90);
            g.PerimeterBlock("SW", -100, -90, -49, -43);
            g.PerimeterBlock("S", -31, -90, 25, -43);
            g.PerimeterBlock("SE", 43, -90, 100, -43);

            g.Point(A3_TownHall, P.Landmark, "Town Hall", -2, 36.5f, 6f);
            g.Point(A3_PoliceStation, P.PoliceStation, "POLICE STATION", 41.5f, -1, 4f);
            g.Point(A3_Briefing, P.Briefing, "Briefing room", 69.5f, 8, 3f);
            g.Point(A3_Custody, P.Custody, "CUSTODY", 77, 10.5f, 3f);
            g.Point(A3_Stable, P.Stable, "STABLES (4 horses)", 86, -5, 4f, new Vector3(3, 0, 28));
            g.Point(A3_YardGate, P.Gate, "Yard gate", 83, -26.5f, 4f);
            for (int i = 0; i < 6; i++)
            {
                float x = 72.2f + (i % 3) * 4.5f, z = i < 3 ? -14.5f : -.5f;
                g.Point(A3_PoliceBay(i + 1), P.PoliceBay, "Bay " + (i + 1), x, z, 2f, new Vector3(4.2f, 0, 7));
            }
            g.Point(A3_BusStation, P.BusStop, "Bus station", -60, -8, 8f);
            g.Point(A3_Square, P.Square, "CIVIC SQUARE", -3, -12, 18f, new Vector3(56, 0, 46));
            g.Point(A3_LaneNorth, P.SpawnLane, "From MARKET STREET", -40, 85, 6f);
            g.Point(A3_LaneEast, P.SpawnLane, "From EAST DOCKS", 95, 30, 6f);
            g.Point(A3_LaneSouth, P.SpawnLane, "From the SEAFRONT", -40, -85, 6f);
            g.Point(A3_CameraStart, P.CameraStart, "Camera start", 18, -4, 2f);

            g.Route(A3_RouteBus, "Bus passengers", false, new[] { V(-60, -8), V(-40, -6), V(-22, -8), V(-8, 6) }, A3_BusStation, A3_Square);
            g.Route(A3_RouteSquare, "Square loop", true, new[] { V(-25, -20), V(20, -20), V(20, 16), V(-25, 16) });
            g.Route(A3_RouteProtest, "Protest march", false, new[] { V(95, 30), V(37, 30), V(31, 12), V(14, 2) }, A3_LaneEast, A3_Square);
        }

        // =====================================================================================
        // A4 RAILWAY STATION YARD (Away arrival) 240 x 160. Ground x -120..120, z -80..80.
        // Railway at grade, east-west: platform 1 z 22..28, tracks, platform 2 z 41.5..47.5,
        // sidings, fence lines at z=22 and z=58. Station Road x=70 (12 m) crosses the tracks at a
        // LEVEL CROSSING. Station Approach z=-34 (12 m), Brunel Street x=-10 (10 m, south),
        // Goods Yard Road z=66 (10 m, north). Station building faces south onto the forecourt
        // with an open booking-hall passage to platform 1; clock tower at its west end.
        // =====================================================================================
        static void RailwayStationYard(Greybox g)
        {
            g.Road("Station Road", 70, -80, 70, 80, 12);
            g.Road("Station Approach", -120, -34, 120, -34, 12);
            g.Road("Brunel Street", -10, -80, -10, -40, 10);
            g.Road("Goods Yard Road", -120, 66, 120, 66, 10);

            // Railway (at grade, no bridge, no footbridge).
            g.Zone("Track bed", -120, 28, 120, 58, GB.Ballast, .08f);
            g.Zone("Platform 1", -70, 22, 50, 28, GB.Platform, .32f);
            g.Zone("Platform 2", -70, 41.5f, 50, 47.5f, GB.Platform, .32f);
            foreach (var zr in new[] { 30.8f, 32.3f, 36.8f, 38.3f, 51.5f, 53f })
            {
                g.Decal("Rail", -120, zr - .04f, 64, zr + .04f, .2f, GB.Rail);
                g.Decal("Rail", 76, zr - .04f, 120, zr + .04f, .2f, GB.Rail);
                g.Decal("Rail (crossing, flush)", 64, zr - .04f, 76, zr + .04f, .1f, GB.Rail);
            }
            g.Zone("Level crossing deck", 64, 28, 76, 58, GB.Asphalt, .09f);
            g.Fence("Railway fence S west", -120, 22, -44, 22, 2f);
            g.Fence("Railway fence S east", 36, 22, 61, 22, 2f);
            g.Fence("Railway fence S far", 79, 22, 120, 22, 2f);
            g.Fence("Railway fence N west", -120, 58, 61, 58, 2f);
            g.Fence("Railway fence N east", 79, 58, 120, 58, 2f);
            g.Prop("Crossing barrier S", 62.5f, 20.5f, new Vector3(.4f, 1.2f, .4f), GB.Barrier);
            g.Prop("Crossing barrier N", 77.5f, 59.5f, new Vector3(.4f, 1.2f, .4f), GB.Barrier);
            g.Decal("Crossing boom S", 64, 20.4f, 70, 20.6f, 1.1f, GB.Barrier);
            g.Decal("Crossing boom N", 70, 59.4f, 76, 59.6f, 1.1f, GB.Barrier);

            g.Building("Station building W", -36, 6, -4, 22, 9.4f, GB.Station, "HARBOURNE STATION");
            g.Building("Station building E", 4, 6, 36, 22, 9.4f, GB.Station);
            g.Building("Clock tower", -44, 8, -36, 22, 28f, GB.Station, "CLOCK TOWER");
            g.Zone("Booking hall passage", -4, 6, 4, 22, GB.Plaza, .05f);
            g.Zone("Station forecourt", -36, -25, 61, 6, GB.Plaza, .05f, true);
            g.Zone("Taxi rank", 56, -20, 61, 2, GB.Asphalt, .06f);
            g.Building("Station Cafe", -58, -18, -40, 0, 4.2f, GB.Shop, "STATION CAFE");

            g.PerimeterBlock("W forecourt", -120, -25, -62, 19);
            g.PerimeterBlock("E forecourt", 79, -25, 120, 19);
            g.PerimeterBlock("SW", -120, -80, -18, -43);
            g.PerimeterBlock("SM", -2, -80, 61, -43);
            g.PerimeterBlock("SE", 79, -80, 120, -43);
            g.Row("Goods sheds W", -120, 74, 61, 80, 2, 12f);
            g.Row("Goods sheds E", 79, 74, 120, 80, 2, 12f);

            g.Point(A4_ClockTower, P.Landmark, "Clock tower", -40, 5.5f, 4f);
            g.Point(A4_Platform1, P.Platform, "Platform 1", -10, 25, 3f, new Vector3(120, 0, 6));
            g.Point(A4_Platform2, P.Platform, "Platform 2", -10, 44.5f, 3f, new Vector3(120, 0, 6));
            g.Point(A4_Arrival, P.Arrival, "ARRIVAL (train doors)", 0, 25, 5f);
            g.Point(A4_Extraction, P.Extraction, "EXTRACTION (forecourt)", 10, -8, 12f);
            g.Point(A4_LevelCrossing, P.LevelCrossing, "LEVEL CROSSING", 70, 40, 8f, new Vector3(12, 0, 30));
            g.Point(A4_TaxiRank, P.TaxiRank, "Taxi rank", 58.5f, -9, 3f, new Vector3(5, 0, 22));
            g.Point(A4_ShopCafe, P.Shop, "Station Cafe", -49, -19.5f, 2.5f);
            g.Point(A4_Corner, P.Corner, "CROSSING CORNER", 59.5f, 59.6f, 3f);
            g.Point(A4_AwayEnd, P.AwayEnd, "LEVEL-CROSSING ROUTE", 70, 12, 7f);
            g.Point(A4_PoliceBay, P.PoliceBay, "Police escort van", 40, -22, 3f, new Vector3(8, 0, 3.2f));
            g.Point(A4_LaneSouth, P.SpawnLane, "To the STADIUM", 70, -76, 6f);
            g.Point(A4_LaneWest, P.SpawnLane, "From MARKET STREET", -115, -34, 6f);
            g.Point(A4_LaneRival, P.SpawnLane, "Rival firm (north)", 70, 76, 5f);
            g.Point(A4_CameraStart, P.CameraStart, "Camera start", 18, -2, 2f);

            g.Route(A4_RouteAway, "Away fans to the stadium", false,
                new[] { V(0, 25), V(0, 12), V(0, -8), V(30, -20), V(66, -30), V(67, -76) }, A4_Arrival, A4_LaneSouth);
            g.Route(A4_RouteTaxi, "Forecourt to taxi rank", false, new[] { V(10, -8), V(35, -9), V(54, -9) }, A4_Extraction, A4_TaxiRank);
            g.Route(A4_RouteCrossing, "Pedestrians over the crossing", false,
                new[] { V(66, -26), V(66, 10), V(66, 40), V(66, 63), V(66, 76) }, A4_LevelCrossing);
        }
    }
}
#endif
