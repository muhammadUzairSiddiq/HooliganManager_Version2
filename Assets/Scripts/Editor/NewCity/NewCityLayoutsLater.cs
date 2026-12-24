#if UNITY_EDITOR
using System.Collections.Generic;
using HooliganManager.NewCity;
using Unity.AI.Navigation;
using UnityEngine;
using static HooliganManager.NewCity.CityPointIds;
using GB = HooliganManager.NewCity.EditorTools.GreyboxMaterials;
using P = HooliganManager.NewCity.CityPointType;

namespace HooliganManager.NewCity.EditorTools
{
    /// <summary>
    /// 24 Dec: greybox + kit layouts for the later areas (City_Layout_Design.md step 7, order A6, A7, A8, A5), built the
    /// same way as A1-A4: collider footprints keep the NavMesh as designed, the WP4/WP4d kit sits on top (WP4d pieces in
    /// Models/Areas_A5_A8, built in Blender on 12 Dec), and the visible greybox box is removed only where a kit piece was
    /// placed. Area space: X east, Z north, centred on the origin; CityWorldLayout.Planned moves the baked scene into the
    /// world. Streets that cross a shared edge line up with the neighbour (see CityWorldLayout.Planned).
    /// Build one area at a time: bridge "build:A6" .. "build:A5", then stream-layout:apply and stream-split.
    /// </summary>
    public static partial class NewCityLayouts
    {
        const string KitA58 = "Areas_A5_A8";

        static string LaterCameraStartId(CityAreaId id)
        {
            switch (id)
            {
                case CityAreaId.A5_Seafront: return A5_CameraStart;
                case CityAreaId.A6_NorthEnd: return A6_CameraStart;
                case CityAreaId.A7_EastDocks: return A7_CameraStart;
                case CityAreaId.A8_OldTown: return A8_CameraStart;
                default: return "";
            }
        }

        /// <summary>True when the area is one of the later ones and was built here (they lay their own ground).</summary>
        static bool BuildLater(CityAreaId id, Greybox g)
        {
            switch (id)
            {
                case CityAreaId.A6_NorthEnd: g.Ground(Ground(id)); NorthEnd(g); return true;
                case CityAreaId.A7_EastDocks: EastDocks(g); return true;
                case CityAreaId.A8_OldTown: g.Ground(Ground(id)); OldTown(g); return true;
                case CityAreaId.A5_Seafront: Seafront(g); return true;
                default: return false;
            }
        }

        // ------------------------------------------------------------------ helpers

        /// <summary>Collider footprint + one kit piece at <paramref name="pivot"/>; the greybox box stays visible when the model is missing.</summary>
        static GameObject LaterSolid(Greybox g, string name, Rect r, float h, Material mat, string folder, string model, Vector3 pivot, float yaw)
        {
            var box = g.Building(name, r.xMin, r.yMin, r.xMax, r.yMax, h, mat);
            var d = g.Dress;
            if (d != null)
            {
                var k = d.KitPiece(folder, model, pivot, yaw, Vector3.one);
                if (k) { k.name = name + " (" + model + ")"; Greybox.StripVisual(box); }
            }
            return box;
        }

        /// <summary>A front-left-pivot kit building filling footprint <paramref name="r"/> with its facade on side <paramref name="f"/>.</summary>
        static GameObject LaterFacade(Greybox g, string name, Rect r, Facing f, float h, Material mat, string folder, string model)
        {
            LaterFrame(f, r, out var origin, out _, out float yaw, out _);
            return LaterSolid(g, name, r, h, mat, folder, model, origin, yaw);
        }

        /// <summary>Same frame as Dresser.Row: front-left pivot, run direction and doc-convention yaw for a facade facing f.</summary>
        static void LaterFrame(Facing f, Rect r, out Vector3 origin, out Vector3 dir, out float yaw, out float length)
        {
            switch (f)
            {
                case Facing.South: origin = new Vector3(r.xMin, 0, r.yMin); dir = Vector3.right; yaw = 0; length = r.width; break;
                case Facing.North: origin = new Vector3(r.xMax, 0, r.yMax); dir = Vector3.left; yaw = 180; length = r.width; break;
                case Facing.West: origin = new Vector3(r.xMin, 0, r.yMax); dir = Vector3.back; yaw = 90; length = r.height; break;
                default: origin = new Vector3(r.xMax, 0, r.yMin); dir = Vector3.forward; yaw = -90; length = r.height; break;
            }
        }

        /// <summary>NavMesh obstacle (legs, pads, beach huts); <paramref name="y"/> lowers it onto the sunken beach.</summary>
        static GameObject LaterBlocker(Greybox g, string name, float x, float z, Vector3 size, float y = 0f, bool hide = false)
        {
            var go = g.Prop(name, x, z, size);
            if (y != 0f) go.transform.localPosition += Vector3.up * y;
            if (hide) Greybox.StripVisual(go);
            return go;
        }

        static readonly string[] Boxes40 = { "Container_40ft_Blue", "Container_40ft_Grey", "Container_40ft_Orange" };
        static readonly string[] Boxes20 = { "Container_20ft_Red", "Container_20ft_Blue", "Container_20ft_Green" };

        /// <summary>A stack of ISO containers (kit pivot bottom centre, long axis X).</summary>
        static void ContainerStack(Greybox g, string name, float cx, float cz, bool forty, int levels, int seed, bool alongZ = false)
        {
            float len = forty ? 12.19f : 6.06f, hw = 1.22f;
            var r = alongZ ? Rect.MinMaxRect(cx - hw, cz - len * .5f, cx + hw, cz + len * .5f) : Rect.MinMaxRect(cx - len * .5f, cz - hw, cx + len * .5f, cz + hw);
            var box = g.Building(name, r.xMin, r.yMin, r.xMax, r.yMax, 2.59f * levels, GB.Industrial);
            var d = g.Dress; if (d == null) return;
            var names = forty ? Boxes40 : Boxes20; bool any = false;
            for (int i = 0; i < levels; i++)
            {
                var k = d.KitPiece(KitA58, names[(seed + i) % names.Length], new Vector3(cx, 2.59f * i, cz), (alongZ ? 90f : 0f) + ((seed + i) % 2 == 0 ? 0f : 180f), Vector3.one);
                if (k) any = true;
            }
            if (any) Greybox.StripVisual(box);
        }

