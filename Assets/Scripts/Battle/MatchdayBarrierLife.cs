using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The visible life of a Matchday road cordon (see Assets/HOOLIGAN.md §4-5):
///  1. Police unload a barrier stack beside the road and an officer carries each barrier to its slot.
///  2. Rival supporters walk up and push barriers over to force the closure.
///  3. Crew on GUARD or PATROL nearby scares the breakers off ("cordon held").
///  4. Officers re-erect toppled barriers.
/// Animation plays only when the player can see the cordon; off-screen cordons snap to their state.
/// Clearance (sliding barriers aside) stays with CityRoadIncidentSystem, which moves the slots.
/// </summary>
public sealed class MatchdayBarrierLife : MonoBehaviour
{
    enum Phase { Waiting, Carrying, Rising, Standing, Toppling, Down }

    sealed class Slot
    {
        public Transform slot, model, carried;
        public Phase phase;
        public float t, push;
        public EnemyController officer, breaker;
        public int officerLife, breakerLife;
        public bool breakerHostile;
    }

    const float DeterRadius = 9f, PushRadius = 3.2f, PushSeconds = 2.6f;
    static float nextNews;
    static readonly List<MatchdayBarrierLife> live = new List<MatchdayBarrierLife>();
    void OnEnable() => live.Add(this);
    void OnDisable() => live.Remove(this);

    /// <summary>True while rival fans are on their way to, or pushing, a standing barrier.</summary>
    public static bool RivalsAtBarriers
    {
        get
        {
            foreach (var life in live)
                foreach (var s in life.slots)
                    if (s.phase == Phase.Standing && (s.breaker || s.push > 0)) return true;
            return false;
        }
    }
    readonly List<Slot> slots = new List<Slot>(4);
    CityRoadIncidentSystem.RoadIncident incident;
    GameObject stack;
    float attachedAt, nextThink, nextBreaker;

    public static void Attach(CityRoadIncidentSystem.RoadIncident road)
    {
        if (road == null || !road.Props || road.Barriers.Count == 0) return;
        var life = road.Props.AddComponent<MatchdayBarrierLife>();
        life.incident = road;
        life.attachedAt = Time.time;
        life.nextBreaker = Time.time + Random.Range(25f, 40f);
        foreach (var barrier in road.Barriers)
        {
            var model = CordonBarrier.Model(barrier);
            if (!model) continue;
            model.gameObject.SetActive(false);
            life.slots.Add(new Slot { slot = barrier, model = model, phase = Phase.Waiting });
        }
        // The van-side load officers carry from, on the pavement beside the closure.
        var side = road.Props.transform.InverseTransformPoint(road.OfficerWorkPoint);
        side.y = 0;
        life.stack = CordonBarrier.CreateStack(road.Props.transform, side + Vector3.back * 2.5f);
        MatchdayDressing.DressCordon(road.Props.transform, road.Barriers, side + Vector3.back * 2.5f);
    }

    bool Visible => CityActivityStreaming.InView(incident.Location, .15f);
    MatchdayPoliceResponse Response => incident.PoliceResponse;

    void Update()
    {
        if (incident == null || incident.IsCleared || incident.Saved.clearanceRequested || incident.ClearanceProgress > 0)
        {
            StandAll();
            if (stack && (incident == null || incident.IsCleared)) stack.SetActive(false);
            return;
        }
        if (Time.deltaTime <= 0) return;
        foreach (var s in slots) Animate(s);
        if (Time.time < nextThink) return;
        nextThink = Time.time + .35f;
        Think();
    }

    void Think()
    {
        bool visible = Visible;
        var response = Response;
        bool policeReady = response && response.OnSite && !response.Departing;
        // Nobody watching, or no police vehicle available: the cordon is simply already set up.
        if (!visible && Time.time - attachedAt > 2f || Time.time - attachedAt > 45f)
            foreach (var s in slots) if (s.phase == Phase.Waiting) Snap(s, true);

        for (int i = 0; i < slots.Count; i++)
        {
            var s = slots[i];
            switch (s.phase)
            {
                case Phase.Waiting:
                case Phase.Down:
                    if (!policeReady || !visible || AnyCarrying() || RivalNear(s.slot.position, 4f)) break;
                    if (s.phase == Phase.Down && s.t < 6f) break;
                    StartCarry(s, response);
                    break;
                case Phase.Carrying:
                    if (!OfficerValid(s)) { DropCarry(s); Snap(s, s.phase == Phase.Down ? false : !visible); break; }
                    if (CityBusinessSystem.HorizontalDistance(s.officer.transform.position, s.slot.position) < 2.4f || s.t > 9f)
                        BeginRise(s);
                    break;
                case Phase.Standing:
                    UpdateBreaker(s);
                    break;
            }
        }
        if (Time.time >= nextBreaker && MatchdayStreetOperations.Active) SendBreaker();
    }

