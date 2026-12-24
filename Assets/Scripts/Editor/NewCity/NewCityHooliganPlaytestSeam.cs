#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using HooliganManager.NewCity;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// 24 Dec seam check (bridge "wp13-seam", report Artifacts/NewCity/wp13-seam.txt, captures Artifacts/NewCity/Captures/SEAM_A1_to_A#.png): Hooligan Home on A1; a crew member is
/// ordered from A1 into each neighbour (A2, A3, A4) along the road/pavement NavMesh. PASS only if the member ARRIVES BY WALKING: no frame-to-frame jump over 2.5 m (a teleport), the
/// member stays on the NavMesh (within 0.7 m of it, so never inside a wall or off the pavement) the whole way, and ends within 5 m of the target inside the neighbour. One capture of
/// each seam at the default zoom (54 m) is taken before the walk. Editor evidence only.
/// </summary>
public static partial class NewCityHooliganPlaytest
{
    static IEnumerator Wp13Seam()
    {
        yield return Until(() => CityAreaStreamer.Instance && Camera.main && !CityAreaStreamer.Instance.Busy, 90);
        var st = CityAreaStreamer.Instance; var rig = CityCameraRig.Instance; var mcam = Camera.main;
        System.Func<Vector3> camFocus = () => { if (rig) return rig.Focus; var ray = mcam.ViewportPointToRay(new Vector3(.5f, .5f, 0f)); float t = Mathf.Abs(ray.direction.y) < .01f ? 0f : -ray.origin.y / ray.direction.y; var p = ray.origin + ray.direction * t; p.y = 0; return p; };
        System.Action<Vector3> camMove = (v) => { if (rig) rig.FocusOn(v, true); else mcam.transform.position += v - camFocus(); };
        Check(st != null, "SM1 streamer exists in Hooligan Home");
        if (!st) yield break;
        Time.timeScale = 1f;
        var a1 = CityWorldLayout.Ground(CityAreaId.A1_MarketStreet);
        string litRef = null; int handovers0 = CityTraffic.Handovers;
        foreach (var id in new[] { CityAreaId.A2_StadiumQuarter, CityAreaId.A3_CivicSquare, CityAreaId.A4_RailwayStationYard })
        {
            string tag = id.ToString().Substring(0, 2);
            var g = CityWorldLayout.Ground(id);
            if (!CityWorldLayout.Touch(a1, g, out var from, out var to, out _)) { Check(false, $"SM {tag}: A1 and {id} do not share an edge"); continue; }
            var mid = new Vector3((from.x + to.x) * .5f, 0, (from.y + to.y) * .5f);
            // capture the seam from both sides' streamed state (default zoom 54 m)
            camMove(mid); yield return Until(() => st.LoadedCount >= 2 && !st.Busy, 40); yield return 2.0;
            Shot($"SEAM_A1_to_{tag}", mid, 54f);
            // (3) continuous ground across the seam: same height within 5 cm at 2 m either side, with a collider
            {
                var d = new Vector3(g.center.x - a1.center.x, 0, g.center.y - a1.center.y); var nrm = Mathf.Abs(d.x) > Mathf.Abs(d.z) ? new Vector3(Mathf.Sign(d.x), 0, 0) : new Vector3(0, 0, Mathf.Sign(d.z));
                float hA = float.NaN, hB = float.NaN;
                if (Physics.Raycast(mid - nrm * 2f + Vector3.up * 20f, Vector3.down, out var ra, 40f)) hA = ra.point.y;
                if (Physics.Raycast(mid + nrm * 2f + Vector3.up * 20f, Vector3.down, out var rb, 40f)) hB = rb.point.y;
                Check(!float.IsNaN(hA) && !float.IsNaN(hB) && Mathf.Abs(hA - hB) < .05f, $"SM {tag}: (3) ground continuous at the seam (2 m either side: {hA:0.000} / {hB:0.000})");
            }
            // (2) identical lighting: one sun, ambient and fog for every area (they live in the persistent scene)
            {
                var sunL = RenderSettings.sun;
                string lit = RenderSettings.ambientLight + "/" + RenderSettings.fogColor + "/" + RenderSettings.fogEndDistance.ToString("0") + "/" + (sunL ? sunL.color + " " + sunL.intensity.ToString("0.00") : "");
                if (litRef == null) litRef = lit;
                Check(lit == litRef, $"SM {tag}: (2) lighting unchanged by streaming this area (sun, ambient, fog)");
            }
            var crew = Crew(); if (crew.Count == 0) { Check(false, $"SM {tag}: no crew"); continue; }
            var m = crew.OrderBy(c => (c.transform.position - mid).sqrMagnitude).First();
            var dest = new Vector3(g.center.x + (mid.x - g.center.x) * .6f, 0, g.center.y + (mid.z - g.center.y) * .6f);   // 40 % of the way from the seam to the far side's middle
            bool ok = NavMesh.SamplePosition(dest, out var dh, 30f, NavMesh.AllAreas);
            bool acc = ok && m.TryCommandMoveTo(dh.position);
            Check(ok && acc, $"SM {tag}: order accepted to {(ok ? dh.position.ToString("0") : "no NavMesh")} {(acc || !ok ? "" : m.LastOrderFailure)}");
            if (!acc) continue;
            var last = m.transform.position; float maxJump = 0, maxOff = 0, worstFrame = 0; int offFrames = 0; float t0 = Time.realtimeSinceStartup; bool shotA = false, shotB = false;
            Time.timeScale = 3f;
            while (Time.realtimeSinceStartup - t0 < 60f && m && m.IsAlive && Vector3.Distance(m.transform.position, dh.position) > 4f)
            {
                camMove(m.transform.position);
                yield return null;
                worstFrame = Mathf.Max(worstFrame, Time.unscaledDeltaTime);
                var p = m.transform.position; maxJump = Mathf.Max(maxJump, Vector3.Distance(p, last)); last = p;
                if (!shotA && Vector3.Distance(p, mid) < 30f) { shotA = true; Shot($"SEAM_A1_to_{tag}_pan1_approach", p, 54f); }
                if (!shotB && shotA && Vector3.Distance(p, mid) < 4f) { shotB = true; Shot($"SEAM_A1_to_{tag}_pan2_crossing", p, 54f); }
                float off = NavMesh.SamplePosition(p, out var nh, 3f, NavMesh.AllAreas) ? Vector3.Distance(new Vector3(p.x, 0, p.z), new Vector3(nh.position.x, 0, nh.position.z)) : 99f;
                maxOff = Mathf.Max(maxOff, off); if (off > .7f) offFrames++;
            }
            Time.timeScale = 1f;
            float left = m ? Vector3.Distance(m.transform.position, dh.position) : 999f;
            bool inside = m && CityWorldLayout.Contains(g, m.transform.position);
            Check(left <= 5f && inside, $"SM {tag}: arrived by walking: {left:0.0} m from the target, inside {id} {inside}");
            Check(maxJump < 2.5f, $"SM {tag}: no teleport, largest single-frame step {maxJump:0.00} m (limit 2.5 m at 3x speed)");
            Check(worstFrame < .25f, $"SM {tag}: (4) streaming hitch while crossing: slowest editor frame {worstFrame * 1000f:0} ms (target 120 ms, fail over 250 ms), streamer last worst {st.LastWorstFrameMs:0} ms, scene loads {st.Loads}");
            Check(offFrames == 0, $"SM {tag}: stayed on the road/pavement NavMesh, {offFrames} frames off it, max {maxOff:0.00} m");
            // bring the member home for the next leg
            var home = new Vector3(a1.center.x, 0, a1.center.y);
            if (NavMesh.SamplePosition(home, out var hh, 30f, NavMesh.AllAreas) && m && m.IsAlive) m.TryCommandMoveTo(hh.position);
            camMove(mid); Time.timeScale = 3f; yield return Until(() => !m || Vector3.Distance(m.transform.position, hh.position) < 8f, 60); Time.timeScale = 1f;
        }
        rows.Add($"INFO (5) cars that drove across a seam during this test: {CityTraffic.Handovers - handovers0} (info only, depends on lane layout)");
    }
}
#endif
