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
    /// WP7 review captures of the dressed A2 (bridge "captures-a2"): reference camera framings like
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

        static NewCityDressCaptures()
        {
            runner = new NewCityPlayRunner("HM.NewCityDressCaptures", Run, error =>
            {
                if (error != null) lines.Add("ERROR " + error);
                File.WriteAllLines(ReportPath, lines);
            });
        }

        public static void Begin()
        {
            Directory.CreateDirectory(Folder);
            File.WriteAllText(ReportPath, "RUNNING " + DateTime.Now.ToString("s"));
            runner.Begin();
        }

        static IEnumerator Run()
        {
            lines.Clear();
            lines.Add("A2 DRESSED CAPTURES " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "  (editor Play mode, High tier, reference camera; no device claim)");
            yield return NewCityPlayRunner.Until(() => AreaLoader.Instance && !AreaLoader.Instance.IsLoading && AreaLoader.Instance.LoadsCompleted > 0, 30f);
            var loader = AreaLoader.Instance; var rig = CityCameraRig.Instance; var lighting = CityLightingManager.Instance;
            var t0 = Time.realtimeSinceStartup;
            loader.Load(CityAreaId.A2_StadiumQuarter);
            yield return NewCityPlayRunner.Until(() => !loader.IsLoading && loader.CurrentId == CityAreaId.A2_StadiumQuarter, 60f);
            yield return .5f;
            var area = CityArea.Current;
            var renderers = area ? area.GetComponentsInChildren<Renderer>(true) : new Renderer[0];
            var sw = area ? area.GetComponent<CityPresetSwitch>() : null;
            var crowd = area ? area.GetComponentInChildren<CityCrowd>(true) : null;
            lines.Add(crowd && crowd.enabled ? $"crowd: {crowd.Population} people instanced, {crowd.VerticesPerPerson} vertices each ({crowd.Population * crowd.VerticesPerPerson / 1000}k vertices, scale {crowd.displayScale})" : "crowd: MISSING or disabled");
            lines.Add($"A2 load {loader.LastLoadSeconds:0.00} s incl. fades; renderers {renderers.Length}; LOD groups {(area ? area.GetComponentsInChildren<LODGroup>(true).Length : 0)}; preset switch {(sw ? "present" : "MISSING")}, glass swapped {(sw && sw.GlassSwapped)}");

            foreach (var preset in new[] { CityLightingPresetId.Day, CityLightingPresetId.MatchdayDusk })
            {
                lighting.Apply(preset);
                yield return .4f;
                string p = preset == CityLightingPresetId.Day ? "day" : "dusk";
                foreach (var f in Framings)
                {
                    rig.SetDistance(f.distance, true);
                    rig.FocusOn(f.focus, true);
                    rig.ApplyPose();
                    yield return .2f;
                    foreach (var s in Sizes)
                    {
                        string path = $"{Folder}A2_dressed_{f.tag}_{p}_{s.x}x{s.y}.png";
                        NewCityPlayRunner.Capture(rig.Camera, path, s.x, s.y);
                        var (meshes, impostors) = crowd && crowd.enabled ? crowd.DrawnIn(rig.Camera) : (0, 0);
                        lines.Add($"{path}  focus ({f.focus.x:0},{f.focus.z:0}) {f.distance:0} m, pitch {rig.Pitch:0.0}; frame stats {UnityEditor.UnityStats.triangles / 1000}k tris, {UnityEditor.UnityStats.batches} batches, {UnityEditor.UnityStats.setPassCalls} set-pass; crowd in frame {meshes + impostors} people: {meshes} meshes = {meshes * (crowd ? crowd.TrianglesPerPerson : 0) / 1000}k tris + {impostors} impostors = {impostors * 2} tris");
                    }
                }
            }
            lighting.Apply(CityLightingPresetId.Day);
            rig.ResetZoom();
        }
    }
}
#endif
