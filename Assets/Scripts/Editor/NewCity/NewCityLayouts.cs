#if UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using HooliganManager.NewCity;
using UnityEditor;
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
    public static partial class NewCityLayouts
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
                default: return LaterCameraStartId(id);   // 24 Dec A5-A8 (NewCityLayoutsLater.cs)
            }
        }

        public static void Build(CityAreaId id, Greybox g)
        {
            if (BuildLater(id, g)) return;   // 24 Dec A5-A8 build their own ground (dock basin, sunken beach)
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
        /// <summary>WP9b Firm Yard (A1): walled former works yard behind the kit HQ with concrete build pads, a
        /// vehicle gate on Victoria Street, a pedestrian gate on Market Street and a yard lane.
        /// See Docs/Recovery/New_City/WP9b_Hooligan_City_Fit.md.</summary>
        public static readonly Rect FirmYardLot = Rect.MinMaxRect(-53, -49, -4, -22);
        public static readonly Rect PadTraining = Rect.MinMaxRect(-52, -33, -38, -23);
        public static readonly Rect PadSupply = Rect.MinMaxRect(-30, -47, -18, -35);
        public static readonly Rect PadExpansion = Rect.MinMaxRect(-30, -33, -18, -23);
        public static readonly Rect PadHqExtension = Rect.MinMaxRect(-47, -37, -32, -34);
        public static readonly Rect[] FirmYardPads = { PadTraining, PadSupply, PadExpansion, PadHqExtension };

        static void FirmYard(Greybox g, Dresser d)
        {
            g.Zone("Firm Yard", -53, -49, -4, -22, GB.Yard, .04f);
            g.Zone("Firm Yard lane", -16, -49, -10, -23, GB.Asphalt, .06f);
            var names = new[] { "Pad 2 Training", "Pad 3 Supply", "Pad 4 Expansion", "Pad HQ extension" };
            for (int p = 0; p < FirmYardPads.Length; p++)
            {
                var r = FirmYardPads[p]; string name = names[p];
                g.Zone(name, r.xMin, r.yMin, r.xMax, r.yMax, GB.Platform, .08f);
                if (d == null) continue;
                var paint = d.Own("M_Pad_Yellow", new Color(.92f, .74f, .08f), .25f);
                float y = .1f, w = .25f; var c = r.center;
                d.Block(name + " edge S", new Vector3(c.x, y, r.yMin + w * .5f), new Vector3(r.width, .02f, w), Vector3.zero, paint);
                d.Block(name + " edge N", new Vector3(c.x, y, r.yMax - w * .5f), new Vector3(r.width, .02f, w), Vector3.zero, paint);
                d.Block(name + " edge W", new Vector3(r.xMin + w * .5f, y, c.y), new Vector3(w, .02f, r.height), Vector3.zero, paint);
                d.Block(name + " edge E", new Vector3(r.xMax - w * .5f, y, c.y), new Vector3(w, .02f, r.height), Vector3.zero, paint);
                if (r.height < 5) continue;
                for (int i = 0; i < 4; i++)   // hatched apron on the lane side
                    d.Block(name + " hatch " + i, new Vector3(r.xMax - .9f, y, r.yMin + 1.4f + i * 1.8f), new Vector3(.3f, .02f, 1.6f), new Vector3(0, 45, 0), paint);
            }
            // brick yard walls (police-yard wall kit when dressed); the gaps are the gates
            g.Fence("Yard wall Victoria W", -53, -49, -47, -49, 2.2f);
            g.Fence("Yard wall Victoria E", -32, -49, -16.2f, -49, 2.2f);
            g.Fence("Yard wall Victoria corner", -9.8f, -49, -4, -49, 2.2f);
            g.Fence("Yard wall Market S", -4, -49, -4, -33.2f, 2.2f);
            g.Fence("Yard wall Market N", -4, -28.8f, -4, -22, 2.2f);
            g.Fence("Yard wall North", -4, -22, -53, -22, 2.2f);
            g.Fence("Yard wall West", -53, -22, -53, -49, 2.2f);
            if (d == null) return;
            HomeUpgradeSets(d);
            var green = d.Own("M_Gate_Green", new Color(.08f, .26f, .14f), .3f);
            // Gate 1: double steel vehicle gate on Victoria Street, both leaves swung open inward
            d.Block("Gate 1 leaf W", new Vector3(-16f, 1.1f, -47.5f), new Vector3(.12f, 2.2f, 3f), Vector3.zero, green);
            d.Block("Gate 1 leaf E", new Vector3(-10f, 1.1f, -47.5f), new Vector3(.12f, 2.2f, 3f), Vector3.zero, green);
            d.Block("Gate 1 post W", new Vector3(-16f, 1.4f, -49f), new Vector3(.4f, 2.8f, .4f), Vector3.zero, green);
            d.Block("Gate 1 post E", new Vector3(-10f, 1.4f, -49f), new Vector3(.4f, 2.8f, .4f), Vector3.zero, green);
            d.Block("Gate 1 lintel", new Vector3(-13f, 3f, -49f), new Vector3(6.4f, .25f, .25f), Vector3.zero, green);
            d.Sign("FIRM YARD", new Vector3(-13f, 3.6f, -49.2f), 0f, .55f, Color.white, new Vector2(4.6f, .8f), d.Own("M_Firm_Red", new Color(.55f, .05f, .06f), .35f));
            // Gate 2: pedestrian gate on Market Street, open
            d.Block("Gate 2 post S", new Vector3(-4f, 1.3f, -33f), new Vector3(.4f, 2.6f, .4f), Vector3.zero, green);
            d.Block("Gate 2 post N", new Vector3(-4f, 1.3f, -29f), new Vector3(.4f, 2.6f, .4f), Vector3.zero, green);
            d.Block("Gate 2 leaf", new Vector3(-5.5f, 1f, -29.2f), new Vector3(3f, 2f, .1f), Vector3.zero, green);
        }

        /// <summary>WP9b: the real upgrades of the three Home sites (0 HQ, 1 supply yard, 2 training ground), one
        /// hidden group per level ("HomeSet_{site}_L{level}", cumulative), a WP12 dashed outline per site
        /// ("HomeOutline_{site}", shown only while selected or building) and the HOME TERRITORY area label over
        /// Gate 1. HomeTerritorySystem switches them at runtime; inactive objects are not merged by NewCityCombine.</summary>
        /// <summary>WP9b step 5: street dressing per corner, read the way the references read territory. Each
        /// "TurfSet_*" sits on the backend corner point (CityGameplay.Locations[site] + the turf offset) and holds an "Ours"
        /// group (red bunting, club flags, painted kerbs) and a "Rival" group (the same in rival blue). Both start
        /// inactive; StreetTurfDirector switches them from the existing corner ownership (no new save data).</summary>
        static void TurfSets(Dresser d, params (string name, float x, float z)[] corners)
        {
            if (d == null) return;
            Physics.SyncTransforms();   // raycasts below find the walls built earlier in this pass
            var root = new GameObject("Turf dressing (WP9b)").transform; root.SetParent(d.Child("Turf dressing"), false);
            var metal = d.Lib("M_Metal_Galvanised") ?? d.Lib("M_Concrete");
            var white = d.Own("M_Flag_White", new Color(.92f, .92f, .9f), .2f);
            var home = d.Own("M_Stadium_Red", new Color(.70f, .08f, .09f), .3f);
            var rival = d.Own("M_Rival_Blue", new Color(.10f, .24f, .62f), .3f);
            foreach (var c in corners)
            {
                var set = new GameObject("TurfSet_" + c.name).transform; set.SetParent(root, false);
                set.position = new Vector3(c.x, 0, c.z);
                var centre = new Vector2(c.x, c.z);
                // pavement spots (off the road, clear of buildings) and kerb-line spots around the corner
                var clear = new List<Vector2>(); var kerb = new List<Vector2>();
                for (int r = 3; r <= 11; r += 2)
                    for (int a = 0; a < 24; a++)
                    {
                        var p = centre + new Vector2(Mathf.Cos(a * Mathf.PI / 12), Mathf.Sin(a * Mathf.PI / 12)) * r;
                        if (d.OnRoad(p) || d.Blocked(p, .4f)) continue;
                        if (d.OnRoad(p, .7f)) { if (r <= 7) kerb.Add(p); } else clear.Add(p);
                    }
                clear = clear.OrderBy(p => (p - centre).sqrMagnitude).ToList();
                foreach (var (side, team) in new[] { ("Ours", home), ("Rival", rival) })
                {
                    var g = new GameObject(side).transform; g.SetParent(set, false); g.gameObject.SetActive(false);
                    void B(string n, Vector3 at, Vector3 size, Material m, float yaw = 0)
                    { var go = d.Block(n, at, size, new Vector3(0, yaw, 0), m); if (go) go.transform.SetParent(g, true); }
                    // painted kerbs: 1 m strips on the kerb line itself, alternating team colour and white
                    var kerbSpots = new List<Vector2>();
                    foreach (var k in kerb)
                        if (d.KerbLine(k, out var at, out bool alongX) && kerbSpots.TrueForAll(s => (s - at).sqrMagnitude > 1.2f) && kerbSpots.Count < 14)
                        {
                            kerbSpots.Add(at);
                            B("Kerb paint " + kerbSpots.Count, new Vector3(at.x, .13f, at.y), new Vector3(1f, .05f, .32f), kerbSpots.Count % 2 == 0 ? team : white, alongX ? 0 : 90);
                        }
                    // tags on the nearest walls and scarves hung in the first-floor windows above them
                    int tags = 0;
                    for (int a = 0; a < 16 && tags < 3; a++)
                    {
                        var dir = new Vector3(Mathf.Cos(a * Mathf.PI / 8), 0, Mathf.Sin(a * Mathf.PI / 8));
                        if (!Physics.Raycast(new Vector3(c.x, 1.4f, c.z), dir, out var hit, 16f) || Mathf.Abs(hit.normal.y) > .3f) continue;
                        if (hit.collider.GetComponentInParent<Transform>().name.Contains("Turf")) continue;
                        float wy = Mathf.Atan2(hit.normal.x, hit.normal.z) * Mathf.Rad2Deg; var face = hit.point + hit.normal * .04f;
                        B("Wall tag " + tags, new Vector3(face.x, 1.3f, face.z), new Vector3(1.6f, .8f, .03f), team, wy);
                        B("Wall tag stripe " + tags, new Vector3(face.x, 1.3f, face.z) + hit.normal * .01f, new Vector3(1.2f, .16f, .03f), white, wy);
                        var along = Quaternion.Euler(0, wy, 0) * Vector3.right;
                        for (int s = 0; s < 5; s++)
                            B("Window scarf " + tags + "." + s, new Vector3(face.x, 4.2f, face.z) + along * (s - 2) * .3f, new Vector3(.3f, .24f, .03f), s % 2 == 0 ? team : white, wy);
                        tags++;
                    }
                    // two club flags on poles, then bunting strung across between the two farthest-apart pavement spots
                    var picks = clear.Take(2).ToList();
                    foreach (var p in picks)
                    {
                        B("Flag pole", new Vector3(p.x, 3f, p.y), new Vector3(.12f, 6f, .12f), metal);
                        B("Flag", new Vector3(p.x + .8f, 5.3f, p.y), new Vector3(1.5f, .9f, .04f), team);
                        B("Flag band", new Vector3(p.x + .8f, 5.3f, p.y), new Vector3(1.52f, .2f, .05f), white);
                    }
                    var a0 = clear.FirstOrDefault(); var a1 = clear.Where(p => (p - a0).magnitude is > 7f and < 16f)
                        .OrderByDescending(p => d.OnRoad((p + a0) * .5f) ? 1 : 0).ThenBy(p => (p - centre).sqrMagnitude).FirstOrDefault();
                    if (clear.Count > 0 && a1 != default)
                    {
                        var from = new Vector3(a0.x, 5.6f, a0.y); var to = new Vector3(a1.x, 5.6f, a1.y);
                        float yaw = Mathf.Atan2(to.x - from.x, to.z - from.z) * Mathf.Rad2Deg; float len = Vector3.Distance(from, to);
                        B("Bunting pole A", new Vector3(a0.x, 2.9f, a0.y), new Vector3(.1f, 5.8f, .1f), metal);
                        B("Bunting pole B", new Vector3(a1.x, 2.9f, a1.y), new Vector3(.1f, 5.8f, .1f), metal);
                        B("Bunting line", (from + to) * .5f, new Vector3(.03f, .03f, len), metal, yaw);
                        int n = Mathf.Max(4, Mathf.RoundToInt(len / .8f));
                        for (int i = 1; i < n; i++)
                        {
                            var at = Vector3.Lerp(from, to, i / (float)n) + Vector3.down * (.25f + .35f * Mathf.Sin(Mathf.PI * i / n));
                            B("Bunting pennant " + i, at, new Vector3(.04f, .42f, .42f), i % 2 == 0 ? team : white, yaw + 45f);
                        }
                    }
                }
            }
        }

        static void HomeUpgradeSets(Dresser d)
        {
            var root = new GameObject("Home upgrades (WP9b)").transform; root.SetParent(d.Child("Home upgrades"), false);
            Transform Set(int site, int level, Vector2 centre)
            {
                var t = new GameObject($"HomeSet_{site}_L{level}").transform; t.SetParent(root, false);
                t.position = new Vector3(centre.x, 0, centre.y); return t;
            }
            void Add(Transform set, GameObject go) { if (go) go.transform.SetParent(set, true); }
            GameObject B(Transform set, string n, float x, float y, float z, float sx, float sy, float sz, Material m, float yaw = 0)
            { var go = d.Block(n, new Vector3(x, y, z), new Vector3(sx, sy, sz), new Vector3(0, yaw, 0), m); Add(set, go); return go; }

            var brick = d.Lib("M_Brick_Red") ?? d.Lib("M_Brick_Brown");
            var concrete = d.Lib("M_Concrete");
            var metal = d.Lib("M_Metal_Galvanised") ?? concrete;
            var roof = d.Own("M_Roof_Felt", new Color(.16f, .17f, .19f), .15f);
            var shutter = d.Own("M_Shutter_Grey", new Color(.55f, .57f, .6f), .35f);
            var red = d.Own("M_Stadium_Red", new Color(.70f, .08f, .09f), .3f);
            var firm = d.Own("M_Firm_Red", new Color(.55f, .05f, .06f), .35f);
            var canvas = d.Own("M_Ring_Canvas", new Color(.15f, .25f, .55f), .2f);
            var tarp = d.Own("M_Tarp_Green", new Color(.12f, .3f, .18f), .2f);
            var wood = d.Own("M_Pallet_Wood", new Color(.55f, .4f, .24f), .1f);
            var glow = d.Lib("M_Emissive_Lights") ?? d.Own("M_Lamp_Glow", new Color(1f, .85f, .55f), .5f, new Color(1f, .8f, .45f));
            var ext = PadHqExtension.center; var sup = PadSupply.center; var trn = PadTraining.center;

            // ---- site 0: HQ (the kit Supporters Club is level 1)
            Set(0, 1, ext);
            var hq2 = Set(0, 2, ext);
            Add(hq2, d.Flag(-45.5f, -35.2f, 180f)); Add(hq2, d.Flag(-33.5f, -35.2f, 180f));
            Add(hq2, d.Sign("RIVERSIDE FIRM", new Vector3(-39.5f, 4.9f, -36.9f), 180f, .55f, Color.white, new Vector2(6f, .9f), firm));
            for (int i = 0; i < 3; i++) B(hq2, "HQ wall lamp " + i, -44f + i * 4.5f, 3.4f, -36.9f, .35f, .25f, .25f, glow);
            var hq3 = Set(0, 3, ext);
            B(hq3, "Function room", ext.x, 1.7f, ext.y, 15f, 3.4f, 2.9f, brick);
            B(hq3, "Function room roof", ext.x, 3.48f, ext.y, 15.4f, .16f, 3.3f, roof);
            B(hq3, "Function room windows", ext.x, 1.9f, PadHqExtension.yMax + .03f, 11f, .9f, .06f, glow);
            B(hq3, "Function room door", ext.x + 5.8f, 1.1f, PadHqExtension.yMax + .03f, 1.2f, 2.2f, .08f, firm);
            for (int i = 0; i < 7; i++) B(hq3, "Bunting " + i, -46f + i * 2.2f, 4.4f, -32.6f, .5f, .4f, .04f, i % 2 == 0 ? red : d.Own("M_Flag_White", new Color(.92f, .92f, .9f), .2f));
            B(hq3, "Yard floodlight pole", -33f, 3f, -33.4f, .18f, 6f, .18f, metal);
            B(hq3, "Yard floodlight head", -33f, 6.1f, -33.1f, .9f, .4f, .5f, glow, 0);

            // ---- site 1: supply yard, lock-ups along the Victoria Street wall
            var s1 = Set(1, 1, sup);
            for (int i = 0; i < 2; i++)
            {
                float x = PadSupply.xMin + 2.6f + i * 4.6f;
                B(s1, "Lock-up " + i, x, 1.4f, -44.4f, 4.4f, 2.8f, 5.2f, brick);
                B(s1, "Lock-up roof " + i, x, 2.86f, -44.4f, 4.6f, .14f, 5.5f, roof);
                B(s1, "Lock-up door " + i, x, 1.15f, -41.77f, 3.2f, 2.3f, .06f, shutter);
            }
            for (int i = 0; i < 3; i++) B(s1, "Pallet " + i, PadSupply.xMax - 2.2f, .07f + i * .15f, -44.5f, 1.2f, .13f, 1f, wood);
            var s2 = Set(1, 2, sup);
            B(s2, "Lock-up 2", PadSupply.xMin + 11.8f - 2.2f, 1.4f, -44.4f, 2.6f, 2.8f, 5.2f, brick);
            Add(s2, d.KitPiece("Areas_A5_A8", "Container_20ft_Green", new Vector3(PadSupply.xMin + 1.5f, 0, -36.6f), 90f, Vector3.one));
            B(s2, "CCTV mast", PadSupply.xMax - .8f, 3.5f, PadSupply.yMax - .8f, .16f, 7f, .16f, metal);
            B(s2, "CCTV floodlight", PadSupply.xMax - .8f, 7.1f, PadSupply.yMax - 1.1f, .8f, .35f, .45f, glow);
            var s3 = Set(1, 3, sup);
            Add(s3, d.KitPiece("Vehicles", "Car_Estate_Green", new Vector3(PadSupply.xMax - 3.2f, 0, -38.6f), 90f, Vector3.one));
            for (int i = 0; i < 4; i++) B(s3, "Crate " + i, PadSupply.xMin + 8f + (i % 2) * 1.1f, .45f + (i / 2) * .9f, -40.2f, 1f, .9f, 1f, wood);
            Add(s3, d.Sign("FIRM SUPPLIES", new Vector3(PadSupply.xMin + 4.9f, 3.5f, -47.1f), 0f, .45f, Color.white, new Vector2(4.4f, .7f), firm));

            // ---- site 2: training ground, a boxing ring growing into a gym hall
            var t1 = Set(2, 1, trn);
            float rx = trn.x - 1.5f, rz = trn.y;
            B(t1, "Ring floor", rx, .45f, rz, 6f, .9f, 6f, canvas);
            foreach (var (cx, cz) in new[] { (-1, -1), (1, -1), (-1, 1), (1, 1) }) B(t1, "Ring post", rx + cx * 2.9f, 1.4f, rz + cz * 2.9f, .2f, 1.9f, .2f, red);
            for (int h = 0; h < 3; h++)
            {
                float y = 1.35f + h * .35f;
                B(t1, "Rope N", rx, y, rz + 2.9f, 5.8f, .05f, .05f, red); B(t1, "Rope S", rx, y, rz - 2.9f, 5.8f, .05f, .05f, red);
                B(t1, "Rope E", rx + 2.9f, y, rz, .05f, .05f, 5.8f, red); B(t1, "Rope W", rx - 2.9f, y, rz, .05f, .05f, 5.8f, red);
            }
            float bx = PadTraining.xMax - 2.2f;
            B(t1, "Bag frame post A", bx, 1.3f, rz - 2.2f, .14f, 2.6f, .14f, metal); B(t1, "Bag frame post B", bx, 1.3f, rz + 2.2f, .14f, 2.6f, .14f, metal);
            B(t1, "Bag frame bar", bx, 2.6f, rz, .14f, .14f, 4.5f, metal);
            B(t1, "Punch bag A", bx, 1.55f, rz - 1f, .45f, 1.1f, .45f, firm); B(t1, "Punch bag B", bx, 1.55f, rz + 1f, .45f, 1.1f, .45f, firm);
            B(t1, "Weights bench", trn.x - 1.5f, .3f, PadTraining.yMin + 1f, 1.8f, .6f, .5f, metal);
            var t2 = Set(2, 2, trn);
            foreach (var (cx, cz) in new[] { (-1, -1), (1, -1), (-1, 1), (1, 1) }) B(t2, "Canopy post", rx + cx * 4f, 2.1f, rz + cz * 4f, .16f, 4.2f, .16f, metal);
            B(t2, "Canopy", rx, 4.25f, rz, 8.6f, .08f, 8.6f, tarp);
            B(t2, "Canopy lamp A", rx - 2f, 4.1f, rz, .5f, .12f, .5f, glow); B(t2, "Canopy lamp B", rx + 2f, 4.1f, rz, .5f, .12f, .5f, glow);
            var t3 = Set(2, 3, trn);
            B(t3, "Gym hall", trn.x, 2.6f, trn.y, PadTraining.width - .8f, 5.2f, PadTraining.height - .8f, metal);
            B(t3, "Gym hall roof", trn.x, 5.28f, trn.y, PadTraining.width - .4f, .16f, PadTraining.height - .4f, roof);
            B(t3, "Gym hall door", PadTraining.xMax - .38f, 1.3f, trn.y + 2f, .06f, 2.6f, 2.4f, shutter);
            Add(t3, d.Sign("RIVERSIDE BOXING", new Vector3(PadTraining.xMax - .36f, 3.9f, trn.y - 1.2f), -90f, .5f, Color.white, new Vector2(5.4f, .8f), firm));

            foreach (Transform set in root) set.gameObject.SetActive(false);

            // ---- WP12 outlines (shown only while a site is selected or building) and the HOME TERRITORY label
            var edge = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/NewCity/UI/Prefabs/World/UI_AreaEdge.prefab");
            var label = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/NewCity/UI/Prefabs/World/UI_Label_Area.prefab");
            var outlines = new[] { (0, new Vector2(-39.5f, -40.5f), 8.5f), (1, sup, 6.6f), (2, trn, 5.6f) };
            foreach (var (site, c, radius) in outlines)
            {
                if (!edge) break;
                var go = (GameObject)PrefabUtility.InstantiatePrefab(edge, root); go.name = "HomeOutline_" + site;
                go.transform.position = new Vector3(c.x, .12f, c.y);
                var ring = go.GetComponent<HooliganManager.NewCity.UI.WorldUIRing>();
                if (ring) { ring.overrideColour = false; ring.Set(HooliganManager.NewCity.UI.WorldUITeam.Home, radius); }
                go.SetActive(false);
            }
            if (label)
            {
                var go = (GameObject)PrefabUtility.InstantiatePrefab(label, root); go.name = "HomeTerritoryLabel";
                go.transform.position = new Vector3(-13f, 5.4f, -49.6f);
                var l = go.GetComponent<HooliganManager.NewCity.UI.WorldUILabel>();
                if (l) l.Set("HOME TERRITORY", -1, HooliganManager.NewCity.UI.WorldUITeam.Home, "icon_home");
                go.SetActive(false);
            }
        }

        static void MarketStreet(Greybox g)
        {
            var d = g.Dress;
            // WP8 part 4: High Street frontages become kit shop rows (ground-floor shops, flats above)
            if (d != null) d.ShopRows.UnionWith(new[] { "UMW S", "LMW N", "Crown row", "LME N", "W2 S", "W3 N", "E2 S", "E3 N" });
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
            if (d != null)
            {
                // WP8 part 5: the kit church (Church_StMarys, Blender) faces Mill Lane, tower at the west end by the
                // Church Street corner; collider-only footprints match its tower, nave, chancel and porch
                foreach (var (n, x1, z1, x2, z2, h) in new[] { ("St Mary's tower", -53f, 75.5f, -46.5f, 82f, 17f), ("St Mary's nave", -46.5f, 73f, -29f, 84.5f, 8.5f),
                                                                 ("St Mary's chancel", -29f, 75f, -23f, 82.5f, 7f), ("St Mary's porch", -44.3f, 70f, -40.7f, 73f, 3.6f) })
                    Greybox.StripVisual(g.Building(n, x1, z1, x2, z2, h, GB.Church));
                var church = d.KitPiece("Buildings", "Church_StMarys", new Vector3(-53, 0, 73), 0f, Vector3.one);
                if (church) church.name = "Church_StMarys";
            }
            else
            {
                g.Building("St Mary's nave", -48, 78, -24, 92, 13f, GB.Church, "ST MARY'S CHURCH");
                g.Building("St Mary's tower", -53, 74, -45, 82, 34f, GB.Church);
            }
            g.Row("N1 S", -16, 70, 61, 79, 3);
            g.Row("N1 N", -53, 91, -16, 100, 2);
            g.Row("N1 N2", -16, 91, 61, 100, 2);

            // Upper mid-west (x -53..-4, z 10..54): shops face south onto High Street.
            Shop(g, "Patel's Corner Shop", -53, -45, "PATEL'S", new Color(.12f, .3f, .55f));
            Shop(g, "Harbourne Bakery", -45, -38, "BAKERY", new Color(.45f, .25f, .12f));
            Shop(g, "Sal's Pizza", -38, -31, "SAL'S PIZZA", new Color(.1f, .42f, .2f));
            Shop(g, "Launderette", -31, -24, "LAUNDERETTE", new Color(.2f, .45f, .6f));
            g.Row("UMW S", -24, 10, -4, 19, 3);
            g.Row("UMW W", -53, 22, -44, 45, 3);
            g.Row("UMW E", -13, 19, -4, 45, 2, 5f, Facing.East);
            g.Row("UMW N", -53, 45, -4, 54, 2, 5f, Facing.North);

            // Upper mid-east (x 14..61, z 10..54): The Crown on the Market Cross corner, more shops.
            if (d != null)
            {
                // kit Crown faces Market Street with its chamfered corner door on the High Street corner, beer garden to the north
                Greybox.StripVisual(g.Building("The Crown", 14, 10, 26.2f, 30.7f, 8.6f, GB.Pub));
                d.KitPiece("Buildings", "Pub_TheCrown", new Vector3(14, 0, 30.7f), 90f, Vector3.one);
                d.Sign("THE CROWN", new Vector3(13.25f, 3.95f, 16.7f), 90f, .95f, new Color(1f, .84f, .55f), new Vector2(8.6f, 1.25f), d.Own("M_Sign_Board", new Color(.07f, .07f, .08f), .4f));
                g.Row("Crown row", 26.2f, 10, 38, 19, 2);
            }
            else {
            g.Building("The Crown", 14, 10, 30, 24, 8.6f, GB.Pub, "THE CROWN");
            g.Zone("Crown beer garden", 30, 10, 38, 22, GB.Grass, .05f);
            g.Fence("Beer garden S", 30, 10.2f, 38, 10.2f, 1f);
            }
            Shop(g, "The Golden Fry", 38, 45, "GOLDEN FRY", new Color(.75f, .55f, .08f));
            Shop(g, "Corner Cafe", 45, 52, "CORNER CAFE", new Color(.55f, .12f, .15f));
            Shop(g, "Ladbrook", 52, 61, "LADBROOK", new Color(.05f, .2f, .45f));
            g.Row("UME W", 14, d != null ? 31 : 24, 23, 45, 3);
            g.Row("UME E", 52, 22, 61, 45, 2, 5f, Facing.East);
            g.Row("UME N", 14, 45, 61, 54, 2, 5f, Facing.North);

            // Lower mid-west (x -53..-4, z -49..-10): Firm HQ faces Victoria Street, yards behind.
            g.Row("LMW N", -53, -19, -15, -10, 2, 5f, Facing.North);
            g.Zone("Market Cross square", -15, -22, -4, -10, GB.Plaza, .05f);
            var cross = g.Prop("Market cross", -9.5f, -19.5f, new Vector3(2.2f, 7.5f, 2.2f), GB.Church);
            if (d != null)
            {
                // stepped base, shaft and head of an old market cross (collider stays as the greybox block)
                Greybox.StripVisual(cross); var st = d.Lib("M_Stone_Trim");
                d.Block("Market cross step 1", new Vector3(-9.5f, .25f, -19.5f), new Vector3(3.4f, .5f, 3.4f), Vector3.zero, st);
                d.Block("Market cross step 2", new Vector3(-9.5f, .7f, -19.5f), new Vector3(2.4f, .4f, 2.4f), Vector3.zero, st);
                d.Block("Market cross plinth", new Vector3(-9.5f, 1.4f, -19.5f), new Vector3(1.1f, 1f, 1.1f), Vector3.zero, st);
                d.Block("Market cross shaft", new Vector3(-9.5f, 4.2f, -19.5f), new Vector3(.45f, 4.6f, .45f), new Vector3(0, 45, 0), st);
                d.Block("Market cross arm", new Vector3(-9.5f, 6.1f, -19.5f), new Vector3(1.5f, .35f, .35f), new Vector3(0, 45, 0), st);
            }
            if (d != null)
            {
                // kit supporters' club on Victoria Street, its walled yard behind it is the training yard; terraces fill the rest of the plot
                Greybox.StripVisual(g.Building("Firm HQ (Riverside Supporters Club)", -47, -49, -32, -37, 7.2f, GB.HQ));
                d.KitPiece("Buildings", "HQ_SupportersClub", new Vector3(-47, 0, -49), 0f, Vector3.one);
                d.Sign("FIRM HQ", new Vector3(-39.5f, 6.4f, -49.45f), 0f, .8f, Color.white, new Vector2(6.5f, 1.15f), d.Own("M_Firm_Red", new Color(.55f, .05f, .06f), .35f));
            }
            else g.Building("Firm HQ (Riverside Supporters Club)", -47, -49, -32, -37, 7.2f, GB.HQ, "FIRM HQ");
            FirmYard(g, d);   // WP9b: the Home territory lot behind the HQ (replaces the HQ row, LMW S2/E and the old yards)

            // Lower mid-east (x 14..61, z -49..-10).
            g.PerimeterBlock("LME", 14, -49, 61, -10);

            // ---- gameplay points
            g.Point(A1_HQ, P.HQ, "FIRM HQ", -31, -51, 6f, Vector3.zero, 0, A1_TrainingYard, A1_SupplyYard);
            g.Point(A1_TrainingYard, P.Yard, "Training yard", -45, -28, 6f, new Vector3(14, 0, 10));
            g.Point(A1_SupplyYard, P.Yard, "Supply yard", -24, -41, 6f, new Vector3(12, 0, 12));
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

            if (d != null) DressMarketStreet(d);
            TurfSets(d, ("MarketCross", 2f, -6f), ("ChurchStreet", -59f, 79.5f), ("AlbertRoad", 72.5f, -42.5f));   // WP9b step 5: on the turf corner points
        }

        /// <summary>A named shop plot on the north side of High Street (front at z 10): greybox box, or kit shop + fascia sign when dressed.</summary>
        static void Shop(Greybox g, string name, float x1, float x2, string label, Color board)
        {
            if (g.Dress == null) { g.Building(name, x1, 10, x2, 22, Shop3, GB.Shop, label); return; }
            Greybox.StripVisual(g.Building(name, x1, 10, x2, 22, Shop3, GB.Shop));
            g.Dress.NamedShop(label, x1, x2, 10, 3, board);
        }

        /// <summary>WP8 part 4 visual-only dressing for A1 (no colliders: points, routes and NavMesh stay as designed).</summary>
        static void DressMarketStreet(Dresser d)
        {

            // trees: churchyard, Market Cross, the corners and the side streets
            int seed = 51;
            foreach (var t in new[] { V(-22, 74), V(-22, 96), V(-30, 97), V(-40, 97), V(-52, 97), V(-14, -13), V(-14, -22),
                                      V(-58, 30), V(-58, -30), V(66, 30), V(66, -30), V(-66, 80), V(74, 84), V(9, 30), V(9, -30) })
                d.Tree(t.x, t.y, 1f, seed++);
            foreach (var p in new[] { V(-6, -12), V(-12, -24) }) d.Nature("Planter_Bush", p.x, p.y, 0f);
            foreach (var b in new[] { V(-12, -16), V(-6, -22) }) d.Prop("Bench", b.x, b.y, 90f);
            d.Prop("Bus_Stop", -40f, -6.2f, 0f);
            d.Prop("Bus_Stop", 30f, 6.2f, 180f);

            // parked cars on the side streets, clear of the junctions; police car at its stop on High Street
            string[] cars = { "Car_Hatchback_Red", "Car_Saloon_Grey", "Car_Estate_Silver", "Car_Hatchback_Blue", "Car_Saloon_Black", "Car_Estate_Green", "Car_Hatchback_Silver", "Car_Saloon_Maroon" };
            int k = 0;
            bool Clear(float v, float[] at) { foreach (var a in at) if (Mathf.Abs(v - a) < 12f) return false; return true; }
            var crossX = new[] { -62f, 5f, 70f }; var crossZ = new[] { -58f, 0f, 62f };
            for (float x = -112f; x < 115f; x += 9.5f, k++)
            {
                if (k % 3 == 2) continue;
                if (Clear(x, crossX)) d.Vehicle(cars[k % cars.Length], x, -53.4f, 90f);       // Victoria Street, north kerb
                if (Clear(x + 4, crossX) && k % 2 == 0) d.Vehicle(cars[(k + 3) % cars.Length], x + 4, 65.6f, -90f);   // Mill Lane
            }
            for (float z = -92f; z < 95f; z += 10f, k++)
            {
                if (k % 3 == 2) continue;
                if (Clear(z, crossZ)) d.Vehicle(cars[k % cars.Length], 74.6f, z, 0f);          // Albert Road
                if (Clear(z + 3, crossZ) && k % 2 == 1) d.Vehicle(cars[(k + 5) % cars.Length], -66.6f, z + 3, 180f);   // Church Street
            }
            d.Vehicle("PoliceCar", -20f, 4.6f, 90f);
            d.Vehicle("Taxi_Cab", 9.4f, 24f, 0f);

            // people: regulars outside The Crown, the firm gathering at the HQ, stewards-free High Street
            int[] cheer = { 0, 1, 4, 5, 6, 7 }, idle = { 5, 1, 0 };
            d.Crowd("Home: The Crown", HooliganManager.NewCity.CityCrowd.Kit.Home, Rect.MinMaxRect(8.5f, 12, 12.5f, 24), 14, new Vector3(14, 0, 18), idle, 61);
            d.Crowd("Home: firm at the HQ", HooliganManager.NewCity.CityCrowd.Kit.Home, Rect.MinMaxRect(-46, -56, -33, -51), 22, new Vector3(-39.5f, 0, -49), cheer, 62);
            d.Crowd("Home: Market Cross", HooliganManager.NewCity.CityCrowd.Kit.Home, Rect.MinMaxRect(-14, -24, -5, -12), 10, new Vector3(-9.5f, 0, -19.5f), idle, 63);
            d.PoliceLine("Police: High Street patrol", new Vector3(-24, 0, 6.2f), new Vector3(-16, 0, 6.2f), 3, Vector3.back, 1, 64);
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
            g.Point(A2_CameraStart, P.CameraStart, "Camera start", -68, 30, 2f);   // 19 Dec: ref 1 framing, Riverside Stadium upper right (was 12, 6: stadium upper left); the view clamp holds z at ~23 at the default zoom

            g.Route(A2_RouteHomeMain, "Home fans to the Main Gate", false,
                new[] { V(-125, -15), V(-60, -15), V(-25, -14), V(0, -4), V(20, 12), V(20, 18) }, A2_LaneWestHome, A2_GateMain);
            g.Route(A2_RouteHomeNorth, "Home fans to the North Gate", false,
                new[] { V(-125, 57), V(-72, 57), V(-58, 64), V(-58, 80), V(-46, 84) }, A2_LaneWestGate, A2_GateNorth);
            g.Route(A2_RouteAway, "Away fans to the East Gate", false,
                new[] { V(100, 115), V(97, 70), V(97, 26), V(96, 15), V(85, 14), V(72, 16), V(70, 18) }, A2_LaneNorthAway, A2_GateEast);
            g.Route(A2_RouteFanZone, "Fan zone loop", true,
                new[] { V(-12, -5), V(40, -5), V(40, 12), V(-12, 12) });

            if (d != null) DressStadiumQuarter(d);
            TurfSets(d, ("FanZone", 28f, 12f), ("StadiumApproach", 10f, 2f), ("EastGate", 80f, 26.5f));   // WP9b step 6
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
// WP6: stewards at the turnstiles, mounted police on the away approach by the East Gate pen            d.StewardLine("Stewards: Main Gate", new Vector3(14, 0, 15.2f), new Vector3(26, 0, 15.2f), 6, Vector3.back, 37);            d.StewardLine("Stewards: East Gate", new Vector3(62, 0, 16), new Vector3(70, 0, 16), 4, Vector3.back, 38);            d.StewardLine("Stewards: North Gate", new Vector3(-48.6f, 0, 80), new Vector3(-48.6f, 0, 88), 3, Vector3.left, 39);            d.Mounted("Mounted: East Gate approach", new Vector3(94, 0, 2), new Vector3(94, 0, 14), 3, Vector3.left, 40);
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
            var memorial = g.Prop("War memorial", -3, -2, new Vector3(3, 5, 3), GB.Civic);
            g.Building("Town Hall", -30, 39, 26, 62, 14f, GB.Civic, "TOWN HALL");
            g.Building("Town Hall clock tower", -6, 50, 2, 58, 31f, GB.Civic);

            var d = g.Dress;   // WP8 dressing (null = plain greybox)
            bool kit = d != null && d.HasPoliceKit;
            var police = g.Building("Harbourne Police Station", 43, -22, 66, 20, 11.5f, GB.Police, "POLICE STATION");
            g.Zone("Station yard", 66, -25, 100, 21, GB.Yard, .04f);
            var custody = g.Building("Custody block", 68, 12, 86, 21, 6.2f, GB.Police, "CUSTODY");
            // WP8: stable block sized to the WP4c kit (17.2 x 6.9 m, 4 stalls facing the yard)
            var stables = g.Building("Stable block", 88, -13.6f, 95, 3.6f, 6.2f, GB.Station, "STABLES");
            g.Fence("Yard wall S west", 66, -25, 79, -25, 2.4f);
            g.Fence("Yard wall S east", 87, -25, 100, -25, 2.4f);
            g.Fence("Yard wall N", 86, 21, 100, 21, 2.4f);
            g.Fence("Yard wall W south", 66, -25, 66, -22, 2.4f);
            g.Fence("Yard wall NW", 66, 21, 68, 21, 2.4f);
            // WP8: one row of 6 van bays (3.6 m) under the kit canopy, open towards the yard gate
            if (!kit)
                for (int i = 0; i <= 6; i++) g.Decal("Bay line", 66.3f + i * 3.6f, -4, 66.5f + i * 3.6f, 4, .06f, GB.Marking);
            if (kit)
            {
                foreach (var go in new[] { police, custody, stables, memorial }) Greybox.StripVisual(go);
                d.Memorial(-3, -2);
                // Police station front on Court Road (faces west), centred on the POLICE STATION point
                d.KitPiece("PoliceStation", "PoliceStation_Main", new Vector3(43, 0, 13), 90, Vector3.one);
                d.Row("Police station N wing", Rect.MinMaxRect(43, 13, 56, 20), 3, Facing.West, RowEnds.None);
                d.Row("Police station S wing", Rect.MinMaxRect(43, -22, 56, -11), 3, Facing.West, RowEnds.None);
                d.Row("Police station yard range", Rect.MinMaxRect(56.4f, -22, 66, 20), 3, Facing.East, RowEnds.Ends);
                d.Row("Custody block", Rect.MinMaxRect(68, 12, 86, 21), 2, Facing.South, RowEnds.Ends);
                d.KitPiece("PoliceStation", "PoliceStation_VanBays", new Vector3(66.2f, 0, -4), 0, Vector3.one);
                d.KitPiece("PoliceStation", "PoliceStation_Stables", new Vector3(88, 0, 3.6f), 90, Vector3.one);
                d.KitPiece("PoliceStation", "PoliceStation_YardGate", new Vector3(79, 0, -25), 0, new Vector3(.8f, 1, 1));
                d.KitRun("PoliceStation", "PoliceStation_YardWall_W10", new Vector3(100, 0, -25), new Vector3(100, 0, 21), 10f);
                d.Sign("POLICE", new Vector3(42.2f, 4.6f, 1), 90, .9f, Color.white, new Vector2(5.5f, 1.2f), d.Own("M_Police_Navy", new Color(.07f, .1f, .28f)));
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
                float x = 68.2f + i * 3.6f, z = 0f;   // WP8: six kit bays in one row under the canopy
                g.Point(A3_PoliceBay(i + 1), P.PoliceBay, "Bay " + (i + 1), x, z, 2f, new Vector3(3.4f, 0, 7.6f));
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

            if (d != null) DressCivicSquare(d);
        }

        /// <summary>WP8 visual-only dressing for A3 (no colliders: points, routes and NavMesh stay as designed).</summary>
        static void DressCivicSquare(Dresser d)
        {
            // police yard: five vans reversed into the kit bays (bay 6 empty), riot van and car by the gate
            for (int i = 0; i < 5; i++) d.Vehicle(i == 2 ? "PoliceRiotVan" : "PoliceVan", 68.2f + i * 3.6f, .6f, 180f);
            d.Vehicle("PoliceVan", 71.8f, -9.5f, 180f);         // two vans out on the apron, ready to go (the canopy hides the bays from the game camera)
            d.Vehicle("PoliceVan", 79f, -9.5f, 180f);
            d.Vehicle("PoliceCar", 74f, -17f, 90f);
            d.Vehicle("PoliceWaterCannon", 85f, -17f, 90f);
            d.Vehicle("PoliceCar", 37.6f, -14f, 0f);          // Court Road, outside the front door
            d.Vehicle("PoliceVan", 37.6f, 12f, 0f);
            d.Vehicle("PoliceCar", 61f, 24.4f, 90f);           // Hall Street, by the yard
            // buses in the bus station, parked cars on Union Street and Hall Street
            d.Vehicle("Bus_SingleDeck", -70f, -8f, 90f);
            d.Vehicle("Bus_SingleDeck", -66f, 4.6f, 90f);
            d.Vehicle("Bus_SingleDeck", -80f, -19f, 90f);
            string[] cars = { "Car_Hatchback_Red", "Car_Saloon_Grey", "Car_Estate_Silver", "Car_Hatchback_Blue", "Car_Saloon_Black", "Car_Estate_Green", "Car_Hatchback_Silver", "Car_Saloon_Maroon" };
            int k = 0;
            for (float x = -94f; x < 96f; x += 11.5f, k++)
            {
                if (Mathf.Abs(x + 40f) < 10f || Mathf.Abs(x - 34f) < 10f || k % 4 == 3) continue;
                d.Vehicle(cars[k % cars.Length], x, -38.6f, k % 2 == 0 ? 90f : -90f);
                if (k % 3 == 0 && Mathf.Abs(x - 70f) > 18f) d.Vehicle(cars[(k + 3) % cars.Length], x + 4f, 34.6f, -90f);
            }
            d.Vehicle("Taxi_Cab", -44.4f, 20f, 180f);
            d.Vehicle("Taxi_Cab", -44.4f, 26f, 180f);

            // Civic Square: trees and lamps round the edge, benches, flags at the town hall, police barriers on Court Road
            int seed = 31;
            foreach (var t in new[] { V(-28, -22), V(-14, -22), V(8, -22), V(22, -22), V(-28, 18), V(-14, 18), V(8, 18), V(22, 18), V(-28, -2), V(22, -2) })
                d.Tree(t.x, t.y, 1f, seed++);
            foreach (var l in new[] { V(-20, -10), V(14, -10), V(-20, 8), V(14, 8) }) d.Lamp(l.x, l.y);
            foreach (var b in new[] { V(-9, -8), V(3, -8), V(-9, 4), V(3, 4) }) d.Prop("Bench", b.x, b.y, b.y < 0 ? 0f : 180f);
            foreach (var p in new[] { V(-22, -14), V(16, -14), V(-22, 12), V(16, 12) }) d.Prop("Planter", p.x, p.y, 0f);
            foreach (var x in new[] { -24f, -12f, 8f, 20f }) d.Flag(x, 37.5f);
            d.Sign("TOWN HALL", new Vector3(-2, 10.5f, 38.9f), 0, 1.6f, Color.white, new Vector2(12, 2.2f), d.Lib("M_Stone_Trim"));
            d.Line("Barrier_Crowd_Police", new Vector3(30.5f, 0, -16), new Vector3(30.5f, 0, 10));
            d.Line("Barrier_Crowd", new Vector3(26.5f, 0, -24), new Vector3(26.5f, 0, -6));
            d.Prop("Police_Tent", 92f, 14f, 180f);
            d.Prop("Bus_Stop", -70f, 12f, 180f);

            // crowds: a home-firm protest in the square facing the police station, police lines in front of it
            int[] cheer = { 0, 1, 4, 5, 6, 7 }, taunt = { 2, 3, 5, 4 };
            d.Crowd("Home: protest in Civic Square", HooliganManager.NewCity.CityCrowd.Kit.Home, Rect.MinMaxRect(-6, -16, 16, 6), 70, new Vector3(43, 0, -1), taunt, 41);
            d.Crowd("Home: bus station", HooliganManager.NewCity.CityCrowd.Kit.Home, Rect.MinMaxRect(-62, -4, -50, 2), 18, new Vector3(-20, 0, -4), cheer, 42);
            d.PoliceLine("Police: Court Road line", new Vector3(32.5f, 0, -15), new Vector3(32.5f, 0, 9), 22, Vector3.left, 2, 43);
            d.PoliceLine("Police: station steps", new Vector3(41.4f, 0, -4.5f), new Vector3(41.4f, 0, 6.5f), 6, Vector3.left, 1, 44);
            d.PoliceLine("Police: yard briefing", new Vector3(70, 0, 7.5f), new Vector3(82, 0, 7.5f), 10, Vector3.back, 1, 45);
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
            var d = g.Dress;   // WP8 dressing (null = plain greybox)
            bool kit = d != null && d.HasStationKit;
            var strip = new List<GameObject>();

            // Railway (at grade, no bridge, no footbridge).
            // WP9b: the track bed is Not Walkable (crew walked along the rails), except the level crossing deck and a
            // ballast walkway from the east end of the island Platform 2 to the crossing (its only way off).
            foreach (var (x1, z1, x2, z2) in new[] { (-120f, 28f, 64f, 41.5f), (-120f, 47.5f, 64f, 58f), (-120f, 41.5f, -70f, 47.5f), (76f, 28f, 120f, 58f) })
            {
                var bed = g.Zone("Track bed", x1, z1, x2, z2, GB.Ballast, .08f);
                var mod = bed.AddComponent<Unity.AI.Navigation.NavMeshModifier>(); mod.overrideArea = true; mod.area = 1;
            }
            g.Zone("Track bed walkway", -70, 41.5f, 64, 47.5f, GB.Ballast, .08f);
            strip.Add(g.Zone("Platform 1", -70, 22, 50, 28, GB.Platform, .32f));
            strip.Add(g.Zone("Platform 2", -70, 41.5f, 50, 47.5f, GB.Platform, .32f));
            foreach (var zr in new[] { 30.8f, 32.3f, 36.8f, 38.3f, 51.5f, 53f })
            {
                strip.Add(g.Decal("Rail", -120, zr - .04f, 64, zr + .04f, .2f, GB.Rail));
                strip.Add(g.Decal("Rail", 76, zr - .04f, 120, zr + .04f, .2f, GB.Rail));
                strip.Add(g.Decal("Rail (crossing, flush)", 64, zr - .04f, 76, zr + .04f, .1f, GB.Rail));
            }
            strip.Add(g.Zone("Level crossing deck", 64, 28, 76, 58, GB.Asphalt, .09f));
            g.Fence("Railway fence S west", -120, 22, -44, 22, 2f);
            g.Fence("Railway fence S east", 36, 22, 61, 22, 2f);
            g.Fence("Railway fence S far", 79, 22, 120, 22, 2f);
            g.Fence("Railway fence N west", -120, 58, 61, 58, 2f);
            g.Fence("Railway fence N east", 79, 58, 120, 58, 2f);
            strip.Add(g.Prop("Crossing barrier S", 62.5f, 20.5f, new Vector3(.4f, 1.2f, .4f), GB.Barrier));
            strip.Add(g.Prop("Crossing barrier N", 77.5f, 59.5f, new Vector3(.4f, 1.2f, .4f), GB.Barrier));
            strip.Add(g.Decal("Crossing boom S", 64, 20.4f, 70, 20.6f, 1.1f, GB.Barrier));
            strip.Add(g.Decal("Crossing boom N", 70, 59.4f, 76, 59.6f, 1.1f, GB.Barrier));

            // WP8: station sized to the WP4c kit building (30.5 x 11.5 m, clock tower over the central
            // entrance). The booking-hall passage x -4..4 runs under the tower to platform 1; brick
            // wings either side fill the old footprint to the railway fence.
            strip.Add(g.Building("Station building W", -15, 10.5f, -4, 22, 9.4f, GB.Station, "HARBOURNE STATION"));
            strip.Add(g.Building("Station building E", 4, 10.5f, 15, 22, 9.4f, GB.Station));
            strip.Add(g.Decal("Clock tower", -3, 14, 3, 20, 21f, GB.Station));   // no collider: the passage stays open
            g.Row("Station wing W", -44, 6, -15, 22, 2, 5f, Facing.South, RowEnds.Ends);
            g.Row("Station wing E", 15, 6, 36, 22, 2, 5f, Facing.South, RowEnds.Ends);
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

            if (kit)
            {
                foreach (var go in strip) Greybox.StripVisual(go);
                d.KitPiece("Station", "Station_Building", new Vector3(-15.25f, 0, 10.5f), 0, Vector3.one);
                // platforms: kit 5 x 0.9 m scaled to the greybox 6 x 0.32 m so the walkable top is unchanged
                var plat = new Vector3(1, .32f / .9f, 1.2f);
                for (float x = -70; x < 50; x += 10)
                {
                    d.KitPiece("Station", "Station_Platform_W10", new Vector3(x, 0, 22), 0, plat);
                    d.KitPiece("Station", "Station_Platform_W10", new Vector3(x + 10, 0, 47.5f), 180, plat);
                }
                for (float x = -40; x < 40; x += 10) d.KitPiece("Station", "Station_PlatformCanopy_W10", new Vector3(x, .32f, 22), 0, Vector3.one);
                for (float x = -30; x < 30; x += 10) d.KitPiece("Station", "Station_PlatformCanopy_W10", new Vector3(x + 10, .32f, 47.5f), 180, Vector3.one);
                foreach (var x in new[] { -30f, 26f }) d.KitPiece("Station", "Station_NameBoard", new Vector3(x, .32f, 26.6f), 180, Vector3.one);
                foreach (var x in new[] { -20f, 34f }) d.KitPiece("Station", "Station_NameBoard", new Vector3(x, .32f, 42.9f), 0, Vector3.one);
                // two running lines through the level crossing, a goods siding with buffer stops each side of Station Road
                foreach (var zc in new[] { 31.55f, 37.55f })
                {
                    d.KitRun("Station", "Station_RailStraight_10m", new Vector3(-120, 0, zc), new Vector3(64, 0, zc), 10f);
                    d.KitRun("Station", "Station_RailStraight_10m", new Vector3(76, 0, zc), new Vector3(120, 0, zc), 10f);
                }
                d.KitRun("Station", "Station_RailStraight_10m", new Vector3(-120, 0, 52.25f), new Vector3(54, 0, 52.25f), 10f);
                d.KitPiece("Station", "Station_BufferStop", new Vector3(58, 0, 52.25f), 180, Vector3.one);
                d.KitRun("Station", "Station_RailStraight_10m", new Vector3(82, 0, 52.25f), new Vector3(120, 0, 52.25f), 10f);
                d.KitPiece("Station", "Station_BufferStop", new Vector3(78, 0, 52.25f), 0, Vector3.one);
                // level crossing: kit road 10 m / tracks 4 m apart, scaled to Station Road 12 m / tracks 6 m apart
                d.KitPiece("Station", "Station_LevelCrossing", new Vector3(64, 0, 31.55f), 0, new Vector3(1.2f, 1, 1.5f));
                foreach (var (p, yaw) in new[] { (new Vector3(63.16f, 1, 27.05f), 0f), (new Vector3(76.84f, 1, 42.05f), 180f) })
                {
                    var arm = d.KitPiece("Station", "Station_CrossingBarrierArm", p, yaw, Vector3.one);
                    if (arm) arm.transform.Rotate(0, 0, -85f, Space.Self);   // raised: the road is open (the boom runs along local -X)
                    // WP10: the arms come down for trains in Police mode, so they stay out of the static batches
                    if (arm) foreach (var t in arm.GetComponentsInChildren<Transform>(true)) GameObjectUtility.SetStaticEditorFlags(t.gameObject, StaticEditorFlags.ReflectionProbeStatic);
                }
            }

            g.Point(A4_ClockTower, P.Landmark, "Clock tower", 0, 4.5f, 4f);   // WP8: the kit tower stands over the entrance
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

            if (d != null) DressRailwayStationYard(d);
            TurfSets(d, ("TaxiRank", 68.5f, -1f), ("LevelCrossing", 60f, 48f), ("CrossingCorner", 69.5f, 67.6f));   // WP9b step 6
        }

        /// <summary>WP8 visual-only dressing for A4 (no colliders: points, routes and NavMesh stay as designed).</summary>
        static void DressRailwayStationYard(Dresser d)
        {
            // police: escort van in its bay, riot van and cars on Station Road, van at the crossing
            d.Vehicle("PoliceVan", 40f, -22f, 90f);
            d.Vehicle("PoliceRiotVan", 30f, -22f, 90f);
            d.Vehicle("PoliceCar", 73.6f, -10f, 180f);
            d.Vehicle("PoliceVan", 66.4f, 14f, 0f);
            d.Vehicle("PoliceCar", 66.4f, 64f, 0f);
            // taxi rank, bus and parked cars on Station Approach
            foreach (var z in new[] { -16f, -10.5f, -5f, .5f }) d.Vehicle("Taxi_Cab", 58.5f, z, 0f);
            d.Vehicle("Bus_SingleDeck", -30f, -30.4f, 90f);
            string[] cars = { "Car_Hatchback_Red", "Car_Saloon_Grey", "Car_Estate_Silver", "Car_Hatchback_Blue", "Car_Saloon_Black", "Car_Estate_Green", "Car_Hatchback_Silver", "Car_Saloon_Maroon" };
            int k = 0;
            for (float x = -114f; x < 116f; x += 11.5f, k++)
            {
                if (Mathf.Abs(x + 10f) < 9f || Mathf.Abs(x - 70f) < 10f || Mathf.Abs(x + 30f) < 8f || k % 4 == 3) continue;
                d.Vehicle(cars[k % cars.Length], x, -38.6f, k % 2 == 0 ? 90f : -90f);
            }
            for (float x = -100f; x < 50f; x += 13f, k++) if (k % 3 != 0) d.Vehicle(cars[k % cars.Length], x, 62.4f, -90f);

            // forecourt: trees, lamps, benches and planters clear of the away route; barrier lines funnel
            // arrivals from the booking hall towards the police escort and the taxi rank
            int seed = 61;
            foreach (var t in new[] { V(-32, -22), V(-20, -22), V(-8, -22), V(44, -23), V(52, 3), V(-32, 2) }) d.Tree(t.x, t.y, 1f, seed++);
            foreach (var l in new[] { V(-24, -4), V(24, -2), V(46, -14), V(-24, -18) }) d.Lamp(l.x, l.y);
            foreach (var b in new[] { V(-28, -10), V(-16, 3) }) d.Prop("Bench", b.x, b.y, 0f);
            foreach (var p in new[] { V(-12, 3), V(12, 3) }) d.Prop("Planter", p.x, p.y, 0f);
            // WP6 greenery: tree planters and hedges break up the open forecourt (clear of the away route and the police funnel)
            foreach (var p in new[] { V(-30, -14), V(-18, -14), V(-30, -4), V(36, -4), V(46, -4), V(46, -20), V(-14, -22), V(26, 2) }) d.Nature("Planter_Tree", p.x, p.y, 0f);
            foreach (var p in new[] { V(-22, 2), V(30, -14), V(52, -12) }) d.Nature("Planter_Bush", p.x, p.y, 0f);
            foreach (var x in new[] { -34f, -26f, -18f }) d.Nature("Hedge_Block", x, -24f, 0f);
            foreach (var t in new[] { V(-50, 4), V(-44, -22), V(30, 4), V(40, 4) }) d.Tree(t.x, t.y, 1f, seed++);
            d.Prop("Phone_Box", -34f, -6f, 90f);
            d.Prop("Post_Box", -34f, -12f, 90f);
            d.Line("Barrier_Crowd_Police", new Vector3(-6, 0, 5), new Vector3(-6, 0, -12));
            d.Line("Barrier_Crowd_Police", new Vector3(6, 0, 5), new Vector3(6, 0, -4));
            d.Line("Barrier_Crowd", new Vector3(14, 0, -24), new Vector3(36, 0, -24));
            d.Line("Barrier_Crowd_Police", new Vector3(62.5f, 0, 26), new Vector3(62.5f, 0, 20));
            d.Prop("Cone", 63f, 18f, 0f); d.Prop("Cone", 63f, 16f, 0f);

            // crowds: blue away firm off the train and on the forecourt, police escort lines
            int[] taunt = { 2, 3, 5, 4 }, walk = { 9 };
            d.Crowd("Away: platform 1 arrivals", HooliganManager.NewCity.CityCrowd.Kit.Rival, Rect.MinMaxRect(-14, 23, 14, 27.4f), 60, new Vector3(0, 0, 10), walk, 61);
            d.Crowd("Away: forecourt", HooliganManager.NewCity.CityCrowd.Kit.Rival, Rect.MinMaxRect(-4, -16, 22, -2), 70, new Vector3(0, 0, 20), taunt, 62);
            d.PoliceLine("Police: forecourt escort", new Vector3(-4, 0, -18.5f), new Vector3(24, 0, -18.5f), 16, Vector3.forward, 1, 63);
            d.PoliceLine("Police: booking hall", new Vector3(-7, 0, -13), new Vector3(-7, 0, 4), 8, Vector3.right, 1, 64);
            d.PoliceLine("Police: crossing", new Vector3(65, 0, 18), new Vector3(75, 0, 18), 8, Vector3.forward, 1, 65);
            d.PoliceLine("Police: platform 1", new Vector3(-14, .32f, 22.8f), new Vector3(14, .32f, 22.8f), 10, Vector3.forward, 1, 66);
        }
    }
}

    // ===================================================================================== 24 Dec A5-A8 (merged in here so Unity needs no new script file)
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
            var m = go.AddComponent<Unity.AI.Navigation.NavMeshModifier>(); m.overrideArea = true; m.area = 1;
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

            // 24 Dec gameplay layout (manager rules + area-visibility-audit): the camera sits SOUTH-WEST of what it
            // looks at, so tall blocks only on the north back edge; 2 floors (6.2 m) at most within 25 m of the A2
            // border (z < -75) and on the camera side of streets; key points on corners/open roads with 8-12 m
            // forecourts; blocks west of Stadium Road set back to x -72 so the road and its points stay visible.
            if (d != null) d.ShopRows.Add("S mid W");

            // ---- south band (A2 border): low only. SW: terrace on Estate Road, car park + garages by the arrival point
            g.Row("SW N a", -106, -61, -86, -52, 2, 5f, Facing.North, RowEnds.Ends);
            NorthEndHouse(g, "SW boarded 1", -86, -61, -81, -52, Facing.North);
            NorthEndHouse(g, "SW boarded 2", -81, -61, -76, -52, Facing.North);
            g.Row("SW N b", -76, -61, -70, -52, 2, 5f, Facing.North, RowEnds.Ends);
            g.Zone("SW car park", -100, -97, -70, -64, GB.Asphalt, .04f);
            LaterSolid(g, "SW garages 1", Rect.MinMaxRect(-110, -97, -104, -82), 2.6f, GB.Industrial, KitA58, "NorthEnd_Garages_W15", new Vector3(-104, 0, -97), -90f);
            LaterSolid(g, "SW garages 2", Rect.MinMaxRect(-110, -81, -104, -66), 2.6f, GB.Industrial, KitA58, "NorthEnd_Garages_W15", new Vector3(-104, 0, -81), -90f);
            // S mid: corner bookies/takeaway on Stadium Road x Estate Road, shops facing Stadium Road (arrival side)
            LaterSolid(g, "Corner bookies", Rect.MinMaxRect(-49, -61, -39, -51), 6.2f, GB.Shop, KitNorthEnd, "NorthEnd_CornerBookies", new Vector3(-49, 0, -51), 90f);
            g.Row("S mid W", -49, -91, -40, -61, 2, 5f, Facing.West, RowEnds.Ends);
            g.Row("S mid N", -36, -61, 12, -52, 2, 5f, Facing.North, RowEnds.Ends);
            g.Row("S mid E", 3, -91, 12, -64, 2, 5f, Facing.East, RowEnds.Ends);
            for (int i = 0; i < 2; i++)
            {
                float x = -38 + i * 16;
                LaterSolid(g, "S mid garages " + (i + 1), Rect.MinMaxRect(x, -97, x + 15, -91), 2.6f, GB.Industrial, KitA58, "NorthEnd_Garages_W15", new Vector3(x + 15, 0, -91), 180f);
            }
            // rec ground: kids' kickabout pitch, paths, garages on the lane behind
            g.Zone("Rec ground", 28, -88, 91, -49, GB.Grass, .05f);
            g.Zone("Rec path N", 30, -55, 89, -53, GB.Pavement, .07f);
            g.Zone("Rec path E", 85, -88, 87, -55, GB.Pavement, .07f);
            foreach (var r in new[] { Rect.MinMaxRect(42, -80, 78, -79.88f), Rect.MinMaxRect(42, -58.12f, 78, -58), Rect.MinMaxRect(42, -80, 42.12f, -58), Rect.MinMaxRect(77.88f, -80, 78, -58), Rect.MinMaxRect(59.94f, -80, 60.06f, -58) })
                g.Decal("Pitch line", r.xMin, r.yMin, r.xMax, r.yMax, .08f, GB.Marking);
            for (int i = 0; i < 3; i++)
            {
                float x = 31 + i * 16;
                LaterSolid(g, "Lock-up garages " + (i + 1), Rect.MinMaxRect(x, -97, x + 15, -91), 2.6f, GB.Industrial, KitA58, "NorthEnd_Garages_W15", new Vector3(x + 15, 0, -91), 180f);
            }
            g.Fence("Rec ground fence", 79, -97, 91, -97);

            // ---- middle band: terraces (set back from Stadium Road), the estate yard, the pub
            g.PerimeterBlock("W mid", -110, -31, -72, 16);
            g.Zone("Estate yard", -49, -31, 12, 16, GB.Yard, .04f);
            g.Zone("Estate ball court", -28, -27, -4, -3, GB.Asphalt, .06f);   // the yard's fight arena (crowd 20-40)
            foreach (var r in new[] { Rect.MinMaxRect(-28, -27, -4, -26.88f), Rect.MinMaxRect(-28, -3.12f, -4, -3), Rect.MinMaxRect(-28, -27, -27.88f, -3), Rect.MinMaxRect(-4.12f, -27, -4, -3), Rect.MinMaxRect(-28, -15.06f, -4, -14.94f) })
                g.Decal("Court line", r.xMin, r.yMin, r.xMax, r.yMax, .085f, GB.Marking);
            g.Zone("Estate car park", -47, -28, -31, 6, GB.Asphalt, .06f);
            for (int i = 0; i < 2; i++)
            {
                float x = -47 + i * 16;
                LaterSolid(g, "Estate garages " + (i + 1), Rect.MinMaxRect(x, 9, x + 15, 15), 2.6f, GB.Industrial, KitA58, "NorthEnd_Garages_W15", new Vector3(x, 0, 9), 0f);
            }
            LaterSolid(g, "North End Arms", Rect.MinMaxRect(28, -31, 41, -20), 12f, GB.Pub, KitA58, "Pub_NorthEnd", new Vector3(28, 0, -31), 0f);
            g.Row("Pub row", 44, -31, 91, -22, 2, 5f, Facing.South, RowEnds.Ends);
            g.Row("Bramley back row a", 28, 7, 56, 16, 2, 5f, Facing.North, RowEnds.Ends);
            NorthEndHouse(g, "Bramley boarded", 56, 7, 61, 16, Facing.North);
            g.Row("Bramley back row b", 61, 7, 91, 16, 2, 5f, Facing.North, RowEnds.Ends);
            g.Zone("Pub car park", 28, -20, 58, 7, GB.Asphalt, .04f);           // the pub's back way in from Hope Street
            g.Zone("Back gardens", 60, -20, 91, 7, GB.Grass, .05f);

            // ---- north band: shops on Bramley Street, the estate green, car park; tall blocks only on the back edge
            g.PerimeterBlock("NW", -110, 32, -72, 100);
            g.Row("Bramley shops", -49, 32, 12, 41, 2, 5f, Facing.South, RowEnds.Ends);
            g.Row("Tower row", 28, 32, 91, 41, 2, 5f, Facing.South, RowEnds.Ends);
            g.Zone("Estate green", -49, 44, 58, 80, GB.Grass, .05f);
            g.Zone("Green path E-W", -49, 61, 58, 63, GB.Pavement, .07f);
            g.Zone("Green path N-S", 3, 44, 5, 80, GB.Pavement, .07f);
            g.Zone("Tower car park", 60, 46, 90, 80, GB.Asphalt, .04f);
            LaterSolid(g, "Estate block N", Rect.MinMaxRect(-45, 84, -9, 97), 13f, GB.TerraceAlt, KitA58, "NorthEnd_EstateBlock_4S", new Vector3(-45, 0, 84), 0f);
            LaterSolid(g, "Estate block back", Rect.MinMaxRect(-3, 84, 33, 97), 13f, GB.TerraceAlt, KitA58, "NorthEnd_EstateBlock_4S", new Vector3(-3, 0, 84), 0f);
            g.Row("North row", 36, 88, 47, 97, 2, 5f, Facing.South, RowEnds.Ends);
            LaterSolid(g, "Tower block", Rect.MinMaxRect(50, 82, 68, 98), 42f, GB.TerraceAlt, KitA58, "NorthEnd_TowerBlock_12S", new Vector3(50, 0, 82), 0f);

            g.Point(A6_TowerBlock, P.Landmark, "Tower block", 62, 72, 8f);
            g.Point(A6_PubNorthEnd, P.Pub, "North End Arms", 34.5f, -32.5f, 3f);
            g.Point(A6_CornerEstateYard, P.Corner, "ESTATE YARD", -16, -15, 5f);
            g.Point(A6_CornerRecGround, P.Corner, "REC GROUND", 60, -66, 5f);
            g.Point(A6_CornerBramley, P.Corner, "BRAMLEY SHOPS", -46, 30.5f, 3f);
            g.Point(A6_ShopCorner, P.Shop, "Bramley corner shop", -30, 30.5f, 2.5f);
            g.Point(A6_Arrival, P.Arrival, "AWAY ARRIVAL (from the stadium)", -58, -88, 6f);
            g.Point(A6_Extraction, P.Extraction, "EXTRACTION (Station Road)", 100, -88, 8f);
            g.Point(A6_PoliceBayEstate, P.PoliceBay, "Police vans (Estate Road)", -24, -35.3f, 3f, new Vector3(14, 0, 3.2f));
            g.Point(A6_PoliceBayStation, P.PoliceBay, "Police vans (Station Road)", 95.3f, -4, 3f, new Vector3(3.2f, 0, 14));
            g.Point(A6_LaneSouth, P.SpawnLane, "To the STADIUM", -58, -96, 6f);
            g.Point(A6_LaneRival, P.SpawnLane, "Their firm (north)", -58, 96, 6f);
            g.Point(A6_LaneEast, P.SpawnLane, "Station Road north", 100, 96, 6f);
            g.Point(A6_CameraStart, P.CameraStart, "Camera start", -10, -30, 2f);

            g.Route(A6_RouteLocals, "Locals to the pub", false, new[] { V(-58, -88), V(-58, -43), V(30, -43), V(34.5f, -32.5f) }, A6_Arrival, A6_PubNorthEnd);
            g.Route(A6_RouteEstate, "Estate yard loop", true, new[] { V(-30, -29), V(-2, -29), V(-2, -1), V(-30, -1) }, A6_CornerEstateYard);

            NorthEndPieces(g);
            if (d != null) DressNorthEnd(d);
        }

        // 24 Dec: the A6 pieces modelled for this area (Assets/NewCity/Art/Models/NorthEnd, build_area_pieces.py), each with a
        // greybox footprint that blocks the NavMesh (stripped when the model is placed). Pivot bottom centre; yaw 0 faces south.
        const string KitNorthEnd = "NorthEnd";
        static void NorthEndPiece(Greybox g, string name, string model, float x, float z, float yaw, Vector3 size)
        {
            var d = g.Dress;
            bool sideways = Mathf.Abs(Mathf.Abs(yaw) - 90f) < 1f;
            var foot = sideways ? new Vector3(size.z, size.y, size.x) : size;
            LaterBlocker(g, name, x, z, foot, 0f, d != null && d.KitPiece(KitNorthEnd, model, new Vector3(x, 0, z), yaw, Vector3.one));
        }

        /// <summary>Boarded-up terrace house (5 m module, 2 floors) in a row's slot; footprint like a row module.</summary>
        static void NorthEndHouse(Greybox g, string name, float x1, float z1, float x2, float z2, Facing f)
        {
            var r = Rect.MinMaxRect(x1, z1, x2, z2);
            LaterFrame(f, r, out var origin, out _, out float yaw, out _);
            LaterSolid(g, name, r, 2 * Greybox.Storey, GB.Terrace, KitNorthEnd, "NorthEnd_BoardedHouse_W5", origin, yaw);
        }

        /// <summary>Walkable dressing (bay markings, wall dishes, graffiti decals): model only, no footprint.</summary>
        static void NorthEndDecor(Greybox g, string model, float x, float z, float yaw)
        {
            g.Dress?.KitPiece(KitNorthEnd, model, new Vector3(x, 0, z), yaw, Vector3.one);
        }

        static readonly string[] NorthEndCars = { "Car_Hatchback_White", "Car_Saloon_Grey", "Car_Estate_Red", "Car_Hatchback_Silver", "Van_Panel_White", "Car_Saloon_Blue", "Car_Estate_Silver", "Car_Hatchback_Red" };

        /// <summary>6 bays (15 m) centred at (x, z), open to the aisle in the yaw direction; parks a car in some bays.</summary>
        static void NorthEndBays(Greybox g, float x, float z, float yaw, int seed)
        {
            NorthEndDecor(g, "NorthEnd_CarParkBays_6", x, z, yaw);
            var d = g.Dress; if (d == null) return;
            bool alongZ = Mathf.Abs(Mathf.Abs(yaw) - 90f) < 1f;
            for (int k = 0; k < 6; k++)
            {
                if ((seed * 7 + k * 3) % 5 >= 3) continue;   // ~60 % full
                float o = -6.25f + 2.5f * k;
                float cx = alongZ ? x : x + o, cz = alongZ ? z + o : z;
                d.Vehicle(NorthEndCars[(seed + k) % NorthEndCars.Length], cx, cz, yaw + ((seed + k) % 2 == 0 ? 0f : 180f));
            }
        }

        static void NorthEndPieces(Greybox g)
        {
            // estate yard frontage on Estate Road: low wall + railing, gate gap x -29..-9 for the yard crowd and the police line
            foreach (var x in new[] { -44f, -34f, -4f, 6f })
                NorthEndPiece(g, "Estate wall " + x, "NorthEnd_EstateWall_W10", x, -31.3f, 0f, new Vector3(10f, 2f, .45f));
            // rec ground: graffiti walls on Hope Street (west side) and Estate Road (north side, entry gap x 50..70)
            foreach (var z in new[] { -80f, -70f, -60f })
                NorthEndPiece(g, "Graffiti wall W " + z, "NorthEnd_GraffitiWall_W10", 28.6f, z, 90f, new Vector3(10f, 2.5f, .55f));
            foreach (var x in new[] { 40f, 80f })
                NorthEndPiece(g, "Graffiti wall N " + x, "NorthEnd_GraffitiWall_W10", x, -49.5f, 180f, new Vector3(10f, 2.5f, .55f));
            // kids' goals at both pitch ends (no footprint: thin posts), chain-link between the pitch and the garage lane
            NorthEndDecor(g, "NorthEnd_Goalposts", 42.3f, -69f, -90f);
            NorthEndDecor(g, "NorthEnd_Goalposts", 77.7f, -69f, 90f);
            foreach (var x in new[] { 33.5f, 38.5f, 43.5f, 48.5f, 58.5f, 63.5f, 68.5f, 73.5f })
                NorthEndPiece(g, "Rec chain-link " + x, "NorthEnd_ChainLink_W5", x, -88.3f, 0f, new Vector3(5f, 2f, .1f));

            // estate yard: car park (west), ball court (centre, the fight arena), playground (east), garages + bin stores (north)
            NorthEndBays(g, -44.5f, -19.5f, -90f, 1); NorthEndBays(g, -44.5f, -4.5f, -90f, 2);
            NorthEndBays(g, -33.5f, -19.5f, 90f, 3); NorthEndBays(g, -33.5f, -4.5f, 90f, 4);
            NorthEndPiece(g, "Burnt-out car (yard)", "NorthEnd_BurntCar", -39f, 3.5f, 10f, new Vector3(1.8f, 1.4f, 4.3f));
            NorthEndDecor(g, "NorthEnd_Goalposts", -16f, -26.6f, 180f);
            NorthEndDecor(g, "NorthEnd_Goalposts", -16f, -3.4f, 0f);
            NorthEndPiece(g, "Playground", "NorthEnd_Playground", 5.5f, -12f, 0f, new Vector3(12.3f, 1.2f, 10.3f));
            NorthEndPiece(g, "Bin store yard 1", "NorthEnd_BinStore", -8f, 12.5f, 0f, new Vector3(6.2f, 2.2f, 3.3f));
            NorthEndPiece(g, "Bin store yard 2", "NorthEnd_BinStore", 3f, 12.5f, 0f, new Vector3(6.2f, 2.2f, 3.3f));
            NorthEndDecor(g, "NorthEnd_GraffitiDecal", -40f, 15.02f, 180f);
            NorthEndDecor(g, "NorthEnd_GraffitiDecal", -22f, 15.02f, 180f);
            // spray paint on garage doors (pivot at the door line, facing out): throw-ups, crossed-out tags, stencils
            foreach (var (m, x, z, yaw) in new[] { ("_Tags", -103.98f, -90f, -90f), ("_Stencil", -103.98f, -71f, -90f), ("_Mix", -31f, -90.98f, 180f),
                                                   ("_Tags", -15f, -90.98f, 180f), ("", 40f, -90.98f, 180f), ("_Stencil", 70f, -90.98f, 180f),
                                                   ("_Tags", -40f, 8.98f, 0f), ("_Mix", -24f, 8.98f, 0f) })
                NorthEndDecor(g, "NorthEnd_GraffitiDecal" + m, x, z, yaw);

            // SW car park by the arrival point: bays, burnt-out car, chain-link on Stadium Road with an entrance gap
            NorthEndBays(g, -92.5f, -94.5f, 180f, 5); NorthEndBays(g, -77.5f, -94.5f, 180f, 6);
            NorthEndBays(g, -92.5f, -69.5f, 0f, 7); NorthEndBays(g, -77.5f, -69.5f, 0f, 8);
            NorthEndPiece(g, "Burnt-out car (SW)", "NorthEnd_BurntCar", -96f, -82f, 30f, new Vector3(1.8f, 1.4f, 4.3f));
            foreach (var z in new[] { -94.5f, -89.5f, -76f, -71f, -66f })
                NorthEndPiece(g, "SW chain-link " + z, "NorthEnd_ChainLink_W5", -67.5f, z, 90f, new Vector3(5f, 2f, .1f));

            // pub car park behind the North End Arms (second way in), back gardens behind a chain-link fence
            NorthEndBays(g, 43.5f, -17.5f, 180f, 9); NorthEndBays(g, 43.5f, 4.5f, 0f, 10);
            NorthEndPiece(g, "Bin store pub", "NorthEnd_BinStore", 31.5f, -17.5f, 180f, new Vector3(6.2f, 2.2f, 3.3f));
            foreach (var z in new[] { -17.5f, -12.5f, -0.5f, 4.5f })
                NorthEndPiece(g, "Pub yard chain-link " + z, "NorthEnd_ChainLink_W5", 59f, z, 90f, new Vector3(5f, 2f, .1f));

            // tower car park: three bay rows, chain-link on the green side (gap at the path), bin store by the tower
            foreach (var x in new[] { 67.5f, 82.5f })
            {
                NorthEndBays(g, x, 48.5f, 180f, 11 + (int)x); NorthEndBays(g, x, 60.5f, 0f, 12 + (int)x);
                NorthEndBays(g, x, 65.5f, 180f, 13 + (int)x); NorthEndBays(g, x, 77.5f, 0f, 14 + (int)x);
            }
            foreach (var z in new[] { 48.5f, 53.5f, 58.5f, 68.5f, 73.5f, 78.5f })
                NorthEndPiece(g, "Tower chain-link " + z, "NorthEnd_ChainLink_W5", 59.5f, z, 90f, new Vector3(5f, 2f, .1f));
            NorthEndPiece(g, "Bin store tower", "NorthEnd_BinStore", 74f, 85f, 0f, new Vector3(6.2f, 2.2f, 3.3f));

            // satellite dishes on the terraces' street fronts, graffiti on the estate block ends
            foreach (var z in new[] { -18f, -6f, 4f }) NorthEndDecor(g, "NorthEnd_SatelliteDish", -72f, z, -90f);
            foreach (var x in new[] { -101f, -93f, -73f }) NorthEndDecor(g, "NorthEnd_SatelliteDish", x, -52f, 180f);
            foreach (var x in new[] { 36f, 49f, 74f, 86f }) NorthEndDecor(g, "NorthEnd_SatelliteDish", x, 16f, 180f);
            NorthEndDecor(g, "NorthEnd_GraffitiDecal", -45.02f, 90.5f, 90f);
            NorthEndDecor(g, "NorthEnd_GraffitiDecal", 33.02f, 90.5f, -90f);
        }

        static void DressNorthEnd(Dresser d)
        {
            // heavy police, parked at the kerb (vans 2.4 m wide: centre 1.2 m off the kerb line, not in the lane)
            d.Vehicle("PoliceRiotVan", -30f, -35.3f, 90f);
            d.Vehicle("PoliceVan", -18f, -35.3f, 90f);
            d.Vehicle("PoliceVan", 95.3f, -10f, 0f);
            d.Vehicle("PoliceCar", 95.1f, 2f, 0f);
            d.Vehicle("PoliceCar", -53.1f, -70f, 0f);
            d.Line("Barrier_Crowd_Police", new Vector3(44, 0, -33), new Vector3(60, 0, -33));
            int k = 0;
            for (float x = -104f; x < 90f; x += 12f, k++)
            {
                if (Mathf.Abs(x + 58f) < 10f || Mathf.Abs(x - 20f) < 10f || k % 4 == 3) continue;
                d.Vehicle(NorthEndCars[k % NorthEndCars.Length], x, 27.95f, k % 2 == 0 ? 90f : -90f);
            }
            for (float x = -100f; x < 100f; x += 14f, k++)
                if (Mathf.Abs(x + 58f) > 10f && Mathf.Abs(x - 20f) > 10f && Mathf.Abs(x + 14f) > 12f && k % 3 != 0) d.Vehicle(NorthEndCars[k % NorthEndCars.Length], x, -44.95f, 90f);

            // wheelie bins by the bin stores and front doors, bollards in the estate wall's gate gap
            foreach (var p in new[] { V(-12, 11.5f), V(-11, 11.5f), V(7.5f, 11.5f), V(10, -28), V(29.5f, -14.5f), V(30.5f, -14.5f), V(80, 84), V(-95, -50.5f), V(-84, -50.5f), V(58.5f, 18) })
                d.Prop("Bin_Wheelie", p.x, p.y, 0f);
            foreach (var x in new[] { -26f, -19f, -12f }) d.Prop("Bollard", x, -31.3f, 0f);

            // trees: estate green, yard corners, rec ground, back gardens
            int seed = 101;
            foreach (var t in new[] { V(-30, 54), V(-10, 72), V(20, 54), V(40, 70), V(-40, 72), V(50, 52), V(-14, 4), V(9, 4), V(8, -25), V(33, -85), V(34, -57), V(89, -80), V(89, -62), V(70, -10), V(84, 0) })
                d.Tree(t.x, t.y, 1f, seed++);
            // benches and litter bins on the green paths and the rec ground, railings on the green and rec ground edges
            foreach (var b in new[] { V(-20, 59.5f), V(30, 59.5f), V(7, 70) }) d.Prop("Bench", b.x, b.y, 0f);
            foreach (var b in new[] { V(55, -51.5f), V(65, -51.5f) }) d.Prop("Bench", b.x, b.y, 180f);
            foreach (var b in new[] { V(-18, 59.5f), V(32, 59.5f), V(62, -51.5f) }) d.Prop("Bin", b.x, b.y, 0f);
            d.Line("Railings", new Vector3(-48, 0, 44.3f), new Vector3(1, 0, 44.3f));
            d.Line("Railings", new Vector3(7, 0, 44.3f), new Vector3(57, 0, 44.3f));
            d.Line("Railings", new Vector3(90.6f, 0, -87), new Vector3(90.6f, 0, -73));
            d.Line("Railings", new Vector3(90.6f, 0, -66), new Vector3(90.6f, 0, -50));
            d.Prop("Phone_Box", 14f, -32f, 90f);

            // their firm outside the pub and on the ball court, a police line on Estate Road
            int[] taunt = { 2, 3, 5, 4 }, idle = { 5, 1, 0 };
            d.Crowd("Rival: North End Arms", CityCrowd.Kit.Rival, Rect.MinMaxRect(28, -33.6f, 42, -31.4f), 16, new Vector3(34, 0, -44), taunt, 101);
            d.Crowd("Rival: estate yard", CityCrowd.Kit.Rival, Rect.MinMaxRect(-27, -25, -5, -5), 18, new Vector3(-16, 0, -34), idle, 102);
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
            // 24 Dec gameplay layout (manager rules + area-visibility-audit). Borders: A2 on the north edge (z > 75),
            // A4 and A5 on the west edge (x < -105): 2 floors (6.2 m) at most there. The camera sits south-west of
            // its focus, so the only tall buildings are one warehouse (x -104..-80, nothing important north-east of it)
            // and the pub (on the Stadium Road x Bonded Street corner, open quay apron behind). Cranes and the
            // moored ship are open/visual. Container stacks are 2 high (5.2 m) at most.

            // ground: quays round the basin (3 m deep slabs, so the basin sides read), dock water below
            g.Slab("north quay", Rect.MinMaxRect(-130, 36, 130, 100), 0f, GB.Pavement, false, 3f);
            g.Slab("west quay", Rect.MinMaxRect(-130, -50, -30, 36), 0f, GB.Pavement, false, 3f);
            g.Slab("south quay", Rect.MinMaxRect(-130, -100, 130, -50), 0f, GB.Pavement, false, 3f);
            g.Slab("dock water", Rect.MinMaxRect(-30, -50, 130, 36), -2.5f, GB.Water, true, 1f);

            g.Road("Stadium Road", -58, -100, -58, 100, 12);
            g.Road("Quay Road", -52, 70, 130, 70, 12);
            g.Road("Terrace Road", 20, 76, 20, 100, 10);
            g.Road("Station Road", 100, 76, 100, 100, 12);
            g.Road("Bonded Street", -130, 6, -33, 6, 12);   // A4's Station Approach, on across Stadium Road to the quay
            g.Road("Dock Gate Road", -130, -70, 130, -70, 12);
            var d = g.Dress;
            bool kit = d != null && d.HasStationKit;
            var strip = new List<GameObject>();
            if (d != null) d.ShopRows.UnionWith(new[] { "Bonded row W", "Quay corner" });

            // rail sidings (the A4 lines run on at z 71.55 / 77.55 / 92.25) with buffer stops and parked wagons; track bed not walkable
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
            foreach (var w in new[] { V(-112, 77.55f), V(-99, 77.55f), V(-122, 92.25f), V(-109, 92.25f), V(-96, 92.25f) })
                d?.KitPiece(KitEastDocks, "Docks_RailWagon", new Vector3(w.x, .15f, w.y), 0f, Vector3.one);

            // Bonded Street: low shops by the arrival point (west band), one warehouse, container yard behind
            g.Row("Bonded row W", -130, 15, -106, 24, 2, 5f, Facing.South, RowEnds.Ends);
            LaterFacade(g, "Bonded warehouse", Rect.MinMaxRect(-104, 15, -80, 34), Facing.South, 19f, GB.Station, KitA58, "Docks_Warehouse_Brick");
            g.Zone("Container yard N", -130, 36, -67, 60, GB.Yard, .04f);
            int seed = 0;
            for (float x = -122f; x < -76f; x += 14f, seed++) { ContainerStack(g, "Containers N1", x, 42f, true, 1 + seed % 2, seed); ContainerStack(g, "Containers N2", x, 54f, true, 2 - seed % 2, seed + 1); }

            // goods yard south of Bonded Street = the CONTAINER YARD arena (z -40..-21 open), fenced, three ways in:
            // Bonded Street gate (x -100..-88), Stadium Road gap (z -41..-21), the gatehouse on Dock Gate Road
            g.Zone("Goods yard", -130, -61, -67, -3, GB.Yard, .04f);
            foreach (var z in new[] { -12f, -18f, -54f })
                for (float x = -122f; x < -70f; x += 14f, seed++)
                    if (Mathf.Abs(x + 94f) > 4f) ContainerStack(g, "Containers yard", x, z, true, 1 + seed % 3 / 2, seed);

            // quay aprons round the basin (Bonded Street cuts the west apron), cranes on the north quay
            g.Zone("North quay apron", -30, 36, 130, 61, GB.Yard, .04f);
            g.Zone("West quay apron S", -49, -61, -30, -3, GB.Yard, .04f);
            g.Zone("West quay apron N", -49, 15, -30, 61, GB.Yard, .04f);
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

            // the pub on the Stadium Road x Bonded Street corner, front south onto Bonded Street (camera side)
            LaterFacade(g, "Dockers' Rest", Rect.MinMaxRect(-49, 15, -36, 26), Facing.South, 12f, GB.Pub, KitA58, "Pub_Docks");

            // north band (A2 border): low shops and terraces on Quay Road
            g.Row("Quay corner", -49, 79, -31, 88, 2, 5f, Facing.South, RowEnds.Ends);
            g.Row("Quay row W", -28, 79, 12, 88, 2, 5f, Facing.South, RowEnds.Ends);
            g.Row("Quay row", 28, 79, 91, 88, 2, 5f, Facing.South, RowEnds.Ends);
            g.Row("Quay row E", 109, 79, 130, 88, 2, 5f, Facing.South, RowEnds.Ends);

            // south of Dock Gate Road: lock-ups (low, camera side)
            foreach (var x in new[] { -130f, -114f, -98f, -82f, -46f, -30f, -14f, 2f, 18f, 34f, 50f, 66f, 82f, 98f, 114f })
                LaterSolid(g, "Lock-ups " + x, Rect.MinMaxRect(x, -85, x + 15, -79), 2.6f, GB.Industrial, KitA58, "NorthEnd_Garages_W15", new Vector3(x + 15, 0, -79), 180f);

            if (kit) foreach (var go in strip) if (go.name == "Rail") Greybox.StripVisual(go);

            g.Point(A7_Cranes, P.Landmark, "Quay cranes", 50, 46, 10f);
            g.Point(A7_PubDocks, P.Pub, "Dockers' Rest", -42.5f, 13.5f, 3f);
            g.Point(A7_CornerCraneQuay, P.Corner, "CRANE QUAY", 30, 56, 5f);
            g.Point(A7_CornerContainerYard, P.Corner, "CONTAINER YARD", -94, -31, 5f);
            g.Point(A7_Arrival, P.Arrival, "AWAY ARRIVAL (from the station)", -124, 6, 6f);
            g.Point(A7_Extraction, P.Extraction, "EXTRACTION (Stadium Road)", -58, 92, 8f);
            g.Point(A7_PoliceBayQuay, P.PoliceBay, "Police vans (Quay Road)", 60, 65.2f, 3f, new Vector3(8, 0, 3.2f));
            g.Point(A7_PoliceBayDockGate, P.PoliceBay, "Police vans (Dock Gate Road)", -20, -65.2f, 3f, new Vector3(8, 0, 3.2f));
            g.Point(A7_LaneRival, P.SpawnLane, "Their firm (Quay Road)", 126, 70, 6f);
            g.Point(A7_LaneSouthWest, P.SpawnLane, "From the SEAFRONT", -126, -70, 6f);
            g.Point(A7_LaneNorth, P.SpawnLane, "To the STADIUM", 20, 96, 5f);
            g.Point(A7_CameraStart, P.CameraStart, "Camera start", -40, 4, 2f);
            g.Point(A7_GateBonded, P.Gate, "YARD GATE (Bonded Street)", -94, -1.5f, 4f);          // fence gaps x -100..-88 and z -41..-21
            g.Point(A7_GateStadiumRoad, P.Gate, "YARD GAP (Stadium Road)", -65.5f, -31, 4f);
            g.Point(A7_GateDockGate, P.Gate, "YARD GATE (Dock Gate Road)", -94, -62.5f, 4f);

            g.Route(A7_RouteDockers, "Dockers to the pub", false, new[] { V(-58, -70), V(-58, 6), V(-42.5f, 6), V(-42.5f, 13.5f) }, A7_LaneSouthWest, A7_PubDocks);
            g.Route(A7_RouteQuay, "Quay walk", false, new[] { V(-40, -58), V(-40, -1), V(-33, -1), V(-33, 58), V(120, 58) }, A7_CornerCraneQuay);

            EastDocksPieces(g);
            if (d != null) DressEastDocks(d);
        }

        // 24 Dec: A7 pieces modelled for this area (Assets/NewCity/Art/Models/EastDocks, build_area_pieces.py)
        const string KitEastDocks = "EastDocks";
        static void EastDocksPiece(Greybox g, string name, string model, float x, float z, float yaw, Vector3 size)
        {
            var d = g.Dress;
            bool sideways = Mathf.Abs(Mathf.Abs(yaw) - 90f) < 1f;
            var foot = sideways ? new Vector3(size.z, size.y, size.x) : size;
            LaterBlocker(g, name, x, z, foot, 0f, d != null && d.KitPiece(KitEastDocks, model, new Vector3(x, 0, z), yaw, Vector3.one));
        }

        static void EastDocksPieces(Greybox g)
        {
            var d = g.Dress;
            // moored coaster under the cranes, two tugs: visual only (the water is not walkable); pivot at the waterline
            d?.KitPiece(KitEastDocks, "Docks_CargoShip", new Vector3(50, -2.5f, 27.5f), 0f, Vector3.one);
            d?.KitPiece(KitEastDocks, "Docks_Tug", new Vector3(104, -2.5f, -8), -60f, Vector3.one);
            d?.KitPiece(KitEastDocks, "Docks_Tug", new Vector3(-6, -2.5f, -30), 20f, Vector3.one);
            // mooring bollards along the three quay edges (walkable props, no footprint)
            for (float x = -24f; x < 128f; x += 12f) d?.KitPiece(KitEastDocks, "Docks_MooringBollard", new Vector3(x, 0, 36.7f), 0f, Vector3.one);
            for (float x = -18f; x < 128f; x += 12f) d?.KitPiece(KitEastDocks, "Docks_MooringBollard", new Vector3(x, 0, -50.7f), 0f, Vector3.one);
            for (float z = -44f; z < 34f; z += 12f) d?.KitPiece(KitEastDocks, "Docks_MooringBollard", new Vector3(-30.7f, 0, z), 0f, Vector3.one);

            // goods yard fence: Stadium Road side (gap z -41..-21), Bonded Street side (gate gap x -100..-88), Dock Gate side + gatehouse
            foreach (var z in new[] { -58.5f, -53.5f, -48.5f, -43.5f, -18.5f, -13.5f, -8.5f })
                NorthEndPiece(g, "Goods yard chain-link E " + z, "NorthEnd_ChainLink_W5", -67.5f, z, 90f, new Vector3(5f, 2f, .1f));
            foreach (var x in new[] { -127.5f, -122.5f, -117.5f, -112.5f, -107.5f, -102.5f, -85.5f, -80.5f, -75.5f, -70.5f })
            {
                NorthEndPiece(g, "Goods yard chain-link N " + x, "NorthEnd_ChainLink_W5", x, -3.5f, 0f, new Vector3(5f, 2f, .1f));
                NorthEndPiece(g, "Goods yard chain-link S " + x, "NorthEnd_ChainLink_W5", x, -60.5f, 0f, new Vector3(5f, 2f, .1f));
            }
            EastDocksPiece(g, "Dock gatehouse", "Docks_Gatehouse", -104.5f, -57.5f, 0f, new Vector3(4.3f, 3f, 3.3f));
            foreach (var p in new[] { V(-126, -36), V(-72, -45), V(-126, 48), V(20, 39), V(80, 39) })
                EastDocksPiece(g, "Floodlight", "Docks_Floodlight", p.x, p.y, p.x < -100 ? -90f : 0f, new Vector3(.6f, 2f, .6f));

            // working dressing on the aprons (kept out of the pub's 12 m forecourt and the crane-quay point)
            foreach (var p in new[] { V(-44, -20), V(-44, -26), V(-36, -44), V(0, -58.5f), V(44, -58.5f), V(112, 42), V(116, 42), V(-20, 42) })
                EastDocksPiece(g, "Pallets", "Docks_PalletStack", p.x, p.y, 0f, new Vector3(2.6f, 1.6f, 1.1f));
            EastDocksPiece(g, "Forklift (west apron)", "Docks_Forklift", -36f, -30f, 90f, new Vector3(1.3f, 2.4f, 3.6f));
            EastDocksPiece(g, "Forklift (north apron)", "Docks_Forklift", 106f, 44f, 180f, new Vector3(1.3f, 2.4f, 3.6f));
            EastDocksPiece(g, "Forklift (goods yard)", "Docks_Forklift", -110f, -26f, 0f, new Vector3(1.3f, 2.4f, 3.6f));
            NorthEndPiece(g, "Burnt-out car (docks)", "NorthEnd_BurntCar", -124f, -90f, 20f, new Vector3(1.8f, 1.4f, 4.3f));
            NorthEndDecor(g, "NorthEnd_GraffitiDecal", -46.02f, -82f, 90f);    // lock-up ends on Dock Gate Road
            NorthEndDecor(g, "NorthEnd_GraffitiDecal", -66.98f, -82f, -90f);
            NorthEndDecor(g, "NorthEnd_GraffitiDecal", -80.02f, 24f, -90f);   // warehouse east end
            foreach (var (m, x) in new[] { ("", -122f), ("_Mix", -22f), ("_Tags", 26f), ("_Stencil", 90f) })   // lock-up doors on Dock Gate Road
                NorthEndDecor(g, "NorthEnd_GraffitiDecal" + m, x, -78.98f, 180f);
        }

        static void DressEastDocks(Dresser d)
        {
            // police at the kerb (vans 2.4 m wide: centre 1.2 m off the kerb line)
            d.Vehicle("PoliceVan", 60f, 65.2f, 90f);
            d.Vehicle("PoliceRiotVan", -20f, -65.2f, 90f);
            d.Vehicle("PoliceCar", -62.95f, 20f, 180f);
            string[] vans = { "Van_Panel_White", "Van_Panel_Blue", "Van_Panel_Silver", "Car_Estate_Silver", "Car_SUV_Black" };
            int k = 0;
            for (float x = -40f; x < 126f; x += 13f, k++)
                if (Mathf.Abs(x - 20f) > 9f && Mathf.Abs(x - 100f) > 10f && Mathf.Abs(x - 60f) > 10f && k % 3 != 2) d.Vehicle(vans[k % vans.Length], x, 74.8f, -90f);
            for (float x = -124f; x < 120f; x += 15f, k++)
                if (Mathf.Abs(x + 58f) > 10f && Mathf.Abs(x + 20f) > 10f && Mathf.Abs(x + 94f) > 9f && k % 3 == 0) d.Vehicle(vans[k % vans.Length], x, -74.8f, 90f);
            foreach (var x in new[] { -20f, 30f, 70f, 110f }) d.Prop("Lamp_Modern", x, 59f, 0f);
            foreach (var z in new[] { -40f, -5f, 40f }) d.Prop("Lamp_Modern", -47f, z, 0f);
            foreach (var x in new[] { -100f, -86f }) d.Prop("Lamp_Modern", x, -32f, 0f);
            d.Prop("Phone_Box", -66f, 78f, 90f);
            foreach (var p in new[] { V(-37.5f, 27.6f), V(-38.5f, 27.6f), V(-112, 25.5f), V(-27, 89.5f) }) d.Prop("Bin_Wheelie", p.x, p.y, 0f);

            int[] taunt = { 2, 3, 5, 4 }, idle = { 5, 1, 0 };
            d.Crowd("Rival: Dockers' Rest", CityCrowd.Kit.Rival, Rect.MinMaxRect(-49, 12.4f, -34, 14.6f), 14, new Vector3(-42, 0, 2), taunt, 111);
            d.Crowd("Rival: crane quay", CityCrowd.Kit.Rival, Rect.MinMaxRect(22, 53, 38, 59), 14, new Vector3(-40, 0, 56), idle, 112);
            d.PoliceLine("Police: Bonded Street", new Vector3(-50, 0, 1.5f), new Vector3(-36, 0, 1.5f), 6, Vector3.forward, 1, 113);
        }

        // =====================================================================================
        // A8 OLD TOWN (rival) 200 x 180. Ground x -100..100, z -90..90. World: west of A1.
        // A1's High Street runs on as Westgate z=0 (14 m), Mill Lane z=62 (10 m) and Victoria Street as
        // Southgate z=-58 (12 m). Friar Street x=-40 (10 m), Church Lane x=30 (10 m, north half). Cobbled
        // church square between Friar Street and Church Lane with the market cross; St Mark's church (own
        // model, spire = landmark) at the back of the square; the Shambles alley runs under an archway from
        // Westgate into a cobbled yard on Southgate. 24 Dec gameplay pass: 2-floor stone rows on the square,
        // Westgate and the A1 seam, the Old Bell inn on the Church Lane corner, the timber row on the back edge.
        // =====================================================================================
        static void OldTown(Greybox g)
        {
            g.Road("Westgate", -100, 0, 100, 0, 14);
            g.Road("Southgate", -100, -58, 100, -58, 12);
            g.Road("Friar Street", -40, -90, -40, 90, 10);
            g.Road("Church Lane", 30, 7, 30, 90, 10);
            g.Road("Mill Lane", 35, 62, 100, 62, 10);
            g.Decal("Westgate setts", -23, -5, 22, 5, .06f, GB.Cobble);           // shared cobbled surface in front of the square
            var d = g.Dress;
            if (d != null) d.ShopRows.UnionWith(new[] { "Southgate shops", "Shambles W row", "Shambles E row" });

            // south band (camera side, low)
            g.Row("Southgate S W", -100, -76, -48, -67, 2, 5f, Facing.North, RowEnds.Ends);
            g.Row("Southgate shops", -32, -76, 100, -67, 2, 5f, Facing.North, RowEnds.Ends);

            // Westgate south side. The Shambles alley opens at its south end into a cobbled yard on Southgate
            // (the fight arena and the corner point); 2-floor shop rows line the alley.
            g.PerimeterBlock("SW block", -100, -49, -48, -10);
            g.PerimeterBlock("Shambles W", -32, -49, 22, -10);
            g.Row("Shambles W row", 22, -38, 31, -10, 2, 5f, Facing.East, RowEnds.Ends);
            g.Row("Shambles E row", 37, -38, 46, -10, 2, 5f, Facing.West, RowEnds.Ends);
            g.PerimeterBlock("Market block", 46, -49, 75, -10, Greybox.Side.West);
            g.Row("Market St S", 75, -49, 100, -40, 2, 5f, Facing.South, RowEnds.Ends);     // A1 border band: 2 floors
            g.Row("Market St N", 75, -19, 100, -10, 2, 5f, Facing.North, RowEnds.Ends);
            g.Row("Market St E", 91, -40, 100, -19, 2, 5f, Facing.East, RowEnds.None);
            g.Zone("The Shambles", 31, -38, 37, -7, GB.Cobble, .05f);
            g.Zone("Shambles yard", 22, -52, 46, -38, GB.Cobble, .05f);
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

            // church square: low stone shop row facing the square, cobbles, market cross, St Mark's at the back
            StoneRow(g, "Square stone row", Rect.MinMaxRect(-32, 10, -23, 50), Facing.East, 0);
            g.Zone("Church square", -23, 10, 22, 57, GB.Cobble, .05f);
            g.Zone("Churchyard", -32, 54, 22, 90, GB.Grass, .05f);
            var cross = LaterBlocker(g, "Market cross", -2, 34, new Vector3(7.4f, 3f, 7.4f), 0f, false);
            if (d != null && d.KitPiece(KitA58, "OldTown_MarketCross", new Vector3(-2, 0, 34), 0f, Vector3.one)) Greybox.StripVisual(cross);
            float ox = -20f, oz = 60f;   // footprints of the St Mary's model, kept for St Mark's own model
            var churchParts = new List<GameObject>();
            foreach (var (n, x1, z1, x2, z2, h) in new[] { ("St Mark's tower", 0f, 2.5f, 6.5f, 9f, 17f), ("St Mark's nave", 6.5f, 0f, 24f, 11.5f, 8.5f),
                                                             ("St Mark's chancel", 24f, 2f, 30f, 9.5f, 7f), ("St Mark's porch", 8.7f, -3f, 12.3f, 0f, 3.6f) })
                churchParts.Add(g.Building(n, ox + x1, oz + z1, ox + x2, oz + z2, h, GB.Church));
            var church = d != null ? d.KitPiece(KitOldTown, "OldTown_Church_StMarks", new Vector3(ox, 0, oz), 0f, Vector3.one) : null;
            if (!church && d != null) church = d.KitPiece("Buildings", "Church_StMarys", new Vector3(ox, 0, oz), 0f, Vector3.one);
            if (church) { church.name = "St Mark's church"; foreach (var p in churchParts) Greybox.StripVisual(p); }
            OldTownPieces(g);

            // east of Church Lane: the Old Bell inn on the Westgate corner, its beer garden, stone shops to the A1 seam,
            // terraces on Mill Lane and the timber showcase row on the back (north) edge
            LaterFacade(g, "The Old Bell", Rect.MinMaxRect(38, 10, 47, 22), Facing.South, 8f, GB.Pub, KitOldTown, "OldTown_Pub_Inn");
            StoneRow(g, "Westgate stone row", Rect.MinMaxRect(47, 10, 100, 19), Facing.South, 1);
            g.Zone("Old Bell beer garden", 38, 22, 60, 44, GB.Grass, .05f);
            g.Zone("Westgate back yards", 60, 19, 100, 45, GB.Yard, .05f);
            g.Row("Mill Lane S", 38, 45, 100, 54, 2, 5f, Facing.North, RowEnds.Ends);
            TimberRow(g, "Mill Lane timber row", Rect.MinMaxRect(38, 70, 75, 79), Facing.South, 2);
            g.Row("Mill Lane N E", 75, 70, 100, 79, 2, 5f, Facing.South, RowEnds.Ends);

            g.Point(A8_Church, P.Landmark, "St Mark's church", -9.5f, 54, 6f);
            g.Point(A8_Square, P.Square, "Church square", -1, 30, 14f);
            g.Point(A8_CornerMarketCross, P.Corner, "MARKET CROSS", -2, 24, 4f);
            g.Point(A8_CornerShambles, P.Corner, "THE SHAMBLES", 34, -45, 4f);
            g.Point(A8_CornerChurchLane, P.Corner, "CHURCH LANE", 33, 4, 3f);
            g.Point(A8_Arrival, P.Arrival, "AWAY ARRIVAL (from Market Street)", 95, -58, 6f);
            g.Point(A8_Extraction, P.Extraction, "EXTRACTION (Mill Lane)", 95, 62, 6f);
            g.Point(A8_PoliceBayWestgate, P.PoliceBay, "Police vans (Westgate)", 60, -5.8f, 3f, new Vector3(8, 0, 3.2f));
            g.Point(A8_PoliceBaySouthgate, P.PoliceBay, "Police vans (Southgate)", -70, -53.2f, 3f, new Vector3(8, 0, 3.2f));
            g.Point(A8_LaneEast, P.SpawnLane, "From MARKET STREET", 96, 0, 6f);
            g.Point(A8_LaneRival, P.SpawnLane, "Their firm (west)", -96, 0, 6f);
            g.Point(A8_LaneNorth, P.SpawnLane, "Friar Street north", -40, 86, 5f);
            g.Point(A8_CameraStart, P.CameraStart, "Camera start", 0, 0, 2f);

            g.Route(A8_RouteSquare, "Church square loop", true, new[] { V(-20, 13), V(18, 13), V(18, 50), V(-20, 50) }, A8_Square);
            g.Route(A8_RouteWestgate, "Westgate through route", false, new[] { V(96, -3), V(-96, -3) }, A8_LaneEast, A8_LaneRival);

            if (d != null) DressOldTown(d);
        }

        const string KitOldTown = "OldTown";

        /// <summary>Old Town stone shop-houses (5 m modules, 2 floors) filling footprint <paramref name="r"/> with the fronts on side f.</summary>
        static void StoneRow(Greybox g, string name, Rect r, Facing f, int seed)
        {
            var box = g.Building(name, r.xMin, r.yMin, r.xMax, r.yMax, 2 * Greybox.Storey, GB.TerraceAlt);
            var d = g.Dress; if (d == null) return;
            LaterFrame(f, r, out var origin, out var dir, out float yaw, out float length);
            int n = Mathf.Max(1, Mathf.RoundToInt(length / 5f));
            float w = length / n; bool any = false;
            for (int i = 0; i < n; i++)
            {
                string model = "OldTown_StoneFront_W5_" + "ABC"[(seed + i * 2 + i / 3) % 3];
                if (d.KitPiece(KitOldTown, model, origin + dir * (i * w), yaw, new Vector3(w / 5f, 1f, 1f))) any = true;
            }
            if (any) Greybox.StripVisual(box);
        }

        static void OldTownPiece(Greybox g, string name, string model, float x, float z, float yaw, Vector3 size)
        {
            var d = g.Dress;
            bool sideways = Mathf.Abs(Mathf.Abs(yaw) - 90f) < 1f;
            var foot = sideways ? new Vector3(size.z, size.y, size.x) : size;
            LaterBlocker(g, name, x, z, foot, 0f, d != null && d.KitPiece(KitOldTown, model, new Vector3(x, 0, z), yaw, Vector3.one));
        }

        static void OldTownPieces(Greybox g)
        {
            // churchyard: stone walls on the Friar Street and Church Lane sides (the square side stays open), graves
            var wall = new Vector3(10f, 1f, .6f);
            foreach (var z in new[] { 60f, 70f, 80f })
            {
                OldTownPiece(g, "Churchyard wall W", "OldTown_ChurchyardWall_W10", -31.6f, z, 90f, wall);
                OldTownPiece(g, "Churchyard wall E", "OldTown_ChurchyardWall_W10", 21.6f, z, 90f, wall);
            }
            var graves = new Vector3(6f, 1.1f, 3.5f);
            OldTownPiece(g, "Graves W", "OldTown_Gravestones", -25f, 62f, 90f, graves);
            OldTownPiece(g, "Graves N", "OldTown_Gravestones", -4f, 80f, 0f, graves);
            OldTownPiece(g, "Graves NE", "OldTown_Gravestones", 4f, 84f, 0f, graves);
        }

        static void DressOldTown(Dresser d)
        {
            d.Vehicle("PoliceVan", 60f, -5.8f, 90f);
            d.Vehicle("PoliceCar", -70f, -53.15f, 90f);
            d.Vehicle("PoliceCar", 26.05f, 40f, 0f);
            string[] cars = { "Car_Saloon_Maroon", "Car_Hatchback_Silver", "Car_Estate_Teal", "Car_Saloon_White", "Car_Hatchback_Red" };
            int k = 0;
            for (float x = -94f; x < 90f; x += 12f, k++)
                if (Mathf.Abs(x + 40f) > 9f && Mathf.Abs(x - 34f) > 7f && k % 3 != 1) d.Vehicle(cars[k % cars.Length], x, -62.95f, -90f);
            foreach (var l in new[] { V(-20, 12), V(18, 12), V(-20, 52), V(18, 52), V(24, -40), V(44, -40), V(36, 8.5f), V(70, 8.5f) }) d.Lamp(l.x, l.y);
            foreach (var b in new[] { V(-12, 22), V(8, 22), V(-12, 46), V(8, 46) }) d.Prop("Bench", b.x, b.y, 0f);
            foreach (var s in new[] { V(-16, 40), V(14, 40), V(-16, 18) }) d.Prop("Market_Stall", s.x, s.y, 0f);
            for (float x = -20f; x <= 20f; x += 5f) if (Mathf.Abs(x + 2f) > 4f) d.Prop("Bollard", x, 8.6f, 0f);   // square edge, gap at the cross
            foreach (var p in new[] { V(43, 28), V(50, 33), V(43, 38), V(55, 27) }) d.Prop("Picnic_Bench", p.x, p.y, 0f);
            foreach (var p in new[] { V(48.5f, 8.6f), V(23.5f, -37), V(45, -50) }) d.Prop("Bin", p.x, p.y, 0f);
            d.Line("Railings", new Vector3(38, 0, 44), new Vector3(60, 0, 44));
            int seed = 121;
            foreach (var t in new[] { V(-28, 70), V(14, 70), V(-28, 86), V(18, 62), V(56, 40), V(-10, 88) }) d.Tree(t.x, t.y, 1f, seed++);
            d.Prop("Post_Box", 23f, 12f, 90f);
            d.Prop("Phone_Box", -33f, 52f, 90f);

            int[] taunt = { 2, 3, 5, 4 }, idle = { 5, 1, 0 };
            d.Crowd("Rival: market cross", CityCrowd.Kit.Rival, Rect.MinMaxRect(-10, 16, 6, 26), 16, new Vector3(-2, 0, 6), taunt, 121);
            d.Crowd("Rival: Shambles yard", CityCrowd.Kit.Rival, Rect.MinMaxRect(26, -50, 42, -41), 12, new Vector3(34, 0, -60), taunt, 122);
            d.Crowd("Rival: the Old Bell", CityCrowd.Kit.Rival, Rect.MinMaxRect(38, 7.2f, 47, 9.6f), 6, new Vector3(33, 0, 0), idle, 124);
            d.PoliceLine("Police: Westgate", new Vector3(-18, 0, -4.5f), new Vector3(16, 0, -4.5f), 10, Vector3.forward, 1, 123);
        }

        // =====================================================================================
        // A5 SEAFRONT 300 x 140. Ground x -150..150, z -70..70. World: south of A4, west of A7.
        // A4's Station Road (x=100, 12 m) and Brunel Street (x=20, 10 m) come down to Marine Parade z=12
        // (12 m); A7's Dock Gate Road runs on as Harbour Road z=40 (12 m, east). Promenade z -8..6 at street
        // level; a sea wall (kit promenade) drops 3 m to the beach (z -40..-8, sand, walkable, three flights of
        // steps with ramps); the sea beyond is not walkable. The big wheel (landmark) stands on a plinth at
        // the east end; hotels, arcade and the chippy face the sea; beach bars on the promenade.
        // 24 Dec gameplay pass: own seaside hotels (3 floors) only outside the A7 border band, no 3 m gaps on the
        // Parade, police vans at the kerb, dressed backland, kiosks/shelters/beach dressing, animated shoreline.
        // =====================================================================================
        const float Beach = -3f;

        static void Seafront(Greybox g)
        {
            g.Slab("promenade level", Rect.MinMaxRect(-150, -8, 150, 70), 0f, GB.Pavement, false, 3.5f);
            g.Slab("wheel plinth", Rect.MinMaxRect(110, -24, 140, -8), 0f, GB.Pavement, false, 3.5f);
            g.Slab("beach W", Rect.MinMaxRect(-150, -40, 110, -8), Beach, GB.Sand);
            g.Slab("beach S", Rect.MinMaxRect(110, -40, 140, -24), Beach, GB.Sand);
            g.Slab("beach E", Rect.MinMaxRect(140, -40, 150, -8), Beach, GB.Sand);
            var sea = g.Slab("sea", Rect.MinMaxRect(-150, -70, 150, -40), -2.9f, GB.Water, true, 1f);
            SeafrontWaves(sea.transform.parent);

            g.Road("Marine Parade", -150, 12, 150, 12, 12);
            g.Road("Brunel Street", 20, 18, 20, 70, 10);
            g.Road("Station Road", 100, 18, 100, 70, 12);
            g.Road("Harbour Road", 106, 40, 150, 40, 12);
            var d = g.Dress;
            if (d != null) d.ShopRows.UnionWith(new[] { "Parade shops", "Parade shops E" });
            g.Zone("Promenade", -150, -8, 150, 3, GB.Plaza, .03f);

            // seafront buildings (facades to the sea)
            HotelRow(g, "Seafront hotels W", Rect.MinMaxRect(-150, 21, -66, 31), 0);
            LaterFacade(g, "Golden Mile Arcade", Rect.MinMaxRect(-62, 21, -46, 37), Facing.South, 11f, GB.Shop, KitA58, "Seafront_Arcade_W16");
            HotelRow(g, "Seafront hotels M", Rect.MinMaxRect(-42, 21, -18, 31), 1);          // abuts the chippy: no 3 m gap
            LaterFacade(g, "Seafront chippy", Rect.MinMaxRect(-18, 21, -6.4f, 31.6f), Facing.South, 11.8f, GB.Shop, "Buildings", "CornerShop_Chippy_L");
            g.Row("Parade shops", -6.4f, 21, 12, 31, 2, 5f, Facing.South, RowEnds.None);
            g.Row("Seafront back W", -150, 61, 12, 70, 2, 5f, Facing.North, RowEnds.Ends);
            g.Row("Parade shops E", 28, 21, 91, 31, 2, 5f, Facing.South, RowEnds.Ends);
            g.Row("Seafront back M", 28, 61, 91, 70, 2, 5f, Facing.North, RowEnds.Ends);
            HotelRow(g, "Seafront hotel E", Rect.MinMaxRect(109, 21, 119, 31), 2);
            g.Row("Parade shops far E", 119, 21, 150, 31, 2, 5f, Facing.South, RowEnds.Ends);   // A7 border band: 2 floors

            // backland behind the Parade: hotel car park, B&B gardens, yards (no bare ground)
            g.Zone("Hotel car park", -140, 38, -70, 56, GB.Asphalt, .05f);
            g.Zone("B&B gardens", -66, 36, 8, 57, GB.Grass, .05f);
            g.Zone("Parade back yards", 28, 34, 91, 58, GB.Yard, .05f);
            g.Zone("Hotel yard E", 109, 34, 150, 46, GB.Yard, .05f);
            foreach (var x in new[] { -128f, -110f, -92f }) { NorthEndBays(g, x, 41f, 180f, (int)-x); NorthEndBays(g, x, 53f, 0f, (int)-x + 1); }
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
            g.Point(A5_PoliceBayParade, P.PoliceBay, "Police vans (Marine Parade)", -100, 7.2f, 3f, new Vector3(8, 0, 3.2f));
            g.Point(A5_PoliceBayWheel, P.PoliceBay, "Police vans (by the wheel)", 118, 7.2f, 3f, new Vector3(8, 0, 3.2f));
            g.Point(A5_LaneEast, P.SpawnLane, "From EAST DOCKS", 146, 40, 6f);
            g.Point(A5_LaneWest, P.SpawnLane, "Marine Parade west", -146, 12, 6f);
            g.Point(A5_CameraStart, P.CameraStart, "Camera start", 0, 2, 2f);

            g.Route(A5_RoutePromenade, "Promenade stroll", false, new[] { V(-145, 0), V(105, 0) }, A5_CornerPromenade);
            g.Route(A5_RouteParade, "Marine Parade shoppers", false, new[] { V(-145, 19.5f), V(145, 19.5f) }, A5_CornerArcade, A5_ShopChippy);
            g.Route(A5_RouteRun, "Run to the extraction", false, new[] { V(-54, 19.5f), V(-30, 19.5f), V(14.5f, 19.5f), V(14.5f, 40), V(20, 60) }, A5_CornerArcade, A5_Extraction);

            SeafrontPieces(g);
            if (d != null) DressSeafront(d);
        }

        const string KitSeafront = "Seafront";
        const string WavesMaterialPath = "Assets/NewCity/Art/Materials/Seafront_Waves.mat";

        /// <summary>Seaside hotels (10 m modules, 3 floors, bay windows) filling footprint r, fronts to the sea (south).</summary>
        static void HotelRow(Greybox g, string name, Rect r, int seed)
        {
            var box = g.Building(name, r.xMin, r.yMin, r.xMax, r.yMax, 3 * Greybox.Storey, GB.TerraceAlt);
            var d = g.Dress; if (d == null) return;
            LaterFrame(Facing.South, r, out var origin, out var dir, out float yaw, out float length);
            int n = Mathf.Max(1, Mathf.RoundToInt(length / 10f));
            float w = length / n; bool any = false;
            for (int i = 0; i < n; i++)
                if (d.KitPiece(KitSeafront, "Seafront_Hotel_W10_" + "ABC"[(seed + i) % 3], origin + dir * (i * w), yaw, new Vector3(w / 10f, 1f, 1f))) any = true;
            if (any) Greybox.StripVisual(box);
        }

        static void SeafrontPiece(Greybox g, string name, string model, float x, float z, float yaw, Vector3 size, float y = 0f)
        {
            var d = g.Dress;
            bool sideways = Mathf.Abs(Mathf.Abs(yaw) - 90f) < 1f;
            var foot = sideways ? new Vector3(size.z, size.y, size.x) : size;
            LaterBlocker(g, name, x, z, foot, y, d != null && d.KitPiece(KitSeafront, model, new Vector3(x, y, z), yaw, Vector3.one));
        }

        static void SeafrontDecor(Greybox g, string model, float x, float z, float yaw, float y = 0f) =>
            g.Dress?.KitPiece(KitSeafront, model, new Vector3(x, y, z), yaw, Vector3.one);

        static void SeafrontPieces(Greybox g)
        {
            // promenade: chip kiosks (hatch to the promenade), Victorian shelters (open to the sea)
            foreach (var x in new[] { -120f, 75f }) SeafrontPiece(g, "Chip kiosk", "Seafront_ChipKiosk", x, -4.5f, 180f, new Vector3(3f, 2.7f, 2.4f));
            foreach (var x in new[] { -130f, 60f }) SeafrontPiece(g, "Prom shelter", "Seafront_PromShelter", x, -1f, 0f, new Vector3(6f, 3.6f, 3f));
            // sea-wall corner piers where the wheel plinth meets the wall (decor: the wall already blocks)
            foreach (var p in new[] { V(110, -8), V(140, -8), V(110, -24), V(140, -24) }) SeafrontDecor(g, "Seafront_SeaWallCorner", p.x, p.y, 0f);
            // beach: deckchairs and windbreaks on the sand, clear of the groynes, steps and the beach corner
            foreach (var p in new[] { V(-102, -22), V(-44, -18), V(18, -22), V(96, -20) }) SeafrontDecor(g, "Seafront_Deckchairs", p.x, p.y, 0f, Beach);
            foreach (var p in new[] { V(-118, -27), V(-72, -19), V(36, -27), V(4, -31) }) SeafrontDecor(g, "Seafront_WindbreakParasol", p.x, p.y, 0f, Beach);
        }

        /// <summary>Animated shoreline: 10 x 12 m plane tiles along the waterline with the HooliganCity/SeafrontWaves shader
        /// (local +Z to the shore). Not static, so NewCityCombine and static batching leave the object-space mask intact.</summary>
        static void SeafrontWaves(Transform parent)
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>(WavesMaterialPath);
            if (!mat)
            {
                var shader = Shader.Find("HooliganCity/SeafrontWaves");
                if (!shader) { Debug.LogWarning("[NewCity] SeafrontWaves shader not imported yet: shoreline waves skipped."); return; }
                mat = new Material(shader) { name = "Seafront_Waves" };
                AssetDatabase.CreateAsset(mat, WavesMaterialPath);
            }
            var root = new GameObject("Shoreline waves");
            root.transform.SetParent(parent, false);
            for (float x = -145f; x < 150f; x += 10f)
            {
                var tile = GameObject.CreatePrimitive(PrimitiveType.Plane);
                Object.DestroyImmediate(tile.GetComponent<Collider>());
                tile.name = "Waves " + x;
                tile.transform.SetParent(root.transform, false);
                tile.transform.localPosition = new Vector3(x, -2.85f, -40f);
                tile.transform.localScale = new Vector3(1f, 1f, 1.2f);
                var mr = tile.GetComponent<MeshRenderer>();
                mr.sharedMaterial = mat;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr.receiveShadows = false;
            }
        }

        static void DressSeafront(Dresser d)
        {
            d.Vehicle("PoliceVan", -100f, 7.2f, 90f);
            d.Vehicle("PoliceVan", 118f, 7.2f, 90f);
            d.Vehicle("PoliceCar", 95.05f, 40f, 0f);
            d.Vehicle("Bus_SingleDeck", -30f, 16.7f, -90f);
            d.Prop("Bus_Stop", -30f, 19.4f, 180f);
            string[] cars = { "Car_Hatchback_Orange", "Car_Saloon_Blue", "Car_Estate_Green", "Car_SUV_Silver", "Car_Hatchback_White", "Taxi_Cab" };
            int k = 0;
            for (float x = -144f; x < 146f; x += 12f, k++)
                if (Mathf.Abs(x - 20f) > 9f && Mathf.Abs(x - 100f) > 10f && Mathf.Abs(x + 30f) > 9f && k % 4 != 3) d.Vehicle(cars[k % cars.Length], x, 16.95f, -90f);
            for (float x = -140f; x < 140f; x += 20f) { if (x < 105f || x > 145f) d.Lamp(x, 4.5f); }
            foreach (var x in new[] { -95f, -55f, -15f, 15f, 90f }) d.Prop("Bench", x, -6f, 180f);
            foreach (var p in new[] { V(-84, -4), V(-66, -4), V(22, -4), V(40, -4) }) d.Prop("Cafe_TableSet", p.x, p.y, 0f);
            foreach (var p in new[] { V(-84, -4), V(40, -4) }) d.Prop("Cafe_Parasol", p.x, p.y, 0f);
            foreach (var x in new[] { -120f, -50f, 0f, 90f }) d.Prop("Bin", x, 2.5f, 0f);
            foreach (var x in new[] { -116f, 79f }) d.Prop("Bin", x, -6.5f, 0f);
            int seed = 131;
            foreach (var t in new[] { V(-60, 46), V(-40, 52), V(-20, 44), V(0, 52), V(-145, 46), V(-68, 46) }) d.Tree(t.x, t.y, 1f, seed++);
            foreach (var p in new[] { V(-50, 40), V(-10, 40) }) d.Prop("Picnic_Bench", p.x, p.y, 0f);

            int[] cheer = { 0, 1, 4, 5, 6, 7 }, idle = { 5, 1, 0 };
            d.Crowd("Drinkers: beach bar", CityCrowd.Kit.Rival, Rect.MinMaxRect(-82, -.5f, -67, 4), 14, new Vector3(-74.5f, 0, -4), cheer, 131);
            d.Crowd("Day trippers: promenade", CityCrowd.Kit.Home, Rect.MinMaxRect(-30, -6, 10, 4), 12, new Vector3(0, 0, -30), idle, 132);
            d.PoliceLine("Police: promenade", new Vector3(-56, 0, 4.5f), new Vector3(-40, 0, 4.5f), 6, Vector3.back, 1, 133);
        }
    }
}
#endif
