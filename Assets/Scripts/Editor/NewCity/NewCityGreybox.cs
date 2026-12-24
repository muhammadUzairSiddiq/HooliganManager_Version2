#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using HooliganManager.NewCity;
using Unity.AI.Navigation;
using Unity.Mathematics;
using UnityEditor;
using UnityEngine;
using UnityEngine.Splines;

namespace HooliganManager.NewCity.EditorTools
{
    /// <summary>Greybox colour set. URP/Lit materials kept in Assets/NewCity/Greybox/Materials.</summary>
    public static class GreyboxMaterials
    {
        public const string Folder = "Assets/NewCity/Greybox/Materials";
        static readonly Dictionary<string, Material> cache = new Dictionary<string, Material>();

        public static Material Asphalt => Get("Asphalt", new Color(.24f, .25f, .27f));
        public static Material Pavement => Get("Pavement", new Color(.66f, .66f, .64f));
        public static Material Terrace => Get("Terrace", new Color(.80f, .79f, .77f));
        public static Material TerraceAlt => Get("TerraceAlt", new Color(.72f, .71f, .70f));
        public static Material Shop => Get("Shop", new Color(.86f, .80f, .70f));
        public static Material Pub => Get("Pub", new Color(.60f, .40f, .30f));
        public static Material HQ => Get("HQ", new Color(.36f, .60f, .36f));
        public static Material Police => Get("Police", new Color(.42f, .56f, .84f));
        public static Material Civic => Get("Civic", new Color(.88f, .86f, .78f));
        public static Material Church => Get("Church", new Color(.70f, .68f, .62f));
        public static Material Stadium => Get("Stadium", new Color(.78f, .28f, .26f));
        public static Material Station => Get("Station", new Color(.74f, .56f, .44f));
        public static Material Industrial => Get("Industrial", new Color(.60f, .63f, .67f));
        public static Material Grass => Get("Grass", new Color(.40f, .56f, .30f));
        public static Material Plaza => Get("Plaza", new Color(.76f, .73f, .66f));
        public static Material Yard => Get("Yard", new Color(.58f, .56f, .52f));
        public static Material Platform => Get("Platform", new Color(.70f, .69f, .64f));
        public static Material Ballast => Get("Ballast", new Color(.40f, .36f, .33f));
        public static Material Rail => Get("Rail", new Color(.30f, .28f, .27f));
        public static Material Fence => Get("Fence", new Color(.22f, .23f, .25f));
        public static Material Barrier => Get("Barrier", new Color(.95f, .80f, .15f));
        public static Material Prop => Get("Prop", new Color(.50f, .50f, .52f));
        public static Material Marking => Get("Marking", new Color(.92f, .92f, .90f));
        public static Material Label => Get("Route", new Color(.15f, .85f, 1f), true);
        // 24 Dec A5-A8: cobbled lanes (Old Town), beach sand, sea / dock water
        public static Material Cobble => Get("Cobble", new Color(.52f, .49f, .45f));
        public static Material Sand => Get("Sand", new Color(.86f, .78f, .58f));
        public static Material Water => Get("Water", new Color(.16f, .30f, .36f));

        public static Material ForPoint(CityPointType t)
        {
            switch (t)
            {
                case CityPointType.HQ: case CityPointType.Yard: return Get("Point_Home", new Color(.1f, .85f, .25f), true);
                case CityPointType.Corner: case CityPointType.RaidTarget: case CityPointType.AwayEnd: return Get("Point_Contest", new Color(1f, .25f, .15f), true);
                case CityPointType.SpawnLane: return Get("Point_Lane", new Color(1f, .75f, .1f), true);
                case CityPointType.PoliceBay: case CityPointType.PoliceStation: case CityPointType.Custody: case CityPointType.Stable:
                case CityPointType.Briefing: case CityPointType.Holding: case CityPointType.BarrierLine: return Get("Point_Police", new Color(.15f, .45f, 1f), true);
                case CityPointType.Gate: case CityPointType.Turnstile: case CityPointType.GuardPost: return Get("Point_Gate", new Color(.95f, .95f, .95f), true);
                case CityPointType.CameraStart: return Get("Point_Camera", new Color(.8f, .2f, .9f), true);
                default: return Get("Point_Place", new Color(.2f, .9f, .8f), true);
            }
        }

