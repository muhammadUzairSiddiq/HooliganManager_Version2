#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using HooliganManager.NewCity.UI;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace HooliganManager.NewCity.UI.EditorTools
{
    /// <summary>
    /// WP12 world UI kit builder. Never opens or edits a scene: objects are created straight into a preview scene.
    /// Bridge: write one command into .utmp/wp12-command.txt; the report goes to Artifacts/NewCity/Art/ui/wp12-unity-check.txt.
    /// Commands: wp12-build (atlas import, atlas asset, materials, prefabs, report) | wp12-capture (review renders) |
    /// wp12-check (report only). Contract: Docs/Recovery/New_City/WP12_World_UI.md.
    /// </summary>
    [InitializeOnLoad]
    public static class WorldUIBuilder
    {
        const string CommandPath = ".utmp/wp12-command.txt";
        const string ArtOut = "Artifacts/NewCity/Art/ui/";
        const string ReportPath = ArtOut + "wp12-unity-check.txt";
        const string Root = "Assets/NewCity/UI/";
        const string TexPath = Root + "Textures/T_WorldUI_Atlas.png";
        const string JsonPath = Root + "Textures/WorldUI_Atlas.json";
        const string AtlasPath = Root + "Textures/WorldUI_Atlas.asset";
        const string MatRoot = Root + "Materials/";
        const string WorldPrefabs = Root + "Prefabs/World/";
        const string ScreenPrefabs = Root + "Prefabs/Screen/";
        const string FontPath = "Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset";

        static WorldUIBuilder() { EditorApplication.update += Tick; }

        static void Tick()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode || !File.Exists(CommandPath)) return;
            string command;
            try { command = File.ReadAllText(CommandPath).Trim(); File.Delete(CommandPath); }
            catch (IOException) { return; }
            Directory.CreateDirectory(ArtOut);
            try
            {
                if (command == "wp12-build") Build();
                else if (command == "wp12-capture") Capture();
                else if (command != "wp12-check") throw new ArgumentException("Unknown command " + command);
                File.WriteAllText(ReportPath, $"{DateTime.Now:s} OK {command}\n" + Report());
            }
            catch (Exception e)
            {
                File.WriteAllText(ReportPath, $"{DateTime.Now:s} FAILED {command}: {e}\n");
                Debug.LogException(e);
            }
        }

        [MenuItem("Hooligan/New City/WP12 World UI/Build Kit")]
        static void MenuBuild() { Build(); File.WriteAllText(ReportPath, $"{DateTime.Now:s} OK menu\n" + Report()); }

        // ------------------------------------------------------------------ build

        struct Kit
        {
            public WorldUIAtlas atlas;
            public Material ground, overlay, solid, textOverlay, textSolid;
            public TMP_FontAsset font;
        }

        public static void Build()
        {
            foreach (var d in new[] { MatRoot, WorldPrefabs, ScreenPrefabs }) Directory.CreateDirectory(d);
            AssetDatabase.Refresh();
            var rects = ParseJson(File.ReadAllText(JsonPath), out int size);
            ImportAtlasTexture(rects, size);
            var kit = new Kit
            {
                atlas = BuildAtlasAsset(rects, size),
                font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath) ?? throw new FileNotFoundException(FontPath),
            };
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(TexPath);
            kit.ground = Mat("M_WorldUI_Ground", tex, CompareFunction.LessEqual, false, (int)RenderQueue.Transparent + 10, 1.25f);
            kit.overlay = Mat("M_WorldUI_Overlay", tex, CompareFunction.Always, false, (int)RenderQueue.Overlay, 1.0f);
            kit.solid = Mat("M_WorldUI_Solid", tex, CompareFunction.LessEqual, true, (int)RenderQueue.AlphaTest + 10, 1.0f);
            kit.textOverlay = TextMat("M_WorldUI_Text_Overlay", kit.font, "TextMeshPro/Mobile/Distance Field Overlay", (int)RenderQueue.Overlay + 1);   // text always after its plate
            kit.textSolid = TextMat("M_WorldUI_Text", kit.font, "TextMeshPro/Mobile/Distance Field", (int)RenderQueue.AlphaTest + 20);
            AssetDatabase.SaveAssets();

            var scene = EditorSceneManager.NewPreviewScene();
            try
            {
                BuildWorldPrefabs(scene, kit);
                BuildScreenPrefabs(scene, kit);
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
            AssetDatabase.SaveAssets();
        }

        static Dictionary<string, (RectInt r, Vector4 b)> ParseJson(string json, out int size)
        {
            size = int.Parse(Regex.Match(json, "\"size\":\\s*(\\d+)").Groups[1].Value);
            var re = new Regex("\"(\\w+)\":\\s*\\{\\s*\"x\":\\s*(\\d+),\\s*\"y\":\\s*(\\d+),\\s*\"w\":\\s*(\\d+),\\s*\"h\":\\s*(\\d+),\\s*\"border\":\\s*\\[\\s*(\\d+),\\s*(\\d+),\\s*(\\d+),\\s*(\\d+)\\s*\\]");
            var d = new Dictionary<string, (RectInt, Vector4)>();
            foreach (Match m in re.Matches(json))
            {
                int I(int g) => int.Parse(m.Groups[g].Value);
                d[m.Groups[1].Value] = (new RectInt(I(2), I(3), I(4), I(5)), new Vector4(I(6), I(7), I(8), I(9)));
            }
            if (d.Count == 0) throw new InvalidDataException("No rects in " + JsonPath);
            return d;
        }