        static readonly (string model, float w)[] Timber =
        {
            ("OldTown_House_Timber_W5_Gable", 5f), ("OldTown_House_Timber_W4_Gable", 4f), ("OldTown_House_Timber_W6_Eaves", 6f),
            ("OldTown_House_Timber_W5_Eaves", 5f), ("OldTown_House_Timber_W5_Gable", 5f), ("OldTown_House_Timber_W6_Eaves", 6f),
        };

        /// <summary>Old Town row of jettied timber houses (9 m deep) along the frontage of <paramref name="r"/>; widths stretched to fit.</summary>
        static void TimberRow(Greybox g, string name, Rect r, Facing f, int seed)
        {
            var box = g.Building(name, r.xMin, r.yMin, r.xMax, r.yMax, 10.5f, GB.TerraceAlt);
            var d = g.Dress; if (d == null) return;
            LaterFrame(f, r, out var origin, out var dir, out float yaw, out float length);
            var picks = new List<(string model, float w)>(); float sum = 0f; int i = seed;
            while (sum + 4f <= length + .01f)
            {
                var t = Timber[i++ % Timber.Length];
                if (sum + t.w > length + .01f) t = ("OldTown_House_Timber_W4_Gable", 4f);
                picks.Add(t); sum += t.w;
            }
            if (picks.Count == 0) return;
            float s = length / sum, at = 0f; bool any = false;
            foreach (var (model, w) in picks)
            {
                if (d.KitPiece(KitA58, model, origin + dir * at, yaw, new Vector3(s, 1f, 1f))) any = true;
                at += w * s;
            }
            if (any) Greybox.StripVisual(box);
        }

        static void NotWalkable(GameObject go)
        {
            var m = go.AddComponent<NavMeshModifier>(); m.overrideArea = true; m.area = 1;
        }

        // =====================================================================================
        // A6 NORTH END (rival) 220 x 200. Ground x -110..110, z -100..100. World: north of A2.
        // Stadium Road x=-58 (12 m) and Station Road x=100 (12 m) run on from A2. Estate Road z=-40 (12 m),
        // Bramley Street z=24 (10 m), Hope Street x=20 (10 m, south half). Poorer terraces west, the
        // estate (deck-access blocks, yard) in the middle, the tower block landmark at the far north-east,
        // the North End Arms (their firm pub) facing Estate Road, lock-up garages by the rec ground.
        // Heavy police: vans on Estate Road and Station Road.
        // =====================================================================================
        static void NorthEnd(Greybox g)
        {
            g.Road("Stadium Road", -58, -100, -58, 100, 12);
            g.Road("Station Road", 100, -100, 100, 100, 12);
            g.Road("Estate Road", -110, -40, 110, -40, 12);
            g.Road("Bramley Street", -110, 24, 94, 24, 10);
            g.Road("Hope Street", 20, -100, 20, 19, 10);
            var d = g.Dress;
            if (d != null) d.ShopRows.UnionWith(new[] { "Bramley shops", "Pub row", "S mid N" });

            // south band
            g.PerimeterBlock("SW", -110, -100, -67, -49);
            g.PerimeterBlock("S mid", -49, -100, 12, -49);
            g.Zone("Rec ground", 28, -88, 91, -49, GB.Grass, .05f);
            for (int i = 0; i < 3; i++)
            {
                float x = 31 + i * 16;
                LaterSolid(g, "Lock-up garages " + (i + 1), Rect.MinMaxRect(x, -97, x + 15, -91), 2.6f, GB.Industrial, KitA58, "NorthEnd_Garages_W15", new Vector3(x + 15, 0, -91), 180f);
            }
            g.Fence("Rec ground fence", 79, -97, 91, -97);

            // middle band: terraces, the estate yard, the pub
            g.PerimeterBlock("W mid", -110, -31, -67, 16);
            g.Zone("Estate yard", -49, -31, 12, 3, GB.Yard, .04f);
            LaterSolid(g, "Estate block S", Rect.MinMaxRect(-45, 3, -9, 16), 13f, GB.TerraceAlt, KitA58, "NorthEnd_EstateBlock_4S", new Vector3(-45, 0, 3), 0f);
            LaterSolid(g, "North End Arms", Rect.MinMaxRect(28, -31, 41, -20), 12f, GB.Pub, KitA58, "Pub_NorthEnd", new Vector3(28, 0, -31), 0f);
            g.Row("Pub row", 44, -31, 91, -22, 2, 5f, Facing.South, RowEnds.Ends);
            g.Row("Bramley back row", 28, 7, 91, 16, 2, 5f, Facing.North, RowEnds.Ends);
            g.Zone("Pub yard", 28, -20, 91, 7, GB.Yard, .04f);

            // north band: shops on Bramley Street, the estate green, second block, the tower (far side)
            g.PerimeterBlock("NW", -110, 32, -67, 100);
            g.Row("Bramley shops", -49, 32, 12, 41, 2, 5f, Facing.South, RowEnds.Ends);
            g.Zone("Estate green", -49, 44, 58, 80, GB.Grass, .05f);
            LaterSolid(g, "Estate block N", Rect.MinMaxRect(-45, 84, -9, 97), 13f, GB.TerraceAlt, KitA58, "NorthEnd_EstateBlock_4S", new Vector3(-45, 0, 84), 0f);
            g.Row("North row", -5, 88, 58, 97, 2, 5f, Facing.South, RowEnds.Ends);
            LaterSolid(g, "Tower block", Rect.MinMaxRect(62, 72, 80, 88), 42f, GB.TerraceAlt, KitA58, "NorthEnd_TowerBlock_12S", new Vector3(62, 0, 72), 0f);
            g.Row("Tower row", 28, 32, 91, 41, 2, 5f, Facing.South, RowEnds.Ends);

            g.Point(A6_TowerBlock, P.Landmark, "Tower block", 71, 80, 8f);
            g.Point(A6_PubNorthEnd, P.Pub, "North End Arms", 34.5f, -32.5f, 3f);
            g.Point(A6_CornerEstateYard, P.Corner, "ESTATE YARD", -18, -14, 5f);
            g.Point(A6_CornerRecGround, P.Corner, "REC GROUND", 60, -62, 5f);
            g.Point(A6_CornerBramley, P.Corner, "BRAMLEY SHOPS", -46, 30.5f, 3f);
            g.Point(A6_ShopCorner, P.Shop, "Bramley corner shop", -30, 30.5f, 2.5f);
            g.Point(A6_Arrival, P.Arrival, "AWAY ARRIVAL (from the stadium)", -58, -88, 6f);
            g.Point(A6_Extraction, P.Extraction, "EXTRACTION (Station Road)", 100, -88, 8f);
            g.Point(A6_PoliceBayEstate, P.PoliceBay, "Police vans (Estate Road)", -30, -37, 3f, new Vector3(8, 0, 3.2f));
            g.Point(A6_PoliceBayStation, P.PoliceBay, "Police vans (Station Road)", 97, -10, 3f, new Vector3(3.2f, 0, 8));
            g.Point(A6_LaneSouth, P.SpawnLane, "To the STADIUM", -58, -96, 6f);
            g.Point(A6_LaneRival, P.SpawnLane, "Their firm (north)", -58, 96, 6f);
            g.Point(A6_LaneEast, P.SpawnLane, "Station Road north", 100, 96, 6f);
            g.Point(A6_CameraStart, P.CameraStart, "Camera start", -10, -30, 2f);

            g.Route(A6_RouteLocals, "Locals to the pub", false, new[] { V(-58, -88), V(-58, -43), V(30, -43), V(34.5f, -32.5f) }, A6_Arrival, A6_PubNorthEnd);
            g.Route(A6_RouteEstate, "Estate yard loop", true, new[] { V(-45, -27), V(8, -27), V(8, 0), V(-45, 0) }, A6_CornerEstateYard);

            if (d != null) DressNorthEnd(d);
        }

