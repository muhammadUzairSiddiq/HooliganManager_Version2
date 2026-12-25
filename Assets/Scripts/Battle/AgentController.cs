using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// Controls a single player-side 3D agent in the battle scene.
///
/// Required components on the same GameObject (or child for Animator):
///   - NavMeshAgent          — handles pathfinding and movement
///   - CapsuleCollider       — used for selection raycasting
///   - Animator              — 3D character animator (CharacterAnimatorController)
///   - AgentHealthBar        — world-space HP bar (child GO)
///   - SelectionCircle       — dashed circle projector (child GO)
///
/// Animation is fully code-driven via AgentAnimController.
/// The Animator Controller asset needs only states — no parameters, no transitions.
/// </summary>
[RequireComponent(typeof(NavMeshAgent))]
[RequireComponent(typeof(CapsuleCollider))]
public class AgentController : MonoBehaviour
{
    // ── State machine ─────────────────────────────────────────────────────
    public enum State { Idle, MovingToPoint, AutoAttacking, Retreating, Dead }
    public State CurrentState { get; private set; } = State.Idle;
    public enum StandingOrder { None, Guard, Patrol }
    public StandingOrder CurrentOrder { get; private set; }
    public int OrderRevision { get; private set; }
    Vector3 _orderStart, _orderEnd;
    bool _patrolReturning;
    const float DefenceRadius = 12f;
    NavMeshPath _commandPath;
    public Bounds GuardRegion { get; private set; }
    bool rectangularGuard;
    // Save adapters read the standing duty, not a temporary combat destination.
    public Vector3 DutyStart=>_orderStart;
    public Vector3 DutyEnd=>_orderEnd;
    public bool PatrolReturning=>_patrolReturning;
    public bool IsRectangularGuard=>CurrentOrder==StandingOrder.Guard&&rectangularGuard;

    // ── Data (set by BattleManager on spawn) ──────────────────────────────
    public AgentData Data { get; private set; }

    // ── Runtime ───────────────────────────────────────────────────────────
    public float CurrentHp  { get; private set; }
    public bool  IsAlive    => CurrentHp > 0;
    public bool  IsSelected { get; private set; }
    /// <summary>True while carrying out an order; selection and manual commands remain available.</summary>
    public bool  IsOnAssignment { get; private set; }
    /// <summary>Scales hits during a chosen gang fight so larger firms last longer.</summary>
    public float FightPace = 1f;
    static readonly Color SelectedRing = new Color(.12f, 1f, .36f, 1f);
    static readonly Color BusyRing = new Color(1f, .78f, .12f, 1f);
    public Vector3 CommandDestination => _moveTarget;
    public float CurrentTravelSpeed=>Data==null?0:Data.Speed*CrewMovementPreference.SpeedMultiplier*_speedMultiplier*CrewBoosts.Pace;
    public bool IsTargetingFirm(string firm)=>_target&&_target.firmName==firm;

    // ── Inspector ─────────────────────────────────────────────────────────
    [Header("References")]
    public AgentHealthBar healthBar;
    public GameObject     selectionCircle;

    [Header("Animator")]
    [Tooltip("Leave null to auto-find in children")]
    public Animator animator;

    [Header("Attack Settings")]
    [Tooltip("Seconds between attacks")]
    public float attackInterval = 1.2f;

    [Tooltip("Extra range auto-engagement kicks in (multiplier of AttackRange)")]
    public float engageRangeMultiplier = 3f;

    // ── Internal ──────────────────────────────────────────────────────────
    private NavMeshAgent      _nav;
    private AgentAnimController _anim;      // ← code-driven animation helper
    float nextPursuitRefresh, nextSpacingCheck, nextCloserCheck;
    EnemyController HostileWithin(float reach)
    {
        if (BattleManager.instance == null) return null;
        EnemyController best = null; float nearest = reach * reach;
        foreach (var e in BattleManager.instance.EnemyAgents)
        {
            if (!e || !e.IsAlive || !e.isHostile || e.firmName == "POLICE") continue;
            float d = (e.transform.position - transform.position).sqrMagnitude;
            if (d < nearest && !PoliceIntervention.BlocksCombat(this, e)) { nearest = d; best = e; }
        }
        return best;
    }
    Vector3 pursuitAnchor, fightPush;
    private EnemyController   _target;
    bool defendingWithoutOrder;
    Vector3 defenceOrigin;
    int defenceTargetLife;
    private Vector3           _moveTarget;
    private Vector3           _retreatPoint;
    private float             _attackTimer;
    int _hitsTaken;
    private float             _scanTimer;
    float _nextFootstep;
    private UnitAffiliationMarker _affiliationMarker;

    private const float SCAN_INTERVAL = 0.5f;

    // When true the agent stands still in idle — used during the pre-battle
    // cinematic intro so the camera can reveal each team without them fighting.
    private bool _cinematicIdle;
    private bool _activityLocked;
    bool _jobHold;
    public bool IsActivityLocked => _activityLocked;

    public GameObject modelPrefab { get; private set; }

    // ─────────────────────────────────────────────────────────────────────

    public void Initialise(AgentData data, Vector3 retreatPoint, CharacterPortraitRegistry visualRegistry = null)
    {
        Data = data;
        _speedMultiplier=1;
        setup(visualRegistry);
        
        Data          = data;
        CurrentHp     = data.CurrentHp;
        _retreatPoint = retreatPoint;

        // Nav agent
        _nav                  = GetComponent<NavMeshAgent>();
        _nav.speed            = CurrentTravelSpeed;
        _nav.stoppingDistance = GameplayTuning.MeleeRange(data.AttackRange) * 0.9f;
        _nav.angularSpeed     = GameplayTuning.Current.turnSpeed;
        _nav.acceleration     = 13f;

        // Animator — auto-find if not assigned in Inspector
        if (animator == null)
            animator = GetComponentInChildren<Animator>();

        // Build the code-driven animation controller.
        // It randomises run style internally so each agent looks different.
        _anim = new AgentAnimController(animator);
        attackInterval = GameplayTuning.Current.attackInterval;
        _attackTimer = HooliganManager.NewCity.Police.SimRandom.Range(0f, attackInterval * .4f);

        // Health bar
        healthBar?.Initialise(transform, false);
        RefreshHealthBar();

        // Selection indicator — hollow ring only while selected (no always-on rings).
        if (selectionCircle != null)
        {
            selectionCircle.transform.localScale *= 2f;
            selectionCircle.SetActive(false);
        }
        if (NewCityHooligan.Active && NewCityHooligan.WorldUI("UI_SelectionRing") is GameObject ringPrefab)
        {   // WP9b: thin WP12 team ring at the feet (replaces the green gear circle), shown while selected
            _wp12Ring = Instantiate(ringPrefab, transform, false); _wp12Ring.name = "WP12 selection ring";
            _wp12Ring.transform.localPosition = Vector3.up * .05f;
            NewCityHooligan.RegisterDisplay(_wp12Ring.transform, 1f);   // ring grows with the displayed body
            var ring = _wp12Ring.GetComponent<HooliganManager.NewCity.UI.WorldUIRing>();
            if (ring) { ring.Set(HooliganManager.NewCity.UI.WorldUITeam.Home, .62f); ring.overrideColour = true; ring.colour = SelectedRing; ring.Rebuild(); }   // 25 Dec: green like the kit and the tutorial text
            _wp12Ring.SetActive(false);
        }
        else
        {
            _affiliationMarker = UnitAffiliationMarker.Attach(transform, new Color(.12f, 1f, .36f, 1f), 1.28f, true);
            _affiliationMarker?.SetVisible(false);
        }

        // Make controlled people and their tap targets clearly readable on phones.
        // NavMesh spacing stays unchanged so larger visuals do not block streets.
        var capsule = GetComponent<CapsuleCollider>();
        if (capsule != null) { capsule.radius = .58f; capsule.height = 3.2f; capsule.center = Vector3.up * 1.6f; }

        SetState(State.Idle);
    }