#pragma warning disable CS0618 // spritesheet: still the simplest way to slice from a script without the 2D Sprite data provider
        static void ImportAtlasTexture(Dictionary<string, (RectInt r, Vector4 b)> rects, int size)
        {
            var ti = (TextureImporter)AssetImporter.GetAtPath(TexPath);
            ti.textureType = TextureImporterType.Sprite;
            ti.spriteImportMode = SpriteImportMode.Multiple;
            ti.sRGBTexture = true;
            ti.alphaIsTransparency = true;
            ti.alphaSource = TextureImporterAlphaSource.FromInput;
            ti.mipmapEnabled = true;           // world markers shrink with distance
            ti.mipMapsPreserveCoverage = true; // thin rings keep their weight in the small mips
            ti.alphaTestReferenceValue = 0.4f;
            ti.wrapMode = TextureWrapMode.Clamp;
            ti.filterMode = FilterMode.Trilinear;
            ti.maxTextureSize = 1024;
            ti.textureCompression = TextureImporterCompression.CompressedHQ;
            ti.spritePixelsPerUnit = 100;
            ti.spritesheet = rects.Select(kv => new SpriteMetaData
            {
                name = kv.Key,
                rect = new Rect(kv.Value.r.x, kv.Value.r.y, kv.Value.r.width, kv.Value.r.height),
                border = kv.Value.b,
                alignment = (int)SpriteAlignment.Center,
                pivot = new Vector2(0.5f, 0.5f),
            }).ToArray();
            foreach (var platform in new[] { "Android", "iPhone" })
                ti.SetPlatformTextureSettings(new TextureImporterPlatformSettings
                {
                    name = platform, overridden = true, maxTextureSize = 1024,
                    format = TextureImporterFormat.ASTC_4x4,   // UI edges: 4x4 keeps the glyphs clean (1 MB)
                    textureCompression = TextureImporterCompression.CompressedHQ, compressionQuality = 100,
                });
            ti.SaveAndReimport();
        }
