using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.AI;
using HooliganManager.NewCity;
using HooliganManager.UIKit;

/// <summary>Saved progress of the Away Matchday for the current Away chapter.</summary>
[Serializable]
public sealed class AwayMatchdayState
{
    public int mission;
    public float elapsed;
    public bool started, ambushLaunched, kickoffChecked, done;
    public bool crewWiped;          // every traveller went down: the trip ends as a LOSS (no extraction needed, mission replayable)
    public int ambushResult;        // 0 pending, 1 beaten, 2 escaped
    public int crewAtKickoff, pushesLaunched, pushesHeld, pushesLost;
    public string firm;
}

/// <summary>
/// The Away Matchday (Assets/HOOLIGAN.md §4, AWAY = ATTACK): your travellers walk from ARRIVAL to the
/// away end before kick-off, the home firm ambushes them on the way, then pushes on the away end twice
/// during the match. Full time posts one scorecard and unlocks extraction. Every outcome is saved and
/// feeds money, reputation and morale. Story is told by the home firm's named leader in the feed.
/// </summary>
public sealed class AwayMatchdayDirector : MonoBehaviour
{
    // Clock (seconds of Away play): start, ambush, kick-off, two pushes, full time.
    public const float StartAt = 20f, AmbushAt = 45f, KickoffAt = 110f, FullTimeAt = 250f;
    static readonly float[] PushAt = { 140f, 195f };
    public const float EndRadius = 15f;
    const float EngageRadius = 10f, OccupySeconds = 12f, RetreatShare = .4f;
    public const int ArriveCash = 150, AmbushCash = 100, PushCash = 125;

    sealed class Group
    {
        public string kind;                 // "AMBUSH" or "PUSH"
        public Vector3 point, origin;
        public readonly List<EnemyController> lads = new List<EnemyController>();
        public readonly List<int> lives = new List<int>();
        public int size;
        public float occupied, launchedAt, resolvedAt = -1;
        public bool resolved;
        public int Standing
        {
            get
            {
                int n = 0;
                for (int i = 0; i < lads.Count; i++)
                    if (lads[i] && lads[i].IsAlive && lads[i].LifeRevision == lives[i] && lads[i].gameObject.activeInHierarchy) n++;
                return n;
            }
        }
    }

    public static AwayMatchdayDirector Instance { get; private set; }
    readonly List<Group> groups = new List<Group>();
    Transform endMarker;
    TextMeshPro endLabel;
    float nextTick, nextSave; bool stallLogged;
    public string LastScorecard { get; private set; }

    void Awake() { Instance = this; }
    void OnDestroy() { if (Instance == this) Instance = null; }

    static int Mission => CampaignMissions.MissionForDestination(GameManager.Data?.LastSelectedDestination);
    public AwayMatchdayState State
    {
        get
        {
            var d = GameManager.Data;
            if (d == null) return null;
            int mission = Mission;
            if (d.AwayMatchday == null || d.AwayMatchday.mission != mission) d.AwayMatchday = new AwayMatchdayState { mission = mission };
            return d.AwayMatchday;
        }
    }
    public bool Running => State != null && State.started && !State.done;
    public bool Done => State != null && State.done;
    public Vector3 AwayEnd
    {
        get
        {
            var city = CityGameplay.Instance;
            return city && city.Locations != null && city.Locations.Length > 5 ? city.Locations[5] : transform.position;
        }
    }
    string EndName
    {
        get
        {
            var city = CityGameplay.Instance;
            return city && city.LocationNames != null && city.LocationNames.Length > 5 ? city.LocationNames[5] : "AWAY END";
        }
    }
    string Leader => RivalVoice.Leader(State.firm);

