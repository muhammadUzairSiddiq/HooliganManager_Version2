using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.EnhancedTouch;
using Touch = UnityEngine.InputSystem.EnhancedTouch.Touch;

/// <summary>
/// Tap a crew member to add them. Tap the same member again to remove only them.
/// A ground tap orders whoever is still selected. They stay selected after the order.
/// Updates BattleUIController with the current selected list.
///
/// Attach to a singleton GameObject in BattleScene.
/// Uses the new Unity Input System (EnhancedTouch) — no legacy Input polling.
/// </summary>
public class AgentSelectionManager : MonoBehaviour
{
    public static AgentSelectionManager instance;

    // ── Events ────────────────────────────────────────────────────────────
    /// <summary>
    /// Fired whenever the selection list changes. Passes the current selected list.
    /// Subscribe in PoliceRaidGameplayController, BattleUIController, etc.
    /// </summary>
    public event System.Action<List<AgentController>> OnSelectionChanged;

    // ── State ─────────────────────────────────────────────────────────────
    private readonly List<AgentController> _selected = new List<AgentController>();
    public IReadOnlyList<AgentController> SelectedAgents => _selected;
    /// <summary>The crew member the player selected most recently. Police hunt this person when nobody is in a fight.</summary>
    public static AgentController LastPicked { get; private set; }

    // ── Internal ──────────────────────────────────────────────────────────
    private Camera _cam;
    private Vector2 _mouseDown;
    private bool _mouseTap, _mouseDragged;
    AgentController lastTappedMember;
    float lastMemberTap=-10;

    [Header("Tap vs Drag")]
    [Tooltip("Max finger travel (px) still counted as a tap. Beyond this it's a camera drag and is ignored.")]
    [SerializeField] private float dragThresholdDp = 10f;   // tap vs drag slop in dp (density independent)
    float DragSlop => Mathf.Max(8f, TouchDp.Px(dragThresholdDp));

    // A gesture that ever had 2+ fingers (pinch/zoom) or dragged far is not a tap.
    private bool _multiTouchThisGesture;
    private bool _touchDragged, _touchStartedOnUI;
    private int _fingersDown;

    public enum TargetCommand { Move, Attack, Guard, Patrol, Scout }
    public TargetCommand PendingCommand { get; private set; }
    public int LastAcceptedOrderCount {get;private set;}
    int _ignoreWorldTapFrame = -1;
    public bool IsMoveCommandArmed => PendingCommand == TargetCommand.Move;
    readonly List<RaycastResult> _uiHits = new List<RaycastResult>();
    bool automaticSelection;
    static Material markerMaterial;
    static MaterialPropertyBlock markerColor;
    PointerEventData _pointerData;
    EventSystem _pointerEventSystem;

    public static void ConsumeUiPointer()
    {
        if (instance) instance._ignoreWorldTapFrame = Time.frameCount;
    }

    public static bool BlocksWorldTap()
    {
        if(GuidedCityTutorial.BlocksInput)return true;
        if(GameFeedback.SettingsInputBlocked)return true;
        if (instance && Time.frameCount == instance._ignoreWorldTapFrame) return true;
        if (Time.timeScale == 0f || LiveMiniMap.IsExpanded) return true;
        if(PoliceCityMode.Instance&&PoliceCityMode.Instance.IsDispatchOpen)return true;
        if (ModernCityHud.Instance && (ModernCityHud.Instance.SheetOpen || ModernCityHud.Instance.OrdersOpen)) return true;
        if (HooliganManager.UIKit.ResultModal.IsOpen) return true;   // full-time card: edge buttons, world cards and taps stay under it
        if (GamePopup.AnyOpen || RecruitPackagePanel.AnyOpen || RecruitDialogBox.AnyOpen) return true;
        if (CityMissionHUD.MissionOpen || (CityDevelopmentSystem.Instance && CityDevelopmentSystem.Instance.IsOpen)) return true;
        if (NpcConversationUI.Instance && NpcConversationUI.Instance.IsConversationOpen) return true;
        if (CityOperationsSystem.Instance && CityOperationsSystem.Instance.IsBoardOpen) return true;
        if (CityBusinessSystem.Instance && CityBusinessSystem.Instance.IsOpen) return true;
        if(CityCommerceSystem.Instance&&CityCommerceSystem.Instance.IsOpen)return true;
        if (MatchdayStrategySystem.Instance && MatchdayStrategySystem.Instance.IsOpen) return true;
        if (SquadBoard.Instance && SquadBoard.Instance.IsOpen) return true;
        return false;
    }

