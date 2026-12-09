#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

/// <summary>
/// Finds supporters walking in a long single-file line (client report, 08 Dec) in live play:
/// samples every body on the map during the Home day and a Matchday, detects files of 5+ bodies,
/// reports who they are (role, group, task, component) and screenshots the longest one.
/// Bridge: line-walker-probe. Isolated save. Read-only: it changes no behaviour.
/// </summary>
[InitializeOnLoad]
public static class LineWalkerProbe
{
    const string Key = "HM.LineWalkerProbe", Save = "Artifacts/Recovery/line-walker-save.json",
        Report = "Artifacts/Recovery/line-walker-probe.txt", Shots = "Artifacts/Recovery/LineWalkers/";
    static readonly List<string> log = new List<string>();
    static bool running, finished, loadIssued;
    static double deadline;

    static LineWalkerProbe()
    {
        if (SessionState.GetBool(Key, false)) SaveDataInLocal.EditorSaveOverride = Path.GetFullPath(Save);
        EditorApplication.playModeStateChanged += Changed;
        EditorApplication.update += Tick;
    }

    public static void Begin()
    {
        if (EditorApplication.isPlaying) throw new InvalidOperationException("Run from edit mode.");
        Directory.CreateDirectory(Shots);
        foreach (var old in Directory.GetFiles(Shots, "*.png")) File.Delete(old);
        SessionState.SetString(Key + ".old", SaveDataInLocal.EditorSaveOverride ?? "");
        SessionState.SetInt(Key + ".marker", PlayerPrefs.GetInt(GameCacheBootstrap.InstallMarkerKey, -1));
        PlayerPrefs.SetInt(GameCacheBootstrap.InstallMarkerKey, 1);
        SaveDataInLocal.EditorSaveOverride = Path.GetFullPath(Save);
        var data = new PlayerData { PlayerName = "Line Probe", Money = 5000, Fans = 3 };
        RecoveryProgression.Begin(data);
        data.LearnedSelection = data.LearnedMultiSelection = data.LearnedSplitSelection = true;
        data.LearnedMoveOrders = 2;
        foreach (var name in new[] { "Probe One", "Probe Two", "Probe Three", "Probe Four", "Probe Five" })
            data.RecruitedAgents.Add(new AgentData(name, hp: 600, strength: 10, speed: 2.5f));
        HomeTerritorySystem.Ensure(data);
        var hq = data.HomeBuildings.First(b => b.site == 0); hq.level = 1; hq.complete = true;
        SaveDataInLocal.DataSave(data);
        SessionState.SetBool(Key, true);
        File.WriteAllText(Report, "RUNNING " + DateTime.UtcNow.ToString("O"));
        EditorApplication.isPlaying = true;
    }

    static void Changed(PlayModeStateChange state)
    {
        if (!SessionState.GetBool(Key, false)) return;
        if (state == PlayModeStateChange.EnteredPlayMode)
        {
            log.Clear(); shotKeys.Clear(); liveShots = 0; running = finished = false; deadline = EditorApplication.timeSinceStartup + 900;
            CityGameplay.HomeMode = true; LandscapeSceneBuilder.SetGameViewSize("1280x720"); loadIssued = true; SceneManager.LoadScene("Gameplay");
        }
        if (state == PlayModeStateChange.EnteredEditMode)
        {
            SessionState.SetBool(Key, false);
            SaveDataInLocal.EditorSaveOverride = SessionState.GetString(Key + ".old", "");
            int marker = SessionState.GetInt(Key + ".marker", -1);
            if (marker < 0) PlayerPrefs.DeleteKey(GameCacheBootstrap.InstallMarkerKey); else PlayerPrefs.SetInt(GameCacheBootstrap.InstallMarkerKey, marker);
        }
    }

    static bool Ready() => GameData.instance && BattleManager.instance && BattleManager.instance.BattleActive && StadiumMatchdayActivity.Instance && ModernCityHud.Instance;

    static void Tick()
    {
        if (!SessionState.GetBool(Key, false) || !EditorApplication.isPlaying || finished) return;
        if (deadline <= 0) deadline = EditorApplication.timeSinceStartup + 900;
        if (!loadIssued && SceneManager.GetActiveScene().name != "Gameplay") { loadIssued = true; CityGameplay.HomeMode = true; LandscapeSceneBuilder.SetGameViewSize("1280x720"); SceneManager.LoadScene("Gameplay"); }
        if (EditorApplication.timeSinceStartup > deadline) { Finish("watchdog expired"); return; }
        if (running || !Ready()) return;
        running = true;
        var host = new GameObject("Line Walker Probe Runner");
        UnityEngine.Object.DontDestroyOnLoad(host);
        host.AddComponent<HomeVisualTestRunner>().StartCoroutine(Observe(Run()));
    }

