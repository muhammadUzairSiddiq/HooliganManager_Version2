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
/// Records one real Home session as a review video: crew control, a rival encounter at the new
/// walk/run speeds, the HQ unlocking Matchday, the briefing, SEND, the raids, the CHASE/HOLD call
/// and the day grade. Everything on screen is the live game (real UI buttons, real actors); the
/// script only plays the player's taps. Captions are burned in. Beats are logged with video times
/// so ffmpeg can cut a short trailer from the full recording.
/// Bridge: showcase-video. Isolated save; restores the editor save afterwards.
/// </summary>
[InitializeOnLoad]
public static class ShowcaseVideo
{
    const string Key = "HM.ShowcaseVideo", Save = "Artifacts/Recovery/Showcase/showcase-save.json",
        Folder = "Artifacts/Recovery/Showcase/", Video = "Artifacts/Recovery/Showcase/full-gameplay.mp4",
        Beats = "Artifacts/Recovery/Showcase/beats.txt", Report = "Artifacts/Recovery/Showcase/showcase-report.txt";
    static readonly List<string> log = new List<string>();
    static bool running, finished;
    static bool loadIssued;
    static double deadline;

    static ShowcaseVideo()
    {
        if (SessionState.GetBool(Key, false)) SaveDataInLocal.EditorSaveOverride = Path.GetFullPath(Save);
        EditorApplication.playModeStateChanged += Changed;
        EditorApplication.update += Tick;
    }

