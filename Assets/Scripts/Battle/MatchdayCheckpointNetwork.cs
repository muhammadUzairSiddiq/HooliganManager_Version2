using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;

/// <summary>
/// Matchday police checkpoints across the whole city (owner request 05 Dec 2026: "10x more road
/// blockage, police do something useful, activate only where the camera is").
///
/// Up to <see cref="MaximumCheckpoints"/> road closures are planned when a Home Matchday starts.
/// Each one is cheap data until the camera's interest range (<see cref="CityActivityStreaming.Interested"/>,
/// which follows fast and slow camera moves with a predicted focus) covers it. Then it goes live:
/// road barriers, crowd barriers, a marked van with beacons, three officers and a supporter group.
///
/// A live checkpoint runs a loop with a visible outcome every cycle:
///   Gathering - a home or rival supporter group walks up the pavement toward the line.
///   Holding   - officers face the group and step in to push it back; the group waits at the barrier.
///   Release   - the crowd barrier slides open, officers step aside and the group walks through, or
///   TurnBack  - (rival groups, and some home groups) officers send them back the way they came.
/// Live road closures stop traffic in both directions. Leaving the camera range despawns the
/// bodies and props; the loop's clock keeps running so returning shows a checkpoint mid-shift.
/// </summary>
public sealed class MatchdayCheckpointNetwork : MonoBehaviour
{
    public const int MaximumCheckpoints = 260;
    const float MinimumSpacing = 42f, HomeClearance = 40f, OfficerCount = 3;

    public enum Phase { Gathering, Holding, Release, TurnBack, Reset }

    public sealed class Checkpoint
    {
        public int Index;
        public Vector3 Point, Forward, WalkA, WalkB;
        public Phase Phase;
        public float PhaseEnd, NextPush;
        public int Cycle, Released, TurnedBack;
        public bool RivalGroup, Live;
        internal bool Wanted;
        internal GameObject Props;
        internal Transform Gate, Van;
        internal Renderer Blue, Red;
        public readonly List<EnemyController> Officers = new List<EnemyController>(3);
        public readonly List<EnemyController> Fans = new List<EnemyController>(8);
        internal TMPro.TextMeshPro Label;
        public Vector3 Side => Vector3.Cross(Vector3.up, Forward);
        public Vector3 Line => (WalkA + WalkB) * .5f;
    }

    public static MatchdayCheckpointNetwork Instance { get; private set; }
    public IReadOnlyList<Checkpoint> Checkpoints => checkpoints;
    public int LiveCount { get; private set; }
    public int PlannedCount => checkpoints.Count;
    /// <summary>True once this Matchday's checkpoint plan has finished (planning is spread over frames).</summary>
    public bool IsPlanned => planned && !planning;
    public int TotalReleased { get; private set; }
    public int TotalTurnedBack { get; private set; }

    readonly List<Checkpoint> checkpoints = new List<Checkpoint>();
    bool planning, planned;
    float nextInterestCheck;
    bool lastFlavour;

    public static void Ensure()
    {
        if (!Instance) new GameObject("MATCHDAY POLICE CHECKPOINTS").AddComponent<MatchdayCheckpointNetwork>();
    }

    void Awake() { Instance = this; }
    void OnDestroy() { if (Instance == this) Instance = null; }

    static bool Running =>
        CityGameplay.HomeMode && !PoliceCityMode.Active && BattleManager.instance && BattleManager.instance.BattleActive;
    /// <summary>Matchday flavour: supporter checkpoints. Otherwise: police stop and search of local and rival lads.</summary>
    public static bool MatchdayFlavour => StadiumMatchdayActivity.IsMatchdayActive;
    /// <summary>At most this many checkpoints are live at once: the ones nearest the camera.</summary>
    public static int MaximumLive => Application.isMobilePlatform ? 3 : 4;

    /// <summary>True for a checkpoint's own officer or fan; other police systems must not re-task them.</summary>
    public static bool Owns(EnemyController actor)
    {
        var self = Instance;
        if (!self || !actor || self.LiveCount == 0) return false;
        foreach (var c in self.checkpoints)
            if (c.Live && (c.Officers.Contains(actor) || c.Fans.Contains(actor))) return true;
        return false;
    }