    static IEnumerator Observe(IEnumerator routine)
    {
        while (true)
        {
            bool more = false; object current = null;
            try { more = routine.MoveNext(); if (more) current = routine.Current; }
            catch (Exception error) { Finish(error.ToString()); yield break; }
            if (!more) { Finish(null); yield break; }
            yield return current;
        }
    }

    static void Line(string text) { log.Add(text); File.WriteAllLines(Report, log); }

    static void Finish(string error)
    {
        if (finished) return; finished = true;
        if (error != null) log.Add("ERROR " + error);
        log.Add("UTC " + DateTime.UtcNow.ToString("O"));
        File.WriteAllLines(Report, log);
        Time.timeScale = 1;
        EditorApplication.isPlaying = false;
    }

    sealed class Found
    {
        public List<Transform> bodies; public Vector3 centre, axis; public float length, spread, speed; public string who; public float when; public string phase;
    }

    static string Describe(Transform t)
    {
        var e = t.GetComponent<EnemyController>();
        if (e)
        {
            string comp = t.GetComponent<MatchdayMarch>() ? "MatchdayMarch" : e.IsEscorting ? "Escort" : "free";
            return $"{e.MatchdayRole}/{e.MatchdayGroupName ?? e.firmName}/{comp}{(e.isHostile ? "/hostile" : "")}";
        }
        if (t.GetComponent<PedestrianController>()) return "Pedestrian";
        if (t.GetComponent<AgentController>()) return "Crew";
        return t.name;
    }

