using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.AI;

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
    int day = -1, launched;
    float nextTick;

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
        if (!owner || Time.deltaTime <= 0 || GuidedCityTutorial.CombatSuppressed || !CityGameplay.HomeMode) return;
        var street = owner.StreetOperations;
        if (!street || !street.Automatic || !owner.HasStarted)
        {
            if (raids.Count > 0 && (!owner.HasStarted || owner.IsAftermath)) ClearAll();
            return;
        }
        var data = GameManager.Data;
        if (day != data.MatchDay) { ClearAll(); day = data.MatchDay; launched = State.raidsRepelled + State.raidsLost; }
        if (owner.IsAftermath) { RetreatAll(); return; }
        for (int i = 0; i < raids.Count; i++) UpdateLabel(raids[i]);
        if (Time.time < nextTick) return;
        nextTick = Time.time + .5f;
        if (launched < Waves && owner.ElapsedSeconds >= WaveAt[launched]) LaunchWave(launched);
        for (int i = raids.Count - 1; i >= 0; i--) Tick(raids[i]);
    }

    // ── Launch ───────────────────────────────────────────────────────────
    void LaunchWave(int wave)
    {
        launched = wave + 1;
        string firm = PickFirm();
        int size = WaveSize[Mathf.Clamp(wave, 0, WaveSize.Length - 1)];
        if (wave == Waves - 1)
        {
            // Final push: two targets at once. The player has to split the crew.
            var first = (Target)Random.Range(0, 3);
            var second = (Target)(((int)first + 1 + Random.Range(0, 2)) % 3);
            LaunchRaid(first, size / 2, firm);
            LaunchRaid(second, size - size / 2, firm);
            News($"FINAL PUSH · {firm} hit your {Name(first)} AND {Name(second)}. Split your crew.");
        }
        else
        {
            var target = wave == 0 ? Target.Headquarters : (Target)Random.Range(0, 3);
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
            if (!lad.TryBeginEscort(point + new Vector3((i % 3 - 1) * 1.6f, 0, (i / 3 - 1) * 1.6f), true))
                lad.TryBeginEscort(point, true);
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
                // Hold the result over the target for a moment, then the survivors walk off.
                if (Time.time - raid.phaseAt > 3f) { Withdraw(raid); raid.phase = Phase.Leaving; raid.phaseAt = Time.time; UpdateLabel(raid); }
            }
            else if (Time.time - raid.phaseAt > 25f || Time.time - raid.phaseAt > 8f && !CityActivityStreaming.InView(raid.point, .1f))
                Despawn(raid);
            return;
        }
        // A police stop freezes every rival in its radius: the raid is over either way.
        if (RaidersHeldByPolice(raid))
        {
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
                    lad.AlertToTarget(crew);
                }
            }
        }
        if (counted > 0) atTarget = CityBusinessSystem.HorizontalDistance(centre / counted, raid.point) < ArriveRadius;
        if (crewNear || NearestCrew(raid.point, ArriveRadius))
        {
            raid.phase = Phase.Fighting;
            raid.occupied = Mathf.Max(0, raid.occupied - .5f);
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
            rerouted |= lad.TryBeginEscort(raid.point, true);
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
            lad.TryBeginEscort(raid.point, true);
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
        }
        else
        {
            if (state != null) state.raidsLost++;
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

    void Withdraw(Raid raid)
    {
        for (int i = 0; i < raid.lads.Count; i++)
        {
            var lad = raid.lads[i];
            if (!lad || !lad.IsAlive || lad.LifeRevision != raid.lives[i]) continue;
            lad.StandDown();
            lad.TryBeginEscort(raid.origin, false);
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
            if (raid.Active) { raid.phase = Phase.Leaving; raid.phaseAt = Time.time; Withdraw(raid); }
        for (int i = raids.Count - 1; i >= 0; i--)
            if (Time.time - raids[i].phaseAt > 12f) Despawn(raids[i]);
    }

    void ClearAll()
    {
        for (int i = raids.Count - 1; i >= 0; i--) Despawn(raids[i]);
        raids.Clear();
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