    /// <summary>One concrete instruction for the HUD objective body.</summary>
    public string Instruction
    {
        get
        {
            var s = State;
            if (s == null || !s.started) return "Your travellers have arrived. The match starts shortly.";
            if (s.done) return LastScorecard ?? "Away Matchday played. Extract at ARRIVAL.";
            if (s.elapsed < KickoffAt) return $"Get your travellers to the {EndName} before kick-off ({Mathf.CeilToInt(KickoffAt - s.elapsed)}s). Watch for an ambush.";
            if (s.elapsed < FullTimeAt) return $"Hold the {EndName}: put members on GUARD there. {s.pushesHeld} push(es) held, {s.pushesLost} lost.";
            return "Full time.";
        }
    }

    void Update()
    {
        if (CityGameplay.HomeMode || GuidedCityTutorial.CombatSuppressed || Time.deltaTime <= 0) return;
        var battle = BattleManager.instance;
        var s = State;
        if (!battle || !battle.BattleActive || s == null || s.mission < 2 || s.done)
        {
            if (s != null && s.started && !s.done && !stallLogged)
            {
                stallLogged = true;   // diagnostics: the trip cannot advance once the battle loop has stopped
                Debug.LogWarning($"[AwayDiag] trip stalled at elapsed {s.elapsed:0.0}s: battle {(battle ? (battle.BattleActive ? "active" : "inactive") : "missing")}, travellers standing {Travellers().Length}, ambush {s.ambushResult}, kick-off checked {s.kickoffChecked}");
            }
            UpdateLabel(); return;
        }
        if (s.started && !wipeHandled && Travellers().Length == 0) { HandleWipe(); UpdateLabel(); return; }   // safety net: never stall without a crew
        s.elapsed += Time.deltaTime;
        UpdateLabel();
        if (Time.time < nextTick) return;
        nextTick = Time.time + .5f;
        if (!s.started && s.elapsed >= StartAt) Begin();
        if (!s.started) return;
        if (!endMarker) BuildAwayEnd(); // resumed trip: rebuild the penned away end
        if (!s.ambushLaunched && s.elapsed >= AmbushAt) LaunchAmbush();
        if (!s.kickoffChecked && s.elapsed >= KickoffAt) Kickoff();
        if (s.pushesLaunched < PushAt.Length && s.elapsed >= PushAt[s.pushesLaunched]) LaunchPush();
        for (int i = groups.Count - 1; i >= 0; i--) Tick(groups[i]);
        if (s.elapsed >= FullTimeAt && !groups.Any(g => !g.resolved)) FullTime();
        if (Time.time >= nextSave) { nextSave = Time.time + 6f; GameManager.Save(); }
    }

    // ── Story beats ──────────────────────────────────────────────────────
    void Begin()
    {
        var s = State;
        s.started = true;
        s.firm = PickFirm();
        BuildAwayEnd();
        News($"AWAY MATCHDAY · {RivalVoice.Crew(s.firm)} know you're in town. Walk to the {EndName} before kick-off.");
        GameFeedback.Emit(GameFeedbackEvent.CommandBlocked);
        CityCrowd.Play(CityCrowd.Kit.Home, CityCrowd.CrowdAction.Clap, 8f);   // crowd actions: the walk-out is applauded
        GameManager.Save();
    }

    void LaunchAmbush()
    {
        var s = State;
        s.ambushLaunched = true;
        var crew = Travellers();
        if (crew.Length == 0) { s.ambushResult = 2; return; }
        // They jump you where you are: on the walk between ARRIVAL and the away end.
        Vector3 centre = Vector3.zero;
        foreach (var c in crew) centre += c.transform.position;
        centre /= crew.Length;
        // 3 in Riverside, up to 6 in Old Town, but never more than half the standing travellers (min 2): a small trip stays survivable.
        var g = Launch("AMBUSH", centre, Scaled(1 + s.mission, .5f, crew.Length), 28f);
        if (g == null) { s.ambushResult = 2; return; }
        News($"AMBUSH · {Leader}: \"Wrong end of town, lads.\" {s.firm} ({g.size}) jump your travellers. Fight them off.");
        CityCrowd.Play(CityCrowd.Kit.Rival, CityCrowd.CrowdAction.Taunt, 10f, centre, 45f);   // rival fans in range of the ambush taunt
    }

