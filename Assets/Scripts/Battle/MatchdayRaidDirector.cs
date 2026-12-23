using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.AI;
using HooliganManager.NewCity;

/// <summary>
/// The Matchday backbone (Assets/HOOLIGAN.md §4): a named rival firm launches escalating raids on
/// your HQ, the fan route or the pub. Each raid is announced, marches visibly from rival turf and
/// either meets your crew (fight → repelled: cash + reputation) or occupies an undefended target
/// (lost: cash, reputation or morale). The last raid hits two targets at once, forcing a split.
/// </summary>
public sealed class MatchdayRaidDirector : MonoBehaviour
{
    public enum Target { Headquarters, FanRoute, Pub }
    public enum Phase { Marching, Fighting, Occupying, Repelled, Lost, Dispersed, Leaving }

    public sealed class Raid
    {
        public Target target;
        public string firm;
        public Vector3 point, origin;
        public int size;
        public Phase phase;
        public float occupied, phaseAt;
        public float bestDistance = float.MaxValue, progressAt;
        public readonly List<EnemyController> lads = new List<EnemyController>();
        public readonly List<int> lives = new List<int>();
        public Transform marker;
        public TextMeshPro label;
        public string resolution = "";
        // After a raid is beaten the player chooses: CHASE the runners (cash, rep, the post is left
        // empty and the crew can get hurt) or HOLD the ground (morale, the post stays covered).
        public bool choicePending, chasing;
        public float chaseUntil;
        public int chaseStanding;
        public readonly List<AgentController> chasers = new List<AgentController>();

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
        public bool Active => phase == Phase.Marching || phase == Phase.Fighting || phase == Phase.Occupying;
        public string TargetName => Name(target);
    }

    // Wave schedule in Matchday seconds (an automatic Matchday lasts ~265 s before the aftermath).
    static readonly float[] WaveAt = { 25f, 95f, 165f };
    static readonly int[] WaveSize = { 4, 6, 8 };
    public const int Waves = 3;
    const float EngageRadius = 10f, ArriveRadius = 11f, OccupySeconds = 12f, RetreatShare = .4f;
    public const int RepelCash = 150, RepelReputation = 2, RepelMorale = 3;
    const float SpawnDistance = 70f;

    public static MatchdayRaidDirector Instance { get; private set; }
    readonly List<Raid> raids = new List<Raid>();
    StadiumMatchdayActivity owner;
    int day = -1, launched, warned;
    float nextTick;
    // Targets are decided when the day starts so the briefing and scout warnings can tell the truth.
    readonly Target[] planned = new Target[Waves + 1];
    string plannedFirm;
    Transform warningMarker;
    TextMeshPro warningLabel;
    /// <summary>Seconds of notice before each raid sets off (scout report + world marker).</summary>
    public const float WarnLead = 20f;

    public IReadOnlyList<Raid> Raids => raids;
    public static bool AnyActive { get { if (!Instance) return false; foreach (var r in Instance.raids) if (r.Active) return true; return false; } }

    public static void Ensure(StadiumMatchdayActivity activity)
    {
        if (Instance) return;
        Instance = activity.gameObject.AddComponent<MatchdayRaidDirector>();
        Instance.owner = activity;
    }

    void OnDestroy() { if (Instance == this) Instance = null; }

    MatchdayStreetState State => GameManager.Data?.MatchdayStreet;

    void Update()
    {
        if (!owner || Time.deltaTime <= 0 || GuidedCityTutorial.CombatSuppressed || !CityGameplay.HomeMode || !PlayerProgression.IsUnlocked(PlayerProgression.F.RivalRaids)) return;   // progression
        var street = owner.StreetOperations;
        if (!street || !street.Automatic || !owner.HasStarted)
        {
            if (raids.Count > 0 && (!owner.HasStarted || owner.IsAftermath)) ClearAll();
            return;
        }
        var data = GameManager.Data;
        if (day != data.MatchDay) { ClearAll(); day = data.MatchDay; launched = State.raidsRepelled + State.raidsLost; warned = launched; PlanDay(); }
        if (owner.IsAftermath) { RetreatAll(); GradeDay(); return; }
        for (int i = 0; i < raids.Count; i++) UpdateLabel(raids[i]);
        UpdateWarning();
        if (Time.time < nextTick) return;
        nextTick = Time.time + .5f;
        if (warned < Waves && warned == launched && owner.ElapsedSeconds >= WaveAt[warned] - WarnLead) Warn(warned);
        if (launched < Waves && owner.ElapsedSeconds >= WaveAt[launched]) LaunchWave(launched);
        for (int i = raids.Count - 1; i >= 0; i--) Tick(raids[i]);
        GradeDay();
    }