    private void setup(CharacterPortraitRegistry visualRegistry = null)
    {
        // 23 Dec (Group B): the old role-model registries are retired. The new city spawns WP6b only (CrewMember below), so an
        // empty registry is fine there; the old city is no longer shipped, an empty registry elsewhere just spawns no model.
        var registry = visualRegistry ? visualRegistry : BattleManager.instance.portraitRegistry;
        bool hasRegistry = registry != null && registry.entries != null && registry.entries.Count > 0;
        if (!hasRegistry && !NewCityHooligan.Active)
        {
            Debug.LogWarning("[AgentController] portraitRegistry is empty — no character model will be spawned.");
            return;
        }
        int index = hasRegistry ? Mathf.Clamp(Data != null ? Data.PortraitIndex : Random.Range(0, registry.entries.Count), 0, registry.entries.Count - 1) : 0;
        var entry = hasRegistry ? registry.entries[index] : new CharacterPortraitRegistry.Entry();
        GameObject characterPrefab = entry.optimizedModelPrefab ? entry.optimizedModelPrefab : entry.modelPrefab;
        // WP9b: in the new city every crew member is a WP6 home fan in the team kit, with its own AC_Fan controller
        bool wp6 = false;
        if (NewCityHooligan.Active) { characterPrefab = NewCityHooligan.CrewMember(Data, name); wp6 = true; }   // WP13 T1: WP6b only, Josh Home leads
        if (characterPrefab == null) return;

        modelPrefab = characterPrefab;

        GameObject spawnedCharacter = Instantiate(characterPrefab, transform.position, transform.rotation, transform);
        if (wp6) { NewCityHooligan.RegisterDisplay(spawnedCharacter.transform, HooliganManager.NewCity.CharacterSizing.Fit(spawnedCharacter, characterPrefab)); LadLooks.Dress(spawnedCharacter, Data); OutfitService.Apply(spawnedCharacter.transform); }
        else
        {
            GameplayTuning.ScaleModel(spawnedCharacter.transform);
            // Friendly tactical identity is green, matching the squad markers (not the club-brand save color).
            CrewKit.PaintShirt(spawnedCharacter.transform, new Color(.12f,.85f,.25f));
            CityCharacterBudget.Apply(spawnedCharacter);
        }

        // Add the Animator component dynamically
        animator = spawnedCharacter.GetComponent<Animator>();
        if (!animator) animator=spawnedCharacter.AddComponent<Animator>();
        if (!wp6 || !animator.runtimeAnimatorController)
            animator.runtimeAnimatorController = entry.animatorController != null ? entry.animatorController : BattleManager.instance.characterAnimator;
        animator.Rebind();

        // Set rendering layer to match the agent so they receive the same lighting.
        SkinnedMeshRenderer[] skinnedMeshRenderers = spawnedCharacter.transform
            .Cast<Transform>()
            .Select(child => child.GetComponent<SkinnedMeshRenderer>())
            .Where(renderer => renderer != null)
            .ToArray();
        var renderLayers = RenderingLayerMask.GetMask("Default", "Agent Light Layer");
        foreach (SkinnedMeshRenderer smr in skinnedMeshRenderers)
        {
            Debug.Log($"Setting rendering layer for {smr.gameObject.name}");
            smr.renderingLayerMask = renderLayers;
        }
    }

    // ── Selection ─────────────────────────────────────────────────────────
    public void SetSelected(bool selected)
    {
        IsSelected = selected;
        if (selectionCircle) selectionCircle.SetActive(false);
        RefreshOrderRing();
    }

    public void BeginAssignment()
    {
        if (!IsAlive) return;
        IsOnAssignment = true;
        RefreshOrderRing();
    }

    public void EndAssignment()
    {
        IsOnAssignment = false;
        FightPace = 1f;
        RefreshOrderRing();
    }

    GameObject _wp12Ring;
    void RefreshOrderRing()
    {
        if (_wp12Ring) _wp12Ring.SetActive(IsSelected && IsAlive);
        if (_affiliationMarker == null) return;
        if (IsSelected)
        {
            _affiliationMarker.KeepVisibleWhenIdle = false;
            _affiliationMarker.ApplyColor(SelectedRing);
            _affiliationMarker.SetVisible(true);
            _affiliationMarker.SetSelected(true);
        }
        else
        {
            _affiliationMarker.KeepVisibleWhenIdle = false;
            _affiliationMarker.SetVisible(false);
        }
    }

    // ── Cinematic idle lock ───────────────────────────────────────────────
    /// <summary>
    /// When locked = true the agent freezes in idle (NavMesh stopped, no combat).
    /// Call with false after the intro sequence finishes to release normal AI.
    /// </summary>
    public void SetCinematicIdle(bool locked)
    {
        _cinematicIdle = locked;
        if (locked)
        {
            StopCombatForPolice(true);
        }
    }

    public void StopCombatForPolice(bool stopMovement)
    {
        _target = null; _pendingTarget = null; _impactPending = false;
        _anim?.CancelAction();
        if (stopMovement || CurrentState == State.AutoAttacking)
        {
            if (_nav && _nav.enabled && _nav.isOnNavMesh && _nav.hasPath) _nav.ResetPath();
            SetState(State.Idle);
        }
    }
    bool heldByPolice;

    /// <summary>Temporarily assigns this member to a non-combat city operation.</summary>
    public void SetActivityLocked(bool locked, Vector3 facePoint)
    {
        _activityLocked = locked;
        if (locked) BeginAssignment();
        else if (CurrentState == State.Idle) EndAssignment();
        if (_nav != null && _nav.enabled && _nav.isOnNavMesh)
        {
            _nav.isStopped = locked;
            if (locked) _nav.ResetPath();
        }
        if (locked)
        {
            CurrentOrder = StandingOrder.None;
            _target = null;
            SetState(State.Idle);
            Vector3 direction = facePoint - transform.position;
            direction.y = 0f;
            if (direction.sqrMagnitude > .05f)
                transform.rotation = Quaternion.LookRotation(direction.normalized, Vector3.up);
        }
    }

    // ── Commands ──────────────────────────────────────────────────────────

    /// <summary>Stay on the yellow ring while a live city job walks this member around a building.</summary>
    public void BeginJob()
    {
        if (!IsAlive) return;
        _jobHold = true;
        BeginAssignment();
    }

    public bool IsOnLiveJob => _jobHold;

    public void EndJob()
    {
        _jobHold = false;
        if (CurrentState == State.Idle) EndAssignment();
    }

    /// <summary>Move during a live job without freezing on the activity lock.</summary>
    public void JobMoveTo(Vector3 point)
    {
        if (!IsAlive || _cinematicIdle || _nav == null || !_nav.isOnNavMesh) return;
        CurrentOrder = StandingOrder.None;
        _jobHold = true;
        _activityLocked = false;
        _nav.isStopped = false;
        if (!NavMesh.SamplePosition(point, out var destination, 4f, _nav.areaMask)) return;
        var path = new NavMeshPath();
        if (!_nav.CalculatePath(destination.position, path) || path.status != NavMeshPathStatus.PathComplete) return;
        _moveTarget = destination.position;
        _target = null;
        _impactPending = false;
        _anim?.CancelAction();
        BeginAssignment();
        SetState(State.MovingToPoint);
        _nav.SetDestination(destination.position);
    }