    void Kickoff()
    {
        var s = State;
        s.kickoffChecked = true;
        s.crewAtKickoff = Travellers().Count(a => Flat(a.transform.position, AwayEnd) < EndRadius);
        var d = GameManager.Data;
        CityCrowd.Play(CityCrowd.Kit.Home, CityCrowd.CrowdAction.Clap, 8f);    // crowd actions: kick-off applause
        if (s.crewAtKickoff > 0)
        {
            d.Money += ArriveCash;
            d.FanMorale = Mathf.Clamp(d.FanMorale + 3, 0, 100);
            News($"KICK-OFF · {s.crewAtKickoff} of your lads made the {EndName}. +£{ArriveCash}. Now hold it.");
            AgentAnimController.CrewEvent("Cheer", 1.6f, AwayEnd, EndRadius);   // WP13 S2b: kick-off in the away end
        }
        else
        {
            d.FanMorale = Mathf.Clamp(d.FanMorale - 5, 0, 100);
            News($"KICK-OFF · nobody made the {EndName}. The away fans are on their own. Get there and hold it.");
        }
        GameManager.Save();
    }

    void LaunchPush()
    {
        var s = State;
        int wave = s.pushesLaunched++;
        // Riverside 3 then 4; Old Town 4 then 5, capped to ~65% of the travellers still standing (min 2).
        var g = Launch("PUSH", AwayEnd, Scaled(2 + s.mission / 2 + wave, .65f, Travellers().Length), 60f);
        if (g == null) { s.pushesLost++; return; }
        string[] lines = { "\"This is our end.\"", "\"Last chance to run.\"" };
        News($"PUSH ON THE {EndName} · {Leader}: {lines[Mathf.Min(wave, lines.Length - 1)]} {s.firm} ({g.size}) coming. GUARD the end.");
        CityCrowd.Play(CityCrowd.Kit.Rival, CityCrowd.CrowdAction.TauntGesture, 10f, AwayEnd, 60f);   // rival fans in range taunt the end
        GameFeedback.Emit(GameFeedbackEvent.CommandBlocked);
    }

    void FullTime()
    {
        var s = State;
        s.done = true;
        var d = GameManager.Data;
        CampaignMissions.RecordAction(d, "awaymatchday", "fixture");
        string ambush = s.ambushResult == 1 ? "AMBUSH BEATEN" : "AMBUSH ESCAPED";
        LastScorecard = s.crewWiped ? $"TRIP LOST: CREW WIPED · {EndName}\nAMBUSH {(s.ambushResult == 1 ? "BEATEN" : "ESCAPED")} · PUSHES LOST {s.pushesLost}\nNO TRAVELLERS LEFT STANDING · NOTHING TO EXTRACT" : $"FULL TIME · {EndName}\n{ambush} · PUSHES HELD {s.pushesHeld} · LOST {s.pushesLost}\n" +
                        $"{s.crewAtKickoff} AT KICK-OFF · {Travellers().Length} TRAVELLERS STANDING";
        // UI pass 22 Dec: the full-time result lives ONLY in the ResultModal (ShowScorecard below); the event feed no longer repeats it.
        bool won = !s.crewWiped && s.pushesHeld >= s.pushesLost;
        CityCrowd.Play(won ? CityCrowd.Kit.Home : CityCrowd.Kit.Rival, CityCrowd.CrowdAction.Cheer, 10f);   // win: our end cheers; loss: theirs
        GameFeedback.Emit(s.pushesHeld >= s.pushesLost ? GameFeedbackEvent.TaskComplete : GameFeedbackEvent.TaskFailed);
        AgentAnimController.CrewEvent(s.pushesHeld >= s.pushesLost ? "Celebrate" : "MX_Defeated", 3f, AwayEnd, EndRadius);   // WP13 S2c / match lost
        foreach (var g in groups) if (!g.resolved) Withdraw(g);
        ShowScorecard();
        GameManager.Save();
        CityGameplay.Instance?.CheckCampaignCompletion(false);
    }

