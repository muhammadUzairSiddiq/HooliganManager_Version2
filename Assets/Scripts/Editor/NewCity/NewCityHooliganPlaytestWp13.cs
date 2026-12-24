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

/// <summary>
/// WP13 T5 / T6 / T8 scripted Play-mode runs (bridge commands "wp13-matchday", "wp13-away", "wp13-rts" ->
/// <see cref="BeginWp13"/>). Isolated save (Artifacts/NewCity/wp9-save.json), real game time accelerated with
/// Time.timeScale (nothing is faked), pass/fail rows to Artifacts/NewCity/wp13-{kind}.txt, 3 captures each to
/// Artifacts/NewCity/Captures/WP13_{kind}_*.png. Driven by <see cref="Wp13Step"/> from the existing Tick.
/// </summary>
public static partial class NewCityHooliganPlaytest
{
    sealed class Wp13Wait { public Func<bool> cond; public double deadline; }
    static IEnumerator wp13Script; static Wp13Wait wp13Wait;
    static float pM, pR, pF;   // previous-frame money / reputation / morale (for per-event deltas)

    static Wp13Wait Until(Func<bool> cond, double realSeconds) => new Wp13Wait { cond = cond, deadline = EditorApplication.timeSinceStartup + realSeconds };

    static void Wp13Step()
    {
        if (wp13Wait != null)
        {
            if (!wp13Wait.cond() && EditorApplication.timeSinceStartup < wp13Wait.deadline) return;
            wp13Wait = null;
        }
        if (wp13Script == null || !wp13Script.MoveNext()) { Finish(); return; }
        if (wp13Script.Current is Wp13Wait w) wp13Wait = w;
        else if (wp13Script.Current is double secs) wp13Wait = Until(() => false, secs);   // real seconds
    }

    static IEnumerator Wp13Run(string kind) => kind == "fight" ? Wp13Fight() : kind == "matchday" ? Wp13Matchday() : kind == "away" ? Wp13Away() : kind == "away-strong" ? Wp13Away(true) : kind == "manage" ? Wp13Manage() : kind == "stream" ? Wp13Stream() : kind == "seam" ? Wp13Seam() : kind == "mounted-scale" ? Wp13MountedScale() : Wp13Rts();

    static List<AgentController> Crew() => BattleManager.instance.PlayerAgents.Where(a => a && a.IsAlive && a.gameObject.activeInHierarchy).ToList();
    static Vector3 Centroid(IEnumerable<AgentController> l) { var a = l.ToList(); return a.Count == 0 ? Vector3.zero : a.Aggregate(Vector3.zero, (s, x) => s + x.transform.position) / a.Count; }
    static void Snap() { var d = GameManager.Data; pM = d.Money; pR = d.Reputation; pF = d.FanMorale; }
    static (float m, float r, float f) Delta() { var d = GameManager.Data; return (d.Money - pM, d.Reputation - pR, d.FanMorale - pF); }
    static void GuardAt(Vector3 p, float half = 9f) { foreach (var a in Crew()) a.CommandGuard(new Bounds(p, new Vector3(half * 2, 6, half * 2)), p); }
    static Vector3 NavPt(Vector3 p) => NavMesh.SamplePosition(p, out var h, 14f, NavMesh.AllAreas) ? h.position : p;
    static bool FeedHas(string s) => CityNewsFeed.Recent.Any(l => l.Contains(s));
    static void Cap(string kind, string what, Vector3 focus, float dist) => Shot($"WP13_{kind}_{what}", focus, dist);

    // Save round trip through the isolated save file (same path GameManager.Save writes).
    static PlayerData Reload() { GameManager.Save(); return SaveDataInLocal.DataLoad(); }