    /// <summary>Traffic stops at a live checkpoint (both directions).</summary>
    public static bool BlocksTraffic(Vector3 position, Vector3 forward)
    {
        var self = Instance;
        if (!self || self.LiveCount == 0) return false;
        foreach (var c in self.checkpoints)
        {
            if (!c.Live) continue;
            var delta = c.Point - position; delta.y = 0;
            float ahead = Vector3.Dot(delta, forward);
            if (ahead > -.5f && ahead < 13f && Vector3.Cross(delta, forward).sqrMagnitude < 5.8f * 5.8f) return true;
        }
        return false;
    }

    readonly List<Checkpoint> ranked = new List<Checkpoint>();

    void Update()
    {
        if (!Running)
        {
            if (planned || checkpoints.Count > 0) TearDown();
            return;
        }
        if (!planned && !planning) StartCoroutine(Plan());
        if (checkpoints.Count == 0) return; // sites near the camera are planned first and run while the rest plan
        bool flavour = MatchdayFlavour;
        if (flavour != lastFlavour)
        {
            // Matchday starting or ending changes who is on the street; live scenes restart with the right people.
            lastFlavour = flavour;
            liveQueue.Clear();
            foreach (var c in checkpoints) if (c.Live) GoDormant(c);
        }

        // The camera decides where life is: every 0.25 s the checkpoints nearest the camera's (predicted)
        // focus and inside its view footprint go live, up to MaximumLive; everything else is dormant.
        if (Time.unscaledTime >= nextInterestCheck)
        {
            nextInterestCheck = Time.unscaledTime + .25f;
            SelectLive();
        }
        if (liveQueue.Count > 0)
        {
            var next = liveQueue[0];
            liveQueue.RemoveAt(0);
            if (!next.Live) GoLive(next);
        }
        int live = 0;
        foreach (var c in checkpoints)
        {
            if (c.Live) { live++; TickLive(c); }
            else TickDormant(c);
        }
        LiveCount = live;
    }

    void SelectLive()
    {
        Vector3 focus = CityActivityStreaming.PredictedFocus, now = CityActivityStreaming.Focus;
        float reach = CityActivityStreaming.Footprint + 25f;
        ranked.Clear();
        foreach (var c in checkpoints)
        {
            float d = Mathf.Min(Flat(c.Point - focus), Flat(c.Point - now));
            // Live ones get a wider margin so a small pan does not flicker them away.
            float limit = c.Live ? reach + 45f : reach;
            if (d < limit * limit || CityActivityStreaming.InView(c.Point, .05f)) ranked.Add(c);
        }
        ranked.Sort((x, y) => Mathf.Min(Flat(x.Point - focus), Flat(x.Point - now)).CompareTo(Mathf.Min(Flat(y.Point - focus), Flat(y.Point - now))));
        int keep = Mathf.Min(MaximumLive, ranked.Count);
        for (int i = 0; i < ranked.Count; i++) ranked[i].Wanted = i < keep;
        // Scenes that leave go dormant at once; scenes that arrive are queued nearest-first and built one per
        // frame (Update), so a fast pan that brings several into range does not build them all in one frame.
        // The interest range reaches past the camera footprint, so a queued scene is still built before it is seen.
        liveQueue.Clear();
        for (int i = 0; i < keep; i++) if (!ranked[i].Live) liveQueue.Add(ranked[i]);
        foreach (var c in checkpoints)
        {
            if (!c.Wanted && c.Live) GoDormant(c);
            c.Wanted = false;
        }
    }

    readonly List<Checkpoint> liveQueue = new List<Checkpoint>();

    // ── Planning ─────────────────────────────────────────────────────────

