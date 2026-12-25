using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.AI;

/// <summary>Separates temporary matchday crowds from campaign enemies.</summary>
public enum MatchdayUnitRole
{
    None,
    HomeSupporter,
    RivalSupporter,
    Police
}

/// <summary>
/// Controls a single enemy agent (rival hooligan or riot police) in 3D.
/// Fully autonomous — always hunts the nearest alive player agent.
///
/// Required components:
///   - NavMeshAgent    — pathfinding
///   - CapsuleCollider — hit detection
///   - Animator        — 3D character animator (CharacterAnimatorController)
///   - AgentHealthBar  — world-space HP bar child (set isEnemy = true)
///
/// Animation is fully code-driven via AgentAnimController.
/// The Animator Controller asset needs only states — no parameters, no transitions.
/// </summary>
[RequireComponent(typeof(NavMeshAgent))]
[RequireComponent(typeof(CapsuleCollider))]
public class EnemyController : MonoBehaviour
{
    // ── Stats (set by BattleManager.Initialise) ───────────────────────────
    public float MaxHp       = 60f;
    public float FightPace   = 1f;
    public float CurrentHp   { get; private set; }
    public float Strength    = 10f;
    public float Speed       = 2.0f;
    public float AttackRange = 1.0f;

    public bool IsAlive => CurrentHp > 0;
    public int LifeRevision { get; private set; }
    public AgentController LastHitter { get; private set; }

    // ── Inspector references ──────────────────────────────────────────────
    [Header("References")]
    public AgentHealthBar healthBar;

    [Header("Animator")]
    [Tooltip("Leave null to auto-find in children")]
    public Animator animator;

    [Header("Attack Settings")]
    public float attackInterval = 1.4f;

    // ── Internal ──────────────────────────────────────────────────────────
    private NavMeshAgent       _nav;
    private AgentAnimController _anim;      // ← code-driven animation helper
    private AgentController _targetPlayer;
    private EnemyController _targetEnemy;

    private Transform TargetTransform => _targetPlayer != null ? _targetPlayer.transform : (_targetEnemy != null ? _targetEnemy.transform : null);
    /// <summary>Who this rival is currently fighting (for spreading attackers).</summary>
    public Transform CurrentTargetTransform => TargetTransform;
    private bool IsTargetAlive =>
        (_targetPlayer && _targetPlayer.IsAlive && !MatchdayStreetOperations.IsDetained(_targetPlayer)) ||
        (_targetEnemy && _targetEnemy.IsAlive && _targetEnemy.gameObject.activeInHierarchy &&
            !MatchdayStreetOperations.IsDetained(_targetEnemy));

    private void SetTarget(MonoBehaviour target)
    {
        if (PoliceIntervention.BlocksCombat(this, target)) { ClearTarget(); return; }
        if (target is AgentController ac)
        {
            _targetPlayer = ac;
            _targetEnemy = null;
            _hasAggro = true;
        }
        else if (target is EnemyController ec)
        {
            _targetEnemy = ec;
            _targetPlayer = null;
            _hasAggro = true;
        }
        else
        {
            ClearTarget();
        }
    }

    private void ClearTarget()
    {
        _targetPlayer = null;
        _targetEnemy = null;
        _hasAggro = false;
    }

    public void StopCombatForPolice()
    {
        _impactPending = false; _pendingPlayer = null; _pendingEnemy = null;
        _anim?.CancelAction();
        StandDown();
    }

    private void DealDamageToTarget(float amount)
    {
        if(GuidedCityTutorial.CombatSuppressed)return;
        if (_targetPlayer != null) _targetPlayer.TakeDamage(amount, this);
        else if (_targetEnemy != null) _targetEnemy.TakeDamage(amount, this);
    }
    private float              _attackTimer;
    int _hitsTaken;
    private float              _scanTimer;

    private const float SCAN_INTERVAL = 0.6f;

    // When true the enemy stands still in idle — used during the pre-battle
    // cinematic intro so the camera can show the gang without them charging.
    private bool _cinematicIdle;

    [Header("RTS Roaming")]
    public float detectionRadius = 12f;
    public float patrolRadius = 6f;        // Roaming radius around spawn position
    public float patrolSpeed = 0.8f;       // casual walking speed while patrolling
    public Vector3[] patrolWaypoints;
    private int _currentWaypointIndex;
    private Vector3 _spawnPosition;
    private Vector3 _gangCenter;           // centre of the gang group — used to face teammates while passive
    private bool _hasAggro;
    GameObject cachedVisualPrefab,cachedVisual;
    bool simulationActive = true;
    float nextInterestCheck, nextPursuitRefresh, nextSpacingCheck;
    Vector3 pursuitAnchor, fightPush;
    private float _chaseSpeed;         // full combat speed — stored on Initialise

    [Header("Faction / Gang Settings")]
    public string firmName = "";
    public Color primaryColor = Color.blue;
    public bool isHostile = false;
    /// <summary>Campaign chase levels: never faster than this (a crew sprint minus a bit), so good play escapes.</summary>
    public void CapChaseSpeed(float max) { if (max > 0.1f && _chaseSpeed > max) _chaseSpeed = max; }
    /// <summary>WP13 T1: this lad leads his rival firm (the first live member to spawn); in the new city he wears Josh Rival.</summary>
    public bool IsLeader { get; private set; }
    /// <summary>Response officers stand and wait. They do not pick a fight until the player chooses.</summary>
    public bool holdFire;
    bool escortRun;
    bool escortActive;
    NavMeshPath escortPath;
    public bool IsEscorting => escortActive;
    public string LastEscortFailure{get;private set;}="";
    /// <summary>When set, a police officer only chases these crew members.</summary>
    public readonly List<AgentController> assignedCrew = new List<AgentController>();

    public void HoldFire(bool hold)
    {
        holdFire = hold;
        if (!hold) { escortRun = false;escortActive=false; return; }
        _impactPending=false;
        isHostile = false;
        assignedCrew.Clear();
        ClearTarget();
    }