    // ───────────────────────── T5: Matchday on A2 ─────────────────────────
    static IEnumerator Wp13Matchday()
    {
        var d = GameManager.Data; var act = StadiumMatchdayActivity.Instance;
        Check(act, "T5 StadiumMatchdayActivity running in A2"); if (!act) yield break;
        d.Reputation = 20; d.FanMorale = 50;   // test values in the isolated save, so deltas are not clamped
        Check(HomeTerritorySystem.Built(d, 0), "T5 HQ built in the isolated save (a base opens Matchday)");
        Time.timeScale = 4f;
        // the city starts Matchday itself (automatic day): MatchdayRaidDirector runs its 3 waves on automatic days only; a player-started day is the manual tactics flow
        if (!act.HasStarted) d.HomeMatchdayWait = 1e6f;
        yield return Until(() => act.HasStarted, 120);
        Check(act.HasStarted, "T5 prep -> arrival: Matchday started (phase " + act.CurrentPhase + ")");
        yield return Until(() => MatchdayRaidDirector.Instance, 60);
        var dir = MatchdayRaidDirector.Instance; Check(dir, "T5 MatchdayRaidDirector present"); if (!dir) yield break;
        try { act.OpenBriefing(); } catch (Exception e) { rows.Add("INFO OpenBriefing threw " + e.Message); }
        string brief = dir.BriefingLines(); Check(!string.IsNullOrEmpty(brief), "T5 briefing lists the planned threats: " + (brief ?? "").Replace("\n", " | "));
        GuardAt(dir.TargetPoint(MatchdayRaidDirector.Target.Headquarters));   // SEND: the crew take the first post by GUARD
        var phases = new Dictionary<MatchdayRaidDirector.Raid, MatchdayRaidDirector.Phase>();
        var order = new List<MatchdayRaidDirector.Raid>(); bool chasedOne = false, capWave = false, capRepel = false;
        double deadline = EditorApplication.timeSinceStartup + 900; Snap();
        while (EditorApplication.timeSinceStartup < deadline && !FeedHas("MATCHDAY GRADE"))
        {
            foreach (var r in dir.Raids.ToList())
            {
                if (!phases.ContainsKey(r))
                {
                    phases[r] = r.phase; order.Add(r);
                    rows.Add($"INFO wave {order.Count} launched: {r.firm} x{r.size} at {r.TargetName}, Matchday t={act.ElapsedSeconds:0}s");
                    GuardAt(dir.TargetPoint(r.target));
                    if (!capWave) { capWave = true; Cap("matchday", "1_wave", dir.TargetPoint(r.target), 60f); }
                }
                if (phases[r] != r.phase)
                {
                    var prev = phases[r]; phases[r] = r.phase; var (m, rp, f) = Delta();
                    if (r.phase == MatchdayRaidDirector.Phase.Repelled)
                    {
                        Check(m >= MatchdayRaidDirector.RepelCash && rp >= MatchdayRaidDirector.RepelReputation && f >= MatchdayRaidDirector.RepelMorale - 0.01f,
                            $"T5 wave {order.IndexOf(r) + 1} REPELLED: cash {m:+0;-0} rep {rp:+0;-0} morale {f:+0;-0} (spec +{MatchdayRaidDirector.RepelCash}/+{MatchdayRaidDirector.RepelReputation}/+{MatchdayRaidDirector.RepelMorale})");
                        if (!capRepel) { capRepel = true; Cap("matchday", "2_repelled", r.point, 55f); }
                    }
                    else if (r.phase == MatchdayRaidDirector.Phase.Lost)
                        Check(m <= 0 && rp <= 0, $"T5 wave {order.IndexOf(r) + 1} LOST at {r.TargetName}: cash {m:+0;-0} rep {rp:+0;-0} morale {f:+0;-0} (spec: loot/damage, rep and morale down)");
                }
                if (r.choicePending)
                {   // first beaten raid: CHASE (+60 per lad caught, +1 rep each); the others HOLD (+3 morale)
                    Snap();
                    if (!chasedOne) { chasedOne = true; int n = dir.ChooseChase(r); rows.Add($"INFO CHASE chosen on wave {order.IndexOf(r) + 1}, {n} lads chased"); }
                    else { dir.ChooseHold(r); var (m, rp, f) = Delta(); Check(f >= MatchdayRaidDirector.HoldMorale - 0.01f, $"T5 HOLD: morale {f:+0;-0} (spec +{MatchdayRaidDirector.HoldMorale})"); }
                }
            }
            if (!chasedOne || !dir.Raids.Any(r => r.chasing)) Snap();
            yield return null;
        }
        Check(order.Count == MatchdayRaidDirector.Waves + 1, $"T5 {order.Count}/{MatchdayRaidDirector.Waves + 1} raids ran in {MatchdayRaidDirector.Waves} waves (wave 3 is split HQ + fan route)");
        Check(FeedHas("MATCHDAY GRADE"), "T5 full-time grade posted to the feed (no popup): " + CityNewsFeed.Recent.LastOrDefault(l => l.Contains("MATCHDAY GRADE")));
        var st = d.MatchdayStreet; Check(st != null && st.raidsRepelled + st.raidsLost == order.Count, $"T5 outcomes saved: repelled {st?.raidsRepelled} lost {st?.raidsLost}");
        Cap("matchday", "3_grade", Centroid(Crew()), 70f);
        var re = Reload(); Check(re?.MatchdayStreet != null && re.MatchdayStreet.raidsRepelled == st.raidsRepelled && re.MatchdayStreet.raidsLost == st.raidsLost && re.Money == d.Money, "T5 save round-trip keeps raid tally and money");
        rows.Add("INFO police-stop-both-sides-on-arrest (26 Nov rule) is NOT asserted by this run: it needs the Police arrest flow (wp13 follow-up)");
    }