#pragma warning restore CS0618

        static WorldUIAtlas BuildAtlasAsset(Dictionary<string, (RectInt r, Vector4 b)> rects, int size)
        {
            var atlas = AssetDatabase.LoadAssetAtPath<WorldUIAtlas>(AtlasPath);
            if (!atlas) { atlas = ScriptableObject.CreateInstance<WorldUIAtlas>(); AssetDatabase.CreateAsset(atlas, AtlasPath); }
            atlas.texture = AssetDatabase.LoadAssetAtPath<Texture2D>(TexPath);
            atlas.size = size;
            atlas.entries = rects.Select(kv => new WorldUIAtlas.Entry { name = kv.Key, pixels = kv.Value.r, border = kv.Value.b }).ToList();
            EditorUtility.SetDirty(atlas);
            return atlas;
        }

        static Material Mat(string name, Texture2D tex, CompareFunction ztest, bool zwrite, int queue, float intensity)
        {
            string path = MatRoot + name + ".mat";
            var shader = Shader.Find("HM/WorldUI") ?? throw new InvalidOperationException("Shader HM/WorldUI not compiled");
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m) { m = new Material(shader); AssetDatabase.CreateAsset(m, path); }
            m.shader = shader;
            m.SetTexture("_MainTex", tex);
            m.SetFloat("_ZTest", (float)ztest);
            m.SetFloat("_ZWrite", zwrite ? 1 : 0);
            m.SetFloat("_DepthOffset", zwrite ? 0 : -1);
            m.SetFloat("_Intensity", intensity);
            m.SetFloat("_PulseAmount", 0.38f);
            m.renderQueue = queue;
            m.enableInstancing = false;
            EditorUtility.SetDirty(m);
            return m;
        }

        static Material TextMat(string name, TMP_FontAsset font, string shaderName, int queue)
        {
            string path = MatRoot + name + ".mat";
            var shader = Shader.Find(shaderName) ?? throw new InvalidOperationException("Shader " + shaderName);
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m) { m = new Material(font.material); AssetDatabase.CreateAsset(m, path); }
            else m.CopyPropertiesFromMaterial(font.material);
            m.shader = shader;
            m.SetTexture("_MainTex", font.material.GetTexture("_MainTex"));
            m.renderQueue = queue;
            EditorUtility.SetDirty(m);
            return m;
        }

        // ------------------------------------------------------------------ world prefabs

        static GameObject New(Scene scene, string name, params Type[] types) => ObjectFactory.CreateGameObject(scene, HideFlags.None, name, types);

        static T Element<T>(Scene scene, Kit kit, string name, Material mat, Transform parent = null) where T : WorldUIElement
        {
            var go = New(scene, name);
            if (parent) go.transform.SetParent(parent, false);
            var e = go.AddComponent<T>();   // atlas still empty: OnEnable does not build yet
            e.atlas = kit.atlas;
            e.material = mat;
            go.GetComponent<MeshRenderer>().sharedMaterial = mat;
            return e;
        }

        static TextMeshPro TextChild(Scene scene, Transform parent, Kit kit, Material mat)
        {
            var go = New(scene, "Text");
            go.transform.SetParent(parent, false);
            var t = go.AddComponent<TextMeshPro>();
            t.font = kit.font;
            t.fontSharedMaterial = mat;
            return t;
        }

        static void Save(GameObject go, string folder)
        {
            foreach (var e in go.GetComponentsInChildren<WorldUIElement>(true)) e.Rebuild();
            PrefabUtility.SaveAsPrefabAsset(go, folder + go.name + ".prefab");
            UnityEngine.Object.DestroyImmediate(go);
        }

        static WorldUILabel Label(Scene scene, Kit kit, string name, string title, int count, WorldUITeam team, string icon, float meter = -1, string subtitle = "", float screen = 0.034f, Transform parent = null)
        {
            var l = Element<WorldUILabel>(scene, kit, name, kit.overlay, parent);
            l.title = title; l.count = count; l.team = team; l.icon = icon; l.meter = meter; l.subtitle = subtitle;
            l.font = kit.font; l.textMaterial = kit.textOverlay;
            l.text = TextChild(scene, l.transform, kit, kit.textOverlay);
            l.GetComponent<WorldUIFacing>().screenHeight = screen;
            return l;
        }

        static WorldUIPin Pin(Scene scene, Kit kit, string name, WorldUIPin.Kind kind, bool pulse = false, Transform parent = null, float screen = 0.05f)
        {
            var p = Element<WorldUIPin>(scene, kit, name, kit.overlay, parent);
            p.kind = kind; p.pulse = pulse;
            p.GetComponent<WorldUIFacing>().screenHeight = screen;
            return p;
        }

        static void BuildWorldPrefabs(Scene s, Kit kit)
        {
            var ring = Element<WorldUIRing>(s, kit, "UI_SelectionRing", kit.ground);
            Save(ring.gameObject, WorldPrefabs);

            var squad = Element<WorldUISquadRings>(s, kit, "UI_SquadRings", kit.ground);
            Save(squad.gameObject, WorldPrefabs);

            var trouble = Element<WorldUIRing>(s, kit, "UI_TroubleZone", kit.ground);
            trouble.team = WorldUITeam.Alert; trouble.radius = 5f; trouble.width = 0.5f; trouble.band = WorldUIRing.Band.Solid;
            trouble.fill = 0.55f; trouble.pulse = true; trouble.segments = 64;
            Save(trouble.gameObject, WorldPrefabs);

            var area = Element<WorldUIRing>(s, kit, "UI_AreaEdge", kit.ground);
            area.team = WorldUITeam.Neutral; area.radius = 8f; area.width = 0.22f; area.dashGap = 0.45f; area.segments = 48;
            Save(area.gameObject, WorldPrefabs);

            var tension = Element<WorldUITension>(s, kit, "UI_TensionRing", kit.ground);
            Save(tension.gameObject, WorldPrefabs);

            var arrow = Element<WorldUIOrderArrow>(s, kit, "UI_OrderArrow", kit.ground);
            var end = New(s, "End");
            end.transform.SetParent(arrow.transform, false);
            var endRing = Element<WorldUIRing>(s, kit, "TargetRing", kit.ground, end.transform);
            endRing.radius = 0.9f; endRing.width = 0.18f; endRing.dashGap = 0.35f; endRing.segments = 12; endRing.pulse = true;
            var endPin = Pin(s, kit, "TargetPin", WorldUIPin.Kind.Target, false, end.transform, 0.045f);
            endPin.transform.localPosition = new Vector3(0, 0.3f, 0);
            arrow.endMarker = end.transform;
            Save(arrow.gameObject, WorldPrefabs);

            foreach (var (name, kind, pulse) in new[]
            {
                ("UI_Pin_UnitBadge", WorldUIPin.Kind.UnitBadge, false), ("UI_Pin_Target", WorldUIPin.Kind.Target, false),
                ("UI_Pin_Objective", WorldUIPin.Kind.Objective, false), ("UI_Pin_Alert", WorldUIPin.Kind.Alert, true),
                ("UI_TaskPin_Home", WorldUIPin.Kind.TaskHome, false), ("UI_TaskPin_Matchday", WorldUIPin.Kind.TaskMatchday, true),
                ("UI_TaskPin_Away", WorldUIPin.Kind.TaskAway, false),
            })
                Save(Pin(s, kit, name, kind, pulse).gameObject, WorldPrefabs);

            Save(Label(s, kit, "UI_Label_Group", "Riot Squad A", 12, WorldUITeam.Police, "icon_shield").gameObject, WorldPrefabs);
            Save(Label(s, kit, "UI_Label_Crowd", "Rival Supporters", 72, WorldUITeam.Rival, "icon_people", 0.6f).gameObject, WorldPrefabs);
            Save(Label(s, kit, "UI_Label_Area", "East Gate", -1, WorldUITeam.Neutral, "icon_flag", -1, "", 0.028f).gameObject, WorldPrefabs);

            foreach (WorldUICommand c in new[] { WorldUICommand.Move, WorldUICommand.Contain, WorldUICommand.Secure, WorldUICommand.Arrest,
                                                 WorldUICommand.Disperse, WorldUICommand.Retreat, WorldUICommand.Block, WorldUICommand.Support })
            {
                var b = Element<WorldUIButton3D>(s, kit, "UI_Button3D_" + c, kit.solid);
                b.command = c; b.font = kit.font; b.textMaterial = kit.textSolid;
                b.text = TextChild(s, b.transform, kit, kit.textSolid);
                Save(b.gameObject, WorldPrefabs);
            }
            var panel = Element<WorldUIButton3D>(s, kit, "UI_Panel3D", kit.solid);
            panel.panel = true; panel.label = "EAST GATE"; panel.body = "Rival fans gathering\nTension rising";
            panel.size = new Vector3(4.2f, 0.25f, 2.6f); panel.fontSize = 5.5f;
            panel.font = kit.font; panel.textMaterial = kit.textSolid;
            panel.text = TextChild(s, panel.transform, kit, kit.textSolid);
            Save(panel.gameObject, WorldPrefabs);
        }

        // ------------------------------------------------------------------ screen (uGUI) prefabs from the same atlas

        static Sprite Sprite(string name) =>
            AssetDatabase.LoadAllAssetsAtPath(TexPath).OfType<Sprite>().FirstOrDefault(sp => sp.name == name)
            ?? throw new InvalidOperationException("No sprite " + name);

        static RectTransform UIObject(Scene s, string name, Transform parent, params Type[] types)
        {
            var go = New(s, name, new[] { typeof(RectTransform) }.Concat(types).ToArray());
            if (parent) go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        static TextMeshProUGUI UIText(Scene s, Kit kit, string name, Transform parent, string text, float size, TextAlignmentOptions align)
        {
            var rt = UIObject(s, name, parent, typeof(CanvasRenderer), typeof(TextMeshProUGUI));
            var t = rt.GetComponent<TextMeshProUGUI>();
            t.font = kit.font; t.text = text; t.fontSize = size; t.fontStyle = FontStyles.Bold; t.alignment = align;
            t.color = Color.white; t.raycastTarget = false; t.textWrappingMode = TextWrappingModes.NoWrap;
            return t;
        }

        static GameObject ActionButton(Scene s, Kit kit, WorldUICommand c, Transform parent)
        {
            var rt = UIObject(s, "Btn_" + c, parent, typeof(CanvasRenderer), typeof(Image), typeof(Button));
            rt.sizeDelta = new Vector2(132, 82);
            var img = rt.GetComponent<Image>();
            img.sprite = Sprite("tile"); img.type = Image.Type.Sliced; img.color = WorldUIStyle.CommandColour(c);
            rt.GetComponent<Button>().targetGraphic = img;
            var icon = UIObject(s, "Icon", rt, typeof(CanvasRenderer), typeof(Image));
            icon.anchorMin = icon.anchorMax = new Vector2(0.5f, 1f); icon.pivot = new Vector2(0.5f, 1f);
            icon.anchoredPosition = new Vector2(0, -8); icon.sizeDelta = new Vector2(40, 40);
            var ii = icon.GetComponent<Image>(); ii.sprite = Sprite(WorldUIStyle.CommandIcon(c)); ii.raycastTarget = false;
            var t = UIText(s, kit, "Label", rt, c.ToString().ToUpperInvariant(), 21, TextAlignmentOptions.Bottom);
            var tr = t.rectTransform; tr.anchorMin = new Vector2(0, 0); tr.anchorMax = new Vector2(1, 0); tr.pivot = new Vector2(0.5f, 0);
            tr.anchoredPosition = new Vector2(0, 9); tr.sizeDelta = new Vector2(0, 28);
            return rt.gameObject;
        }

        static void BuildScreenPrefabs(Scene s, Kit kit)
        {
            // single button
            var single = ActionButton(s, kit, WorldUICommand.Move, null);
            single.name = "UI_ActionButton";
            PrefabUtility.SaveAsPrefabAsset(single, ScreenPrefabs + "UI_ActionButton.prefab");
            UnityEngine.Object.DestroyImmediate(single);

            // action bar: the six commands of the references, bottom centre
            var bar = UIObject(s, "UI_ActionBar", null, typeof(HorizontalLayoutGroup));
            bar.anchorMin = bar.anchorMax = new Vector2(0.5f, 0f); bar.pivot = new Vector2(0.5f, 0f);
            bar.anchoredPosition = new Vector2(0, 14); bar.sizeDelta = new Vector2(6 * 132 + 5 * 8, 82);
            var hl = bar.GetComponent<HorizontalLayoutGroup>();
            hl.spacing = 8; hl.childControlWidth = hl.childControlHeight = false; hl.childAlignment = TextAnchor.MiddleCenter;
            foreach (var c in new[] { WorldUICommand.Move, WorldUICommand.Contain, WorldUICommand.Secure, WorldUICommand.Arrest, WorldUICommand.Disperse, WorldUICommand.Retreat })
                ActionButton(s, kit, c, bar);
            PrefabUtility.SaveAsPrefabAsset(bar.gameObject, ScreenPrefabs + "UI_ActionBar.prefab");
            UnityEngine.Object.DestroyImmediate(bar.gameObject);

            // objective panel: dark panel, header, rows with a check box icon
            var panel = UIObject(s, "UI_ObjectivePanel", null, typeof(CanvasRenderer), typeof(Image), typeof(VerticalLayoutGroup));
            panel.anchorMin = panel.anchorMax = new Vector2(0, 1); panel.pivot = new Vector2(0, 1);
            panel.anchoredPosition = new Vector2(12, -70); panel.sizeDelta = new Vector2(300, 190);
            var pi = panel.GetComponent<Image>(); pi.sprite = Sprite("panel"); pi.type = Image.Type.Sliced; pi.color = new Color(0.07f, 0.1f, 0.14f, 0.92f);
            var vl = panel.GetComponent<VerticalLayoutGroup>();
            vl.padding = new RectOffset(14, 14, 10, 10); vl.spacing = 6; vl.childControlWidth = true; vl.childControlHeight = false; vl.childForceExpandHeight = false;
            var head = UIText(s, kit, "Header", panel, "POLICE MODE", 24, TextAlignmentOptions.Left);
            head.rectTransform.sizeDelta = new Vector2(0, 32);
            foreach (var (txt, done) in new[] { ("Secure Stadium Area", true), ("Separate Rival Fans", true), ("Prevent Major Violence", false), ("Arrest Key Troublemakers  0/5", false) })
            {
                var row = UIObject(s, "Row", panel);
                row.sizeDelta = new Vector2(0, 26);
                var box = UIObject(s, "Check", row, typeof(CanvasRenderer), typeof(Image));
                box.anchorMin = box.anchorMax = new Vector2(0, 0.5f); box.pivot = new Vector2(0, 0.5f); box.sizeDelta = new Vector2(22, 22);
                var bi = box.GetComponent<Image>(); bi.sprite = Sprite(done ? "icon_check" : "plate_border"); bi.color = done ? WorldUIStyle.Police : new Color(0.8f, 0.84f, 0.88f);
                if (!done) bi.type = Image.Type.Sliced;
                var t = UIText(s, kit, "Text", row, txt, 18, TextAlignmentOptions.Left);
                t.fontStyle = FontStyles.Normal;
                var tr = t.rectTransform; tr.anchorMin = new Vector2(0, 0); tr.anchorMax = new Vector2(1, 1); tr.offsetMin = new Vector2(32, 0); tr.offsetMax = Vector2.zero;
            }
            PrefabUtility.SaveAsPrefabAsset(panel.gameObject, ScreenPrefabs + "UI_ObjectivePanel.prefab");
            UnityEngine.Object.DestroyImmediate(panel.gameObject);
        }

        // ------------------------------------------------------------------ capture

        const string CharPrefabs = "Assets/NewCity/Art/Prefabs/Characters/";

        static GameObject Place(Scene scene, string path, Vector3 pos, float yaw)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (!prefab) throw new FileNotFoundException(path);
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
            go.transform.SetPositionAndRotation(pos, Quaternion.Euler(0, yaw, 0));
            return go;
        }

        static void Pose(GameObject go, float t, float idleStyle, bool shield = false)
        {
            foreach (var a in go.GetComponentsInChildren<Animator>(true))
            {
                a.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                a.Rebind();
                foreach (var p in a.parameters)
                {
                    if (p.name == "IdleStyle") a.SetFloat("IdleStyle", idleStyle);
                    if (p.name == "Shield") a.SetBool("Shield", shield);
                    if (p.name == "Chanting") a.SetBool("Chanting", idleStyle > 3.5f);
                }
                a.Update(0f); a.Update(t);
            }
        }

        static List<Transform> Group(Scene scene, string[] looks, Vector3 centre, int n, float spacing, float yaw, int seed, bool grid, float idleMax = 3, bool shield = false)
        {
            var rnd = new System.Random(seed);
            var list = new List<Transform>();
            int cols = Mathf.CeilToInt(Mathf.Sqrt(n * 1.4f));
            for (int i = 0; i < n; i++)
            {
                Vector3 p;
                if (grid) p = centre + Quaternion.Euler(0, yaw, 0) * new Vector3((i % cols - (cols - 1) * 0.5f) * spacing, 0, (i / cols) * -spacing);
                else
                {
                    float r = Mathf.Sqrt((float)rnd.NextDouble()) * spacing, a = (float)rnd.NextDouble() * Mathf.PI * 2;
                    p = centre + new Vector3(Mathf.Cos(a) * r, 0, Mathf.Sin(a) * r);
                }
                var go = Place(scene, CharPrefabs + looks[rnd.Next(looks.Length)] + ".prefab", p, yaw + (grid ? 0 : rnd.Next(-40, 40)));
                Pose(go, (float)rnd.NextDouble() * 2f, rnd.Next(0, (int)idleMax + 1), shield);
                list.Add(go.transform);
            }
            return list;
        }

        static T Inst<T>(Scene scene, string prefab, Vector3 pos) where T : Component
        {
            var go = Place(scene, WorldPrefabs + prefab + ".prefab", pos, 0);
            return go.GetComponent<T>();
        }

        static void Light(Scene s, string name, Vector3 euler, float intensity, Color c, bool shadows)
        {
            var go = New(s, name, typeof(Light));
            var l = go.GetComponent<Light>();
            l.type = LightType.Directional; l.intensity = intensity; l.color = c; l.shadows = shadows ? LightShadows.Soft : LightShadows.None;
            go.transform.rotation = Quaternion.Euler(euler);
        }

        static void Ground(Scene s)
        {
            var go = New(s, "Ground", typeof(MeshFilter), typeof(MeshRenderer));
            var m = new Mesh { name = "CaptureGround" };
            float h = 90f, t = 45f;
            m.vertices = new[] { new Vector3(-h, 0, -h), new Vector3(h, 0, -h), new Vector3(h, 0, h), new Vector3(-h, 0, h) };
            m.uv = new[] { new Vector2(0, 0), new Vector2(t, 0), new Vector2(t, t), new Vector2(0, t) };
            m.triangles = new[] { 0, 3, 2, 0, 2, 1 }.Reverse().ToArray();
            m.RecalculateNormals(); m.RecalculateBounds();
            go.GetComponent<MeshFilter>().sharedMesh = m;
            var mat = AssetDatabase.LoadAssetAtPath<Material>("Assets/NewCity/Art/Materials/M_Asphalt.mat")
                      ?? AssetDatabase.LoadAssetAtPath<Material>("Assets/NewCity/Art/Materials/M_Pavement.mat");
            go.GetComponent<MeshRenderer>().sharedMaterial = mat;
        }

        static void Shoot(Scene scene, string file, Vector3 target, float pitch, float yaw, float distance, float fov, int w, int h)
        {
            var camGo = New(scene, "CaptureCamera", typeof(Camera));
            var cam = camGo.GetComponent<Camera>();
            cam.scene = scene; cam.cameraType = CameraType.Game;
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.55f, 0.62f, 0.7f);
            cam.fieldOfView = fov; cam.nearClipPlane = 0.3f; cam.farClipPlane = 600f;
            var rot = Quaternion.Euler(pitch, yaw, 0);
            cam.transform.SetPositionAndRotation(target - rot * Vector3.forward * distance, rot);
            var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4 };
            cam.targetTexture = rt; cam.aspect = (float)w / h;
            WorldUIFacing.FaceAll(cam);
            cam.Render();
            var prev = RenderTexture.active; RenderTexture.active = rt;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0); tex.Apply();
            RenderTexture.active = prev;
            File.WriteAllBytes(ArtOut + file, tex.EncodeToPNG());
            cam.targetTexture = null;
            UnityEngine.Object.DestroyImmediate(tex); rt.Release(); UnityEngine.Object.DestroyImmediate(rt);
            UnityEngine.Object.DestroyImmediate(camGo);
        }

        public static void Capture()
        {
            Directory.CreateDirectory(ArtOut);
            var scene = EditorSceneManager.NewPreviewScene();
            try
            {
                Light(scene, "Sun", new Vector3(42, 135, 0), 1.5f, new Color(1f, 0.9f, 0.78f), true);
                Light(scene, "Fill", new Vector3(30, -45, 0), 0.5f, new Color(0.7f, 0.8f, 1f), false);
                Ground(scene);

                // --- a matchday junction set-up like police_ref_3/4 ---
                var riot = Group(scene, new[] { "Police_Riot" }, new Vector3(-7, 0, 0), 12, 1.25f, 20, 1, true, 0, true);
                var patrol = Group(scene, new[] { "Police_Patrol", "Police_Patrol_F" }, new Vector3(9, 0, -6), 6, 1.4f, -30, 2, true, 3);
                var rivals = Group(scene, new[] { "Fan_Rival_A", "Fan_Rival_B" }, new Vector3(-3, 0, 15), 34, 4.5f, 180, 3, false, 6);
                var home = Group(scene, new[] { "Fan_Home_A", "Fan_Home_B", "Fan_Home_C", "Fan_Home_F" }, new Vector3(16, 0, 14), 30, 4.5f, 200, 4, false, 6);
                var horses = new List<Transform>();
                for (int i = 0; i < 3; i++)
                {
                    var hgo = Place(scene, CharPrefabs + "Police_Horse_Mounted.prefab", new Vector3(3 + i * 2.2f, 0, 6 + i * 0.6f), 160);
                    Pose(hgo, 0.4f + i * 0.3f, 0);
                    horses.Add(hgo.transform);
                }
                Place(scene, CharPrefabs + "Steward.prefab", new Vector3(6, 0, 11), 200);

                var riotRings = Inst<WorldUISquadRings>(scene, "UI_SquadRings", Vector3.zero);
                riotRings.SetMembers(riot);
                var patrolRings = Inst<WorldUISquadRings>(scene, "UI_SquadRings", Vector3.zero);
                patrolRings.SetMembers(patrol);
                var horseRings = Inst<WorldUISquadRings>(scene, "UI_SquadRings", Vector3.zero);
                horseRings.radius = 1.3f; horseRings.SetMembers(horses);

                Inst<WorldUIPin>(scene, "UI_Pin_UnitBadge", new Vector3(-7, 3.2f, -2));
                var l1 = Inst<WorldUILabel>(scene, "UI_Label_Group", new Vector3(-7, 4.6f, -2)); l1.Set("Riot Squad A", 12);
                var l2 = Inst<WorldUILabel>(scene, "UI_Label_Group", new Vector3(9, 3.2f, -7)); l2.subtitle = "(Patrol)"; l2.Set("Team A", 6, WorldUITeam.Police, "icon_patrol");
                var l3 = Inst<WorldUILabel>(scene, "UI_Label_Group", new Vector3(5.2f, 4.4f, 6.6f)); l3.Set("Mounted Unit", 3, WorldUITeam.Police, "icon_horse");

                var hot = Inst<WorldUITension>(scene, "UI_TensionRing", new Vector3(-3, 0, 15)); hot.radius = 6.2f; hot.SetTension(0.85f);
                var lr = Inst<WorldUILabel>(scene, "UI_Label_Crowd", new Vector3(-3, 3.4f, 15)); lr.meter = 0.85f; lr.Set("Rival Supporters", 72, WorldUITeam.Rival, "icon_people");
                Inst<WorldUIPin>(scene, "UI_Pin_Alert", new Vector3(-1, 5.6f, 15));
                var warm = Inst<WorldUITension>(scene, "UI_TensionRing", new Vector3(16, 0, 14)); warm.radius = 6.2f; warm.SetTension(0.35f);
                var lh = Inst<WorldUILabel>(scene, "UI_Label_Crowd", new Vector3(16, 3.4f, 14)); lh.meter = 0.35f; lh.Set("Riverside Fans", 110, WorldUITeam.Home, "icon_people");

                var arrow = Inst<WorldUIOrderArrow>(scene, "UI_OrderArrow", Vector3.zero);
                arrow.SetPath(new Vector3(-6, 0, 2.5f), new Vector3(-3.5f, 0, 8.2f));
                var gate = Inst<WorldUIRing>(scene, "UI_AreaEdge", new Vector3(26, 0, 2));
                Inst<WorldUILabel>(scene, "UI_Label_Area", new Vector3(26, 0.6f, 2));
                Inst<WorldUIPin>(scene, "UI_TaskPin_Home", new Vector3(-20, 0.5f, -4));
                var th = Inst<WorldUILabel>(scene, "UI_Label_Area", new Vector3(-20, 0.2f, -4.6f)); th.subtitle = ""; th.Set("Crew HQ", -1, WorldUITeam.Home, "icon_home");
                Inst<WorldUIPin>(scene, "UI_TaskPin_Matchday", new Vector3(4, 0.5f, 24));
                var tm = Inst<WorldUILabel>(scene, "UI_Label_Area", new Vector3(4, 0.2f, 23.4f)); tm.Set("Riverside Stadium", -1, WorldUITeam.Neutral, "icon_matchday");
                Inst<WorldUIPin>(scene, "UI_TaskPin_Away", new Vector3(-18, 0.5f, 20));
                var ta = Inst<WorldUILabel>(scene, "UI_Label_Area", new Vector3(-18, 0.2f, 19.4f)); ta.Set("Away Coach", -1, WorldUITeam.Rival, "icon_away");
                gate.Rebuild();

                // game camera (Camera_Match: high oblique), both target resolutions
                var target = new Vector3(3, 0, 8);
                Shoot(scene, "wp12_game_2400x1080.png", target, 52, -12, 62, 35, 2400, 1080);
                Shoot(scene, "wp12_game_1672x941.png", target, 52, -12, 62, 35, 1672, 941);
                Shoot(scene, "wp12_close_2400x1080.png", new Vector3(-4, 0, 6), 48, -12, 30, 35, 2400, 1080);

                // --- kit sheet: every world prefab in a row, plus 3D buttons and a panel ---
                var sheetOrigin = new Vector3(200, 0, 0);
                float x = 0;
                foreach (var n in new[] { "UI_Pin_UnitBadge", "UI_Pin_Target", "UI_Pin_Objective", "UI_Pin_Alert", "UI_TaskPin_Home", "UI_TaskPin_Matchday", "UI_TaskPin_Away" })
                { Inst<WorldUIPin>(scene, n, sheetOrigin + new Vector3(x, 2.2f, 6)); x += 2.6f; }
                Inst<WorldUIRing>(scene, "UI_SelectionRing", sheetOrigin + new Vector3(0, 0, 1));
                var tz = Inst<WorldUIRing>(scene, "UI_TroubleZone", sheetOrigin + new Vector3(5, 0, 1)); tz.radius = 2.2f; tz.width = 0.3f; tz.Rebuild();
                var tr1 = Inst<WorldUITension>(scene, "UI_TensionRing", sheetOrigin + new Vector3(11, 0, 1)); tr1.radius = 2.2f; tr1.width = 0.3f; tr1.SetTension(0.4f);
                var tr2 = Inst<WorldUITension>(scene, "UI_TensionRing", sheetOrigin + new Vector3(16.5f, 0, 1)); tr2.radius = 2.2f; tr2.width = 0.3f; tr2.SetTension(0.9f);
                var ae = Inst<WorldUIRing>(scene, "UI_AreaEdge", sheetOrigin + new Vector3(-6, 0, 1)); ae.radius = 2.2f; ae.segments = 16; ae.Rebuild();
                var ar = Inst<WorldUIOrderArrow>(scene, "UI_OrderArrow", Vector3.zero); ar.SetPath(sheetOrigin + new Vector3(-8, 0, -4), sheetOrigin + new Vector3(2, 0, -4));
                var lab = Inst<WorldUILabel>(scene, "UI_Label_Group", sheetOrigin + new Vector3(8, 0.2f, 9)); lab.Set("Riot Squad A", 12);
                var lab2 = Inst<WorldUILabel>(scene, "UI_Label_Crowd", sheetOrigin + new Vector3(8, 0.2f, 11.5f)); lab2.meter = 0.9f; lab2.Set("Rival Supporters", 72, WorldUITeam.Rival, "icon_people");
                var lab3 = Inst<WorldUILabel>(scene, "UI_Label_Area", sheetOrigin + new Vector3(-3, 0.2f, 9));
                float bx = 0;
                foreach (var c in new[] { "Move", "Contain", "Secure", "Arrest", "Disperse", "Retreat", "Block", "Support" })
                { Place(scene, WorldPrefabs + "UI_Button3D_" + c + ".prefab", sheetOrigin + new Vector3(bx - 2, 0, -9), 0); bx += 2.5f; }
                Place(scene, WorldPrefabs + "UI_Panel3D.prefab", sheetOrigin + new Vector3(-6, 0, -9), 0);
                Shoot(scene, "wp12_kit_sheet.png", sheetOrigin + new Vector3(5, 0, 1.5f), 55, 0, 34, 35, 2400, 1080);
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

        // ------------------------------------------------------------------ report

        static string Report()
        {
            var sb = new StringBuilder();
            int fails = 0;
            void Check(bool ok, string what) { if (!ok) { fails++; sb.AppendLine("  FAIL " + what); } }
            var atlas = AssetDatabase.LoadAssetAtPath<WorldUIAtlas>(AtlasPath);
            var sprites = AssetDatabase.LoadAllAssetsAtPath(TexPath).OfType<Sprite>().ToArray();
            var ti = AssetImporter.GetAtPath(TexPath) as TextureImporter;
            sb.AppendLine($"Atlas: {(atlas ? atlas.entries.Count : 0)} entries, {sprites.Length} sprites, texture {(ti ? ti.maxTextureSize + " max, mips " + ti.mipmapEnabled : "missing")}, " +
                          $"Android {(ti ? ti.GetPlatformTextureSettings("Android").format.ToString() : "-")}");
            Check(atlas && atlas.entries.Count >= 30 && sprites.Length == atlas.entries.Count, "atlas/sprites");
            var mats = new HashSet<string>();
            sb.AppendLine("World prefabs:");
            foreach (var path in Directory.GetFiles(WorldPrefabs, "*.prefab").OrderBy(p => p))
            {
                var go = AssetDatabase.LoadAssetAtPath<GameObject>(path.Replace('\\', '/'));
                var els = go.GetComponentsInChildren<WorldUIElement>(true);
                var rends = go.GetComponentsInChildren<Renderer>(true);
                foreach (var r in rends) foreach (var m in r.sharedMaterials) if (m) mats.Add(m.name);
                bool ok = els.Length > 0 && els.All(e => e.atlas && e.material) && rends.All(r => r.sharedMaterial);
                sb.AppendLine($"  {go.name}: elements {els.Length}, renderers {rends.Length}, materials {string.Join(",", rends.Select(r => r.sharedMaterial ? r.sharedMaterial.name : "null").Distinct())}");
                Check(ok, go.name);
            }
            sb.AppendLine("Screen prefabs: " + string.Join(", ", Directory.GetFiles(ScreenPrefabs, "*.prefab").Select(Path.GetFileNameWithoutExtension)));
            sb.AppendLine("Distinct materials in the world kit: " + string.Join(", ", mats.OrderBy(m => m)));
            Check(mats.Count <= 5, "material count");
            sb.Insert(0, fails == 0 ? "RESULT PASS\n" : $"RESULT {fails} FAIL(S)\n");
            return sb.ToString();
        }
    }
}
#endif