    public static void NotifyDoubleTapConsumed() { }

    void Awake()
    {
        if (instance != null && instance != this) { Destroy(gameObject); return; }
        instance = this;
        _cam = Camera.main;
        if(gameObject.scene.name=="Gameplay")CrewTrackingSystem.Ensure();
        if (gameObject.scene.name == "Gameplay" && !GetComponent<RtsGestureController>()) gameObject.AddComponent<RtsGestureController>();
    }

    void OnEnable()
    {
        EnhancedTouchSupport.Enable();
        Touch.onFingerDown += OnFingerDown;
        Touch.onFingerUp += OnFingerUp;
    }

    void OnDisable()
    {
        _mouseTap=false;_fingersDown=0;_multiTouchThisGesture=false;
        Touch.onFingerDown -= OnFingerDown;
        Touch.onFingerUp -= OnFingerUp;
    }

    void Update()
    {
        if (RtsGestureController.Instance) return;
        var mouse=UnityEngine.InputSystem.Mouse.current;
        if (mouse!=null && Touch.activeTouches.Count==0)
        {
            var position=mouse.position.ReadValue();
            if(mouse.leftButton.wasPressedThisFrame)
            {
                _mouseDown=position;
                bool overUi=IsPointerOverUI(position)||BlocksWorldTap();
                _mouseTap=!overUi;
                _mouseDragged=false;
                if(overUi) ConsumeUiPointer();
            }
            if(mouse.leftButton.isPressed)
                _mouseDragged |= Vector2.Distance(position,_mouseDown)>DragSlop;
            if(mouse.leftButton.wasReleasedThisFrame && _mouseTap && !_mouseDragged && Vector2.Distance(position,_mouseDown)<=DragSlop)
                QueueTap(position);
        }
        foreach(var touch in Touch.activeTouches)
            if(Vector2.Distance(touch.screenPosition,touch.startScreenPosition)>DragSlop)_touchDragged=true;
    }

    private void OnFingerDown(Finger finger)
    {
        if (RtsGestureController.Instance) return;
        if(_fingersDown==0)
        {
            _touchDragged=false;
            _touchStartedOnUI=IsPointerOverUI(finger.currentTouch.screenPosition)||BlocksWorldTap();
            if(_touchStartedOnUI) ConsumeUiPointer();
        }
        _fingersDown++;
        if (_fingersDown >= 2) _multiTouchThisGesture = true;
    }

    private void OnFingerUp(Finger finger)
    {
        if (RtsGestureController.Instance) return;
        var t = finger.currentTouch;
        float dpiThreshold = DragSlop;
        bool wasTap = t.phase != UnityEngine.InputSystem.TouchPhase.Canceled && !_multiTouchThisGesture && !_touchDragged && !_touchStartedOnUI &&
                      Vector2.Distance(t.screenPosition, t.startScreenPosition) <= dpiThreshold;

        _fingersDown = Mathf.Max(0, _fingersDown - 1);
        if (_fingersDown == 0) _multiTouchThisGesture = false;

        if (!wasTap) return;

        QueueTap(t.screenPosition);
    }

    private void QueueTap(Vector2 position)
    {
        if (BlocksWorldTap() || IsPointerOverUI(position))
        {
            ConsumeUiPointer();
            return;
        }
        HandleTap(position);
    }

    // ── Tap handling ──────────────────────────────────────────────────────