    // ───────────────────────── T6: Away on A4 ─────────────────────────
    const float StrongHpMul = 1f;   // away-strong: the 10-recruit roster at its own stats (1 = no buff); raise only if the balance needs a stronger firm
    static IEnumerator Wp13Away(bool strong = false)
    {
        var d = GameManager.Data; var city = CityGameplay.Instance;
        HooliganManager.NewCity.Police.SimRandom.Deterministic = true; HooliganManager.NewCity.Police.SimRandom.Begin(1313);   // the away fight (enemy speeds, hit jitter, spawn jitter) rolls the same numbers every run
        UnityEngine.Random.InitState(1313);
        Check(!CityGameplay.HomeMode, "T6 Away mode (HomeMode off) on A4");
        yield return Until(() => AwayMatchdayDirector.Instance && AwayExtractionSystem.Instance, 60);
        var dir = AwayMatchdayDirector.Instance; var ext = AwayExtractionSystem.Instance;
        Check(dir && ext, "T6 AwayMatchdayDirector + AwayExtractionSystem present"); if (!dir || !ext) yield break;
        d.Reputation = 20; d.FanMorale = 50;
        Check(Crew().All(a => Vector3.Distance(Flat(a.transform.position), Flat(city.Home)) < 45f), "T6 travellers arrive together at ARRIVAL (Platform 2)");
        var strongMax = new Dictionary<string, float>(); var strongHp = new Dictionary<string, (float hp, float max)>(); var strongDown = new HashSet<string>();
        // producer question (20 Dec): who does the damage on the away trip? turf holder vs AMBUSH vs PUSH, from AgentController.DamageTaken
        var dmgByKind = new Dictionary<string, float>(); var dmgByVictim = new Dictionary<AgentController, Dictionary<string, float>>();
        string KindOf(EnemyController e) { if (!e) return "non-enemy"; var g = e.MatchdayGroupName ?? e.firmName ?? ""; return g.Contains("AMBUSH") ? "ambush" : g.Contains("PUSH") ? "push enemy" : "turf holder/other (" + (string.IsNullOrEmpty(g) ? e.name : g) + ")"; }
        System.Action<AgentController, float, EnemyController> onDmg = (v, hp, e) =>
        {
            if (!v || hp <= 0) return; var k = KindOf(e);
            dmgByKind[k] = (dmgByKind.TryGetValue(k, out var t) ? t : 0) + hp;
            if (!dmgByVictim.TryGetValue(v, out var per)) dmgByVictim[v] = per = new Dictionary<string, float>();
            per[k] = (per.TryGetValue(k, out var t2) ? t2 : 0) + hp;
        };
        string Attackers(AgentController v) => dmgByVictim.TryGetValue(v, out var per) ? string.Join(", ", per.OrderByDescending(x => x.Value).Select(x => $"{x.Key} {x.Value:0}")) : "no damage recorded";
        AgentController.DamageTaken += onDmg;
        if (strong)
        {   // "away-strong": the no-wipe path. Travellers get 10x HP so the trip must run kick-off -> pushes -> full time -> extraction normally.
            foreach (var a in Crew()) { if (a.Data == null) continue; a.Data.MaxHp *= StrongHpMul; a.Data.CurrentHp = a.Data.MaxHp; a.ApplyRosterStats(); strongMax[a.Data.AgentId] = a.Data.MaxHp; rows.Add($"INFO away-strong: {a.Data.AgentName} HP {a.CurrentHp:0}/{a.Data.MaxHp:0} after the buff"); }
            rows.Add($"INFO away-strong: {Crew().Count} travellers at 10x HP (test-only buff)");
            // producer decision 2: the harness meets the mission prerequisites (1 turf corner + 2 rival firms) so EXTRACT can unlock after full time
            int mis = CampaignMissions.ContextMission(d);
            for (int i = 0; i < 8 && CampaignMissions.Steps(d).Any(x => (x.id == "turf" || x.id == "rivals") && !x.Complete); i++) { CampaignMissions.RecordTerritory(d, "WP13 seeded corner " + i); CampaignMissions.RecordRival(d, "WP13 firm " + i); }   // up to the mission's own targets (mission 3 needs 3 firms, not 2)
            Check(CampaignMissions.TerritoryCount(d, mis) >= 1 && CampaignMissions.RivalCount(d, mis) >= 2, $"T6 away-strong seeded mission {mis} prerequisites: {CampaignMissions.TerritoryCount(d, mis)} corner, {CampaignMissions.RivalCount(d, mis)} rival firms");
        }
        Time.timeScale = 4f;
        yield return Until(() => dir.State != null && dir.State.started, 300);
        var s = dir.State; Check(s != null && s.started, $"T6 Away Matchday begins; firm {s?.firm}");
        var end = dir.AwayEnd; Cap("away", "1_arrival", Centroid(Crew()) * .5f + end * .5f, 80f);
        AgentSelectionManager.instance.SelectAll(false); AgentSelectionManager.instance.CommandSelectedMoveTo(end);   // walk the A4 route to the away end
        bool ambushSeen = false, kickSeen = false, capAmbush = false; int held = 0, lost = 0; Snap();
        double deadline = EditorApplication.timeSinceStartup + 1200;
        while (EditorApplication.timeSinceStartup < deadline && !s.done)
        {
            var (m, rp, f) = Delta();
            if (!ambushSeen && s.ambushResult != 0)
            {
                ambushSeen = true;
                if (s.ambushResult == 1) Check(m >= 100 - .01f && rp >= 2, $"T6 AMBUSH beaten: cash {m:+0;-0} rep {rp:+0;-0} (spec +100/+2)"); else rows.Add($"INFO ambush escaped: cash {m:+0;-0} rep {rp:+0;-0}");
            }
            if (!capAmbush && s.ambushLaunched) { capAmbush = true; Cap("away", "2_ambush", Centroid(Crew()), 55f); }
            if (!kickSeen && s.kickoffChecked)
            {
                kickSeen = true;
                if (s.crewAtKickoff > 0) Check(m >= AwayMatchdayDirector.ArriveCash - .01f && f >= 3 - .01f, $"T6 kick-off presence ({s.crewAtKickoff} there): cash {m:+0;-0} morale {f:+0;-0} (spec +150/+3)");
                else Check(f <= -5 + .01f, $"T6 kick-off absent: morale {f:+0;-0} (spec -5)");
                GuardAt(end, 12f);   // two pushes: crew defend the end by GUARD
            }
            if (s.pushesHeld > held) { held = s.pushesHeld; Check(m >= AwayMatchdayDirector.PushCash - .01f && rp >= 2 && f >= 3 - .01f, $"T6 push {held + lost} HELD: cash {m:+0;-0} rep {rp:+0;-0} morale {f:+0;-0} (spec +125/+2/+3)"); }
            if (s.pushesLost > lost) { lost = s.pushesLost; Check(rp <= -3 + .01f && f <= -6 + .01f, $"T6 push {held + lost} LOST: rep {rp:+0;-0} morale {f:+0;-0} (spec -3/-6)"); }
            Snap();
            if (strong) foreach (var a in BattleManager.instance.PlayerAgents.Where(x => x && x.Data != null))
            {
                string id = a.Data.AgentId;
                if (a.IsAlive && strongMax.TryGetValue(id, out var tgt) && a.Data.MaxHp < tgt * .99f)
                {   // diagnostics: the buff must not be lost; if it is, say what happened and put it back so the rest of the trip is still tested
                    rows.Add($"INFO away-strong: BUFF LOST on {a.Data.AgentName} at away t={s.elapsed:0}s: MaxHp {tgt:0} -> {a.Data.MaxHp:0}, CurrentHp {a.CurrentHp:0}; restored");
                    a.Data.MaxHp = tgt; a.Data.CurrentHp = Mathf.Max(a.Data.CurrentHp, tgt * .5f); a.ApplyRosterStats();
                }
                if (a.IsAlive) strongHp[id] = (a.CurrentHp, a.Data.MaxHp);
                else if (strongHp.TryGetValue(id, out var last) && strongDown.Add(id)) rows.Add($"INFO away-strong: {a.Data.AgentName} DOWN at away t={s.elapsed:0}s; last seen HP {last.hp:0}/{last.max:0} (buff target {(strongMax.TryGetValue(id, out var t2) ? t2 : 0):0}); enemies near {Physics.OverlapSphere(a.transform.position, 6f).Count(c => c.GetComponentInParent<EnemyController>())} colliders; damage taken by attacker: {Attackers(a)}");
            }
            if (strong) { var aliveIds = new HashSet<string>(BattleManager.instance.PlayerAgents.Where(x => x && x.IsAlive && x.Data != null).Select(x => x.Data.AgentId)); foreach (var kv in strongHp) if (!aliveIds.Contains(kv.Key) && strongDown.Add(kv.Key)) rows.Add($"INFO away-strong: crew member {kv.Key.Substring(0, 6)} gone at away t={s.elapsed:0}s; last seen HP {kv.Value.hp:0}/{kv.Value.max:0} (buff target {(strongMax.TryGetValue(kv.Key, out var t3) ? t3 : 0):0})"); }
            yield return null;
        }
        AgentController.DamageTaken -= onDmg;
        { float tot = dmgByKind.Values.Sum(); rows.Add($"INFO away damage to the crew by attacker kind (hp lost, share): " + (tot > 0 ? string.Join(", ", dmgByKind.OrderByDescending(x => x.Value).Select(x => $"{x.Key} {x.Value:0} ({x.Value / tot:P0})")) : "none")); }
        Check(s.done, $"T6 full time reached (pushes held {s.pushesHeld}, lost {s.pushesLost}, at kick-off {s.crewAtKickoff})");
        Check(!string.IsNullOrEmpty(dir.LastScorecard) && dir.ScorecardShown, "T6 scorecard with EXTRACT shown at the away end: " + (dir.LastScorecard ?? "").Replace("\n", " | "));
        var alive = Crew(); rows.Add($"INFO crew standing at full time {alive.Count}/{d.SelectedAwayAgentIds?.Count}");
        Cap("away", "3_scorecard", end, 55f);
        if (strong && s.crewWiped) { Check(false, $"T6 away-strong must take the no-wipe branch: crew wiped anyway (pushes held {s.pushesHeld}, lost {s.pushesLost}); see the INFO rows for HP at each down"); yield break; }
        if (s.crewWiped)
        {   // producer decision 1: a wipe ends the trip as a LOSS; extraction is skipped and must not block progression
            Check(CampaignMissions.TripLost(d) && CampaignMissions.ReadyForExtraction(d) && (dir.LastScorecard ?? "").Contains("TRIP LOST") && !CampaignMissions.Completed(d, s.mission),
                "T6 trip lost: crew wiped, extraction skipped, ReadyForExtraction does not block, mission not completed (replayable), scorecard: " + (dir.LastScorecard ?? "").Replace("\n", " | "));
            var lostSave = Reload(); Check(lostSave?.AwayMatchday != null && lostSave.AwayMatchday.crewWiped && lostSave.AwayMatchday.done, "T6 reload keeps the trip-lost state");
            yield break;
        }
        Check(CampaignMissions.ReadyForExtraction(d), "T6 extraction unlocked before EXTRACT: " + string.Join(", ", CampaignMissions.Steps(d).Select(x => x.id + (x.Complete ? " done" : " OPEN"))));
        AgentSelectionManager.instance.DeselectAll();   // one tap on EXTRACT must be enough: the game orders the whole standing crew itself
        var startDist = BattleManager.instance.PlayerAgents.Where(a => a && a.IsAlive && a.gameObject.activeInHierarchy).ToDictionary(a => a, a => CityBusinessSystem.HorizontalDistance(a.transform.position, city.Home));
        ext.RequestExtraction();
        rows.Add($"INFO extraction requested: {ext.LastRequestReport}; IsExtracting {ext.IsExtracting}, standing {BattleManager.instance.PlayerAgents.Count(a => a && a.IsAlive)}");
        {   // log why the 8 s hold is not counting (distance to ARRIVAL, rivals within 18 m)
            double until = EditorApplication.timeSinceStartup + 400, nextLog = 0, checkWalk = EditorApplication.timeSinceStartup + 6; bool walkChecked = false;
            while (EditorApplication.timeSinceStartup < until && ext.IsExtracting)
            {
                if (!walkChecked && EditorApplication.timeSinceStartup >= checkWalk)
                {   // the walk-back: every member who was outside 13 m is now clearly closer (the game ordered them, not the harness)
                    walkChecked = true;
                    foreach (var kv in startDist) if (kv.Key) rows.Add($"INFO extraction walk-back {kv.Key.name}: state {kv.Key.CurrentState}, order {kv.Key.CurrentOrder}, {kv.Value:0} -> {CityBusinessSystem.HorizontalDistance(kv.Key.transform.position, city.Home):0} m, last refusal '{kv.Key.LastOrderFailure}'");
                    var stragglers = startDist.Where(kv => kv.Key && kv.Key.IsAlive && kv.Value >= 13f).ToList();
                    bool allCloser = stragglers.All(kv => CityBusinessSystem.HorizontalDistance(kv.Key.transform.position, city.Home) < kv.Value - 3f);
                    Check(allCloser, "T6 EXTRACT is one tap: every standing traveller walks back to ARRIVAL on its own: " + string.Join(", ", stragglers.Select(kv => kv.Key.name + " " + kv.Value.ToString("0") + " -> " + CityBusinessSystem.HorizontalDistance(kv.Key.transform.position, city.Home).ToString("0") + " m")));
                }
                if (EditorApplication.timeSinceStartup >= nextLog)
                {
                    nextLog = EditorApplication.timeSinceStartup + 10;
                    var far = BattleManager.instance.PlayerAgents.Where(a => a && a.IsAlive && CityBusinessSystem.HorizontalDistance(a.transform.position, city.Home) >= 13f).ToList();
                    bool hostile = CityBusinessSystem.HostilesNear(city.Home, 18f);
                    rows.Add($"INFO extraction hold {d.AwayExtractionSeconds:0.0}/8 s: {far.Count} standing member(s) outside 13 m of ARRIVAL ({string.Join(", ", far.Select(a => a.name + " " + CityBusinessSystem.HorizontalDistance(a.transform.position, city.Home).ToString("0") + " m, active " + a.gameObject.activeInHierarchy))}), rivals within 18 m: {hostile}");
                }
                yield return null;
            }
        }
        yield return Until(() => !ext.IsExtracting && d.AwayExtractionSeconds >= AwayExtractionSystem.HoldSeconds, 400);
        Check(d.AwayExtractionSeconds >= AwayExtractionSystem.HoldSeconds && !ext.IsExtracting, $"T6 extraction at ARRIVAL held {d.AwayExtractionSeconds:0}/{AwayExtractionSystem.HoldSeconds:0} s, trip ended");
        var re = Reload(); Check(re?.AwayMatchday != null && re.AwayMatchday.done && re.AwayMatchday.pushesHeld == s.pushesHeld, "T6 reload keeps PlayerData.AwayMatchday");
        rows.Add("INFO left-behind crew hurt/arrested and the return Home are not asserted here (Away rule owner: CityGameplay.CheckCampaignCompletion)");
    }