    IEnumerator Plan()
    {
        planning = true;
        yield return null;
        var lanes = FindFirstObjectByType<ITHappy.SplineConnector>();
        var city = CityGameplay.Instance;
        var stadium = StadiumMatchdayActivity.Instance;
        if (!lanes || lanes.Splines == null || !city) { planning = false; planned = true; yield break; }
        Vector3 home = city.Home;
        Vector3 focus = CityActivityStreaming.Focus != Vector3.zero ? CityActivityStreaming.Focus : stadium ? stadium.StadiumApproach : home;

        var candidates = new List<(Vector3 point, Vector3 forward)>();
        foreach (var lane in lanes.Splines)
        {
            if (lane.length < 18 || lane.crossIndex >= 0) continue;
            var direction = Vector3.ProjectOnPlane(lane.p3 - lane.p0, Vector3.up).normalized;
            if (Mathf.Max(Mathf.Abs(direction.x), Mathf.Abs(direction.z)) < .96f) continue;
            candidates.Add((ITHappy.MathExtension.EvaluateCuibic(lane.p0, lane.p1, lane.p2, lane.p3, .5f), direction));
        }
        // Every street in the city is a candidate; spacing alone keeps them apart, so wherever the camera
        // goes there is a checkpoint site within its view (the old cap of 48 clustered them at the stadium).
        candidates.Sort((x, y) => Flat(x.point - focus).CompareTo(Flat(y.point - focus)));

        var roads = CityRoadIncidentSystem.Instance;
        int tested = 0;
        foreach (var candidate in candidates)
        {
            if (checkpoints.Count >= MaximumCheckpoints) break;
            if (++tested % 10 == 0) yield return null;
            if (Flat(candidate.point - home) < HomeClearance * HomeClearance) continue;
            if (!CityRoadIncidentSystem.TrySite(candidate.point, out var point, out var forward, out var a, out var b, candidate.forward)) continue;
            if (Flat(point - home) < HomeClearance * HomeClearance) continue;
            bool crowded = false;
            foreach (var other in checkpoints) if (Flat(other.Point - point) < MinimumSpacing * MinimumSpacing) { crowded = true; break; }
            if (!crowded && roads)
                foreach (var cordon in roads.ActiveIncidents) if (Flat(cordon.Location - point) < 30f * 30f) { crowded = true; break; }
            if (crowded) continue;
            int index = checkpoints.Count;
            checkpoints.Add(new Checkpoint
            {
                Index = index, Point = point, Forward = forward, WalkA = a, WalkB = b,
                // Stagger the loops so the city is not in lockstep.
                Phase = Phase.Reset, PhaseEnd = Time.time + (index * 2.3f) % 9f, RivalGroup = index % 3 == 1
            });
        }
        planning = false;
        planned = true;
        lastFlavour = MatchdayFlavour;
    }

    static float Flat(Vector3 v) { v.y = 0; return v.sqrMagnitude; }

    // ── Dormant (off-camera) clock ───────────────────────────────────────

    void TickDormant(Checkpoint c)
    {
        if (Time.time < c.PhaseEnd) return;
        // Off camera the same loop completes on its clock, without bodies.
        switch (c.Phase)
        {
            case Phase.Gathering: Enter(c, Phase.Holding, Random.Range(8f, 14f)); break;
            case Phase.Holding:
                bool release = !c.RivalGroup && c.Cycle % 3 != 2;
                if (release) { c.Released++; TotalReleased++; } else { c.TurnedBack++; TotalTurnedBack++; }
                Enter(c, release ? Phase.Release : Phase.TurnBack, 10f);
                break;
            default: NextCycle(c); break;
        }
    }

    // ── Live (in camera range) ───────────────────────────────────────────

    void GoLive(Checkpoint c)
    {
        c.Live = true;
        BuildProps(c);
        SpawnOfficers(c);
        // The camera just arrived: show the scene now. A group mid-hold is put back at the line; otherwise a
        // new group starts a few metres short of the line so the hold begins within seconds.
        if (c.Phase == Phase.Holding) SpawnFans(c, true);
        else
        {
            c.Cycle++;
            c.RivalGroup = (c.Cycle + c.Index) % 3 == 1;
            Enter(c, Phase.Gathering, 14f);
            SpawnFans(c, false, 6f);
        }
        ApplyGate(c, 0f);
    }

    void GoDormant(Checkpoint c)
    {
        c.Live = false;
        foreach (var officer in c.Officers) Despawn(officer);
        foreach (var fan in c.Fans) Despawn(fan);
        c.Officers.Clear();
        c.Fans.Clear();
        if (c.Props) Destroy(c.Props);
        c.Props = null; c.Gate = null; c.Van = null; c.Label = null;
    }

    static void Despawn(EnemyController actor)
    {
        if (actor && BattleManager.instance) BattleManager.instance.DespawnMatchdayFighter(actor);
    }

    void TearDown()
    {
        StopAllCoroutines();
        liveQueue.Clear();
        foreach (var c in checkpoints) if (c.Live) GoDormant(c);
        checkpoints.Clear();
        planned = planning = false;
        LiveCount = 0;
    }