    /// <summary>Move to a world-space point, then return to Idle.</summary>
    public void CommandMoveTo(Vector3 point)
    {
        TryCommandMoveTo(point);
    }

    /// <summary>
    /// Ends a plain move order that has stalled close to its work site (for example jammed by idle
    /// crew standing on the destination). Same transition as a normal arrival; OrderRevision is
    /// unchanged, so work that watches the revision continues.
    /// </summary>
    public bool SettleNear(Vector3 point, float radius)
    {
        if (!IsAlive || CurrentState != State.MovingToPoint || CurrentOrder != StandingOrder.None || _activityLocked || _jobHold) return false;
        var offset = transform.position - point; offset.y = 0;
        if (offset.sqrMagnitude > radius * radius) return false;
        if (_nav && _nav.enabled && _nav.isOnNavMesh) _nav.ResetPath();
        SetState(State.Idle);
        EndAssignment();
        return true;
    }

    /// <summary>Current NavMesh speed in metres per second (0 without an active agent).</summary>
    public float NavSpeed => _nav && _nav.enabled ? _nav.velocity.magnitude : 0f;

    public bool TryCommandMoveTo(Vector3 point)
    {
        return TryCommandMoveTo(point, float.PositiveInfinity);
    }

    // ── 25 Dec: a move order into a streamed neighbour area that is still loading / unloading is queued, not refused ──
    Vector3 _queuedMove; float _queuedUntil, _queuedNext; bool _hasQueuedMove;
    const float QueueSeconds = 30f;

    static HooliganManager.NewCity.CityAreaId StreamedAreaAt(Vector3 p)
    {
        foreach (var e in HooliganManager.NewCity.CityAreaCatalog.All)
            if (HooliganManager.NewCity.CityWorldLayout.Streamed(e.Id) && HooliganManager.NewCity.CityWorldLayout.Contains(HooliganManager.NewCity.CityWorldLayout.Ground(e.Id), p)) return e.Id;
        return HooliganManager.NewCity.CityAreaId.None;
    }

    /// <summary>The order goes to another streamed area that is not ready yet: hold that area loaded, remember the target and retry every half second (see <see cref="TickQueuedMove"/>).</summary>
    bool TryQueueCrossArea(Vector3 point)
    {
        if (!(LastOrderFailure ?? "").StartsWith("no complete") && !(LastOrderFailure ?? "").StartsWith("destination has no")) return false;   // only route problems are queued
        var st = HooliganManager.NewCity.CityAreaStreamer.Instance; if (!st || !NewCityHooligan.Active) return false;
        var dest = StreamedAreaAt(point); if (dest == HooliganManager.NewCity.CityAreaId.None || dest == StreamedAreaAt(transform.position)) return false;
        st.Hold(dest, QueueSeconds + 5f);
        _queuedMove = point; _queuedUntil = Time.time + QueueSeconds; _queuedNext = Time.time + .5f; _hasQueuedMove = true;
        LastOrderFailure = "queued: the next street is loading";
        CityGameplay.Instance?.PostEvent("Route opens when the next street has loaded");
        return true;
    }

    void TickQueuedMove()
    {
        if (!_hasQueuedMove || Time.time < _queuedNext) return;
        _queuedNext = Time.time + .5f;
        if (Time.time > _queuedUntil) { _hasQueuedMove = false; CityGameplay.Instance?.PostEvent("Order cancelled: no route to the next street"); return; }
        var st = HooliganManager.NewCity.CityAreaStreamer.Instance; if (st) st.Hold(StreamedAreaAt(_queuedMove), 5f);
        var p = _queuedMove; _hasQueuedMove = false;   // a successful (or newly queued) attempt sets the state again
        if (TryNavigate(p)) { OrderRevision++; CurrentOrder = StandingOrder.None; if (_jobHold) EndJob(); }
        else if (Time.time <= _queuedUntil) { _queuedMove = p; _hasQueuedMove = true; }
    }

    public bool TryCommandMoveTo(Vector3 point, float maximumTargetOffset)
    {
        _hasQueuedMove = false;   // a new order replaces a queued one
        if (!TryNavigate(point, maximumTargetOffset)) return TryQueueCrossArea(point);
        OrderRevision++;
        CurrentOrder = StandingOrder.None;
        if (_jobHold) EndJob();
        return true;
    }