    /// <summary>Held approach / bribe exit — officers path while holdFire keeps combat off.</summary>
    public void BeginEscort(Vector3 point, bool run)
    {TryBeginEscort(point,run);}
    public bool TryBeginEscort(Vector3 point,bool run)
    {
        LastEscortFailure="";
        if (!_nav || !_nav.enabled || !_nav.isOnNavMesh || !IsAlive){LastEscortFailure="Escort is not on an active walkable street.";return false;}
        var filter=new NavMeshQueryFilter{agentTypeID=_nav.agentTypeID,areaMask=_nav.areaMask};
        if(escortPath==null)escortPath=new NavMeshPath();
        bool connected=NavMesh.SamplePosition(point,out var hit,3f,filter)&&_nav.CalculatePath(hit.position,escortPath)&&escortPath.status==NavMeshPathStatus.PathComplete;
        for(int ring=1;!connected&&ring<=3;ring++)
        for(int direction=0;!connected&&direction<12;direction++)
        {
            float angle=direction*Mathf.PI/6;
            var candidate=point+new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle))*ring*1.8f;
            if(!NavMesh.SamplePosition(candidate,out var nearby,1.2f,filter)||(nearby.position-point).sqrMagnitude>36)continue;
            if(!_nav.CalculatePath(nearby.position,escortPath)||escortPath.status!=NavMeshPathStatus.PathComplete)continue;
            hit=nearby;connected=true;
        }
        if(!connected){LastEscortFailure="No complete escort street route; prior route retained.";return false;}
        if(!_nav.SetPath(escortPath)){LastEscortFailure="Navigation rejected the escort route.";return false;}
        HoldFire(true);escortRun=run;escortActive=true;arriving=false;
        _nav.speed = run ? Mathf.Max(_chaseSpeed > 0.1f ? _chaseSpeed : Speed, 4.5f) : GameplayTuning.Current.rivalMarchSpeed;
        _nav.isStopped = false;
        return true;
    }

    public void EndEscort()
    {
        escortRun = false;
        escortActive=false;
        if (_nav != null && _nav.enabled && _nav.isOnNavMesh)
        {
            _nav.isStopped = true;
            _nav.ResetPath();
        }
    }

    public void AssignCrew(List<AgentController> crew)
    {
        assignedCrew.Clear();
        if (crew != null)
            foreach (var member in crew)
                if (member) assignedCrew.Add(member);
        holdFire = false;
        escortActive=false;escortRun=false;
        isHostile = assignedCrew.Count > 0;
    }
    public Transform defenceObjective;
    /// <summary>25 Dec: a firm the player calls out turns and fights; it used to keep marching at a pace the crew could not catch.</summary>
    public void CallOut(float seconds) { calledOut = Time.time + seconds; arriving = false; if (firmName == "POLICE" || PoliceIntervention.HoldsRival(this)) return; if (escortActive) EndEscort(); if (holdFire) HoldFire(false); if (_nav && _nav.enabled && _nav.isOnNavMesh) _nav.isStopped = false; }   // the march left him on hold with nobody to release him
    public bool CalledOut => Time.time < calledOut;
    /// <summary>Safety net: standing in a closed back yard (no way out on foot) he is put on the pavement of the nearest street before the fight. Returns true when he was moved.</summary>
    public bool LeaveYard()
    {
        if (!_nav || !_nav.enabled || !_nav.isOnNavMesh || PoliceIntervention.HoldsRival(this)) return false;
        var open = HooliganManager.NewCity.NavIntegrity.StreetSide(transform.position);
        if ((open - transform.position).sqrMagnitude < 4f) return false;
        var side = UnityEngine.Random.insideUnitCircle * 2.5f;   // nine lads do not land on one spot
        if (NavMesh.SamplePosition(open + new Vector3(side.x, 0f, side.y), out var free, 1.5f, NavMesh.AllAreas)) open = HooliganManager.NewCity.NavIntegrity.StreetSide(free.position);
        return _nav.Warp(open);
    }
    /// <summary>Called out and walking to one lad with nobody near yet: he keeps that lad, else he turns round each time another lad is nearer in a straight line.</summary>
    bool OnHisWay()
    {
        if (!CalledOut || !_targetPlayer || !_targetPlayer.IsAlive || BattleManager.instance == null) return false;
        foreach (var lad in BattleManager.instance.PlayerAgents)
            if (lad && lad.IsAlive && (lad.transform.position - transform.position).sqrMagnitude < 225f) return false;
        return true;
    }
#if UNITY_EDITOR
    public string DebugState => $"called {CalledOut} hostile {isHostile} aggro {_hasAggro} target {TargetTransform?.name} held {holdFire} escort {escortActive} sim {simulationActive} arriving {arriving} cine {_cinematicIdle} police {PoliceIntervention.HoldsRival(this)} role {MatchdayRole}";