    /// <summary>Full-time card at the away end: CONTINUE, or start extraction straight away.</summary>
    public void ShowScorecard()
    {
        if (!endMarker || string.IsNullOrEmpty(LastScorecard)) return;
        // One result modal (UI kit) instead of a world choice bar: it sits above the map, minimap, edge buttons and feed.
        if (State != null && State.crewWiped)
            ResultModal.Present(LastScorecard,
                new ResultModal.Choice("RETURN TO HQ", UiKitTheme.ButtonRole.Primary, () => { GameManager.Save(); GameManager.instance?.ReturnToDashboard(); }),
                new ResultModal.Choice("STAY", UiKitTheme.ButtonRole.Secondary, null));
        else
            ResultModal.Present(LastScorecard,
                new ResultModal.Choice("EXTRACT", UiKitTheme.ButtonRole.Primary, () => AwayExtractionSystem.Instance?.RequestExtraction(), "away.scorecard.extract"),
                new ResultModal.Choice("CONTINUE", UiKitTheme.ButtonRole.Secondary, null, "away.scorecard.continue"));
        ScorecardShown = true;
    }
    public bool ScorecardShown { get; private set; }

    // ── Balance for small trips ──────────────────────────────────────────
    /// <summary>Enemy count: the planned size, but at most <paramref name="share"/> of the standing travellers (never below 2).</summary>
    public static int Scaled(int planned, float share, int travellers) =>
        Mathf.Min(planned, Mathf.Max(2, Mathf.FloorToInt(travellers * share)));

    /// <summary>Enemy hp/damage multiplier: full strength for 7+ travellers, down to 0.55 for a lone traveller.</summary>
    public static float Aggression(int travellers) => Mathf.Lerp(.55f, 1f, Mathf.Clamp01((travellers - 1) / 6f));

    // ── Crew wiped: the trip ends as a consequence, never a stall ────────
    bool wipeHandled;

    /// <summary>
    /// Called by BattleManager (and by Update as a safety net) when no traveller is left standing during an Away trip.
    /// Instead of ending the battle loop (which froze the director before kick-off) the trip is closed out:
    /// crew loss is logged, reputation and morale drop, kick-off and the remaining pushes count against you and
    /// the full-time card appears. Returns true when the Away director owns the outcome (no WASTED popup).
    /// </summary>
    public bool HandleWipe()
    {
        var s = State;
        if (s == null || !s.started || s.mission < 2) return false;
        if (wipeHandled || s.done) return true;
        wipeHandled = true;
        s.crewWiped = true;
        var d = GameManager.Data;
        int sent = (d.ActiveAwayAgentIds ?? d.SelectedAwayAgentIds)?.Count ?? 0;
        foreach (var g in groups) if (!g.resolved) Withdraw(g);
        s.ambushLaunched = true;
        if (s.ambushResult == 0) s.ambushResult = 2;
        d.Reputation = Mathf.Max(0, d.Reputation - 3);
        d.FanMorale = Mathf.Clamp(d.FanMorale - 8, 0, 100);
        News($"CREW WIPED · all {sent} travellers are down at {s.elapsed:0}s. -3 reputation, -8 morale. The trip is over: kick-off and the pushes go on without you.");
        // UI pass 22 Dec: no CREW WIPED stamp; the full-time ResultModal (TRIP LOST) follows at once and would sit under it.
        GameFeedback.Emit(GameFeedbackEvent.TaskFailed);
        if (!s.kickoffChecked) { s.kickoffChecked = true; s.crewAtKickoff = 0; }
        int remaining = Mathf.Max(0, PushAt.Length - s.pushesLaunched);
        s.pushesLost += remaining; s.pushesLaunched = PushAt.Length;
        s.elapsed = Mathf.Max(s.elapsed, FullTimeAt);
        FullTime();
        return true;
    }