        public static Material Get(string name, Color color, bool unlit = false)
        {
            if (cache.TryGetValue(name, out var cached) && cached) return cached;
            string path = Folder + "/GB_" + name + ".mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!mat)
            {
                Directory.CreateDirectory(Folder);
                var shader = Shader.Find(unlit ? "Universal Render Pipeline/Unlit" : "Universal Render Pipeline/Lit");
                mat = new Material(shader) { name = "GB_" + name };
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.SetColor("_BaseColor", color);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", .12f);
            if (unlit && mat.HasProperty("_Cull")) mat.SetFloat("_Cull", 0f); // ribbons and markers seen from either side
            mat.enableInstancing = true;
            EditorUtility.SetDirty(mat);
            cache[name] = mat;
            return mat;
        }

        public static void ClearCache() => cache.Clear();
    }

    /// <summary>
    /// Builds greybox geometry and gameplay points under one area root. Coordinates are metres in
    /// area space: X east, Z north, ground top at y = 0. The fixed camera looks north-east (yaw 45),
    /// so only south- and west-facing facades are seen; rows on the north/east side of a block sit
    /// between the camera and the next street and are kept to two storeys.
    /// </summary>
    public sealed class Greybox
    {
        public const float Storey = 3.1f, ShopStorey = 3.6f, Pave = 3f;
        public static readonly Quaternion LabelRotation = Quaternion.Euler(50f, 45f, 0f);

        readonly Transform root, ground, roads, buildings, zones, fences, props, points, routes, labels, markers;
        readonly List<string> log = new List<string>();
        public int BuildingCount { get; private set; }
        public IReadOnlyList<string> Log => log;

        // WP7 dressing: when enabled, boxes get library materials with metric UVs, rows become kit
        // modules over collider-only footprints, and review labels/markers/route ribbons are skipped.
        Dresser dress;
        static Dresser activeDress;
        public Dresser Dress => dress;
        public bool Dressed => dress != null;

        public void EnableDressing()
        {
            dress = new Dresser(root);
            activeDress = dress;
        }

        public void FinishDressing()
        {
            if (dress == null) return;
            dress.Finish();
            log.Add(dress.Summary());
            log.Add(dress.DensitySummary);
            activeDress = null;
        }

        /// <summary>Keeps the collider (NavMesh footprint) and removes the visible box.</summary>
        public static void StripVisual(GameObject go)
        {
            Object.DestroyImmediate(go.GetComponent<MeshRenderer>());
            Object.DestroyImmediate(go.GetComponent<MeshFilter>());
        }

        public Greybox(Transform areaRoot)
        {
            root = areaRoot;
            ground = Child("Ground"); roads = Child("Roads"); zones = Child("Zones");
            buildings = Child("Buildings"); fences = Child("Fences"); props = Child("Props");
            points = Child("CityPoints"); routes = Child("CrowdRoutes"); labels = Child("Greybox Labels"); markers = Child("Point Markers");
            var notWalkable = buildings.gameObject.AddComponent<NavMeshModifier>();
            notWalkable.overrideArea = true; notWalkable.area = 1; // Not Walkable
            var fenceMod = fences.gameObject.AddComponent<NavMeshModifier>();
            fenceMod.overrideArea = true; fenceMod.area = 1;
            var propMod = props.gameObject.AddComponent<NavMeshModifier>();
            propMod.overrideArea = true; propMod.area = 1;
            var roadMod = roads.gameObject.AddComponent<NavMeshModifier>();   // WP9: carriageways are "City Road" (area 3), as the old police/traffic code expects
            roadMod.overrideArea = true; roadMod.area = 3;
            foreach (var t in new[] { labels, markers, routes })
                t.gameObject.AddComponent<NavMeshModifier>().ignoreFromBuild = true;
        }

        Transform Child(string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(root, false);
            GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic);
            return go.transform;
        }