        static void DressNorthEnd(Dresser d)
        {
            // heavy police: riot van and vans in both bays, cars at the junctions
            d.Vehicle("PoliceRiotVan", -30f, -37f, 90f);
            d.Vehicle("PoliceVan", -18f, -37f, 90f);
            d.Vehicle("PoliceVan", 97f, -10f, 0f);
            d.Vehicle("PoliceCar", 97f, 4f, 0f);
            d.Vehicle("PoliceCar", -55f, -70f, 0f);
            d.Line("Barrier_Crowd_Police", new Vector3(44, 0, -33), new Vector3(60, 0, -33));
            string[] cars = { "Car_Hatchback_White", "Car_Saloon_Grey", "Car_Estate_Red", "Car_Hatchback_Yellow", "Van_Panel_White", "Car_Saloon_Blue" };
            int k = 0;
            for (float x = -104f; x < 90f; x += 12f, k++)
            {
                if (Mathf.Abs(x + 58f) < 10f || Mathf.Abs(x - 20f) < 10f || k % 4 == 3) continue;
                d.Vehicle(cars[k % cars.Length], x, 27.4f, k % 2 == 0 ? 90f : -90f);
            }
            for (float x = -100f; x < 100f; x += 14f, k++)
                if (Mathf.Abs(x + 58f) > 10f && Mathf.Abs(x - 20f) > 10f && Mathf.Abs(x + 30f) > 8f && k % 3 != 0) d.Vehicle(cars[k % cars.Length], x, -44.6f, 90f);
            // estate yard and green: bins, bollards, a few trees
            foreach (var p in new[] { V(-44, 0), V(-36, 0), V(4, 0), V(10, -28) }) d.Prop("Bin_Wheelie", p.x, p.y, 0f);
            foreach (var x in new[] { -46f, -40f, -34f }) d.Prop("Bollard", x, -32.5f, 0f);
            int seed = 101;
            foreach (var t in new[] { V(-30, 60), V(-10, 70), V(20, 56), V(40, 66), V(0, 48) }) d.Tree(t.x, t.y, 1f, seed++);
            foreach (var b in new[] { V(-20, 50), V(30, 50) }) d.Prop("Bench", b.x, b.y, 0f);
            d.Prop("Phone_Box", 14f, -32f, 90f);

            // their firm outside the pub and in the yard, a police line on Estate Road
            int[] taunt = { 2, 3, 5, 4 }, idle = { 5, 1, 0 };
            d.Crowd("Rival: North End Arms", CityCrowd.Kit.Rival, Rect.MinMaxRect(28, -33.6f, 42, -31.4f), 16, new Vector3(34, 0, -44), taunt, 101);
            d.Crowd("Rival: estate yard", CityCrowd.Kit.Rival, Rect.MinMaxRect(-30, -24, -6, -6), 18, new Vector3(-18, 0, -34), idle, 102);
            d.PoliceLine("Police: Estate Road", new Vector3(-24, 0, -44.5f), new Vector3(-4, 0, -44.5f), 8, Vector3.forward, 1, 103);
        }