    // ── Launch ───────────────────────────────────────────────────────────
    void LaunchWave(int wave)
    {
        launched = wave + 1;
        HideWarning();
        string firm = string.IsNullOrEmpty(plannedFirm) ? PickFirm() : plannedFirm;
        int size = WaveSize[Mathf.Clamp(wave, 0, WaveSize.Length - 1)];
        if (wave == Waves - 1)
        {
            // Final push: two targets at once. The player has to split the crew.
            var first = planned[wave];
            var second = planned[wave + 1];
            LaunchRaid(first, size / 2, firm);
            LaunchRaid(second, size - size / 2, firm);
            News($"FINAL PUSH · {firm} hit your {Name(first)} AND {Name(second)}. Split your crew.");
        }
        else
        {
            var target = planned[wave];
            LaunchRaid(target, size, firm);
            News($"RAID · {firm} ({size}) heading for your {Name(target)}. Get crew there.");
        }
        GameFeedback.Emit(GameFeedbackEvent.CommandBlocked);
    }

    /// <summary>Starts one raid now. Public so fixtures and future Away scenarios can drive it.</summary>
    public Raid LaunchRaid(Target target, int size, string firm = null, Vector3? from = null)
    {
        var battle = BattleManager.instance;
        if (!battle || size <= 0) return null;
        firm = string.IsNullOrEmpty(firm) ? PickFirm() : firm;
        var point = TargetPoint(target);
        var origin = from.HasValue && NavMesh.SamplePosition(from.Value, out var near, 8f, NavMesh.AllAreas) && Walkable(near.position, point) ? near.position : SpawnPoint(point);
        var raid = new Raid { target = target, firm = firm, point = point, origin = origin, size = size, phase = Phase.Marching, phaseAt = Time.time, progressAt = Time.time };
        var color = new Color(.78f, .14f, .12f);
        for (int i = 0; i < size; i++)
        {
            var offset = new Vector3((i % 3 - 1) * 1.4f, 0, (i / 3) * 1.4f);
            var lad = battle.SpawnMatchdayFighter(origin + offset, firm, color, 85, 7, MatchdayUnitRole.RivalSupporter, firm + " RAID", true, true);
            if (!lad) continue;
            raid.lads.Add(lad);
            raid.lives.Add(lad.LifeRevision);
            // Escort movement keeps the body simulated off-camera (ambient bodies otherwise freeze out of view).
            lad.GetComponent<MatchdayMarch>()?.SetConflictActive(true);
            // A brisk march, not a sprint: the player gets time to react after the scout report.
            if (!lad.TryBeginEscort(point + new Vector3((i % 3 - 1) * 1.6f, 0, (i / 3 - 1) * 1.6f), false))
                lad.TryBeginEscort(point, false);
        }
        if (raid.lads.Count == 0) return null;
        raid.size = raid.lads.Count;
        var host = new GameObject("RAID TARGET · " + Name(target)).transform;
        host.SetParent(transform);
        host.position = point;
        raid.marker = host;
        raid.label = ZoneLabelUtil.Create(host, "", 5.2f, 7f);
        raid.label.color = new Color(1f, .35f, .25f);
        var billboard = raid.label.GetComponent<ZoneLabelBillboard>();
        if (billboard) { billboard.CommandPriority = true; billboard.ForceWhite = false; }
        MiniMapIconFactory.Register(host, MiniMapIconFactory.Kind.Gang, "RAID · " + Name(target));
        raids.Add(raid);
        CityCrowd.Play(CityCrowd.Kit.Rival, CityCrowd.CrowdAction.Taunt, 10f, point, 45f);   // crowd actions: a rival group in range of the target taunts
        UpdateLabel(raid);
        return raid;
    }