    bool TryNavigate(Vector3 point, float maximumTargetOffset = float.PositiveInfinity)
    {
        LastOrderFailure="";
        if(!IsAlive){LastOrderFailure="member is down";return false;}
        if(_cinematicIdle||_activityLocked){LastOrderFailure="member is held by a local activity";return false;}
        if(!_nav||!_nav.enabled||!_nav.isOnNavMesh){LastOrderFailure="member is outside the walkable streets";return false;}
        var filter=new NavMeshQueryFilter{agentTypeID=_nav.agentTypeID,areaMask=_nav.areaMask};
        if (!NavMesh.SamplePosition(point, out var destination, 3f, filter)){LastOrderFailure="destination has no crew-accessible street";return false;}
        if (_commandPath == null) _commandPath = new NavMeshPath();
        float targetLimitSquared=maximumTargetOffset*maximumTargetOffset;
        bool connected=Vector3.ProjectOnPlane(destination.position-point,Vector3.up).sqrMagnitude<=targetLimitSquared&&_nav.CalculatePath(destination.position,_commandPath)&&_commandPath.status==NavMeshPathStatus.PathComplete;
        // At crossings the nearest polygon may belong to an isolated/one-way
        // strip. Look only within the same local interaction radius for a real
        // connected street; retain the old order if none is available.
        for(int ring=1;!connected&&ring<=4;ring++)
        for(int direction=0;!connected&&direction<12;direction++)
        {
            float angle=direction*Mathf.PI/6f;
            var candidate=point+new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle))*ring*1.8f;
            if(!NavMesh.SamplePosition(candidate,out var nearby,1.2f,filter))continue;
            if(Vector3.ProjectOnPlane(nearby.position-point,Vector3.up).sqrMagnitude>targetLimitSquared)continue;
            if(!_nav.CalculatePath(nearby.position,_commandPath)||_commandPath.status!=NavMeshPathStatus.PathComplete)continue;
            destination=nearby;connected=true;
        }
        if(!connected){LastOrderFailure="no complete street route from this member";return false;}
        _nav.isStopped = false;
        _nav.stoppingDistance = .15f;
        if (!_nav.SetPath(_commandPath)){LastOrderFailure="navigation could not accept the route";return false;}
        _moveTarget = destination.position;
        _target = null;
        _pendingTarget = null;
        _impactPending = false;
        _anim?.CancelAction();
        BeginAssignment();
        SetState(State.MovingToPoint);
        return true;
    }
    public string LastOrderFailure {get;private set;}="";

    /// <summary>Guard the destination, or patrol from the current position to it and back.</summary>
    public bool CommandArea(Vector3 point, bool patrol)
    {
        rectangularGuard = false;
        Vector3 start = transform.position;
        // WP13 T8: both patrol legs inside the 1.5 m arrival radius flip the leg every frame (jitter on the spot)
        if (patrol && Vector3.ProjectOnPlane(point - start, Vector3.up).sqrMagnitude < 9f) { LastOrderFailure = "patrol route needs 3 m or more"; return false; }
        if (!TryNavigate(point)) return false;
        OrderRevision++;
        if (_jobHold) EndJob();
        CurrentOrder = patrol ? StandingOrder.Patrol : StandingOrder.Guard;
        _orderStart = patrol ? start : _moveTarget;
        _orderEnd = _moveTarget;
        _patrolReturning = false;
        return true;
    }

    public bool HasPatrolRoute(Vector3 a,Vector3 b) => CurrentOrder==StandingOrder.Patrol && (_orderStart-a).sqrMagnitude<1 && (_orderEnd-b).sqrMagnitude<1;
    public bool RestorePatrol(Vector3 a,Vector3 b,bool returning)
    {
        if(!CommandPatrol(a,b))return false;
        if(!TryNavigate(returning?_orderStart:_orderEnd))return false;
        _patrolReturning=returning;
        return true;
    }
    public bool CommandGuard(Bounds area)
    { return CommandGuard(area,area.center); }

    public bool CommandGuard(Bounds area, Vector3 post)
    {
        if (!CommandArea(post, false)) return false;
        GuardRegion = area;
        rectangularGuard = true;
        return true;
    }

    public bool CommandPatrol(Vector3 a, Vector3 b)
    {
        if (!_nav || !_nav.enabled || !_nav.isOnNavMesh) return false;
        if (!NavMesh.SamplePosition(a, out var start, 3f, _nav.areaMask) || !NavMesh.SamplePosition(b, out var end, 3f, _nav.areaMask)) return false;
        if((start.position-end.position).sqrMagnitude<9f)return false;
        var path = new NavMeshPath();
        if (!NavMesh.CalculatePath(start.position, end.position, _nav.areaMask, path) || path.status != NavMeshPathStatus.PathComplete) return false;
        if (!TryNavigate(start.position)) return false;
        OrderRevision++;
        if (_jobHold) EndJob();
        rectangularGuard = false;
        CurrentOrder = StandingOrder.Patrol;
        _orderStart = start.position; _orderEnd = end.position; _patrolReturning = true;
        return true;
    }

    float DistanceFromDuty(Vector3 position)
    {
        if (CurrentOrder == StandingOrder.Guard && rectangularGuard)
        {
            position.y = GuardRegion.center.y;
            return Vector3.Distance(position, GuardRegion.ClosestPoint(position));
        }
        Vector3 route = _orderEnd - _orderStart;
        float t = route.sqrMagnitude > .01f ? Mathf.Clamp01(Vector3.Dot(position - _orderStart, route) / route.sqrMagnitude) : 0f;
        return Vector3.Distance(position, _orderStart + route * t);
    }

    bool IsDutyThreat(EnemyController enemy)
    {
        return enemy && !PoliceIntervention.BlocksCombat(this, enemy) && enemy.IsAlive && enemy.gameObject.activeInHierarchy && !enemy.IsHomeMatchdaySupporter && !RivalSettlement.IsSettled(enemy.firmName)
            && (enemy.firmName != "POLICE" || enemy.isHostile)
            && DistanceFromDuty(enemy.transform.position) <= (rectangularGuard && CurrentOrder == StandingOrder.Guard ? 3f : DefenceRadius)
            && Vector3.Distance(transform.position, enemy.transform.position) <= (rectangularGuard && CurrentOrder == StandingOrder.Guard ? GuardRegion.size.magnitude + 3f : DefenceRadius);
    }

    void ScanDutyThreats()
    {
        if (!BattleManager.instance) return;
        EnemyController nearest = null;
        float best = float.MaxValue;
        foreach (var enemy in BattleManager.instance.EnemyAgents)
        {
            if (!IsDutyThreat(enemy)) continue;
            float distance = (enemy.transform.position - transform.position).sqrMagnitude;
            if (distance < best) { best = distance; nearest = enemy; }
        }
        if (nearest) EngageForDefence(nearest);
    }

    internal void EngageForDefence(EnemyController enemy)
    {
        defendingWithoutOrder=CurrentOrder==StandingOrder.None;
        defenceOrigin=transform.position;
        defenceTargetLife=enemy.LifeRevision;
        _target = enemy;
        BeginAssignment();
        SetState(State.AutoAttacking);
    }

    void ResumeDuty()
    {
        _target = null;
        if (!TryNavigate(_patrolReturning ? _orderStart : _orderEnd))
        {
            if (_nav && _nav.enabled && _nav.isOnNavMesh) _nav.ResetPath();
            SetState(State.Idle);
        }
    }

    // ── Duty watchdog ─────────────────────────────────────────────────────
    // A standing order must never die silently. Previously one failed re-route
    // (crowd on the point, police hold, activity lock) left a patroller idle forever
    // and a guard standing wherever its last fight ended.
    float _dutyRetryAt, _dutyStuckFor;
    const float SelfDefenceRadius = 4.5f;

    void KeepDutyAlive()
    {
        _dutyRetryAt = Time.time + 1f;
        if (_activityLocked || _cinematicIdle) return;
        if (CurrentOrder == StandingOrder.Patrol)
        {
            var leg = _patrolReturning ? _orderStart : _orderEnd;
            if (CityBusinessSystem.HorizontalDistance(transform.position, leg) < 1.5f) _patrolReturning = !_patrolReturning;
            ResumeDuty();
            if (CurrentState == State.Idle) _dutyRetryAt = Time.time + 2.5f;
        }
        else if (CurrentOrder == StandingOrder.Guard && DistanceFromDuty(transform.position) > 2.5f)
        {
            _patrolReturning = false;
            ResumeDuty();
        }
    }

    /// <summary>Crowds can occupy a patrol end or guard post; accept a nearby stop rather than stalling the loop.</summary>
    bool DutyLegBlocked()
    {
        if (_dutyStuckFor < 2.5f) return false;
        if (CurrentOrder == StandingOrder.Patrol) return true;
        return CurrentOrder == StandingOrder.Guard && _nav.remainingDistance < 4f;
    }

    /// <summary>An idle member with no order fights a hostile rival standing right next to them.</summary>
    void DefendSelfWhenIdle()
    {
        if (_activityLocked || _cinematicIdle || PoliceIntervention.HoldsCrew(this)) return;
        var close = FindNearestEnemy();
        if (!close || RivalSettlement.IsSettled(close.firmName) || close.firmName == "POLICE" && !close.isHostile) return;
        if (Vector3.Distance(transform.position, close.transform.position) > SelfDefenceRadius) return;
        EngageForDefence(close);
        BattleManager.instance?.AlertNearbyCrew(this, close);
    }

    /// <summary>Switch to aggressive auto-attack mode.</summary>
    public void CommandAttack()
    {
        if (!IsAlive || !gameObject.activeInHierarchy) return;
        if (PoliceIntervention.BlocksCombat(this, null)) { ModernCityHud.PublishOrderFeedback("Police intervention · respond to the officers first."); return; }
        if (_jobHold) EndJob();
        if (_activityLocked) return;
        OrderRevision++;
        CurrentOrder = StandingOrder.None;
        defendingWithoutOrder=false;
        BeginAssignment();
        SetState(State.AutoAttacking);
    }

    /// <summary>Target a specific enemy to attack.</summary>
    public void CommandAttackTarget(EnemyController target)
    {
        if (!IsAlive) return;
        if (PoliceIntervention.BlocksCombat(this, target)) { ModernCityHud.PublishOrderFeedback("Police intervention · wait for the officers to leave."); return; }
        if (_jobHold) EndJob();
        if (_activityLocked) return;
        OrderRevision++;
        CurrentOrder = StandingOrder.None;
        defendingWithoutOrder=false;
        _target = target;
        BeginAssignment();
        SetState(State.AutoAttacking);
    }

    /// <summary>Move back to spawn / retreat zone.</summary>
    public void CommandRetreat()
    {
        TryCommandRetreat();
    }
    public bool TryCommandRetreat()
    {
        Vector3 destination=PoliceCityMode.Active&&PoliceCityMode.Instance?PoliceCityMode.Instance.Station:_retreatPoint;
        if(!TryCommandMoveTo(destination))return false;
        SetState(State.Retreating);return true;
    }

    // ── Damage ────────────────────────────────────────────────────────────
    public void PlayStreetPunch()
    {
        if (!IsAlive) return;
        _anim?.PlayAttack();
    }

    /// <summary>Diagnostics: (victim, hp actually lost, attacker or null). Editor playtests subscribe; nothing listens in normal play.</summary>
    public static System.Action<AgentController, float, EnemyController> DamageTaken;

    public void TakeDamage(float amount, EnemyController attacker = null)
    {
        if(GuidedCityTutorial.CombatSuppressed||MatchdayStreetOperations.IsDetained(this)||PoliceIntervention.BlocksCombat(attacker,this))return;
        if (!IsAlive || !gameObject.activeInHierarchy) return;
        float guard = Data != null ? Mathf.Clamp(Data.Intelligence, 0, 8) * 0.03f : 0f;
        if (amount > 0) StreetCombatPresentation.Hit(transform.position);
        float hpBefore = CurrentHp;
        CurrentHp = Mathf.Max(0, CurrentHp - Mathf.Max(0, amount) * (1f - guard) * CrewBoosts.DamageTaken * Mathf.Clamp(FightPace, 0.2f, 1.6f) * GameplayTuning.FightScale);
        DamageTaken?.Invoke(this, hpBefore - CurrentHp, attacker);   // diagnostics hook (playtests: damage by attacker kind); no listener in normal play
        float lostHp = hpBefore - CurrentHp, maxHp = Mathf.Max(1f, Data != null ? Data.MaxHp : 100f); bool heavyBlow = lostHp >= maxHp * .18f;
        FightFeel.Hit(transform.position, lostHp, lostHp / maxHp, heavyBlow || (_hitsTaken + 1) % 4 == 0, true, GetHashCode());   // screen-space flash, sparks, tick, red vignette, hit-stop on a heavy blow
        SyncHpToData();
        RefreshHealthBar();
        if (CurrentHp <= 0) GameManager.Save();

        if (CurrentHp <= 0)
        {
            Debug.Log($"[CrewDown] {name} downed by {(attacker ? attacker.name : "non-enemy damage")} at t={Time.timeSinceLevelLoad:0.0}s, {BattleManager.instance?.AlivePlayerCount() ?? -1} crew still standing");
            Die(); return;
        }

        _hitsTaken++;
        if (amount > 0) _attackTimer = Mathf.Min(_attackTimer, -GameplayTuning.Current.staggerSeconds);   // stagger: negative timer delays the next swing
        // The reaction lands on the attacker's contact frame; a swing it interrupts deals no damage.
        if (_anim != null && (_hitsTaken % 4 == 0 || heavyBlow)) FightFeel.Knockdown(transform.position, true);
        bool interrupted = _anim != null && ((_hitsTaken % 4 == 0 || heavyBlow) ? _anim.PlayKnockdown() : _anim.PlayHit(AgentAnimController.ZoneFrom(attacker), HitFromSide(attacker)));
        if (interrupted) _impactPending = false;
        if (attacker) Recoil(attacker.transform.position);
        if (!_injuryReported && CurrentHp <= Data.MaxHp * .3f) { _injuryReported = true; InjuryNotifications.Report(Data); }

        // Defend idle members and standing duties, but let an explicit MOVE or
        // RETREAT pull a member out of danger even while blows are landing.
        bool manualMovement = CurrentOrder == StandingOrder.None &&
            (CurrentState == State.MovingToPoint || CurrentState == State.Retreating);
        if (!manualMovement && !_activityLocked && !_cinematicIdle && CurrentState != State.AutoAttacking && CurrentState != State.Dead)
        {
            var nearest = attacker && attacker.IsAlive ? attacker : FindNearestEnemy();
            if(!nearest||Vector3.Distance(transform.position,nearest.transform.position)>DefenceRadius)return;
            EngageForDefence(nearest);
            BattleManager.instance?.AlertNearbyCrew(this,nearest);
        }
    }

    private void Die()
    {
        CurrentOrder = StandingOrder.None;
        AgentSelectionManager.instance?.Deselect(this);
        SetState(State.Dead);
        if (Data != null) Data.CurrentHp = 0;

        if (_nav)
        {
            if (_nav.isActiveAndEnabled && _nav.isOnNavMesh) _nav.ResetPath();
            _nav.enabled = false;
        }

        _anim?.PlayDie();
        StartCoroutine(DeathSequence());
    }

    private IEnumerator DeathSequence()
    {
        // Wait for the death animation to finish before disabling the GO.
        yield return new WaitForSeconds(_anim!=null?_anim.DeathSeconds:2f);
        StreetCombatPresentation.LeaveBody(transform);
        gameObject.SetActive(false);
        BattleManager.instance?.OnAgentDied(this);
    }

    // ── Update ────────────────────────────────────────────────────────────
    void Update()
    {
        if (!IsAlive) return;
        TickQueuedMove();
        if (PoliceIntervention.HoldsCrew(this))
        {
            if (!heldByPolice) StopCombatForPolice(true);
            heldByPolice = true; _anim?.Tick(0); return;
        }
        if (heldByPolice)
        {
            heldByPolice = false;
            if (CurrentOrder != StandingOrder.None && !_activityLocked && !_cinematicIdle) ResumeDuty();
        }
        CombatSpacing.SetFighting(_nav, CurrentState == State.AutoAttacking);
        if (CurrentState == State.AutoAttacking && PoliceIntervention.BlocksCombat(this, _target)) StopCombatForPolice(true);
        if(GuidedCityTutorial.CombatSuppressed&&CurrentState==State.AutoAttacking)
        {
            _target=null;_pendingTarget=null;_impactPending=false;
            if(CurrentOrder!=StandingOrder.None)ResumeDuty();
            else{if(_nav&&_nav.enabled&&_nav.isOnNavMesh)_nav.ResetPath();SetState(State.Idle);}
        }

        // During the pre-battle cinematic intro agents stand still in idle.
        // Drive animation only — skip all combat and navigation logic.
        if (_cinematicIdle || _activityLocked)
        {
            _anim?.Tick(0f);
            return;
        }

        _attackTimer += Time.deltaTime;
        _scanTimer   += Time.deltaTime;
        if (_impactPending && Time.time >= impactAt) AnimEvent_DealDamage();

        // Periodic enemy scan — only refresh target when the current one is gone.
        // Overwriting every tick cleared CommandAttackTarget and dropped agents to Idle.
        if (_scanTimer >= SCAN_INTERVAL&&!GuidedCityTutorial.CombatSuppressed)
        {
            _scanTimer = 0;
            if (CurrentOrder != StandingOrder.None && (!_target || !_target.IsAlive))
                ScanDutyThreats();
            else if (CurrentState == State.AutoAttacking && !defendingWithoutOrder && (_target == null || !_target.IsAlive))
                _target = FindNearestEnemy();
            else if (CurrentOrder == StandingOrder.None && CurrentState == State.Idle && !_jobHold)
                DefendSelfWhenIdle();
        }

        // Drive animation — AgentAnimController handles idle vs run crossfade.
        if (_nav && (CurrentState==State.MovingToPoint || CurrentState==State.Retreating))
            _nav.speed = Mathf.Max(GameplayTuning.Current.crewWalkSpeed, CurrentTravelSpeed * CityCharacterBudget.TravelPace(_nav.remainingDistance, CrewMovementPreference.RunOnTap));
        else if (_nav && CurrentState == State.AutoAttacking)
            _nav.speed = Mathf.Max(GameplayTuning.Current.crewWalkSpeed, CurrentTravelSpeed * CityCharacterBudget.TravelPace(_target ? DistanceTo(_target.transform) : 0, true));
        float speed = _nav.enabled ? _nav.velocity.magnitude : 0f;
        if (_anim != null) _anim.WalkOnly = CurrentState == State.MovingToPoint && !CrewMovementPreference.RunOnTap;
        if (_wp12Ring && _wp12Ring.activeSelf != (IsSelected && CurrentState != State.AutoAttacking)) _wp12Ring.SetActive(IsSelected && CurrentState != State.AutoAttacking);   // no ring clutter in a fight: the outline shows who is who
        _anim?.Tick(speed / Mathf.Max(.1f, Data.Speed*CrewMovementPreference.SpeedMultiplier), CurrentState == State.AutoAttacking);
        if(speed>.4f&&Time.time>=_nextFootstep&&CityActivityStreaming.InView(transform.position,.02f))
        {
            _nextFootstep=Time.time+(CrewMovementPreference.RunOnTap?.34f:.5f);
            GameFeedback.Emit(GameFeedbackEvent.UnitFootstep,transform.position);
        }

        switch (CurrentState)
        {
            case State.Idle:
                // Don't spam ResetPath every frame — it freezes agents in place.
                if (_nav.hasPath || _nav.pathPending)
                    _nav.ResetPath();
                if (CurrentOrder != StandingOrder.None && !_jobHold && Time.time >= _dutyRetryAt) KeepDutyAlive();
                break;

            case State.MovingToPoint:
                if (CurrentOrder != StandingOrder.None && !_nav.pathPending && _nav.velocity.sqrMagnitude < .01f) _dutyStuckFor += Time.deltaTime;
                else _dutyStuckFor = 0;
                if (!_nav.pathPending && (_nav.remainingDistance <= (CurrentOrder == StandingOrder.Patrol ? 1.2f : _nav.stoppingDistance + .1f) || DutyLegBlocked()))
                {
                    _dutyStuckFor = 0;
                    SetState(State.Idle);
                    if (CurrentOrder == StandingOrder.Patrol && (_orderEnd - _orderStart).sqrMagnitude > 1f)
                    {
                        _patrolReturning = !_patrolReturning;
                        ResumeDuty();
                    }
                    else if (CurrentOrder == StandingOrder.None && !_activityLocked && !_jobHold) EndAssignment();
                }
                break;

            case State.Retreating:
                if (!_nav.pathPending && _nav.remainingDistance <= _nav.stoppingDistance + .1f)
                {
                    SetState(State.Idle);
                    EndAssignment();
                }
                break;

            case State.AutoAttacking:
                if(defendingWithoutOrder&&(!_target||!_target.IsAlive||!_target.gameObject.activeInHierarchy||
                    _target.LifeRevision!=defenceTargetLife||Vector3.Distance(defenceOrigin,_target.transform.position)>DefenceRadius))
                {
                    _target=null;
                    _nav.ResetPath();
                    SetState(State.Idle);
                    EndAssignment();
                    break;
                }
                if (CurrentOrder != StandingOrder.None && !IsDutyThreat(_target))
                {
                    ResumeDuty();
                    break;
                }
                if (_target == null || !_target.IsAlive)
                {
                    _target = FindNearestEnemy();
                    if (_target == null) { SetState(State.Idle); EndAssignment(); break; }
                }
                float dist = DistanceTo(_target.transform);
                // 25 Dec: he walked on to his far target while others beat him up. Whoever stands in front of him comes first.
                if (dist > 5f && Time.time >= nextCloserCheck)
                {
                    nextCloserCheck = Time.time + .3f;
                    var closer = HostileWithin(4f);
                    if (closer && closer != _target) { _target = closer; _nav.ResetPath(); dist = DistanceTo(closer.transform); }
                }
                if (dist > GameplayTuning.MeleeRange(Data.AttackRange))
                {
                    fightPush = Vector3.zero;
                    _nav.stoppingDistance = .2f; // the slot already sits at arm's length
                    if (!_nav.pathPending && (!_nav.hasPath || Time.time >= nextPursuitRefresh &&
                        (pursuitAnchor - _target.transform.position).sqrMagnitude > CombatSpacing.RouteMoved(dist)))
                    {
                        nextPursuitRefresh = Time.time + CombatSpacing.RouteEvery(dist);
                        pursuitAnchor = _target.transform.position;
                        _nav.SetDestination(CombatSpacing.ApproachPoint(transform, pursuitAnchor, GameplayTuning.MeleeRange(Data.AttackRange)));
                    }
                }
                else
                {
                    if (_nav.hasPath || _nav.pathPending) _nav.ResetPath();
                    if (Time.time >= nextSpacingCheck) { nextSpacingCheck = Time.time + .15f; fightPush = CombatSpacing.Push(transform); }
                    CombatSpacing.Drift(_nav, fightPush);
                    FaceTarget(_target.transform.position);
                    TryAttack();
                }
                break;
        }
    }

    // ── Attack ────────────────────────────────────────────────────────────
    private void TryAttack()
    {
        if (PoliceIntervention.BlocksCombat(this, _target)) return;
        if(GuidedCityTutorial.CombatSuppressed)return;
        if (_attackTimer < attackInterval || _impactPending || _anim != null && !_anim.CanStartAttack) return;
        // Turn to the opponent first: no punches thrown sideways into the air.
        if (_target && !Facing(_target.transform.position)) return;
        _attackTimer = 0;

        if (_anim != null && _target && _target.MaxHp > 0f) _anim.FinisherNext = _target.CurrentHp < _target.MaxHp * .2f;
        float contactDelay = _anim?.PlayAttack() ?? GameplayTuning.Current.impactDelay;
        _pendingTarget = _target;
        _pendingTargetLife = _pendingTarget ? _pendingTarget.LifeRevision : 0;
        _impactPending = true;
        impactAt = Time.time + contactDelay;
    }
    EnemyController _pendingTarget;
    int _pendingTargetLife;
    bool _impactPending;
    float impactAt;
    public void AnimEvent_DealDamage()
    {
        if (PoliceIntervention.BlocksCombat(this, _pendingTarget)) { _impactPending = false; return; }
        if(GuidedCityTutorial.CombatSuppressed){_impactPending=false;return;}
        if (!_impactPending || Time.time + .001f < impactAt) return;
        _impactPending = false;
        if (!IsAlive || _cinematicIdle || CurrentState != State.AutoAttacking || !_pendingTarget || !_pendingTarget.IsAlive) return;
        if(!_pendingTarget.gameObject.activeInHierarchy||_pendingTarget.LifeRevision!=_pendingTargetLife)return;
        if (DistanceTo(_pendingTarget.transform) > GameplayTuning.MeleeRange(Data.AttackRange) + .35f) return;
        float staminaCap = Data != null && Data.MaxStamina > 1f ? Data.MaxStamina : 100f;
        float tired = Data != null && !CrewBoosts.NeverTired && Data.Stamina / staminaCap < 0.35f ? 0.75f : 1f;
        _pendingTarget.TakeDamage(Mathf.Max(1, (Data.Strength + HooliganManager.NewCity.Police.SimRandom.Range(-1f, 1f)) * GameplayTuning.Current.playerDamageMultiplier * _strengthMultiplier * tired * CrewBoosts.DamageDealt), this);
        GameAudio.Play("impact");
    }
    public void RestoreFromData()
    {
        RestoreFromData(Data);
    }

    public void RestoreFromData(AgentData data)
    {
        if (data != null) Data = data;
        StopAllCoroutines(); _injuryReported = false; _activeBoosts.Clear(); _strengthMultiplier = 1; _speedMultiplier=1; _impactPending = false;
        gameObject.SetActive(true); CurrentHp = Data.CurrentHp;
        _nav.enabled = true; if (_nav.isOnNavMesh) _nav.ResetPath();
        ApplyRosterStats(); _nav.isStopped = false; _target = null; _cinematicIdle = false; _activityLocked = false;
        CurrentOrder = StandingOrder.None;
        _anim = new AgentAnimController(animator); SetState(State.Idle); RefreshHealthBar();
    }

    // ── Joystick (called by VirtualJoystick) ─────────────────────────────
    /// <summary>Direct joystick override — moves agent in direction at walk speed.</summary>
    public void ApplyJoystickVelocity(Vector2 dir)
    {
        if (!IsAlive || CurrentState == State.Dead || !_nav.enabled) return;

        if (dir.sqrMagnitude > 0.01f)
        {
            CurrentOrder = StandingOrder.None;
            Vector3 worldDir = new Vector3(dir.x, 0, dir.y).normalized;
            Vector3 target   = transform.position + worldDir * 2f;
            _nav.SetDestination(target);
            SetState(State.MovingToPoint);
        }
        else
        {
            _nav.ResetPath();
            SetState(State.Idle);
        }
    }

    // ── Utility ───────────────────────────────────────────────────────────
    private EnemyController FindNearestEnemy()
    {
        EnemyController closest = null; float best = float.MaxValue;
        if (!BattleManager.instance) return null;
        foreach (var enemy in BattleManager.instance.EnemyAgents)
        {
            if (!enemy || !enemy.IsAlive || !enemy.gameObject.activeInHierarchy || !enemy.isHostile || enemy.IsHomeMatchdaySupporter || PoliceIntervention.BlocksCombat(this, enemy)) continue;
            float distance = (enemy.transform.position - transform.position).sqrMagnitude;
            if (distance < best) { best = distance; closest = enemy; }
        }
        return closest;
    }

    private float DistanceTo(Transform other) =>
        Vector3.Distance(transform.position, other.position);

    /// <summary>True once the body points within 35 degrees of the target.</summary>
    bool Facing(Vector3 targetPos)
    {
        Vector3 dir = targetPos - transform.position; dir.y = 0;
        return dir.sqrMagnitude < .01f || Vector3.Angle(transform.forward, dir) < 35f;
    }

    /// <summary>Turn most of the way toward the hitter and lose momentum, so the reaction reads as recoiling from the blow.</summary>
    /// <summary>Animation driver (strike zone for the victim's matching reaction).</summary>
    public AgentAnimController Anim => _anim;
    bool HitFromSide(MonoBehaviour attacker)
    {
        if (!attacker) return false;
        Vector3 d = attacker.transform.position - transform.position; d.y = 0;
        return d.sqrMagnitude > .01f && Vector3.Angle(transform.forward, d) > 70f;
    }

    void Recoil(Vector3 from)
    {
        Vector3 dir = from - transform.position; dir.y = 0;
        // No snap-turn toward every hitter: in a crowd that swivelled the victim between attackers.
        // Blows from the side or behind play the side flinch instead (HitFromSide); facing follows the own target.
        if (_nav && _nav.enabled && _nav.isOnNavMesh) _nav.velocity *= .2f;
    }

    private void FaceTarget(Vector3 targetPos)
    {
        Vector3 dir = targetPos - transform.position;
        dir.y = 0;
        if (dir.sqrMagnitude > 0.001f)
            transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(dir), GameplayTuning.Current.turnSpeed * Time.deltaTime);
    }

    private void SetState(State s)
    {
        CurrentState = s;
        // Animation is driven entirely by Tick() / one-shot calls above.
        // No animator parameters needed.
    }

    private void RefreshHealthBar()
    {
        if (Data != null) healthBar?.SetHealth(CurrentHp, Data.MaxHp);
    }

    /// <summary>Snapshot runtime HP back into AgentData before saving.</summary>
    public void SyncHpToData() { if (Data != null) Data.CurrentHp = CurrentHp; }

    /// <summary>Push saved health, power and speed onto the live crew member.</summary>
    public void ApplyRosterStats()
    {
        if (Data == null) return;
        if (Data.MaxStamina < 1f) Data.MaxStamina = 100f;
        CurrentHp = Mathf.Clamp(Data.CurrentHp, 0f, Data.MaxHp);
        if (_nav) _nav.speed = CurrentTravelSpeed;
        RefreshHealthBar();
    }

    public void ApplyGrowth()
    {
        if (Data == null) return;
        CurrentHp = Mathf.Min(Data.MaxHp, CurrentHp + 8f);
        SyncHpToData();
        if (_nav) _nav.speed = CurrentTravelSpeed;
        RefreshHealthBar();
    }

    // ── Building Interactions ──────────────────────────────────────────────

    /// <summary>
    /// Restores <paramref name="amount"/> HP, clamped to MaxHp.
    /// Called by <see cref="MapBuilding"/> when the player uses a Heal action.
    /// </summary>
    public void HealAmount(float amount)
    {
        if (!IsAlive || Data == null) return;
        CurrentHp = Mathf.Min(Data.MaxHp, CurrentHp + amount);
        RefreshHealthBar();
        Debug.Log($"[AgentController] {Data.AgentName} healed +{amount:F1} HP (now {CurrentHp:F1}/{Data.MaxHp:F1})");
    }

    /// <summary>Permanent session buff used by the level-up power-boost offer.</summary>
    public void ApplyPowerBoost(float hpMul, float strMul)
    {
        if (!IsAlive || Data == null) return;
        Data.MaxHp *= hpMul;
        CurrentHp = Mathf.Min(Data.MaxHp, CurrentHp * hpMul);
        Data.Strength *= strMul;
        RefreshHealthBar();
    }

    // Tracks active boost coroutines by boost type so they can be cancelled if
    // a new boost of the same type is applied before the old one expires.
    private bool _injuryReported;
    private float _strengthMultiplier = 1;
    private float _speedMultiplier = 1;
    private Dictionary<BoostType, Coroutine> _activeBoosts = new Dictionary<BoostType, Coroutine>();

    /// <summary>
    /// Temporarily multiplies Speed or Strength by (1 + <paramref name="amount"/>)
    /// for <paramref name="duration"/> seconds, then reverts.
    /// Stacks are replaced, not summed — re-applying the same boost type
    /// restarts the timer at the full duration.
    /// </summary>
    public void ApplyTemporaryBoost(BoostType type, float amount, float duration)
    {
        if (!IsAlive || Data == null) return;

        // Cancel existing boost of the same type so we don't double-revert.
        if (_activeBoosts.TryGetValue(type, out Coroutine existing) && existing != null)
            StopCoroutine(existing);

        Coroutine c = StartCoroutine(RunTemporaryBoost(type, amount, duration));
        _activeBoosts[type] = c;
    }

    private IEnumerator RunTemporaryBoost(BoostType type, float amount, float duration)
    {
        // Apply
        switch (type)
        {
            case BoostType.Speed:
                _speedMultiplier=Mathf.Max(.1f,1+amount);
                if (_nav != null) _nav.speed = CurrentTravelSpeed;
                Debug.Log($"[AgentController] {Data.AgentName} speed boosted +{amount * 100f:F0}% for {duration}s");
                break;
            case BoostType.Strength:
                _strengthMultiplier = 1 + amount;
                Debug.Log($"[AgentController] {Data.AgentName} strength boosted +{amount * 100f:F0}% for {duration}s");
                break;
        }

        yield return new WaitForSeconds(duration);

        // Revert — only if still alive
        if (!IsAlive || Data == null) yield break;
        switch (type)
        {
            case BoostType.Speed:
                _speedMultiplier=1;
                if (_nav != null) _nav.speed = CurrentTravelSpeed;
                break;
            case BoostType.Strength:
                _strengthMultiplier = 1;
                break;
        }

        _activeBoosts.Remove(type);
        Debug.Log($"[AgentController] {Data.AgentName} {type} boost expired.");
    }

    private void Start()
    {
        MiniMapIconFactory.Register(transform, MiniMapIconFactory.Kind.Player);
    }

    private void OnDestroy()
    {
        if (Arikan.MiniMapView.Instance != null)
        {
            Arikan.MiniMapView.Instance.UnfollowTarget(transform);
        }
    }
}