        // =====================================================================================
        // A7 EAST DOCKS (rival) 260 x 200. Ground x -130..130, z -100..100. World: south of A2, east of A4.
        // Stadium Road x=-58 (12 m) runs through; Terrace Road x=20 and Station Road x=100 come down from A2 to
        // Quay Road z=70 (12 m). Bonded Street z=6 (12 m) is A4's Station Approach; Dock Gate Road z=-70 (12 m)
        // runs on into A5. Dock basin x -30..130, z -50..36, water 2.5 m below the quays (not walkable),
        // three quay cranes on the north quay (landmark, far side, jibs over the water), warehouses on Bonded
        // Street, container yards, and the A4 railway ending in sidings with buffer stops in the north-west.
        // =====================================================================================
        static void EastDocks(Greybox g)
        {
            // ground: quays round the basin (3 m deep slabs, so the basin sides read), dock water below
            g.Slab("north quay", Rect.MinMaxRect(-130, 36, 130, 100), 0f, GB.Pavement, false, 3f);
            g.Slab("west quay", Rect.MinMaxRect(-130, -50, -30, 36), 0f, GB.Pavement, false, 3f);
            g.Slab("south quay", Rect.MinMaxRect(-130, -100, 130, -50), 0f, GB.Pavement, false, 3f);
            g.Slab("dock water", Rect.MinMaxRect(-30, -50, 130, 36), -2.5f, GB.Water, true, 1f);

            g.Road("Stadium Road", -58, -100, -58, 100, 12);
            g.Road("Quay Road", -52, 70, 130, 70, 12);
            g.Road("Terrace Road", 20, 76, 20, 100, 10);
            g.Road("Station Road", 100, 76, 100, 100, 12);
            g.Road("Bonded Street", -130, 6, -64, 6, 12);
            g.Road("Dock Gate Road", -130, -70, 130, -70, 12);
            var d = g.Dress;
            bool kit = d != null && d.HasStationKit;
            var strip = new List<GameObject>();

            // rail sidings (the A4 lines run on at z 71.55 / 77.55 / 92.25) with buffer stops; track bed not walkable
            NotWalkable(g.Zone("Track bed (sidings)", -130, 64, -70, 98, GB.Ballast, .08f));
            g.Fence("Railway fence docks S", -130, 62, -67, 62, 2f);
            g.Fence("Railway fence docks E", -67, 62, -67, 98, 2f);
            foreach (var zc in new[] { 71.55f, 77.55f, 92.25f })
            {
                strip.Add(g.Decal("Rail", -130, zc - .79f, -80, zc - .71f, .2f, GB.Rail));
                strip.Add(g.Decal("Rail", -130, zc + .71f, -80, zc + .79f, .2f, GB.Rail));
                if (kit)
                {
                    d.KitRun("Station", "Station_RailStraight_10m", new Vector3(-130, 0, zc), new Vector3(-80, 0, zc), 10f);
                    d.KitPiece("Station", "Station_BufferStop", new Vector3(-76, 0, zc), 180, Vector3.one);
                }
            }

            // warehouses on Bonded Street, container yard behind them
            LaterFacade(g, "Bonded warehouse 1", Rect.MinMaxRect(-127, 15, -103, 34), Facing.South, 19f, GB.Station, KitA58, "Docks_Warehouse_Brick");
            LaterFacade(g, "Bonded warehouse 2", Rect.MinMaxRect(-98, 15, -74, 34), Facing.South, 19f, GB.Station, KitA58, "Docks_Warehouse_Brick");
            g.Zone("Container yard N", -130, 36, -67, 60, GB.Yard, .04f);
            int seed = 0;
            for (float x = -122f; x < -76f; x += 14f, seed++) { ContainerStack(g, "Containers N1", x, 42f, true, 1 + seed % 2, seed); ContainerStack(g, "Containers N2", x, 54f, true, 2 - seed % 2, seed + 1); }

            // goods yard south of Bonded Street (their second corner), container rows with walk gaps
            g.Zone("Goods yard", -130, -61, -67, -3, GB.Yard, .04f);
            foreach (var z in new[] { -12f, -18f, -46f, -54f })
                for (float x = -122f; x < -70f; x += 14f, seed++)
                    if (Mathf.Abs(x + 94f) > 4f) ContainerStack(g, "Containers yard", x, z, true, 1 + seed % 3 / 2, seed);

            // quay aprons round the basin, cranes on the north quay
            g.Zone("North quay apron", -30, 36, 130, 61, GB.Yard, .04f);
            g.Zone("West quay apron", -49, -61, -30, 61, GB.Yard, .04f);
            g.Zone("South quay apron", -30, -61, 130, -50, GB.Yard, .04f);
            foreach (var zr in new[] { 40.75f, 51.25f }) strip.Add(g.Decal("Crane rail", -28, zr - .06f, 128, zr + .06f, .06f, GB.Rail));
            foreach (var cx in new[] { 10f, 50f, 90f })
            {
                var crane = d != null ? d.KitPiece(KitA58, "Docks_Crane", new Vector3(cx, 0, 46), 0f, Vector3.one) : null;
                if (crane) crane.name = "Quay crane " + cx;
                foreach (var lx in new[] { -4f, 4f })
                    foreach (var lz in new[] { -5.25f, 5.25f })
                        LaterBlocker(g, "Crane leg", cx + lx, 46 + lz, new Vector3(3.2f, .8f, 1f), 0f, crane);
                if (!crane) g.Decal("Crane (greybox)", cx - 3f, 44f, cx + 3f, 48f, 38f, GB.Barrier);   // visual only, the legs block
            }
            if (d != null)
            {
                d.KitRun(KitA58, "Docks_QuayEdge_W10", new Vector3(-30, 0, 36), new Vector3(130, 0, 36), 10f);
                d.KitRun(KitA58, "Docks_QuayEdge_W10", new Vector3(-30, 0, -50), new Vector3(-30, 0, 36), 10f);
                d.KitRun(KitA58, "Docks_QuayEdge_W10", new Vector3(130, 0, -50), new Vector3(-30, 0, -50), 10f);
            }
            for (float x = -20f; x < 120f; x += 16f, seed++) if (Mathf.Abs(x - 60f) > 6f) ContainerStack(g, "Containers S quay", x, -56f, seed % 2 == 0, 1 + seed % 2, seed);

            // north of Quay Road: the dock pub, a transit shed, terraces
            LaterFacade(g, "Dockers' Rest", Rect.MinMaxRect(-49, 79, -36, 90), Facing.South, 12f, GB.Pub, KitA58, "Pub_Docks");
            LaterFacade(g, "Transit shed", Rect.MinMaxRect(-30, 79, 1, 100), Facing.South, 9.5f, GB.Industrial, KitA58, "Docks_Shed_Steel");
            g.Row("Quay row", 28, 79, 91, 88, 2, 5f, Facing.South, RowEnds.Ends);
            g.Row("Quay row E", 109, 79, 130, 88, 2, 5f, Facing.South, RowEnds.Ends);

            // south of Dock Gate Road: lock-ups (low, camera side)
            foreach (var x in new[] { -130f, -114f, -98f, -82f, -46f, -30f, -14f, 2f, 18f, 34f, 50f, 66f, 82f, 98f, 114f })
                LaterSolid(g, "Lock-ups " + x, Rect.MinMaxRect(x, -85, x + 15, -79), 2.6f, GB.Industrial, KitA58, "NorthEnd_Garages_W15", new Vector3(x + 15, 0, -79), 180f);

            if (kit) foreach (var go in strip) if (go.name == "Rail") Greybox.StripVisual(go);

            g.Point(A7_Cranes, P.Landmark, "Quay cranes", 50, 46, 10f);
            g.Point(A7_PubDocks, P.Pub, "Dockers' Rest", -42.5f, 77.5f, 3f);
            g.Point(A7_CornerCraneQuay, P.Corner, "CRANE QUAY", 30, 56, 5f);
            g.Point(A7_CornerContainerYard, P.Corner, "CONTAINER YARD", -94, -32, 5f);
            g.Point(A7_Arrival, P.Arrival, "AWAY ARRIVAL (from the station)", -124, 6, 6f);
            g.Point(A7_Extraction, P.Extraction, "EXTRACTION (Stadium Road)", -58, 92, 8f);
            g.Point(A7_PoliceBayQuay, P.PoliceBay, "Police vans (Quay Road)", 60, 67, 3f, new Vector3(8, 0, 3.2f));
            g.Point(A7_PoliceBayDockGate, P.PoliceBay, "Police vans (Dock Gate Road)", -20, -67, 3f, new Vector3(8, 0, 3.2f));
            g.Point(A7_LaneRival, P.SpawnLane, "Their firm (Quay Road)", 126, 70, 6f);
            g.Point(A7_LaneSouthWest, P.SpawnLane, "From the SEAFRONT", -126, -70, 6f);
            g.Point(A7_LaneNorth, P.SpawnLane, "To the STADIUM", 20, 96, 5f);
            g.Point(A7_CameraStart, P.CameraStart, "Camera start", -40, 10, 2f);

            g.Route(A7_RouteDockers, "Dockers to the pub", false, new[] { V(-58, -70), V(-58, 70), V(-42.5f, 72), V(-42.5f, 77.5f) }, A7_LaneSouthWest, A7_PubDocks);
            g.Route(A7_RouteQuay, "Quay walk", false, new[] { V(-40, -58), V(-40, 58), V(120, 58) }, A7_CornerCraneQuay);

            if (d != null) DressEastDocks(d);
        }