    // ── Live raid ────────────────────────────────────────────────────────
    void Tick(Raid raid)
    {
        if (!raid.Active)
        {
            if (raid.phase == Phase.Repelled || raid.phase == Phase.Lost || raid.phase == Phase.Dispersed)
            {
                // A beaten raid waits for the CHASE / HOLD call (HOLD if the player lets it pass).
                if (raid.choicePending)
                {
                    if (Time.time - raid.phaseAt > ChoiceSeconds) ChooseHold(raid, true);
                    return;
                }
                // Hold the result over the target for a moment, then the survivors walk off.
                if (Time.time - raid.phaseAt > 3f) { Withdraw(raid); raid.phase = Phase.Leaving; raid.phaseAt = Time.time; UpdateLabel(raid); }
            }
            else if (raid.chasing) TickChase(raid);
            else if (Time.time - raid.phaseAt > 25f || Time.time - raid.phaseAt > 8f && !CityActivityStreaming.InView(raid.point, .1f))
                Despawn(raid);
            return;
        }
        // A police stop freezes every rival in its radius: the raid is over either way.
        if (RaidersHeldByPolice(raid))
        {
            CityCrowd.Play(CityCrowd.Kit.Rival, CityCrowd.CrowdAction.Run, 4f, raid.point, 40f);   // crowd actions: police charge -> rival fans flee
            CityCrowd.Play(CityCrowd.Kit.Home, CityCrowd.CrowdAction.Run, 4f, raid.point, 20f);
            if (CrewHeldByPoliceAt(raid.point) || NearestCrew(raid.point, ArriveRadius + 4f)) { News($"POLICE BROKE IT UP · your crew held the {raid.TargetName}."); Resolve(raid, true); }
            else { raid.phase = Phase.Dispersed; raid.resolution = "police dispersed"; raid.phaseAt = Time.time; UpdateLabel(raid); News($"POLICE DISPERSED · {raid.firm} turned back before reaching your {raid.TargetName}."); }
            return;
        }
        // Police broke up the fight while your crew still stood at the target: the ground was held.
        if (raid.phase == Phase.Fighting && CrewHeldByPoliceAt(raid.point))
        {
            News($"POLICE BROKE IT UP · your crew held the {raid.TargetName} against {raid.firm}.");
            Resolve(raid, true);
            return;
        }
        int standing = raid.Standing;
        if (standing <= Mathf.FloorToInt(raid.size * RetreatShare))
        {
            Resolve(raid, true);
            return;
        }
        bool crewNear = false, atTarget = false;
        Vector3 centre = Vector3.zero;
        int counted = 0;
        for (int i = 0; i < raid.lads.Count; i++)
        {
            var lad = raid.lads[i];
            if (!lad || !lad.IsAlive || lad.LifeRevision != raid.lives[i]) continue;
            centre += lad.transform.position;
            counted++;
            var crew = NearestCrew(lad.transform.position, EngageRadius);
            if (crew)
            {
                crewNear = true;
                if (!lad.isHostile && !PoliceIntervention.BlocksCombat(crew, lad))
                {
                    lad.EndEscort();
                    lad.HoldFire(false);
                    var legs = lad.GetComponent<NavMeshAgent>();
                    if (legs && legs.enabled && legs.isOnNavMesh) legs.isStopped = false;
                    lad.isHostile = true;
                    lad.GetComponent<MatchdayMarch>()?.SetConflictActive(true);
                    // Spread over the defenders rather than all mobbing the nearest one.
                    var spread = BattleManager.instance ? BattleManager.instance.GetSpreadTarget(lad, EngageRadius * 2f) : null;
                    lad.AlertToTarget(spread ? spread : crew);
                }
            }
        }
        if (counted > 0) atTarget = CityBusinessSystem.HorizontalDistance(centre / counted, raid.point) < ArriveRadius;
        if (crewNear || NearestCrew(raid.point, ArriveRadius))
        {
            raid.phase = Phase.Fighting;
            raid.occupied = Mathf.Max(0, raid.occupied - .5f);
            // Guards waiting at the target do not stop the march: lads still on the way keep
            // coming (a stalled raid used to hang in "DEFENDING · 4 LEFT" for ever).
            if (!crewNear) KeepMarching(raid);
        }
        else if (atTarget)
        {
            raid.phase = Phase.Occupying;
            raid.occupied += .5f;
            if (raid.occupied >= OccupySeconds) Resolve(raid, false);
        }
        else
        {
            raid.phase = Phase.Marching;
            KeepMarching(raid);
        }
    }