public static class CrewKit
{
    public static readonly Color HomeColor = new Color(.12f, .85f, .25f);
    public static readonly Color PoliceColor = new Color(.15f, .35f, .95f);
    static readonly Dictionary<string, Color> rivalKits = new Dictionary<string, Color>();
    public static Color RivalColor(Color color,string firm)
    {
        firm = string.IsNullOrEmpty(firm) ? "Rival" : firm;
        if (rivalKits.TryGetValue(firm, out var assigned)) return assigned;
        Color.RGBToHSV(color,out var hue,out var saturation,out var value);
        bool duplicate = rivalKits.Values.Any(other => Vector4.Distance(other, color) < .32f);
        if((hue>.20f&&hue<.47f)||(hue>.53f&&hue<.70f)||saturation<.25f||duplicate)
        {
            uint hash=2166136261;foreach(char c in firm)hash=(hash^c)*16777619;
            float[] hues={.0f,.075f,.13f,.78f,.9f};
            for (int offset = 0; offset < hues.Length; offset++)
            {
                color=Color.HSVToRGB(hues[(hash+(uint)offset)%(uint)hues.Length],.86f,.95f);
                if (!rivalKits.Values.Any(other => Vector4.Distance(other, color) < .32f)) break;
            }
        }
        color.a=1;rivalKits[firm]=color;return color;
    }
    static readonly MaterialPropertyBlock kitBlock=new MaterialPropertyBlock();
    static Material plainShirt;
    public static bool IsShirtRenderer(string value)
    {
        string n=value.ToLowerInvariant();
        return n.Contains("shirt")||n.Contains("hoodie")||n.Contains("hoody")||n.Contains("sweater")||n.Contains("jacket")||n.Contains("collar")||n.Contains("jersey");
    }
    public static void PaintShirt(Transform model, Color color)
    {
        if (!model) return;
        if (NewCityHooligan.Active && NewCityHooligan.IsWp6(model)) return;   // WP9b: WP6 characters keep their authored kit
        var enemy=model.GetComponentInParent<EnemyController>();
        if(model.GetComponentInParent<AgentController>())color=GameManager.IsPolicePlayer?PoliceColor:HomeColor;
        else if(enemy)color=enemy.firmName=="POLICE"?PoliceColor:enemy.IsHomeMatchdaySupporter?HomeColor:RivalColor(color,enemy.firmName);
        foreach (var renderer in model.GetComponentsInChildren<Renderer>(true))
        {
            bool importedClothing=false;
            var slots=renderer.sharedMaterials;
            for(int slot=0;slot<slots.Length;slot++)
            {
                if(!slots[slot]||!slots[slot].name.StartsWith("FactionCloth"))continue;
                kitBlock.Clear();kitBlock.SetColor("_BaseColor",color);kitBlock.SetColor("_Color",color);
                // Dark shorts/trousers keep the legs readable at RTS zoom (mask G channel).
                kitBlock.SetFloat("_LowerKit",1f);kitBlock.SetColor("_LowerColor",LowerKit(color));
                renderer.SetPropertyBlock(kitBlock,slot);importedClothing=true;
            }
            if(importedClothing)continue;
            // Never infer "body" means shirt: many atlases include exposed skin.
            // Only an explicitly separated clothing renderer can lose its texture.
            if(!IsShirtRenderer(renderer.name))continue;
            if(!plainShirt)
            {
                plainShirt=Resources.Load<Material>("CharacterProduction/GangShirt");
                if(!plainShirt)
                {
                    var shader=Shader.Find("Universal Render Pipeline/Simple Lit")??Shader.Find("Universal Render Pipeline/Lit");
                    if(!shader)return;
                    plainShirt=new Material(shader){name="Gang Shirt · Plain"};
                    plainShirt.SetColor("_BaseColor",Color.white);plainShirt.SetFloat("_Smoothness",.12f);
                }
            }
            var mats=renderer.sharedMaterials;
            for(int i=0;i<mats.Length;i++)mats[i]=plainShirt;
            renderer.sharedMaterials=mats;
            kitBlock.Clear();kitBlock.SetColor("_BaseColor",color);kitBlock.SetColor("_Color",color);
            renderer.SetPropertyBlock(kitBlock);
        }
    }