        static void DressEastDocks(Dresser d)
        {
            d.Vehicle("PoliceVan", 60f, 67f, 90f);
            d.Vehicle("PoliceRiotVan", -20f, -67f, 90f);
            d.Vehicle("PoliceCar", -61f, 20f, 180f);
            string[] vans = { "Van_Panel_White", "Van_Panel_Blue", "Van_Panel_Silver", "Car_Estate_Silver", "Car_SUV_Black" };
            int k = 0;
            for (float x = -40f; x < 126f; x += 13f, k++)
                if (Mathf.Abs(x - 20f) > 9f && Mathf.Abs(x - 100f) > 10f && Mathf.Abs(x - 60f) > 10f && k % 3 != 2) d.Vehicle(vans[k % vans.Length], x, 73.4f, -90f);
            for (float x = -124f; x < 120f; x += 15f, k++)
                if (Mathf.Abs(x + 58f) > 10f && Mathf.Abs(x + 20f) > 10f && k % 3 == 0) d.Vehicle(vans[k % vans.Length], x, -73.4f, 90f);
            foreach (var x in new[] { -20f, 30f, 70f, 110f }) d.Prop("Lamp_Modern", x, 59f, 0f);
            foreach (var z in new[] { -40f, 0f, 40f }) d.Prop("Lamp_Modern", -47f, z, 0f);
            foreach (var x in new[] { -100f, -86f }) d.Prop("Lamp_Modern", x, -32f, 0f);
            d.Prop("Phone_Box", -66f, 78f, 90f);

            int[] taunt = { 2, 3, 5, 4 }, idle = { 5, 1, 0 };
            d.Crowd("Rival: Dockers' Rest", CityCrowd.Kit.Rival, Rect.MinMaxRect(-49, 76.4f, -34, 78.6f), 14, new Vector3(-42, 0, 66), taunt, 111);
            d.Crowd("Rival: crane quay", CityCrowd.Kit.Rival, Rect.MinMaxRect(22, 53, 38, 59), 14, new Vector3(-40, 0, 56), idle, 112);
            d.PoliceLine("Police: Quay Road", new Vector3(-30, 0, 66.5f), new Vector3(-14, 0, 66.5f), 6, Vector3.forward, 1, 113);
        }

