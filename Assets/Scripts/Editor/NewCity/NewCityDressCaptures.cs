#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace HooliganManager.NewCity.EditorTools
{
    /// <summary>
    /// WP7/WP8 review captures of a dressed area (bridge "captures-a2/a3/a4"). A2 framings are like
    /// police_ref_3 (The Firm Pub junction + stadium edge), police_ref_4 (stadium facade over a junction) and the police bays,
    /// each under Day and Matchday Dusk, at 2400x1080 and 1672x941. World only (no HUD).
    /// </summary>
    [InitializeOnLoad]
    public static class NewCityDressCaptures
    {
        public const string Folder = "Artifacts/NewCity/Captures/";
        public const string ReportPath = "Artifacts/NewCity/a2-dressed-captures.txt";
        static readonly NewCityPlayRunner runner;
        static readonly List<string> lines = new List<string>();

        static readonly (string tag, Vector3 focus, float distance)[] Framings =
        {
            ("ref3", new Vector3(-52, 0, 60), 58f),   // The Firm Pub junction + West Stand edge
            ("ref4", new Vector3(44, 0, 2), 55f),     // Main Stand, Main and East gates over the fan zone, away pen
            ("bays", new Vector3(-28, 0, -30), 55f),
            ("zoom", new Vector3(16, 0, 6), 38f),     // zoomed in on the Main Gate pen: nearest people as meshes, the rest impostors
        };
        static readonly Vector2Int[] Sizes = { new Vector2Int(2400, 1080), new Vector2Int(1672, 941) };
        static readonly Dictionary<CityAreaId, (string tag, Vector3 focus, float distance)[]> AreaFramings = new Dictionary<CityAreaId, (string, Vector3, float)[]>
        {
            [CityAreaId.A2_StadiumQuarter] = Framings,
            [CityAreaId.A1_MarketStreet] = new[]
            {
                ("highstreet", new Vector3(-10, 0, 4), 58f),   // High Street: named shops, The Crown on the Market Street corner, police car stop
                ("hq", new Vector3(-30, 0, -46), 55f),         // Firm HQ, its yards and the Market Cross corner
                ("church", new Vector3(-40, 0, 72), 62f),      // St Mary's and the Church Street corner
            },
            [CityAreaId.A3_CivicSquare] = new[]
            {
                ("square", new Vector3(10, 0, -6), 58f),    // Civic Square, war memorial and the police station front on Court Road
                ("yard", new Vector3(76, 0, -4), 55f),      // police yard: van bays, stables, custody, yard gate
                ("bus", new Vector3(-52, 0, -8), 55f),      // bus station + West Road junction
            },
            [CityAreaId.A4_RailwayStationYard] = new[]
            {
                ("forecourt", new Vector3(4, 0, 4), 58f),   // station front, clock tower, forecourt, taxi rank
                ("crossing", new Vector3(62, 0, 34), 55f),  // level crossing on Station Road + platforms
                ("platforms", new Vector3(-30, 0, 34), 55f),
            },
            // 24 Dec A5-A8 (bridge "captures-a5".."captures-a8"): area-local foci at default zoom, plus one high overview
            [CityAreaId.A6_NorthEnd] = new[]
            {
                ("estate", new Vector3(-18, 0, -14), CityCameraRig.Design.Default),   // estate yard, blocks and Estate Road
                ("pub", new Vector3(34, 0, -32), CityCameraRig.Design.Default),       // North End Arms corner, rec ground
                ("tower", new Vector3(50, 0, 60), CityCameraRig.Design.Default),      // tower block over the estate green
            },
            [CityAreaId.A7_EastDocks] = new[]
            {
                ("cranes", new Vector3(50, 0, 50), CityCameraRig.Design.Default),     // quay cranes over the basin
                ("pub", new Vector3(-42, 0, 74), CityCameraRig.Design.Default),       // Dockers' Rest, Quay Road
                ("containers", new Vector3(-94, 0, -32), CityCameraRig.Design.Default),
            },
            [CityAreaId.A8_OldTown] = new[]
            {
                ("square", new Vector3(-1, 0, 30), CityCameraRig.Design.Default),     // church square, market cross
                ("church", new Vector3(-5, 0, 60), CityCameraRig.Design.Default),     // St Mark's
                ("westgate", new Vector3(-40, 0, 0), CityCameraRig.Design.Default),   // Westgate x Friar Street
            },
            [CityAreaId.A5_Seafront] = new[]
            {
                ("promenade", new Vector3(-40, 0, -1), CityCameraRig.Design.Default), // promenade, sea wall, beach
                ("wheel", new Vector3(110, 0, -10), CityCameraRig.Design.Default),    // big wheel
                ("arcade", new Vector3(-40, 0, 18), CityCameraRig.Design.Default),    // arcade corner, beach bar, chippy
            },
        };
        static bool Later(CityAreaId id) => id >= CityAreaId.A5_Seafront && id <= CityAreaId.A8_OldTown;
        public static string LaterFolder(CityAreaId id) => "Artifacts/NewCity/Areas/A" + (int)id + "/";
        // survives the domain reload when Play mode starts
        static CityAreaId target { get => (CityAreaId)SessionState.GetInt("HM.NewCityDressCaptures.area", (int)CityAreaId.A2_StadiumQuarter); set => SessionState.SetInt("HM.NewCityDressCaptures.area", (int)value); }
        static string Prefix => Later(target) ? "A" + (int)target : target == CityAreaId.A1_MarketStreet ? "A1" : target == CityAreaId.A3_CivicSquare ? "A3" : target == CityAreaId.A4_RailwayStationYard ? "A4" : "A2";
        public static string ReportFor(CityAreaId id) => Later(id) ? LaterFolder(id) + "captures.txt" : id == CityAreaId.A1_MarketStreet ? "Artifacts/NewCity/a1-dressed-captures.txt" : id == CityAreaId.A3_CivicSquare ? "Artifacts/NewCity/a3-dressed-captures.txt" : id == CityAreaId.A4_RailwayStationYard ? "Artifacts/NewCity/a4-dressed-captures.txt" : ReportPath;

        static NewCityDressCaptures()
        {
            runner = new NewCityPlayRunner("HM.NewCityDressCaptures", Run, error =>
            {
                if (error != null) lines.Add("ERROR " + error);
                File.WriteAllLines(ReportFor(target), lines);
            });
        }

        public static void Begin(CityAreaId id = CityAreaId.A2_StadiumQuarter)
        {
            Directory.CreateDirectory(Folder);
            if (Later(id)) Directory.CreateDirectory(LaterFolder(id));
            target = id;
            File.WriteAllText(ReportFor(id), "RUNNING " + DateTime.Now.ToString("s"));
            runner.Begin();
        }

        static IEnumerator Run()
        {
            lines.Clear();
            lines.Add(Prefix + " DRESSED CAPTURES " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "  (editor Play mode, High tier, reference camera; no device claim)");
            yield return NewCityPlayRunner.Until(() => AreaLoader.Instance && !AreaLoader.Instance.IsLoading && AreaLoader.Instance.LoadsCompleted > 0, 30f);
            var loader = AreaLoader.Instance; var rig = CityCameraRig.Instance; var lighting = CityLightingManager.Instance;
            var t0 = Time.realtimeSinceStartup;
            loader.Load(target);
            yield return NewCityPlayRunner.Until(() => !loader.IsLoading && loader.CurrentId == target, 60f);
            yield return .5f;
            var area = CityArea.Current;
            var renderers = area ? area.GetComponentsInChildren<Renderer>(true) : new Renderer[0];
            var sw = area ? area.GetComponent<CityPresetSwitch>() : null;
            var crowd = area ? area.GetComponentInChildren<CityCrowd>(true) : null;
            lines.Add(crowd && crowd.enabled ? $"crowd: {crowd.Population} people instanced, {crowd.VerticesPerPerson} vertices each ({crowd.Population * crowd.VerticesPerPerson / 1000}k vertices, scale {crowd.displayScale})" : "crowd: MISSING or disabled");
            lines.Add($"{Prefix} load {loader.LastLoadSeconds:0.00} s incl. fades; renderers {renderers.Length}; LOD groups {(area ? area.GetComponentsInChildren<LODGroup>(true).Length : 0)}; preset switch {(sw ? "present" : "MISSING")}, glass swapped {(sw && sw.GlassSwapped)}");

            if (Later(target))
            {
                // A5-A8: Day (reference look), 3 default-zoom framings + 1 high overview, 2400x1080, into Artifacts/NewCity/Areas/<A#>/.
                // Foci are area-local; the root may sit at its CityWorldLayout offset after stream-layout:apply.
                lighting.Apply(CityLightingPresetId.Day);
                yield return .4f;
                var root = area ? area.transform.position : Vector3.zero; root.y = 0;
                foreach (var f in AreaFramings[target])
                {
                    rig.SetDistance(f.distance, true); rig.FocusOn(root + f.focus, true); rig.ApplyPose();
                    yield return .3f;
                    string path = $"{LaterFolder(target)}{Prefix}_{f.tag}_day_2400x1080.png";
                    NewCityPlayRunner.Capture(rig.Camera, path, 2400, 1080);
                    lines.Add($"{path}  focus ({f.focus.x:0},{f.focus.z:0}) {rig.Distance:0} m, pitch {rig.Pitch:0.0}; {UnityEditor.UnityStats.triangles / 1000}k tris, {UnityStatsCompat.Batches} batches, {UnityEditor.UnityStats.setPassCalls} set-pass");
                }
                // High overview: past the rig's zoom ceiling, so pose the camera directly and restore afterwards.
                // (the rig re-poses its camera every frame, so set the pose right before the render, with no yield between)
                var cam = rig.Camera; float far = cam.farClipPlane;
                var centre = root + (area ? new Vector3(area.GroundRect.center.x, 0, area.GroundRect.center.y) : Vector3.zero);
                var rot = Quaternion.Euler(52f, CityCameraRig.Design.Yaw, 0f);
                cam.transform.SetPositionAndRotation(centre - rot * Vector3.forward * 170f, rot);
                cam.farClipPlane = Mathf.Max(far, 450f);
                string over = $"{LaterFolder(target)}{Prefix}_overview_day_2400x1080.png";
                NewCityPlayRunner.Capture(cam, over, 2400, 1080);
                lines.Add($"{over}  high overview 170 m, pitch 52; {UnityEditor.UnityStats.triangles / 1000}k tris, {UnityStatsCompat.Batches} batches");
                cam.farClipPlane = far;
                rig.ResetZoom(); rig.ApplyPose();
                yield break;
            }
            foreach (var preset in new[] { CityLightingPresetId.MatchdayDusk })   // WP9b: Day (reference look) is the default; Dusk is an option
            {
                lighting.Apply(preset);
                yield return .4f;
                string p = preset == CityLightingPresetId.Day ? "day" : "dusk";
                foreach (var f in AreaFramings[target].Concat(new[] { (tag: "default", focus: AreaFramings[target][0].focus, distance: CityCameraRig.Design.Default) }))
                {
                    rig.SetDistance(f.distance, true);
                    rig.FocusOn(f.focus, true);
                    rig.ApplyPose();
                    yield return .2f;
                    foreach (var s in Sizes)
                    {
                        string path = $"{Folder}{Prefix}_dressed_{f.tag}_{p}_{s.x}x{s.y}.png";
                        NewCityPlayRunner.Capture(rig.Camera, path, s.x, s.y);
                        var (meshes, impostors) = crowd && crowd.enabled ? crowd.DrawnIn(rig.Camera) : (0, 0);
                        lines.Add($"{path}  focus ({f.focus.x:0},{f.focus.z:0}) {f.distance:0} m, pitch {rig.Pitch:0.0}; frame stats {UnityEditor.UnityStats.triangles / 1000}k tris, {UnityStatsCompat.Batches} batches, {UnityEditor.UnityStats.drawCalls} draw calls, {UnityEditor.UnityStats.setPassCalls} set-pass; crowd in frame {meshes + impostors} people: {meshes} meshes = {meshes * (crowd ? crowd.TrianglesPerPerson : 0) / 1000}k tris + {impostors} impostors = {impostors * 2} tris");
                    }
                }
            }
            // Batch breakdown: the same framings with real-time shadows off and the crowd hidden.
            lighting.Apply(CityLightingPresetId.MatchdayDusk);
            yield return .3f;
            List<Light> casters = UnityEngine.Object.FindObjectsByType<Light>(FindObjectsSortMode.None).Where(l => l.shadows != LightShadows.None).ToList();
            var shadowModes = casters.Select(l => l.shadows).ToList();
            var crowdHost = UnityEngine.Object.FindFirstObjectByType<CityCrowd>();
            for (int pass = 0; pass < 2; pass++)
            {
                foreach (var l in casters) l.shadows = LightShadows.None;
                if (pass == 1 && crowdHost) crowdHost.enabled = false;
                foreach (var f in AreaFramings[target].Concat(new[] { (tag: "default", focus: AreaFramings[target][0].focus, distance: CityCameraRig.Design.Default) }))
                {
                    rig.SetDistance(f.distance, true); rig.FocusOn(f.focus, true); rig.ApplyPose();
                    yield return .3f;
                    rig.Camera.Render(); yield return .1f;
                    lines.Add($"breakdown {f.tag} day, shadows off{(pass == 1 ? ", crowd off" : "")}: {UnityEditor.UnityStats.triangles / 1000}k tris, {UnityStatsCompat.Batches} batches");
                }
            }
            for (int i = 0; i < casters.Count; i++) casters[i].shadows = shadowModes[i];
            if (crowdHost) crowdHost.enabled = true;
            lighting.Apply(CityLightingPresetId.MatchdayDusk);
            rig.ResetZoom();
        }
    }
}
#endif