#endif
    float calledOut = -1f;
    public MatchdayUnitRole MatchdayRole { get; private set; }
    public string MatchdayGroupName { get; private set; }

    public bool IsAmbientMatchdayUnit => MatchdayRole != MatchdayUnitRole.None;
    public bool IsHomeMatchdaySupporter => MatchdayRole == MatchdayUnitRole.HomeSupporter;

    public void ConfigureMatchdayRole(MatchdayUnitRole role, string groupName)
    {
        MatchdayRole = role;
        GetComponent<UnitAffiliationMarker>()?.SetVisible(false);
        MatchdayGroupName = string.IsNullOrWhiteSpace(groupName) ? firmName : groupName;
    }

    // ─────────────────────────────────────────────────────────────────────

    public void Initialise(float maxHp, float strength, float speed, float attackRange = 1.0f, CharacterPortraitRegistry characterPortraitRegistry = null)
    {
        LifeRevision++;
        StopAllCoroutines();
        ClearTarget();
        LastHitter=null;
        arriving=false;
        _hitsTaken=0;
        _cinematicIdle=false;
        escortActive=false;escortRun=false;LastEscortFailure="";
        defenceObjective=null;
        GetComponent<MatchdayMarch>()?.SetConflictActive(false);
        // Passive until AttackGang / police fight / damage response flips this on.
        isHostile = false;
        holdFire = false;
        assignedCrew.Clear();
        MatchdayRole = MatchdayUnitRole.None;
        MatchdayGroupName = null;
        setup(characterPortraitRegistry);

        MaxHp       = maxHp;
        CurrentHp   = maxHp;
        Strength    = strength;
        Speed       = speed;
        AttackRange = attackRange;

        _nav                   = GetComponent<NavMeshAgent>();
        if (_nav) _nav.enabled = true;
        // Bodies are scaled x characterScale, so their natural walk is ~3.4 m/s. The old
        // 0.8 m/s patrol / 2.2 m/s chase played walk cycles at 0.28-0.65x (slow motion).
        patrolSpeed            = GameplayTuning.Current.rivalWalkSpeed * HooliganManager.NewCity.Police.SimRandom.Range(.92f, 1.08f);
        _chaseSpeed            = Mathf.Max(speed, GameplayTuning.Current.rivalRunSpeed) * HooliganManager.NewCity.Police.SimRandom.Range(.94f, 1.06f);
        _nav.speed             = patrolSpeed;
        _nav.stoppingDistance  = attackRange * 0.9f;
        _nav.angularSpeed      = 540f;
        _nav.acceleration      = 16f;

        // Animator — auto-find if not assigned in Inspector
        if (animator == null)
            animator = GetComponentInChildren<Animator>();

        // Build the code-driven animation controller.
        // Run style is randomised internally so each enemy looks different.
        _anim = new AgentAnimController(animator);
        attackInterval = GameplayTuning.Current.attackInterval;
        _attackTimer = HooliganManager.NewCity.Police.SimRandom.Range(0f, attackInterval * .4f);

        healthBar?.Initialise(transform, true);
        healthBar?.SetHealth(CurrentHp, MaxHp);

        GenerateAmbientPatrolPoints();
    }

    // ── Cinematic idle lock ───────────────────────────────────────────────
    /// <summary>
    /// When locked = true the enemy freezes in idle (NavMesh stopped, no combat).
    /// Call with false after the intro sequence finishes to release normal AI.
    /// </summary>
    public void SetCinematicIdle(bool locked)
    {
        _cinematicIdle = locked;
        if(locked)escortActive=false;
        if (locked&&_nav&&_nav.enabled&&_nav.isOnNavMesh)
            _nav.ResetPath();
    }

    /// <summary>
    /// Tell this enemy where the centre of its gang group is so passive members
    /// can face each other while standing still at spawn.
    /// </summary>
    public void SetGangCenter(Vector3 center)
    {
        _gangCenter = center;
    }

    private void setup(CharacterPortraitRegistry characterPortraitRegistry = null)
    {
        var registry = characterPortraitRegistry ?? BattleManager.instance.portraitRegistry;

        // Pick a random model prefab from the portrait registry.
        // Falls back to no visual model if the registry is not configured.
        bool hasRegistry = registry != null && registry.entries != null && registry.entries.Count > 0;   // 23 Dec: new city = WP6b only, no old registry needed
        if (!hasRegistry && !NewCityHooligan.Active)
        {
            Debug.LogWarning("[EnemyController] portraitRegistry is empty — no character model will be spawned.");
            return;
        }

        int index = hasRegistry ? CityCharacterBudget.Pick(registry) : 0;
        var entry = hasRegistry ? registry.entries[index] : new CharacterPortraitRegistry.Entry();
        GameObject characterPrefab = entry.optimizedModelPrefab ? entry.optimizedModelPrefab : entry.modelPrefab;
        // WP9b: WP6 characters in the new city (police patrol, home fans for our own supporters, rival fans otherwise)
        bool wp6 = false;
        IsLeader = false;
        if (NewCityHooligan.Active)
        {
            var d = GameManager.Data;
            bool ours = d != null && !string.IsNullOrEmpty(firmName) && (firmName == d.ClubName || firmName == d.FirmName || firmName == d.ClubShortName);
            IsLeader = !ours && firmName != "POLICE" && NewCityHooligan.ClaimRivalLeader(this);   // WP13 T1: the firm's first live member leads
            characterPrefab = firmName == "POLICE" ? NewCityHooligan.PoliceOfficer(name + this.StableId())   // WP6b only in the new city, no old-city fallback (WP13 T1)
                : ours ? NewCityHooligan.HomeFan(name + this.StableId()) : IsLeader ? NewCityHooligan.Character(NewCityHooligan.RivalLeader) : NewCityHooligan.RivalFan(name + this.StableId());
            wp6 = true;
        }
        if (characterPrefab == null) return;

        if(cachedVisual&&cachedVisualPrefab!=characterPrefab){Destroy(cachedVisual);cachedVisual=null;}
        for (int i = transform.childCount - 1; i >= 0; i--)
        {
            var child = transform.GetChild(i);
            if (child.name == "CrewModel"&&child.gameObject!=cachedVisual) {child.gameObject.SetActive(false);Destroy(child.gameObject);}
        }
        GameObject spawnedCharacter = cachedVisual?cachedVisual:Instantiate(characterPrefab, transform.position, transform.rotation, transform);
        cachedVisual=spawnedCharacter;cachedVisualPrefab=characterPrefab;
        spawnedCharacter.transform.localPosition=Vector3.zero;spawnedCharacter.transform.localRotation=Quaternion.identity;
        spawnedCharacter.name = "CrewModel";
        if (wp6) NewCityHooligan.RegisterDisplay(spawnedCharacter.transform, HooliganManager.NewCity.CharacterSizing.Fit(spawnedCharacter, characterPrefab));   // WP6 kit colours stay
        else
        {
            CityCharacterBudget.Apply(spawnedCharacter);
            GameplayTuning.ScaleModel(spawnedCharacter.transform);
            Color shirt = firmName == "POLICE" ? new Color(0.15f, 0.35f, 0.95f) : (primaryColor.a > 0.2f ? primaryColor : new Color(0.9f, 0.15f, 0.15f));
            CrewKit.PaintShirt(spawnedCharacter.transform, shirt);
        }

        // Add the Animator component dynamically
        animator = spawnedCharacter.GetComponent<Animator>();
        if (!animator) animator=spawnedCharacter.AddComponent<Animator>();
        if (!wp6 || !animator.runtimeAnimatorController)
            animator.runtimeAnimatorController = entry.animatorController != null ? entry.animatorController : BattleManager.instance.characterAnimator;
        animator.Rebind();
        simulationActive = true;
        nextInterestCheck = 0;
        animator.enabled = true;

        // Set rendering layer to match the enemy's so they receive the same lighting.
        SkinnedMeshRenderer[] skinnedMeshRenderers = spawnedCharacter.GetComponentsInChildren<SkinnedMeshRenderer>().ToArray();
        var renderLayers = RenderingLayerMask.GetMask("Default", "Agent Light Layer");
        foreach (SkinnedMeshRenderer smr in skinnedMeshRenderers)
        {
            smr.renderingLayerMask = renderLayers;
        }

        var capsule = GetComponent<CapsuleCollider>();
        if (capsule != null && !capsuleSized) { capsule.radius *= 1.6f; capsule.height *= 2f; capsuleSized=true; }
    }
    bool capsuleSized;

    public void RestoreStreamedHealth(float hp) { CurrentHp=Mathf.Clamp(hp,0,MaxHp);healthBar?.SetHealth(CurrentHp,MaxHp); }
    bool arriving;
    Vector3 rally;
    public bool WalkToRally(Vector3 point)
    {
        if (!_nav || !_nav.enabled || !_nav.isOnNavMesh || !IsAlive) return false;
        var path = new NavMeshPath();
        if (!NavMesh.SamplePosition(point,out var hit,5f,NavMesh.AllAreas) || !_nav.CalculatePath(hit.position,path) || path.status != NavMeshPathStatus.PathComplete) return false;
        rally=hit.position; arriving=true; _nav.speed=GameplayTuning.Current.rivalMarchSpeed; _nav.isStopped=false; _nav.SetPath(path); return true;
    }

    // ── Update ────────────────────────────────────────────────────────────
    void Update()
    {
        if (PoliceIntervention.HoldsRival(this))
        {
            if (_hasAggro || _impactPending || isHostile || _nav && _nav.enabled && _nav.isOnNavMesh && _nav.hasPath) StopCombatForPolice();
            _anim?.Tick(0); return;
        }
        if(GuidedCityTutorial.CombatSuppressed&&!_cinematicIdle&&!holdFire)
        {
            _impactPending=false;
            if(_nav&&_nav.enabled&&_nav.isOnNavMesh&&_nav.hasPath)_nav.ResetPath();
            _anim?.Tick(0);return;
        }
        if (_impactPending && Time.time >= impactAt) AnimEvent_DealDamage();
        if (Time.time >= nextInterestCheck || !simulationActive && (_hasAggro || escortActive))
        {
            nextInterestCheck = Time.time + .19f + Mathf.Abs(this.StableId() % 7) * .012f;
            bool interested = escortActive || !CityActivityStreaming.Instance ||
                CityActivityStreaming.Interested(transform.position, simulationActive) || _hasAggro;
            if (interested != simulationActive)
            {
                simulationActive = interested;
                if (_nav && _nav.enabled && _nav.isOnNavMesh) _nav.isStopped = !interested;
            }
        }
        if (!simulationActive) return;
        if (!IsAlive) return;
        if(RivalSettlement.IsSettled(firmName)&&isHostile)StandDown();

        // During the pre-battle cinematic intro enemies stand still in idle.
        // Drive animation only — skip all combat and navigation logic.
        if (_cinematicIdle || holdFire)
        {
            float held = _nav != null && _nav.enabled ? _nav.velocity.magnitude : 0f;
            float norm = _chaseSpeed > 0f ? held / _chaseSpeed : 0f;
            if (escortRun && held > 0.12f) _anim?.Tick(Mathf.Max(norm, 0.85f), true);
            else _anim?.Tick(norm);
            return;
        }

        if (arriving && !_hasAggro && _nav && _nav.enabled && _nav.isOnNavMesh)
        {
            _anim?.Tick(_nav.velocity.magnitude / Mathf.Max(.1f,Speed));
            if (!_nav.pathPending && _nav.remainingDistance < 1.5f)
            { arriving=false; SetGangCenter(rally); GenerateAmbientPatrolPoints(); }
            return;
        }
        if(defenceObjective && Time.time > calledOut && _nav && _nav.enabled && _nav.isOnNavMesh)
        {
            var nearby=BattleManager.instance?.GetNearestAgent(transform.position);
            if(!nearby || Vector3.Distance(nearby.transform.position,transform.position)>12)
            {
                ClearTarget();_nav.speed=GameplayTuning.Current.rivalMarchSpeed;
                if(!_nav.pathPending && (!_nav.hasPath || Vector3.Distance(_nav.destination,defenceObjective.position)>1))
                    _nav.SetDestination(defenceObjective.position);
                _anim?.Tick(_nav.velocity.magnitude/Mathf.Max(.1f,_chaseSpeed));
                return;
            }
        }
        _attackTimer += Time.deltaTime;
        _scanTimer   += Time.deltaTime;

        // Periodic target scan
        if (_scanTimer >= SCAN_INTERVAL)
        {
            _scanTimer = 0;

            // Gameplay patrols stop the actual local fighters through the same
            // world decision as response vans. Do not attack a nearby innocent
            // crew just because another district has an active fight.
            if (firmName == "POLICE" && assignedCrew.Count == 0 && gameObject.scene.name == "Gameplay" && BattleManager.instance)
            {
                AgentController suspect = null; float nearest = detectionRadius * detectionRadius;
                foreach (var member in BattleManager.instance.PlayerAgents)
                {
                    if (!member || !member.IsAlive || member.CurrentState != AgentController.State.AutoAttacking) continue;
                    float distance = (member.transform.position - transform.position).sqrMagnitude;
                    if (distance <= nearest) { nearest = distance; suspect = member; }
                }
                if (suspect)
                {
                    LivePoliceSystem.EnsureExists();
                    if (LivePoliceSystem.Instance && LivePoliceSystem.Instance.RequestPatrolStop(this, suspect))
                    { _anim?.Tick(0); return; }
                }
            }
            // Legacy arena policing retains its separate combat behaviour.
            if (firmName == "POLICE" && !isHostile && gameObject.scene.name != "Gameplay")
            {
                if (BattleManager.instance != null && BattleManager.instance.IsGangFightActive())
                {
                    bool fightNearby = false;
                    foreach (var a in BattleManager.instance.PlayerAgents)
                    {
                        if (a != null && a.IsAlive && Vector3.Distance(transform.position, a.transform.position) <= detectionRadius)
                        {
                            fightNearby = true;
                            break;
                        }
                    }
                    if (!fightNearby)
                    {
                        foreach (var e in BattleManager.instance.EnemyAgents)
                        {
                            if (e != null && e != this && e.IsAlive && e.firmName != "POLICE" && e.isHostile &&
                                Vector3.Distance(transform.position, e.transform.position) <= detectionRadius)
                            {
                                fightNearby = true;
                                break;
                            }
                        }
                    }

                    if (fightNearby)
                    {
                        isHostile = true;
                        Debug.Log("[Police] Cop spotted a gang fight! Intervening.");
                    }
                }
            }
            
            if (isHostile)
            {
                if (MatchdayRole != MatchdayUnitRole.None && !(CalledOut && MatchdayRole == MatchdayUnitRole.RivalSupporter))
                {
                    UpdateMatchdayTarget();
                }
                else if (firmName == "POLICE" && assignedCrew.Count > 0)
                {
                    AgentController nearestCrew = null;
                    float nearestCrewDist = float.MaxValue;
                    foreach (var player in assignedCrew)
                    {
                        if (player == null || !player.IsAlive) continue;
                        float d = Vector3.Distance(transform.position, player.transform.position);
                        if (d < nearestCrewDist) { nearestCrewDist = d; nearestCrew = player; }
                    }
                    if (nearestCrew != null) SetTarget(nearestCrew);
                    else ClearTarget();
                }
                else if (firmName == "POLICE")
                {
                    // Cop targeting: find the nearest player or hostile rival gang member
                    MonoBehaviour nearestTarget = null;
                    float minDist = float.MaxValue;

                    foreach (var player in BattleManager.instance.PlayerAgents)
                    {
                        if (player == null || !player.IsAlive) continue;
                        float d = Vector3.Distance(transform.position, player.transform.position);
                        if (d < minDist) { minDist = d; nearestTarget = player; }
                    }

                    foreach (var enemy in BattleManager.instance.EnemyAgents)
                    {
                        if (enemy == null || enemy == this || !enemy.IsAlive || enemy.firmName == "POLICE") continue;
                        float d = Vector3.Distance(transform.position, enemy.transform.position);
                        if (d < minDist) { minDist = d; nearestTarget = enemy; }
                    }

                    if (nearestTarget != null)
                    {
                        float distToTarget = Vector3.Distance(transform.position, nearestTarget.transform.position);
                        if (distToTarget <= detectionRadius)
                        {
                            SetTarget(nearestTarget);
                        }
                        else if (_hasAggro && distToTarget > detectionRadius * 1.5f)
                        {
                            ClearTarget();
                            _nav.ResetPath();
                        }
                    }
                    else
                    {
                        ClearTarget();
                    }
                }
                else
                {
                    // Rival gang targeting: target the cop who hit them first, otherwise target the player
                    if (_targetEnemy != null && _targetEnemy.IsAlive && _targetEnemy.firmName != firmName)
                    {
                        float distToCop = Vector3.Distance(transform.position, _targetEnemy.transform.position);
                        if (distToCop > detectionRadius * 1.5f)
                        {
                            ClearTarget();
                        }
                    }
                    else if (!OnHisWay())
                    {
                        float reach = CalledOut ? 160f : detectionRadius;   // called out from farther than he can see: he comes for the crew instead of walking on
                        var nearestPlayer = BattleManager.instance?.GetSpreadTarget(this, reach);
                        if (nearestPlayer != null && nearestPlayer.IsAlive)
                        {
                            float distToPlayer = Vector3.Distance(transform.position, nearestPlayer.transform.position);
                            if (distToPlayer <= reach)
                            {
                                SetTarget(nearestPlayer);
                            }
                            else if (_hasAggro && distToPlayer > reach * 1.5f)
                            {
                                ClearTarget();
                                _nav.ResetPath();
                            }
                        }
                        else
                        {
                            ClearTarget();
                        }
                    }
                }
            }
            else
            {
                ClearTarget();
            }
        }

        CombatSpacing.SetFighting(_nav, _hasAggro && TargetTransform);
        // ── Speed mode: walk when patrolling, sprint when hostile ────────
        if (_hasAggro)
        {
            float travelDistance = TargetTransform ? Vector3.Distance(transform.position, TargetTransform.position) : _nav.remainingDistance;
            // Charge at full pace and only ease off in the last couple of metres (was a 3-8 m ramp,
            // which made short Matchday charges look like a stroll).
            _nav.speed = _chaseSpeed * Mathf.Lerp(.42f, 1f, Mathf.SmoothStep(0, 1, Mathf.InverseLerp(1.8f, 4.5f, travelDistance)));
        }
        else
        {
            if (_nav.speed != patrolSpeed)
                _nav.speed = patrolSpeed;
        }

        // Standing groups spread to a body width apart (they used to stand inside each other).
        if (!_hasAggro && _nav.enabled && _nav.isOnNavMesh && !_nav.pathPending && _nav.velocity.sqrMagnitude < .04f && Time.time >= nextSpacingCheck)
        {
            nextSpacingCheck = Time.time + HooliganManager.NewCity.Police.SimRandom.Range(.45f, .7f);
            var apart = CombatSpacing.Push(transform);
            if (apart.sqrMagnitude > .06f && (!_nav.hasPath || _nav.remainingDistance < .5f))
                _nav.SetDestination(transform.position + apart.normalized * CombatSpacing.Gap);
        }
        // Drive animation — pass normalised 0-1 speed so anim controller
        // can distinguish walk (< 0.6) from run (>= 0.6) cleanly.
        float rawSpeed    = _nav.enabled ? _nav.velocity.magnitude : 0f;
        float normSpeed   = _chaseSpeed > 0f ? rawSpeed / _chaseSpeed : 0f;
        _anim?.Tick(normSpeed, _hasAggro && TargetTransform);

        if (TargetTransform == null || !IsTargetAlive)
        {
            if (!isHostile)
            {
                // MatchdayMarch owns group movement and formation destinations.
                if (IsAmbientMatchdayUnit) return;
                // Passive idle wander around the turf so gangs don't look frozen.
                if (_nav.enabled)
                {
                    if (!_nav.pathPending && (!_nav.hasPath || _nav.remainingDistance < 0.4f))
                    {
                        Vector3 center = _gangCenter != Vector3.zero ? _gangCenter : _spawnPosition;
                        Vector2 r = UnityEngine.Random.insideUnitCircle * Mathf.Max(1.2f, patrolRadius * 0.45f);
                        Vector3 guess = center + new Vector3(r.x, 0f, r.y);
                        if (UnityEngine.AI.NavMesh.SamplePosition(guess, out var hit, 4f, UnityEngine.AI.NavMesh.AllAreas))
                            _nav.SetDestination(hit.position);
                    }
                }
            }
            else
            {
                // Hostile but no target yet — patrol waypoints
                if (patrolWaypoints != null && patrolWaypoints.Length > 0)
                {
                    if (_nav.enabled && !_nav.pathPending && (_nav.remainingDistance < 0.5f || !_nav.hasPath))
                    {
                        _currentWaypointIndex = (_currentWaypointIndex + 1) % patrolWaypoints.Length;
                        _nav.SetDestination(patrolWaypoints[_currentWaypointIndex]);
                    }
                }
                else if (_nav.enabled && !_nav.hasPath)
                {
                    _nav.SetDestination(_spawnPosition);
                }
            }
            return;
        }

        float dist = Vector3.Distance(transform.position, TargetTransform.position);

        if (dist > GameplayTuning.MeleeRange(AttackRange))
        {
            // Chase to a free slot around the target instead of its exact centre (no stacking).
            fightPush = Vector3.zero;
            _nav.stoppingDistance = .2f; // the slot already sits at arm's length
            if (_nav.enabled && !_nav.pathPending && (!_nav.hasPath || Time.time >= nextPursuitRefresh &&
                (pursuitAnchor - TargetTransform.position).sqrMagnitude > CombatSpacing.RouteMoved(dist)))
            {
                nextPursuitRefresh = Time.time + CombatSpacing.RouteEvery(dist);
                pursuitAnchor = TargetTransform.position;
                _nav.SetDestination(CombatSpacing.ApproachPoint(transform, pursuitAnchor, GameplayTuning.MeleeRange(AttackRange)));
            }
        }
        else
        {
            // In range — stop, face, attack
            if (_nav.enabled && (_nav.hasPath || _nav.pathPending))
            {
                _nav.ResetPath();
            }
            if (Time.time >= nextSpacingCheck) { nextSpacingCheck = Time.time + .15f; fightPush = CombatSpacing.Push(transform); }
            CombatSpacing.Drift(_nav, fightPush);
            FaceTarget(TargetTransform.position);
            TryAttack();
        }
    }

    /// <summary>
    /// Matchday actors fight the opposing crowd, not every unit in the scene.
    /// A rival directly attacked by the player's crew may still defend itself.
    /// </summary>
    private void UpdateMatchdayTarget()
    {
        if (_targetPlayer != null && _targetPlayer.IsAlive && !MatchdayStreetOperations.IsDetained(_targetPlayer) && MatchdayRole == MatchdayUnitRole.RivalSupporter)
        {
            if (Vector3.Distance(transform.position, _targetPlayer.transform.position) <= detectionRadius * 1.75f)
                return;
            ClearTarget();
        }

        EnemyController nearest = null;
        float minDistance = detectionRadius * 1.6f;
        if (BattleManager.instance != null)
        {
            foreach (var candidate in BattleManager.instance.EnemyAgents)
            {
                if (!IsMatchdayOpponent(candidate)) continue;
                float distance = Vector3.Distance(transform.position, candidate.transform.position);
                if (distance >= minDistance) continue;
                minDistance = distance;
                nearest = candidate;
            }
        }

        if (nearest != null)
        {
            SetTarget(nearest);
            return;
        }

        if (MatchdayRole == MatchdayUnitRole.RivalSupporter &&
            (!MatchdayStreetOperations.Active || !StadiumMatchdayActivity.Instance.StreetOperations.Automatic))
        {
            var player = BattleManager.instance?.GetSpreadTarget(this, detectionRadius);
            if (player != null && Vector3.Distance(transform.position, player.transform.position) <= detectionRadius)
            {
                SetTarget(player);
                return;
            }
        }

        if (MatchdayRole == MatchdayUnitRole.Police)
            StandDown();
        else
            ClearTarget();
    }

    private bool IsMatchdayOpponent(EnemyController candidate)
    {
        if (candidate == null || candidate == this || !candidate.IsAlive || !candidate.gameObject.activeInHierarchy)
            return false;
        switch (MatchdayRole)
        {
            case MatchdayUnitRole.HomeSupporter:
                return !RivalSettlement.IsSettled(candidate.firmName)&&(candidate.MatchdayRole == MatchdayUnitRole.RivalSupporter || (candidate.MatchdayRole==MatchdayUnitRole.Police&&candidate.isHostile));
            case MatchdayUnitRole.RivalSupporter:
                return !RivalSettlement.IsSettled(firmName)&&candidate.firmName!=firmName&&candidate.MatchdayRole!=MatchdayUnitRole.None&&(candidate.MatchdayRole!=MatchdayUnitRole.Police||candidate.isHostile);
            case MatchdayUnitRole.Police:
                return candidate.MatchdayRole != MatchdayUnitRole.None &&
                       candidate.MatchdayRole != MatchdayUnitRole.Police && candidate.isHostile;
            default:
                return false;
        }
    }

    // ── Attack ────────────────────────────────────────────────────────────
    private void TryAttack()
    {
        if (PoliceIntervention.BlocksCombat(this, _targetPlayer ? (MonoBehaviour)_targetPlayer : _targetEnemy)) return;
        if(GuidedCityTutorial.CombatSuppressed)return;
        if (_attackTimer < attackInterval || _impactPending || _anim != null && !_anim.CanStartAttack) return;
        // Turn to the opponent first: no punches thrown sideways into the air.
        if (TargetTransform && !Facing(TargetTransform.position)) return;
        _attackTimer = 0;

        if (_anim != null) { if (_targetEnemy && _targetEnemy.MaxHp > 0f) _anim.FinisherNext = _targetEnemy.CurrentHp < _targetEnemy.MaxHp * .2f; else if (_targetPlayer && _targetPlayer.Data != null && _targetPlayer.Data.MaxHp > 0f) _anim.FinisherNext = _targetPlayer.CurrentHp < _targetPlayer.Data.MaxHp * .2f; }
        float contactDelay = _anim?.PlayAttack() ?? GameplayTuning.Current.impactDelay;
        _pendingPlayer = _targetPlayer; _pendingEnemy = _targetEnemy;
        _pendingEnemyLife = _pendingEnemy ? _pendingEnemy.LifeRevision : 0;
        _impactPending = true;
        impactAt = Time.time + contactDelay;
    }
    AgentController _pendingPlayer;
    EnemyController _pendingEnemy;
    int _pendingEnemyLife;
    bool _impactPending;
    float impactAt;
    /// <summary>1 normally; <see cref="AwayTurfFactor"/> for a turf holder (not an AMBUSH / PUSH group) while an away matchday is running.</summary>
    public static float AwayTurfFactor = .5f;
    float AwayTurfScale()
    {
        if (AwayMatchdayDirector.Instance == null) return 1f;
        var g = MatchdayGroupName ?? firmName ?? "";
        return g.Contains("AMBUSH") || g.Contains("PUSH") ? 1f : AwayTurfFactor;
    }

    public void AnimEvent_DealDamage()
    {
        if (PoliceIntervention.BlocksCombat(this, _pendingPlayer ? (MonoBehaviour)_pendingPlayer : _pendingEnemy)) { _impactPending = false; return; }
        if(GuidedCityTutorial.CombatSuppressed){_impactPending=false;return;}
        if (!_impactPending || Time.time + .001f < impactAt) return;
        _impactPending = false;
        if (!IsAlive || _cinematicIdle || holdFire) return;
        if(_pendingEnemy&&(!_pendingEnemy.gameObject.activeInHierarchy||_pendingEnemy.LifeRevision!=_pendingEnemyLife))return;
        var target = _pendingPlayer ? _pendingPlayer.transform : _pendingEnemy ? _pendingEnemy.transform : null;
        if (!target || Vector3.Distance(transform.position, target.position) > GameplayTuning.MeleeRange(AttackRange) + .35f) return;
        float damage = Mathf.Max(1, Strength + HooliganManager.NewCity.Police.SimRandom.Range(-1f, 1f)) * AwayTurfScale();   // 23 Dec: local turf holders hit an away crew at half strength (the trip is meant to be lost to the AMBUSH and PUSHES, not to the first street corner)
        if (_pendingPlayer && _pendingPlayer.IsAlive) _pendingPlayer.TakeDamage(damage, this);
        else if (_pendingEnemy && _pendingEnemy.IsAlive) _pendingEnemy.TakeDamage(damage, this);
        GameAudio.Play("impact");
    }

    // ── Damage ────────────────────────────────────────────────────────────
    public void TakeDamage(float amount, MonoBehaviour attacker = null)
    {
        if(GuidedCityTutorial.CombatSuppressed||MatchdayStreetOperations.IsDetained(this)||PoliceIntervention.BlocksCombat(attacker,this))return;
        if (!IsAlive || !gameObject.activeInHierarchy) return;
        if(attacker is AgentController)RivalSettlement.Break(firmName);
        if (amount > 0) StreetCombatPresentation.Hit(transform.position);
        float hpBeforeHit = CurrentHp;
        CurrentHp = Mathf.Max(0, CurrentHp - Mathf.Max(0, amount) * Mathf.Clamp(FightPace, 0.2f, 1.6f) * GameplayTuning.FightScale);
        float lostHp = hpBeforeHit - CurrentHp; bool heavyBlow = lostHp >= Mathf.Max(1f, MaxHp) * .18f;
        FightFeel.Hit(transform.position, lostHp, lostHp / Mathf.Max(1f, MaxHp), heavyBlow || (_hitsTaken + 1) % 4 == 0, false, GetHashCode());
        healthBar?.SetHealth(CurrentHp, MaxHp);

        if (amount > 0) LastHitter = attacker as AgentController;
        if (CurrentHp <= 0) { Die(); return; }

        _hitsTaken++;
        if (amount > 0) _attackTimer = Mathf.Min(_attackTimer, -GameplayTuning.Current.staggerSeconds);   // stagger: negative timer delays the next swing
        // The reaction lands on the attacker's contact frame; a swing it interrupts deals no damage.
        if (_anim != null && (_hitsTaken % 4 == 0 || heavyBlow)) FightFeel.Knockdown(transform.position, false);
        bool interrupted = _anim != null && ((_hitsTaken % 4 == 0 || heavyBlow) ? _anim.PlayKnockdown() : _anim.PlayHit(AgentAnimController.ZoneFrom(attacker), HitFromSide(attacker)));
        if (interrupted) _impactPending = false;
        if (attacker) Recoil(attacker.transform.position);

        // Target the attacker, unless already trading blows with someone in reach: switching to
        // every new hitter pulled whole raids onto one defender (QA, Dec 2026: 3 of 4 lads on one guard).
        if (attacker != null)
        {
            var current = TargetTransform;
            bool currentAlive = _targetPlayer ? _targetPlayer.IsAlive : _targetEnemy && _targetEnemy.IsAlive;
            bool keep = CombatSpacing.Enabled && CombatSpacing.SpreadTargets && current && current != attacker.transform && currentAlive &&
                        Vector3.Distance(transform.position, current.position) <= GameplayTuning.MeleeRange(AttackRange) * 1.6f;
            if (!keep) SetTarget(attacker);

            if (!isHostile)
            {
                isHostile = true;
                AlertAlliesOfSameFaction(attacker);
            }
            else
            {
                AlertAlliesNearby(attacker);
            }
        }
    }

    public void AlertAlliesOfSameFaction(MonoBehaviour attacker)
    {
        if (BattleManager.instance == null) return;
        foreach (var enemy in BattleManager.instance.EnemyAgents)
        {
            if (enemy != null && enemy.IsAlive && enemy.firmName == this.firmName &&
                enemy.IsAmbientMatchdayUnit == IsAmbientMatchdayUnit &&
                (!IsAmbientMatchdayUnit || enemy.MatchdayRole == MatchdayRole))
            {
                enemy.isHostile = true;
                enemy.AlertToTarget(SpreadPick(enemy, attacker));
            }
        }
    }

    /// <summary>An ally called into a fight against the crew picks the least-pressed defender nearby.</summary>
    static MonoBehaviour SpreadPick(EnemyController ally, MonoBehaviour attacker)
    {
        if (!(attacker is AgentController) || !BattleManager.instance) return attacker;
        var pick = BattleManager.instance.GetSpreadTarget(ally, 16f);
        return pick ? pick : attacker;
    }

    public void AlertToTarget(MonoBehaviour attacker)
    {
        if (!IsAlive || _hasAggro) return;
        SetTarget(attacker);
    }

    public void StandDown()
    {
        isHostile = false;
        ClearTarget();
        var march = GetComponent<MatchdayMarch>();
        if (march) march.SetConflictActive(false);
        if (_nav != null && _nav.enabled && _nav.isOnNavMesh) _nav.ResetPath();
    }

    private void AlertAlliesNearby(MonoBehaviour attacker)
    {
        if (BattleManager.instance == null) return;
        foreach (var enemy in BattleManager.instance.EnemyAgents)
        {
            if (enemy != null && enemy != this && enemy.IsAlive)
            {
                if (IsAmbientMatchdayUnit &&
                    (enemy.MatchdayRole != MatchdayRole || enemy.firmName != firmName))
                    continue;
                if (Vector3.Distance(transform.position, enemy.transform.position) < 20f)
                {
                    if (enemy.firmName != firmName || enemy == attacker) continue;
                    enemy.AlertToTarget(SpreadPick(enemy, attacker));
                }
            }
        }
    }

    public void GenerateAmbientPatrolPoints()
    {
        _spawnPosition  = transform.position;
        patrolWaypoints = new Vector3[4];
        patrolWaypoints[0] = _spawnPosition;

        float navSampleRadius = patrolRadius + 2f;

        for (int i = 1; i < 4; i++)
        {
            // Use cardinal-ish offsets so the patrol circuit is predictable
            // rather than fully random (avoids zig-zagging across the street).
            float angle = (i - 1) * 120f * Mathf.Deg2Rad;
            Vector3 offset = new Vector3(
                Mathf.Cos(angle) * patrolRadius,
                0f,
                Mathf.Sin(angle) * patrolRadius
            );
            Vector3 candidate = _spawnPosition + offset;

            if (NavMesh.SamplePosition(candidate, out NavMeshHit navHit, navSampleRadius, NavMesh.AllAreas))
                patrolWaypoints[i] = navHit.position;
            else
                patrolWaypoints[i] = _spawnPosition;
        }
        _currentWaypointIndex = 0;
    }

    private void OnDrawGizmosSelected()
    {
        Vector3 center = Application.isPlaying ? _spawnPosition : transform.position;
        Gizmos.color = Color.cyan;
        Gizmos.DrawWireSphere(center, patrolRadius);

        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(transform.position, detectionRadius);
    }

    private void Die()
    {
        if(_nav)
        {
            if(_nav.isActiveAndEnabled&&_nav.isOnNavMesh)_nav.ResetPath();
            _nav.enabled=false;
        }

        _anim?.PlayDie();
        StartCoroutine(DeathSequence());
    }

    private IEnumerator DeathSequence()
    {
        yield return new WaitForSeconds(_anim!=null?_anim.DeathSeconds:2f);
        StreetCombatPresentation.LeaveBody(transform);
        BattleManager.instance?.OnEnemyDied(this);
        if (gameObject.activeSelf) gameObject.SetActive(false);
    }


    // ── Utility ───────────────────────────────────────────────────────────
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

    // ── Building Interactions ──────────────────────────────────────────────

    /// <summary>
    /// Restores <paramref name="amount"/> HP, clamped to MaxHp.
    /// Called by <see cref="MapBuilding"/> when enemyAutoUse is enabled
    /// (e.g. an Infirmary automatically heals nearby enemy units).
    /// </summary>
    public void HealAmount(float amount)
    {
        if (!IsAlive) return;
        CurrentHp = Mathf.Min(MaxHp, CurrentHp + amount);
        // Refresh the world-space health bar if one is attached.
        if (healthBar != null)
            healthBar.SetHealth(CurrentHp, MaxHp);
        Debug.Log($"[EnemyController] {gameObject.name} auto-healed +{amount:F1} HP (now {CurrentHp:F1}/{MaxHp:F1})");
    }

    private void Start()
    {
        var kind = firmName == "POLICE" ? MiniMapIconFactory.Kind.Police : MiniMapIconFactory.Kind.Gang;
        MiniMapIconFactory.Register(transform, kind, firmName);
        GetComponent<UnitAffiliationMarker>()?.SetVisible(false);
        Color shirt = firmName == "POLICE" ? new Color(0.15f, 0.35f, 0.95f) : primaryColor;
        if (!NewCityHooligan.Active) CrewKit.PaintShirt(transform, shirt);   // WP9b: WP6 characters keep their kit
    }

    private void OnDestroy()
    {
        if (Arikan.MiniMapView.Instance != null)
        {
            Arikan.MiniMapView.Instance.UnfollowTarget(transform);
        }
    }
}