    void TickLive(Checkpoint c)
    {
        c.Officers.RemoveAll(o => !o || !o.IsAlive || !o.gameObject.activeInHierarchy);
        c.Fans.RemoveAll(f => !f || !f.IsAlive || !f.gameObject.activeInHierarchy);
        if (c.Officers.Count < OfficerCount && Time.frameCount % 30 == c.Index % 30) SpawnOfficers(c);

        bool flash = Mathf.FloorToInt(Time.time * 6 + c.Index) % 2 == 0;
        if (c.Blue) c.Blue.enabled = flash;
        if (c.Red) c.Red.enabled = !flash;

        switch (c.Phase)
        {
            case Phase.Gathering:
                if (c.Fans.Count == 0 && Time.time > c.PhaseEnd - 16f) SpawnFans(c, false);
                // The group arrives at the line: the hold begins.
                bool arrived = c.Fans.Count > 0 && c.Fans.TrueForAll(f => Flat(f.transform.position - QueuePoint(c, c.Fans.IndexOf(f))) < 2.2f * 2.2f);
                if (arrived || Time.time >= c.PhaseEnd)
                {
                    Enter(c, Phase.Holding, Random.Range(8f, 14f));
                    c.NextPush = Time.time + 1.5f;
                }
                break;
            case Phase.Holding:
                Face(c.Officers, c.Line - c.Forward * 6f);
                Face(c.Fans, c.Line);
                if (Time.time >= c.NextPush) Push(c);
                if (Time.time >= c.PhaseEnd)
                {
                    bool release = !c.RivalGroup && c.Cycle % 3 != 2;
                    if (release) BeginRelease(c); else BeginTurnBack(c);
                }
                break;
            case Phase.Release:
                // Opens over the first 1.5 s of the 9 s release and stays open until the reset.
                ApplyGate(c, Mathf.Clamp01((9f - (c.PhaseEnd - Time.time)) / 1.5f));
                if (Time.time >= c.PhaseEnd) CloseAndReset(c);
                break;
            case Phase.TurnBack:
                if (Time.time >= c.PhaseEnd) CloseAndReset(c);
                break;
            case Phase.Reset:
                if (Time.time >= c.PhaseEnd) NextCycle(c);
                break;
        }
        if (c.Label)
        {
            bool match = MatchdayFlavour;
            string title = match ? "POLICE CHECKPOINT" : "POLICE STOP & SEARCH";
            string who = match ? (c.RivalGroup ? "AWAY FANS" : "HOME FANS") : (c.RivalGroup ? "RIVAL LADS" : "LOCAL LADS");
            c.Label.text = c.Phase switch
            {
                Phase.Gathering => title + "\n" + who + " APPROACHING",
                Phase.Holding => $"{title}\nHOLDING {who} · {Mathf.Max(0, c.PhaseEnd - Time.time):0}s",
                Phase.Release => title + "\nLETTING THEM THROUGH",
                Phase.TurnBack => title + "\n" + who + " SENT BACK",
                _ => title + "\nROAD CLOSED"
            };
            if (Camera.main) c.Label.transform.rotation = Camera.main.transform.rotation;
        }
    }

    void Enter(Checkpoint c, Phase phase, float seconds)
    {
        c.Phase = phase;
        c.PhaseEnd = Time.time + seconds;
    }

    void NextCycle(Checkpoint c)
    {
        c.Cycle++;
        c.RivalGroup = (c.Cycle + c.Index) % 3 == 1;
        Enter(c, Phase.Gathering, 26f);
        if (c.Live) foreach (var fan in c.Fans) Despawn(fan);
        c.Fans.Clear();
        if (c.Live) SpawnFans(c, false);
    }

    void BeginRelease(Checkpoint c)
    {
        Enter(c, Phase.Release, 9f);
        c.Released++; TotalReleased++;
        // Officers step to the kerb and the group walks through the gap.
        for (int i = 0; i < c.Officers.Count; i++)
            c.Officers[i].TryBeginEscort(c.Line + c.Side * (i % 2 == 0 ? 2.6f : -2.6f) + c.Forward * (i * .8f), false);
        var through = c.WalkB + c.Forward * 16f;
        for (int i = 0; i < c.Fans.Count; i++)
            c.Fans[i].TryBeginEscort(through + c.Side * ((i % 3) - 1) * 1.3f - c.Forward * (i / 3) * 1.4f, false);
    }