    /// <summary>
    /// A march that stops closing on its target (blocked street, dropped route) is re-routed;
    /// if it still cannot move and nobody is watching, the lads are moved onto a walkable start nearer the target.
    /// Without this a raid could sit "incoming" forever and never resolve.
    /// </summary>
    void KeepMarching(Raid raid)
    {
        float distance = Distance(raid);
        if (distance < raid.bestDistance - 1f) { raid.bestDistance = distance; raid.progressAt = Time.time; return; }
        if (Time.time - raid.progressAt < 6f) return;
        raid.progressAt = Time.time;
        bool rerouted = false;
        for (int i = 0; i < raid.lads.Count; i++)
        {
            var lad = raid.lads[i];
            if (!lad || !lad.IsAlive || lad.LifeRevision != raid.lives[i] || lad.isHostile) continue;
            rerouted |= lad.TryBeginEscort(raid.point, false);
        }
        if (rerouted && Time.time - raid.phaseAt < 30f) return;
        var first = raid.lads.Count > 0 && raid.lads[0] ? raid.lads[0].transform.position : raid.origin;
        if (CityActivityStreaming.InView(first, .1f)) return;
        var start = SpawnPoint(raid.point, Mathf.Min(SpawnDistance, Mathf.Max(ArriveRadius + 8f, distance * .6f)));
        for (int i = 0; i < raid.lads.Count; i++)
        {
            var lad = raid.lads[i];
            if (!lad || !lad.IsAlive || lad.LifeRevision != raid.lives[i] || lad.isHostile) continue;
            var legs = lad.GetComponent<NavMeshAgent>();
            if (legs && legs.enabled) legs.Warp(start + new Vector3((i % 3 - 1) * 1.4f, 0, (i / 3) * 1.4f));
            lad.TryBeginEscort(raid.point, false);
        }
        raid.origin = start;
        raid.phaseAt = Time.time;
    }

    static bool Walkable(Vector3 from, Vector3 to)
    {
        var path = new NavMeshPath();
        return NavMesh.CalculatePath(from, to, NavMesh.AllAreas, path) && path.status == NavMeshPathStatus.PathComplete;
    }

    void Resolve(Raid raid, bool repelled)
    {
        var data = GameManager.Data;
        var state = State;
        raid.phase = repelled ? Phase.Repelled : Phase.Lost;
        raid.resolution = (repelled ? "repelled" : "lost") + $" standing={raid.Standing}/{raid.size}";
        raid.phaseAt = Time.time;
        if (repelled)
        {
            if (state != null) state.raidsRepelled++;
            CampaignMissions.RecordAction(data, "repel");
            data.Money += RepelCash;
            data.Reputation += RepelReputation;
            data.FanMorale = Mathf.Clamp(data.FanMorale + RepelMorale, 0, 100);
            News($"RAID REPELLED · {raid.firm} driven off your {raid.TargetName}. +£{RepelCash}, +{RepelReputation} reputation.");
            GameFeedback.Emit(GameFeedbackEvent.TaskComplete);
            AgentAnimController.CrewEvent("Cheer", 1.6f, raid.point, ArriveRadius + 6f);   // WP13 S2b: the defenders cheer the repelled raid
            CityCrowd.Play(CityCrowd.Kit.Home, CityCrowd.CrowdAction.Cheer, 8f, raid.point, 45f);   // crowd actions: repelled raid -> our fans cheer
            CityCrowd.Play(CityCrowd.Kit.Rival, CityCrowd.CrowdAction.Run, 4f, raid.point, 40f);    // ...and theirs flee
            // Runners left and crew on the spot: the player gets the CHASE / HOLD call.
            raid.choicePending = raid.Standing > 0 && NearestCrew(raid.point, ArriveRadius + 6f);
            // The beaten lads start walking off at once; the call decides whether anyone follows.
            if (raid.choicePending) Withdraw(raid);
        }
        else
        {
            if (state != null) state.raidsLost++;
            CityCrowd.Play(CityCrowd.Kit.Rival, CityCrowd.CrowdAction.Cheer, 8f, raid.point, 45f);  // crowd actions: raid lost -> rival fans cheer
            switch (raid.target)
            {
                case Target.Headquarters:
                    int loot = Mathf.Min(data.Money, 200);
                    data.Money -= loot;
                    data.Reputation = Mathf.Max(0, data.Reputation - 2);
                    News($"HQ RAIDED · {raid.firm} looted £{loot} from your headquarters.");
                    break;
                case Target.FanRoute:
                    data.Reputation = Mathf.Max(0, data.Reputation - 4);
                    data.FanMorale = Mathf.Clamp(data.FanMorale - 8, 0, 100);
                    News($"FANS ATTACKED · {raid.firm} ran your supporters off the route. -4 reputation.");
                    break;
                default:
                    int damage = Mathf.Min(data.Money, 100);
                    data.Money -= damage;
                    data.FanMorale = Mathf.Clamp(data.FanMorale - 5, 0, 100);
                    News($"PUB SMASHED · {raid.firm} wrecked the pub. -£{damage}, morale down.");
                    break;
            }
            GameFeedback.Emit(GameFeedbackEvent.TaskFailed);
        }
        UpdateLabel(raid);
        GameManager.Save();
    }

    // ── After the fight: CHASE or HOLD ──────────────────────────────────
    public const float ChoiceSeconds = 10f, ChaseSeconds = 18f;
    public const int ChaseCashPerLad = 60, HoldMorale = 3;