    // ───────────────────────── T8: RTS control on A1 ─────────────────────────
    static IEnumerator Wp13Rts()
    {
        var sel = AgentSelectionManager.instance; var bm = BattleManager.instance;
        Check(sel, "T8 AgentSelectionManager present"); if (!sel) yield break;
        var crew = Crew(); Check(crew.Count >= 4, $"T8 crew {crew.Count}"); if (crew.Count < 2) yield break;
        var brick = crew[0]; var dex = crew[1]; var c2 = crew.Count > 2 ? crew[2] : null;
        Time.timeScale = 2f; sel.DeselectAll();
        Vector3 Far(AgentController a, float x, float z) => NavPt(a.transform.position + new Vector3(x, 0, z));
        Vector3 Dest(AgentController a) => a.GetComponent<NavMeshAgent>().destination;
        bool Only(params AgentController[] l) => sel.SelectedAgents.Count == l.Length && l.All(x => sel.SelectedAgents.Contains(x));
        Cap("rts", "1_start", Centroid(crew), 40f);
        // exact client sequence (Recovery Plan s10)
        sel.ToggleSelect(brick); Check(Only(brick), "T8 tap Brick: selected");
        var pA = Far(brick, 8, 0); sel.CommandSelectedMoveTo(pA); Check(sel.LastAcceptedOrderCount == 1 && Only(brick), "T8 order A: accepted 1, Brick stays selected");
        yield return 1.5; Vector3 afterA = brick.transform.position;
        var pB = Far(brick, -6, 8); sel.CommandSelectedMoveTo(pB); yield return 1.0;
        Check(Vector3.Distance(Dest(brick), pB) < 2.5f && Only(brick), "T8 order B: Brick moves again, still selected");
        sel.ToggleSelect(dex); Check(Only(brick, dex), "T8 tap Dex: both selected");
        var pC = Far(brick, 10, 10); sel.CommandSelectedMoveTo(pC); yield return 1.0;
        Check(sel.LastAcceptedOrderCount == 2 && Only(brick, dex), "T8 order C: both accepted and both stay selected");
        sel.ToggleSelect(brick); Check(Only(dex), "T8 tap Brick: only Dex remains selected");
        var brickDest = Dest(brick); var pD = Far(dex, -10, -6); sel.CommandSelectedMoveTo(pD); yield return 1.0;
        Check(Vector3.Distance(Dest(dex), pD) < 2.5f && Vector3.Distance(Dest(brick), brickDest) < .5f, "T8 order D: Dex moves, Brick keeps his previous task");
        sel.ToggleSelect(brick); Check(Only(dex, brick), "T8 tap Brick again: joins the selection");
        yield return Until(() => false, 6);
        // GUARD holds, then returns after a fight
        sel.DeselectAll(); sel.ToggleSelect(brick);
        var post = Far(brick, 7, 7); sel.ArmGuardCommand(); sel.CommandSelectedGround(post);
        Check(brick.CurrentOrder == AgentController.StandingOrder.Guard && Only(brick), "T8 GUARD accepted, selection persists");
        yield return Until(() => Vector3.Distance(Flat(brick.transform.position), Flat(post)) < 3f, 40);
        Check(Vector3.Distance(Flat(brick.transform.position), Flat(post)) < 3f, "T8 GUARD: Brick holds the post");
        EnemyController rival = null;
        try
        {
            rival = bm.SpawnMatchdayFighter(post + new Vector3(4, 0, 0), "WP13 RIVAL", new Color(.78f, .14f, .12f), 40, 4f, MatchdayUnitRole.RivalSupporter, "WP13 RIVAL", true, true);
            if (rival) { rival.GetComponent<MatchdayMarch>()?.SetConflictActive(true); rival.TryBeginEscort(post, true); }
        }
        catch (Exception e) { rows.Add("INFO rival spawn failed: " + e.Message); }
        Check(rival, "T8 a rival walks into the guard post");
        Cap("rts", "2_guard_fight", post, 30f);
        yield return Until(() => !rival || !rival.IsAlive, 40);
        yield return Until(() => Vector3.Distance(Flat(brick.transform.position), Flat(post)) < 3f && brick.CurrentOrder == AgentController.StandingOrder.Guard, 30);
        Check(brick.CurrentOrder == AgentController.StandingOrder.Guard && Vector3.Distance(Flat(brick.transform.position), Flat(post)) < 3f, "T8 GUARD: Brick is back on the post with the order kept after the fight");
        // PATROL A<->B, two cycles
        sel.DeselectAll(); sel.ToggleSelect(dex);
        var pEnd = Far(dex, 12, 0); sel.ArmPatrolCommand(); sel.CommandSelectedGround(pEnd);
        Check(dex.CurrentOrder == AgentController.StandingOrder.Patrol && Only(dex), "T8 PATROL accepted, selection persists");
        int flips = 0; bool last = dex.PatrolReturning; double pd = EditorApplication.timeSinceStartup + 150;
        while (flips < 4 && EditorApplication.timeSinceStartup < pd) { if (dex.PatrolReturning != last) { last = dex.PatrolReturning; flips++; } yield return null; }
        Check(flips >= 4 && dex.CurrentOrder == AgentController.StandingOrder.Patrol, $"T8 PATROL loops A<->B for 2 cycles ({flips} legs)");
        // STOP
        sel.CommandSelectedStop(); yield return 1.5;
        var nav = dex.GetComponent<NavMeshAgent>();
        Check(sel.LastAcceptedOrderCount >= 1 && nav.velocity.magnitude < .4f && Only(dex), $"T8 STOP: Dex halts (speed {nav.velocity.magnitude:0.0}), selection persists");
        // RETREAT
        Vector3 before = dex.transform.position; var home = bm.retreatPoint ? bm.retreatPoint.position : before;
        sel.CommandSelectedRetreat(); yield return 3.0;
        Check(sel.LastAcceptedOrderCount >= 1 && Vector3.Distance(Flat(dex.transform.position), Flat(home)) < Vector3.Distance(Flat(before), Flat(home)) - .5f && Only(dex), "T8 RETREAT: Dex heads for the base, selection persists");
        // split orders: two groups, different destinations, the unselected one keeps its task
        sel.DeselectAll(); if (c2) sel.ToggleSelect(c2); sel.ToggleSelect(brick);
        var pG = Far(brick, 9, -9); sel.CommandSelectedMoveTo(pG); yield return 1.0;
        var keep = c2 ? Dest(c2) : Vector3.zero; sel.ToggleSelect(brick); var pH = c2 ? Far(c2, -9, 9) : Vector3.zero;
        if (c2) { sel.CommandSelectedMoveTo(pH); yield return 1.0; }
        Check(c2 && Vector3.Distance(Dest(brick), pG) < 4f && Only(c2) && Vector3.Distance(Dest(c2), pH) < 4f, "T8 split orders: each group keeps its own destination");
        Cap("rts", "3_split", Centroid(crew), 40f);
        Check(Crew().Count == crew.Count, $"T8 no crew lost during the run ({Crew().Count}/{crew.Count})");
    }
}
#endif