    void BeginTurnBack(Checkpoint c)
    {
        Enter(c, Phase.TurnBack, 9f);
        c.TurnedBack++; TotalTurnedBack++;
        // Officers advance a step to move the group on; the group retreats up the street.
        for (int i = 0; i < c.Officers.Count; i++)
            c.Officers[i].TryBeginEscort(OfficerPost(c, i) - c.Forward * 2.2f, false);
        var back = c.WalkA - c.Forward * 26f;
        for (int i = 0; i < c.Fans.Count; i++)
            c.Fans[i].TryBeginEscort(back + c.Side * ((i % 3) - 1) * 1.3f - c.Forward * (i / 3) * 1.4f, false);
    }

    void CloseAndReset(Checkpoint c)
    {
        ApplyGate(c, 0f);
        for (int i = 0; i < c.Officers.Count; i++) c.Officers[i].TryBeginEscort(OfficerPost(c, i), false);
        foreach (var fan in c.Fans) Despawn(fan);
        c.Fans.Clear();
        Enter(c, Phase.Reset, Random.Range(3f, 7f));
    }

    void Push(Checkpoint c)
    {
        c.NextPush = Time.time + Random.Range(2.5f, 4.5f);
        if (c.Officers.Count == 0) return;
        // One officer steps into the front row and back: the line visibly holds the crowd.
        var officer = c.Officers[Random.Range(0, c.Officers.Count)];
        int index = c.Officers.IndexOf(officer);
        bool forward = Flat(officer.transform.position - OfficerPost(c, index)) < .5f;
        officer.TryBeginEscort(forward ? OfficerPost(c, index) - c.Forward * 1.3f : OfficerPost(c, index), false);
        // The front of the crowd gives ground a little when pushed.
        if (forward)
            for (int i = 0; i < Mathf.Min(3, c.Fans.Count); i++)
                c.Fans[i].TryBeginEscort(QueuePoint(c, i) - c.Forward * .9f, false);
    }

    static void Face(List<EnemyController> actors, Vector3 point)
    {
        foreach (var actor in actors)
        {
            if (!actor) continue;
            var nav = actor.GetComponent<NavMeshAgent>();
            if (nav && nav.enabled && nav.velocity.sqrMagnitude > .04f) continue;
            var direction = point - actor.transform.position; direction.y = 0;
            if (direction.sqrMagnitude < .01f) continue;
            actor.transform.rotation = Quaternion.RotateTowards(actor.transform.rotation, Quaternion.LookRotation(direction), 240f * Time.deltaTime);
        }
    }

    static Vector3 OfficerPost(Checkpoint c, int index) => c.Line - c.Forward * 1.4f + c.Side * (index - 1) * 1.7f;
    static Vector3 QueuePoint(Checkpoint c, int index) => c.Line - c.Forward * (3.6f + index / 3 * 1.5f) + c.Side * ((index % 3) - 1) * 1.35f;

    void SpawnOfficers(Checkpoint c)
    {
        var bm = BattleManager.instance;
        if (!bm) return;
        for (int i = c.Officers.Count; i < OfficerCount; i++)
        {
            var officer = bm.SpawnMatchdayFighter(OfficerPost(c, i), "POLICE", new Color(.15f, .4f, .85f), 140, 0,
                MatchdayUnitRole.Police, "CHECKPOINT " + c.Index, essential: true, always: true);
            if (!officer) break;
            Prepare(officer);
            officer.TryBeginEscort(OfficerPost(c, i), false);
            c.Officers.Add(officer);
        }
    }

    void SpawnFans(Checkpoint c, bool atLine, float approach = 16f)
    {
        var bm = BattleManager.instance;
        if (!bm) return;
        int size = 4 + (c.Cycle + c.Index) % 4;
        var color = c.RivalGroup ? new Color(.8f, .18f, .12f) : new Color(.15f, .65f, .35f);
        var role = c.RivalGroup ? MatchdayUnitRole.RivalSupporter : MatchdayUnitRole.HomeSupporter;
        string group = MatchdayFlavour ? (c.RivalGroup ? "AWAY FANS" : "HOME FANS") : (c.RivalGroup ? "RIVAL LADS" : "LOCAL LADS");
        for (int i = 0; i < size; i++)
        {
            var start = atLine ? QueuePoint(c, i) : QueuePoint(c, i) - c.Forward * approach;
            var fan = bm.SpawnMatchdayFighter(start, group, color, 90, 0, role, group + " · CHECKPOINT " + c.Index, essential: true);
            if (!fan) break;
            Prepare(fan);
            fan.TryBeginEscort(QueuePoint(c, i), false);
            c.Fans.Add(fan);
        }
    }