    // ── Police: carry and place ──────────────────────────────────────────
    void StartCarry(Slot s, MatchdayPoliceResponse response)
    {
        EnemyController officer = null;
        foreach (var candidate in response.Officers)
            if (candidate && candidate.IsAlive && !CarriedBy(candidate)) { officer = candidate; break; }
        if (!officer || !response.Borrow(officer, 12f)) return;
        if (!officer.WalkToRally(s.slot.position)) { response.Release(officer); return; }
        s.officer = officer;
        s.officerLife = officer.LifeRevision;
        s.carried = CordonBarrier.CreateModel(officer.transform, KindOf(s));
        s.carried.localPosition = new Vector3(0, .25f, .55f);
        s.carried.localRotation = Quaternion.Euler(0, 90, 0);
        s.carried.localScale = Vector3.one * .8f;
        s.phase = Phase.Carrying;
        s.t = 0;
    }

    void BeginRise(Slot s)
    {
        DropCarry(s);
        s.model.gameObject.SetActive(true);
        s.phase = Phase.Rising;
        s.t = 0;
    }

    void DropCarry(Slot s)
    {
        if (s.carried) Destroy(s.carried.gameObject);
        s.carried = null;
        if (s.officer) Response?.Release(s.officer);
        s.officer = null;
    }

    // ── Rival supporters: push barriers over ─────────────────────────────
    void SendBreaker()
    {
        nextBreaker = Time.time + Random.Range(30f, 50f);
        if (!Visible && !CityActivityStreaming.Interested(incident.Location)) return;
        Slot target = null;
        foreach (var s in slots) if (s.phase == Phase.Standing && !s.breaker) { target = s; break; }
        if (target == null || !BattleManager.instance) return;
        EnemyController best = null;
        float bestDistance = 45f;
        foreach (var enemy in BattleManager.instance.EnemyAgents)
        {
            if (!IsBreakerCandidate(enemy) || enemy.IsEscorting) continue;
            float distance = CityBusinessSystem.HorizontalDistance(enemy.transform.position, target.slot.position);
            if (distance < bestDistance) { bestDistance = distance; best = enemy; }
        }
        bool hostile = best ? best.isHostile : false;
        if (!best || !best.TryBeginEscort(target.slot.position + incident.Direction * 1.2f, true)) return;
        target.breakerHostile = hostile;
        target.breaker = best;
        target.breakerLife = best.LifeRevision;
        target.push = 0;
        if (Visible) News($"RIVAL FANS heading for the {incident.District} barriers · send crew on PATROL or GUARD.");
    }

    void UpdateBreaker(Slot s)
    {
        var pusher = s.breaker && s.breaker.IsAlive && s.breaker.LifeRevision == s.breakerLife ? s.breaker : null;
        if (!pusher) { s.breaker = null; pusher = NearestRival(s.slot.position, PushRadius); }
        if (!pusher) { s.push = 0; return; }
        if (CityBusinessSystem.HorizontalDistance(pusher.transform.position, s.slot.position) > PushRadius) return;
        if (CrewOnDutyNear(s.slot.position))
        {
            // Your patrol/guard holds the cordon: the breakers back off.
            ReleaseBreaker(s);
            var state = GameManager.Data?.MatchdayStreet;
            if (state != null) state.barriersHeld++;
            News($"CORDON HELD · your crew stopped rival fans at the {incident.District} barriers.");
            GameFeedback.Emit(GameFeedbackEvent.TaskComplete);
            return;
        }
        if (PoliceNear(s.slot.position, 4.5f)) { s.push = 0; return; }
        s.push += .35f;
        if (s.push < PushSeconds) return;
        s.phase = Phase.Toppling;
        s.t = 0;
        ReleaseBreaker(s);
        var data = GameManager.Data?.MatchdayStreet;
        if (data != null) data.barriersBroken++;
        GameAudio.Play("impact");
        News($"BARRIER DOWN · rival fans pushed through at {incident.District}. Police are resetting it.");
    }

    void ReleaseBreaker(Slot s)
    {
        if (s.breaker && s.breaker.IsAlive) { s.breaker.EndEscort(); s.breaker.HoldFire(false); s.breaker.isHostile = s.breakerHostile; }
        s.breaker = null;
        s.push = 0;
    }

    // ── Animation ────────────────────────────────────────────────────────
    void Animate(Slot s)
    {
        s.t += Time.deltaTime;
        switch (s.phase)
        {
            case Phase.Carrying:
                if (s.carried) s.carried.localPosition = new Vector3(0, .25f + Mathf.Abs(Mathf.Sin(s.t * 9f)) * .06f, .55f);
                break;
            case Phase.Rising:
            {
                // Lowered from carry height, tipped up onto its feet with a small settle.
                float k = Mathf.Clamp01(s.t / .8f);
                float tilt = Mathf.Lerp(80f, 0f, Mathf.SmoothStep(0, 1, k)) + Mathf.Sin(k * Mathf.PI) * -6f;
                s.model.localRotation = Quaternion.Euler(tilt, 0, 0);
                s.model.localPosition = Vector3.up * (1 - k) * .3f;
                if (k >= 1) { s.model.localRotation = Quaternion.identity; s.model.localPosition = Vector3.zero; s.phase = Phase.Standing; }
                break;
            }
            case Phase.Toppling:
            {
                float k = Mathf.Clamp01(s.t / .55f);
                s.model.localRotation = Quaternion.Euler(Mathf.Lerp(0, 86, k * k), 0, Mathf.Sin(k * Mathf.PI) * 8f);
                if (k >= 1) { s.phase = Phase.Down; s.t = 0; }
                break;
            }
            case Phase.Standing:
                if (s.push > 0) s.model.localRotation = Quaternion.Euler(Mathf.Sin(Time.time * 18f) * 4f * Mathf.Clamp01(s.push), 0, 0);
                else if (s.model.localRotation != Quaternion.identity) s.model.localRotation = Quaternion.identity;
                break;
        }
    }

