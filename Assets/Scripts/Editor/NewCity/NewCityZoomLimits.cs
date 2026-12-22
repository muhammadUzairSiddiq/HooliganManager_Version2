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
    /// 19 Dec camera match + zoom limits (bridge "zoom-limits"): every area in Matchday Dusk (the restored original
    /// evening). Captures the default view and every corner at that area's max zoom-out, checks that the frame's ground
    /// footprint never leaves the ground + backdrop ring (pan pushed past each corner), measures the character height
    /// in pixels at the default zoom, times the eased zoom from min to max, and puts the A2 dusk captures next to
    /// police_ref_1 / ref_3 in one image. Report: Artifacts/NewCity/camera-match.txt. Editor evidence only.
    /// </summary>
    [InitializeOnLoad]
    public static class NewCityZoomLimits
    {
        const string Folder = "Artifacts/NewCity/Captures/Camera/", Report = "Artifacts/NewCity/camera-match.txt";
        const string Refs = "Docs/Recovery/Sources/December_09_References/";
        static readonly NewCityPlayRunner runner;
        static readonly List<string> lines = new List<string>();
        static int pass, fail;

        static readonly (CityAreaId id, string tag, Vector3 focus)[] Areas =
        {
            (CityAreaId.A1_MarketStreet, "A1", new Vector3(-10, 0, 4)),
            (CityAreaId.A2_StadiumQuarter, "A2", new Vector3(-68, 0, 30)),   // = the A2 camera start (19 Dec)
            (CityAreaId.A3_CivicSquare, "A3", new Vector3(10, 0, -6)),
            (CityAreaId.A4_RailwayStationYard, "A4", new Vector3(4, 0, 4)),
        };

        static NewCityZoomLimits()
        {
            runner = new NewCityPlayRunner("HM.NewCityZoomLimits", Run, error =>
            {
                if (error != null) { lines.Add("ERROR " + error); fail++; }
                lines.Insert(1, $"RESULT {pass} PASS / {fail} FAIL");
                File.WriteAllLines(Report, lines);
            }) { TimeoutSeconds = 600 };
        }

        public static void Begin()
        {
            Directory.CreateDirectory(Folder);
            File.WriteAllText(Report, "RUNNING " + DateTime.Now.ToString("s"));
            runner.Begin();
        }

        static void Check(bool ok, string label) { lines.Add((ok ? "PASS " : "FAIL ") + label); if (ok) pass++; else fail++; }

        static string Stats() => $"{UnityStats.triangles / 1000}k tris, {UnityStatsCompat.Batches} batches, {UnityStats.drawCalls} draw calls";

        /// <summary>Ground hits of the four frame corners of the camera as rendered.</summary>
        static Vector3[] Corners(Camera cam)
        {
            var hits = new Vector3[4];
            for (int i = 0; i < 4; i++)
            {
                var ray = cam.ViewportPointToRay(new Vector3(i & 1, (i >> 1) & 1, 0));
                hits[i] = ray.direction.y < -1e-3f ? ray.GetPoint(-ray.origin.y / ray.direction.y) : ray.origin + ray.direction * 5000f;
            }
            return hits;
        }

        static IEnumerator Run()
        {
            lines.Clear(); pass = fail = 0;
            lines.Add($"CAMERA MATCH + ZOOM LIMITS {DateTime.Now:yyyy-MM-dd HH:mm:ss}  (editor Play mode, High tier, Matchday Dusk; no device claim)");
            yield return NewCityPlayRunner.Until(() => AreaLoader.Instance && !AreaLoader.Instance.IsLoading && AreaLoader.Instance.LoadsCompleted > 0, 30f);
            var loader = AreaLoader.Instance; var rig = CityCameraRig.Instance; var lighting = CityLightingManager.Instance;
            Check(lighting.Current && lighting.Current.id == CityLightingPresetId.MatchdayDusk, $"default lighting at start is the original evening ({(lighting.Current ? lighting.Current.id.ToString() : "none")})");
            lines.Add($"design: yaw {CityCameraRig.Design.Yaw}, vFOV {CityCameraRig.Design.Fov}, default {CityCameraRig.Design.Default} m, min {CityCameraRig.Design.Min} m, max ceiling {CityCameraRig.Design.Max} m, pitch near/default/far {CityCameraRig.Design.Pitch}");

            // eased zoom: simulated pinch to the far end, 60 fps
            {
                float d = rig.MinDistance, v = 0, t = 0; var so = new SerializedObject(rig);
                float smooth = so.FindProperty("zoomSmoothTime").floatValue, max = so.FindProperty("zoomMaxSpeed").floatValue;
                while (Mathf.Abs(d - CityCameraRig.Design.Max) > .5f && t < 20f) { d = Mathf.SmoothDamp(d, CityCameraRig.Design.Max, ref v, smooth, max, 1f / 60f); t += 1f / 60f; }
                Check(t >= 2f, $"eased zoom: a single jump from {rig.MinDistance:0} to {CityCameraRig.Design.Max:0} m takes {t:0.0} s (was ~0.5 s with the old 0.1 s smoothing); pinch response exponent {so.FindProperty("pinchResponse").floatValue}");
            }

            foreach (var a in Areas)
            {
                loader.Load(a.id);
                yield return NewCityPlayRunner.Until(() => !loader.IsLoading && loader.CurrentId == a.id, 90f);
                yield return .6f;
                lighting.Apply(CityLightingPresetId.MatchdayDusk);
                var area = CityArea.Current; var view = area.ViewRect;
                var ring = area.GetComponentsInChildren<MeshRenderer>(true).Where(r => r.transform.parent && r.transform.parent.name.StartsWith("Backdrop ring")).ToArray();
                Check(ring.Length == 1 && ring.All(r => r.sharedMaterials.Length == 1 && !r.GetComponent<Collider>()), $"{a.tag} backdrop ring: {ring.Length} mesh (one draw call), one material, no colliders ({ring.Sum(r => r.GetComponent<MeshFilter>().sharedMesh.triangles.Length / 3) / 1000}k tris)");
                bool offNav = ring.All(r => { var mf = r.GetComponent<MeshFilter>(); var vs = mf.sharedMesh.vertices; for (int vi = 0; vi < vs.Length; vi += 37) { var w = r.transform.TransformPoint(vs[vi]); if (w.y > 1.5f && UnityEngine.AI.NavMesh.SamplePosition(new Vector3(w.x, 0, w.z), out _, .5f, UnityEngine.AI.NavMesh.AllAreas)) return false; } return true; });   // ring buildings (vertices above 1.5 m) are never on the NavMesh
                Check(offNav, $"{a.tag} backdrop ring is outside the NavMesh");
                var traffic = area.GetComponentInChildren<CityTraffic>(true);
                var crowd = area.GetComponentInChildren<CityCrowd>(true);
                lines.Add($"{a.tag} ground {area.GroundRect}, view {view}; max zoom-out {rig.MaxZoom:0.0} m (ceiling {rig.MaxDistance:0}); traffic {(traffic ? traffic.Cars : 0)} cars; pavement walkers {(crowd ? crowd.Walkers : 0)}");

                // default view (focus on the main framing), characters' height in pixels at the capture size
                rig.SetDistance(rig.DefaultDistance, true); rig.FocusOn(a.focus, true); rig.ApplyPose(); NewCityHooligan.RefreshDisplayScale();
                yield return .4f;
                var cam = rig.Camera;
                var path = $"{Folder}{a.tag}_dusk_default_1672x941.png";
                NewCityPlayRunner.Capture(cam, path, 1672, 941);
                float person = 1.8f * NewCityHooligan.CharacterScale * NewCityHooligan.DisplayScale;
                var f = rig.Focus;
                float px = Mathf.Abs(cam.WorldToViewportPoint(f + Vector3.up * person).y - cam.WorldToViewportPoint(f).y) * 941f;
                lines.Add($"{a.tag} default: focus ({rig.Focus.x:0},{rig.Focus.z:0}) {rig.Distance:0} m pitch {rig.Pitch:0.0} vFOV {cam.fieldOfView:0}; character {px:0} px tall at 941 px; {Stats()}  -> {path}");
                if (a.id == CityAreaId.A2_StadiumQuarter)
                {
                    Check(px >= 40 && px <= 62, $"A2 characters ~50 px at the default zoom ({px:0} px)");
                    rig.FocusOn(new Vector3(44, 0, 2), true); rig.ApplyPose(); yield return .3f;
                    NewCityPlayRunner.Capture(cam, Folder + "A2_dusk_stadium_1672x941.png", 1672, 941);
                    lines.Add($"A2 stadium framing (44,2) default zoom: {Stats()}");
                }
                Check(UnityStats.drawCalls <= 250 && UnityStats.triangles <= 400000, $"{a.tag} default view within budget ({Stats()})");
                // budget breakdown at the default view: switch one thing off at a time (UnityStats = the Game view frame, so wait a frame)
                {
                    var parts = new List<string>();
                    string Probe(string label) => $"{label}: {UnityStats.drawCalls} dc / {UnityStats.triangles / 1000}k";
                    yield return .15f; parts.Add(Probe("all"));
                    lighting.Apply(CityLightingPresetId.Day); yield return .15f; parts.Add(Probe("Day preset")); lighting.Apply(CityLightingPresetId.MatchdayDusk);
                    var urp = UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline as UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset;
                    if (urp) { float sd = urp.shadowDistance; urp.shadowDistance = 0; yield return .15f; parts.Add(Probe("no shadows")); urp.shadowDistance = sd; }
                    foreach (var name in new[] { "Traffic (moving, visual only)", "Backdrop ring (visual only)", "Trees", "Props", "Vehicles", "Crowds", "Dusk light pools", "Signs", "Buildings (kit)", "Stadium", "Station", "PoliceStation", "Kerbs", "Combined" })
                    {
                        var t = area.GetComponentsInChildren<Transform>(true).FirstOrDefault(x => x.name == name || x.name.StartsWith(name + " "));
                        if (!t || !t.gameObject.activeSelf) continue;
                        t.gameObject.SetActive(false); yield return .15f; parts.Add(Probe("no " + t.name)); t.gameObject.SetActive(true);
                    }
                    var top = area.transform.Cast<Transform>().Select(x => x.name + "(" + x.GetComponentsInChildren<Renderer>(false).Count(r => r.enabled) + ")");
                    parts.Add("area roots: " + string.Join(", ", top));
                    var dress = area.transform.Find("Dressing");
                    if (dress) parts.Add("dressing: " + string.Join(", ", dress.Cast<Transform>().Select(x => x.name + "(" + x.GetComponentsInChildren<Renderer>(false).Count(r => r.enabled) + ")")));
                    lines.Add($"{a.tag} breakdown: " + string.Join("; ", parts));
                }

                // max zoom-out at every corner: pan far past the corner, the frame must stay inside the view rect
                rig.SetDistance(rig.MaxZoom, true);
                int corner = 0; bool allInside = true; int worstDc = 0, worstTris = 0;
                foreach (var c in new[] { new Vector3(-1, 0, -1), new Vector3(1, 0, -1), new Vector3(-1, 0, 1), new Vector3(1, 0, 1) })
                {
                    rig.FocusOn(c * 2000f, true); rig.ApplyPose(); yield return .3f;
                    var hits = Corners(cam);
                    bool inside = hits.All(h => h.x >= view.xMin - .5f && h.x <= view.xMax + .5f && h.z >= view.yMin - .5f && h.z <= view.yMax + .5f);
                    allInside &= inside;
                    string tag = (c.z < 0 ? "S" : "N") + (c.x < 0 ? "W" : "E");
                    string shot = $"{Folder}{a.tag}_dusk_maxzoom_{tag}_1672x941.png";
                    NewCityPlayRunner.Capture(cam, shot, 1672, 941);
                    worstDc = Mathf.Max(worstDc, UnityStats.drawCalls); worstTris = Mathf.Max(worstTris, UnityStats.triangles);
                    lines.Add($"{a.tag} max zoom {rig.Distance:0} m corner {tag}: focus ({rig.Focus.x:0},{rig.Focus.z:0}), frame ground x {hits.Min(h => h.x):0}..{hits.Max(h => h.x):0} z {hits.Min(h => h.z):0}..{hits.Max(h => h.z):0} {(inside ? "inside" : "OUTSIDE")} the view rect; {Stats()} -> {shot}");
                    corner++;
                }
                Check(allInside, $"{a.tag} at max zoom-out the frame stays inside ground + backdrop ring at all 4 corners");
                Check(worstDc <= 250 && worstTris <= 400000, $"{a.tag} max zoom-out within budget (worst {worstTris / 1000}k tris, {worstDc} draw calls)");
                rig.SetDistance(rig.DefaultDistance, true);
            }

            // side by side with the refs: ref 1 | A2 dusk default, ref 3 | A2 dusk stadium
            try
            {
                var panels = new[] { Refs + "police_ref_1.jpg", Folder + "A2_dusk_default_1672x941.png", Refs + "police_ref_3.jpg", Folder + "A2_dusk_stadium_1672x941.png" };
                const int w = 836, h = 470;
                var outTex = new Texture2D(w * 2, h * 2, TextureFormat.RGB24, false);
                for (int p = 0; p < 4; p++)
                {
                    var src = new Texture2D(2, 2); src.LoadImage(File.ReadAllBytes(panels[p]));
                    int ox = (p % 2) * w, oy = (1 - p / 2) * h;
                    var px = new Color[w * h];
                    for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) px[y * w + x] = src.GetPixelBilinear((x + .5f) / w, (y + .5f) / h);
                    outTex.SetPixels(ox, oy, w, h, px);
                    UnityEngine.Object.Destroy(src);
                }
                outTex.Apply();
                File.WriteAllBytes(Folder + "Compare_refs_vs_A2_dusk.png", outTex.EncodeToPNG());
                lines.Add($"compare image: {Folder}Compare_refs_vs_A2_dusk.png (top: police_ref_1 | A2 dusk default; bottom: police_ref_3 | A2 dusk stadium)");
            }
            catch (Exception e) { lines.Add("compare image failed: " + e.Message); fail++; }
        }
    }
}
#endif