    public void HandleTap(Vector2 screenPos)
    {
        if (!_cam || BlocksWorldTap() || IsPointerOverUI(screenPos)) return;
        if(PoliceRecoveryVehicle.TryHandleTap(screenPos))return;
        if(PolicePatrolVehicle.TryHandleTap(screenPos))return;

        // 3D raycast from camera through tap point
        Ray ray = _cam.ScreenPointToRay(screenPos);

        // A crew tap always toggles that member, even over a mission pad.
        if (Physics.Raycast(ray, out var crewHit, 2500f, LayerMask.GetMask("Agent")))
        {
            var member = crewHit.collider.GetComponentInParent<AgentController>();
            if (member && member.IsAlive) { TapMember(member); return; }
        }

        // Explicit attack targeting takes precedence over a group's interaction pad.
        if (PendingCommand == TargetCommand.Attack && Physics.Raycast(ray, out var attackHit, 2500f, LayerMask.GetMask("Agent")))
        {
            var target = attackHit.collider.GetComponentInParent<EnemyController>();
            if (target) { CommandSelectedAttackTarget(target); return; }
        }

        // City operation pads are world interactions. Resolve them before the
        // generic ground order so tapping a task never accidentally moves the crew.
        foreach (var hitInfo in Physics.RaycastAll(ray, 2500f, ~0, QueryTriggerInteraction.Collide).OrderBy(h => h.distance))
        {
            var choice = hitInfo.collider.GetComponentInParent<WorldChoiceButton>();
            if (choice && choice.IsLive)
            {
                choice.Press();
                return;
            }
            var bubble = hitInfo.collider.GetComponentInParent<WorldInteractBubble>();
            if (bubble && bubble.IsLive)
            {
                bubble.Activate();
                return;
            }
            var operationHit = hitInfo.collider.GetComponentInParent<CityOperationNode>();
            if (operationHit)
            {
                operationHit.OpenInteraction();
                return;
            }
            var homePlot=hitInfo.collider.GetComponentInParent<HomePlotInteraction>();
            if(homePlot){homePlot.Open();return;}
        }
        
        // ── 1. Check if we hit an Agent (Player or Enemy) ──
        if (Physics.Raycast(ray, out RaycastHit hit, 2500f, LayerMask.GetMask("Agent")))
        {
            var socialNpc = hit.collider.GetComponentInParent<SocialNpc>();
            if (socialNpc != null)
            {
                socialNpc.Talk();
                return;
            }

            var agent = hit.collider.GetComponent<AgentController>();
            if (agent == null)
                agent = hit.collider.GetComponentInParent<AgentController>();

            if (agent != null && agent.IsAlive)
            {
                TapMember(agent);
                return;
            }

            var enemy = hit.collider.GetComponent<EnemyController>();
            if (enemy == null)
                enemy = hit.collider.GetComponentInParent<EnemyController>();

            if (enemy != null && enemy.IsAlive)
            {
                if (PendingCommand == TargetCommand.Attack)
                {
                    CommandSelectedAttackTarget(enemy);
                    return;
                }
                // Police Mode: tapping a person always opens ARREST / TALK (no selection needed; client 09 Dec).
                if (PoliceCityMode.Active && PoliceCityMode.Instance)
                {
                    PoliceCityMode.Instance.PersonTapped(enemy);
                    return;
                }
                if (_selected.Count > 0 && enemy.firmName != "POLICE")
                {
                    WorldChoiceBar.Present(enemy.transform, enemy.firmName,
                        ("FIGHT", new Color(0.72f, 0.14f, 0.14f), () => BattleManager.instance?.AttackGang(enemy.firmName)),
                        ("PAY",LandscapeUI.Gold,()=>RivalSettlement.Offer(enemy.transform)),
                        ("MOVE ON", new Color(0.16f, 0.38f, 0.62f), () => { }));
                    return;
                }
                if (!enemy.isHostile)
                {
                    NotifyCommand("NEUTRAL POLICE PATROL - KEEP MOVING. IF OFFICERS STOP YOUR CREW, RESPOND TO THEIR LOCAL CHOICE.");
                }
                else
                {
                    // If we have selected agents, order them to attack this target
                    if (_selected.Count > 0)
                    {
                        foreach (var a in _selected)
                        {
                            if (a != null && a.IsAlive)
                            {
                                a.CommandAttackTarget(enemy);
                            }
                        }
                    }
                }
                return;
            }
        }

        // Police Mode: fingers are fat and people are small from the top camera. A tap that lands near a
        // person (on screen) counts as tapping them instead of becoming a ground move (client 09 Dec).
        if (PoliceCityMode.Active && PoliceCityMode.Instance && TryNearestPerson(screenPos, out var nearOfficer, out var nearEnemy))
        {
            if (nearOfficer) { TapMember(nearOfficer); return; }
            if (nearEnemy) { PoliceCityMode.Instance.PersonTapped(nearEnemy); return; }
        }

        // ── 2. Tapped empty space (Ground movement) ──
        if(CityCommerceSystem.TryHandleTap(screenPos))return;
        if(RtsBuildingVisibility.Instance&&RtsBuildingVisibility.Instance.TryRevealAt(screenPos))return;
        Vector3 groundPoint = Vector3.zero;
        bool groundHit = false;

        // Physics raycast against Default layer (which represents ground/environment)
        if (RtsGestureController.Instance && RtsGestureController.Instance.Ground(screenPos, out groundPoint))
        {
            groundHit = true;
        }
        else if (!RtsGestureController.Instance && Physics.Raycast(ray, out RaycastHit groundHitInfo, 2500f, LayerMask.GetMask("Default"), QueryTriggerInteraction.Ignore))
        {
            groundPoint = groundHitInfo.point;
            groundHit = true;
        }
        else
        {
            // Fallback: mathematical plane at Y = 0
            Plane groundPlane = new Plane(Vector3.up, Vector3.zero);
            if (groundPlane.Raycast(ray, out float enter))
            {
                groundPoint = ray.GetPoint(enter);
                groundHit = true;
            }
        }

        if (groundHit && UnityEngine.AI.NavMesh.SamplePosition(groundPoint,out var walkHit,3f,UnityEngine.AI.NavMesh.AllAreas))
        {
            groundPoint=walkHit.position;
            if (_selected.Count > 0)
            {
                if (PendingCommand == TargetCommand.Attack) NotifyCommand("ATTACK READY - TAP A RIVAL, NOT THE GROUND");
                else CommandSelectedGround(groundPoint);
            }
        }
        else if (_selected.Count > 0) NotifyCommand("DESTINATION BLOCKED - TAP A WALKABLE STREET");
    }