    // ── Groups ───────────────────────────────────────────────────────────
    Group Launch(string kind, Vector3 point, int size, float distance)
    {
        var battle = BattleManager.instance;
        if (!battle || size <= 0) return null;
        var origin = SpawnPoint(point, distance);
        var g = new Group { kind = kind, point = point, origin = origin, launchedAt = Time.time };
        var colour = new Color(.78f, .14f, .12f);
        var firm = State.firm;
        float k = Aggression(Travellers().Length);
        for (int i = 0; i < size; i++)
        {
            var offset = new Vector3((i % 3 - 1) * 1.4f, 0, (i / 3) * 1.4f);
            // Away rivals match the bible's Away corner holders (80 hp / 6.5 dmg).
            var lad = battle.SpawnMatchdayFighter(origin + offset, firm, colour, 80 * k, 6.5f * k, MatchdayUnitRole.RivalSupporter, firm + " " + kind, true, true);
            if (!lad) continue;
            g.lads.Add(lad);
            g.lives.Add(lad.LifeRevision);
            lad.GetComponent<MatchdayMarch>()?.SetConflictActive(true);
            if (!lad.TryBeginEscort(point + new Vector3((i % 3 - 1) * 1.6f, 0, (i / 3 - 1) * 1.6f), true)) lad.TryBeginEscort(point, true);
        }
        if (g.lads.Count == 0) return null;
        g.size = g.lads.Count;
        groups.Add(g);
        return g;
    }

    void Tick(Group g)
    {
        var s = State;
        if (g.resolved)
        {
            if (Time.time - g.resolvedAt > 14f || Time.time - g.resolvedAt > 6f && !CityActivityStreaming.InView(g.point, .1f)) Despawn(g);
            return;
        }
        // The ambush follows the travellers; a push always heads for the away end.
        if (g.kind == "AMBUSH")
        {
            var crew = Travellers();
            if (crew.Length > 0)
            {
                Vector3 c = Vector3.zero;
                foreach (var a in crew) c += a.transform.position;
                g.point = c / crew.Length;
            }
        }
        int standing = g.Standing;
        if (standing <= Mathf.FloorToInt(g.size * RetreatShare)) { Resolve(g, true); return; }
        bool crewNear = false;
        Vector3 centre = Vector3.zero;
        int counted = 0;
        for (int i = 0; i < g.lads.Count; i++)
        {
            var lad = g.lads[i];
            if (!lad || !lad.IsAlive || lad.LifeRevision != g.lives[i]) continue;
            centre += lad.transform.position;
            counted++;
            var crew = NearestTraveller(lad.transform.position, EngageRadius);
            if (!crew) { if (!lad.isHostile && !lad.CalledOut && Time.time - g.launchedAt > 8f) lad.TryBeginEscort(g.point, true); continue; }
            crewNear = true;
            if (!lad.isHostile && !PoliceIntervention.BlocksCombat(crew, lad))
            {
                lad.EndEscort();
                lad.HoldFire(false);
                var legs = lad.GetComponent<NavMeshAgent>();
                if (legs && legs.enabled && legs.isOnNavMesh) legs.isStopped = false;
                lad.isHostile = true;
                lad.AlertToTarget(crew);
            }
        }
        if (g.kind == "AMBUSH")
        {
            // Travellers who outrun the ambush to the away end (or a long stand-off) end it without a win.
            if (Time.time - g.launchedAt > 75f || s.elapsed >= FullTimeAt) Resolve(g, false);
            return;
        }
        // A stand-off cannot run forever: after 70 s (or at full time) police break it up and the
        // end belongs to whoever is standing on it.
        if (Time.time - g.launchedAt > 70f || s.elapsed >= FullTimeAt)
        {
            bool held = NearestTraveller(g.point, EndRadius);
            if (held) News($"POLICE BROKE IT UP · your lads still hold the {EndName}.");
            Resolve(g, held);
            return;
        }
        bool atEnd = counted > 0 && Flat(centre / counted, g.point) < EndRadius;
        if (crewNear || NearestTraveller(g.point, EndRadius)) g.occupied = Mathf.Max(0, g.occupied - .5f);
        else if (atEnd) { g.occupied += .5f; if (g.occupied >= OccupySeconds) Resolve(g, false); }
    }