    /// <summary>Single-file groups: chains of 5+ bodies linked within 3.5 m whose spread across the main axis is tiny.</summary>
    static List<Found> Scan(string phase)
    {
        var all = new List<Transform>();
        foreach (var e in UnityEngine.Object.FindObjectsByType<EnemyController>(FindObjectsSortMode.None))
            if (e && e.isActiveAndEnabled && e.IsAlive && !e.isHostile) all.Add(e.transform);
        foreach (var p in UnityEngine.Object.FindObjectsByType<PedestrianController>(FindObjectsSortMode.None))
            if (p && p.isActiveAndEnabled) all.Add(p.transform);
        int n = all.Count; var parent = Enumerable.Range(0, n).ToArray();
        int Root(int i) { while (parent[i] != i) i = parent[i] = parent[parent[i]]; return i; }
        for (int i = 0; i < n; i++) for (int j = i + 1; j < n; j++)
            {
                var d = all[i].position - all[j].position; d.y = 0;
                if (d.sqrMagnitude < 3.5f * 3.5f) parent[Root(i)] = Root(j);
            }
        var result = new List<Found>();
        foreach (var cluster in Enumerable.Range(0, n).GroupBy(Root).Where(g => g.Count() >= 5))
        {
            var pts = cluster.Select(i => all[i]).ToList();
            var c = pts.Aggregate(Vector3.zero, (s, t) => s + t.position) / pts.Count;
            float xx = 0, xz = 0, zz = 0;
            foreach (var t in pts) { var d = t.position - c; xx += d.x * d.x; xz += d.x * d.z; zz += d.z * d.z; }
            float angle = .5f * Mathf.Atan2(2 * xz, xx - zz);
            var axis = new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle));
            var normal = new Vector3(-axis.z, 0, axis.x);
            float min = float.MaxValue, max = float.MinValue, perp = 0, speed = 0;
            foreach (var t in pts)
            {
                var d = t.position - c; float a = Vector3.Dot(d, axis); min = Mathf.Min(min, a); max = Mathf.Max(max, a);
                perp += Vector3.Dot(d, normal) * Vector3.Dot(d, normal);
                var nav = t.GetComponent<NavMeshAgent>(); if (nav && nav.enabled) speed += nav.velocity.magnitude;
            }
            float spread = Mathf.Sqrt(perp / pts.Count), length = max - min;
            if (length < 7f || spread > .9f || spread > length * .12f) continue;
            string who = string.Join(", ", pts.Select(Describe).GroupBy(s => s).Select(g => $"{g.Count()}x {g.Key}"));
            result.Add(new Found { bodies = pts, centre = c, axis = axis, length = length, spread = spread, speed = speed / pts.Count, who = who, when = Time.time, phase = phase });
        }
        return result;
    }

    static readonly HashSet<string> shotKeys = new HashSet<string>();
    static int liveShots;
    /// <summary>Freezes the game the moment a file of bodies is seen, frames it and screenshots it (one per kind).</summary>
    static IEnumerable<object> Capture(List<Found> found)
    {
        var best = found.Where(f => f.bodies.Count >= 6 && !shotKeys.Contains(f.who.Split('/')[0] + f.bodies.Count / 4)).OrderByDescending(f => f.bodies.Count).FirstOrDefault();
        if (best == null || liveShots >= 4) yield break;
        shotKeys.Add(best.who.Split('/')[0] + best.bodies.Count / 4);
        float scale = Time.timeScale; Time.timeScale = 0;
        CameraPanTouchOnly.Instance?.FocusOn(best.centre);
        yield return new WaitForSecondsRealtime(1.5f);
        string name = $"live-line-{liveShots++}";
        ScreenCapture.CaptureScreenshot(Shots + name + ".png");
        yield return new WaitForSecondsRealtime(.6f);
        Line($"SHOT {name}.png [{best.phase}] {best.bodies.Count} bodies, {best.length:0.0} m long, {best.spread:0.00} m wide: {best.who} at {best.centre}");
        foreach (var t in best.bodies.Take(6)) { var nav = t.GetComponent<NavMeshAgent>(); Line($"   {Describe(t)} dest {(nav && nav.enabled && nav.hasPath ? nav.destination.ToString() : "-")}"); }
        Time.timeScale = scale;
    }

    static IEnumerator Run()
    {
        if (GamePopup.AnyOpen) GamePopup.Instance.Hide();
        CityUiSheets.CloseCurrent();
        var owner = StadiumMatchdayActivity.Instance;
        var data = GameManager.Data;
        var seen = new List<Found>();
        Line($"Home day, matchday started: {owner.HasStarted}");
        // Home day: 50 game seconds at 2x.
        Time.timeScale = 2;
        for (int s = 0; s < 40; s++) { yield return new WaitForSecondsRealtime(1f); var got = Scan("home day"); seen.AddRange(got); foreach (var step in Capture(got)) yield return step; }
        // Matchday: bring it forward and watch the crowds walk in.
        data.HomeMatchdayWait = StadiumMatchdayActivity.FirstMatchdayDelay - 2f;
        float end = Time.realtimeSinceStartup + 20; while (!owner.HasStarted && Time.realtimeSinceStartup < end) yield return null;
        Line($"Matchday started: {owner.HasStarted}");
        if (GamePopup.AnyOpen) GamePopup.Instance.Hide();
        for (int s = 0; s < 90; s++) { yield return new WaitForSecondsRealtime(1f); if (GamePopup.AnyOpen) GamePopup.Instance.Hide(); var got = Scan("matchday"); seen.AddRange(got); foreach (var step in Capture(got)) yield return step; }
        Time.timeScale = 1;

        Line($"Line samples: {seen.Count}");
        foreach (var g in seen.GroupBy(f => f.who).OrderByDescending(g => g.Count()))
        {
            var best = g.OrderByDescending(f => f.bodies.Count).First();
            Line($"LINE x{g.Count()} samples [{best.phase}] {best.bodies.Count} bodies, {best.length:0.0} m long, {best.spread:0.00} m wide, moving {best.speed:0.0} m/s: {g.Key}");
        }
        // Screenshot the longest line that is live right now (or wait for one).
        var cam = CameraPanTouchOnly.Instance;
        int shot = 0;
        for (int tries = 0; tries < 40 && shot < 3; tries++)
        {
            var live = Scan("shot").OrderByDescending(f => f.bodies.Count * f.length).FirstOrDefault();
            if (live == null) { yield return new WaitForSecondsRealtime(1f); continue; }
            cam?.FocusOn(live.centre);
            yield return new WaitForSecondsRealtime(1.2f);
            var again = Scan("shot").OrderByDescending(f => f.bodies.Count * f.length).FirstOrDefault();
            if (again == null) continue;
            string name = $"line-{shot}";
            ScreenCapture.CaptureScreenshot(Shots + name + ".png");
            Line($"SHOT {name}.png: {again.bodies.Count} bodies, {again.length:0.0} m, {again.who}; at {again.centre}");
            foreach (var t in again.bodies.Take(12))
            {
                var nav = t.GetComponent<NavMeshAgent>();
                Line($"   {t.name} {Describe(t)} pos {t.position} dest {(nav && nav.enabled && nav.hasPath ? nav.destination.ToString() : "-")} v {(nav && nav.enabled ? nav.velocity.magnitude : 0):0.0}");
            }
            shot++;
            yield return new WaitForSecondsRealtime(4f);
        }
        if (shot == 0) Line("No live single-file line at screenshot time.");
    }
}
#endif