    // ── Selection API ─────────────────────────────────────────────────────

    public void ToggleSelect(AgentController agent)
    {
        if (_selected.Contains(agent))
            Deselect(agent);
        else
            Select(agent);
    }
    /// <summary>Nearest visible person to a screen point within a finger-sized radius (Police Mode tap forgiveness).</summary>
    bool TryNearestPerson(Vector2 screenPos, out AgentController officer, out EnemyController enemy)
    {
        officer = null; enemy = null;
        if (!_cam) return false;
        float radius = Mathf.Max(38f, Screen.height * .055f), best = radius * radius;
        Vector2 Screen2(Transform t) { var p = _cam.WorldToScreenPoint(t.position + Vector3.up * 1.6f * GameplayTuning.Current.characterScale * .5f); return p.z > 0 ? (Vector2)p : new Vector2(-9999, -9999); }
        foreach (var a in BattleManager.instance ? BattleManager.instance.PlayerAgents : (IReadOnlyList<AgentController>)new List<AgentController>())
        {
            if (!a || !a.IsAlive || !a.gameObject.activeInHierarchy || PolicePatrolVehicle.IsMounted(a)) continue;
            float d = (Screen2(a.transform) - screenPos).sqrMagnitude; if (d < best) { best = d; officer = a; }
        }
        foreach (var e in FindObjectsByType<EnemyController>(FindObjectsSortMode.None))
        {
            if (!e || !e.IsAlive || !e.gameObject.activeInHierarchy || e.firmName == "POLICE") continue;
            var body = e.GetComponentInChildren<Renderer>(); if (!body || !body.enabled) continue;
            float d = (Screen2(e.transform) - screenPos).sqrMagnitude; if (d < best) { best = d; enemy = e; officer = null; }
        }
        return officer || enemy;
    }

    void TapMember(AgentController agent)
    {
        if(lastTappedMember==agent&&Time.unscaledTime-lastMemberTap<=.32f)
        {lastTappedMember=null;lastMemberTap=-10;SelectAndFocus(agent);return;}
        lastTappedMember=agent;lastMemberTap=Time.unscaledTime;ToggleSelect(agent);
    }
    public void SelectAndFocus(AgentController agent)
    {
        if(!agent||!agent.IsAlive)return;
        Select(agent);CrewTrackingSystem.FocusMember(agent);
        if(GuidedCityTutorial.BlocksInput)CameraPanTouchOnly.Instance?.TutorialFocus(agent.transform.position);
    }