        static GameObject Box(string name, Transform parent, Vector3 centre, Vector3 size, Material mat, bool collider = true)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = centre;
            go.transform.localScale = size;
            if (activeDress != null && mat)
            {
                var mapped = activeDress.Map(mat, name);
                if (mapped != mat) { mat = mapped; go.GetComponent<MeshFilter>().sharedMesh = Dresser.MetricCube(parent.TransformPoint(centre), size); }
            }
            go.GetComponent<MeshRenderer>().sharedMaterial = mat;
            if (!collider) Object.DestroyImmediate(go.GetComponent<Collider>());
            GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic | StaticEditorFlags.ContributeGI | StaticEditorFlags.ReflectionProbeStatic);
            return go;
        }

        static void Norm(ref float a, ref float b) { if (a > b) { var t = a; a = b; b = t; } }

        // ------------------------------------------------------------------ ground and roads

        public void Ground(Rect r)
        {
            Box("Ground (pavement level)", ground, new Vector3(r.center.x, -.5f, r.center.y), new Vector3(r.width, 1f, r.height), GreyboxMaterials.Pavement);
        }

        /// <summary>24 Dec A5-A8: a ground slab at any level (pavement pieces round a dock basin, sunken beach, sea or dock
        /// water). The area then builds its ground from slabs instead of <see cref="Ground"/>. Not-walkable slabs (water) get
        /// a NavMeshModifier, like the A4 track bed.</summary>
        public GameObject Slab(string name, Rect r, float top, Material mat, bool notWalkable = false, float thickness = 1f)
        {
            var go = Box("Ground " + name, ground, new Vector3(r.center.x, top - thickness * .5f, r.center.y), new Vector3(r.width, thickness, r.height), mat);
            if (notWalkable) { var m = go.AddComponent<NavMeshModifier>(); m.overrideArea = true; m.area = 1; }
            return go;
        }

        /// <summary>24 Dec A5: walkable ramp collider (no visual) from <paramref name="top"/> to <paramref name="bottom"/>, e.g. under
        /// kit steps from the promenade to the beach. The ramp runs along Z.</summary>
        public GameObject Ramp(string name, Vector3 top, Vector3 bottom, float width)
        {
            var d = top - bottom; float run = new Vector2(d.x, d.z).magnitude, len = d.magnitude;
            var go = Box("Ramp " + name, ground, (top + bottom) * .5f + Vector3.down * .1f, new Vector3(width, .2f, len), null);
            go.transform.localRotation = Quaternion.LookRotation(new Vector3(-d.x, -d.y, -d.z).normalized, Vector3.up);
            StripVisual(go);
            log.Add($"ramp {name} {run:0.0} m run, {d.y:0.0} m rise");
            return go;
        }

        /// <summary>Axis-aligned road between kerbs; (x1,z1)-(x2,z2) is the centre line.</summary>
        public void Road(string name, float x1, float z1, float x2, float z2, float width, bool label = true)
        {
            bool alongX = Mathf.Abs(x2 - x1) >= Mathf.Abs(z2 - z1);
            Norm(ref x1, ref x2); Norm(ref z1, ref z2);
            var size = alongX ? new Vector3(x2 - x1, .04f, width) : new Vector3(width, .04f, z2 - z1);
            var centre = new Vector3((x1 + x2) * .5f, 0f, (z1 + z2) * .5f);
            Box("Road " + name, roads, centre, size, GreyboxMaterials.Asphalt);
            dress?.AddRoad(new Rect(centre.x - size.x * .5f, centre.z - size.z * .5f, size.x, size.z), alongX);
            // centre line dashes so street direction reads in captures
            float len = alongX ? x2 - x1 : z2 - z1;
            for (float d = 4; d < len - 4; d += 9)
            {
                var p = alongX ? new Vector3(x1 + d, .03f, centre.z) : new Vector3(centre.x, .03f, z1 + d);
                Box("Dash", roads, p, alongX ? new Vector3(4, .02f, .25f) : new Vector3(.25f, .02f, 4), GreyboxMaterials.Marking, false);
            }
            if (label) Label(name.ToUpperInvariant(), centre + Vector3.up * .3f + (alongX ? new Vector3(-len * .18f, 0, 0) : new Vector3(0, 0, -len * .18f)), 2.2f, new Color(1, 1, 1, .95f));
            log.Add($"road {name} {len:0}x{width:0} m");
        }

        public GameObject Zone(string name, float x1, float z1, float x2, float z2, Material mat, float height = .03f, bool label = false)
        {
            Norm(ref x1, ref x2); Norm(ref z1, ref z2);
            var zone = Box("Zone " + name, zones, new Vector3((x1 + x2) * .5f, height * .5f - .005f, (z1 + z2) * .5f), new Vector3(x2 - x1, height + .01f, z2 - z1), mat);
            dress?.AddBlocked(Rect.MinMaxRect(x1, z1, x2, z2));   // no lamps or bins inside lay-bys, pens, squares
            if (label) Label(name, new Vector3((x1 + x2) * .5f, height + .4f, (z1 + z2) * .5f), 1.8f, new Color(1, 1, .85f));
            return zone;
        }

        // ------------------------------------------------------------------ buildings

        public GameObject Building(string name, float x1, float z1, float x2, float z2, float height, Material mat, string label = null)
        {
            Norm(ref x1, ref x2); Norm(ref z1, ref z2);
            var go = Box(name, buildings, new Vector3((x1 + x2) * .5f, height * .5f, (z1 + z2) * .5f), new Vector3(x2 - x1, height, z2 - z1), mat);
            BuildingCount++;
            dress?.AddBlocked(Rect.MinMaxRect(x1, z1, x2, z2));
            if (!string.IsNullOrEmpty(label))
                Label(label, new Vector3((x1 + x2) * .5f, height + 1.6f, (z1 + z2) * .5f), 2.0f, Color.white);
            return go;
        }

        /// <summary>A terrace row split into house modules (5 m) with small height steps.</summary>
        public void Row(string name, float x1, float z1, float x2, float z2, int storeys, float module = 5f, Facing? facing = null, RowEnds ends = RowEnds.Ends)
        {
            Norm(ref x1, ref x2); Norm(ref z1, ref z2);
            if (x2 - x1 < 1f || z2 - z1 < 1f) return;
            bool alongX = (x2 - x1) >= (z2 - z1);
            if (dress != null)
            {
                // collider-only footprint keeps the NavMesh identical to the greybox; kit modules on top
                var footprint = Box(name + " footprint", buildings, new Vector3((x1 + x2) * .5f, storeys * Storey * .5f, (z1 + z2) * .5f), new Vector3(x2 - x1, storeys * Storey, z2 - z1), null);
                StripVisual(footprint);
                dress.AddBlocked(Rect.MinMaxRect(x1, z1, x2, z2));
                int before = dress.Modules;
                dress.Row(name, Rect.MinMaxRect(x1, z1, x2, z2), storeys, facing ?? (alongX ? Facing.South : Facing.West), ends);
                BuildingCount += dress.Modules - before;
                return;
            }
            float length = alongX ? x2 - x1 : z2 - z1;
            int count = Mathf.Max(1, Mathf.RoundToInt(length / module));
            float step = length / count;
            for (int i = 0; i < count; i++)
            {
                int hash = Mathf.Abs((name.GetHashCode() * 31 + i * 7919) % 97);
                float h = storeys * Storey + .4f + (hash % 4) * .25f;
                var mat = (i + hash) % 3 == 0 ? GreyboxMaterials.TerraceAlt : GreyboxMaterials.Terrace;
                if (alongX) Building($"{name} {i + 1}", x1 + i * step, z1, x1 + (i + 1) * step, z2, h, mat);
                else Building($"{name} {i + 1}", x1, z1 + i * step, x2, z1 + (i + 1) * step, h, mat);
            }
        }

        public enum Side { None = 0, North = 1, East = 2, South = 4, West = 8 }

        /// <summary>
        /// A British perimeter block: terrace rows along each side with back yards inside.
        /// North and east rows (between the camera and the next street) are 2 storeys; south and
        /// west rows (behind their street, facades toward the camera) are 3 storeys.
        /// </summary>
        public void PerimeterBlock(string name, float x1, float z1, float x2, float z2, Side skip = Side.None, float depth = 9f)
        {
            Norm(ref x1, ref x2); Norm(ref z1, ref z2);
            float w = x2 - x1, d = z2 - z1;
            if (w < depth * 2 + 2 || d < depth * 2 + 2)
            {
                // too small for a courtyard: one solid low row block
                Row(name + " infill", x1, z1, x2, z2, 2);
                return;
            }
            if ((skip & Side.South) == 0) Row(name + " S", x1, z1, x2, z1 + depth, 3, 5f, Facing.South, RowEnds.Corners);
            if ((skip & Side.North) == 0) Row(name + " N", x1, z2 - depth, x2, z2, 2, 5f, Facing.North, RowEnds.Corners);
            float zs = (skip & Side.South) == 0 ? z1 + depth : z1, zn = (skip & Side.North) == 0 ? z2 - depth : z2;
            if ((skip & Side.West) == 0) Row(name + " W", x1, zs, x1 + depth, zn, 3, 5f, Facing.West, RowEnds.None);
            if ((skip & Side.East) == 0) Row(name + " E", x2 - depth, zs, x2, zn, 2, 5f, Facing.East, RowEnds.None);
            dress?.Courtyard(Rect.MinMaxRect((skip & Side.West) == 0 ? x1 + depth : x1, zs, (skip & Side.East) == 0 ? x2 - depth : x2, zn), name);
        }

        public void Fence(string name, float x1, float z1, float x2, float z2, float height = 1.2f, Material mat = null)
        {
            var a = new Vector3(x1, 0, z1); var b = new Vector3(x2, 0, z2);
            var go = Box("Fence " + name, fences, (a + b) * .5f + Vector3.up * height * .5f, new Vector3(.18f, height, Vector3.Distance(a, b)), mat ? mat : GreyboxMaterials.Fence);
            go.transform.localRotation = Quaternion.LookRotation((b - a).normalized, Vector3.up);
            if (dress != null && !mat) { StripVisual(go); if (!dress.KitFence(name, a, b)) dress.Line("Fence_Heras", a, b); }
        }

        /// <summary>Obstacle prop (kiosk, stall, statue) that carves the NavMesh.</summary>
        public GameObject Prop(string name, float x, float z, Vector3 size, Material mat = null, float yaw = 0)
        {
            var go = Box(name, props, new Vector3(x, size.y * .5f, z), size, mat ? mat : GreyboxMaterials.Prop);
            go.transform.localRotation = Quaternion.Euler(0, yaw, 0);
            if (dress != null && (name.Contains("Stall") || name.Contains("Grill")))
            {
                StripVisual(go);
                dress.Prop("Market_Stall", x, z, yaw);
            }
            return go;
        }

        /// <summary>Walkable decoration without a collider (rails, markings, kerb paint).</summary>
        public GameObject Decal(string name, float x1, float z1, float x2, float z2, float height, Material mat)
        {
            Norm(ref x1, ref x2); Norm(ref z1, ref z2);
            return Box(name, zones, new Vector3((x1 + x2) * .5f, height * .5f, (z1 + z2) * .5f), new Vector3(x2 - x1, height, z2 - z1), mat, false);
        }

        // ------------------------------------------------------------------ gameplay points

        public CityPoint Point(string id, CityPointType type, string name, float x, float z, float radius = 4f, Vector3 extent = default, float yaw = 0f, params string[] links)
        {
            var go = new GameObject(id);
            go.transform.SetParent(points, false);
            go.transform.localPosition = new Vector3(x, 0, z);
            go.transform.localRotation = Quaternion.Euler(0, yaw, 0);
            var p = go.AddComponent<CityPoint>();
            p.Configure(id, type, name, radius, extent, links);
            if (dress == null) Marker(id, type, new Vector3(x, 0, z), radius, extent, yaw);
            if (type != CityPointType.CameraStart)
                Label(name, new Vector3(x, 3.2f, z), 1.5f, new Color(1f, .95f, .55f));
            log.Add($"point {id} {type} ({x:0.#},{z:0.#}) r{radius:0.#}");
            return p;
        }

        void Marker(string id, CityPointType type, Vector3 at, float radius, Vector3 extent, float yaw)
        {
            var mat = GreyboxMaterials.ForPoint(type);
            if (extent.x > 0.01f && extent.z > 0.01f)
            {
                // zone outline: four thin strips
                var go = new GameObject("Marker " + id);
                go.transform.SetParent(markers, false);
                go.transform.localPosition = at; go.transform.localRotation = Quaternion.Euler(0, yaw, 0);
                float hx = extent.x * .5f, hz = extent.z * .5f, t = .35f;
                Box("e", go.transform, new Vector3(0, .07f, hz), new Vector3(extent.x, .04f, t), mat, false);
                Box("e", go.transform, new Vector3(0, .07f, -hz), new Vector3(extent.x, .04f, t), mat, false);
                Box("e", go.transform, new Vector3(hx, .07f, 0), new Vector3(t, .04f, extent.z), mat, false);
                Box("e", go.transform, new Vector3(-hx, .07f, 0), new Vector3(t, .04f, extent.z), mat, false);
            }
            else if (extent.x > 0.01f)
            {
                var go = Box("Marker " + id, markers, at + Vector3.up * .5f, new Vector3(extent.x, 1f, .25f), mat, false);
                go.transform.localRotation = Quaternion.Euler(0, yaw, 0);
            }
            else
            {
                var disc = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                disc.name = "Marker " + id;
                Object.DestroyImmediate(disc.GetComponent<Collider>());
                disc.transform.SetParent(markers, false);
                disc.transform.localPosition = at + Vector3.up * .06f;
                float r = Mathf.Clamp(radius, .8f, 7f);
                disc.transform.localScale = new Vector3(r * 2f, .02f, r * 2f);
                disc.GetComponent<MeshRenderer>().sharedMaterial = mat;
            }
        }

        /// <summary>Crowd route as a Unity Spline. Linear knots, so every segment stays on the walkable ground it was authored on.</summary>
        public CityPoint Route(string id, string name, bool closed, Vector2[] waypoints, params string[] links)
        {
            var first = new Vector3(waypoints[0].x, 0, waypoints[0].y);
            var go = new GameObject(id);
            go.transform.SetParent(routes, false);
            go.transform.localPosition = first;
            var container = go.AddComponent<SplineContainer>();
            var spline = container.Spline;
            spline.Clear();
            foreach (var w in waypoints)
                spline.Add(new BezierKnot(new float3(w.x - first.x, .05f, w.y - first.z)), TangentMode.Linear);
            spline.Closed = closed;
            var p = go.AddComponent<CityPoint>();
            p.Configure(id, CityPointType.CrowdRoute, name, 2f, Vector3.zero, links);

            if (dress != null)
            {
                log.Add($"route {id} {waypoints.Length} knots {container.CalculateLength():0} m closed={closed}");
                return p;
            }
            // visible ribbon for greybox review
            var lineGo = new GameObject("Route Line");
            lineGo.transform.SetParent(go.transform, false);
            var line = lineGo.AddComponent<LineRenderer>();
            line.useWorldSpace = false; line.alignment = LineAlignment.TransformZ;
            lineGo.transform.localRotation = Quaternion.Euler(90, 0, 0);
            line.widthMultiplier = .7f; line.sharedMaterial = GreyboxMaterials.Label;
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var pts = new List<Vector3>();
            float length = container.CalculateLength();
            int n = Mathf.Max(8, Mathf.CeilToInt(length / 2f));
            for (int i = 0; i <= n; i++)
            {
                Vector3 world = (Vector3)container.EvaluatePosition((float)i / n);
                world.y = .12f;
                pts.Add(lineGo.transform.InverseTransformPoint(world));
            }
            line.positionCount = pts.Count; line.SetPositions(pts.ToArray());
            Label(name, new Vector3(waypoints[0].x, 2.4f, waypoints[0].y), 1.3f, new Color(.5f, .95f, 1f));
            log.Add($"route {id} {waypoints.Length} knots {length:0} m closed={closed}");
            return p;
        }

        public void Label(string text, Vector3 at, float worldHeight, Color color)
        {
            if (dress != null) return;   // dressed areas: no review labels
            var go = new GameObject("Label " + text);
            go.transform.SetParent(labels, false);
            go.transform.localPosition = at;
            go.transform.localRotation = LabelRotation;
            var tm = go.AddComponent<TextMesh>();
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            tm.font = font; tm.text = text; tm.fontSize = 64; tm.characterSize = worldHeight * 10f / 64f / 1.4f;
            tm.anchor = TextAnchor.MiddleCenter; tm.alignment = TextAlignment.Center; tm.color = color;
            go.GetComponent<MeshRenderer>().sharedMaterial = font.material;
            go.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
    }
}
#endif