    /// <summary>A dark lower kit with a hint of the firm colour (navy for police).</summary>
    static Color LowerKit(Color firm)
    {
        // Mid-tone firm colour, not near-black: near-black trousers vanished on asphalt at RTS zoom,
        // and white/grey ones on pavement. A saturated mid tone contrasts with both by hue.
        var mid=firm*.62f;mid.a=1f;
        float luminance=.2126f*mid.r+.7152f*mid.g+.0722f*mid.b;
        if(luminance<.16f)mid=Color.Lerp(mid,firm,.5f);
        if(luminance>.42f)mid*=.42f/luminance;
        mid.a=1f;return mid;
    }

    static bool IsShirt(string name)
    {
        name = name.ToLowerInvariant();
        return name.Contains("shirt") || name.Contains("top") || name.Contains("torso") || name.Contains("jacket") || name.Contains("jersey") || name.Contains("body") || name.Contains("cloth");
    }

    static bool IsPantsOrSkin(string name)
    {
        name = name.ToLowerInvariant();
        return name.Contains("pant") || name.Contains("trouser") || name.Contains("leg") || name.Contains("shoe") || name.Contains("boot") || name.Contains("hair") || name.Contains("head") || name.Contains("face") || name.Contains("skin") || name.Contains("eye");
    }

    public static void KeepGap(Transform self, float gap)
    {
        if (!self || BattleManager.instance == null) return;
        Vector3 pos = self.position;
        Vector3 push = Vector3.zero;
        void Consider(Vector3 other)
        {
            Vector3 delta = pos - other;
            delta.y = 0f;
            float dist = delta.magnitude;
            if (dist < 0.05f) delta = new Vector3(0.4f, 0f, 0.2f);
            else if (dist >= gap) return;
            push += delta.normalized * (gap - dist);
        }
        foreach (var agent in BattleManager.instance.PlayerAgents)
            if (agent && agent.IsAlive && agent.transform != self) Consider(agent.transform.position);
        foreach (var enemy in BattleManager.instance.EnemyAgents)
            if (enemy && enemy.IsAlive && enemy.transform != self) Consider(enemy.transform.position);
        if (push.sqrMagnitude < 0.0001f) return;
        pos += push;
        var nav = self.GetComponent<UnityEngine.AI.NavMeshAgent>();
        if (nav && nav.enabled && nav.isOnNavMesh) nav.Warp(pos);
        else self.position = pos;
    }
}