    public void Select(AgentController agent)
    {
        if (!agent || !agent.IsAlive || !agent.gameObject.activeInHierarchy) return;
        if (!_selected.Contains(agent))
        {
            _selected.Add(agent);
            agent.SetSelected(true);
            if(!automaticSelection)GameFeedback.Emit(GameFeedbackEvent.UnitSelected,agent.transform.position);
        }
        LastPicked = agent;
        if (!automaticSelection&&RecoveryProgression.RecordSelection(GameManager.Data, _selected.Count)) GameManager.Save();
        NotifyUI();
    }

    public void Deselect(AgentController agent)
    {
        if (!_selected.Remove(agent)) return;
        if (agent) agent.SetSelected(false);
        if(agent&&!automaticSelection)GameFeedback.Emit(GameFeedbackEvent.UnitSelected,agent.transform.position);
        if (_selected.Count == 0) {PendingCommand = TargetCommand.Move;RtsGestureController.Instance?.Cancel();}
        if (RecoveryProgression.RecordSelection(GameManager.Data, _selected.Count, true)) GameManager.Save();
        NotifyUI();
    }

    public void DeselectAll()
    {
        foreach (var a in _selected) if(a)a.SetSelected(false);
        _selected.Clear();
        PendingCommand = TargetCommand.Move;
        RtsGestureController.Instance?.Cancel();
        NotifyUI();
    }

    /// <summary>Select all currently alive player agents.</summary>
    public void SelectAll()=>SelectAll(true);
    public void SelectAll(bool learn)
    {
        automaticSelection=!learn;
        try
        {
            DeselectAll();
            if (BattleManager.instance == null) return;
            foreach (var a in BattleManager.instance.PlayerAgents)if(a&&a.IsAlive)Select(a);
        }
        finally{automaticSelection=false;}
    }

    // ── Commands — forwarded to all selected agents ───────────────────────

    /// <summary>Progression gate for Hooligan orders (Police mode has its own table). Tells the player when a command is still locked.</summary>
    /// <summary>An order was accepted: "GUARD" / "PATROL" / "RETREAT" / "ATTACK" and the world point it was aimed at (progression levels and tutorials listen).</summary>
    public static event System.Action<string, Vector3> OrderIssued;
    public static void RaiseOrder(string kind, Vector3 point) { try { OrderIssued?.Invoke(kind, point); } catch (System.Exception e) { Debug.LogException(e); } }
    public static bool CommandOpen(string feature)
    {
        if (PoliceCityMode.Active || PlayerProgression.IsUnlocked(feature)) return true;
        Debug.Log("[Progression] order refused, opens at level " + PlayerProgression.UnlockLevel(feature) + ": " + feature);   // silent for the player: locked things are simply not there
        return false;
    }

    public void CommandSelectedAttack()
    {
        if (!CommandOpen(PlayerProgression.F.Attack)) return;
        ArmCommand(TargetCommand.Attack, "Attack · Tap a rival group.");
    }

    public void CommandSelectedAttackTarget(EnemyController target)
    {
        // Police Mode replaces ATTACK with ARREST: the same targeting gesture, a lawful outcome.
        if (PoliceCityMode.Active && PoliceCityMode.Instance)
        {
            PendingCommand = TargetCommand.Move;
            PoliceCityMode.Instance.ArrestTarget(target);
            return;
        }
        if (!CommandOpen(PlayerProgression.F.Attack)) { PendingCommand = TargetCommand.Move; return; }
        var crew = _selected.Where(a => a && a.IsAlive && !a.IsActivityLocked && a.gameObject.activeInHierarchy).ToList();
        if (crew.Count == 0) { NotifyCommand("NO AVAILABLE SELECTED CREW"); return; }
        if (!target || !target.IsAlive || target.IsHomeMatchdaySupporter) { NotifyCommand("CHOOSE A LIVING RIVAL OR HOSTILE OFFICER"); return; }
        crew.RemoveAll(member => PoliceIntervention.BlocksCombat(member, target));
        if (crew.Count == 0) { NotifyCommand("POLICE INTERVENTION - RESPOND TO THE OFFICERS FIRST"); return; }
        if (target.firmName == "POLICE" && !target.isHostile) { NotifyCommand("POLICE ARE NOT HOSTILE - USE THEIR INTERACTION BUBBLE"); return; }
        if (target.firmName != "POLICE" && BattleManager.instance) BattleManager.instance.AttackGang(target.firmName, crew);
        else foreach (var agent in crew) agent.CommandAttackTarget(target);
        PendingCommand = TargetCommand.Move;
        CreateCommandMarker(target.transform.position, new Color(1f, .18f, .12f, .95f), "ATTACK");
        RtsOrderVisual.Attack(target,crew);
        RaiseOrder("ATTACK", target.transform.position);
        NotifyCommand("ATTACK ORDER CONFIRMED - SELECTION RETAINED");
    }