        // =====================================================================================
        // A8 OLD TOWN (rival) 200 x 180. Ground x -100..100, z -90..90. World: west of A1.
        // A1's High Street runs on as Westgate z=0 (14 m), Mill Lane z=62 (10 m) and Victoria Street as
        // Southgate z=-58 (12 m). Friar Street x=-40 (10 m), Church Lane x=30 (10 m, north half). Cobbled
        // church square between Friar Street and Church Lane with the market cross; St Mark's church (kit
        // St Mary's model, spire = landmark) at the far north of the square; the Shambles, a 6 m cobbled
        // alley under an archway house, links Westgate and Southgate. Jettied timber rows face the square
        // and Westgate.
        // =====================================================================================
        static void OldTown(Greybox g)
        {
            g.Road("Westgate", -100, 0, 100, 0, 14);
            g.Road("Southgate", -100, -58, 100, -58, 12);
            g.Road("Friar Street", -40, -90, -40, 90, 10);
            g.Road("Church Lane", 30, 7, 30, 90, 10);
            g.Road("Mill Lane", 35, 62, 100, 62, 10);
            var d = g.Dress;
            if (d != null) d.ShopRows.UnionWith(new[] { "Southgate shops" });

            // south band (camera side, low)
            g.Row("Southgate S W", -100, -76, -48, -67, 2, 5f, Facing.North, RowEnds.Ends);
            g.Row("Southgate shops", -32, -76, 100, -67, 2, 5f, Facing.North, RowEnds.Ends);

            // Westgate south side and the Shambles
            g.PerimeterBlock("SW block", -100, -49, -48, -10);
            g.PerimeterBlock("Shambles W", -32, -49, 31, -10);
            g.PerimeterBlock("Shambles E", 37, -49, 100, -10);
            g.Zone("The Shambles", 31, -52, 37, -7, GB.Cobble, .05f);
            foreach (var (x1, x2) in new[] { (31f, 32.5f), (35.5f, 37f) })
            {
                var pier = g.Building("Shambles arch pier", x1, -19, x2, -10, 9f, GB.TerraceAlt);
                if (d != null) Greybox.StripVisual(pier);
            }
            var arch = d != null ? d.KitPiece(KitA58, "OldTown_Archway_W6", new Vector3(37, 0, -10), 180f, Vector3.one) : null;
            if (arch) arch.name = "Shambles archway";
            else g.Decal("Shambles arch (greybox)", 31, -19, 37, -10, 9f, GB.TerraceAlt).transform.localPosition += Vector3.up * 4f;   // visual only, above the passage

            // north-west terraces
            g.PerimeterBlock("NW", -100, 10, -48, 90);

            // church square: timber row on Friar Street, cobbles, market cross, St Mark's on its churchyard
            TimberRow(g, "Square timber row", Rect.MinMaxRect(-32, 10, -23, 50), Facing.West, 0);
            g.Zone("Church square", -23, 10, 22, 57, GB.Cobble, .05f);
            g.Zone("Churchyard", -32, 54, 22, 90, GB.Grass, .05f);
            var cross = LaterBlocker(g, "Market cross", -2, 34, new Vector3(7.4f, 3f, 7.4f), 0f, false);
            if (d != null && d.KitPiece(KitA58, "OldTown_MarketCross", new Vector3(-2, 0, 34), 0f, Vector3.one)) Greybox.StripVisual(cross);
            float ox = -20f, oz = 60f;   // St Mary's kit model: same footprints as in A1, origin moved
            var churchParts = new List<GameObject>();
            foreach (var (n, x1, z1, x2, z2, h) in new[] { ("St Mark's tower", 0f, 2.5f, 6.5f, 9f, 17f), ("St Mark's nave", 6.5f, 0f, 24f, 11.5f, 8.5f),
                                                             ("St Mark's chancel", 24f, 2f, 30f, 9.5f, 7f), ("St Mark's porch", 8.7f, -3f, 12.3f, 0f, 3.6f) })
                churchParts.Add(g.Building(n, ox + x1, oz + z1, ox + x2, oz + z2, h, GB.Church));
            var church = d != null ? d.KitPiece("Buildings", "Church_StMarys", new Vector3(ox, 0, oz), 0f, Vector3.one) : null;
            if (church) { church.name = "St Mark's church (Church_StMarys)"; foreach (var p in churchParts) Greybox.StripVisual(p); }

            // east of Church Lane: timber showcase row on Westgate, terraces on Mill Lane
            TimberRow(g, "Westgate timber row", Rect.MinMaxRect(38, 10, 100, 19), Facing.South, 2);
            g.Row("Mill Lane S", 38, 45, 100, 54, 2, 5f, Facing.North, RowEnds.Ends);
            g.Row("Mill Lane N", 38, 70, 100, 79, 3, 5f, Facing.South, RowEnds.Ends);

            g.Point(A8_Church, P.Landmark, "St Mark's church", -5, 64, 8f);
            g.Point(A8_Square, P.Square, "Church square", -1, 30, 14f);
            g.Point(A8_CornerMarketCross, P.Corner, "MARKET CROSS", -2, 24, 4f);
            g.Point(A8_CornerShambles, P.Corner, "THE SHAMBLES", 34, -32, 2.5f);
            g.Point(A8_CornerChurchLane, P.Corner, "CHURCH LANE", 37, 8.5f, 3f);
            g.Point(A8_Arrival, P.Arrival, "AWAY ARRIVAL (from Market Street)", 95, -58, 6f);
            g.Point(A8_Extraction, P.Extraction, "EXTRACTION (Mill Lane)", 95, 62, 6f);
            g.Point(A8_PoliceBayWestgate, P.PoliceBay, "Police vans (Westgate)", 60, -3.5f, 3f, new Vector3(8, 0, 3.2f));
            g.Point(A8_PoliceBaySouthgate, P.PoliceBay, "Police vans (Southgate)", -70, -55, 3f, new Vector3(8, 0, 3.2f));
            g.Point(A8_LaneEast, P.SpawnLane, "From MARKET STREET", 96, 0, 6f);
            g.Point(A8_LaneRival, P.SpawnLane, "Their firm (west)", -96, 0, 6f);
            g.Point(A8_LaneNorth, P.SpawnLane, "Friar Street north", -40, 86, 5f);
            g.Point(A8_CameraStart, P.CameraStart, "Camera start", 0, 0, 2f);

            g.Route(A8_RouteSquare, "Church square loop", true, new[] { V(-20, 13), V(18, 13), V(18, 50), V(-20, 50) }, A8_Square);
            g.Route(A8_RouteWestgate, "Westgate through route", false, new[] { V(96, -3), V(-96, -3) }, A8_LaneEast, A8_LaneRival);

            if (d != null) DressOldTown(d);
        }

        static void DressOldTown(Dresser d)
        {
            d.Vehicle("PoliceVan", 60f, -3.5f, 90f);
            d.Vehicle("PoliceCar", -70f, -55f, 90f);
            d.Vehicle("PoliceCar", 26.6f, 40f, 0f);
            string[] cars = { "Car_Saloon_Maroon", "Car_Hatchback_Silver", "Car_Estate_Teal", "Car_Saloon_White", "Car_Hatchback_Red" };
            int k = 0;
            for (float x = -94f; x < 96f; x += 12f, k++)
                if (Mathf.Abs(x + 40f) > 9f && Mathf.Abs(x - 34f) > 7f && Mathf.Abs(x - 60f) > 8f && k % 3 != 1) d.Vehicle(cars[k % cars.Length], x, -61.4f, -90f);
            foreach (var l in new[] { V(-20, 12), V(18, 12), V(-20, 52), V(18, 52), V(34, -30), V(34, -45) }) d.Lamp(l.x, l.y);
            foreach (var b in new[] { V(-12, 22), V(8, 22), V(-12, 46), V(8, 46) }) d.Prop("Bench", b.x, b.y, 0f);
            foreach (var s in new[] { V(-16, 40), V(14, 40) }) d.Prop("Market_Stall", s.x, s.y, 0f);
            int seed = 121;
            foreach (var t in new[] { V(-28, 70), V(14, 80), V(-28, 86), V(18, 62) }) d.Tree(t.x, t.y, 1f, seed++);
            d.Prop("Post_Box", 23f, 12f, 90f);
            d.Prop("Phone_Box", -33f, 52f, 90f);

            int[] taunt = { 2, 3, 5, 4 }, idle = { 5, 1, 0 };
            d.Crowd("Rival: market cross", CityCrowd.Kit.Rival, Rect.MinMaxRect(-10, 16, 6, 26), 16, new Vector3(-2, 0, 6), taunt, 121);
            d.Crowd("Rival: the Shambles", CityCrowd.Kit.Rival, Rect.MinMaxRect(32, -40, 36, -26), 8, new Vector3(34, 0, -55), idle, 122);
            d.PoliceLine("Police: Westgate", new Vector3(-18, 0, -4.5f), new Vector3(16, 0, -4.5f), 10, Vector3.forward, 1, 123);
        }

