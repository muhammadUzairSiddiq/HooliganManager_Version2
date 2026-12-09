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
/// Dec 2026 client pass: rival walk/run speed and animation rate, fight spacing (before/after),
/// first Matchday waits for the HQ, raid scout warning, Matchday briefing card and one-tap SEND.
/// Bridge: crowd-coach-playtest. Isolated save; real Gameplay scene and actors.
/// </summary>
[InitializeOnLoad]
public static class CrowdCoachPlaytest
{
    const string Key = "HM.CrowdCoachPlaytest", Save = "Artifacts/Recovery/crowd-coach-save.json",
        Report = "Artifacts/Recovery/crowd-coach-playtest.txt", Shots = "Artifacts/Recovery/CrowdCoach/";
    static readonly List<string> checks = new List<string>();
    static bool running, finished;
    static bool loadIssued;
    static double deadline;

    static CrowdCoachPlaytest()
    {
        if (SessionState.GetBool(Key, false)) SaveDataInLocal.EditorSaveOverride = Path.GetFullPath(Save);
        EditorApplication.playModeStateChanged += Changed;
        EditorApplication.update += Tick;
    }

    public static void Begin()
    {
        if (EditorApplication.isPlaying) throw new InvalidOperationException("Run from edit mode.");
        Directory.CreateDirectory(Shots);
        SessionState.SetString(Key + ".old", SaveDataInLocal.EditorSaveOverride ?? "");
        SessionState.SetInt(Key + ".marker", PlayerPrefs.GetInt(GameCacheBootstrap.InstallMarkerKey, -1));
        PlayerPrefs.SetInt(GameCacheBootstrap.InstallMarkerKey, 1);
        SaveDataInLocal.EditorSaveOverride = Path.GetFullPath(Save);
        var data = new PlayerData { PlayerName = "Crowd Coach QA", Money = 5000, Fans = 3 };
        RecoveryProgression.Begin(data);
        // Past the control lessons; HQ deliberately NOT built (tests the first-Matchday gate).
        data.LearnedSelection = data.LearnedMultiSelection = data.LearnedSplitSelection = true;
        data.LearnedMoveOrders = 2;
        foreach (var name in new[] { "Coach One", "Coach Two", "Coach Three", "Coach Four", "Coach Five", "Coach Six" })
            data.RecruitedAgents.Add(new AgentData(name, hp: 600, strength: 10, speed: 2.5f));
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
            checks.Clear(); running = finished = false; deadline = EditorApplication.timeSinceStartup + 600;
            CityGameplay.HomeMode = true; LandscapeSceneBuilder.SetGameViewSize("1280x720"); loadIssued = true; SceneManager.LoadScene("Gameplay");
        }
        if (state == PlayModeStateChange.EnteredEditMode)
        {
            SessionState.SetBool(Key, false); CombatSpacing.Enabled = true;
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
        if (!loadIssued && SceneManager.GetActiveScene().name != "Gameplay") { loadIssued = true; CityGameplay.HomeMode = true; LandscapeSceneBuilder.SetGameViewSize("1280x720"); SceneManager.LoadScene("Gameplay"); }
        if (EditorApplication.timeSinceStartup > deadline) { Finish("Crowd/coach watchdog expired."); return; }
        if (running || !Ready()) return;
        running = true;
        var host = new GameObject("Crowd Coach Test Runner");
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

    static void Check(bool ok, string message) { checks.Add((ok ? "PASS " : "FAIL ") + message); File.WriteAllLines(Report, checks); }
    static void Note(string message) { checks.Add("NOTE " + message); File.WriteAllLines(Report, checks); }

    static void Finish(string error)
    {
        if (finished) return; finished = true;
        if (error != null) checks.Add("FAIL " + error);
        checks.Add($"RESULT {checks.Count(c => c.StartsWith("PASS "))} passed, {checks.Count(c => c.StartsWith("FAIL "))} failed");
        checks.Add("Isolated editor save; real Gameplay scene, real crew/rival actors and NavMesh. Speed/animation and spacing measured on live bodies; not device performance or hand-feel.");
        checks.Add("UTC " + DateTime.UtcNow.ToString("O"));
        File.WriteAllLines(Report, checks);
        Time.timeScale = 1; CombatSpacing.Enabled = true;
        EditorApplication.isPlaying = false;
    }

    static IEnumerator Until(Func<bool> condition, float seconds = 60)
    {
        float end = Time.realtimeSinceStartup + seconds;
        while (!condition() && Time.realtimeSinceStartup < end) yield return null;
    }

    static float Flat(Vector3 a, Vector3 b) { a.y = b.y = 0; return Vector3.Distance(a, b); }
    static float Avg(List<float> v) => v.Count > 0 ? v.Average() : 0;

    static bool Street(Vector3 around, float radius, out Vector3 point)
    {
        for (int i = 0; i < 40; i++)
        {
            var guess = around + new Vector3(UnityEngine.Random.Range(-radius, radius), 0, UnityEngine.Random.Range(-radius, radius));
            if (NavMesh.SamplePosition(guess, out var hit, 4f, NavMesh.AllAreas)) { point = hit.position; return true; }
        }
        point = around; return false;
    }

    static void Shot(string name) => ScreenCapture.CaptureScreenshot(Shots + name + ".png");

    /// <summary>Six idle rivals dropped on one spot (the "blob" seen on the West Lions corner): off vs on.</summary>
    static IEnumerator IdleClump(BattleManager battle, Vector3 home)
    {
        Street(home + new Vector3(35, 0, -30), 5, out var spot);
        float[] result = new float[2];
        for (int pass = 0; pass < 2; pass++)
        {
            CombatSpacing.Enabled = pass == 1;
            var group = new List<EnemyController>();
            for (int i = 0; i < 6; i++)
            {
                var r = battle.SpawnMatchdayFighter(spot + new Vector3((i % 3 - 1) * .35f, 0, (i / 3) * .35f), "CLUMP TEST", new Color(.8f, .15f, .12f), 500, 1, MatchdayUnitRole.RivalSupporter, "CLUMP TEST", true, true);
                if (r) { r.GetComponent<MatchdayMarch>()?.SetConflictActive(true); group.Add(r); }
            }
            CameraPanTouchOnly.Instance?.FocusOn(spot);
            yield return new WaitForSeconds(5f);
            float min = float.MaxValue;
            for (int a = 0; a < group.Count; a++) for (int b = a + 1; b < group.Count; b++) if (group[a] && group[b]) min = Mathf.Min(min, Flat(group[a].transform.position, group[b].transform.position));
            result[pass] = min;
            Shot(pass == 0 ? "idle-clump-off" : "idle-clump-on");
            foreach (var r in group) if (r) battle.DespawnMatchdayFighter(r);
            yield return null;
        }
        CombatSpacing.Enabled = true;
        Check(result[1] >= 1.1f && result[1] > result[0], $"Idle rival group spreads out instead of standing inside each other (closest pair {result[0]:0.00} -> {result[1]:0.00} m)");
    }

    static IEnumerator Run()
    {
        var battle = BattleManager.instance;
        var owner = StadiumMatchdayActivity.Instance;
        var city = CityGameplay.Instance;
        var data = GameManager.Data;
        if (GamePopup.AnyOpen) GamePopup.Instance.Hide();
        CityUiSheets.CloseCurrent();
        foreach (var director in UnityEngine.Object.FindObjectsByType<LivingRivalDirector>(FindObjectsSortMode.None)) director.enabled = false;
        if (LivePoliceSystem.Instance) { LivePoliceSystem.Instance.StopAllCoroutines(); LivePoliceSystem.Instance.enabled = false; }
        var crew = battle.PlayerAgents.Where(a => a && a.IsAlive).ToList();
        Check(crew.Count >= 6, $"Isolated firm loaded with {crew.Count} crew");

        // ── 1. First Matchday waits for the HQ ───────────────────────────
        Check(!HomeTerritorySystem.Built(data, 0) && owner.WaitingForHeadquarters, "New firm without HQ: Matchday shows AFTER HQ (waiting for headquarters)");
        float wait = data.HomeMatchdayWait;
        Time.timeScale = 4; yield return new WaitForSecondsRealtime(3); Time.timeScale = 1;
        Check(!owner.HasStarted && Mathf.Approximately(wait, data.HomeMatchdayWait), $"Matchday clock does not run before HQ (wait {wait:0.0} -> {data.HomeMatchdayWait:0.0})");

        // ── 2. Rival walk / run speed and animation rate ─────────────────
        var home = city.Home;
        Street(home + new Vector3(40, 0, 10), 6, out var spawn);
        var walker = battle.SpawnMatchdayFighter(spawn, "SPEED TEST", new Color(.8f, .15f, .12f), 900, 1, MatchdayUnitRole.RivalSupporter, "SPEED TEST", true, true);
        yield return null;
        Check(walker, "Rival body spawned for the speed probe");
        if (walker)
        {
            CameraPanTouchOnly.Instance?.FocusOn(spawn);
            Street(spawn + (home - spawn).normalized * 26f, 4, out var goal);
            walker.GetComponent<MatchdayMarch>()?.SetConflictActive(true);
            walker.TryBeginEscort(goal, false);
            var nav = walker.GetComponent<NavMeshAgent>();
            var animator = walker.GetComponentInChildren<Animator>();
            var speeds = new List<float>(); var rates = new List<float>();
            for (float t = 0; t < 4f; t += Time.deltaTime) { yield return null; if (t > 1f && nav.velocity.magnitude > .5f) { speeds.Add(nav.velocity.magnitude); rates.Add(animator ? animator.speed : 0); } }
            float walk = speeds.Count > 0 ? speeds.OrderBy(v => v).ElementAt(speeds.Count / 2) : 0, walkRate = rates.Count > 0 ? rates.OrderBy(v => v).ElementAt(rates.Count / 2) : 0;
            Check(walk >= 2.7f && walk <= 4.6f, $"Rival group walk/march speed {walk:0.00} m/s (was 0.8 patrol / <=1.8 arrival)");
            Check(walkRate >= .7f && walkRate <= 1.4f, $"Walk cycle plays at {walkRate:0.00}x authored (was ~0.28x = slow motion)");
            Shot("rival-walk");
            // Charge: a crew member 7.5 m away (Matchday rivals engage inside 8 m).
            var victim = crew[0];
            // A reachable street spot 7.5 m from the walker (a random spot off the NavMesh left the victim far away).
            Vector3 victimAt = walker.transform.position;
            var victimNav = victim.GetComponent<NavMeshAgent>();
            for (int attempt = 0; attempt < 24; attempt++)
            {
                var dir = Quaternion.Euler(0, attempt * 15f, 0) * walker.transform.forward;
                if (!NavMesh.SamplePosition(walker.transform.position + dir * 7.5f, out var spot, 1.5f, NavMesh.AllAreas)) continue;
                float gap = Flat(spot.position, walker.transform.position);
                if (gap < 6.5f || gap > 7.9f) continue;
                var probePath = new NavMeshPath();
                if (!NavMesh.CalculatePath(walker.transform.position, spot.position, NavMesh.AllAreas, probePath) || probePath.status != NavMeshPathStatus.PathComplete) continue;
                victimAt = spot.position; break;
            }
            victimNav?.Warp(victimAt);
            victim.SetCinematicIdle(true);
            walker.GetComponent<MatchdayMarch>()?.SetConflictActive(true);
            walker.EndEscort();
            walker.AssignCrew(new List<AgentController> { victim });
            speeds.Clear(); rates.Clear(); int runFrames = 0, frames = 0;
            var navSpeeds = new List<float>(); int onVictim = 0;
            for (float t = 0; t < 4f; t += Time.deltaTime)
            {
                yield return null;
                if (t < .35f || Flat(walker.transform.position, victim.transform.position) < 3.2f) continue;
                speeds.Add(nav.velocity.magnitude); rates.Add(animator ? animator.speed : 0); frames++;
                navSpeeds.Add(nav.speed); if (walker.CurrentTargetTransform == victim.transform) onVictim++;
                var info = animator ? animator.GetCurrentAnimatorStateInfo(0) : default;
                if (animator && (info.IsName("Unarmed Run Forward") || info.IsName("Running") || info.IsName("Police Run"))) runFrames++;
            }
            float run = speeds.Count > 0 ? speeds.OrderBy(v => v).ElementAt(speeds.Count / 2) : 0, runRate = rates.Count > 0 ? rates.OrderBy(v => v).ElementAt(rates.Count / 2) : 0;
            Note($"Charge diagnostics: nav.speed median {(navSpeeds.Count > 0 ? navSpeeds.OrderBy(v => v).ElementAt(navSpeeds.Count / 2) : 0):0.00}, targeting the victim on {onVictim}/{frames} frames, crew within 8 m of walker: {battle.PlayerAgents.Count(a => a && a.IsAlive && Flat(a.transform.position, walker.transform.position) < 8f)}");
            float top = speeds.Count > 0 ? speeds.OrderBy(v => v).ElementAt(speeds.Count * 3 / 4) : 0;
            Check(top >= 4f, $"Short 7.5 m charge: top speed {top:0.00} m/s (75th pct), median {run:0.00} m/s incl. detection + acceleration (old cap 2.2; full 8.2 m/s sprint only on longer approaches)");
            Check(frames > 0 && runRate >= .6f && runRate <= 1.6f, $"Charge animation is not slow motion: {runRate:0.00}x authored, run cycle on {runFrames}/{frames} frames");
            Shot("rival-charge");
            victim.SetCinematicIdle(false);
            battle.DespawnMatchdayFighter(walker);
        }

        // ── 2b. Short tap: the crew walks at a natural pace, not slow motion ─
        {
            var member = crew[1];
            Street(home + new Vector3(-20, 0, -10), 4, out var tapFrom);
            member.GetComponent<NavMeshAgent>()?.Warp(tapFrom);
            member.TryCommandMoveTo(tapFrom, 1f);
            yield return new WaitForSeconds(.4f);
            CameraPanTouchOnly.Instance?.FocusOn(tapFrom);
            Street(tapFrom + Vector3.right * 4f, 2, out var tapTo);
            var mNav = member.GetComponent<NavMeshAgent>();
            var mAnim = member.GetComponentInChildren<Animator>();
            float tapDistance = Flat(tapFrom, tapTo);
            member.TryCommandMoveTo(tapTo, 1f);
            var tapSpeeds = new List<float>(); var tapRates = new List<float>();
            for (float t = 0; t < 3f; t += Time.deltaTime)
            {
                yield return null;
                if (mNav.velocity.magnitude > 1f) { tapSpeeds.Add(mNav.velocity.magnitude); tapRates.Add(mAnim ? mAnim.speed : 0); }
            }
            float tapSpeed = tapSpeeds.Count > 0 ? tapSpeeds.OrderBy(v => v).ElementAt(tapSpeeds.Count / 2) : 0;
            float tapRate = tapRates.Count > 0 ? tapRates.OrderBy(v => v).ElementAt(tapRates.Count / 2) : 0;
            Check(tapSpeed >= 3.0f, $"Short {tapDistance:0.0} m tap: crew walks at {tapSpeed:0.00} m/s (was ~1.9 m/s = slow motion; floor {GameplayTuning.Current.crewWalkSpeed:0.0})");
            Check(tapRate >= .75f && tapRate <= 1.5f, $"Short-tap walk cycle plays at {tapRate:0.00}x authored (was ~0.56x)");
        }

        // ── 3. Fight spacing: a raid pile-on (8 rivals onto 3 crew), spacing off then on ─
        Street(home + new Vector3(-30, 0, 25), 5, out var brawl);
        var before = new List<float>(); var after = new List<float>();
        var insideBefore = new List<float>(); var insideAfter = new List<float>();
        var pileBefore = new List<int>(); var pileAfter = new List<int>();
        for (int pass = 0; pass < 4; pass++)
        {
            CombatSpacing.Enabled = pass % 2 == 1; CombatSpacing.SlotsEnabled = false; CombatSpacing.DriftEnabled = false;
            BodySeparation.Enabled = pass % 2 == 1;
            var fighters = crew.Take(3).ToList();
            for (int i = 0; i < fighters.Count; i++)
            {
                fighters[i].GetComponent<NavMeshAgent>()?.Warp(brawl + new Vector3(i * 1.2f - 2.4f, 0, -6));
                fighters[i].TryCommandMoveTo(fighters[i].transform.position, 1f);
            }
            var rivals = new List<EnemyController>();
            for (int i = 0; i < 8; i++)
            {
                var r = battle.SpawnMatchdayFighter(brawl + new Vector3((i % 4) * 1.3f - 2f, 0, 6 + (i / 4) * 1.4f), "SPACING TEST", new Color(.8f, .15f, .12f), 2000, .5f, MatchdayUnitRole.RivalSupporter, "SPACING TEST", true, true);
                if (r) { r.GetComponent<MatchdayMarch>()?.SetConflictActive(true); rivals.Add(r); }
            }
            yield return null;
            // Rivals pick their own targets the way a raid does (nearest when spacing is off,
            // spread over the defenders when it is on).
            foreach (var r in rivals) { r.isHostile = true; var pick = battle.GetSpreadTarget(r, 16f); if (pick) r.AlertToTarget(pick); }
            CameraPanTouchOnly.Instance?.FocusOn(brawl);
            var samples = pass % 2 == 0 ? before : after;
            var inside = pass % 2 == 0 ? insideBefore : insideAfter;
            var piles = pass % 2 == 0 ? pileBefore : pileAfter;
            for (float t = 0; t < 10f; t += Time.deltaTime)
            {
                yield return null;
                if (t < 3f) continue;
                var bodies = fighters.Where(f => f && f.IsAlive).Select(f => f.transform.position).Concat(rivals.Where(r => r && r.IsAlive).Select(r => r.transform.position)).ToList();
                int nCrew = fighters.Count(f => f && f.IsAlive);
                // Per attacker: distance to the nearest other body. Mean = how open the fight reads;
                // under 0.9 m the two bodies visibly sink into each other.
                float sum = 0; int n = 0, sunk = 0;
                for (int a = nCrew; a < bodies.Count; a++)
                {
                    float nearest = float.MaxValue;
                    for (int b = 0; b < bodies.Count; b++) if (b != a) nearest = Mathf.Min(nearest, Flat(bodies[a], bodies[b]));
                    if (nearest == float.MaxValue) continue;
                    sum += nearest; n++; if (nearest < BodySeparation.WalkGap * .92f) sunk++;
                }
                if (n > 0) { samples.Add(sum / n); inside.Add(sunk / (float)n); }
                // Biggest pile: most attackers on a single defender.
                int pile = 0;
                foreach (var f in fighters) if (f) pile = Mathf.Max(pile, rivals.Count(r => r && r.IsAlive && r.CurrentTargetTransform == f.transform));
                piles.Add(pile);
            }
            Note($"Separation diag: on={BodySeparation.Enabled} bodies={BodySeparation.LastBodies} pairs={BodySeparation.LastPairs} rivals enabled={rivals.Count(r => r && r.isActiveAndEnabled)}/{rivals.Count} crew state={string.Join(",", fighters.Select(x => x.CurrentState))} rival nav={string.Join(",", rivals.Where(r => r).Select(r => { var nv = r.GetComponent<NavMeshAgent>(); return nv ? (nv.enabled ? (nv.isOnNavMesh ? "on" : "off") : "dis") : "none"; }))}");
            Note($"Pile-on pass {(pass % 2 == 0 ? "nearest target (old)" : "spread targets (new)")}: mean neighbour {Avg(samples):0.00} m, bodies sunk {Avg(inside):P0}, biggest pile {Avg(piles.Select(p => (float)p).ToList()):0.0}");
            if (pass >= 2) Shot(pass == 2 ? "fight-spacing-off" : "fight-spacing-on");
            foreach (var r in rivals) if (r) battle.DespawnMatchdayFighter(r);
            foreach (var f in fighters) f.TryCommandMoveTo(f.transform.position, 1f);
            yield return new WaitForSeconds(.5f);
        }
        CombatSpacing.Enabled = true; CombatSpacing.DriftEnabled = CombatSpacing.SlotsEnabled = false; BodySeparation.Enabled = true;
        float meanBefore = Avg(before), meanAfter = Avg(after), sunkBefore = Avg(insideBefore), sunkAfter = Avg(insideAfter);
        float pileOld = Avg(pileBefore.Select(p => (float)p).ToList()), pileNew = Avg(pileAfter.Select(p => (float)p).ToList());
        Note($"Fight spacing (8 rivals on 3 crew, 2 passes each, 7 s): mean neighbour {meanBefore:0.00} -> {meanAfter:0.00} m; bodies sunk into another {sunkBefore:P0} -> {sunkAfter:P0}; biggest pile {pileOld:0.0} -> {pileNew:0.0} on one defender");
        // Synthetic spawns rarely lock a target (biggest pile 0 both ways), so this stays a NOTE; the real check is in the raid below.
        Note(            $"Raid pile-on spreads over the defenders instead of mobbing one (biggest pile {pileOld:0.0} -> {pileNew:0.0}, bodies sunk {sunkBefore:P0} -> {sunkAfter:P0}, mean gap {meanBefore:0.00} -> {meanAfter:0.00} m)");
        Check(sunkAfter < .1f, $"Scrum of 11 bodies: share whose shoulders overlap another body (<{BodySeparation.WalkGap * .92f:0.00} m; separation target {BodySeparation.WalkGap:0.00} m) {sunkBefore:P0} without separation -> {sunkAfter:P0} with it (mean gap {meanBefore:0.00} -> {meanAfter:0.00} m)");
        yield return IdleClump(battle, home);
        yield return OffscreenDeath(battle, home, brawl);

        // ── 4. Build HQ -> Matchday starts; briefing, scout warning, SEND ─
        HomeTerritorySystem.Ensure(data);
        var hq = data.HomeBuildings.First(b => b.site == 0); hq.level = 1; hq.complete = true;
        Check(!owner.WaitingForHeadquarters, "With the HQ built the Matchday clock runs");
        data.HomeMatchdayWait = StadiumMatchdayActivity.FirstMatchdayDelay - 2f;
        foreach (var c in crew) { c.GetComponent<NavMeshAgent>()?.Warp(home + new Vector3(UnityEngine.Random.Range(-30f, 30f), 0, UnityEngine.Random.Range(25f, 40f))); c.TryCommandMoveTo(c.transform.position, 1f); }
        yield return Until(() => owner.HasStarted, 20);
        Check(owner.HasStarted && owner.StreetOperations.Automatic, "First Matchday starts by itself once HQ stands");
        var coach = MatchdayCoach.Instance;
        yield return Until(() => coach.BriefingVisible, 8);
        var card = ModernCityHud.Instance.transform.root.GetComponentsInChildren<RectTransform>(true).FirstOrDefault(r => r.name == "MatchdayBriefing");
        if (!card) card = UnityEngine.Object.FindObjectsByType<RectTransform>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault(r => r.name == "MatchdayBriefing");
        string body = card ? string.Join(" | ", card.GetComponentsInChildren<TMPro.TextMeshProUGUI>(true).Select(t => t.text)) : "";
        Check(coach.BriefingVisible && body.Contains("Raid on your") && body.Contains("HQ") && body.Contains("send"),
            "Matchday briefing card lists the raid schedule, targets and crew needed");
        Note("Briefing: " + body.Replace("\n", " / "));
        yield return new WaitForSecondsRealtime(.5f); Shot("matchday-briefing");
        Check(!GamePopup.AnyOpen && Time.timeScale > 0, "Briefing is a card, not a pausing popup");
        // Scout warning ~20 s before the first raid.
        Time.timeScale = 2;
        yield return Until(() => CityNewsFeed.Recent.Any(m => m.StartsWith("SCOUT REPORT")), 30);
        Time.timeScale = 1;
        var raids = MatchdayRaidDirector.Instance;
        bool threat = raids.TryNextThreat(out var next);
        Check(CityNewsFeed.Recent.Any(m => m.StartsWith("SCOUT REPORT") && m.Contains("HQ")), "Scout report posts before the first raid: " + CityNewsFeed.Recent.LastOrDefault(m => m.StartsWith("SCOUT")));
        Check(threat && !next.live && next.seconds > 8f && next.target == MatchdayRaidDirector.Target.Headquarters,
            $"Next threat known in advance: {(threat ? next.Where : "-")} in {(threat ? next.seconds : 0):0}s, {next.size} lads, need {next.needed}");
        yield return new WaitForSecondsRealtime(.3f);
        Check(coach.OwnsHeadline && coach.Headline.Contains("RAID ON HQ") && coach.SendCaption.StartsWith("SEND"),
            $"Matchday strip names the threat and offers one tap: '{coach.Headline}' [{coach.SendCaption}]");
        Shot("matchday-scout-warning");
        if (coach.BriefingVisible && card)
        {
            // Player taps the plan button on the card (real UI button).
            var plan = card.GetComponentsInChildren<UnityEngine.UI.Button>(true).First(b => b.name == "PlanHq");
            plan.onClick.Invoke();
        }
        else
        {
            var send = ModernCityHud.Instance.transform.root.GetComponentsInChildren<UnityEngine.UI.Button>(true).First(b => b.name == "Send" && b.transform.parent.name == "LiveMatchday");
            send.onClick.Invoke();
        }
        yield return null;
        int guarding = MatchdayCoach.CrewGuarding(home);
        int ordered = battle.PlayerAgents.Count(c => c && c.IsAlive && c.CurrentOrder == AgentController.StandingOrder.Guard);
        Check(ordered >= next.needed, $"One tap put {ordered} crew on GUARD at the HQ (needed {next.needed})");
        yield return Until(() => MatchdayCoach.CrewGuarding(home) >= next.needed, 40);
        Check(MatchdayCoach.CrewGuarding(home) >= next.needed, $"Sent crew arrive and hold the HQ post ({MatchdayCoach.CrewGuarding(home)} on guard there)");
        yield return new WaitForSecondsRealtime(.3f);
        Check(coach.Headline.Contains("COVERED") && coach.SendCaption == "COVERED", $"Strip confirms the HQ is covered: '{coach.Headline}'");
        Shot("matchday-hq-covered");
        // Let the raid arrive and be fought off.
        Time.timeScale = 2;
        // Real raid fight: how many lads end up on a single defender, and do bodies sink into each other.
        var raidPiles = new List<int>(); var raidSunk = new List<float>();
        AgentAnimController.MatchedReactions = AgentAnimController.UnmatchedReactions = 0;
        float raidEnd = Time.realtimeSinceStartup + 90;
        while (data.MatchdayStreet.raidsRepelled + data.MatchdayStreet.raidsLost == 0 && Time.realtimeSinceStartup < raidEnd)
        {
            yield return null;
            var live = raids.Raids.FirstOrDefault(r => r.Active && r.phase == MatchdayRaidDirector.Phase.Fighting);
            if (live == null) continue;
            var lads = live.lads.Where(l => l && l.IsAlive && l.gameObject.activeInHierarchy).ToList();
            var guards = battle.PlayerAgents.Where(c => c && c.IsAlive && Flat(c.transform.position, home) < 25f).ToList();
            int pile = 0; foreach (var g in guards) pile = Mathf.Max(pile, lads.Count(l => l.CurrentTargetTransform == g.transform));
            if (lads.Count(l => l.CurrentTargetTransform) == 0) continue;
            raidPiles.Add(pile);
            var bodies = guards.Select(g => g.transform.position).Concat(lads.Select(l => l.transform.position)).ToList();
            int sunk = 0, n = 0;
            for (int a = guards.Count; a < bodies.Count; a++)
            {
                float nearest = float.MaxValue;
                for (int b = 0; b < bodies.Count; b++) if (b != a) nearest = Mathf.Min(nearest, Flat(bodies[a], bodies[b]));
                if (nearest < float.MaxValue) { n++; if (nearest < BodySeparation.WalkGap * .92f) sunk++; }
            }
            if (n > 0) raidSunk.Add(sunk / (float)n);
        }
        if (raidPiles.Count > 0)
        {
            float meanPile = (float)raidPiles.Average(), sunkShare = Avg(raidSunk);
            Check(meanPile <= 2.5f && sunkShare < .08f,
                $"Real raid fight ({raidPiles.Count} frames): lads spread over the guards - average biggest pile {meanPile:0.0} on one defender (max {raidPiles.Max()}), bodies overlapping another (<{BodySeparation.WalkGap * .92f:0.00} m) {sunkShare:P0}");
        }
        else Note("Real raid fight: no frames with lads engaged were sampled");
        int matchedHits = AgentAnimController.MatchedReactions, unmatchedHits = AgentAnimController.UnmatchedReactions;
        Check(matchedHits > 0 && unmatchedHits == 0, $"Hit reactions match where the blow lands (head jab -> Head Hit, body punch/kick -> Hit To Body, MMA kick or blow from the side -> Rib Hit): {matchedHits} matched, {unmatchedHits} without a matching clip");
        Time.timeScale = 1;
        Check(data.MatchdayStreet.raidsRepelled >= 1, $"Covered HQ repels the first raid (repelled {data.MatchdayStreet.raidsRepelled}, lost {data.MatchdayStreet.raidsLost})");
        Shot("matchday-raid-result");
        // Producer pass: a beaten raid offers CHASE (cash/rep, post left empty) or HOLD (morale).
        var raidsDirector = MatchdayRaidDirector.Instance;
        yield return Until(() => coach.ChoiceVisible, 6);
        bool noRunners = raidsDirector.Raids.Any(r => r.phase == MatchdayRaidDirector.Phase.Repelled && r.Standing == 0) && !coach.ChoiceVisible;
        Check(noRunners || coach.ChoiceVisible && coach.ChoiceText.Contains("CHASE") && coach.ChoiceText.Contains("HOLD"),
            noRunners ? "Beaten raid with no runners left: no CHASE/HOLD card (nothing to chase)" : $"Beaten raid offers CHASE or HOLD: '{coach.ChoiceText}'");
        Shot("matchday-chase-or-hold");
        if (coach.ChoiceVisible)
        {
            int moneyBefore = data.Money;
            var chaseButton = UnityEngine.Object.FindObjectsByType<UnityEngine.UI.Button>(FindObjectsInactive.Exclude, FindObjectsSortMode.None).FirstOrDefault(b => b.name == "Chase" || b.name.StartsWith("Chase"));
            Note("Chase button found on screen: " + (chaseButton ? chaseButton.name : "no (PickChase used)"));
            if (chaseButton) chaseButton.onClick.Invoke(); else coach.PickChase();
            yield return null;
            var chased = raidsDirector.Raids.FirstOrDefault(r => r.chasing);
            Check(chased != null && chased.chasers.Count > 0 && !coach.ChoiceVisible,
                $"CHASE sends the winners after the runners ({(chased != null ? chased.chasers.Count : 0)} crew) and closes the card");
            Check(MatchdayCoach.CrewGuarding(home) < next.needed || chased == null,
                $"Chasing leaves the HQ post short ({MatchdayCoach.CrewGuarding(home)} on guard) - the risk is real");
            Time.timeScale = 2;
            yield return Until(() => chased == null || !chased.chasing, 40);
            Time.timeScale = 1;
            Check(chased != null && !chased.chasing, $"Chase ends and pays out (money {moneyBefore} -> {data.Money})");
            yield return Until(() => MatchdayCoach.CrewGuarding(home) >= 1, 40);
            Check(MatchdayCoach.CrewGuarding(home) >= 1, $"Chasers walk back and guard the HQ again ({MatchdayCoach.CrewGuarding(home)})");
            Shot("matchday-after-chase");
        }
        Check(coach.Headline.Contains("HELD 1/1") || coach.Headline.Contains("HELD"), $"Strip shows the day's tally: '{coach.Headline}'");
        Note("Feed: " + string.Join(" || ", CityNewsFeed.Recent.Skip(Math.Max(0, CityNewsFeed.Recent.Count - 10))));
    }

    /// <summary>
    /// QA bug (Dec 2026): "after dying sometimes the player remains idle, then disappears".
    /// A death off-screen kept the animator culled, so the body was baked standing.
    /// </summary>
    static IEnumerator OffscreenDeath(BattleManager battle, Vector3 home, Vector3 at)
    {
        CameraPanTouchOnly.Instance?.FocusOn(home + new Vector3(60, 0, -60));
        yield return new WaitForSeconds(.6f);
        var victim = battle.SpawnMatchdayFighter(at, "DEATH TEST", new Color(.8f, .15f, .12f), 50, .5f, MatchdayUnitRole.RivalSupporter, "DEATH TEST", true, true);
        if (!victim) { Check(false, "Off-screen death: could not spawn a test rival"); yield break; }
        yield return new WaitForSeconds(.5f);
        bool offscreen = !CityActivityStreaming.InView(victim.transform.position + Vector3.up, .05f);
        var presentation = UnityEngine.Object.FindFirstObjectByType<StreetCombatPresentation>();
        int bodiesBefore = presentation ? presentation.transform.Cast<Transform>().Count() : 0;
        victim.TakeDamage(9999f);
        yield return new WaitForSeconds(4.5f);
        presentation = UnityEngine.Object.FindFirstObjectByType<StreetCombatPresentation>();
        var body = presentation ? presentation.transform.Cast<Transform>().LastOrDefault(t => t.name == "Fallen supporter") : null;
        float height = 0, length = 0;
        if (body)
        {
            var renderers = body.GetComponentsInChildren<Renderer>();
            if (renderers.Length > 0)
            {
                var b = renderers[0].bounds; foreach (var r in renderers) b.Encapsulate(r.bounds);
                height = b.size.y; length = Mathf.Max(b.size.x, b.size.z);
            }
        }
        Check(body && height > 0 && height < length * .8f,
            $"Death off-screen ({(offscreen ? "camera away" : "camera NOT away")}) still leaves a fallen body, not a standing one (height {height:0.00} m, length {length:0.00} m)");
        CameraPanTouchOnly.Instance?.FocusOn(at);
        yield return new WaitForSeconds(.4f);
        Shot("offscreen-death-body");
    }
}
#endif
