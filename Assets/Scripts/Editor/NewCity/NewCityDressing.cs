#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace HooliganManager.NewCity.EditorTools
{
    public enum Facing { South, North, West, East }
    public enum RowEnds { None, Ends, Corners }

    /// <summary>
    /// WP7 dressing: places the WP4 building kit, WP5 vehicles/props and simple procedural stadium
    /// parts over a greybox layout. Gameplay geometry (box colliders for the NavMesh, CityPoints,
    /// routes) stays exactly as in the greybox; everything placed here is visual only.
    /// Kit conventions (WP4/WP5 docs): buildings pivot front-left-bottom, facade -Z, snap along +X;
    /// vehicles face +Z, pivot ground centre; props face -Z, pivot bottom centre.
    /// </summary>
    public sealed partial class Dresser
    {
        public const string ArtRoot = "Assets/NewCity/Art/";
        public const string DressFolder = "Assets/NewCity/Dressing/";

        public readonly HashSet<string> ShopRows = new HashSet<string>();
        public readonly List<string> Missing = new List<string>();
        public int Modules, PropCount, VehicleCount, LampCount, TreeCount;

        readonly Transform root, kit, props, vehicles, trees, stadium, signs, pools;
        readonly List<Rect> roads = new List<Rect>();
        readonly List<bool> roadAlongX = new List<bool>();
        readonly List<Rect> blocked = new List<Rect>();
        readonly Dictionary<string, GameObject> models = new Dictionary<string, GameObject>();
        readonly Dictionary<string, Material> library = new Dictionary<string, Material>();
        readonly Dictionary<string, Material> own = new Dictionary<string, Material>();

        public static bool KitAvailable => File.Exists(ArtRoot + "Models/Buildings/Terrace_2S_W5_Plain.fbx") && File.Exists(ArtRoot + "Materials/M_Brick_Red.mat");

        public Dresser(Transform areaRoot)
        {
            root = new GameObject("Dressing").transform;
            root.SetParent(areaRoot, false);
            kit = Child("Buildings (kit)"); props = Child("Props"); vehicles = Child("Vehicles"); trees = Child("Trees");
            stadium = Child("Stadium"); signs = Child("Signs"); pools = Child("Dusk light pools");
            var ignore = root.gameObject.AddComponent<Unity.AI.Navigation.NavMeshModifier>();
            ignore.ignoreFromBuild = true;   // visual only: the greybox colliders drive the NavMesh
        }

        public Transform Child(string name)
        {
            var t = new GameObject(name).transform;
            t.SetParent(root, false);
            return t;
        }

        public GameObject DuskPools => pools.gameObject;

        // ------------------------------------------------------------------ materials

        public Material Lib(string name)
        {
            if (library.TryGetValue(name, out var m)) return m;
            m = AssetDatabase.LoadAssetAtPath<Material>(ArtRoot + "Materials/" + name + ".mat");
            if (!m) Missing.Add(name + ".mat");
            library[name] = m;
            return m;
        }

        /// <summary>Simple own material (URP Lit) saved under Assets/NewCity/Dressing/Materials.</summary>
        public Material Own(string name, Color color, float smooth = .2f, Color emission = default)
        {
            if (own.TryGetValue(name, out var m)) return m;
            string path = DressFolder + "Materials/" + name + ".mat";
            m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m)
            {
                Directory.CreateDirectory(DressFolder + "Materials");
                m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(m, path);
            }
            m.SetColor("_BaseColor", color);
            m.SetFloat("_Smoothness", smooth);
            if (emission.maxColorComponent > 0)
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", emission);
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            }
            EditorUtility.SetDirty(m);
            own[name] = m;
            return m;
        }

        /// <summary>Greybox material -> library material for dressed areas (boxes get metric UVs).</summary>
        public Material Map(Material greybox, string objectName)
        {
            if (!greybox) return greybox;
            string n = greybox.name.Replace("GB_", "");
            string lib;
            switch (n)
            {
                case "Asphalt": lib = "M_Asphalt"; break;
                case "Pavement": lib = "M_Pavement"; break;
                case "Plaza": lib = "M_Pavement"; break;
                case "Ballast": return Own("M_Ballast", new Color(.36f, .33f, .30f), .05f);
                case "Yard": case "Platform": lib = "M_Concrete"; break;
                case "Grass": lib = "M_Grass"; break;
                case "Stadium": case "Terrace": case "HQ": case "Station": lib = "M_Brick_Red"; break;
                case "TerraceAlt": case "Pub": case "Police": lib = "M_Brick_Brown"; break;
                case "Civic": case "Church": lib = "M_Stone_Trim"; break;
                case "Industrial": case "Barrier": lib = "M_Metal_Galvanised"; break;
                case "Fence": case "Rail": case "Prop": lib = "M_Metal_Dark"; break;
                case "Shop": lib = "M_Wood_Paint"; break;
                case "Cobble": lib = "M_Cobble"; break;   // 24 Dec A5-A8
                case "Sand": lib = "M_Sand"; break;
                case "Water": return Own("M_Water", new Color(.12f, .26f, .32f), .9f);
                default: return greybox;
            }
            var m = Lib(lib);
            return m ? m : greybox;
        }

        /// <summary>Unit cube with world-aligned metric UVs (1 UV = 1 m, like the kit) for a box at centre/size.</summary>
        public static Mesh MetricCube(Vector3 centre, Vector3 size)
        {
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var tri = new List<int>();
            void Face(Vector3 n, Vector3 u, Vector3 w)
            {
                int b = v.Count;
                Vector3 c = n * .5f;
                Vector3[] q = { c - u * .5f - w * .5f, c + u * .5f - w * .5f, c + u * .5f + w * .5f, c - u * .5f + w * .5f };
                foreach (var p in q)
                {
                    v.Add(p);
                    var world = centre + Vector3.Scale(p, size);
                    uv.Add(new Vector2(Vector3.Dot(world, u), Vector3.Dot(world, w)));
                }
                tri.AddRange(new[] { b, b + 2, b + 1, b, b + 3, b + 2 });
            }
            Face(Vector3.up, Vector3.right, Vector3.forward);
            Face(Vector3.down, Vector3.right, Vector3.back);
            Face(Vector3.forward, Vector3.left, Vector3.up);
            Face(Vector3.back, Vector3.right, Vector3.up);
            Face(Vector3.right, Vector3.forward, Vector3.up);
            Face(Vector3.left, Vector3.back, Vector3.up);
            var mesh = new Mesh { name = "MetricBox" };
            mesh.SetVertices(v); mesh.SetUVs(0, uv); mesh.SetTriangles(tri, 0);
            mesh.SetColors(Enumerable.Repeat(Color.white, v.Count).ToList());
            mesh.RecalculateNormals(); mesh.RecalculateTangents(); mesh.RecalculateBounds();
            return mesh;
        }

        // ------------------------------------------------------------------ kit instancing

        GameObject Model(string folder, string name)
        {
            string key = folder + "/" + name;
            if (models.TryGetValue(key, out var m)) return m;
            m = AssetDatabase.LoadAssetAtPath<GameObject>(ArtRoot + "Models/" + folder + "/" + name + ".fbx");
            if (!m) Missing.Add(key);
            models[key] = m;
            return m;
        }

        public GameObject Place(string folder, string name, Transform parent, Vector3 pos, float yaw, Vector3 scale)
        {
            var model = Model(folder, name);
            if (!model) return null;
            var go = (GameObject)PrefabUtility.InstantiatePrefab(model, parent);
            // Measured in Unity (bridge dump-kit): every WP4/WP5 model imports turned 180 degrees from its doc
            // convention (buildings extend -X/-Z with the facade at +Z; vehicles have headlights at -Z),
            // so all kit models get +180 on top of the doc-convention yaw used by the layout code.
            yaw += 180f;
            go.transform.SetPositionAndRotation(pos, Quaternion.Euler(0, yaw, 0));
            go.transform.localScale = scale;
            foreach (var t in go.GetComponentsInChildren<Transform>(true))
                GameObjectUtility.SetStaticEditorFlags(t.gameObject, StaticEditorFlags.ReflectionProbeStatic | StaticEditorFlags.OccludeeStatic | StaticEditorFlags.BatchingStatic);
            return go;
        }

        /// <summary>Local-space bounds of a model's LOD0 meshes (for barrier/fence pitch).</summary>
        public Bounds ModelBounds(string folder, string name)
        {
            var model = Model(folder, name);
            var b = new Bounds(Vector3.zero, Vector3.zero); bool any = false;
            if (!model) return new Bounds(Vector3.zero, Vector3.one);
            var inv = model.transform.worldToLocalMatrix;
            foreach (var mf in model.GetComponentsInChildren<MeshFilter>(true))
            {
                if (!mf.sharedMesh || mf.name.Contains("_LOD1") || mf.name.Contains("_LOD2")) continue;
                var mb = mf.sharedMesh.bounds; var m = inv * mf.transform.localToWorldMatrix;
                for (int i = 0; i < 8; i++)
                {
                    var c = mb.center + Vector3.Scale(mb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                    var p = m.MultiplyPoint3x4(c);
                    if (!any) { b = new Bounds(p, Vector3.zero); any = true; } else b.Encapsulate(p);
                }
            }
            return b;
        }

        static uint Hash(string s, int i)
        {
            uint h = 2166136261;
            foreach (char c in s) { h ^= c; h *= 16777619; }
            h ^= (uint)i * 2654435761u; h ^= h >> 15; h *= 2246822519u; h ^= h >> 13;
            return h;
        }

        // ------------------------------------------------------------------ registration from the greybox

        public void AddRoad(Rect r, bool alongX) { roads.Add(r); roadAlongX.Add(alongX); }
        public void AddBlocked(Rect r) => blocked.Add(r);

        public bool OnRoad(Vector2 p, float margin = 0f) => roads.Any(r => Expand(r, margin).Contains(p));
        public bool Blocked(Vector2 p, float margin = 0f) => blocked.Any(r => Expand(r, margin).Contains(p));
        /// <summary>WP9b: for a point near a road edge, the edge line point and whether the kerb runs along X.</summary>
        public bool KerbLine(Vector2 p, out Vector2 at, out bool alongX)
        {
            at = p; alongX = true;
            foreach (var r in roads)
            {
                if (!Expand(r, .8f).Contains(p)) continue;
                float dx = Mathf.Min(Mathf.Abs(p.x - r.xMin), Mathf.Abs(p.x - r.xMax)), dz = Mathf.Min(Mathf.Abs(p.y - r.yMin), Mathf.Abs(p.y - r.yMax));
                alongX = dz < dx;
                at = alongX ? new Vector2(p.x, Mathf.Abs(p.y - r.yMin) < Mathf.Abs(p.y - r.yMax) ? r.yMin - .2f : r.yMax + .2f)
                            : new Vector2(Mathf.Abs(p.x - r.xMin) < Mathf.Abs(p.x - r.xMax) ? r.xMin - .2f : r.xMax + .2f, p.y);
                return true;
            }
            return false;
        }
        static Rect Expand(Rect r, float m) => Rect.MinMaxRect(r.xMin - m, r.yMin - m, r.xMax + m, r.yMax + m);


        // ------------------------------------------------------------------ keep trees and street props off the carriageway (WP9b)

        /// <summary>Props that belong on the road by design (closures, crossings, track).</summary>
        static readonly string[] RoadFurniture = { "Barrier", "Cone", "Boom", "Buffer", "Track", "Rail", "Crossing", "Kerb", "Bollard", "Zebra", "Signal", "Roadblock", "Lamp", "Sign" };
        public int MovedOffRoad, RemovedOnRoad;
        public readonly List<string> StillOnRoad = new List<string>();

        static bool IsRoadFurniture(string n) => RoadFurniture.Any(k => n.IndexOf(k, System.StringComparison.OrdinalIgnoreCase) >= 0);

        /// <summary>Moves every tree, planter and street prop whose footprint touches a road (kerb clearance .8 m)
        /// to the nearest pavement / verge spot that is clear of roads and buildings; removes it if there is none.
        /// Records what is left for the build report and the new-city checks.</summary>
        public void ClearRoads()
        {
            foreach (var root in new[] { trees, props })
                foreach (var t in root.Cast<Transform>().ToList())
                {
                    if (root == props && IsRoadFurniture(t.name)) continue;
                    var rs = t.GetComponentsInChildren<Renderer>(true); if (rs.Length == 0) continue;
                    var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
                    float m = (root == trees ? .7f : Mathf.Clamp(Mathf.Max(b.extents.x, b.extents.z), .2f, 3f)) + .8f;
                    var p = root == trees ? new Vector2(t.position.x, t.position.z) : new Vector2(b.center.x, b.center.z);
                    if (!OnRoad(p, m)) continue;
                    var start = p; bool ok = false;
                    for (int round = 0; round < 4 && !ok; round++)
                    {
                        var cands = new List<Vector2>();
                        foreach (var road in roads)
                        {
                            var e = Expand(road, m + .05f); if (!e.Contains(p)) continue;
                            cands.Add(new Vector2(e.xMin, p.y)); cands.Add(new Vector2(e.xMax, p.y));
                            cands.Add(new Vector2(p.x, e.yMin)); cands.Add(new Vector2(p.x, e.yMax));
                        }
                        var clear = cands.Where(c => !OnRoad(c, m) && !Blocked(c, m * .5f)).OrderBy(c => (c - start).sqrMagnitude).ToList();
                        if (clear.Count > 0) { p = clear[0]; ok = true; }
                        else if (cands.Count > 0) p = cands.OrderBy(c => (c - start).sqrMagnitude).First();
                        else break;
                    }
                    if (ok && (p - start).magnitude < 12f) { t.position += new Vector3(p.x - start.x, 0, p.y - start.y); MovedOffRoad++; }
                    else { Object.DestroyImmediate(t.gameObject); RemovedOnRoad++; }
                }
            // verify: anything left whose footprint touches a road
            StillOnRoad.Clear();
            foreach (var root in new[] { trees, props })
                foreach (Transform t in root)
                {
                    if (root == props && IsRoadFurniture(t.name)) continue;
                    var rs = t.GetComponentsInChildren<Renderer>(true); if (rs.Length == 0) continue;
                    var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
                    var p = root == trees ? new Vector2(t.position.x, t.position.z) : new Vector2(b.center.x, b.center.z);
                    float m = root == trees ? .7f : Mathf.Clamp(Mathf.Max(b.extents.x, b.extents.z), .2f, 3f);
                    if (OnRoad(p, m)) StillOnRoad.Add($"{t.name} ({p.x:0.0}, {p.y:0.0})");
                }
        }
        // ------------------------------------------------------------------ terraces and shop parades

        static void Frame(Facing f, Rect r, out Vector3 origin, out Vector3 dir, out float yaw, out float length)
        {
            switch (f)
            {
                case Facing.South: origin = new Vector3(r.xMin, 0, r.yMin); dir = Vector3.right; yaw = 0; length = r.width; break;
                case Facing.North: origin = new Vector3(r.xMax, 0, r.yMax); dir = Vector3.left; yaw = 180; length = r.width; break;
                case Facing.West: origin = new Vector3(r.xMin, 0, r.yMax); dir = Vector3.back; yaw = 90; length = r.height; break;
                default: origin = new Vector3(r.xMax, 0, r.yMin); dir = Vector3.forward; yaw = -90; length = r.height; break;
            }
        }

        static readonly string[] TerraceVariants = { "Plain", "Plain", "Bay", "Bay", "Render" };
        static readonly string[] ShopTypes = { "Classic", "TwinDoor", "Takeaway", "Pentice", "Classic" };
        static readonly string[] UpperVariants = { "Brick", "Brick", "Render", "Parapet" };

        /// <summary>One row of kit modules filling the footprint's street frontage.</summary>
        public void Row(string name, Rect r, int storeys, Facing f, RowEnds ends)
        {
            Frame(f, r, out var origin, out var dir, out float yaw, out float length);
            bool shops = ShopRows.Contains(name);
            string s = storeys >= 3 ? "3S" : "2S";
            var parent = new GameObject(name).transform; parent.SetParent(kit, false);

            // ends
            string startName = null, endName = null; float startW = 0, endW = 0;
            if (shops && ends != RowEnds.None && length >= 32)
            {
                bool chippy = Hash(name, 1) % 3 == 0;
                string corner = chippy ? "CornerShop_Chippy_" : (storeys >= 3 ? "CornerFlats_4S_" : "CornerFlats_3S_");
                startName = corner + "L"; endName = (Hash(name, 2) % 3 == 0 ? "CornerShop_Chippy_" : corner) + "R";
                startW = startName.Contains("Chippy") ? 11 : 10; endW = endName.Contains("Chippy") ? 11 : 10;
            }
            else if (!shops && ends != RowEnds.None && length >= 14)
            {
                string kind = ends == RowEnds.Corners ? (Hash(name, 3) % 2 == 0 ? "_W5_Corner_" : "_W5_Corner_Bay_") : "_W5_End_";
                startName = "Terrace_" + s + kind + "L"; endName = "Terrace_" + s + kind + "R"; startW = endW = 5;
            }
            if (startName != null) { Place("Buildings", startName, parent, origin, yaw, Vector3.one); Modules++; }
            if (endName != null) { Place("Buildings", endName, parent, origin + dir * (length - endW), yaw, Vector3.one); Modules++; }

            // middle: widths from the kit, stretched slightly so they meet the ends exactly
            float middle = length - startW - endW;
            if (middle < 3.5f) return;
            float[] allowed = shops ? new[] { 5f, 6f } : new[] { 4f, 5f, 6f, 5f };
            var widths = new List<float>(); float sum = 0; int i = 0;
            while (sum < middle - 2.5f && i < 400)
            {
                float w = allowed[Hash(name, 10 + i) % allowed.Length];
                widths.Add(w); sum += w; i++;
            }
            if (widths.Count == 0) { widths.Add(Mathf.Clamp(middle, 4, 6)); sum = widths[0]; }
            float scale = middle / sum;
            if (scale > 1.2f && middle - sum >= 2.5f) { widths.Add(4); sum += 4; scale = middle / sum; }

            float offset = startW; string variant = null; int run = 0;
            for (int k = 0; k < widths.Count; k++)
            {
                if (run <= 0)
                {
                    // terraces repeat one house type for a run of 3-6 houses, like a real street
                    variant = shops ? UpperVariants[Hash(name, 100 + k) % UpperVariants.Length] : TerraceVariants[Hash(name, 100 + k) % TerraceVariants.Length];
                    run = 3 + (int)(Hash(name, 200 + k) % 4);
                }
                run--;
                int w = Mathf.RoundToInt(widths[k]);
                var pos = origin + dir * offset;
                var sc = new Vector3(scale, 1, 1);
                if (shops)
                {
                    string type = ShopTypes[Hash(name, 300 + k) % ShopTypes.Length];
                    Place("Buildings", $"Shop_{type}_W{w}", parent, pos, yaw, sc);
                    Place("Buildings", $"Upper_{(storeys >= 3 ? "2F" : "1F")}_W{w}_{variant}", parent, pos, yaw, sc);
                    Modules += 2;
                }
                else
                {
                    Place("Buildings", $"Terrace_{s}_W{w}_{variant}", parent, pos, yaw, sc);
                    Modules++;
                }
                offset += widths[k] * scale;
            }
        }


        // ------------------------------------------------------------------ A1 Market Street (WP8 part 4)

        /// <summary>A named High Street shop on a greybox plot: kit shopfront + floors above, stretched to the plot, name on the fascia.</summary>
        public void NamedShop(string text, float x1, float x2, float zFront, int storeys, Color board)
        {
            float w = x2 - x1; int kw = w >= 6.5f ? 6 : 5; var sc = new Vector3(w / kw, 1, 1);
            string type = ShopTypes[Hash(text, 1) % ShopTypes.Length], upper = UpperVariants[Hash(text, 2) % UpperVariants.Length];
            Place("Buildings", $"Shop_{type}_W{kw}", kit, new Vector3(x1, 0, zFront), 0, sc);
            Place("Buildings", $"Upper_{(storeys >= 3 ? "2F" : "1F")}_W{kw}_{upper}", kit, new Vector3(x1, 0, zFront), 0, sc);
            Modules += 2;
            Sign(text, new Vector3((x1 + x2) * .5f, 3.25f, zFront - .42f), 0, Mathf.Min(.5f, 1.6f * w / Mathf.Max(4, text.Length)), Color.white, new Vector2(w - .8f, .72f), Own("M_Sign_" + Hash(text, 3) % 997, board, .35f));
        }

        /// <summary>A visual-only primitive block (landmark details: church roof, parapets) with a library material.</summary>
        public GameObject Block(string name, Vector3 centre, Vector3 size, Vector3 euler, Material mat)
        {
            var b = GameObject.CreatePrimitive(PrimitiveType.Cube); Object.DestroyImmediate(b.GetComponent<Collider>());
            b.name = name; b.transform.SetParent(kit, false);
            b.transform.SetPositionAndRotation(centre, Quaternion.Euler(euler)); b.transform.localScale = size;
            b.GetComponent<MeshRenderer>().sharedMaterial = mat;
            GameObjectUtility.SetStaticEditorFlags(b, StaticEditorFlags.ReflectionProbeStatic | StaticEditorFlags.BatchingStatic);
            return b;
        }
        // ------------------------------------------------------------------ landmarks and stadium

        public void FirmPub(float x, float z)
        {
            // The kit's Crown, re-signed as The Firm Pub (pub 12 m on the right, beer garden on the left).
            var pub = Place("Buildings", "Pub_TheCrown", kit, new Vector3(x, 0, z), 0, Vector3.one);
            if (pub) { pub.name = "The Firm Pub (Pub_TheCrown)"; Modules++; }
            Sign("THE FIRM PUB", new Vector3(x + 14f, 3.95f, z - .75f), 0, .95f, new Color(1f, .84f, .55f), new Vector2(8.6f, 1.25f), Own("M_Sign_Board", new Color(.07f, .07f, .08f), .4f));
        }

        /// <summary>A text sign on a board, facing -Z rotated by yaw (towards the street).</summary>
        public GameObject Sign(string text, Vector3 at, float yaw, float letterHeight, Color color, Vector2 board, Material boardMat)
        {
            var go = new GameObject("Sign " + text);
            go.transform.SetParent(signs, false);
            go.transform.SetPositionAndRotation(at, Quaternion.Euler(0, yaw, 0));
            if (board.x > 0)
            {
                var b = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Object.DestroyImmediate(b.GetComponent<Collider>());
                b.name = "Board"; b.transform.SetParent(go.transform, false);
                b.transform.localPosition = new Vector3(0, 0, .08f); b.transform.localScale = new Vector3(board.x, board.y, .12f);
                b.GetComponent<MeshRenderer>().sharedMaterial = boardMat;
                GameObjectUtility.SetStaticEditorFlags(b, StaticEditorFlags.ReflectionProbeStatic | StaticEditorFlags.BatchingStatic);   // merged by NewCityCombine (flat colour)
            }
            var t = new GameObject("Text"); t.transform.SetParent(go.transform, false);
            t.transform.localPosition = new Vector3(0, 0, -.02f);
            var tm = t.AddComponent<TextMesh>();
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            tm.font = font; tm.text = text; tm.fontSize = 96; tm.fontStyle = FontStyle.Bold;
            tm.characterSize = letterHeight * 10f / 96f / .75f;
            tm.anchor = TextAnchor.MiddleCenter; tm.alignment = TextAlignment.Center; tm.color = color;
            var mr = t.GetComponent<MeshRenderer>();
            mr.sharedMaterial = font.material; mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return go;
        }


        /// <summary>Stepped Portland-stone war memorial (cenotaph) on the greybox memorial footprint.</summary>
        public void Memorial(float x, float z)
        {
            var parent = Child("Memorial"); var stone = Lib("M_Stone_Trim");
            Slab("Memorial step 1", parent, new Vector3(x, .15f, z), new Vector3(4.2f, .3f, 4.2f), stone);
            Slab("Memorial step 2", parent, new Vector3(x, .45f, z), new Vector3(3.4f, .3f, 3.4f), stone);
            Slab("Memorial plinth", parent, new Vector3(x, 1.2f, z), new Vector3(2.2f, 1.2f, 2.2f), stone);
            Slab("Memorial shaft", parent, new Vector3(x, 3.1f, z), new Vector3(1.3f, 2.6f, 1.3f), stone);
            Slab("Memorial cap", parent, new Vector3(x, 4.55f, z), new Vector3(1.6f, .3f, 1.6f), stone);
            foreach (var (dx, dz) in new[] { (-1.6f, -1.6f), (1.6f, -1.6f), (-1.6f, 1.6f), (1.6f, 1.6f) })
                Slab("Memorial wreath", parent, new Vector3(x + dx * .62f, .75f, z + dz * .62f), new Vector3(.5f, .12f, .5f), Own("M_Wreath_Red", new Color(.62f, .08f, .07f)));
        }
        GameObject Slab(string name, Transform parent, Vector3 centre, Vector3 size, Material mat, Quaternion? rot = null)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.name = name; go.transform.SetParent(parent, false);
            go.transform.localPosition = centre; go.transform.localRotation = rot ?? Quaternion.identity;
            go.transform.localScale = size;
            if (!rot.HasValue) go.GetComponent<MeshFilter>().sharedMesh = MetricCube(centre, size);
            go.GetComponent<MeshRenderer>().sharedMaterial = mat;
            GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.ReflectionProbeStatic | StaticEditorFlags.OccludeeStatic | StaticEditorFlags.BatchingStatic);
            return go;
        }

        /// <summary>
        /// One stand: brick back wall on the outer side, a raked seating deck down to the pitch, a dark
        /// roof over the back two thirds with a red fascia. seats = the side the seats face (the pitch side).
        /// </summary>
        public void Stand(string name, Rect r, float height, Facing seats)
        {
            var parent = new GameObject(name).transform; parent.SetParent(stadium, false);
            var brick = Lib("M_Brick_Red"); var concrete = Lib("M_Concrete"); var roof = Lib("M_Metal_Dark");
            var seat = Own("M_Stadium_Seats", new Color(.62f, .07f, .08f), .35f);
            var fascia = Own("M_Stadium_Red", new Color(.70f, .08f, .09f), .3f);
            bool alongX = seats == Facing.North || seats == Facing.South;
            float len = alongX ? r.width : r.height, depth = alongX ? r.height : r.width;
            // outer edge = opposite the seats; unit vector from the outer edge towards the pitch
            Vector3 toPitch = seats == Facing.North ? Vector3.forward : seats == Facing.South ? Vector3.back : seats == Facing.East ? Vector3.right : Vector3.left;
            Vector3 along = alongX ? Vector3.right : Vector3.forward;
            Vector3 centre = new Vector3(r.center.x, 0, r.center.y);
            Vector3 outer = centre - toPitch * depth * .5f;
            float wall = 1.6f;
            Vector3 Size(float a, float h, float d) => alongX ? new Vector3(a, h, d) : new Vector3(d, h, a);

            // back wall with a glazed concourse band and a plinth
            Slab("Back wall", parent, outer + toPitch * wall * .5f + Vector3.up * height * .5f, Size(len, height, wall), brick);
            Slab("Plinth", parent, outer - toPitch * .15f + Vector3.up * .6f, Size(len, 1.2f, .5f), concrete);
            var glass = Lib("M_Window_Glass");
            if (glass) Slab("Concourse glazing", parent, outer - toPitch * .06f + Vector3.up * 4.2f, Size(len - 6f, 2.4f, .2f), glass);
            Slab("Upper band", parent, outer - toPitch * .1f + Vector3.up * (height - 1.6f), Size(len, 1.2f, .4f), concrete);

            // raked seating deck from the pitch edge (1.5 m) up to the back wall (height - 3 m)
            float rise = height - 4.5f, run = depth - wall;
            float slope = Mathf.Atan2(rise, run) * Mathf.Rad2Deg;
            var deckCentre = outer + toPitch * (wall + run * .5f) + Vector3.up * (1.5f + rise * .5f);
            var look = Quaternion.LookRotation(-toPitch, Vector3.up) * Quaternion.Euler(-slope, 0, 0);
            var deck = Slab("Seating", parent, deckCentre, new Vector3(len, .5f, Mathf.Sqrt(rise * rise + run * run)), seat, look);
            deck.transform.localRotation = Quaternion.LookRotation(-toPitch, Vector3.up) * Quaternion.Euler(-slope, 0, 0);
            Slab("Front wall", parent, outer + toPitch * (depth - .2f) + Vector3.up * .75f, Size(len, 1.5f, .4f), concrete);

            // roof over the back 70 % with a red fascia on the pitch side
            float roofDepth = depth * .72f;
            Slab("Roof", parent, outer + toPitch * roofDepth * .5f + Vector3.up * (height + .3f), Size(len + .6f, .5f, roofDepth + .6f), roof);
            Slab("Roof fascia", parent, outer + toPitch * roofDepth + Vector3.up * (height + .1f), Size(len + .6f, 1.4f, .3f), fascia);
            Slab("Back fascia", parent, outer - toPitch * .35f + Vector3.up * (height + .2f), Size(len + .6f, 1.2f, .3f), fascia);
        }

        public void Banners(Vector3 from, Vector3 to, float spacing, float y, float yaw)
        {
            var red = Own("M_Stadium_Red", new Color(.70f, .08f, .09f), .3f);
            var dir = (to - from); float len = dir.magnitude; dir /= len;
            for (float d = spacing * .5f; d < len; d += spacing)
            {
                var p = from + dir * d;
                var b = Slab("Banner", stadium, p + Vector3.up * y, Vector3.one, red, Quaternion.Euler(0, yaw, 0));
                b.transform.localScale = new Vector3(2.6f, 8f, .12f);
                Sign("RFC", p + Vector3.up * (y + 1.6f) + Quaternion.Euler(0, yaw, 0) * new Vector3(0, 0, -.1f), yaw, .9f, new Color(1, 1, 1), Vector2.zero, null);
            }
        }

        public void Floodlight(Vector3 at, Vector3 pitchCentre, float height)
        {
            var parent = new GameObject("Floodlight").transform; parent.SetParent(stadium, false);
            var steel = Lib("M_Metal_Galvanised");
            Slab("Mast", parent, at + Vector3.up * height * .5f, new Vector3(1.1f, height, 1.1f), steel);
            var head = new GameObject("Head").transform; head.SetParent(parent, false);
            var flat = pitchCentre - at; flat.y = 0;
            head.SetPositionAndRotation(at + Vector3.up * (height + 1.5f), Quaternion.LookRotation(flat.normalized, Vector3.up) * Quaternion.Euler(25, 0, 0));
            var frame = GameObject.CreatePrimitive(PrimitiveType.Cube); Object.DestroyImmediate(frame.GetComponent<Collider>());
            frame.name = "Frame"; frame.transform.SetParent(head, false); frame.transform.localScale = new Vector3(8f, 4f, .5f);
            frame.GetComponent<MeshRenderer>().sharedMaterial = steel;
            var lamps = GameObject.CreatePrimitive(PrimitiveType.Quad); Object.DestroyImmediate(lamps.GetComponent<Collider>());
            lamps.name = "Lamps"; lamps.transform.SetParent(head, false);
            lamps.transform.localPosition = new Vector3(0, 0, .26f); lamps.transform.localRotation = Quaternion.Euler(0, 180, 0);
            lamps.transform.localScale = new Vector3(7.4f, 3.4f, 1f);
            lamps.GetComponent<MeshRenderer>().sharedMaterial = Own("M_Floodlight", new Color(.9f, .92f, .95f), .5f, new Color(6f, 6f, 5.6f));
        }

        // ------------------------------------------------------------------ vehicles, props, trees

        public GameObject Vehicle(string name, float x, float z, float yaw)
        {
            var v = Place("Vehicles", name, vehicles, new Vector3(x, 0, z), yaw, Vector3.one);
            if (v) { VehicleCount++; HooliganManager.NewCity.VehicleSizing.Apply(v); }   // 23 Dec: old civilian cars were half the police car: one model-level size rule
            // parked kit cars stay batching-static (merged by NewCityCombine): the WP9b draw-call budget wins over their display scale
            // 19 Dec: police vans stay batching-static like every parked car (8 live vans cost ~400 draw calls in the A3 yard);
            // WP10 Police mode spawns its own live vans when it resumes.
            return v;
        }

        public GameObject Prop(string name, float x, float z, float yaw)
        {
            var p = Place("Props", name, props, new Vector3(x, 0, z), yaw, Vector3.one);
            if (p) PropCount++;
            return p;
        }

        /// <summary>Barriers or fence panels end to end from a to b (props face -Z, run along local X).</summary>
        public void Line(string prop, Vector3 a, Vector3 b, string every3rd = null)
        {
            var bounds = ModelBounds("Props", prop);
            float pitch = Mathf.Max(1f, bounds.size.x - .05f);
            var d = b - a; float len = d.magnitude; if (len < .5f) return;
            var dir = d / len;
            float yaw = Mathf.Atan2(-dir.z, dir.x) * Mathf.Rad2Deg;   // local +X along dir
            int n = Mathf.Max(1, Mathf.FloorToInt(len / pitch));
            float start = (len - n * pitch) * .5f + pitch * .5f;
            for (int i = 0; i < n; i++)
            {
                var p = a + dir * (start + i * pitch);
                Prop(every3rd != null && i % 3 == 1 ? every3rd : prop, p.x, p.z, yaw);
            }
        }

        /// <summary>WP6 vegetation prefab (planters, bushes, hedges); false when it is not imported.</summary>
        public bool Nature(string name, float x, float z, float yaw)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/NewCity/Art/Prefabs/Nature/" + name + ".prefab");
            if (!prefab) return false;
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, trees);
            go.transform.SetPositionAndRotation(new Vector3(x, 0, z), Quaternion.Euler(0, yaw, 0));
            foreach (var g in go.GetComponentsInChildren<Transform>()) GameObjectUtility.SetStaticEditorFlags(g.gameObject, StaticEditorFlags.ReflectionProbeStatic | StaticEditorFlags.BatchingStatic);
            PropCount++;
            return true;
        }

        static readonly string[] TreeKinds = { "Tree_Street_Lime", "Tree_Street_Plane", "Tree_Street_Tall", "Tree_Young" };

        public void Tree(float x, float z, float size, int seed)
        {
            var kitTree = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/NewCity/Art/Prefabs/Nature/" + TreeKinds[Hash("treekind", seed) % TreeKinds.Length] + ".prefab");
            if (kitTree)
            {
                // WP6 street tree (LODs, shared materials) instead of the primitive placeholder
                var tree = (GameObject)PrefabUtility.InstantiatePrefab(kitTree, trees);
                tree.transform.SetPositionAndRotation(new Vector3(x, 0, z), Quaternion.Euler(0, Hash("treeyaw", seed) % 360, 0));
                tree.transform.localScale = Vector3.one * Mathf.Lerp(.9f, 1.1f, (Hash("treesize", seed) % 100) / 100f) * size;
                foreach (var g in tree.GetComponentsInChildren<Transform>()) GameObjectUtility.SetStaticEditorFlags(g.gameObject, StaticEditorFlags.ReflectionProbeStatic | StaticEditorFlags.BatchingStatic);
                TreeCount++;
                return;
            }
            var t = new GameObject("Tree").transform; t.SetParent(trees, false);
            t.localPosition = new Vector3(x, 0, z);
            var bark = Own("M_Tree_Bark", new Color(.27f, .21f, .16f), .1f);
            var leaves = new[] { Own("M_Tree_Leaves_A", new Color(.24f, .38f, .14f), .12f), Own("M_Tree_Leaves_B", new Color(.30f, .44f, .16f), .12f) };
            var trunk = GameObject.CreatePrimitive(PrimitiveType.Cylinder); Object.DestroyImmediate(trunk.GetComponent<Collider>());
            trunk.name = "Trunk"; trunk.transform.SetParent(t, false);
            trunk.transform.localPosition = new Vector3(0, 1.6f * size, 0); trunk.transform.localScale = new Vector3(.32f, 1.6f, .32f) * size;
            trunk.GetComponent<MeshRenderer>().sharedMaterial = bark;
            uint h = Hash("tree", seed);
            for (int i = 0; i < 3; i++)
            {
                var c = GameObject.CreatePrimitive(PrimitiveType.Sphere); Object.DestroyImmediate(c.GetComponent<Collider>());
                c.name = "Crown"; c.transform.SetParent(t, false);
                float a = (h % 360) + i * 120f, rr = i == 0 ? 0 : .9f * size;
                c.transform.localPosition = new Vector3(Mathf.Cos(a * Mathf.Deg2Rad) * rr, (3.9f + (i == 0 ? 1.1f : 0)) * size, Mathf.Sin(a * Mathf.Deg2Rad) * rr);
                float s = (i == 0 ? 3.6f : 2.9f) * size;
                c.transform.localScale = new Vector3(s, s * .85f, s);
                c.GetComponent<MeshRenderer>().sharedMaterial = leaves[(h >> (i + 3)) % 2];
            }
            foreach (var g in t.GetComponentsInChildren<Transform>()) GameObjectUtility.SetStaticEditorFlags(g.gameObject, StaticEditorFlags.ReflectionProbeStatic | StaticEditorFlags.BatchingStatic);
            TreeCount++;
        }

        public void Courtyard(Rect r, string name)
        {
            if (r.width < 7 || r.height < 7) return;
            int n = Mathf.Clamp(Mathf.RoundToInt(r.width * r.height / 260f), 1, 4);
            for (int i = 0; i < n; i++)
            {
                uint h = Hash(name, 500 + i);
                float fx = .2f + (h % 600) / 1000f, fz = .2f + ((h >> 10) % 600) / 1000f;
                Tree(r.xMin + r.width * fx, r.yMin + r.height * fz, .85f + (h % 30) / 100f, (int)(h % 1000));
            }
        }

        // ------------------------------------------------------------------ street furniture

        Material poolMat;

        void Pool(Vector3 at)
        {
            if (!poolMat)
            {
                string path = DressFolder + "Materials/M_LightPool.mat";
                poolMat = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (!poolMat)
                {
                    Directory.CreateDirectory(DressFolder + "Materials");
                    poolMat = new Material(Shader.Find("HooliganManager/NewCity/LightPool"));
                    AssetDatabase.CreateAsset(poolMat, path);
                }
            }
            var q = GameObject.CreatePrimitive(PrimitiveType.Quad); Object.DestroyImmediate(q.GetComponent<Collider>());
            q.name = "Pool"; q.transform.SetParent(pools, false);
            q.transform.localPosition = at + Vector3.up * .06f; q.transform.localRotation = Quaternion.Euler(90, 0, 0);
            q.transform.localScale = new Vector3(11f, 11f, 1f);
            var mr = q.GetComponent<MeshRenderer>(); mr.sharedMaterial = poolMat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; mr.receiveShadows = false;
        }

        /// <summary>19 Dec budget pass: the dusk light-pool quads (one draw call each, up to ~80 per area) become one
        /// additive mesh per 64 m cell, in the same "Dusk light pools" root the preset switch toggles. Same quads,
        /// same UVs and material, so the look is unchanged (additive blending does not depend on draw order).</summary>
        public string MergePools(string sceneName, float cell = 64f)
        {
            var quads = pools.GetComponentsInChildren<MeshRenderer>(true).Where(r => r.name == "Pool").ToList();
            if (quads.Count == 0) return null;
            string folder = DressFolder + "Pools";
            Directory.CreateDirectory(folder);
            foreach (var old in AssetDatabase.FindAssets("t:Mesh", new[] { folder }).Select(AssetDatabase.GUIDToAssetPath).Where(p => Path.GetFileName(p).StartsWith(sceneName + "_")))
                AssetDatabase.DeleteAsset(old);
            var mat = quads[0].sharedMaterial; int meshes = 0;
            foreach (var cellGroup in quads.GroupBy(r => (Mathf.FloorToInt(r.transform.position.x / cell), Mathf.FloorToInt(r.transform.position.z / cell))))
            {
                var parts = cellGroup.Select(r => new CombineInstance { mesh = r.GetComponent<MeshFilter>().sharedMesh, transform = pools.worldToLocalMatrix * r.transform.localToWorldMatrix }).ToArray();
                var m = new Mesh { name = $"Pools {cellGroup.Key.Item1},{cellGroup.Key.Item2}" };
                m.CombineMeshes(parts, true, true, false); m.RecalculateBounds();
                AssetDatabase.CreateAsset(m, $"{folder}/{sceneName}_{cellGroup.Key.Item1}_{cellGroup.Key.Item2}.asset");
                var go = new GameObject("Pools " + cellGroup.Key); go.transform.SetParent(pools, false);
                go.AddComponent<MeshFilter>().sharedMesh = m;
                var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = mat;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; mr.receiveShadows = false;
                mr.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off; mr.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
                meshes++;
            }
            foreach (var q in quads) Object.DestroyImmediate(q.gameObject);
            return $"dusk light pools: {quads.Count} quads -> {meshes} cell meshes ({cell:0} m)";
        }


        /// <summary>A Victorian lamp with its dusk light pool at an explicit spot (squares, fan zones).</summary>
        public void Lamp(float x, float z, float yaw = 0f)
        {
            if (Prop("Lamp_Victorian", x, z, yaw)) { LampCount++; Pool(new Vector3(x, 0, z)); }
        }

        /// <summary>Club flag: 7 m galvanised pole with a red flag (and white band) facing +X turned by yaw.</summary>
        public GameObject Flag(float x, float z, float yaw = 0f)
        {
            var pole = Lib("M_Metal_Galvanised");
            var red = Own("M_Stadium_Red", new Color(.70f, .08f, .09f), .3f);
            var white = Own("M_Flag_White", new Color(.92f, .92f, .9f), .2f);
            var root = new GameObject("Flag").transform; root.SetParent(Child("Flags"), false);
            root.localPosition = new Vector3(x, 0, z); root.localRotation = Quaternion.Euler(0, yaw, 0);
            Slab("Pole", root, new Vector3(0, 3.5f, 0), new Vector3(.12f, 7f, .12f), pole, Quaternion.identity);
            Slab("Flag", root, new Vector3(1.0f, 6.1f, 0), new Vector3(1.8f, 1.1f, .04f), red, Quaternion.identity);
            Slab("Band", root, new Vector3(1.0f, 6.1f, 0), new Vector3(1.82f, .22f, .05f), white, Quaternion.identity);
            PropCount++; return root.gameObject;
        }

        /// <summary>Zebra crossings on every arm of every road junction, one combined mesh.</summary>
        void Zebras()
        {
            var verts = new List<Vector3>(); var tris = new List<int>();
            void Stripe(float x0, float z0, float x1, float z1)
            {
                int b = verts.Count;
                verts.Add(new Vector3(x0, .045f, z0)); verts.Add(new Vector3(x0, .045f, z1));
                verts.Add(new Vector3(x1, .045f, z1)); verts.Add(new Vector3(x1, .045f, z0));
                tris.AddRange(new[] { b, b + 1, b + 2, b, b + 2, b + 3 });
            }
            for (int i = 0; i < roads.Count; i++)
            {
                if (!roadAlongX[i]) continue;
                for (int j = 0; j < roads.Count; j++)
                {
                    if (roadAlongX[j]) continue;
                    Rect a = Expand(roads[i], .5f), b = Expand(roads[j], .5f);
                    float x0 = Mathf.Max(a.xMin, b.xMin), x1 = Mathf.Min(a.xMax, b.xMax), z0 = Mathf.Max(a.yMin, b.yMin), z1 = Mathf.Min(a.yMax, b.yMax);
                    if (x0 >= x1 || z0 >= z1) continue;
                    Rect h = roads[i], v = roads[j];
                    for (int side = -1; side <= 1; side += 2)
                    {
                        // arms of the east-west road (stripes run along X, repeated across its width)
                        float sx = side < 0 ? x0 - 4.5f : x1 + 1.5f;
                        if (side < 0 ? h.xMin < x0 - 6f : h.xMax > x1 + 6f)
                            for (float z = h.yMin + .6f; z + .5f <= h.yMax - .6f; z += 1f) Stripe(sx, z, sx + 3f, z + .5f);
                        // arms of the north-south road
                        float sz = side < 0 ? z0 - 4.5f : z1 + 1.5f;
                        if (side < 0 ? v.yMin < z0 - 6f : v.yMax > z1 + 6f)
                            for (float x = v.xMin + .6f; x + .5f <= v.xMax - .6f; x += 1f) Stripe(x, sz, x + .5f, sz + 3f);
                    }
                }
            }
            if (verts.Count == 0) return;
            var mesh = new Mesh { name = "Zebra crossings", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            mesh.SetVertices(verts); mesh.SetTriangles(tris, 0);
            mesh.SetUVs(0, verts.Select(p => new Vector2(p.x, p.z)).ToList());
            mesh.SetColors(Enumerable.Repeat(Color.white, verts.Count).ToList());
            mesh.RecalculateNormals(); mesh.RecalculateBounds();
            var go = new GameObject("Zebra crossings"); go.transform.SetParent(Child("Road markings"), false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = Own("M_Road_Paint", new Color(.92f, .92f, .9f), .35f);
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            Crossings = verts.Count / 4;
        }
        public int Crossings;
        /// <summary>Kerbs, lamps (with dusk light pools) and bins along every road; call after the layout.</summary>
        public void Finish(float lampSpacing = 26f)
        {
            ClearRoads();
            Zebras();
            var kerbMat = Lib("M_Stone_Trim") ?? Lib("M_Concrete");
            var kerbs = Child("Kerbs");
            for (int i = 0; i < roads.Count; i++)
            {
                var r = roads[i]; bool ax = roadAlongX[i];
                foreach (float side in new[] { -1f, 1f })
                {
                    // kerb line split where other roads cross
                    float edge = ax ? (side < 0 ? r.yMin : r.yMax) : (side < 0 ? r.xMin : r.xMax);
                    float a0 = ax ? r.xMin : r.yMin, a1 = ax ? r.xMax : r.yMax;
                    var cuts = new List<Vector2>();
                    for (int j = 0; j < roads.Count; j++)
                    {
                        if (j == i) continue;
                        var o = roads[j];
                        bool crosses = ax ? (o.yMin <= edge + .5f && o.yMax >= edge - .5f) : (o.xMin <= edge + .5f && o.xMax >= edge - .5f);
                        if (crosses) cuts.Add(ax ? new Vector2(o.xMin, o.xMax) : new Vector2(o.yMin, o.yMax));
                    }
                    cuts.Sort((p, q) => p.x.CompareTo(q.x));
                    float cur = a0;
                    foreach (var c in cuts.Concat(new[] { new Vector2(a1, a1) }))
                    {
                        float segEnd = Mathf.Min(c.x, a1);
                        if (segEnd - cur > 1f)
                        {
                            float mid = (cur + segEnd) * .5f, len = segEnd - cur;
                            var centre = ax ? new Vector3(mid, .07f, edge - side * .15f) : new Vector3(edge - side * .15f, .07f, mid);
                            var size = ax ? new Vector3(len, .16f, .3f) : new Vector3(.3f, .16f, len);
                            Slab("Kerb", kerbs, centre, size, kerbMat);
                        }
                        cur = Mathf.Max(cur, c.y);
                    }

                    // lamps on the pavement 1 m behind the kerb, bins next to every third lamp
                    int n = 0;
                    for (float d = a0 + lampSpacing * (side < 0 ? .5f : 1f); d < a1 - 3f; d += lampSpacing)
                    {
                        float off = edge + side * 1.0f;
                        var p = ax ? new Vector3(d, 0, off) : new Vector3(off, 0, d);
                        var p2 = new Vector2(p.x, p.z);
                        if (OnRoad(p2, .6f) || Blocked(p2, .3f)) continue;
                        float yaw = ax ? (side > 0 ? 0 : 180) : (side > 0 ? 90 : -90);
                        if (Prop("Lamp_Victorian", p.x, p.z, yaw)) { LampCount++; Pool(p); }
                        if (n++ % 3 == 1)
                        {
                            var b = p + (ax ? Vector3.right : Vector3.forward) * 1.6f;
                            if (!OnRoad(new Vector2(b.x, b.z), .6f) && !Blocked(new Vector2(b.x, b.z), .3f)) Prop("Bin", b.x, b.z, yaw);
                        }
                    }
                }
            }
            Densify();   // 18 Dec density pass toward ref 1 (NewCityDensity.cs)
        }


        // ------------------------------------------------------------------ WP4b stadium kit + crowds


        // ------------------------------------------------------------------ WP4c station and police station kits (WP8)

        public int LandmarkPieces;
        public bool HasStationKit => Model("Station", "Station_Building");
        public bool HasPoliceKit => Model("PoliceStation", "PoliceStation_Main");

        /// <summary>One landmark kit piece (folder Station or PoliceStation), doc-convention yaw.</summary>
        public GameObject KitPiece(string folder, string name, Vector3 pos, float yaw, Vector3 scale)
        {
            var go = Place(folder, name, Child(folder), pos, yaw, scale);
            if (go) LandmarkPieces++;
            return go;
        }

        /// <summary>Modules end to end from a to b, each stretched to fit (pivot at the start, runs along local +X).</summary>
        public void KitRun(string folder, string name, Vector3 a, Vector3 b, float module, float scaleY = 1f, float scaleZ = 1f)
        {
            var dir = b - a; float length = dir.magnitude; if (length < .5f) return; dir /= length;
            int n = Mathf.Max(1, Mathf.RoundToInt(length / module)); float w = length / n;
            float yaw = Mathf.Atan2(-dir.z, dir.x) * Mathf.Rad2Deg;
            for (int i = 0; i < n; i++) KitPiece(folder, name, a + dir * (i * w), yaw, new Vector3(w / module, scaleY, scaleZ));
        }

        /// <summary>Kit replacement for a greybox fence line; false = use the default Heras panels.</summary>
        public bool KitFence(string name, Vector3 a, Vector3 b)
        {
            if (name.StartsWith("Yard wall") && HasPoliceKit) { KitRun("PoliceStation", "PoliceStation_YardWall_W10", a, b, 10f); return true; }
            if (name.StartsWith("Railway fence") && Model("Props", "Railings")) { Line("Railings", a, b); return true; }
            return false;
        }
        public int StadiumPieces;
        public bool HasStadiumKit => Model("Stadium", "Stadium_StandBay_W10");

        /// <summary>One stadium kit piece. Stand LOD Groups follow the WP4b advice (0.9/0.15/0.03), so the
        /// game camera uses LOD1 and LOD0 only for close-ups.</summary>
        public GameObject StadiumPiece(string name, Vector3 pos, float yaw, Vector3 scale, bool standLods = false)
        {
            var go = Place("Stadium", "Stadium_" + name, Child("Stadium"), pos, yaw, scale);
            if (!go) return null;
            StadiumPieces++;
            if (standLods && go.GetComponent<LODGroup>() is LODGroup lg)
            {
                var lods = lg.GetLODs(); float[] t = { .9f, .15f, .03f };
                for (int i = 0; i < lods.Length && i < t.Length; i++) lods[i].screenRelativeTransitionHeight = t[i];
                lg.SetLODs(lods);
            }
            return go;
        }

        /// <summary>
        /// Stands round a rectangular outline: four corner modules plus bay runs between them, facades
        /// on the outline. The kit is 24 m deep; it is scaled to <paramref name="depth"/> so the greybox
        /// footprints, colliders and pitch stay as designed (the rake gets steeper, closer to the refs).
        /// </summary>
        public void KitStands(Rect o, float depth)
        {
            float k = depth / 24f; var cs = new Vector3(k, 1, k);
            StadiumPiece("StandCorner", new Vector3(o.xMin, 0, o.yMin), 0, cs, true);
            StadiumPiece("StandCorner", new Vector3(o.xMax, 0, o.yMin), -90, cs, true);
            StadiumPiece("StandCorner", new Vector3(o.xMax, 0, o.yMax), 180, cs, true);
            StadiumPiece("StandCorner", new Vector3(o.xMin, 0, o.yMax), 90, cs, true);
            void Run(Vector3 start, Vector3 dir, float yaw, float length)
            {
                int n = Mathf.Max(1, Mathf.RoundToInt(length / 10f)); float w = length / n;
                for (int i = 0; i < n; i++) StadiumPiece("StandBay_W10", start + dir * (i * w), yaw, new Vector3(w / 10f, 1, k), true);
            }
            Run(new Vector3(o.xMin + depth, 0, o.yMin), Vector3.right, 0, o.width - 2 * depth);
            Run(new Vector3(o.xMax - depth, 0, o.yMax), Vector3.left, 180, o.width - 2 * depth);
            Run(new Vector3(o.xMin, 0, o.yMax - depth), Vector3.back, 90, o.height - 2 * depth);
            Run(new Vector3(o.xMax, 0, o.yMin + depth), Vector3.forward, -90, o.height - 2 * depth);
        }

        /// <summary>Kit floodlight mast with its lamp head aimed at <paramref name="target"/>.</summary>
        public void KitFloodlight(Vector3 at, Vector3 target)
        {
            var d = target - at;
            StadiumPiece("Floodlight", at, Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, Vector3.one);
        }

        /// <summary>Perimeter railing from a to b (faces the right-hand side of the a-to-b direction).</summary>
        public void KitFence(Vector3 a, Vector3 b)
        {
            var dir = b - a; float length = dir.magnitude; dir /= length;
            int n = Mathf.Max(1, Mathf.RoundToInt(length / 10f)); float w = length / n;
            float yaw = Mathf.Atan2(-dir.z, dir.x) * Mathf.Rad2Deg;
            for (int i = 0; i < n; i++) StadiumPiece("PerimeterFence_W10", a + dir * (i * w), yaw, new Vector3(w / 10f, 1, 1));
        }

        /// <summary>Club banner on a facade (pivot on the wall plane), recoloured red, with the club mark.</summary>
        public void KitBanner(Vector3 at, float yaw)
        {
            var go = StadiumPiece("BannerHanger", at, yaw, Vector3.one);
            if (!go) return;
            Recolour(go, "M_Fabric_Awning", Own("M_Stadium_Red", new Color(.70f, .08f, .09f), .3f));
            var rot = Quaternion.Euler(0, yaw, 0);
            Sign("RFC", at + Vector3.up * 4.2f + rot * new Vector3(0, 0, -.8f), yaw, .75f, Color.white, Vector2.zero, null);
        }

        /// <summary>Crest panel on a facade: red shield face with the club mark.</summary>
        public void KitCrest(Vector3 at, float yaw)
        {
            var go = StadiumPiece("CrestPanel", at, yaw, Vector3.one);
            if (!go) return;
            Recolour(go, "M_Signage", Own("M_Stadium_Red", new Color(.70f, .08f, .09f), .3f));
            var rot = Quaternion.Euler(0, yaw, 0);
            Sign("RFC", at + Vector3.up * 2.1f + rot * new Vector3(0, 0, -.32f), yaw, .62f, new Color(1f, .86f, .4f), Vector2.zero, null);
        }

        static void Recolour(GameObject go, string materialName, Material with)
        {
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                var mats = r.sharedMaterials; bool hit = false;
                for (int i = 0; i < mats.Length; i++) if (mats[i] && mats[i].name == materialName) { mats[i] = with; hit = true; }
                if (hit) r.sharedMaterials = mats;
            }
        }



        /// <summary>
        /// Impostor material for distant crowd people: bakes the supporter pose library into an atlas
        /// (rows = 10 variants, columns = 4 frames x 8 view directions, 64 x 128 px cells) seen from the
        /// game camera's ~50 degree elevation, once, into Assets/NewCity/Dressing/Crowd.
        /// </summary>
        public static Material ImpostorMaterial(CrowdPoseLibrary library = null, string key = "CrowdImpostors", bool rebake = false)
        {
            const int dirs = 8, frames = 4, cellW = 64, cellH = 128; const float elevation = 50f;
            string folder = DressFolder + "Crowd", png = folder + "/" + key + ".png", matPath = folder + "/M_" + key + ".mat";
            var source = library ? library : Resources.Load<CrowdPoseLibrary>("FloreswaCrowd/Poses");
            var runtime = Shader.Find("Hooligan/NewCity Crowd Impostor");
            if (!source || source.variants == null || !runtime) return null;
            int rows = source.variants.Length, cols = dirs * frames;
            // Box that holds every pose seen from the camera elevation (pivot at mid height).
            float height = 0, radius = 0;
            foreach (var v in source.variants) foreach (var m in v.poses)
            {
                if (!m) { Debug.LogWarning("[Dresser] null pose mesh in crowd library " + source.name); continue; }
                height = Mathf.Max(height, m.bounds.max.y);
                radius = Mathf.Max(radius, Mathf.Abs(m.bounds.min.x), Mathf.Abs(m.bounds.max.x), Mathf.Abs(m.bounds.min.z), Mathf.Abs(m.bounds.max.z));
            }
            radius = Mathf.Min(radius, .3f * height); // bounds include swinging arms and the walk cycle; a stray hand may clip at the cell edge
            float pivot = height * .5f, e = elevation * Mathf.Deg2Rad;
            float halfH = 1.04f * (pivot * Mathf.Cos(e) + radius * Mathf.Sin(e)), halfW = halfH * cellW / cellH;
            if (!rebake && File.Exists(png)) { var head = new byte[24]; using (var fs = File.OpenRead(png)) fs.Read(head, 0, 24); int h = head[20] << 24 | head[21] << 16 | head[22] << 8 | head[23]; if (h != rows * cellH) rebake = true; }   // variants added: rebake the atlas
            if (rebake || !File.Exists(png))
            {
                Directory.CreateDirectory(folder);
                var bake = new Material(Shader.Find("Hidden/NewCity/Crowd Impostor Bake"));
                if (source.atlas) { bake.SetTexture("_MainTex", source.atlas); bake.SetFloat("_Atlas", 1f); }   // 22 Dec: WP6b libraries sample the kit atlas (uv0), not vertex colour
                var rt = new RenderTexture(cols * cellW, rows * cellH, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
                var cmd = new UnityEngine.Rendering.CommandBuffer { name = "Crowd impostor bake" };
                cmd.SetRenderTarget(rt); cmd.ClearRenderTarget(true, true, Color.clear);
                var projection = Matrix4x4.Ortho(-halfW, halfW, -halfH, halfH, .1f, 30f);
                var target = new Vector3(0, pivot, 0);
                for (int row = 0; row < rows; row++)
                    for (int f = 0; f < frames; f++)
                        for (int d = 0; d < dirs; d++)
                        {
                            float a = d * 2f * Mathf.PI / dirs;
                            var toCamera = new Vector3(Mathf.Sin(a) * Mathf.Cos(e), Mathf.Sin(e), Mathf.Cos(a) * Mathf.Cos(e));
                            var view = Matrix4x4.TRS(target + toCamera * 10f, Quaternion.LookRotation(-toCamera, Vector3.up), new Vector3(1, 1, -1)).inverse;
                            var poses = source.variants[row].poses;
                            cmd.SetViewport(new Rect((f * dirs + d) * cellW, row * cellH, cellW, cellH));
                            cmd.SetViewProjectionMatrices(view, projection);
                            cmd.DrawMesh(poses[f * poses.Length / frames], Matrix4x4.identity, bake, 0, 0);
                        }
                Graphics.ExecuteCommandBuffer(cmd); cmd.Release();
                var previous = RenderTexture.active; RenderTexture.active = rt;
                var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGBA32, false, false);
                tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0); tex.Apply();
                RenderTexture.active = previous;
                File.WriteAllBytes(png, tex.EncodeToPNG());
                Object.DestroyImmediate(tex); rt.Release(); Object.DestroyImmediate(rt); Object.DestroyImmediate(bake);
                AssetDatabase.ImportAsset(png, ImportAssetOptions.ForceSynchronousImport);
                var importer = (TextureImporter)AssetImporter.GetAtPath(png);
                importer.textureType = TextureImporterType.Default; importer.sRGBTexture = true; importer.mipmapEnabled = false;
                importer.alphaIsTransparency = false; importer.wrapMode = TextureWrapMode.Clamp; importer.filterMode = FilterMode.Bilinear;
                importer.npotScale = TextureImporterNPOTScale.None; importer.maxTextureSize = 2048;
                importer.textureCompression = TextureImporterCompression.CompressedHQ;
                importer.SaveAndReimport();
            }
            var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (!mat) { mat = new Material(runtime); AssetDatabase.CreateAsset(mat, matPath); }
            mat.shader = runtime; mat.enableInstancing = true;
            mat.SetTexture("_MainTex", AssetDatabase.LoadAssetAtPath<Texture2D>(png));
            mat.SetVector("_Grid", new Vector4(cols, rows, dirs, frames));
            mat.SetVector("_Size", new Vector4(halfW, halfH, pivot, 0));
            EditorUtility.SetDirty(mat); AssetDatabase.SaveAssets();
            return mat;
        }
        HooliganManager.NewCity.CityCrowd crowd;
        public int CrowdPeople => crowd ? crowd.groups.Sum(g => g.count) : 0;
        HooliganManager.NewCity.CityCrowd CrowdHost()
        {
            if (!crowd) { var go = new GameObject("Crowds (instanced, visual only)"); go.transform.SetParent(Child("Crowds"), false); crowd = go.AddComponent<HooliganManager.NewCity.CityCrowd>(); crowd.impostorMaterial = ImpostorMaterial(); WireWp6(crowd); }
            return crowd;
        }

        /// <summary>An idle crowd filling a rectangle, turned towards <paramref name="faceTowards"/>.</summary>
        public void Crowd(string name, HooliganManager.NewCity.CityCrowd.Kit kit, Rect area, int count, Vector3 faceTowards, int[] actions, int seed)
        {
            CrowdHost().groups.Add(new HooliganManager.NewCity.CityCrowd.Group
            { name = name, kit = kit, a = new Vector3(area.xMin, 0, area.yMin), b = new Vector3(area.xMax, 0, area.yMax), count = count, face = faceTowards, actions = actions, seed = seed });
        }

        /// <summary>A police line (hi-vis kit) from a to b, facing <paramref name="faceDir"/>, holding one pose.</summary>
        public void PoliceLine(string name, Vector3 a, Vector3 b, int count, Vector3 faceDir, int rows = 1, int seed = 7)
        {
            CrowdHost().groups.Add(new HooliganManager.NewCity.CityCrowd.Group
            { name = name, kit = HooliganManager.NewCity.CityCrowd.Kit.Police, a = a, b = b, line = true, rows = rows, count = count, face = faceDir, actions = new[] { 0, 1, 2, 3, 4, 5 }, still = false, seed = seed });
        }

        /// <summary>WP6 characters (when imported): per-kit pose libraries and impostor atlases baked from the new looks.</summary>
        static void WireWp6(HooliganManager.NewCity.CityCrowd crowd)
        {
            if (!NewCityCrowdPoses.Available) return;
            var libs = NewCityCrowdPoses.Libraries();
            var names = System.Enum.GetNames(typeof(HooliganManager.NewCity.CityCrowd.Kit));
            crowd.kitLibraries = libs;
            crowd.kitImpostors = new Material[libs.Length];
            for (int i = 0; i < libs.Length; i++)
                if (libs[i] && names[i] != "Mounted") crowd.kitImpostors[i] = ImpostorMaterial(libs[i], "WP6bImpostors_" + names[i]);   // 2-4 mounted units stay meshes
        }

        /// <summary>Stewards in hi-vis tabards along a line (gates, barriers).</summary>
        public void StewardLine(string name, Vector3 a, Vector3 b, int count, Vector3 faceDir, int seed = 9) =>
            CrowdHost().groups.Add(new HooliganManager.NewCity.CityCrowd.Group
            { name = name, kit = HooliganManager.NewCity.CityCrowd.Kit.Steward, a = a, b = b, line = true, rows = 1, count = count, face = faceDir, actions = new[] { 0, 1, 2 }, seed = seed });

        /// <summary>Mounted police (horse + rider) along a line.</summary>
        public void Mounted(string name, Vector3 a, Vector3 b, int count, Vector3 faceDir, int seed = 11) =>
            CrowdHost().groups.Add(new HooliganManager.NewCity.CityCrowd.Group
            { name = name, kit = HooliganManager.NewCity.CityCrowd.Kit.Mounted, a = a, b = b, line = true, rows = 1, count = count, face = faceDir, actions = new[] { 0 }, seed = seed });
        public string Summary() =>
            $"dressing: {Modules} kit building modules, {VehicleCount} vehicles, {PropCount} props ({LampCount} lamps), {TreeCount} trees, {Crossings} zebra stripes, {StadiumPieces} stadium kit pieces, {LandmarkPieces} station/police kit pieces, {CrowdPeople} crowd people; off-road: moved {MovedOffRoad}, removed {RemovedOnRoad}, still on road {StillOnRoad.Count}" + (StillOnRoad.Count > 0 ? " [" + string.Join("; ", StillOnRoad.Take(8)) + "]" : "") +
            (Missing.Count > 0 ? "; MISSING " + string.Join(", ", Missing.Distinct()) : "");
    }
}
#endif
