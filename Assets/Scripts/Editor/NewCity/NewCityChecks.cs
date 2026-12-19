#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HooliganManager.NewCity;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace HooliganManager.NewCity.EditorTools
{
    /// <summary>
    /// Play-mode PASS/FAIL report for WP1/WP2 (bridge command "checks"): opens NewCity_Persistent,
    /// loads A1..A4 one at a time and proves one area at a time, every design CityPoint present with
    /// the right type, points and crowd routes on the NavMesh, key pairs reachable, camera values and
    /// clamping, real Input System pan/zoom (mouse and touch), quality tiers and lighting presets.
    /// Captures the reference camera view and an overview per area into Artifacts/NewCity/Captures.
    /// </summary>
    [InitializeOnLoad]
    public static class NewCityChecks
    {
        public const string ReportPath = "Artifacts/NewCity/newcity-checks.txt";
        public const string Captures = "Artifacts/NewCity/Captures/";
        static readonly NewCityPlayRunner runner;
        static readonly List<string> body = new List<string>();
        static int passed, failed, maxAreasSeen;

        static NewCityChecks() { runner = new NewCityPlayRunner("HM.NewCityChecks", Run, Finish); }

        public static void Begin()
        {
            Directory.CreateDirectory(Captures);
            File.WriteAllText(ReportPath, "RUNNING " + DateTime.Now.ToString("s"));
            runner.Begin();
        }

        static void Check(bool ok, string what, string detail = null)
        {
            if (ok) passed++; else failed++;
            body.Add((ok ? "PASS " : "FAIL ") + what + (string.IsNullOrEmpty(detail) ? "" : "  [" + detail + "]"));
        }

        static void Info(string text) => body.Add("     " + text);
        static float SegmentDistanceXZ(Vector3 p, Vector3 a, Vector3 b)
        {
            var ab = new Vector2(b.x - a.x, b.z - a.z); var ap = new Vector2(p.x - a.x, p.z - a.z);
            float t = ab.sqrMagnitude < 1e-6f ? 0 : Mathf.Clamp01(Vector2.Dot(ap, ab) / ab.sqrMagnitude);
            return (ap - ab * t).magnitude;
        }

        const string InputBehaviourKey = "HM.NewCityChecks.inputBehaviour";

        static void Finish(string error)
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            int savedBehaviour = SessionState.GetInt(InputBehaviourKey, -1);
            if (savedBehaviour >= 0)
            {
                InputSystem.settings.editorInputBehaviorInPlayMode = (InputSettings.EditorInputBehaviorInPlayMode)savedBehaviour;
                SessionState.EraseInt(InputBehaviourKey);
            }
            CityCameraRig.Diagnostics = false;
            if (error != null) { failed++; body.Add("FAIL runner error: " + error); }
            var head = new List<string>
            {
                $"NEW CITY CHECKS {(failed == 0 ? "PASS" : "FAIL")}  ({passed} passed, {failed} failed)  {DateTime.Now:yyyy-MM-dd HH:mm:ss}",
                "Editor Play mode, Unity " + Application.unityVersion + ", start scene " + NewCityBuilder.PersistentPath + ". Editor evidence only, no device claim. No save data read or written.",
                ""
            };
            File.WriteAllLines(ReportPath, head.Concat(body));
        }

        static void OnSceneLoaded(Scene s, LoadSceneMode m) => maxAreasSeen = Mathf.Max(maxAreasSeen, AreaLoader.LoadedAreaSceneCount());

        static IEnumerator Run()
        {
            body.Clear(); passed = failed = 0; maxAreasSeen = 0;
            SceneManager.sceneLoaded += OnSceneLoaded;
            foreach (var old in Directory.GetFiles(Captures, "*.png").Where(p => !Path.GetFileName(p).Contains("_dressed_") && !Path.GetFileName(p).StartsWith("WP9"))) File.Delete(old);   // keep the WP7/WP8 dressed and WP9 playtest captures

            // ---------------------------------------------------------------- boot
            yield return NewCityPlayRunner.Until(() => AreaLoader.Instance && !AreaLoader.Instance.IsLoading && AreaLoader.Instance.LoadsCompleted > 0, 90f);   // the first area load right after a reimport can take longer than 30 s
            var loader = AreaLoader.Instance;
            var rig = CityCameraRig.Instance;
            var lighting = CityLightingManager.Instance;
            var tiers = CityQualityTiers.Instance;
            var fader = UnityEngine.Object.FindFirstObjectByType<ScreenFader>();
            body.Add("== Persistent scene");
            Check(loader && rig && lighting && tiers && fader && NewCityHud.Instance && UnityEngine.EventSystems.EventSystem.current,
                "Persistent scene has loader, camera rig, lighting manager, quality tiers, fader, HUD hook, event system");
            if (!loader || !rig) yield break;
            Check(loader.CurrentId == CityAreaId.A1_MarketStreet && loader.CurrentArea, "Bootstrap loads the start area A1 Market Street", "loaded " + loader.CurrentId + " in " + loader.LastLoadSeconds.ToString("0.00") + " s");
            Check(tiers.Applied && QualitySettings.renderPipeline == tiers.AssetFor(tiers.Current), "A quality tier is applied at start", tiers.Current + " -> " + (QualitySettings.renderPipeline ? QualitySettings.renderPipeline.name : "null"));
            Check(lighting.Current && lighting.Current.id == CityLightingPresetId.MatchdayDusk, "Matchday Dusk (original evening, 19 Dec) is the default lighting at start");
            Check(rig.Camera && Mathf.Approximately(rig.Camera.fieldOfView, CityCameraRig.Design.Fov) && Mathf.Approximately(rig.Yaw, 45f), $"Reference camera: vertical FOV {CityCameraRig.Design.Fov:0}, yaw 45",
                $"fov {rig.Camera?.fieldOfView:0.0} yaw {rig.Yaw:0.0}");

            // ---------------------------------------------------------------- each area
            var previous = CityAreaId.None;
            foreach (var id in NewCityBuilder.GreyboxAreas)
            {
                var entry = CityAreaCatalog.Get(id);
                body.Add("");
                body.Add("== " + entry.Code + " " + entry.DisplayName);
                if (loader.CurrentId != id)
                {
                    loader.Load(id);
                    yield return NewCityPlayRunner.Until(() => !loader.IsLoading && loader.CurrentId == id, 40f);
                }
                yield return .2f;
                var area = loader.CurrentArea;
                Check(loader.CurrentId == id && area && area.Id == id && loader.LastError == null, "Area loads through AreaLoader", $"{loader.LastLoadSeconds:0.00} s incl. 2x fade; error={loader.LastError ?? "none"}");
                if (!area) continue;
                int loadedAreas = AreaLoader.LoadedAreaSceneCount();
                Check(loadedAreas == 1 && SceneManager.GetSceneByName(entry.Scene).isLoaded, "Exactly one area scene loaded", "area scenes loaded = " + loadedAreas);
                if (previous != CityAreaId.None)
                {
                    var prevEntry = CityAreaCatalog.Get(previous);
                    Check(!SceneManager.GetSceneByName(prevEntry.Scene).isLoaded, "Previous area " + prevEntry.Code + " unloaded");
                    Check(!CityPointRegistry.All.Any(p => p && p.Id.StartsWith(prevEntry.Code + ".")), "Registry holds no points of " + prevEntry.Code);
                }
                Check(SceneManager.GetActiveScene().name == entry.Scene, "Area scene is the active scene");
                {   // WP9b: trees and street props stay off the carriageway (written by the builder before the cell merge)
                    string rc = $"Artifacts/NewCity/road-clear-{entry.Code}.txt";
                    var lines = System.IO.File.Exists(rc) ? System.IO.File.ReadAllLines(rc) : new string[0];
                    Check(lines.Length > 0 && lines[0].EndsWith(" still 0"), "No trees or street props on the road", lines.Length > 0 ? string.Join("; ", lines.Take(6)) : "no road-clear report: rebuild the area");
                }
                if (id == CityAreaId.A4_RailwayStationYard)
                {   // WP9b: nobody walks along the rails; Platform 2 still reaches the level crossing
                    var bedPoints = new[] { new Vector3(0, 0, 33), new Vector3(-40, 0, 52), new Vector3(30, 0, 36), new Vector3(100, 0, 40) };
                    int onBed = bedPoints.Count(p => NavMesh.SamplePosition(p, out var h, .5f, NavMesh.AllAreas));
                    var path = new NavMeshPath();
                    bool p2 = NavMesh.SamplePosition(new Vector3(0, .3f, 44.5f), out var s2, 1f, NavMesh.AllAreas) && NavMesh.SamplePosition(new Vector3(70, 0, 40), out var sx, 1f, NavMesh.AllAreas)
                        && NavMesh.CalculatePath(s2.position, sx.position, NavMesh.AllAreas, path) && path.status == NavMeshPathStatus.PathComplete;
                    Check(onBed == 0, "Track bed not walkable (A4)", onBed + "/" + bedPoints.Length + " sample points on the NavMesh");
                    Check(p2, "Platform 2 reaches the level crossing (A4)", path.status.ToString());
                }
                if (id == CityAreaId.A1_MarketStreet)
                {   // WP9b Firm Yard: pads clear of buildings and walls, reachable from Victoria Street through Gate 1
                    var gateOut = new Vector3(-13, 0, -51); int clearPads = 0, reachPads = 0; var padNotes = new List<string>();
                    foreach (var r in NewCityLayouts.FirmYardPads)
                    {
                        var hits = Physics.OverlapBox(new Vector3(r.center.x, 1.8f, r.center.y), new Vector3(r.width * .5f - .4f, 1.2f, r.height * .5f - .4f), Quaternion.identity, ~0, QueryTriggerInteraction.Ignore);
                        if (hits.Length == 0) clearPads++; else padNotes.Add($"pad {r.center}: {hits[0].name}");
                        var path = new NavMeshPath();
                        bool ok = NavMesh.SamplePosition(gateOut, out var a, 3f, NavMesh.AllAreas) && NavMesh.SamplePosition(new Vector3(r.center.x, 0, r.center.y), out var b, 2f, NavMesh.AllAreas)
                            && NavMesh.CalculatePath(a.position, b.position, NavMesh.AllAreas, path) && path.status == NavMeshPathStatus.PathComplete;
                        if (ok) reachPads++; else padNotes.Add($"pad {r.center} unreachable");
                    }
                    Check(clearPads == NewCityLayouts.FirmYardPads.Length, "Firm Yard pads clear of buildings and walls", string.Join("; ", padNotes));
                    Check(reachPads == NewCityLayouts.FirmYardPads.Length, "Firm Yard pads reachable from Victoria Street via Gate 1", reachPads + "/" + NewCityLayouts.FirmYardPads.Length);
                }
                Check(fader && fader.Alpha < .01f, "Fade-in finished", "alpha " + (fader ? fader.Alpha : -1).ToString("0.00"));

                // Points
                var specs = CityPointIds.Expected(id);
                int okPoints = 0; var problems = new List<string>();
                var ground = area.GroundRect;
                foreach (var spec in specs)
                {
                    var p = CityPointRegistry.Get(spec.Id);
                    if (!p) { problems.Add("missing " + spec.Id); continue; }
                    if (p.Type != spec.Type) { problems.Add($"{spec.Id} type {p.Type} != {spec.Type}"); continue; }
                    if (p.gameObject.scene.name != entry.Scene) { problems.Add(spec.Id + " in scene " + p.gameObject.scene.name); continue; }
                    if (p.Type == CityPointType.CrowdRoute)
                    {
                        var sc = p.Spline;
                        if (!sc || sc.Spline.Count < 2) { problems.Add(spec.Id + " has no spline"); continue; }
                        float len = sc.CalculateLength(); int samples = Mathf.Max(6, Mathf.CeilToInt(len / 2f)); int off = 0; float worst = 0;
                        for (int i = 0; i <= samples; i++)
                        {
                            var w = (Vector3)sc.EvaluatePosition((float)i / samples);
                            if (!ground.Contains(new Vector2(w.x, w.z))) { off++; continue; }
                            float d = NavMesh.SamplePosition(w, out var hit, 3f, NavMesh.AllAreas) ? Horizontal(w, hit.position) : 99f;
                            worst = Mathf.Max(worst, d); if (d > 2f) off++;   // WP9b: props and parked cars are carved now; routes brush past them
                        }
                        Info($"{spec.Id}: {sc.Spline.Count} knots, {len:0} m, {samples + 1} samples, worst {worst:0.00} m from NavMesh");
                        if (off > 0) { problems.Add($"{spec.Id} {off} samples off the NavMesh/area"); continue; }
                    }
                    else
                    {
                        if (!ground.Contains(new Vector2(p.Position.x, p.Position.z))) { problems.Add(spec.Id + " outside area ground"); continue; }
                        float d = NavMesh.SamplePosition(p.Position, out var hit, 4f, NavMesh.AllAreas) ? Horizontal(p.Position, hit.position) : 99f;
                        if (d > (spec.Id.Contains("PoliceBay") ? 3.8f : 2.5f)) { problems.Add($"{spec.Id} {d:0.0} m from NavMesh"); continue; }   // a bay holds a carved parked van
                    }
                    okPoints++;
                }
                Check(okPoints == specs.Count, $"All {specs.Count} design CityPoints present, typed, inside the area and on the NavMesh", problems.Count == 0 ? null : string.Join("; ", problems));
                var extra = area.Points().Where(p => !specs.Any(s => s.Id == p.Id)).Select(p => p.Id).ToList();
                if (extra.Count > 0) Info("Extra points not in the design list: " + string.Join(", ", extra));
                Check(CityPointRegistry.Duplicates.Count == 0, "No duplicate point ids", string.Join(", ", CityPointRegistry.Duplicates));
                foreach (var t in new[] { CityPointType.Corner, CityPointType.Gate, CityPointType.SpawnLane, CityPointType.PoliceBay, CityPointType.CrowdRoute })
                {
                    var list = CityPointRegistry.OfType(t);
                    if (list.Count > 0) Info($"{t}: {string.Join(", ", list.Select(p => p.Id))}");
                }

                // NavMesh reachability
                var tri = NavMesh.CalculateTriangulation();
                Check(tri.indices.Length > 0, "Baked NavMesh loaded with the area", $"{tri.vertices.Length} verts, {tri.indices.Length / 3} tris");
                int reachOk = 0; var reachBad = new List<string>(); var pairs = CityPointIds.ReachablePairs(id);
                foreach (var (from, to) in pairs)
                {
                    var a = CityPointRegistry.Get(from); var b = CityPointRegistry.Get(to);
                    if (!a || !b) { reachBad.Add($"{from}->{to} missing point"); continue; }
                    if (!NavMesh.SamplePosition(a.Position, out var ha, 4f, NavMesh.AllAreas) || !NavMesh.SamplePosition(b.Position, out var hb, 4f, NavMesh.AllAreas))
                    { reachBad.Add($"{from}->{to} not on NavMesh"); continue; }
                    var path = new NavMeshPath();
                    bool found = NavMesh.CalculatePath(ha.position, hb.position, NavMesh.AllAreas, path);
                    float length = 0; for (int i = 1; i < path.corners.Length; i++) length += Vector3.Distance(path.corners[i - 1], path.corners[i]);
                    if (!found || path.status != NavMeshPathStatus.PathComplete) { reachBad.Add($"{from}->{to} {path.status}"); continue; }
                    Info($"path {from} -> {to}: {length:0} m, {path.corners.Length} corners");
                    reachOk++;
                }
                Check(reachOk == pairs.Count, $"NavMesh reachable between {pairs.Count} key point pairs", reachBad.Count == 0 ? null : string.Join("; ", reachBad));

                // WP9b strict navigation (a): no NavMesh inside a building, wall, fence, prop or parked car
                if ((int)id <= (int)CityAreaId.A4_RailwayStationYard)
                {
                    var solids = NavIntegrity.Solids(area.transform);
                    int inside = NavIntegrity.NavMeshInside(solids, out int navSamples, out string worstSolids);
                    Check(inside == 0, $"No NavMesh inside any building, wall or blocker ({solids.Count} solids)",
                        $"{inside}/{navSamples} footprint samples on the NavMesh" + (worstSolids == null ? "" : ": " + (worstSolids.Length > 300 ? worstSolids.Substring(0, 300) + "..." : worstSolids)));
                    if (id == CityAreaId.A1_MarketStreet)
                    {
                        // (c) the Firm Yard is reached only through Gate 1 (Victoria Street) or Gate 2 (Market Street);
                        // the HQ back door opens from the HQ itself, which is solid to agents.
                        var gates = new[] { new Vector3(-13f, 0, -49f), new Vector3(-4f, 0, -31f) };
                        var inYard = new Vector3(-24f, 0, -28f);
                        var outside = new[] { new Vector3(12, 0, -40), new Vector3(-30, 0, -60), new Vector3(-30, 0, -12), new Vector3(-68, 0, -35), new Vector3(12, 0, -15) };
                        int viaGate = 0; var yardBad = new List<string>();
                        foreach (var o in outside)
                        {
                            if (!NavMesh.SamplePosition(o, out var ho, 6f, NavMesh.AllAreas) || !NavMesh.SamplePosition(inYard, out var hy, 4f, NavMesh.AllAreas)) { yardBad.Add(o + " off NavMesh"); continue; }
                            var path = new NavMeshPath();
                            if (!NavMesh.CalculatePath(ho.position, hy.position, NavMesh.AllAreas, path) || path.status != NavMeshPathStatus.PathComplete) { yardBad.Add(o + " " + path.status); continue; }
                            float best = float.MaxValue; string through = null;
                            for (int i = 1; i < path.corners.Length; i++)
                            {
                                foreach (var gp in gates) best = Mathf.Min(best, SegmentDistanceXZ(gp, path.corners[i - 1], path.corners[i]));
                                for (float t = 0; t <= 1f && through == null; t += .05f)
                                    through = NavIntegrity.Inside(solids, Vector3.Lerp(path.corners[i - 1], path.corners[i], t), .05f);
                            }
                            if (best < 4f && through == null) viaGate++; else yardBad.Add($"{o}: nearest gate {best:0.0} m{(through != null ? ", crosses " + through : "")}");
                        }
                        Check(viaGate == outside.Length, "Firm Yard reachable only via Gate 1 / Gate 2 (A1)", $"{viaGate}/{outside.Length} approaches through a gate" + (yardBad.Count == 0 ? "" : "; " + string.Join("; ", yardBad)));
                    }
                }

                // Camera
                var rect = area.CameraRect;
                Check(rig.Bounds == rect, "Camera clamped to the area camera rect", $"x {rect.xMin:0}..{rect.xMax:0}, z {rect.yMin:0}..{rect.yMax:0}");
                Check(Mathf.Abs(rig.Distance - rig.DefaultDistance) < .01f && Mathf.Abs(rig.Pitch - CityCameraRig.Design.Pitch.y) < .01f, $"Camera arrives at default zoom: {CityCameraRig.Design.Default:0} m, pitch {CityCameraRig.Design.Pitch.y:0}", $"{rig.Distance:0.0} m, pitch {rig.Pitch:0.0}, height {rig.Camera.transform.position.y:0.0} m");
                Check(Horizontal(rig.Focus, rig.Clamp(area.CameraStart)) < .05f, "Camera starts on the area camera start point", $"focus ({rig.Focus.x:0.0},{rig.Focus.z:0.0})");
                Capture(rig.Camera, entry.Code + "_reference_1672x941.png");
                Capture(rig.Camera, entry.Code + "_reference_2400x1080.png", 2400, 1080);
                NewCityPlayRunner.CaptureOverview(ground, Captures + entry.Code + "_overview.png", 1600);
                rig.SetDistance(rig.MaxZoom, true); rig.FocusOn(new Vector3(9999, 0, -9999), true);
                { var v = area.ViewRect; bool inside = true; for (int ci = 0; ci < 4; ci++) { var ray = rig.Camera.ViewportPointToRay(new Vector3(ci & 1, (ci >> 1) & 1, 0)); var hp = ray.direction.y < -1e-3f ? ray.GetPoint(-ray.origin.y / ray.direction.y) : ray.origin + ray.direction * 5000f; inside &= hp.x >= v.xMin - .5f && hp.x <= v.xMax + .5f && hp.z >= v.yMin - .5f && hp.z <= v.yMax + .5f; }
                  Check(inside, "Camera panned past the area corner keeps the whole frame inside ground + backdrop ring (19 Dec)", $"focus ({rig.Focus.x:0.0},{rig.Focus.z:0.0}), view {v}"); }
                rig.ResetZoom(); rig.FocusOn(area.CameraStart, true);
                if (id == CityAreaId.A2_StadiumQuarter)
                {
                    rig.SetDistance(10, true); float near = rig.Distance, nearPitch = rig.Pitch;
                    Capture(rig.Camera, "A2_zoom_min.png");
                    rig.SetDistance(500, true); float far = rig.Distance, farPitch = rig.Pitch;
                    Capture(rig.Camera, "A2_zoom_max.png");
                    rig.ResetZoom();
                    Check(Mathf.Approximately(near, CityCameraRig.Design.Min) && Mathf.Approximately(far, rig.MaxZoom) && far <= CityCameraRig.Design.Max && Mathf.Approximately(nearPitch, CityCameraRig.Design.Pitch.x) && Mathf.Approximately(farPitch, rig.PitchFor(far)),
                        $"Zoom range {CityCameraRig.Design.Min:0} m to the area max {rig.MaxZoom:0} m (ceiling {CityCameraRig.Design.Max:0}) with pitch {CityCameraRig.Design.Pitch.x:0}-{CityCameraRig.Design.Pitch.z:0}", $"near {near:0} m / {nearPitch:0.0} deg, far {far:0} m / {farPitch:0.0} deg");
                    lighting.Apply(CityLightingPresetId.MatchdayDusk);
                    yield return null;
                    Capture(rig.Camera, "A2_reference_dusk_1672x941.png");
                    lighting.Apply(CityLightingPresetId.MatchdayDusk);   // back to the default (original evening)
                }
                Info($"renderers {UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None).Count(r => r.gameObject.scene.name == entry.Scene)}, buildings {area.transform.Find("Buildings")?.childCount}");
                previous = id;
            }

            // ---------------------------------------------------------------- queue / one at a time
            body.Add("");
            body.Add("== Loader behaviour");
            loader.Load(CityAreaId.A1_MarketStreet);
            loader.Load(CityAreaId.A3_CivicSquare);
            yield return NewCityPlayRunner.Until(() => !loader.IsLoading && loader.CurrentId == CityAreaId.A3_CivicSquare, 60f);
            yield return .3f;
            Check(loader.CurrentId == CityAreaId.A3_CivicSquare && AreaLoader.LoadedAreaSceneCount() == 1, "Request during a load is queued; last request wins; still one area", "current " + loader.CurrentId);
            Check(maxAreasSeen <= 1, "Never more than one area scene loaded at any scene-load event", "max seen " + maxAreasSeen);

            // ---------------------------------------------------------------- tiers and presets
            body.Add("");
            body.Add("== Quality tiers and lighting presets");
            tiers.Apply(CityQualityTier.Medium);
            yield return null;
            var med = tiers.AssetFor(CityQualityTier.Medium);
            Check(QualitySettings.renderPipeline == med && lighting.Sun.shadows == LightShadows.None && !lighting.VignetteActive,
                "Medium tier: Medium URP asset, no realtime sun shadow, no vignette", $"{med?.name}: scale {med?.renderScale:0.00}, MSAA {med?.msaaSampleCount}, shadows {med?.supportsMainLightShadows}");
            Capture(rig.Camera, "A3_medium_tier.png");
            tiers.Apply(CityQualityTier.High);
            yield return null;
            var high = tiers.AssetFor(CityQualityTier.High);
            Check(QualitySettings.renderPipeline == high && lighting.Sun.shadows != LightShadows.None && lighting.VignetteActive,
                "High tier: High URP asset, soft sun shadow, vignette", $"{high?.name}: scale {high?.renderScale:0.00}, MSAA {high?.msaaSampleCount}, shadow dist {high?.shadowDistance:0}, cascades {high?.shadowCascadeCount}");
            var dusk = lighting.Find(CityLightingPresetId.MatchdayDusk);
            lighting.Apply(CityLightingPresetId.MatchdayDusk);
            yield return null;
            Check(lighting.Current == dusk && RenderSettings.fogColor == dusk.fogColor && Mathf.Approximately(lighting.Sun.intensity, dusk.sunIntensity) && lighting.GlobalVolume.profile && lighting.GlobalVolume.sharedProfile == dusk.volume,
                "Matchday Dusk preset switches sun, ambient, fog and post volume");
            lighting.Apply(CityLightingPresetId.Day);
            yield return null;
            Check(lighting.Current.id == CityLightingPresetId.Day && RenderSettings.ambientMode == UnityEngine.Rendering.AmbientMode.Trilight, "Day preset restores");
            lighting.Apply(CityLightingPresetId.MatchdayDusk);   // back to the default (original evening)

            // ---------------------------------------------------------------- input
            body.Add("");
            body.Add("== Camera input (Input System events)");
            CityCameraRig.Diagnostics = true;
            var settings = InputSystem.settings; var behaviour = settings.editorInputBehaviorInPlayMode;
            SessionState.SetInt(InputBehaviourKey, (int)behaviour);   // restored by Finish even after an interrupted run
            settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            try
            {
                var it = InputChecks(rig);
                while (it.MoveNext()) yield return it.Current;
            }
            finally { settings.editorInputBehaviorInPlayMode = behaviour; CityCameraRig.Diagnostics = false; }

            // ---------------------------------------------------------------- persistence of project settings
            body.Add("");
            body.Add("== Summary");
            Info("Captures: " + string.Join(", ", Directory.GetFiles(Captures, "*.png").Select(Path.GetFileName)));
        }

        static IEnumerator InputChecks(CityCameraRig rig)
        {
            var mouse = Mouse.current ?? InputSystem.AddDevice<Mouse>();
            var centre = new Vector2(Screen.width * .5f, Screen.height * .45f);
            Info($"Game view {Screen.width}x{Screen.height}");
            rig.ResetZoom(); rig.FocusOn((rig.Clamp(new Vector3(-9999, 0, -9999)) + rig.Clamp(new Vector3(9999, 0, 9999))) * .5f, true); yield return .3f;   // 19 Dec: middle of the allowed focus region (footprint clamp)

            // mouse drag pan
            rig.GroundPoint(centre, out var grabbed);
            var dragTo = centre + new Vector2(Screen.width * .12f, Screen.height * .06f);
            rig.GroundPoint(dragTo, out var dropped);
            var expected = grabbed - dropped; var before = rig.Focus;
            InputSystem.QueueStateEvent(mouse, new MouseState { position = centre }); yield return .08f;
            InputSystem.QueueStateEvent(mouse, new MouseState { position = centre, buttons = 1 }); yield return .08f;
            var trace = new List<string>();
            for (int i = 1; i <= 6; i++)
            {
                InputSystem.QueueStateEvent(mouse, new MouseState { position = Vector2.Lerp(centre, dragTo, i / 6f), buttons = 1 }); yield return .08f;
                trace.Add($"{Horizontal(rig.Focus, before):0.0}m/f{rig.InputFrames}");
            }
            yield return .25f;
            var during = rig.Focus;
            InputSystem.QueueStateEvent(mouse, new MouseState { position = dragTo }); yield return .6f;
            var moved = during - before; moved.y = 0;
            float err = expected.magnitude > 0 ? (moved - expected).magnitude / expected.magnitude : 1;
            Info("mouse drag trace: " + string.Join(" ", trace) + " | " + rig.DebugGesture);
            Check(moved.magnitude > 2f && err < .25f, "Mouse drag pans; the grabbed ground point follows the pointer", $"moved {moved.magnitude:0.0} m, expected {expected.magnitude:0.0} m, error {err:P0}");

            // wheel zoom
            rig.FocusOn(CityArea.Current.CameraStart, true); rig.ResetZoom(); yield return .2f;
            float d0 = rig.TargetDistance;
            InputSystem.QueueStateEvent(mouse, new MouseState { position = centre, scroll = new Vector2(0, 240) }); yield return null; yield return null;
            InputSystem.QueueStateEvent(mouse, new MouseState { position = centre }); yield return .5f;
            float d1 = rig.Distance;
            InputSystem.QueueStateEvent(mouse, new MouseState { position = centre, scroll = new Vector2(0, -480) }); yield return null; yield return null;
            InputSystem.QueueStateEvent(mouse, new MouseState { position = centre }); yield return .5f;
            float d2 = rig.Distance;
            Check(d1 < d0 - 3f && d2 > d1 + 6f, "Mouse wheel zooms in and out", $"{d0:0.0} -> {d1:0.0} -> {d2:0.0} m");

            // touch: tap does not pan, one-finger drag pans, pinch zooms
            var touch = InputSystem.AddDevice<Touchscreen>();
            try
            {
                rig.FocusOn(CityArea.Current.CameraStart, true); rig.ResetZoom(); yield return .2f;
                var f0 = rig.Focus;
                Touch(touch, 1, UnityEngine.InputSystem.TouchPhase.Began, centre); yield return null; yield return null;
                Touch(touch, 1, UnityEngine.InputSystem.TouchPhase.Moved, centre + new Vector2(4, 3)); yield return null; yield return null;
                Touch(touch, 1, UnityEngine.InputSystem.TouchPhase.Ended, centre + new Vector2(4, 3)); yield return .3f;
                Check(Horizontal(rig.Focus, f0) < .05f, "A short tap (under the 12 px drag threshold) does not move the camera");

                f0 = rig.Focus;
                Touch(touch, 2, UnityEngine.InputSystem.TouchPhase.Began, centre); yield return null; yield return null;
                for (int i = 1; i <= 6; i++) { Touch(touch, 2, UnityEngine.InputSystem.TouchPhase.Moved, centre + new Vector2(-30 * i, 12 * i)); yield return null; yield return null; }
                var f1 = rig.Focus;
                Touch(touch, 2, UnityEngine.InputSystem.TouchPhase.Ended, centre + new Vector2(-180, 72)); yield return .5f;
                Check(Horizontal(f1, f0) > 2f, "One-finger touch drag pans", $"moved {Horizontal(f1, f0):0.0} m");

                // 19 Dec: touch panning (Hooligan mode's pan path) at max zoom-out, flung hard towards each screen corner:
                // the frame's ground footprint must stay inside ground + backdrop ring
                {
                    var area = CityArea.Current; var v = area.ViewRect; var edgeNotes = new List<string>(); bool allIn = true; int tid = 10;
                    var dirs = new[] { new Vector2(1, 1), new Vector2(-1, 1), new Vector2(1, -1), new Vector2(-1, -1) };
                    rig.SetDistance(rig.MaxZoom, true);
                    foreach (var dir in dirs)
                    {
                        rig.FocusOn(area.CameraStart, true); yield return .1f;
                        for (int s = 0; s < 6; s++)
                        {
                            tid++; var p = centre - dir * 300f;
                            Touch(touch, tid, UnityEngine.InputSystem.TouchPhase.Began, p); yield return null; yield return null;
                            for (int i = 1; i <= 6; i++) { p += dir * 100f; Touch(touch, tid, UnityEngine.InputSystem.TouchPhase.Moved, p); yield return null; }
                            Touch(touch, tid, UnityEngine.InputSystem.TouchPhase.Ended, p); yield return null;
                        }
                        yield return 1.2f;   // let inertia run out
                        bool inside = true;
                        for (int ci = 0; ci < 4; ci++)
                        {
                            var ray = rig.Camera.ViewportPointToRay(new Vector3(ci & 1, (ci >> 1) & 1, 0));
                            if (ray.direction.y >= -1e-3f) { inside = false; continue; }
                            var hp = ray.GetPoint(-ray.origin.y / ray.direction.y);
                            if (hp.x < v.xMin - .5f || hp.x > v.xMax + .5f || hp.z < v.yMin - .5f || hp.z > v.yMax + .5f) inside = false;
                        }
                        allIn &= inside; edgeNotes.Add($"drag {dir}: focus ({rig.Focus.x:0},{rig.Focus.z:0}) {(inside ? "inside" : "OUTSIDE")}");
                    }
                    Check(allIn, "Touch panning at max zoom-out keeps the frame inside ground + backdrop ring (Hooligan pan path, 4 corners)", string.Join("; ", edgeNotes));
                    rig.ResetZoom();
                }

                rig.FocusOn(CityArea.Current.CameraStart, true); rig.ResetZoom(); yield return .2f;
                d0 = rig.TargetDistance;
                var pinchTrace = new List<string>();
                Touch(touch, 3, UnityEngine.InputSystem.TouchPhase.Began, centre - new Vector2(80, 0)); yield return .08f;
                pinchTrace.Add(rig.DebugGesture);
                Touch(touch, 4, UnityEngine.InputSystem.TouchPhase.Began, centre + new Vector2(80, 0)); yield return .08f;
                pinchTrace.Add(rig.DebugGesture);
                for (int i = 1; i <= 6; i++)
                {
                    Touch(touch, 3, UnityEngine.InputSystem.TouchPhase.Moved, centre - new Vector2(80 + 25 * i, 0));
                    Touch(touch, 4, UnityEngine.InputSystem.TouchPhase.Moved, centre + new Vector2(80 + 25 * i, 0));
                    yield return .08f;
                    pinchTrace.Add(rig.DebugGesture);
                }
                Touch(touch, 3, UnityEngine.InputSystem.TouchPhase.Ended, centre - new Vector2(230, 0));
                Touch(touch, 4, UnityEngine.InputSystem.TouchPhase.Ended, centre + new Vector2(230, 0));
                yield return .5f;
                Info("pinch trace: " + string.Join(" || ", pinchTrace));
                Check(rig.Distance < d0 - 8f, "Two-finger pinch out zooms in", $"{d0:0.0} -> {rig.Distance:0.0} m");
            }
            finally { InputSystem.RemoveDevice(touch); }
            rig.FocusOn(CityArea.Current.CameraStart, true); rig.ResetZoom();
        }

        static void Touch(Touchscreen screen, int id, UnityEngine.InputSystem.TouchPhase phase, Vector2 position)
        {
            InputSystem.QueueStateEvent(screen, new TouchState { touchId = id, phase = phase, position = position });
        }

        static float Horizontal(Vector3 a, Vector3 b) { a.y = b.y = 0; return Vector3.Distance(a, b); }

        static void Capture(Camera cam, string file, int w = 1672, int h = 941) => NewCityPlayRunner.Capture(cam, Captures + file, w, h);
    }
}
#endif
