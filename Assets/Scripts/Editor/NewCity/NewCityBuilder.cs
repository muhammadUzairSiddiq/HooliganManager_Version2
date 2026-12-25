#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HooliganManager.NewCity;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace HooliganManager.NewCity.EditorTools
{
    /// <summary>
    /// Builds the new-city foundation (WP1) and the A1-A4 greyboxes (WP2) from code, so every scene
    /// can be rebuilt and reviewed. Never touches the old city, old scenes or project quality levels:
    /// the tier URP assets are copies under Assets/NewCity/Settings.
    /// Bridge: .utmp/newcity-command.txt "build" (everything) or "build:A2" (one area).
    /// </summary>
    public static class NewCityBuilder
    {
        /// <summary>19 Dec budget pass: merge cell size (m) for the static combine and the dusk light pools. 64 m gave
        /// 229-286 draw calls at the default view; bigger cells mean fewer per-material draws. EditorPrefs override for A/B runs.</summary>
        static float CombineCell => EditorPrefs.GetFloat("HM.NewCity.CombineCell", 64f);   // 96 m tried 19 Dec: -27 draw calls but 2.5x triangles (A1 759k)
        public const string Root = "Assets/NewCity";
        public const string SettingsFolder = Root + "/Settings";
        public const string ScenesFolder = Root + "/Scenes";
        public const string PersistentPath = ScenesFolder + "/" + CityAreaCatalog.PersistentScene + ".unity";
        public const string ReportPath = "Artifacts/NewCity/build-report.txt";
        public static readonly CityAreaId[] GreyboxAreas =
            { CityAreaId.A1_MarketStreet, CityAreaId.A2_StadiumQuarter, CityAreaId.A3_CivicSquare, CityAreaId.A4_RailwayStationYard };

        static readonly List<string> report = new List<string>();

        [MenuItem("Hooligan/New City/Build Foundation + Greybox A1-A4")]
        public static void BuildAllMenu() => BuildAll();

        public static void BuildAll(CityAreaId only = CityAreaId.None)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Stop Play mode first.");
            var active = SceneManager.GetActiveScene();
            for (int i = 0; i < SceneManager.sceneCount; i++)
                if (SceneManager.GetSceneAt(i).isDirty) throw new InvalidOperationException("Refusing to build: scene " + SceneManager.GetSceneAt(i).path + " has unsaved changes.");
            string reopen = active.path;
            report.Clear();
            report.Add("New city build " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
            try
            {
                Directory.CreateDirectory(SettingsFolder); Directory.CreateDirectory(ScenesFolder); Directory.CreateDirectory("Artifacts/NewCity");
                GreyboxMaterials.ClearCache();
                var s = EnsureSettings();
                if (only == CityAreaId.None) BuildPersistent(s);
                foreach (var id in only == CityAreaId.None ? GreyboxAreas : GreyboxAreas.Concat(LaterAreas).ToArray())
                    if (only == CityAreaId.None || only == id) BuildArea(id);
                AssetDatabase.SaveAssets();
                report.Add("RESULT OK");
            }
            catch (Exception e)
            {
                report.Add("RESULT FAILED " + e);
                throw;
            }
            finally
            {
                File.WriteAllLines(ReportPath, report);
                if (!string.IsNullOrEmpty(reopen) && File.Exists(reopen)) EditorSceneManager.OpenScene(reopen, OpenSceneMode.Single);
            }
        }

        // =============================================================================== settings

        public sealed class Settings
        {
            public UniversalRenderPipelineAsset High, Medium;
            public CityLightingPreset Day, Dusk;
        }

        public static Settings EnsureSettings()
        {
            var renderer = CopyOnce<UniversalRendererData>("Assets/Settings/Mobile_Renderer.asset", SettingsFolder + "/NewCity_Renderer.asset");
            // High tier gets its own renderer with SSAO (contact darkening under cars, kerbs, walls; WP7).
            var highRenderer = CopyOnce<UniversalRendererData>("Assets/Settings/Mobile_Renderer.asset", SettingsFolder + "/NewCity_Renderer_High.asset");
            EnsureSsao(highRenderer);
            var high = Pipeline("NewCity_High_RPAsset", highRenderer, so =>
            {
                // High: design budget table, 2022+ upper-mid / flagship.
                Set(so, "m_RenderScale", 1f); Set(so, "m_MSAA", 4); Set(so, "m_SupportsHDR", true);   // WP9b clarity: MSAA 4x, full res
                Set(so, "m_MainLightRenderingMode", 1); Set(so, "m_MainLightShadowsSupported", true); Set(so, "m_MainLightShadowmapResolution", 2048);
                Set(so, "m_AdditionalLightsRenderingMode", 1); Set(so, "m_AdditionalLightsPerObjectLimit", 4); Set(so, "m_AdditionalLightShadowsSupported", false);
                Set(so, "m_ShadowDistance", 170f); Set(so, "m_ShadowCascadeCount", 2); Set(so, "m_Cascade2Split", .3f);   // WP9b: 72 m oblique camera Set(so, "m_SoftShadowsSupported", true);
                Set(so, "m_UseSRPBatcher", true); Set(so, "m_RequireDepthTexture", false); Set(so, "m_RequireOpaqueTexture", false);
                Set(so, "m_ColorGradingMode", 0); Set(so, "m_ColorGradingLutSize", 32);
            });
            var medium = Pipeline("NewCity_Medium_RPAsset", renderer, so =>
            {
                // Medium: baked lighting + blob shadows later, grading + bloom, lower render scale.
                Set(so, "m_RenderScale", .8f); Set(so, "m_MSAA", 1); Set(so, "m_SupportsHDR", true);
                Set(so, "m_MainLightRenderingMode", 1); Set(so, "m_MainLightShadowsSupported", false);
                Set(so, "m_AdditionalLightsRenderingMode", 2); Set(so, "m_AdditionalLightsPerObjectLimit", 2); Set(so, "m_AdditionalLightShadowsSupported", false);
                Set(so, "m_ShadowDistance", 60f); Set(so, "m_ShadowCascadeCount", 1); Set(so, "m_SoftShadowsSupported", false);
                Set(so, "m_UseSRPBatcher", true); Set(so, "m_RequireDepthTexture", false); Set(so, "m_RequireOpaqueTexture", false);
                Set(so, "m_ColorGradingMode", 0); Set(so, "m_ColorGradingLutSize", 16);
            });

            var dayVolume = Volume("Volume_Day", p =>
            {
                Comp<Tonemapping>(p, c => c.mode.Override(TonemappingMode.Neutral));
                Comp<ColorAdjustments>(p, c => { c.postExposure.Override(.1f); c.contrast.Override(8f); c.saturation.Override(24f); });   // WP9b ref palette: mild contrast, rich natural colour
                Comp<WhiteBalance>(p, c => { c.temperature.Override(4f); c.tint.Override(1f); });
                Comp<Bloom>(p, c => { c.threshold.Override(1.2f); c.intensity.Override(.15f); c.scatter.Override(.55f); });
                Comp<Vignette>(p, c => { c.intensity.Override(.1f); c.smoothness.Override(.4f); });
            });
            var duskVolume = Volume("Volume_MatchdayDusk", p =>
            {
                Comp<Tonemapping>(p, c => c.mode.Override(TonemappingMode.Neutral));
                // 19 Dec: the ORIGINAL evening restored exactly as of c71f7387 (developer: the first evening was the best); no grading on top
                // golden hour like police_ref_3/4: warm key, cool blue shadows, saturated, no brown filter
                Comp<ColorAdjustments>(p, c => { c.postExposure.Override(.28f); c.contrast.Override(24f); c.saturation.Override(30f); c.colorFilter.Override(Color.white); });
                Comp<SplitToning>(p, c => { c.shadows.Override(new Color(.36f, .46f, .66f)); c.highlights.Override(new Color(.64f, .53f, .42f)); c.balance.Override(-10f); });
                Comp<WhiteBalance>(p, c => { c.temperature.Override(4f); c.tint.Override(0f); });
                Comp<Bloom>(p, c => { c.threshold.Override(.95f); c.intensity.Override(1.1f); c.scatter.Override(.72f); });
                Comp<Vignette>(p, c => { c.intensity.Override(.28f); c.smoothness.Override(.45f); });
            });

            var day = Preset("Lighting_Day", p =>
            {
                p.id = CityLightingPresetId.Day;
                // WP9b default look = police_ref_1..6: clear late-morning sun, high and warm-white, crisp light shadows falling
                // to the screen lower right; strong sky fill (no dark sides); almost no haze, only a slight distance fade.
                p.sunPitchYaw = new Vector2(52f, 110f); p.sunColor = new Color(1f, .96f, .89f); p.sunIntensity = 1.75f; p.shadowStrength = .55f;
                p.skyColor = new Color(.74f, .80f, .90f); p.equatorColor = new Color(.70f, .70f, .67f); p.groundColor = new Color(.46f, .44f, .40f);
                p.fog = true; p.fogColor = new Color(.80f, .85f, .91f); p.fogStart = 260f; p.fogEnd = 950f;
                p.background = new Color(.74f, .82f, .92f); p.volume = dayVolume; p.duskBlend = 0f;
                p.wetness = 0f; p.windowGlow = .7f;   // warm day interiors (WP4e hand-over); dusk 2.6 unchanged
            });
            var dusk = Preset("Lighting_MatchdayDusk", p =>
            {
                p.id = CityLightingPresetId.MatchdayDusk;
                // 19 Dec: original evening restored exactly (c71f7387); the default look again, Day stays an option
                // Golden sky, low sun, street lamps and floodlights read through bloom (police_ref_3/4).
                p.sunPitchYaw = new Vector2(20f, 100f); p.sunColor = new Color(1f, .70f, .44f); p.sunIntensity = 1.85f; p.shadowStrength = .8f;
                p.skyColor = new Color(.42f, .54f, .82f); p.equatorColor = new Color(.52f, .52f, .62f); p.groundColor = new Color(.19f, .18f, .22f);
                p.fog = true; p.fogColor = new Color(.56f, .60f, .74f); p.fogStart = 130f; p.fogEnd = 430f;
                p.background = new Color(.42f, .50f, .68f); p.volume = duskVolume; p.duskBlend = 1f;
                p.wetness = .8f; p.windowGlow = 2.6f;
            });
            AssetDatabase.SaveAssets();
            report.Add($"settings: {AssetDatabase.GetAssetPath(high)}, {AssetDatabase.GetAssetPath(medium)}, {AssetDatabase.GetAssetPath(day)}, {AssetDatabase.GetAssetPath(dusk)}");
            return new Settings { High = high, Medium = medium, Day = day, Dusk = dusk };
        }

        static T CopyOnce<T>(string from, string to) where T : UnityEngine.Object
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(to);
            if (asset) return asset;
            if (!AssetDatabase.CopyAsset(from, to)) throw new InvalidOperationException("Copy failed " + from + " -> " + to);
            return AssetDatabase.LoadAssetAtPath<T>(to);
        }


        /// <summary>SSAO renderer feature on the High-tier renderer (added once, settings re-applied).</summary>
        static void EnsureSsao(UniversalRendererData data)
        {
            var ssao = data.rendererFeatures.OfType<ScreenSpaceAmbientOcclusion>().FirstOrDefault();
            if (!ssao)
            {
                ssao = ScriptableObject.CreateInstance<ScreenSpaceAmbientOcclusion>();
                ssao.name = "ScreenSpaceAmbientOcclusion";
                AssetDatabase.AddObjectToAsset(ssao, data);
                AssetDatabase.TryGetGUIDAndLocalFileIdentifier(ssao, out string _, out long localId);
                var so = new SerializedObject(data);
                var features = so.FindProperty("m_RendererFeatures");
                features.arraySize++; features.GetArrayElementAtIndex(features.arraySize - 1).objectReferenceValue = ssao;
                var map = so.FindProperty("m_RendererFeatureMap");
                map.arraySize++; map.GetArrayElementAtIndex(map.arraySize - 1).longValue = localId;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
            var fs = new SerializedObject(ssao);
            void F(string n, float v) { var p = fs.FindProperty("m_Settings." + n); if (p != null) p.floatValue = v; else report.Add("  (SSAO field missing: " + n + ")"); }
            F("Intensity", 1.4f); F("Radius", .6f); F("DirectLightingStrength", .3f); F("Falloff", 220f);
            fs.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(data); EditorUtility.SetDirty(ssao);
        }
        static UniversalRenderPipelineAsset Pipeline(string name, UniversalRendererData renderer, Action<SerializedObject> configure)
        {
            var asset = CopyOnce<UniversalRenderPipelineAsset>("Assets/Settings/Mobile_RPAsset.asset", SettingsFolder + "/" + name + ".asset");
            var so = new SerializedObject(asset);
            var list = so.FindProperty("m_RendererDataList");
            list.arraySize = 1; list.GetArrayElementAtIndex(0).objectReferenceValue = renderer;
            Set(so, "m_DefaultRendererIndex", 0);
            configure(so);
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(asset);
            return asset;
        }

        static void Set(SerializedObject so, string field, object value)
        {
            var p = so.FindProperty(field);
            if (p == null) { report.Add("  (URP field missing: " + so.targetObject.name + "." + field + ")"); return; }
            switch (p.propertyType)
            {
                case SerializedPropertyType.Float: p.floatValue = Convert.ToSingle(value); break;
                case SerializedPropertyType.Integer: p.intValue = Convert.ToInt32(value); break;
                case SerializedPropertyType.Enum: p.intValue = Convert.ToInt32(value); break;
                case SerializedPropertyType.Boolean: p.boolValue = Convert.ToBoolean(value); break;
                default: report.Add("  (URP field type unsupported: " + field + " " + p.propertyType + ")"); break;
            }
        }

        static VolumeProfile Volume(string name, Action<VolumeProfile> fill)
        {
            string path = SettingsFolder + "/" + name + ".asset";
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
            if (!profile)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile, path);
            }
            foreach (var old in profile.components.ToList()) if (old) UnityEngine.Object.DestroyImmediate(old, true);
            profile.components.Clear();
            fill(profile);
            EditorUtility.SetDirty(profile);
            return profile;
        }

        static void Comp<T>(VolumeProfile profile, Action<T> set) where T : VolumeComponent
        {
            var c = profile.Add<T>(false);
            c.name = typeof(T).Name;
            c.hideFlags = HideFlags.HideInInspector | HideFlags.HideInHierarchy;
            set(c);
            AssetDatabase.AddObjectToAsset(c, profile);
        }

        static CityLightingPreset Preset(string name, Action<CityLightingPreset> set)
        {
            string path = SettingsFolder + "/" + name + ".asset";
            var p = AssetDatabase.LoadAssetAtPath<CityLightingPreset>(path);
            if (!p) { p = ScriptableObject.CreateInstance<CityLightingPreset>(); AssetDatabase.CreateAsset(p, path); }
            set(p);
            EditorUtility.SetDirty(p);
            return p;
        }

        // =============================================================================== persistent scene

        static void BuildPersistent(Settings s)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var sunGo = new GameObject("Sun");
            var sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional; sun.shadows = LightShadows.Soft; sun.intensity = 1.6f;
            sunGo.transform.rotation = Quaternion.Euler(s.Day.sunPitchYaw.x, s.Day.sunPitchYaw.y, 0);
            sunGo.AddComponent<UniversalAdditionalLightData>();

            var volumeGo = new GameObject("Global Volume");
            var volume = volumeGo.AddComponent<Volume>();
            volume.isGlobal = true; volume.priority = 10; volume.sharedProfile = s.Day.volume;

            var rigGo = new GameObject("Camera Rig");
            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            camGo.transform.SetParent(rigGo.transform, false);
            var cam = camGo.AddComponent<Camera>();
            cam.fieldOfView = 35f; cam.nearClipPlane = .5f; cam.farClipPlane = 700f;
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = s.Day.background;
            var camData = camGo.AddComponent<UniversalAdditionalCameraData>();
            camData.renderPostProcessing = true; camData.antialiasing = AntialiasingMode.None;
            camGo.AddComponent<AudioListener>();
            var rig = rigGo.AddComponent<CityCameraRig>();
            rig.Configure(cam);
            rig.SetReference(CityCameraRig.Design.Yaw, CityCameraRig.Design.Fov, CityCameraRig.Design.Default, CityCameraRig.Design.Min, CityCameraRig.Design.Max, CityCameraRig.Design.Pitch);

            var esGo = new GameObject("EventSystem");
            esGo.AddComponent<EventSystem>();
            esGo.AddComponent<InputSystemUIInputModule>();

            // HUD canvas (placeholder hook) and a separate fade canvas on top.
            var hudGo = new GameObject("HUD", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            var hudCanvas = hudGo.GetComponent<Canvas>(); hudCanvas.renderMode = RenderMode.ScreenSpaceOverlay; hudCanvas.sortingOrder = 50;
            Scaler(hudGo.GetComponent<CanvasScaler>());
            var content = Stretch(new GameObject("Content", typeof(RectTransform)).GetComponent<RectTransform>(), hudGo.transform);
            var labelGo = new GameObject("Area Label", typeof(RectTransform), typeof(Text), typeof(Shadow));
            var labelRt = labelGo.GetComponent<RectTransform>(); labelRt.SetParent(content, false);
            labelRt.anchorMin = labelRt.anchorMax = new Vector2(0, 1); labelRt.pivot = new Vector2(0, 1);
            labelRt.anchoredPosition = new Vector2(24, -18); labelRt.sizeDelta = new Vector2(900, 56);
            var label = labelGo.GetComponent<Text>();
            label.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); label.fontSize = 34; label.fontStyle = FontStyle.Bold;
            label.color = Color.white; label.alignment = TextAnchor.MiddleLeft; label.text = "HARBOURNE";

            var fadeGo = new GameObject("Fade", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(CanvasGroup), typeof(ScreenFader));
            var fadeCanvas = fadeGo.GetComponent<Canvas>(); fadeCanvas.renderMode = RenderMode.ScreenSpaceOverlay; fadeCanvas.sortingOrder = 1000;
            Scaler(fadeGo.GetComponent<CanvasScaler>());
            var black = new GameObject("Black", typeof(RectTransform), typeof(Image));
            Stretch(black.GetComponent<RectTransform>(), fadeGo.transform);
            black.GetComponent<Image>().color = Color.black;
            var group = fadeGo.GetComponent<CanvasGroup>(); group.alpha = 1f; group.blocksRaycasts = true; group.interactable = false;
            var fader = fadeGo.GetComponent<ScreenFader>();

            var systems = new GameObject("City Systems");
            var lighting = systems.AddComponent<CityLightingManager>();
            lighting.Configure(sun, volume, cam, new[] { s.Day, s.Dusk });
            var tiers = systems.AddComponent<CityQualityTiers>();
            tiers.Configure(s.High, s.Medium, lighting);
            var loader = systems.AddComponent<AreaLoader>();
            loader.Configure(fader, rig, lighting);
            var boot = systems.AddComponent<NewCityBootstrap>();
            boot.Configure(loader, CityAreaId.A1_MarketStreet);
            var hud = hudGo.AddComponent<NewCityHud>();
            hud.Configure(loader, lighting, tiers, label, content);

            if (!EditorSceneManager.SaveScene(scene, PersistentPath)) throw new InvalidOperationException("Could not save " + PersistentPath);
            report.Add("scene " + PersistentPath + ": sun, global volume, camera rig (yaw 45, FOV 35, 60 m, 38-85 m, pitch 48/50/55), event system (Input System UI), HUD hook, fader, systems");
        }

        static void Scaler(CanvasScaler scaler)
        {
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080); scaler.matchWidthOrHeight = .5f;
        }

        static RectTransform Stretch(RectTransform rt, Transform parent)
        {
            rt.SetParent(parent, false);
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;
            return rt;
        }

        // =============================================================================== areas

        /// <summary>WP9b strict navigation: the kit dressing is visual-only for the bake, so every kit building module,
        /// prop, stadium piece and parked car standing on the ground gets a box (Ignore Raycast layer, "Not Walkable")
        /// fitted to its mesh and extended down to the ground. Overhead pieces (bottom above 1.2 m), flat decals and
        /// trees are left out. The NavMesh bake then carves them with the 0.5 m agent radius.</summary>
        static int AddNavBlockers(Transform root)
        {
            var dressing = root.Find("Dressing"); if (!dressing) return 0;
            var holder = new GameObject("Nav Blockers").transform; holder.SetParent(root, false);
            var mod = holder.gameObject.AddComponent<NavMeshModifier>(); mod.overrideArea = true; mod.area = 1;
            int n = 0;
            foreach (var group in new[] { "Buildings (kit)", "Props", "Vehicles", "Police Vehicles", "Stadium" })
            {
                var g = dressing.Find(group); if (!g) continue;
                foreach (var mf in g.GetComponentsInChildren<MeshFilter>(false))
                {
                    if (!mf.sharedMesh || !mf.TryGetComponent<MeshRenderer>(out var mr) || !mr.enabled) continue;
                    var wb = mr.bounds;
                    if (wb.min.y > 1.2f || wb.size.y < .5f || wb.size.x * wb.size.z < .02f) continue;
                    var t = mf.transform; var b = mf.sharedMesh.bounds;
                    var go = new GameObject("NB " + mf.name) { layer = 2 };
                    go.transform.SetParent(holder, false);
                    go.transform.SetPositionAndRotation(t.position, Quaternion.Euler(0, t.eulerAngles.y, 0));
                    var box = go.AddComponent<BoxCollider>();
                    // fit in the blocker's own (yaw-only, unscaled) space from the mesh's 8 corners
                    var inv = go.transform.worldToLocalMatrix; var lb = new Bounds(inv.MultiplyPoint3x4(t.TransformPoint(b.min)), Vector3.zero);
                    for (int i = 0; i < 8; i++)
                        lb.Encapsulate(inv.MultiplyPoint3x4(t.TransformPoint(new Vector3((i & 1) == 0 ? b.min.x : b.max.x, (i & 2) == 0 ? b.min.y : b.max.y, (i & 4) == 0 ? b.min.z : b.max.z))));
                    float groundLocal = inv.MultiplyPoint3x4(new Vector3(t.position.x, 0, t.position.z)).y;
                    var min = lb.min; min.y = Mathf.Min(min.y, groundLocal); lb.SetMinMax(min, lb.max);
                    box.center = lb.center; box.size = lb.size;
                    n++;
                }
            }
            return n;
        }

        static void BuildArea(CityAreaId id)
        {
            var entry = CityAreaCatalog.Get(id);
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var root = new GameObject("Area " + entry.Code + " " + entry.DisplayName);
            var area = root.AddComponent<CityArea>();
            area.Configure(id, NewCityLayouts.Ground(id), 22f, NewCityLayouts.CameraStartId(id), CityLightingPresetId.MatchdayDusk);
            var surface = root.AddComponent<NavMeshSurface>();
            surface.collectObjects = CollectObjects.Children;
            surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
            surface.agentTypeID = 0;

            var g = new Greybox(root.transform);
            if (DressedAreas.Contains(id) && Dresser.KitAvailable) g.EnableDressing();
            NewCityLayouts.Build(id, g);
            g.FinishDressing();
            if (g.Dressed) System.IO.File.WriteAllLines($"Artifacts/NewCity/road-clear-{entry.Code}.txt", new[] { $"moved {g.Dress.MovedOffRoad} removed {g.Dress.RemovedOnRoad} still {g.Dress.StillOnRoad.Count}" }.Concat(g.Dress.StillOnRoad));   // WP9b: read by the new-city checks

            int blockers = AddNavBlockers(root.transform);
            surface.BuildNavMesh();
            foreach (var bc in root.transform.Find("Nav Blockers")?.GetComponentsInChildren<BoxCollider>(true) ?? new BoxCollider[0]) bc.enabled = false;   // volumes only after the bake
            if (g.Dressed) System.IO.File.AppendAllText($"Artifacts/NewCity/road-clear-{entry.Code}.txt", $"nav blockers {blockers}" + System.Environment.NewLine + g.Dress.DensitySummary + System.Environment.NewLine);
            string navFolder = ScenesFolder + "/" + entry.Scene;
            Directory.CreateDirectory(navFolder);
            string navPath = navFolder + "/NavMesh.asset";
            if (AssetDatabase.LoadAssetAtPath<NavMeshData>(navPath)) AssetDatabase.DeleteAsset(navPath);
            AssetDatabase.CreateAsset(surface.navMeshData, navPath);

            var tri = NavMesh.CalculateTriangulation();
            if (g.Dressed) PresetLighting(root, g, navFolder, NewCityLayouts.Ground(id));
            string clash = g.Dressed ? g.Dress.ClashCheck(entry.Code) : null;   // 19 Dec WP4e placement: props vs dormers, signs, roof plant
            string pools = g.Dressed ? g.Dress.MergePools(entry.Scene, 4096f) : null;   // 20 Dec: one pool mesh per area (additive quads, cheap to keep whole): -10 draw calls   // 19 Dec budget pass: one additive mesh per merge cell
            string combine = g.Dressed ? NewCityCombine.Run(root, entry.Scene, CombineCell) : null;   // after NavMesh + probe bakes: draw-call budget (WP8 part 3)
            if (!EditorSceneManager.SaveScene(scene, entry.ScenePath)) throw new InvalidOperationException("Could not save " + entry.ScenePath);

            var points = root.GetComponentsInChildren<CityPoint>(true);
            report.Add($"scene {entry.ScenePath}: ground {entry.Size.x}x{entry.Size.y} m, buildings {g.BuildingCount}, points {points.Count(p => p.Type != CityPointType.CrowdRoute)}, crowd routes {points.Count(p => p.Type == CityPointType.CrowdRoute)}, navmesh {tri.vertices.Length} verts / {tri.indices.Length / 3} tris -> {navPath}");
            foreach (var line in g.Log) report.Add("  " + line);
            if (combine != null) report.Add("  " + combine);
            if (pools != null) report.Add("  " + pools);
            if (clash != null) report.Add("  " + clash);
        }

        /// <summary>Areas built with the WP7 dressing (kit buildings, props) instead of plain greybox.</summary>
        public static readonly CityAreaId[] DressedAreas = { CityAreaId.A1_MarketStreet, CityAreaId.A2_StadiumQuarter, CityAreaId.A3_CivicSquare, CityAreaId.A4_RailwayStationYard,
            CityAreaId.A6_NorthEnd, CityAreaId.A7_EastDocks, CityAreaId.A8_OldTown, CityAreaId.A5_Seafront };

        /// <summary>24 Dec: the later areas (City_Layout_Design.md step 7, in build order). Built one at a time with build:A6 .. build:A5
        /// (never by the full "build", and the checks/round stay on A1-A4) until each is baked, moved (stream-layout:apply), split
        /// and listed in CityWorldLayout.LiveLaterAreas.</summary>
        public static readonly CityAreaId[] LaterAreas = { CityAreaId.A6_NorthEnd, CityAreaId.A7_EastDocks, CityAreaId.A8_OldTown, CityAreaId.A5_Seafront };

        /// <summary>
        /// Per-preset lighting for a dressed area: a reflection cubemap baked under each preset (sun,
        /// ambient, fog, wet ground) and a CityPresetSwitch that swaps it, drives the window glow and
        /// shows the dusk light pools. Sun and ambient stay realtime (two presets on one scene).
        /// </summary>
        static void PresetLighting(GameObject root, Greybox g, string folder, Rect ground)
        {
            var day = AssetDatabase.LoadAssetAtPath<CityLightingPreset>(SettingsFolder + "/Lighting_Day.asset");
            var dusk = AssetDatabase.LoadAssetAtPath<CityLightingPreset>(SettingsFolder + "/Lighting_MatchdayDusk.asset");
            root.GetComponent<CityArea>().SetPresets(new[] { day, dusk });
            root.GetComponent<CityArea>().SetRenderAsset(AssetDatabase.LoadAssetAtPath<UnityEngine.Rendering.RenderPipelineAsset>(SettingsFolder + "/NewCity_High_RPAsset.asset"));
            var probeGo = new GameObject("Reflection Probe (per preset)");
            probeGo.transform.SetParent(root.transform, false);
            probeGo.transform.position = new Vector3(ground.center.x, 14f, ground.center.y);
            var probe = probeGo.AddComponent<ReflectionProbe>();
            probe.mode = ReflectionProbeMode.Custom; probe.refreshMode = ReflectionProbeRefreshMode.ViaScripting;
            probe.size = new Vector3(ground.width + 20f, 90f, ground.height + 20f);
            probe.resolution = 128; probe.hdr = true; probe.boxProjection = false; probe.importance = 1;
            probe.clearFlags = ReflectionProbeClearFlags.SolidColor;

            Texture Bake(CityLightingPreset p, string name)
            {
                if (!p) return null;
                var sun = new GameObject("Bake sun").AddComponent<Light>();
                sun.type = LightType.Directional; sun.transform.rotation = Quaternion.Euler(p.sunPitchYaw.x, p.sunPitchYaw.y, 0);
                sun.color = p.sunColor; sun.intensity = p.sunIntensity; sun.shadows = LightShadows.Soft;
                RenderSettings.sun = sun;
                RenderSettings.ambientMode = AmbientMode.Trilight;
                RenderSettings.ambientSkyColor = p.skyColor; RenderSettings.ambientEquatorColor = p.equatorColor; RenderSettings.ambientGroundColor = p.groundColor;
                RenderSettings.fog = p.fog; RenderSettings.fogMode = FogMode.Linear; RenderSettings.fogColor = p.fogColor;
                RenderSettings.fogStartDistance = p.fogStart; RenderSettings.fogEndDistance = p.fogEnd;
                Shader.SetGlobalFloat("_HC_Wetness", p.wetness);
                probe.backgroundColor = p.background;
                g.Dress.DuskPools.SetActive(p.id == CityLightingPresetId.MatchdayDusk);
                string path = folder + "/" + name + ".exr";
                bool ok = UnityEditor.Lightmapping.BakeReflectionProbe(probe, path);
                UnityEngine.Object.DestroyImmediate(sun.gameObject);
                if (!ok) { report.Add("  reflection bake FAILED for " + name); return null; }
                report.Add("  " + NewCityReflectionClean.Clean(path));   // 25 Dec: no specular fireflies in the cubemap
                AssetDatabase.ImportAsset(path);
                return AssetDatabase.LoadAssetAtPath<Texture>(path);
            }

            var duskCube = Bake(dusk, "Reflection_MatchdayDusk");
            var dayCube = Bake(day, "Reflection_Day");
            Shader.SetGlobalFloat("_HC_Wetness", 0f);
            probe.customBakedTexture = dayCube;
            g.Dress.DuskPools.SetActive(false);
            var glass = AssetDatabase.LoadAssetAtPath<Material>(Dresser.ArtRoot + "Materials/M_Window_Glass.mat");
            // lamp heads and police light bars share M_Emissive_Lights; floodlight heads use the dressing M_Floodlight
            var glow = new[] { AssetDatabase.LoadAssetAtPath<Material>(Dresser.ArtRoot + "Materials/M_Emissive_Lights.mat"), AssetDatabase.LoadAssetAtPath<Material>(Dresser.DressFolder + "Materials/M_Floodlight.mat") };
            root.AddComponent<CityPresetSwitch>().Configure(glass, glow, new[] { new Vector2(1f, 6f), new Vector2(.6f, 3f) }, new[] { g.Dress.DuskPools }, probe, dayCube, duskCube);
            report.Add($"  preset lighting: reflection cubemaps day={(dayCube ? "baked" : "missing")} dusk={(duskCube ? "baked" : "missing")}, window glow and dusk light pools via CityPresetSwitch");
        }
    }
}
#endif