    void Resolve(Group g, bool beaten)
    {
        var s = State;
        var d = GameManager.Data;
        g.resolved = true;
        g.resolvedAt = Time.time;
        if (g.kind == "AMBUSH")
        {
            s.ambushResult = beaten ? 1 : 2;
            if (beaten)
            {
                d.Money += AmbushCash;
                d.Reputation += 2;
                News($"AMBUSH BEATEN · {s.firm} ran. +£{AmbushCash}, +2 reputation.");
            }
            else News($"AMBUSH OVER · {s.firm} melted away. Keep moving to the {EndName}.");
        }
        else if (beaten)
        {
            s.pushesHeld++;
            d.Money += PushCash;
            d.Reputation += 2;
            d.FanMorale = Mathf.Clamp(d.FanMorale + 3, 0, 100);
            News($"END HELD · {s.firm} driven back from the {EndName}. +£{PushCash}, +2 reputation.");
            GameFeedback.Emit(GameFeedbackEvent.TaskComplete);
        }
        else
        {
            s.pushesLost++;
            d.Reputation = Mathf.Max(0, d.Reputation - 3);
            d.FanMorale = Mathf.Clamp(d.FanMorale - 6, 0, 100);
            News($"END TAKEN · {Leader}'s lads ran the away fans out of the {EndName}. -3 reputation, morale down.");
            GameFeedback.Emit(GameFeedbackEvent.TaskFailed);
        }
        Withdraw(g);
        if (beaten)
        {
            AgentAnimController.Flee(g.lads); AgentAnimController.CrewEvent("Cheer", 1.6f, g.point, EndRadius + 6f);   // WP13 S14 / S2b: they run, the crew cheers
            CityCrowd.Play(CityCrowd.Kit.Rival, CityCrowd.CrowdAction.Run, 4f, g.point, 40f);                          // rival fans in range flee
            CityCrowd.Play(CityCrowd.Kit.Home, CityCrowd.CrowdAction.Cheer, 6f, g.point, 40f);                         // our fans in range cheer
        }
        GameManager.Save();
    }

    void Withdraw(Group g)
    {
        for (int i = 0; i < g.lads.Count; i++)
        {
            var lad = g.lads[i];
            if (!lad || !lad.IsAlive || lad.LifeRevision != g.lives[i]) continue;
            lad.StandDown();
            if (!lad.CalledOut) lad.TryBeginEscort(g.origin, false);
        }
        g.resolved = true;
        if (g.resolvedAt < 0) g.resolvedAt = Time.time;
    }

    void Despawn(Group g)
    {
        for (int i = 0; i < g.lads.Count; i++)
        {
            var lad = g.lads[i];
            if (lad && lad.LifeRevision == g.lives[i]) BattleManager.instance?.DespawnMatchdayFighter(lad);
        }
        groups.Remove(g);
    }