    public void CommandSelectedRetreat()
    {
        if (!CommandOpen(PlayerProgression.F.Retreat)) return;
        int n = _selected.Count; CommandSelectedRetreatOpen();
        if (n > 0) RaiseOrder("RETREAT", _selected[0] ? _selected[0].transform.position : Vector3.zero);
    }
    void CommandSelectedRetreatOpen()
    {
        if (_selected.Count == 0) { NotifyCommand("SELECT A CREW MEMBER FIRST"); return; }
        CancelTargeting();
        bool safeTransport = GameManager.Data != null && GameManager.Data.TransportPrepared;
        int accepted=0;
        foreach (var a in _selected)
            if (a != null && a.IsAlive)
            {
                // The city-management layer directly affects the tactical layer:
                // a prepared transport route gives retreating members a short speed window.
                if (safeTransport) a.ApplyTemporaryBoost(BoostType.Speed, .30f, 12f);
                if(a.TryCommandRetreat())accepted++;
            }
        LastAcceptedOrderCount=accepted;
        if(accepted==0){NotifyCommand("REGROUP BLOCKED - no selected crew has a complete route to base");return;}
        var retreat = BattleManager.instance != null && BattleManager.instance.retreatPoint
            ? BattleManager.instance.retreatPoint.position : Vector3.zero;
        if(PoliceCityMode.Active&&PoliceCityMode.Instance)retreat=PoliceCityMode.Instance.Station;
        CreateCommandMarker(retreat, new Color(.20f, .60f, 1f, .95f), "RETREAT");
        NotifyCommand(PoliceCityMode.Active?"REGROUPING AT POLICE STATION":safeTransport ? "SAFE TRANSPORT ROUTE ACTIVE - RETREAT SPEED +30%" :
            CityGameplay.HomeMode ? "REGROUPING AT HEADQUARTERS" : "RETREAT ORDER CONFIRMED");
    }

    public void CommandSelectedMoveTo(Vector3 worldPoint)
    {
        PendingCommand = TargetCommand.Move;
        CommandSelectedGround(worldPoint);
    }

