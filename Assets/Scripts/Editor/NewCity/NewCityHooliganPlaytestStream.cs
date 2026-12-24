#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using HooliganManager.NewCity;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// 23 Dec seamless-city drag check (bridge "wp13-stream", report Artifacts/NewCity/wp13-stream.txt): Hooligan Home on A1, the
/// camera is dragged A1 > A2 > A1 > A3 > A1 > A4 > A1 in small steps (what a thumb drag does), the streamer must have the area
/// loaded under the camera, the slowest editor frame during each leg is logged (hitch = over 120 ms), and one crew member is
/// ordered across the A1/A2 border. Editor evidence only; not a device number.
/// </summary>
public static partial class NewCityHooliganPlaytest
{
    static IEnumerator Wp13Stream()
    {
        yield return Until(() => CityAreaStreamer.Instance && (CityCameraRig.Instance || Camera.main) && !CityAreaStreamer.Instance.Busy, 90);
        var st = CityAreaStreamer.Instance; var rig = CityCameraRig.Instance; var mcam = Camera.main;
        System.Func<Vector3> camFocus = () => { if (rig) return rig.Focus; var ray = mcam.ViewportPointToRay(new Vector3(.5f, .5f, 0f)); float t = Mathf.Abs(ray.direction.y) < .01f ? 0f : -ray.origin.y / ray.direction.y; var p = ray.origin + ray.direction * t; p.y = 0f; return p; };
        System.Action<Vector3> camMove = (v) => { if (rig) rig.FocusOn(v, true); else if (CameraPanTouchOnly.Instance) CameraPanTouchOnly.Instance.PanWorld(v - camFocus()); else mcam.transform.position += v - camFocus(); };   // 25 Dec: Home pans through the pan controller (it pulls a moved transform back to its own target, like it would a thumb drag)
        Check(st && (rig || mcam), "S1 streamer and camera (rig or main camera) exist in Hooligan Home (streamer " + (st ? "yes" : "no") + ")");
        if (!st || !(rig || mcam)) yield break;
        rows.Add($"INFO start: focus area {st.FocusArea}, loaded {st.LoadedCount}, loads {st.Loads}, unloads {st.Unloads}");
        Time.timeScale = 1f;
        var stops = new[] { CityAreaId.A2_StadiumQuarter, CityAreaId.A1_MarketStreet, CityAreaId.A3_CivicSquare, CityAreaId.A1_MarketStreet, CityAreaId.A4_RailwayStationYard, CityAreaId.A1_MarketStreet };
        foreach (var id in stops)
        {
            var g = CityWorldLayout.Ground(id); var target = new Vector3(g.center.x, 0, g.center.y);
            var from = camFocus(); float worst = 0; double last = EditorApplication.timeSinceStartup; int legLoads = st.Loads;
            const int steps = 90;
            for (int i = 1; i <= steps; i++)
            {
                camMove(Vector3.Lerp(from, target, i / (float)steps));
                yield return null;
                double now = EditorApplication.timeSinceStartup; worst = Mathf.Max(worst, (float)(now - last)); last = now;
            }
            yield return Until(() => st.FocusArea == id && !st.Busy, 25);
            yield return 1.0;
            bool loaded = st.FocusArea == id && !st.Busy;
            var probe = new Vector3(target.x, 0, target.z);
            bool nav = NavMesh.SamplePosition(probe, out var hit, 40f, NavMesh.AllAreas);
            Check(loaded, $"S2 drag to {id}: streamer focus area {st.FocusArea}, loaded {st.LoadedCount}, busy {st.Busy}");
            Check(nav, $"S3 {id}: walkable NavMesh under the camera (no hole){(nav ? "" : " NONE within 40 m")}");
            Check(worst < .25f, $"S4 {id}: slowest editor frame during the drag {worst * 1000f:0} ms (info: hitch over 120 ms = {(worst > .12f ? "yes" : "no")}), new loads {st.Loads - legLoads}, last activate {st.LastActivateMs:0.0} ms; phases [{st.PhaseReport}]");
        }
        rows.Add($"INFO end: focus area {st.FocusArea}, loaded {st.LoadedCount}, loads {st.Loads}, unloads {st.Unloads}");
        // units crossing the A1/A2 border
        var crew = Crew(); Check(crew.Count > 0, "S5 crew present");
        if (crew.Count == 0) yield break;
        var gA2 = CityWorldLayout.Ground(CityAreaId.A2_StadiumQuarter); var a = crew[0];
        // S5b (25 Dec, game rule: a cross-border order is never refused because the next area is still loading / unloading): the camera is on the crew,
        // A2 is not held; the order must be accepted (queued until the seam link is ready) and the member must then really cross.
        {
            var m = crew.Count > 1 ? crew[1] : a;
            camMove(m.transform.position);
            yield return 0.3;
            var destB = new Vector3(gA2.xMin + 25f, 0, gA2.center.y + 12f);
            bool okB = NavMesh.SamplePosition(destB, out var dhB, 20f, NavMesh.AllAreas);
            bool accB = m.TryCommandMoveTo(okB ? dhB.position : destB);
            Check(accB, $"S5b order across the A1/A2 border while A2 may still be loading or unloading: {(accB ? "accepted (" + (string.IsNullOrEmpty(m.LastOrderFailure) ? "direct" : m.LastOrderFailure) + ")" : "refused: " + m.LastOrderFailure)}");
            float b0 = Vector3.Distance(m.transform.position, destB);
            Time.timeScale = 3f; yield return 20.0; Time.timeScale = 1f;
            float b1 = Vector3.Distance(m.transform.position, destB);
            Check(!accB || b1 < b0 - 15f, $"S5b the queued member crosses the border: {b0:0} m -> {b1:0} m, now x={m.transform.position.x:0}, alive {m.IsAlive}");
        }
        // 25 Dec: a player gives a cross-border order with the camera at the border (A2 loaded, seam links cut); with the camera on the crew A2 is unloading while the order is given
        camMove(new Vector3(gA2.xMin, 0f, gA2.center.y));
        System.Func<int> seamLinks = () => UnityEngine.Object.FindObjectsByType<Unity.AI.Navigation.NavMeshLink>(FindObjectsSortMode.None).Count(l => l && l.name.StartsWith("Seam link A1_MarketStreet-A2_StadiumQuarter"));
        yield return Until(() => !st.Busy && seamLinks() > 0, 30);
        yield return 1.0;
        rows.Add($"INFO S5 seam links A1-A2: {seamLinks()}, streamer focus {st.FocusArea}, loaded {st.LoadedCount}");
        var dest = new Vector3(gA2.xMin + 25f, 0, gA2.center.y);
        yield return Until(() => st.LoadedCount >= 2, 20);
        bool ok = NavMesh.SamplePosition(dest, out var dh, 20f, NavMesh.AllAreas);
        bool acc = ok && a.TryCommandMoveTo(dh.position);
        Check(ok && acc, $"S5 order a member across the A1/A2 border to x={dest.x:0}: " + (acc ? "accepted" : (ok ? "refused: " + a.LastOrderFailure + $" (member at x={a.transform.position.x:0}, seam links {seamLinks()})" : "no NavMesh at the target (A2 not loaded?)")));
        float d0 = Vector3.Distance(a.transform.position, dest);
        Time.timeScale = 3f; yield return 12.0; Time.timeScale = 1f;
        float d1 = Vector3.Distance(a.transform.position, dest);
        Check(!acc || d1 < d0 - 15f, $"S5 member crosses the border: {d0:0} m -> {d1:0} m, now x={a.transform.position.x:0}, still alive {a.IsAlive}");
    }
}
#endif