    public static void Begin()
    {
        if (EditorApplication.isPlaying) throw new InvalidOperationException("Run from edit mode.");
        Directory.CreateDirectory(Folder);
        SessionState.SetString(Key + ".old", SaveDataInLocal.EditorSaveOverride ?? "");
        SessionState.SetInt(Key + ".marker", PlayerPrefs.GetInt(GameCacheBootstrap.InstallMarkerKey, -1));
        PlayerPrefs.SetInt(GameCacheBootstrap.InstallMarkerKey, 1);
        SaveDataInLocal.EditorSaveOverride = Path.GetFullPath(Save);
        var data = new PlayerData { PlayerName = "Showcase", Money = 2500, Fans = 3 };
        RecoveryProgression.Begin(data);
        data.LearnedSelection = data.LearnedMultiSelection = data.LearnedSplitSelection = true;
        data.LearnedMoveOrders = 2;
        foreach (var name in new[] { "Brick", "Dex", "Mouse", "Tank", "Sully", "Kev", "Rooster" })
            data.RecruitedAgents.Add(new AgentData(name, hp: 520, strength: 10, speed: 2.5f));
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
            log.Clear(); running = finished = false; deadline = EditorApplication.timeSinceStartup + 1200;
            CityGameplay.HomeMode = true; LandscapeSceneBuilder.SetGameViewSize("1920x1080"); loadIssued = true; SceneManager.LoadScene("Gameplay");
        }
        if (state == PlayModeStateChange.EnteredEditMode)
        {
            SessionState.SetBool(Key, false);
            SaveDataInLocal.EditorSaveOverride = SessionState.GetString(Key + ".old", "");
            int marker = SessionState.GetInt(Key + ".marker", -1);
            if (marker < 0) PlayerPrefs.DeleteKey(GameCacheBootstrap.InstallMarkerKey); else PlayerPrefs.SetInt(GameCacheBootstrap.InstallMarkerKey, marker);
        }
    }

    static bool Ready() => GameData.instance && BattleManager.instance && BattleManager.instance.BattleActive &&
                           StadiumMatchdayActivity.Instance && ModernCityHud.Instance && MatchdayCoach.Instance;

    static void Tick()
    {
        if (!SessionState.GetBool(Key, false) || !EditorApplication.isPlaying || finished) return;
        if (deadline <= 0) deadline = EditorApplication.timeSinceStartup + 900; // survives a domain reload on entering Play mode
        if (!loadIssued && SceneManager.GetActiveScene().name != "Gameplay") { loadIssued = true; CityGameplay.HomeMode = true; LandscapeSceneBuilder.SetGameViewSize("1920x1080"); SceneManager.LoadScene("Gameplay"); }
        if (EditorApplication.timeSinceStartup > deadline) { Finish("Showcase watchdog expired."); return; }
        if (running || !Ready()) return;
        running = true;
        var host = new GameObject("Showcase Runner");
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

    static float VideoTime => GameplayVideoRecorder.Active ? GameplayVideoRecorder.Active.Frames / 30f : 0;
    static string beatName; static float beatStart;
    /// <summary>Starts a captioned beat; the previous one is logged with its video times.</summary>
    static void Beat(string name, string caption)
    {
        EndBeat();
        beatName = name; beatStart = VideoTime;
        GameplayVideoRecorder.Caption = caption;
    }
    static void EndBeat()
    {
        if (beatName == null) return;
        File.AppendAllText(Beats, $"{beatStart:0.00}\t{VideoTime:0.00}\t{beatName}\n");
        beatName = null;
    }
    static void Log(string line) { log.Add(line); File.WriteAllLines(Report, log); }

    static void Finish(string error)
    {
        if (finished) return; finished = true;
        EndBeat();
        if (error != null) log.Add("ERROR " + error);
        if (GameplayVideoRecorder.Active) { log.Add($"VIDEO {Video} {GameplayVideoRecorder.Active.Frames / 30f:0.0}s"); GameplayVideoRecorder.Active.Finish(); }
        log.Add("Feed: " + string.Join(" || ", CityNewsFeed.Recent));
        log.Add("UTC " + DateTime.UtcNow.ToString("O"));
        File.WriteAllLines(Report, log);
        Time.timeScale = 1;
        EditorApplication.isPlaying = false;
    }

    static IEnumerator Until(Func<bool> condition, float seconds)
    {
        float end = Time.realtimeSinceStartup + seconds;
        while (!condition() && Time.realtimeSinceStartup < end) yield return null;
    }
    static IEnumerator Hold(float seconds) { yield return new WaitForSecondsRealtime(seconds); }

    static UnityEngine.UI.Button UiButton(string name, string parent = null) =>
        UnityEngine.Object.FindObjectsByType<UnityEngine.UI.Button>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)
            .FirstOrDefault(b => b.name == name && (parent == null || b.transform.parent && b.transform.parent.name == parent));

    static void Focus(Vector3 at) => CameraPanTouchOnly.Instance?.FocusOn(at);

    static IEnumerator Run()
    {
        if (File.Exists(Beats)) File.Delete(Beats);
        var data = GameManager.Data;
        var battle = BattleManager.instance;
        var owner = StadiumMatchdayActivity.Instance;
        var city = CityGameplay.Instance;
        yield return Until(() => !GuidedCityTutorial.BlocksInput, 20);
        yield return Hold(2f);
        var crew = battle.PlayerAgents.Where(a => a && a.IsAlive).ToList();
        Vector3 home = city ? city.Home : crew[0].transform.position;
        Focus(crew[0].transform.position);
        yield return Hold(1.5f);
        GameplayVideoRecorder.Begin(Video);
        Log($"Crew {crew.Count}, money £{data.Money}");

        // ── 1. The firm ────────────────────────────────────────────────
        Beat("intro", "HOOLIGAN MANAGER · Build your firm. Defend your ground.");
        yield return Hold(5f);
        var selection = AgentSelectionManager.instance;
        Beat("control", "Tap your lads, tap the street: direct RTS control");
        if (selection) { selection.DeselectAll(); foreach (var c in crew.Take(4)) selection.Select(c); }
        yield return Hold(1.2f);
        NavMesh.SamplePosition(crew[0].transform.position + new Vector3(14, 0, 10), out var moveHit, 10f, NavMesh.AllAreas);
        for (int i = 0; i < 4 && i < crew.Count; i++) crew[i].TryCommandMoveTo(moveHit.position + new Vector3((i % 2) * 2.2f, 0, (i / 2) * 2.2f), 1f);
        Focus(moveHit.position);
        yield return Hold(6f);

        // ── 2. Rivals at natural speed; fights spread out ─────────────
        Beat("rivals", "Rivals walk and charge at natural speed now, no slow motion");
        var squad = crew.Take(4).ToList();
        Vector3 lane = moveHit.position + new Vector3(0, 0, 26);
        NavMesh.SamplePosition(lane, out var laneHit, 12f, NavMesh.AllAreas);
        var rivals = new List<EnemyController>();
        for (int i = 0; i < 6; i++)
        {
            var r = battle.SpawnMatchdayFighter(laneHit.position + new Vector3((i % 3) * 1.8f - 1.8f, 0, (i / 3) * 1.8f), "RED LION FIRM", new Color(.8f, .15f, .12f),
                70f, 6f, MatchdayUnitRole.RivalSupporter, "RED LION FIRM", true, true);
            if (r) rivals.Add(r);
        }
        Focus((laneHit.position + moveHit.position) * .5f);
        foreach (var r in rivals) { r.GetComponent<MatchdayMarch>()?.SetConflictActive(true); r.EndEscort(); r.TryBeginEscort(moveHit.position, false); }
        yield return Hold(4f);
        Beat("fight", "Six on four: attackers spread over the defenders, no piles of bodies");
        foreach (var r in rivals) { if (!r) continue; r.isHostile = true; var pick = battle.GetSpreadTarget(r, 40f); if (pick) r.AlertToTarget(pick); }
        foreach (var c in squad) c.CommandAttack();
        yield return Until(() => rivals.Count(r => r && r.IsAlive) <= 1, 30);
        yield return Hold(3f);
        Beat("fallen", "The fallen stay down, then sink away. No standing corpses, no popping");
        yield return Hold(4f);
        foreach (var r in rivals) if (r && r.IsAlive) battle.DespawnMatchdayFighter(r);

        // ── 3. HQ unlocks Matchday ─────────────────────────────────────
        Beat("hq", "Build your HQ: the first Matchday unlocks");
        HomeTerritorySystem.Ensure(data);
        var hq = data.HomeBuildings.First(b => b.site == 0); hq.level = 1; hq.complete = true;
        Vector3 hqPoint = MatchdayRaidDirector.Instance ? MatchdayRaidDirector.Instance.TargetPoint(MatchdayRaidDirector.Target.Headquarters) : home;
        Focus(hqPoint);
        foreach (var c in crew) c.TryCommandMoveTo(c.transform.position, 1f);
        data.HomeMatchdayWait = StadiumMatchdayActivity.FirstMatchdayDelay - 1f;
        yield return Until(() => owner.HasStarted, 25);
        var coach = MatchdayCoach.Instance;
        yield return Until(() => coach.BriefingVisible, 10);
        Beat("briefing", "Matchday briefing: which raid, where, when, how many lads to send");
        yield return Hold(7f);
        Beat("send", "One tap: the nearest free lads go and GUARD the HQ");
        var plan = UiButton("PlanHq");
        if (plan) plan.onClick.Invoke(); else MatchdayCoach.SendToNextThreat();
        yield return Hold(9f);
        Log("Briefing/plan done; guarding HQ: " + MatchdayCoach.CrewGuarding(hqPoint));

        // ── 4. Raids ───────────────────────────────────────────────────
        var raids = MatchdayRaidDirector.Instance;
        for (int wave = 0; wave < MatchdayRaidDirector.Waves; wave++)
        {
            Beat("wait" + wave, "");
            GameplayVideoRecorder.Active.Paused = true; Time.timeScale = 3;
            int target = wave;
            yield return Until(() => data.MatchdayStreet.raidsRepelled + data.MatchdayStreet.raidsLost >= target && !raids.Raids.Any(r => r.choicePending || r.chasing) &&
                                     raids.TryNextThreat(out var soon) && (soon.live || soon.seconds <= MatchdayRaidDirector.WarnLead - 2f), 150);
            Time.timeScale = 1; GameplayVideoRecorder.Active.Paused = false;
            raids.TryNextThreat(out var threat);
            Focus(threat.point);
            Beat("scout" + wave, wave == 2 ? "Final push: two targets at once. Split the crew"
                                           : $"Scout report: {threat.firm} hit your {threat.Where} soon. The strip says what to do");
            yield return Hold(4f);
            if (wave > 0)
            {
                var send = UiButton("Send", "LiveMatchday");
                if (send && send.interactable) send.onClick.Invoke(); else MatchdayCoach.SendToNextThreat();
                Beat("sent" + wave, "SEND: lads take up GUARD before the raid lands");
                yield return Hold(6f);
            }
            GameplayVideoRecorder.Active.Paused = true; Time.timeScale = 3;
            // Resume when the nearest raider is close to its target (the Fighting label flips on as soon as guards stand there).
            yield return Until(() => raids.Raids.Any(r => r.Active && r.lads.Any(l => l && l.IsAlive && CityBusinessSystem.HorizontalDistance(l.transform.position, r.point) < 24f)), 90);
            Time.timeScale = 1; GameplayVideoRecorder.Active.Paused = false;
            var live = raids.Raids.FirstOrDefault(r => r.Active);
            if (live != null) Focus(live.point);
            Beat("raid" + wave, wave == 2 ? "Both targets under attack: every guard matters" : "The raid hits, and your guard holds the ground");
            int settledBefore = data.MatchdayStreet.raidsRepelled + data.MatchdayStreet.raidsLost;
            yield return Until(() => data.MatchdayStreet.raidsRepelled + data.MatchdayStreet.raidsLost > settledBefore || coach.ChoiceVisible, 45);
            if (wave == 2) yield return Until(() => !raids.Raids.Any(r => r.Active) || coach.ChoiceVisible, 40);
            yield return Until(() => coach.ChoiceVisible, 4);
            if (coach.ChoiceVisible)
            {
                Beat("choice" + wave, "Your call: CHASE the runners for cash, or HOLD the ground");
                yield return Hold(4.5f);
                bool chase = wave != 1;
                var pick = UiButton(chase ? "Chase" : "Hold");
                if (pick) pick.onClick.Invoke(); else if (chase) coach.PickChase(); else coach.PickHold();
                Beat("outcome" + wave, chase ? "CHASE: £60 a runner, but the post is empty until they walk back" : "HOLD: the lads stay on guard. Safe, and morale goes up");
                yield return Hold(chase ? 12f : 5f);
            }
            else yield return Hold(4f);
            Log($"Wave {wave + 1}: repelled {data.MatchdayStreet.raidsRepelled}, lost {data.MatchdayStreet.raidsLost}, money £{data.Money}");
        }
        yield return Until(() => CityNewsFeed.Recent.Any(m => m.StartsWith("MATCHDAY GRADE")), 30);
        var grade = CityNewsFeed.Recent.LastOrDefault(m => m.StartsWith("MATCHDAY GRADE")) ?? "";
        Beat("grade", grade.Length > 0 ? grade.Split('·')[0].Trim() + " · " + grade.Split('·')[1].Trim() : "Matchday over: count the cash, rest the lads, go again");
        Focus(hqPoint);
        yield return Hold(6f);
        Beat("outro", "HOOLIGAN MANAGER · Plan. Guard. Decide. Hold your ground.");
        yield return Hold(5f);
        Log("Grade: " + grade);
    }
}
#endif