    /// <summary>A beaten raid whose runners the player may chase (null when none).</summary>
    public Raid PendingChoice { get { foreach (var r in raids) if (r.choicePending) return r; return null; } }

    /// <summary>HOLD: stay on the post. Safe, small morale lift; the runners go home.</summary>
    public void ChooseHold(Raid raid, bool timedOut = false)
    {
        if (raid == null || !raid.choicePending) return;
        raid.choicePending = false;
        var data = GameManager.Data;
        if (data != null) data.FanMorale = Mathf.Clamp(data.FanMorale + HoldMorale, 0, 100);
        News(timedOut ? $"HELD THE LINE · {raid.firm} limp home, your crew stay on the {raid.TargetName}. +{HoldMorale} morale."
                      : $"HOLD · your crew stand firm on the {raid.TargetName}. +{HoldMorale} morale.");
        raid.phaseAt = Time.time - 3f;
    }

    /// <summary>
    /// CHASE: the crew who won the fight run the survivors down. Every runner knocked down pays
    /// £60 and +1 reputation, but the post is empty until they walk back, and they can get hurt.
    /// </summary>
    public int ChooseChase(Raid raid)
    {
        if (raid == null || !raid.choicePending) return 0;
        raid.choicePending = false;
        var battle = BattleManager.instance;
        raid.chasers.Clear();
        if (battle)
            foreach (var c in battle.PlayerAgents)
                if (c && c.IsAlive && !c.IsActivityLocked && !PoliceIntervention.HoldsCrew(c) &&
                    CityBusinessSystem.HorizontalDistance(c.transform.position, raid.point) < ArriveRadius + 6f)
                    raid.chasers.Add(c);
        Withdraw(raid);
        raid.phase = Phase.Leaving; raid.phaseAt = Time.time;
        if (raid.chasers.Count == 0) { News("No crew close enough to give chase."); return 0; }
        raid.chasing = true;
        raid.chaseUntil = Time.time + ChaseSeconds;
        raid.chaseStanding = raid.Standing;
        foreach (var c in raid.chasers) { var lad = NearestRunner(raid, c.transform.position); if (lad) c.CommandAttackTarget(lad); }
        News($"CHASE · {raid.chasers.Count} crew after {raid.firm}. Your {raid.TargetName} is unguarded until they're back!");
        UpdateLabel(raid);
        return raid.chasers.Count;
    }

    EnemyController NearestRunner(Raid raid, Vector3 from)
    {
        EnemyController best = null; float bestDistance = float.MaxValue;
        for (int i = 0; i < raid.lads.Count; i++)
        {
            var lad = raid.lads[i];
            if (!lad || !lad.IsAlive || lad.LifeRevision != raid.lives[i] || !lad.gameObject.activeInHierarchy) continue;
            float d = CityBusinessSystem.HorizontalDistance(lad.transform.position, from);
            if (d < bestDistance) { bestDistance = d; best = lad; }
        }
        return best;
    }

    void TickChase(Raid raid)
    {
        int standing = raid.Standing;
        bool anyChaser = false;
        foreach (var c in raid.chasers)
        {
            if (!c || !c.IsAlive) continue;
            anyChaser = true;
            var lad = NearestRunner(raid, c.transform.position);
            if (!lad) continue;
            // A runner caught up with turns and fights.
            if (!lad.isHostile && CityBusinessSystem.HorizontalDistance(lad.transform.position, c.transform.position) < 6f)
            {
                lad.EndEscort(); lad.HoldFire(false);
                var legs = lad.GetComponent<NavMeshAgent>();
                if (legs && legs.enabled && legs.isOnNavMesh) legs.isStopped = false;
                lad.isHostile = true;
                lad.AlertToTarget(c);
            }
            if (c.CurrentState != AgentController.State.AutoAttacking) c.CommandAttackTarget(lad);
        }
        if (standing > 0 && anyChaser && Time.time < raid.chaseUntil) return;
        EndChase(raid, Mathf.Max(0, raid.chaseStanding - standing));
    }