        // =====================================================================================
        // A5 SEAFRONT 300 x 140. Ground x -150..150, z -70..70. World: south of A4, west of A7.
        // A4's Station Road (x=100, 12 m) and Brunel Street (x=20, 10 m) come down to Marine Parade z=12
        // (12 m); A7's Dock Gate Road runs on as Harbour Road z=40 (12 m, east). Promenade z -8..6 at street
        // level; a sea wall (kit promenade) drops 3 m to the beach (z -40..-8, sand, walkable, three flights of
        // steps with ramps); the sea beyond is not walkable. The big wheel (landmark) stands on a plinth at
        // the east end; hotels, arcade and the chippy face the sea; beach bars on the promenade.
        // =====================================================================================
        const float Beach = -3f;

        static void Seafront(Greybox g)
        {
            g.Slab("promenade level", Rect.MinMaxRect(-150, -8, 150, 70), 0f, GB.Pavement, false, 3.5f);
            g.Slab("wheel plinth", Rect.MinMaxRect(110, -24, 140, -8), 0f, GB.Pavement, false, 3.5f);
            g.Slab("beach W", Rect.MinMaxRect(-150, -40, 110, -8), Beach, GB.Sand);
            g.Slab("beach S", Rect.MinMaxRect(110, -40, 140, -24), Beach, GB.Sand);
            g.Slab("beach E", Rect.MinMaxRect(140, -40, 150, -8), Beach, GB.Sand);
            g.Slab("sea", Rect.MinMaxRect(-150, -70, 150, -40), -2.9f, GB.Water, true, 1f);

            g.Road("Marine Parade", -150, 12, 150, 12, 12);
            g.Road("Brunel Street", 20, 18, 20, 70, 10);
            g.Road("Station Road", 100, 18, 100, 70, 12);
            g.Road("Harbour Road", 106, 40, 150, 40, 12);
            var d = g.Dress;
            if (d != null) d.ShopRows.UnionWith(new[] { "Parade shops", "Parade shops E" });
            g.Zone("Promenade", -150, -8, 150, 3, GB.Plaza, .03f);

            // seafront buildings (facades to the sea)
            g.Row("Seafront hotels W", -150, 21, -66, 31, 3, 5f, Facing.South, RowEnds.Ends);
            LaterFacade(g, "Golden Mile Arcade", Rect.MinMaxRect(-62, 21, -46, 37), Facing.South, 11f, GB.Shop, KitA58, "Seafront_Arcade_W16");
            g.Row("Seafront hotels M", -42, 21, -21, 31, 3, 5f, Facing.South, RowEnds.Ends);
            LaterFacade(g, "Seafront chippy", Rect.MinMaxRect(-18, 21, -6.4f, 31.6f), Facing.South, 11.8f, GB.Shop, "Buildings", "CornerShop_Chippy_L");
            g.Row("Parade shops", -3, 21, 12, 31, 2, 5f, Facing.South, RowEnds.None);
            g.Row("Seafront back W", -150, 61, 12, 70, 2, 5f, Facing.North, RowEnds.Ends);
            g.Row("Parade shops E", 28, 21, 91, 31, 2, 5f, Facing.South, RowEnds.Ends);
            g.Row("Seafront back M", 28, 61, 91, 70, 2, 5f, Facing.North, RowEnds.Ends);
            g.Row("Seafront hotels E", 109, 21, 150, 31, 3, 5f, Facing.South, RowEnds.Ends);
            g.Row("Harbour Road row", 109, 49, 150, 58, 2, 5f, Facing.South, RowEnds.Ends);

            // beach bars on the promenade (serving hatch to the promenade)
            LaterFacade(g, "Beach bar W", Rect.MinMaxRect(-78, -7, -71, -1), Facing.North, 3.7f, GB.Shop, KitA58, "Seafront_BeachBar");
            LaterFacade(g, "Beach bar E", Rect.MinMaxRect(28, -7, 35, -1), Facing.North, 3.7f, GB.Shop, KitA58, "Seafront_BeachBar");

            // sea wall with three flights of steps (ramps carry the NavMesh down to the sand)
            var steps = new[] { -110f, -30f, 50f };
            for (float x = -150f; x < 150f; x += 10f)
            {
                if (x >= 110f && x < 140f) continue;   // the wheel plinth has its own wall
                bool flight = System.Array.IndexOf(steps, x) >= 0;
                d?.KitPiece(KitA58, flight ? "Seafront_Promenade_Steps_W10" : "Seafront_Promenade_W10", new Vector3(x, 0, -8), 0f, Vector3.one);
                if (flight) g.Ramp("steps " + x, new Vector3(x + 5, 0, -8.2f), new Vector3(x + 5, Beach, -12.6f), 3f);
            }
            if (d != null)
            {
                d.KitRun(KitA58, "Seafront_Promenade_W10", new Vector3(110, 0, -24), new Vector3(140, 0, -24), 10f);
                d.KitRun(KitA58, "Seafront_Promenade_W10", new Vector3(110, 0, -8), new Vector3(110, 0, -24), 10f);
                d.KitRun(KitA58, "Seafront_Promenade_W10", new Vector3(140, 0, -24), new Vector3(140, 0, -8), 10f);
            }

            // beach: huts against the wall, lifeguard huts, groynes (all obstacles at sand level)
            foreach (var x in new[] { -140f, -126f })
            {
                LaterBlocker(g, "Beach huts", x + 6.5f, -9.75f, new Vector3(13, 3.3f, 3.5f), Beach, d != null && d.KitPiece(KitA58, "Seafront_BeachHuts_Row5", new Vector3(x, Beach, -11.5f), 0f, Vector3.one));
            }
            foreach (var p in new[] { V(-60, -28), V(64, -30) })
                LaterBlocker(g, "Lifeguard hut", p.x, p.y, new Vector3(5, 3f, 6), Beach, d != null && d.KitPiece(KitA58, "Seafront_LifeguardHut", new Vector3(p.x, Beach, p.y), 0f, Vector3.one));
            foreach (var x in new[] { -90f, -6f, 84f })
                LaterBlocker(g, "Groyne", x, -14.5f, new Vector3(.4f, 1.6f, 12), Beach, d != null && d.KitPiece(KitA58, "Seafront_Groyne_12m", new Vector3(x, Beach, -8.5f), 0f, Vector3.one));

            // the big wheel on its plinth: frame, rotor at the hub (19 m), 16 gondolas hanging upright
            const float wx = 125f, wz = -16f;
            var frame = d != null ? d.KitPiece(KitA58, "Seafront_BigWheel_Frame", new Vector3(wx, 0, wz), 0f, Vector3.one) : null;
            foreach (var lx in new[] { -7f, 7f })
                foreach (var lz in new[] { -4.84f, 4.84f })
                    LaterBlocker(g, "Wheel leg", wx + lx, wz + lz, new Vector3(1.6f, .5f, 1.6f), 0f, frame);
            LaterBlocker(g, "Wheel booth", wx, wz, new Vector3(4, 3f, 3), 0f, frame);
            if (frame)
            {
                frame.name = "Big wheel frame";
                d.KitPiece(KitA58, "Seafront_BigWheel_Rotor", new Vector3(wx, 19f, wz), 0f, Vector3.one);
                string[] gondolas = { "Seafront_BigWheel_Gondola_A", "Seafront_BigWheel_Gondola_B", "Seafront_BigWheel_Gondola_C", "Seafront_BigWheel_Gondola_D" };
                for (int k = 0; k < 16; k++)
                {
                    float a = k * 22.5f * Mathf.Deg2Rad;
                    d.KitPiece(KitA58, gondolas[k % 4], new Vector3(wx + 15f * Mathf.Cos(a), 19f + 15f * Mathf.Sin(a), wz), 0f, Vector3.one);
                }
            }
            else g.Decal("Big wheel (greybox)", wx - 15, wz - 1, wx + 15, wz + 1, 34f, GB.Barrier);

            g.Point(A5_BigWheel, P.Landmark, "Big wheel", wx, wz, 10f);
            g.Point(A5_PubBeachBar, P.Pub, "Beach bar", -74.5f, 1f, 3f);
            g.Point(A5_CornerPromenade, P.Corner, "PROMENADE", -40, -1, 5f);
            g.Point(A5_CornerArcade, P.Corner, "ARCADE CORNER", -54, 19.5f, 3f);
            var beach = g.Point(A5_CornerBeach, P.Corner, "THE BEACH", -20, -28, 6f);
            beach.transform.localPosition += Vector3.up * Beach;   // on the sand
            g.Point(A5_ShopChippy, P.Shop, "Seafront chippy", -12, 19.5f, 2.5f);
            g.Point(A5_Arrival, P.Arrival, "ARRIVAL (from the station)", 100, 64, 6f);
            g.Point(A5_Extraction, P.Extraction, "EXTRACTION (Brunel Street)", 20, 64, 6f);
            g.Point(A5_PoliceBayParade, P.PoliceBay, "Police vans (Marine Parade)", -100, 9, 3f, new Vector3(8, 0, 3.2f));
            g.Point(A5_PoliceBayWheel, P.PoliceBay, "Police vans (by the wheel)", 100, -3, 3f, new Vector3(8, 0, 3.2f));
            g.Point(A5_LaneEast, P.SpawnLane, "From EAST DOCKS", 146, 40, 6f);
            g.Point(A5_LaneWest, P.SpawnLane, "Marine Parade west", -146, 12, 6f);
            g.Point(A5_CameraStart, P.CameraStart, "Camera start", 0, 2, 2f);

            g.Route(A5_RoutePromenade, "Promenade stroll", false, new[] { V(-145, 0), V(105, 0) }, A5_CornerPromenade);
            g.Route(A5_RouteParade, "Marine Parade shoppers", false, new[] { V(-145, 19.5f), V(145, 19.5f) }, A5_CornerArcade, A5_ShopChippy);

            if (d != null) DressSeafront(d);
        }

