#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HooliganManager.NewCity;
using HooliganManager.NewCity.Police;
using HooliganManager.NewCity.EditorTools;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace HooliganManager.Frontend.EditorTools
{
    /// <summary>
    /// 24 Dec loading backgrounds from the game itself (bridge: <c>loading-art:capture</c>). Two Play runs with isolated saves:
    /// phase "police" renders the scenery (A1 high street, A2 stadium plaza, A3 town hall, A4 station yard: the city has no docks
    /// area) at matchday dusk, once per team grade, plus the Police van line; phase "home" renders the Hooligan crew walking.
    /// Each shot: the rig is moved there first (streaming, culling and LODs follow it), then a temporary copy of the game camera
    /// renders 1920x1080 (2x supersampled, game post-processing, no CPU grade) into a RenderTexture without the UI layer (no HUD: overlay canvases are never in a camera render),
    /// CPU colour grade (Hooligan warm/green, Police cool/blue) + vignette, PNG into Assets/Resources/LoadingArt/{Hooligan,Police}/,
    /// imported by <see cref="LoadingArtImport"/> (ASTC on phones, max 2048, no Read/Write, no mips). manifest.txt lists the pool
    /// for Wp15LoadingScreen (Resources cannot list a folder, and loading the pool with LoadAll would hold every image).
    /// </summary>
    [InitializeOnLoad]
    public static class Wp15LoadingArtCapture
    {
        public const string ArtDir = "Assets/Resources/LoadingArt/";
        const string LogDir = "Artifacts/NewCity/Captures/LoadingArt/";
        const int W = 1920, H = 1080;   // 25 Dec: exactly 16:9
        static readonly NewCityPlayRunner runner;
        static string Phase { get => SessionState.GetString("HM.LoadArt.phase", "police"); set => SessionState.SetString("HM.LoadArt.phase", value); }
        static string Next { get => SessionState.GetString("HM.LoadArt.next", ""); set => SessionState.SetString("HM.LoadArt.next", value); }

        static Wp15LoadingArtCapture()
        {
            runner = new NewCityPlayRunner("HM.LoadArt", Run, Finish) { TimeoutSeconds = 600 };
            if (runner.Active && Phase == "home") SaveDataInLocal.EditorSaveOverride = Path.GetFullPath(LogDir + "loadart-home-save.json");
            EditorApplication.update += ChainNext;
        }

        /// <summary>Bridge entry: police phase, then the home phase starts by itself after Play mode exits.</summary>
        public static void Begin(string arg = "")
        {
            Directory.CreateDirectory(LogDir);
            Directory.CreateDirectory(ArtDir + "Hooligan"); Directory.CreateDirectory(ArtDir + "Police");
            File.WriteAllText(LogDir + "_loading_art.txt", "RUNNING " + DateTime.Now + "\n");
            Next = "";   // 25 Dec: scenery only (the home phase made crew shots, no longer in the pool)
            Start(arg == "home" ? "home" : "police");
        }

        static void Start(string phase)
        {
            Phase = phase;
            if (phase == "home")
            {
                SaveDataInLocal.EditorSaveOverride = Path.GetFullPath(LogDir + "loadart-home-save.json");
                var d = new PlayerData { Money = 10000, Fans = 4, PlayerName = "QA", AcceptedPrivacyPolicy = true, MobileTutorialRequired = false };
                for (int i = 0; i < 6; i++) d.RecruitedAgents.Add(new AgentData("Crew " + (i + 1), i));
                SaveDataInLocal.DataSave(d);
            }
            runner.Begin();
        }

        static void ChainNext()
        {
            if (string.IsNullOrEmpty(Next) || runner.Active || EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling) return;
            var n = Next; Next = "";
            try { Start(n); } catch (Exception e) { P("chain failed: " + e.Message); }
        }

        static void Finish(string error)
        {
            P("DONE " + Phase + " " + (error ?? "ok"));
            PoliceSave.OverridePath = null; SaveDataInLocal.EditorSaveOverride = null;
            WriteManifest();
            EditorApplication.delayCall += () => AssetDatabase.Refresh();
        }

        static void P(string s) { Directory.CreateDirectory(LogDir); File.AppendAllText(LogDir + "_loading_art.txt", s + "\n"); }

        /// <summary>manifest.txt: one "Hooligan/Name" or "Police/Name" line per PNG in the two folders.</summary>
        public static void WriteManifest()
        {
            var lines = new List<string>();
            foreach (var team in new[] { "Hooligan", "Police" })
                if (Directory.Exists(ArtDir + team))
                    lines.AddRange(Directory.GetFiles(ArtDir + team, "*.png").OrderBy(f => f).Select(f => team + "/" + Path.GetFileNameWithoutExtension(f)));
            File.WriteAllText(ArtDir + "manifest.txt", string.Join("\n", lines) + "\n");
            P("manifest " + lines.Count + " images");
        }

        // ------------------------------------------------------------------ play routine

        static IEnumerator Run()
        {
            P("start " + Phase);
            if (Phase == "home")
            {
                CityGameplay.HomeMode = true;
                NewCityHooligan.Begin(CityAreaId.A1_MarketStreet);
                yield return NewCityPlayRunner.Until(() => BattleManager.instance && BattleManager.instance.BattleActive && AgentSelectionManager.instance && CityCameraRig.Instance, 300);
                Dusk(); yield return 3f;
                var sel = AgentSelectionManager.instance; var bm = BattleManager.instance;
                sel.SelectAll(); yield return .5f;
                var lead = bm.PlayerAgents.FirstOrDefault(a => a && a.IsAlive);
                if (lead)
                {
                    var p = lead.transform.position + lead.transform.forward * 22f;
                    if (UnityEngine.AI.NavMesh.SamplePosition(p, out var hit, 12f, -1)) sel.CommandSelectedGround(hit.position);
                }
                yield return 1.6f;
                var crew = bm.PlayerAgents.Where(a => a && a.IsAlive).Select(a => a.transform.position).ToList();
                var focus = crew.Count > 0 ? crew.Aggregate(Vector3.zero, (s, v) => s + v) / crew.Count : CityCameraRig.Instance.Focus;
                yield return Shot("CrewWalking", focus + Vector3.up * 1f, 26f, -21f, -30f, hooligan: true, police: false);
                yield return 1.2f;
                crew = bm.PlayerAgents.Where(a => a && a.IsAlive).Select(a => a.transform.position).ToList();
                if (crew.Count > 0) focus = crew.Aggregate(Vector3.zero, (s, v) => s + v) / crew.Count;
                yield return Shot("CrewCloseUp", focus + Vector3.up * 1.2f, 15f, -14f, -35f, hooligan: true, police: false);
                yield break;
            }

            PoliceSave.OverridePath = Path.GetFullPath(LogDir + "loadart-police-save.json");
            var career = PoliceCareer.NewCareer(); career.tutorialDone = true; PoliceSave.Save(career);
            yield return NewCityPlayRunner.Until(() => AreaLoader.Instance && CityCameraRig.Instance, 60);
            yield return NewCityPlayRunner.Until(() => !AreaLoader.Instance.IsLoading && AreaLoader.Instance.CurrentArea, 120);
            Dusk();

            // 25 Dec: one hero shot per area in the painted key art's style: high 3/4 aerial (about 40 degrees down), the landmark in the upper third, a street
            // receding diagonally (camera heading = subject -> landmark, turned 32 degrees), the subject (pub / corner / gate, where the crowd and vans stand) in the mid-ground, dusk, no HUD,
            // post-processing on (Render copies the game camera's URP data). Points are the real CityPointIds baked into the area scenes.
            var heroes = new (CityAreaId area, string name, string[] subject, string landmark, float dist, float turn)[]
            {
                (CityAreaId.A1_MarketStreet, "Hero_A1_HighStreetPub", new[] { CityPointIds.A1_PubTheCrown, CityPointIds.A1_CornerMarketCross }, CityPointIds.A1_Landmark, 56f, 20f),
                (CityAreaId.A2_StadiumQuarter, "Hero_A2_StadiumPlaza", new[] { CityPointIds.A2_GateMain, CityPointIds.A2_FanZone }, CityPointIds.A2_Stadium, 62f, -20f),
                (CityAreaId.A3_CivicSquare, "Hero_A3_TownHall", new[] { CityPointIds.A3_Square, CityPointIds.A3_Briefing }, CityPointIds.A3_TownHall, 56f, 20f),
                (CityAreaId.A4_RailwayStationYard, "Hero_A4_StationYard", new[] { CityPointIds.A4_Arrival, CityPointIds.A4_Platform1 }, CityPointIds.A4_ClockTower, 56f, -20f),
                (CityAreaId.A5_Seafront, "Hero_A5_Promenade", new[] { CityPointIds.A5_CornerPromenade, CityPointIds.A5_CornerArcade }, CityPointIds.A5_BigWheel, 62f, 20f),
                (CityAreaId.A6_NorthEnd, "Hero_A6_NorthEnd", new[] { CityPointIds.A6_CornerBramley, CityPointIds.A6_PubNorthEnd }, CityPointIds.A6_TowerBlock, 56f, -20f),
                (CityAreaId.A8_OldTown, "Hero_A8_ChurchSquare", new[] { CityPointIds.A8_Square, CityPointIds.A8_CornerMarketCross }, CityPointIds.A8_Church, 58f, -20f),
            };
            foreach (var h in heroes)
            {
                if (AreaLoader.Instance.CurrentId != h.area)
                {
                    if (!File.Exists(CityAreaCatalog.Get(h.area).ScenePath)) { P("SKIP " + h.name + ": no scene " + CityAreaCatalog.Get(h.area).ScenePath); continue; }
                    AreaLoader.Instance.Load(h.area);
                    yield return NewCityPlayRunner.Until(() => !AreaLoader.Instance.IsLoading && AreaLoader.Instance.CurrentId == h.area, 90);
                    if (AreaLoader.Instance.CurrentId != h.area) { P("SKIP " + h.name + ": area did not load " + AreaLoader.Instance.LastError); continue; }
                    yield return 1f;
                }
                Lit(Light.Dusk); yield return .6f;
                var sp = h.subject.Select(CityPointRegistry.Get).FirstOrDefault(p => p); var lm = CityPointRegistry.Get(h.landmark);
                if (!sp) { P("SKIP " + h.name + ": no subject point"); continue; }
                var subject = sp.Position; var landmark = lm ? lm.Position : subject + Vector3.forward * 40f;
                var toward = landmark - subject; toward.y = 0f;
                float heading = Mathf.Atan2(toward.x, toward.z) * Mathf.Rad2Deg + h.turn;     // camera looks from the subject side toward the landmark, turned for the diagonal street
                // 25 Dec (unity-lane review: landmark missing in A1/A3/A5/A6/A7): the focus is set from the landmark, so it is always on the view axis, 24 m ahead of the screen centre = upper third
                var hv = Quaternion.Euler(0f, heading, 0f) * Vector3.forward;
                var focus = landmark - hv * (h.area == CityAreaId.A2_StadiumQuarter ? 40f : 24f);   // the stadium wall is huge: further back so it is not a wall across the frame
                focus.y = subject.y;
                P(h.name + " subject " + sp.Id + " " + subject + " landmark " + (lm ? lm.Id : "none") + " heading " + heading.ToString("0"));
                var rig = CityCameraRig.Instance;
                float dPitch = 40f - (rig ? rig.PitchFor(h.dist) : 37f), dYaw = heading - (rig ? rig.Yaw : 45f);
                yield return Shot(h.name, focus, h.dist, dPitch, dYaw, hooligan: true, police: true);
            }

            yield break;   // 25 Dec: the pool is the two key arts + these scenery renders for every mode; no crew / van shots
            // Police van line: officers deployed in A1, the vans (or the team posts) in frame
            if (AreaLoader.Instance.CurrentId != CityAreaId.A1_MarketStreet)
            {
                AreaLoader.Instance.Load(CityAreaId.A1_MarketStreet);
                yield return NewCityPlayRunner.Until(() => !AreaLoader.Instance.IsLoading && AreaLoader.Instance.CurrentId == CityAreaId.A1_MarketStreet, 120);
            }
            PoliceMode.Run(CityAreaId.A1_MarketStreet);
            yield return NewCityPlayRunner.Until(() => PoliceMode.Op && PoliceMode.Op.Teams.Count > 0, 180);
            var deploy = HooliganManager.UIKit.Wp15.Wp15Ftue.FindButton("DEPLOY"); if (deploy) { Wp15FtuePlaytest.Click(deploy); yield return 1.5f; }
            Lit(Light.Golden); yield return 7f;
            var teams = PoliceMode.Op.Teams.Where(t => t).ToList();
            var vans = teams.Where(t => t.Van).Select(t => t.Van.transform.position).ToList();
            var bodies = teams.SelectMany(t => t.Officers).Where(o => o).Select(o => o.transform.position).ToList();
            var at = vans.Count > 0 ? vans : bodies.Count > 0 ? bodies : teams.Select(t => t.Home).ToList();
            var center = at.Count > 0 ? at.Aggregate(Vector3.zero, (s, v) => s + v) / at.Count : CityCameraRig.Instance.Focus;
            P("van line: vans " + vans.Count + " officers " + bodies.Count + " focus " + center);
            yield return Shot("VanLine", center + Vector3.up * 1f, 26f, -19f, -25f, hooligan: false, police: true);
            var line = bodies.Count > 0 ? bodies.Aggregate(Vector3.zero, (s, v) => s + v) / bodies.Count : center;
            yield return Shot("OfficerLine", line + Vector3.up * 1.2f, 15f, -14f, 30f, hooligan: false, police: true);
        }

        enum Light { Dusk, Golden, Night }

        /// <summary>Lighting for a shot. Dusk = the game's MatchdayDusk preset; Golden = the Day preset with a low warm sun; Night = dusk with the sun dimmed to a cold moon.
        /// Only the sun and the ambient are touched (RenderSettings), the game's own post-processing volume stays as it is.</summary>
        static void Lit(Light mode)
        {
            var lm = CityLightingManager.Instance;
            if (lm) lm.Apply(mode == Light.Golden ? CityLightingPresetId.Day : CityLightingPresetId.MatchdayDusk);
            var sun = RenderSettings.sun; if (!sun) return;
            if (mode == Light.Golden) { sun.transform.rotation = Quaternion.Euler(13f, 238f, 0f); sun.color = new Color(1f, .74f, .45f); sun.intensity = Mathf.Max(sun.intensity, 1.25f); }
            else if (mode == Light.Dusk) { sun.transform.rotation = Quaternion.Euler(17f, 232f, 0f); sun.color = new Color(1f, .68f, .42f); sun.intensity = Mathf.Max(sun.intensity, 1.15f); RenderSettings.ambientLight *= .8f; }   // key-art look: low warm sun, deeper blue shade
            else if (mode == Light.Night) { sun.transform.rotation = Quaternion.Euler(48f, 200f, 0f); sun.color = new Color(.42f, .52f, .9f); sun.intensity = .35f; RenderSettings.ambientLight *= .55f; }
        }
        static void Dusk() => Lit(Light.Dusk);

        static IEnumerator Shot(string name, Vector3 focus, float dist, float pitchDelta, float yawDelta, bool hooligan, bool police)
        {
            var rig = CityCameraRig.Instance;
            if (rig) { rig.FocusOn(focus, true); rig.SetDistance(dist, true); }
            yield return 2.5f;   // streaming, culling, LODs and crowds settle around the new view
            try
            {
                var pixels = Render(rig, focus, dist, pitchDelta, yawDelta);
                if (pixels == null) { P("FAIL " + name + ": no camera"); yield break; }
                if (hooligan) Save(pixels, "Hooligan", name);
                if (police) Save(pixels, "Police", name);
                P("shot " + name);
                if (name.EndsWith("_Dusk") && !diagDone) { diagDone = true; FoliageDiag(rig, focus, dist, pitchDelta, yawDelta); }
            }
            catch (Exception e) { P("FAIL " + name + ": " + e.Message); }
        }

        static bool diagDone;

        /// <summary>25 Dec foliage diagnosis (files in Artifacts/.../LoadingArt/diag_*.png, not in Resources): which shader/material the trees use, and the same view with
        /// (a) every point/spot light off, (b) shadows off, (c) no 2x supersample. Whichever frame has green trees names the cause.</summary>
        static void FoliageDiag(CityCameraRig rig, Vector3 focus, float dist, float pitchDelta, float yawDelta)
        {
            try
            {
                var mats = new Dictionary<string, int>();
                foreach (var r in UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
                {
                    if (!r.sharedMaterial) continue;
                    var n = r.gameObject.name.ToLowerInvariant();
                    if (!(n.Contains("tree") || n.Contains("foliage") || n.Contains("crown") || n.Contains("hedge") || r.sharedMaterial.name.Contains("Foliage"))) continue;
                    string k = r.gameObject.name + " | " + r.sharedMaterial.name + " | " + (r.sharedMaterial.shader ? r.sharedMaterial.shader.name : "null") + " | kw " + string.Join(",", r.sharedMaterial.shaderKeywords);
                    mats[k] = mats.TryGetValue(k, out var c) ? c + 1 : 1;
                }
                foreach (var kv in mats.OrderByDescending(k => k.Value).Take(12)) P("diag tree-renderer x" + kv.Value + " " + kv.Key);
                var lights = UnityEngine.Object.FindObjectsByType<UnityEngine.Light>(FindObjectsSortMode.None).Where(l => l.enabled && l.type != LightType.Directional).ToList();
                P("diag non-directional lights: " + lights.Count);
                SaveDiag("diag_normal", Render(rig, focus, dist, pitchDelta, yawDelta));
                foreach (var fm in new[] { 1, 2, 3, 4 }) { Shader.SetGlobalFloat("_HCFoliageDebug", fm); SaveDiag("diag_fdbg" + fm, Render(rig, focus, dist, pitchDelta, yawDelta)); }   // perf-lane foliage-debug views at the same camera
                Shader.SetGlobalFloat("_HCFoliageDebug", 0);
                foreach (var l in lights) l.enabled = false;
                SaveDiag("diag_nolights", Render(rig, focus, dist, pitchDelta, yawDelta));
                foreach (var l in lights) l.enabled = true;
                var sun = RenderSettings.sun; var sh = sun ? sun.shadows : LightShadows.None; if (sun) sun.shadows = LightShadows.None;
                SaveDiag("diag_noshadows", Render(rig, focus, dist, pitchDelta, yawDelta));
                if (sun) sun.shadows = sh;
                try { HooliganManager.NewCity.EditorTools.NewCityFoliageDiag.Run("foliage-mesh"); P("diag foliage-mesh report written (Artifacts/NewCity/foliage-mesh.txt)"); } catch (Exception e) { P("diag foliage-mesh failed: " + e.Message); }
                {   // perf-lane: are the crowns static-batched? render fresh (never batched) copies instead of the scene renderers
                    var crowns = UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None).Where(r => r && r.enabled && r.sharedMaterial && r.sharedMaterial.shader && r.sharedMaterial.shader.name.Contains("Foli")).ToList();
                    P("diag crown renderers " + crowns.Count + ", static-batched " + crowns.Count(r => r.isPartOfStaticBatch) + ", isStatic " + crowns.Count(r => r.gameObject.isStatic));
                    var clones = new List<GameObject>();
                    foreach (var r in crowns) { var c = UnityEngine.Object.Instantiate(r.gameObject); c.transform.SetPositionAndRotation(r.transform.position, r.transform.rotation); c.transform.localScale = r.transform.lossyScale; c.isStatic = false; foreach (var cr in c.GetComponentsInChildren<Renderer>()) cr.enabled = true; clones.Add(c); r.enabled = false; }
                    SaveDiag("diag_unbatched_normal", Render(rig, focus, dist, pitchDelta, yawDelta));
                    Shader.SetGlobalFloat("_HCFoliageDebug", 2); SaveDiag("diag_unbatched_fdbg2", Render(rig, focus, dist, pitchDelta, yawDelta)); Shader.SetGlobalFloat("_HCFoliageDebug", 0);
                    foreach (var c in clones) UnityEngine.Object.Destroy(c);
                    foreach (var r in crowns) r.enabled = true;
                }
                try { NewCityRenderReport.Run(); P("diag render-report written; QualityTierOverride pref=" + PlayerPrefs.GetInt("QualityTierOverride", -999) + " MobileQualityTier.Current=" + MobileQualityTier.Current + " QualitySettings level=" + QualitySettings.GetQualityLevel() + " (" + QualitySettings.names[QualitySettings.GetQualityLevel()] + ")"); } catch (Exception e) { P("diag render-report failed: " + e.Message); }
                try
                {   // neck close-up: a crew member ~2 m from the camera, lit
                    var ag = UnityEngine.Object.FindObjectsByType<AgentController>(FindObjectsSortMode.None).Where(a => a && a.gameObject.activeInHierarchy).OrderBy(a => (a.transform.position - focus).sqrMagnitude).FirstOrDefault();
                    if (ag)
                    {
                        var an = ag.GetComponentInChildren<Animator>(); var head = an && an.isHuman ? an.GetBoneTransform(HumanBodyBones.Head) : null;
                        var hp = head ? head.position : ag.transform.position + Vector3.up * 1.6f;
                        float yaw = ag.transform.eulerAngles.y + 180f + 25f; float d = 2f;
                        float pd = 4f - (rig ? rig.PitchFor(d) : 37f); float yd = yaw - (rig ? rig.Yaw : 45f);
                        SaveDiag("diag_neck", Render(rig, hp + Vector3.down * 0.12f, d, pd, yd));
                        P("diag neck close-up of " + ag.name);
                    }
                    else P("diag neck: no agent found");
                }
                catch (Exception e) { P("diag neck failed: " + e.Message); }
                P("diag frames written");
            }
            catch (Exception e) { P("diag failed: " + e.Message); }
        }

        static void SaveDiag(string name, Color32[] px)
        {
            if (px == null) return;
            var tex = new Texture2D(W, H, TextureFormat.RGBA32, false); tex.SetPixels32(px); tex.Apply(false);
            File.WriteAllBytes(LogDir + name + ".png", tex.EncodeToPNG()); UnityEngine.Object.DestroyImmediate(tex);
        }

        /// <summary>
        /// 25 Dec: the game's own render, nothing painted on top. A copy of the game camera (same URP asset, volume, post-processing, shadows) renders 2x
        /// supersampled (3840x2160, 4x MSAA) with the UI layer culled, then a bilinear blit halves it to exactly 1920x1080. No CPU grade, no posterize,
        /// no tint: the earlier painterly + team grade made the foliage purple/red.
        /// </summary>
        static Color32[] Render(CityCameraRig rig, Vector3 focus, float dist, float pitchDelta, float yawDelta)
        {
            var main = rig && rig.Camera ? rig.Camera : Camera.main; if (!main) return null;
            var go = new GameObject("LoadingArt Camera");
            var big = RenderTexture.GetTemporary(new RenderTextureDescriptor(W * 2, H * 2, RenderTextureFormat.ARGB32, 24) { msaaSamples = 4, sRGB = true });
            var small = RenderTexture.GetTemporary(new RenderTextureDescriptor(W, H, RenderTextureFormat.ARGB32, 0) { sRGB = true });
            try
            {
                var cam = go.AddComponent<Camera>(); cam.CopyFrom(main);
                int ui = LayerMask.NameToLayer("UI"); if (ui >= 0) cam.cullingMask &= ~(1 << ui);
                var srcData = main.GetUniversalAdditionalCameraData(); var data = cam.GetUniversalAdditionalCameraData();
                EditorUtility.CopySerialized(srcData, data); data.cameraStack?.Clear(); data.renderType = CameraRenderType.Base;   // every URP camera setting of the game camera (renderer, post-processing, HDR, dithering, stop-NaN, volume mask), not just a few
                data.renderPostProcessing = true; data.stopNaN = true;
                data.renderShadows = true;
                data.volumeLayerMask = srcData.volumeLayerMask; data.volumeTrigger = srcData.volumeTrigger ? srcData.volumeTrigger : main.transform;
                data.antialiasing = AntialiasingMode.None;   // the 2x supersample + MSAA does the smoothing
                float pitch = (rig ? rig.PitchFor(dist) : 37f) + pitchDelta, yaw = (rig ? rig.Yaw : 45f) + yawDelta;
                var rot = Quaternion.Euler(pitch, yaw, 0f);
                cam.transform.SetPositionAndRotation(focus - rot * Vector3.forward * dist, rot);
                cam.aspect = (float)W / H; cam.targetTexture = big;
                var request = new RenderPipeline.StandardRequest { destination = big };
                if (RenderPipeline.SupportsRenderRequest(cam, request)) RenderPipeline.SubmitRenderRequest(cam, request); else cam.Render();
                Graphics.Blit(big, small);
                var prev = RenderTexture.active; RenderTexture.active = small;
                var tex = new Texture2D(W, H, TextureFormat.RGBA32, false);
                tex.ReadPixels(new Rect(0, 0, W, H), 0, 0); tex.Apply(false);
                RenderTexture.active = prev; cam.targetTexture = null;
                var px = tex.GetPixels32(); UnityEngine.Object.DestroyImmediate(tex);
                return px;
            }
            finally { RenderTexture.ReleaseTemporary(big); RenderTexture.ReleaseTemporary(small); UnityEngine.Object.DestroyImmediate(go); }
        }

        static void Save(Color32[] px, string team, string name)
        {
            foreach (var old in new[] { ArtDir + team + "/" + name + ".jpg", ArtDir + team + "/" + name + ".jpg.meta" }) try { if (File.Exists(old)) File.Delete(old); } catch { }   // an older jpg of the same name would shadow the new png in Resources
            for (int i = 0; i < px.Length; i++) px[i].a = 255;
            var tex = new Texture2D(W, H, TextureFormat.RGBA32, false);
            tex.SetPixels32(px); tex.Apply(false);
            Directory.CreateDirectory(ArtDir + team);
            File.WriteAllBytes(ArtDir + team + "/" + name + ".png", tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
        }
    }

    /// <summary>Import rules for Resources/LoadingArt: ASTC 6x6 on Android/iOS, max 2048, no Read/Write, no mips, sRGB, no NPOT scaling.</summary>
    public sealed class LoadingArtImport : AssetPostprocessor
    {
        /// <summary>Images dropped into Resources/LoadingArt by any lane are listed in manifest.txt automatically.</summary>
        static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] movedFrom)
        {
            bool Art(string p) => p.Replace('\\', '/').StartsWith(Wp15LoadingArtCapture.ArtDir) && p.EndsWith(".png", StringComparison.OrdinalIgnoreCase);
            if (imported.Any(Art) || deleted.Any(Art) || moved.Any(Art) || movedFrom.Any(Art))
            {
                Wp15LoadingArtCapture.WriteManifest();
                AssetDatabase.ImportAsset(Wp15LoadingArtCapture.ArtDir + "manifest.txt");
            }
        }

        void OnPreprocessTexture()
        {
            if (!assetPath.Replace('\\', '/').Contains("/Resources/LoadingArt/")) return;
            var ti = (TextureImporter)assetImporter;
            ti.textureType = TextureImporterType.Default; ti.sRGBTexture = true; ti.alphaSource = TextureImporterAlphaSource.None;
            ti.mipmapEnabled = false; ti.isReadable = false; ti.npotScale = TextureImporterNPOTScale.None;
            ti.wrapMode = TextureWrapMode.Clamp; ti.filterMode = FilterMode.Bilinear;
            ti.maxTextureSize = 2048; ti.textureCompression = TextureImporterCompression.Compressed;
            foreach (var platform in new[] { "Android", "iPhone" })
                ti.SetPlatformTextureSettings(new TextureImporterPlatformSettings { name = platform, overridden = true, maxTextureSize = 2048, format = TextureImporterFormat.ASTC_6x6, textureCompression = TextureImporterCompression.Compressed });
        }
    }
}
#endif