    void Snap(Slot s, bool standing)
    {
        DropCarry(s);
        s.model.gameObject.SetActive(true);
        s.model.localPosition = Vector3.zero;
        s.model.localRotation = standing ? Quaternion.identity : Quaternion.Euler(86, 0, 0);
        s.phase = standing ? Phase.Standing : Phase.Down;
        s.t = 0;
    }

    void StandAll()
    {
        foreach (var s in slots)
        {
            if (s.phase == Phase.Standing) continue;
            ReleaseBreaker(s);
            Snap(s, true);
        }
    }

    // ── Queries ──────────────────────────────────────────────────────────
    static CordonBarrier.Kind KindOf(Slot s) => s.slot.name.StartsWith("Police crowd") ? CordonBarrier.Kind.Crowd : CordonBarrier.Kind.Roadblock;
    bool AnyCarrying() { foreach (var s in slots) if (s.phase == Phase.Carrying || s.phase == Phase.Rising) return true; return false; }
    bool CarriedBy(EnemyController officer) { foreach (var s in slots) if (s.officer == officer) return true; return false; }
    bool OfficerValid(Slot s) => s.officer && s.officer.IsAlive && s.officer.LifeRevision == s.officerLife && s.officer.gameObject.activeInHierarchy;

    static bool IsBreakerCandidate(EnemyController enemy) =>
        enemy && enemy.IsAlive && enemy.gameObject.activeInHierarchy && enemy.firmName != "POLICE" &&
        !enemy.IsHomeMatchdaySupporter && !RivalSettlement.IsSettled(enemy.firmName) &&
        (enemy.MatchdayRole == MatchdayUnitRole.RivalSupporter || enemy.isHostile);

    static EnemyController NearestRival(Vector3 point, float radius)
    {
        if (!BattleManager.instance) return null;
        EnemyController best = null;
        float bestDistance = radius;
        foreach (var enemy in BattleManager.instance.EnemyAgents)
        {
            if (!IsBreakerCandidate(enemy)) continue;
            float distance = CityBusinessSystem.HorizontalDistance(enemy.transform.position, point);
            if (distance <= bestDistance) { bestDistance = distance; best = enemy; }
        }
        return best;
    }

    static bool RivalNear(Vector3 point, float radius) => NearestRival(point, radius);

    // ── Read-only views for fixtures and HUD ─────────────────────────────
    public static IReadOnlyList<MatchdayBarrierLife> All => live;
    public int SlotCount => slots.Count;
    public bool IsStanding(int index) => slots[index].phase == Phase.Standing;
    public bool IsBeingCarried(int index) => slots[index].phase == Phase.Carrying || slots[index].phase == Phase.Rising;
    public bool IsDown(int index) => slots[index].phase == Phase.Toppling || slots[index].phase == Phase.Down;
    public bool ModelVisible(int index) => slots[index].model && slots[index].model.gameObject.activeInHierarchy;
    public Vector3 SlotPosition(int index) => slots[index].slot.position;
    public bool PoliceCovers(int index) => PoliceNear(slots[index].slot.position, 4.5f);

    static bool PoliceNear(Vector3 point, float radius)
    {
        if (!BattleManager.instance) return false;
        foreach (var enemy in BattleManager.instance.EnemyAgents)
            if (enemy && enemy.IsAlive && enemy.firmName == "POLICE" &&
                CityBusinessSystem.HorizontalDistance(enemy.transform.position, point) < radius) return true;
        return false;
    }

    /// <summary>The real use of GUARD and PATROL on Matchday: a member on duty near a cordon deters breakers.</summary>
    public static bool CrewOnDutyNear(Vector3 point)
    {
        if (!BattleManager.instance) return false;
        foreach (var crew in BattleManager.instance.PlayerAgents)
            if (crew && crew.IsAlive && !crew.IsActivityLocked && crew.CurrentOrder != AgentController.StandingOrder.None &&
                CityBusinessSystem.HorizontalDistance(crew.transform.position, point) < DeterRadius) return true;
        return false;
    }

    static void News(string message)
    {
        if (Time.unscaledTime < nextNews) return;
        nextNews = Time.unscaledTime + 12f;
        CityGameplay.Instance?.PostEvent(message);
    }

    void OnDestroy()
    {
        foreach (var s in slots) { if (s.carried) Destroy(s.carried.gameObject); ReleaseBreaker(s); }
    }
}