    static void Prepare(EnemyController actor)
    {
        var march = actor.GetComponent<MatchdayMarch>();
        if (march) march.enabled = false;
        actor.HoldFire(true);
        actor.isHostile = false;
    }

    // ── Props ────────────────────────────────────────────────────────────

    void BuildProps(Checkpoint c)
    {
        var root = new GameObject("Police checkpoint " + c.Index);
        root.transform.SetParent(transform);
        root.transform.position = c.Point;
        root.transform.rotation = Quaternion.LookRotation(c.Forward);
        c.Props = root;
        // Road closure: barriers across the carriageway stop traffic.
        var barriers = new List<Transform>(4);
        for (int lane = 0; lane < 4; lane++)
            barriers.Add(CordonBarrier.Create(root.transform, new Vector3((lane - 1.5f) * 3.28f, 0, 1.3f)));
        MatchdayDressing.DressCordon(root.transform, barriers, new Vector3(-6.5f, 0, -4f));
        // Pavement line: two crowd barriers either side of a gate that opens on release.
        var line = root.transform.InverseTransformPoint(c.Line); line.y = 0;
        CordonBarrier.Create(root.transform, line + Vector3.right * 2.6f, CordonBarrier.Kind.Crowd);
        CordonBarrier.Create(root.transform, line - Vector3.right * 2.6f, CordonBarrier.Kind.Crowd);
        c.Gate = CordonBarrier.Create(root.transform, line, CordonBarrier.Kind.Crowd);
        BuildVan(c, root.transform);
        c.Label = ZoneLabelUtil.Create(root.transform, "POLICE CHECKPOINT", 3.5f, 4.5f);
        c.Label.fontSize = 7.5f;
        c.Label.transform.position = c.Line + Vector3.up * 4.2f;
        MiniMapIconFactory.Register(root.transform, MiniMapIconFactory.Kind.Police, "Police checkpoint");
    }

    void BuildVan(Checkpoint c, Transform root)
    {
        var prefab = PoliceManager.instance ? PoliceManager.instance.policeCarPrefab : null;
        if (!prefab) return;
        var request = c.Point - c.Forward * 7f - c.Side * 2.2f;
        var park = NavMesh.SamplePosition(request, out var hit, 3, 1 << 3) ? hit.position : request;
        var van = new GameObject("Parked police van").transform;
        van.SetParent(root);
        van.position = park;
        van.rotation = Quaternion.LookRotation(c.Forward);
        var bounds = PolicePatrolVehicle.CreatePatrolModel(prefab, van);
        float roof = bounds.max.y - park.y + .12f;
        c.Blue = Beacon(van, new Vector3(-.48f, roof, 0), new Color(.12f, .48f, 1f));
        c.Red = Beacon(van, new Vector3(.48f, roof, 0), new Color(1f, .16f, .09f));
        foreach (var collider in van.GetComponentsInChildren<Collider>(true)) collider.enabled = false;
        c.Van = van;
    }

    static Renderer Beacon(Transform van, Vector3 offset, Color color)
    {
        var lens = GameObject.CreatePrimitive(PrimitiveType.Cube);
        lens.name = "Emergency roof light";
        Destroy(lens.GetComponent<Collider>());
        lens.transform.SetParent(van, false);
        lens.transform.localPosition = offset;
        lens.transform.localScale = new Vector3(.65f, .24f, .38f);
        var renderer = lens.GetComponent<Renderer>();
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        var properties = new MaterialPropertyBlock();
        properties.SetColor("_BaseColor", color * 2.6f);
        properties.SetColor("_Color", color * 2.6f);
        renderer.SetPropertyBlock(properties);
        return renderer;
    }

    static void ApplyGate(Checkpoint c, float open)
    {
        if (!c.Gate || !c.Props) return;
        var line = c.Props.transform.InverseTransformPoint(c.Line); line.y = 0;
        c.Gate.localPosition = line + new Vector3(0, 0, -1.6f * open);
        c.Gate.localRotation = Quaternion.Euler(0, 90f * open, 0);
    }
}