    public void CommandSelectedGround(Vector3 worldPoint)
    {
        LastAcceptedOrderCount=0;
        if (PendingCommand == TargetCommand.Attack) { NotifyCommand("TAP A RIVAL GROUP TO ATTACK"); return; }
        if (_selected.Count == 0) { NotifyCommand("SELECT A CREW MEMBER FIRST"); return; }
        int accepted = 0;
        string blockedReason="crew busy or destination unreachable";
        string label = PendingCommand.ToString().ToUpperInvariant();
        if(PendingCommand==TargetCommand.Scout)
        {
            LastAcceptedOrderCount=RtsOrderVisual.Scout(worldPoint,_selected);PendingCommand=TargetCommand.Move;
            if(LastAcceptedOrderCount>0)RaiseOrder("SCOUT",worldPoint);   // 25 Dec: the button never reported it, so mission L8 could not finish
            NotifyCommand(LastAcceptedOrderCount>0?$"SCOUT CONFIRMED: {LastAcceptedOrderCount} crew. Reach the marker to gain local intel.":"SCOUT BLOCKED - no available selected crew has a complete route");return;
        }
        // Use a roomy two-row formation so affiliation rings remain distinct.
        const float spacing = 3.2f;
        int columns = Mathf.Min(4, Mathf.CeilToInt(Mathf.Sqrt(_selected.Count)));
        // WP13 T8: the formation faces the way the crew travel (rows trail behind the tap), and every slot stays on the
        // tapped street: a slot behind a wall is pulled back along the NavMesh, so nobody is sent round the block.
        Vector3 centre = Vector3.zero; int alive = 0;
        foreach (var a in _selected) if (a && a.IsAlive) { centre += a.transform.position; alive++; }
        Vector3 forward = alive > 0 ? Vector3.ProjectOnPlane(worldPoint - centre / alive, Vector3.up) : Vector3.forward;
        forward = forward.sqrMagnitude > .25f ? forward.normalized : Vector3.forward;
        Vector3 right = Vector3.Cross(Vector3.up, forward);
        bool anchored = UnityEngine.AI.NavMesh.SamplePosition(worldPoint, out var anchorHit, 3f, UnityEngine.AI.NavMesh.AllAreas);
        for (int i = 0; i < _selected.Count; i++)
        {
            if (_selected[i] == null || !_selected[i].IsAlive) continue;
            int row = i / columns;
            int column = i % columns;
            float width = (Mathf.Min(columns, _selected.Count - row * columns) - 1) * spacing;
            Vector3 target = worldPoint + right * (column * spacing - width * .5f) - forward * (row * spacing);
            if (anchored && UnityEngine.AI.NavMesh.Raycast(anchorHit.position, target, out var wall, UnityEngine.AI.NavMesh.AllAreas))
                target = wall.position - (target - anchorHit.position).normalized * .4f;
            bool ordered = PendingCommand == TargetCommand.Move
                ? _selected[i].TryCommandMoveTo(target)
                : _selected[i].CommandArea(target, PendingCommand == TargetCommand.Patrol);
            if (ordered) accepted++;
            else if(!string.IsNullOrEmpty(_selected[i].LastOrderFailure))blockedReason=_selected[i].LastOrderFailure;
        }
        LastAcceptedOrderCount=accepted;
        if (accepted == 0) { NotifyCommand("ORDER BLOCKED - "+blockedReason.ToUpperInvariant()); return; }
        if (RecoveryProgression.RecordOrder(GameManager.Data, label)) GameManager.Save();
        CreateCommandMarker(worldPoint, new Color(.25f, 1f, .55f, .9f), label);
        if (label == "GUARD" || label == "PATROL") RaiseOrder(label, worldPoint);
        NotifyCommand(label + " CONFIRMED: " + accepted + "/" + _selected.Count + " SELECTED MEMBERS");
        PendingCommand = TargetCommand.Move;
    }

    public void CancelTargeting() => PendingCommand = TargetCommand.Move;

    public void ArmMoveCommand()
    {
        ArmCommand(TargetCommand.Move, "Move · Tap a street.");
    }

    public void ArmGuardCommand() { if (CommandOpen(PlayerProgression.F.Guard)) ArmCommand(TargetCommand.Guard, "Guard · Tap a position to defend."); }
    public void ArmPatrolCommand() { if (CommandOpen(PlayerProgression.F.Patrol)) ArmCommand(TargetCommand.Patrol, "PATROL READY - TAP THE OTHER END OF THE ROUTE; AUTO-DEFEND AND RESUME"); }
    public void ArmScoutCommand(){ if (CommandOpen(PlayerProgression.F.Patrol)) ArmCommand(TargetCommand.Scout,"SCOUT READY - tap a street to inspect; arrival earns local intel"); }
    public void CommandSelectedStop()
    {
        RtsGestureController.Instance?.Cancel();CancelTargeting();LastAcceptedOrderCount=0;
        foreach(var actor in _selected)if(actor&&actor.IsAlive&&actor.TryCommandMoveTo(actor.transform.position,1f))LastAcceptedOrderCount++;
        NotifyCommand(LastAcceptedOrderCount>0?$"STOP CONFIRMED: {LastAcceptedOrderCount} selected crew. Other groups retain their jobs.":"STOP BLOCKED - select an available living crew member");
    }

    void ArmCommand(TargetCommand command, string hint)
    {
        if (_selected.Count == 0) { NotifyCommand("SELECT A CREW MEMBER FIRST"); return; }
        PendingCommand = command;
        NotifyCommand(hint);
    }