    // ── World ────────────────────────────────────────────────────────────
    void BuildAwayEnd()
    {
        if (endMarker) return;
        var end = AwayEnd;
        endMarker = new GameObject("AWAY END · " + EndName).transform;
        endMarker.SetParent(transform);
        endMarker.position = end;
        endLabel = ZoneLabelUtil.Create(endMarker, "", 5.6f, 7.2f);
        endLabel.color = LandscapeUI.Gold;
        var billboard = endLabel.GetComponent<ZoneLabelBillboard>();
        if (billboard) { billboard.CommandPriority = true; billboard.ForceWhite = false; }
        MiniMapIconFactory.Register(endMarker, MiniMapIconFactory.Kind.Turf, "AWAY END");
        // Police have penned the away end: a line of crowd barriers, cones and a floodlight (Blender props).
        var props = new GameObject("Away end police line").transform;
        props.SetParent(endMarker, false);
        var face = CityGameplay.Instance ? CityGameplay.Instance.Home - end : Vector3.forward;
        face.y = 0;
        props.rotation = face.sqrMagnitude > .01f ? Quaternion.LookRotation(face) : Quaternion.identity;
        var barriers = new List<Transform>();
        for (int i = 0; i < 4; i++)
        {
            var local = new Vector3((i - 1.5f) * 2.5f, 0, -EndRadius * .6f);
            if (!NavMesh.SamplePosition(props.TransformPoint(local), out _, 2.5f, NavMesh.AllAreas)) continue;
            barriers.Add(CordonBarrier.Create(props, local, CordonBarrier.Kind.Crowd));
        }
        MatchdayDressing.DressCordon(props, barriers, new Vector3(6f, 0, -EndRadius * .6f - 2f));
    }

    void UpdateLabel()
    {
        if (!endLabel) return;
        var s = State;
        string text = s == null || !s.started ? "" :
            s.done ? "FULL TIME" :
            s.elapsed < KickoffAt ? $"AWAY END · KICK-OFF IN {Mathf.CeilToInt(KickoffAt - s.elapsed)}s" :
            groups.Any(g => g.kind == "PUSH" && !g.resolved) ? $"PUSH INCOMING · {s.firm}" :
            $"AWAY END · HOLD IT · {Mathf.CeilToInt(FullTimeAt - s.elapsed)}s";
        if (endLabel.text != text) endLabel.text = text;
    }

    // ── Helpers ──────────────────────────────────────────────────────────
    /// <summary>Standing, active travellers (the base for the away scaling).</summary>
    public static int StandingTravellers() => Travellers().Length;
    static AgentController[] Travellers()
    {
        var battle = BattleManager.instance;
        return battle ? battle.PlayerAgents.Where(a => a && a.IsAlive && a.gameObject.activeInHierarchy).ToArray() : Array.Empty<AgentController>();
    }
    static AgentController NearestTraveller(Vector3 point, float radius)
    {
        AgentController best = null;
        float bestDistance = radius;
        foreach (var a in Travellers())
        {
            float d = Flat(a.transform.position, point);
            if (d < bestDistance) { bestDistance = d; best = a; }
        }
        return best;
    }
    static float Flat(Vector3 a, Vector3 b) => CityBusinessSystem.HorizontalDistance(a, b);

    Vector3 SpawnPoint(Vector3 target, float distance)
    {
        // Their lads come from the far side of the away end, away from ARRIVAL.
        var home = CityGameplay.Instance ? CityGameplay.Instance.Home : target;
        var away = target - home;
        away.y = 0;
        if (away.sqrMagnitude < 1f) away = Vector3.forward;
        var path = new NavMeshPath();
        for (int ring = 0; ring < 8; ring++)
        {
            var dir = Quaternion.Euler(0, (ring % 2 == 0 ? 1 : -1) * (ring + 1) / 2 * 40f, 0) * away.normalized;
            if (NavMesh.SamplePosition(target + dir * distance, out var hit, 12f, NavMesh.AllAreas) &&
                NavMesh.CalculatePath(hit.position, target, NavMesh.AllAreas, path) && path.status == NavMeshPathStatus.PathComplete)
                return hit.position;
        }
        return NavMesh.SamplePosition(target + away.normalized * distance, out var fallback, 15f, NavMesh.AllAreas) ? fallback.position : target;
    }

    static string PickFirm()
    {
        foreach (var area in FindObjectsByType<GangArea>(FindObjectsSortMode.None))
            if (area && !string.IsNullOrEmpty(area.GangName) && !RivalSettlement.IsSettled(area.GangName)) return area.GangName.ToUpperInvariant();
        return "THE LOCALS";
    }

    static void News(string message) => CityGameplay.Instance?.PostEvent(message);
}