    void EndChase(Raid raid, int caught)
    {
        raid.chasing = false;
        var data = GameManager.Data;
        if (caught > 0 && data != null)
        {
            data.Money += caught * ChaseCashPerLad;
            data.Reputation += caught;
            News($"CHASE OVER · caught {caught} of {raid.firm}. +£{caught * ChaseCashPerLad}, +{caught} reputation. Crew heading back to the {raid.TargetName}.");
            GameFeedback.Emit(GameFeedbackEvent.TaskComplete);
        }
        else News($"CHASE OVER · {raid.firm} got away. Crew heading back to the {raid.TargetName}.");
        // Back to the post they left.
        var area = new Bounds(raid.point, new Vector3(18f, 5f, 18f));
        var back = new List<AgentController>();
        for (int i = 0; i < raid.chasers.Count; i++)
        {
            var c = raid.chasers[i];
            if (!c || !c.IsAlive) continue;
            float angle = i * Mathf.PI * 2 / Mathf.Max(1, raid.chasers.Count);
            if (c.CommandGuard(area, raid.point + new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle)) * 5f)) back.Add(c);
        }
        if (back.Count > 0) RtsDutyBoundary.Create(area, back);
        raid.chasers.Clear();
        raid.phaseAt = Time.time;
        if (data != null) GameManager.Save();
    }

    /// <summary>Day grade once every wave is settled: what the player takes away from the Matchday.</summary>
    int gradedDay = -1;
    void GradeDay()
    {
        var state = State;
        if (state == null || gradedDay == day || launched < Waves) return;
        foreach (var r in raids) if (r.Active || r.choicePending || r.chasing) return;
        gradedDay = day;
        int held = state.raidsRepelled, total = state.raidsRepelled + state.raidsLost;
        if (total <= 0) return;
        float share = held / (float)total;
        string grade = share >= .99f ? "A" : share >= .74f ? "B" : share >= .49f ? "C" : "D";
        string line = grade == "A" ? "Nobody takes your ground. The whole city heard about it."
                    : grade == "B" ? "Strong day. One more crew on the right corner and it's perfect."
                    : grade == "C" ? "Patchy. Read the scout reports and guard before the raid lands."
                    : "Rough day. Recruit, train, and guard earlier next Matchday.";
        News($"MATCHDAY GRADE {grade} · {held}/{total} raids held · {line}");
    }

    /// <summary>Raids held and settled so far today (for the strip).</summary>
    public string Tally { get { var s = State; return s == null ? "" : $"HELD {s.raidsRepelled}/{s.raidsRepelled + s.raidsLost}"; } }

    void Withdraw(Raid raid)
    {
        bool beaten = raid.phase == Phase.Repelled || raid.phase == Phase.Dispersed;   // WP13 S14: a beaten raid runs, a winning one walks off
        for (int i = 0; i < raid.lads.Count; i++)
        {
            var lad = raid.lads[i];
            if (!lad || !lad.IsAlive || lad.LifeRevision != raid.lives[i]) continue;
            lad.StandDown();
            lad.TryBeginEscort(raid.origin, false);
            if (beaten) lad.Anim?.Flee();
        }
    }

    void Despawn(Raid raid)
    {
        if (raid.marker) Destroy(raid.marker.gameObject);

        for (int i = 0; i < raid.lads.Count; i++)
        {
            var lad = raid.lads[i];
            if (!lad || lad.LifeRevision != raid.lives[i]) continue;

            BattleManager.instance?.DespawnMatchdayFighter(lad);
        }
        raids.Remove(raid);
    }

    void RetreatAll()
    {
        foreach (var raid in raids)
        {
            if (raid.choicePending) { raid.choicePending = false; raid.phase = Phase.Leaving; raid.phaseAt = Time.time; Withdraw(raid); }
            if (raid.chasing) EndChase(raid, Mathf.Max(0, raid.chaseStanding - raid.Standing));
            if (raid.Active) { raid.phase = Phase.Leaving; raid.phaseAt = Time.time; Withdraw(raid); }
        }
        for (int i = raids.Count - 1; i >= 0; i--)
            if (Time.time - raids[i].phaseAt > 12f) Despawn(raids[i]);
    }

    void ClearAll()
    {
        for (int i = raids.Count - 1; i >= 0; i--) Despawn(raids[i]);
        raids.Clear();
        HideWarning();
    }

    // ── Plan, scout warning and threat query (Matchday coach) ────────────
    void PlanDay()
    {
        // First raid always tests the HQ; the final push hits two different places.
        planned[0] = Target.Headquarters;
        planned[1] = Random.value < .5f ? Target.Pub : Target.FanRoute;
        planned[2] = (Target)Random.Range(0, 3);
        planned[3] = (Target)(((int)planned[2] + 1 + Random.Range(0, 2)) % 3);
        plannedFirm = PickFirm();
    }

    void Warn(int wave)
    {
        warned = wave + 1;
        int size = WaveSize[Mathf.Clamp(wave, 0, WaveSize.Length - 1)];
        bool split = wave == Waves - 1;
        string where = split ? $"{Name(planned[wave])} AND {Name(planned[wave + 1])}" : Name(planned[wave]);
        News($"SCOUT REPORT · {plannedFirm} ({size}) will hit your {where} in {WarnLead:0}s · send {CrewNeeded(split ? size / 2 : size)}+ there");
        if (!warningMarker)
        {
            warningMarker = new GameObject("RAID WARNING").transform;
            warningMarker.SetParent(transform);
            warningLabel = ZoneLabelUtil.Create(warningMarker, "", 5.2f, 7f);
            warningLabel.color = new Color(1f, .78f, .2f);
            var billboard = warningLabel.GetComponent<ZoneLabelBillboard>();
            if (billboard) { billboard.CommandPriority = true; billboard.ForceWhite = false; }
        }
        warningMarker.position = TargetPoint(planned[wave]);
        warningMarker.gameObject.SetActive(true);
        GameFeedback.Emit(GameFeedbackEvent.CommandBlocked);
    }

    void UpdateWarning()
    {
        if (!warningMarker || !warningMarker.gameObject.activeSelf || !TryNextThreat(out var threat) || threat.live) return;
        if (warningLabel) warningLabel.text = $"RAID IN {Mathf.CeilToInt(threat.seconds)}s\n{threat.size} {threat.firm}";
    }

    void HideWarning() { if (warningMarker) warningMarker.gameObject.SetActive(false); }

    public struct Threat
    {
        public bool live, split;
        public float seconds;
        public Target target, second;
        public int size, needed;
        public string firm;
        public Vector3 point;
        public string Where => split ? $"{Name(target)} + {Name(second)}" : Name(target);
    }

    /// <summary>Crew the coach recommends against a raid: enough to win, not the whole firm.</summary>
    public static int CrewNeeded(int raiders) => Mathf.Clamp(Mathf.CeilToInt(raiders * .75f), 2, 8);

    /// <summary>The most urgent live raid, else the next scheduled wave with its countdown.</summary>
    public bool TryNextThreat(out Threat threat)
    {
        threat = default;
        if (!owner || !owner.HasStarted || owner.IsAftermath) return false;
        Raid best = null;
        foreach (var raid in raids)
        {
            if (!raid.Active) continue;
            if (best == null || (int)raid.phase > (int)best.phase || raid.phase == best.phase && Distance(raid) < Distance(best)) best = raid;
        }
        if (best != null)
        {
            threat = new Threat { live = true, target = best.target, size = best.Standing, needed = CrewNeeded(best.Standing), firm = best.firm, point = best.point, seconds = 0 };
            return true;
        }
        if (launched >= Waves) return false;
        int wave = launched, size = WaveSize[Mathf.Clamp(wave, 0, WaveSize.Length - 1)];
        bool split = wave == Waves - 1;
        threat = new Threat
        {
            live = false, split = split, target = planned[wave], second = split ? planned[wave + 1] : planned[wave],
            seconds = Mathf.Max(0, WaveAt[wave] - owner.ElapsedSeconds), size = size,
            needed = CrewNeeded(split ? size / 2 : size), firm = plannedFirm ?? "RIVALS", point = TargetPoint(planned[wave])
        };
        return true;
    }

    /// <summary>All scheduled waves for the Matchday briefing card.</summary>
    public string BriefingLines()
    {
        var text = new System.Text.StringBuilder();
        for (int wave = 0; wave < Waves; wave++)
        {
            int size = WaveSize[wave];
            string where = wave == Waves - 1 ? $"{Name(planned[wave])} + {Name(planned[wave + 1])}" : Name(planned[wave]);
            int at = Mathf.RoundToInt(WaveAt[wave]);
            text.Append($"<b>{at / 60}:{at % 60:00}</b>  Raid on your <b>{where}</b> · {size} lads · send {CrewNeeded(wave == Waves - 1 ? size / 2 : size)}+");
            if (wave < Waves - 1) text.Append('\n');
        }
        return text.ToString();
    }

    void UpdateLabel(Raid raid)
    {
        if (!raid.label) return;
        string text = raid.phase switch
        {
            Phase.Marching => $"RAID INCOMING · {raid.firm} ({raid.Standing})\n{Distance(raid):0}m",
            Phase.Fighting => $"DEFENDING {raid.TargetName} · {raid.Standing} LEFT",
            Phase.Occupying => $"{raid.TargetName} UNDER ATTACK · {Mathf.CeilToInt(OccupySeconds - raid.occupied)}s",
            Phase.Repelled => "RAID REPELLED",
            Phase.Lost => "RAID LOST",
            Phase.Dispersed => "POLICE DISPERSED THE RAID",
            _ => ""
        };
        if (raid.label.text != text) raid.label.text = text;
        raid.label.gameObject.SetActive(text.Length > 0);
    }

    // ── Queries used by HUD ──────────────────────────────────────────────
    public static float Distance(Raid raid)
    {
        Vector3 centre = Vector3.zero;
        int n = 0;
        for (int i = 0; i < raid.lads.Count; i++)
            if (raid.lads[i] && raid.lads[i].IsAlive && raid.lads[i].LifeRevision == raid.lives[i]) { centre += raid.lads[i].transform.position; n++; }
        return n == 0 ? 0 : CityBusinessSystem.HorizontalDistance(centre / n, raid.point);
    }

    public static string Name(Target target) => target switch
    {
        Target.Headquarters => "HQ",
        Target.FanRoute => "FAN ROUTE",
        _ => "PUB"
    };

    public Vector3 TargetPoint(Target target)
    {
        var city = CityGameplay.Instance;
        if (target == Target.Headquarters) return city.Home;
        if (target == Target.Pub && city.Locations != null && city.Locations.Length > 1) return city.Locations[1];
        return owner.StreetOperations ? owner.StreetOperations.GuardPoint : owner.StadiumApproach;
    }

    /// <summary>Raids start ~70 m out on the side of the nearest live rival turf, so they read as "coming from their end".</summary>
    Vector3 SpawnPoint(Vector3 target, float spawnDistance = SpawnDistance)
    {
        Vector3 toward = target - CityGameplay.Instance.Home;
        float bestDistance = float.MaxValue;
        foreach (var area in FindObjectsByType<GangArea>(FindObjectsSortMode.None))
        {
            if (!area || RivalSettlement.IsSettled(area.GangName)) continue;
            float d = CityBusinessSystem.HorizontalDistance(area.transform.position, target);
            if (d > 20f && d < bestDistance) { bestDistance = d; toward = area.transform.position - target; }
        }
        toward.y = 0;
        if (toward.sqrMagnitude < 1f) toward = Vector3.forward;
        var path = new NavMeshPath();
        for (int ring = 0; ring < 8; ring++)
        {
            var dir = Quaternion.Euler(0, (ring % 2 == 0 ? 1 : -1) * (ring + 1) / 2 * 40f, 0) * toward.normalized;
            if (NavMesh.SamplePosition(target + dir * spawnDistance, out var hit, 12f, NavMesh.AllAreas) &&
                NavMesh.CalculatePath(hit.position, target, NavMesh.AllAreas, path) && path.status == NavMeshPathStatus.PathComplete)
                return hit.position;
        }
        return NavMesh.SamplePosition(target + toward.normalized * 40f, out var fallback, 15f, NavMesh.AllAreas) ? fallback.position : target + toward.normalized * 40f;
    }

    static string PickFirm()
    {
        foreach (var area in FindObjectsByType<GangArea>(FindObjectsSortMode.None))
            if (area && !string.IsNullOrEmpty(area.GangName) && !RivalSettlement.IsSettled(area.GangName)) return area.GangName.ToUpperInvariant();
        return "THE DOCKERS";
    }

    static bool RaidersHeldByPolice(Raid raid)
    {
        for (int i = 0; i < raid.lads.Count; i++)
            if (raid.lads[i] && raid.lads[i].IsAlive && raid.lads[i].LifeRevision == raid.lives[i] && PoliceIntervention.HoldsRival(raid.lads[i])) return true;
        return false;
    }

    static bool CrewHeldByPoliceAt(Vector3 point)
    {
        if (!BattleManager.instance) return false;
        foreach (var crew in BattleManager.instance.PlayerAgents)
            if (crew && crew.IsAlive && PoliceIntervention.HoldsCrew(crew) &&
                CityBusinessSystem.HorizontalDistance(crew.transform.position, point) < ArriveRadius + 4f) return true;
        return false;
    }

    static AgentController NearestCrew(Vector3 point, float radius)
    {
        if (!BattleManager.instance) return null;
        AgentController best = null;
        float bestDistance = radius;
        foreach (var crew in BattleManager.instance.PlayerAgents)
        {
            if (!crew || !crew.IsAlive || crew.IsActivityLocked || !crew.gameObject.activeInHierarchy || PoliceIntervention.HoldsCrew(crew)) continue;
            float d = CityBusinessSystem.HorizontalDistance(crew.transform.position, point);
            if (d <= bestDistance) { bestDistance = d; best = crew; }
        }
        return best;
    }

    static void News(string message) => CityGameplay.Instance?.PostEvent(message);
}