    public static void CreateCommandMarker(Vector3 point, Color color, string label)
    {
        if (CreateCityOrderArrow(point, label)) return;
        var marker = GameObject.CreatePrimitive(PrimitiveType.Cube);
        marker.name = label + "OrderFeedback";
        marker.transform.position = point + Vector3.up * 0.08f;
        marker.transform.localScale = new Vector3(1.4f, 0.025f, 1.4f);
        marker.transform.rotation=Quaternion.Euler(0,45,0);
        var collider = marker.GetComponent<Collider>();
        if (collider != null) Destroy(collider);
        var renderer = marker.GetComponent<Renderer>();
        if (renderer != null)
        {
            var shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color");
            if (shader != null)
            {
                if(!markerMaterial)markerMaterial=new Material(shader){color=Color.white};
                // Native Unity objects must be created by a main-thread action,
                // never while the scripting domain initializes static fields.
                if(markerColor==null)markerColor=new MaterialPropertyBlock();
                renderer.sharedMaterial=markerMaterial;markerColor.SetColor("_BaseColor",color);markerColor.SetColor("_Color",color);renderer.SetPropertyBlock(markerColor);
            }
        }
        var text = ZoneLabelUtil.Create(marker.transform, label, 2.2f, 2.2f);
        if (text) text.color = color;
        Destroy(marker, 1.6f);
    }

    /// <summary>WP9b (new city): a WP12 chevron arrow from the selected crew to a dashed target ring, instead of the
    /// flat cube and ground text. Attack orders point at the target in the rival colour.</summary>
    static GameObject cityOrderArrow;
    static bool CreateCityOrderArrow(Vector3 point, string label)
    {
        if (!NewCityHooligan.Active) return false;
        var prefab = NewCityHooligan.WorldUI("UI_OrderArrow");
        var selected = instance ? instance.SelectedAgents.Where(a => a && a.IsAlive).ToList() : null;
        if (!prefab || selected == null || selected.Count == 0) return false;
        var from = Vector3.zero; foreach (var a in selected) from += a.transform.position; from /= selected.Count;
        if (cityOrderArrow) Destroy(cityOrderArrow);
        cityOrderArrow = Instantiate(prefab); cityOrderArrow.name = "WP12 order arrow " + label;
        var arrow = cityOrderArrow.GetComponent<HooliganManager.NewCity.UI.WorldUIOrderArrow>();
        if (arrow)
        {
            arrow.team = label == "ATTACK" ? HooliganManager.NewCity.UI.WorldUITeam.Rival : HooliganManager.NewCity.UI.WorldUITeam.Home;
            arrow.SetPath(new Vector3(from.x, point.y, from.z), point);
        }
        Destroy(cityOrderArrow, 3.5f);
        return true;
    }

    private static void NotifyCommand(string message)
    {
        if(message.Contains("BLOCKED")||message.StartsWith("SELECT ")||message.StartsWith("NO AVAILABLE"))GameFeedback.Emit(GameFeedbackEvent.CommandBlocked);
        else if(message.Contains("CONFIRMED")||message.StartsWith("REGROUPING")||message.StartsWith("SAFE TRANSPORT"))
            GameFeedback.Emit(message.StartsWith("MOVE ")?GameFeedbackEvent.MoveAccepted:GameFeedbackEvent.CommandAccepted);
        if (!ModernCityHud.PublishOrderFeedback(message))
            BattleUIController.instance?.ShowAlert(message, 1.6f);
    }

    public void ApplyJoystickToSelected(Vector2 dir)
    {
        foreach (var a in _selected)
            if (a != null && a.IsAlive) a.ApplyJoystickVelocity(dir);
    }

    private void NotifyUI()
    {
        BattleUIController.instance?.RefreshSelection(_selected);
        OnSelectionChanged?.Invoke(_selected);
    }

    public bool IsPointerOverUI(Vector2 screenPos)
    {
        if (HooliganManager.UIKit.Wp15.Wp15Ftue.BlocksTap(screenPos)) return true;   // 25 Dec: a lesson is on
        if (UnityEngine.EventSystems.EventSystem.current == null) return false;
        if (_pointerData == null || _pointerEventSystem != EventSystem.current)
        {
            _pointerEventSystem = EventSystem.current;
            _pointerData = new PointerEventData(_pointerEventSystem);
        }
        _pointerData.position = screenPos;
        _uiHits.Clear();
        EventSystem.current.RaycastAll(_pointerData, _uiHits);
        return _uiHits.Count > 0;
    }
}

/// <summary>Marks overlay graphics so a UI press cannot also issue a world move order.</summary>
public sealed class UiWorldTapBlocker : MonoBehaviour, IPointerDownHandler, IPointerClickHandler
{
    public void OnPointerDown(PointerEventData eventData) => AgentSelectionManager.ConsumeUiPointer();
    public void OnPointerClick(PointerEventData eventData) => AgentSelectionManager.ConsumeUiPointer();
}