        static void DressSeafront(Dresser d)
        {
            d.Vehicle("PoliceVan", -100f, 9f, 90f);
            d.Vehicle("PoliceVan", 100f, -3f, 90f);
            d.Vehicle("PoliceCar", 97f, 40f, 0f);
            d.Vehicle("Bus_SingleDeck", -30f, 15.4f, -90f);
            string[] cars = { "Car_Hatchback_Orange", "Car_Saloon_Blue", "Car_Estate_Green", "Car_SUV_Silver", "Car_Hatchback_White", "Taxi_Cab" };
            int k = 0;
            for (float x = -144f; x < 146f; x += 12f, k++)
                if (Mathf.Abs(x - 20f) > 9f && Mathf.Abs(x - 100f) > 10f && Mathf.Abs(x + 30f) > 9f && Mathf.Abs(x + 100f) > 8f && k % 4 != 3) d.Vehicle(cars[k % cars.Length], x, 15.4f, -90f);
            for (float x = -140f; x < 140f; x += 20f) { if (x < 105f || x > 145f) d.Lamp(x, 4.5f); }
            foreach (var x in new[] { -130f, -95f, -55f, -15f, 15f, 70f }) d.Prop("Bench", x, -6f, 180f);
            foreach (var p in new[] { V(-84, -4), V(-66, -4), V(22, -4), V(40, -4) }) d.Prop("Cafe_TableSet", p.x, p.y, 0f);
            foreach (var p in new[] { V(-84, -4), V(40, -4) }) d.Prop("Cafe_Parasol", p.x, p.y, 0f);
            foreach (var x in new[] { -120f, -50f, 0f, 90f }) d.Prop("Bin", x, 2.5f, 0f);

            int[] cheer = { 0, 1, 4, 5, 6, 7 }, idle = { 5, 1, 0 };
            d.Crowd("Drinkers: beach bar", CityCrowd.Kit.Rival, Rect.MinMaxRect(-82, -.5f, -67, 4), 14, new Vector3(-74.5f, 0, -4), cheer, 131);
            d.Crowd("Day trippers: promenade", CityCrowd.Kit.Home, Rect.MinMaxRect(-30, -6, 10, 4), 12, new Vector3(0, 0, -30), idle, 132);
            d.PoliceLine("Police: promenade", new Vector3(-56, 0, 4.5f), new Vector3(-40, 0, 4.5f), 6, Vector3.back, 1, 133);
        }
    }
}
#endif
