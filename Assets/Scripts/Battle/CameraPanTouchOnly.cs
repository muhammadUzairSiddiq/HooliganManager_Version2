using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.EnhancedTouch;
using UnityEngine.InputSystem.OnScreen;
using Touch = UnityEngine.InputSystem.EnhancedTouch.Touch;
using TouchPhase = UnityEngine.InputSystem.TouchPhase;

/// <summary>
/// Smooth isometric RTS camera for Android.
///
///   • One-finger drag  → pan the city (world-locked, very smooth)
///   • Pinch            → zoom in/out
    ///   • Squad double-tap → focus a member through the squad UI
///   • Rotate button    → step the yaw around the current focus when buildings block view
///
/// Rotation stays isometric but yaw can rotate 360 degrees. A filtered rooftop
/// collision pass lifts the camera smoothly over buildings without entering them.
/// </summary>
public class CameraPanTouchOnly : MonoBehaviour
{
    public const float CityDefaultYaw = 38f;
    public static CameraPanTouchOnly Instance { get; private set; }

    [Header("Isometric Lock")]
    [SerializeField] private Vector3 isometricEuler = new Vector3(45f, 45f, 0f);
    [SerializeField] private bool lockRotationEveryFrame = true;

    [Header("Pan")]
    [SerializeField] private float dragPanSpeed = 1.0f;
    [SerializeField] private float keyboardPanSpeed = 22f;
    [SerializeField] private bool invertDrag = false;

    [Header("Pan Bounds")]
    [SerializeField] private float panMinX = -250f;
    [SerializeField] private float panMaxX = 250f;
    [SerializeField] private float panMinZ = -250f;
    [SerializeField] private float panMaxZ = 250f;

    [Header("Zoom (perspective = height, ortho = size)")]
    [SerializeField] private float pinchZoomSpeed = 0.05f;
    [SerializeField] private float scrollZoomSpeed = 8f;
    [SerializeField] private float camMinHeight = 18f;
    [SerializeField] private float camMaxHeight = 45f;
    [SerializeField] private float orthoMin = 7f;
    [SerializeField] private float orthoMax = 20f;
    [SerializeField] private float defaultHeight = 24f;

    [Header("Smoothing (higher = smoother / less shake)")]
    [SerializeField] private float moveSmoothTime = 0.14f;
    [SerializeField] private float recenterSmoothTime = 0.22f;

    [Header("Double-tap")]
    [SerializeField] private float doubleTapWindow = 0.32f;
    [SerializeField] private float tapMaxMovePixels = 22f;

    [Header("Ground")]
    [SerializeField] private float groundY = 0f;

    [Header("Legacy Joystick")]
    [SerializeField] private bool hideLegacyJoystick = true;
    [SerializeField] private GameObject joystickVisualRoot;
    [SerializeField] private OnScreenStick joystick;

    private Camera _camera;
    private Vector3 _targetPosition;
    private float _targetOrthoSize;
    private Vector3 _velocity;
    private float _orthoVelocity;
    private float _smoothTime;

    // Double-tap tracking
    private float _lastTapTime = -10f;
    private Vector2 _lastTapPos;
    private int _fingerDownCount;
    private bool _movedThisGesture;
    private Vector2 _gestureStartPos;
    private bool _followSelection;
    private AgentController _followedMember;
    private bool _mouseGesture, _mouseDragged;
    private Vector2 _mouseStart;
    public bool IsFollowingSelection => _followSelection || IsFollowingMember;
    public bool IsFollowingMember => _followedMember&&_followedMember.IsAlive;
    public AgentController FollowedMember => IsFollowingMember?_followedMember:null;
    public bool CollisionAvoidanceEnabled => true;
    public float LastCollisionLift { get; private set; }

    void Awake()
    {
        Instance = this;
        _camera = GetComponent<Camera>();
        if (_camera == null) _camera = Camera.main;
        if (gameObject.scene.name == "Gameplay")
        {
            ApplyCityCameraDefaults();
            camMinHeight=18; camMaxHeight=180; defaultHeight=GameplayTuning.Current.explorationHeight;
            isometricEuler=new Vector3(PlayerPrefs.GetFloat("CityCameraPitch",GameplayTuning.Current.cameraPitch),PlayerPrefs.GetFloat("CityCameraYaw",CityDefaultYaw),0);
            panMinX=-1000; panMaxX=1450; panMinZ=-600; panMaxZ=450;
            _camera.fieldOfView=PlayerPrefs.GetFloat("CityCameraFov",GameplayTuning.Current.cameraFov);
            _camera.nearClipPlane=.3f; _camera.farClipPlane=2500;
            _camera.useOcclusionCulling=false;
            if (NewCityHooligan.Active)
            {   // WP9b reframe to police_ref_1/3 (Camera_Match.md): 40 deg pitch, vFOV 32, default 72 m along the view axis
                var d = HooliganManager.NewCity.CityCameraRig.Design.Default;
                isometricEuler = new Vector3(NewCityHooligan.CameraPitch, isometricEuler.y, 0);
                _camera.fieldOfView = HooliganManager.NewCity.CityCameraRig.Design.Fov;
                float s = Mathf.Sin(NewCityHooligan.CameraPitch * Mathf.Deg2Rad);
                defaultHeight = d * s; camMinHeight = HooliganManager.NewCity.CityCameraRig.Design.Min * s; camMaxHeight = HooliganManager.NewCity.CityCameraRig.Design.Max * s;
            }
        }
        _smoothTime = moveSmoothTime;
    }

    static void ApplyCityCameraDefaults()
    {
        {   // 25 Dec (developer: no tactical camera): the sliders are gone, so an old setting of theirs must not stay behind
            var fixedView = GameplayTuning.Current;
            PlayerPrefs.SetFloat("CityCameraHeight", fixedView.explorationHeight); PlayerPrefs.SetFloat("CityCameraPitch", fixedView.cameraPitch); PlayerPrefs.SetFloat("CityCameraFov", fixedView.cameraFov);
        }
        const string version = "HM.CameraProfile.v8";
        if (PlayerPrefs.HasKey(version)) return;
        var tuning = GameplayTuning.Current;
        float height = PlayerPrefs.GetFloat("CityCameraHeight", 42);
        float pitch = PlayerPrefs.GetFloat("CityCameraPitch", 45);
        float fov = PlayerPrefs.GetFloat("CityCameraFov", 48);
        if (!PlayerPrefs.HasKey("HM.CameraProfile.v7") ||
            Mathf.Approximately(height, 42) && (Mathf.Approximately(pitch, 45) || Mathf.Approximately(pitch, 48)) &&
            Mathf.Approximately(fov, 48))
        {
            PlayerPrefs.SetFloat("CityCameraHeight", tuning.explorationHeight);
            PlayerPrefs.SetFloat("CityCameraPitch", tuning.cameraPitch);
            PlayerPrefs.SetFloat("CityCameraFov", tuning.cameraFov);
            if (Mathf.Approximately(PlayerPrefs.GetFloat("CityCameraYaw", 45), 45))
                PlayerPrefs.SetFloat("CityCameraYaw", CityDefaultYaw);
        }
        PlayerPrefs.SetInt(version, 1);
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
        if (BattleManager.instance != null)
            BattleManager.instance.OnMapSpawnedIn -= UpdateBoundsFromMap;
    }

    void OnEnable()
    {
        EnhancedTouchSupport.Enable();
        LockIsometric();
        _targetPosition = transform.position;
        // Keep a safe height so we never look into sidewalk meshes.
        if (_targetPosition.y < camMinHeight)
            _targetPosition.y = Mathf.Max(defaultHeight, camMinHeight);
        if (_camera != null && _camera.orthographic)
            _targetOrthoSize = _camera.orthographicSize;
        UpdateBoundsFromMap();
        if(IsFollowingMember)MoveFocus(CrewTrackingSystem.WorldPosition(_followedMember));
    }

    private void Start()
    {
        if (BattleManager.instance != null)
            BattleManager.instance.OnMapSpawnedIn += UpdateBoundsFromMap;
        else
            UpdateBoundsFromMap();

        if (hideLegacyJoystick) HideAllJoysticks();
        CenterCameraButton.EnsureExists();
        LockIsometric();

        if (gameObject.scene.name == "Gameplay")
        {
            transform.rotation = Quaternion.Euler(isometricEuler);
            ForceHeight(NewCityHooligan.Active ? defaultHeight : PlayerPrefs.GetFloat("CityCameraHeight", defaultHeight));
        }
        else if (!_camera.orthographic && transform.position.y > camMaxHeight * 0.9f)
            ForceHeight(defaultHeight);
    }

    private void LockIsometric()
    {
        // Preserve authored yaw if already isometric-ish; otherwise apply default.
        Vector3 e = transform.eulerAngles;
        float pitch = isometricEuler.x;
        float yaw = (Mathf.Abs(e.x - 45f) < 20f) ? e.y : isometricEuler.y;
        transform.rotation = Quaternion.Euler(pitch, yaw, 0f);
    }

    private void UpdateBoundsFromMap()
    {
        if (gameObject.scene.name == "Gameplay" || NewCityHooligan.Active) return;   // 25 Dec: the streamed city is wider than any one area map: keep the wide pan bounds
        var bounds = FindAnyObjectByType<Arikan.MiniMapBounds>(FindObjectsInactive.Include);
        if (bounds != null)
        {
            var rect = bounds.GetWorldRect();
            panMinX = rect.min.x; panMaxX = rect.max.x;
            panMinZ = rect.min.z; panMaxZ = rect.max.z;
        }
    }

    /// <summary>Last frame a mouse-wheel zoom changed the target (fixtures read this).</summary>
    public int LastWheelZoomFrame { get; private set; } = -1;
    bool _wheelGliding;

    /// <summary>
    /// Mouse wheel zoom runs before the world-input gate: the guided tutorial, management boards and
    /// pause all block world taps, and used to block the wheel with them. Only the expanded town map,
    /// a centre sheet/popup, or a scroll list/control under the pointer keep the wheel.
    /// </summary>
    void HandleWheel()
    {
#if UNITY_EDITOR || UNITY_STANDALONE || UNITY_WEBGL
        var mouse = Mouse.current;
        if (mouse == null || LiveMiniMap.IsExpanded || HudModalFocus.CentreModalOpen || HooliganManager.UIKit.Wp15.Wp15Ftue.Locked) return;
        float scroll = mouse.scroll.ReadValue().y;
        if (Mathf.Abs(scroll) <= 0.01f || IsPointerOverScrollableUI(mouse.position.ReadValue())) return;
        // Windows reports ~120 per notch (legacy scroll setting) or ~1 (Unity 6 uniform setting).
        float notches = Mathf.Abs(scroll) >= 20f ? scroll / 120f : scroll;
        Zoom(Mathf.Clamp(notches, -3f, 3f) * ZoomStep(0.6f, 0.14f));
        LastWheelZoomFrame = Time.frameCount;
        _wheelGliding = true;
#endif
    }

    void Update()
    {
        HandleWheel();
        // 25 Dec (developer, first lesson seen from far away): anything that blocks world TAPS also froze the camera, so the lesson's own shot
        // never arrived. While a lesson holds the screen the camera always finishes its shot; the player's fingers stay locked out.
        if (HooliganManager.UIKit.Wp15.Wp15Ftue.Locked && !LiveMiniMap.IsExpanded)
        {
            _wheelGliding = false; if (lockRotationEveryFrame) LockIsometric();
            var shot = _targetPosition; shot.y = Mathf.Clamp(shot.y, camMinHeight, camMaxHeight);
            transform.position = Vector3.SmoothDamp(transform.position, shot, ref _velocity, _smoothTime, Mathf.Infinity, Time.unscaledDeltaTime);
            return;
        }
        // Fullscreen town map owns input — do not move the main camera.
        if (LiveMiniMap.IsExpanded || AgentSelectionManager.BlocksWorldTap() || Time.timeScale == 0)
        {
            // A wheel zoom still glides (in real time, so it also works while paused).
            if (_wheelGliding && !LiveMiniMap.IsExpanded)
            {
                var target = transform.position; target.y = Mathf.Clamp(_targetPosition.y, camMinHeight, camMaxHeight);
                target.x = _targetPosition.x; target.z = _targetPosition.z;
                transform.position = Vector3.SmoothDamp(transform.position, target, ref _velocity, moveSmoothTime, Mathf.Infinity, Time.unscaledDeltaTime);
                if (_camera != null && _camera.orthographic)
                    _camera.orthographicSize = Mathf.SmoothDamp(_camera.orthographicSize, _targetOrthoSize, ref _orthoVelocity, moveSmoothTime, Mathf.Infinity, Time.unscaledDeltaTime);
                if ((transform.position - target).sqrMagnitude < .0025f) _wheelGliding = false;
            }
            return;
        }
        _wheelGliding = false;

        if (lockRotationEveryFrame) LockIsometric();

        if(!RtsGestureController.BlocksCamera||Touch.activeTouches.Count>1)HandleTouch();
        HandleEditorInput();
        StepInertia();
        if(IsFollowingMember)MoveFocus(CrewTrackingSystem.WorldPosition(_followedMember));
        else if (_followSelection && TryGetSelectionCentroid(out var followed)) MoveFocus(followed);
        // Keep the preferred camera low, then lift only while a building blocks
        // the line between the tactical focus and the camera.
        Vector3 desired = _targetPosition;
        desired.y = Mathf.Clamp(desired.y, camMinHeight, camMaxHeight);
        float preferredHeight = desired.y;
        if (!RtsBuildingVisibility.Instance) desired = SafeCityPosition(transform.position, desired);
        desired.y = Mathf.Clamp(desired.y, camMinHeight, camMaxHeight);
        LastCollisionLift = Mathf.Max(0f, desired.y - preferredHeight);
        transform.position = Vector3.SmoothDamp(transform.position, desired, ref _velocity, _smoothTime);

        if (_camera != null && _camera.orthographic)
            _camera.orthographicSize = Mathf.SmoothDamp(
                _camera.orthographicSize, _targetOrthoSize, ref _orthoVelocity, _smoothTime);

        // After a recenter finishes gliding, return to normal smooth time.
        if (_smoothTime > moveSmoothTime && _velocity.sqrMagnitude < 0.01f)
            _smoothTime = moveSmoothTime;
    }

    private bool _uiGesture; // finger started on HUD — don't pan/zoom

    // ── Touch ────────────────────────────────────────────────────────────
    private void HandleTouch()
    {
        var touches = Touch.activeTouches;
        int count = touches.Count;

        // Track gesture start for tap vs drag.
        if (count == 1)
        {
            var t = touches[0];
            if (t.phase == TouchPhase.Began)
            {
                _fingerDownCount = 1;
                _movedThisGesture = false;
                _gestureStartPos = t.screenPosition;
                _uiGesture = IsPointerOverUI(t.screenPosition);
            }
            else if (_uiGesture)
            {
                // Let ScrollRect / buttons own this finger.
                if (t.phase == TouchPhase.Ended || t.phase == TouchPhase.Canceled)
                {
                    _fingerDownCount = 0;
                    _uiGesture = false;
                }
                return;
            }
            else if (t.phase == TouchPhase.Moved)
            {
                if (Vector2.Distance(t.screenPosition, _gestureStartPos) > TouchDp.Px(TouchDp.TapSlopDp))
                    _movedThisGesture = true;

                if (_movedThisGesture)
                {
                    Vector2 curr = t.screenPosition;
                    Vector2 prev = t.screenPosition - t.delta;
                    DragPan(prev, curr);
                    TrackInertia();
                }
            }
            else if (t.phase == TouchPhase.Ended || t.phase == TouchPhase.Canceled)
            {
                // World taps belong to selection/orders. Only squad UI or the
                // explicit center button should recenter the RTS camera.
                if (!_movedThisGesture || t.phase == TouchPhase.Canceled || Time.unscaledTime - _lastMoveTime > 0.08f) _inertia = Vector3.zero;
                _fingerDownCount = 0;
                _uiGesture = false;
            }
        }
        else if (count == 2)
        {
            if (_uiGesture) return;
            _movedThisGesture = true; // pinch cancels tap
            var t1 = touches[0];
            var t2 = touches[1];
            if(IsPointerOverUI(t1.screenPosition)||IsPointerOverUI(t2.screenPosition)){_uiGesture=true;return;}
            _inertia = Vector3.zero;
            Vector2 p1 = t1.screenPosition - t1.delta, p2 = t2.screenPosition - t2.delta;
            float prevDist = Vector2.Distance(p1, p2);
            float currDist = Vector2.Distance(t1.screenPosition, t2.screenPosition);
            // Pinch in dp (2.6 px/dp = the density this speed was tuned on), so phone and tablet feel the same.
            float deltaDist = (currDist - prevDist) / TouchDp.PixelsPerDp * 2.6f;
            if (Mathf.Abs(deltaDist) > 0.01f)
                Zoom(deltaDist * pinchZoomSpeed * (HooliganManager.UserSettings.InvertPinch ? -1f : 1f));
            // Two-finger pan: the midpoint drags the world (clamped like one-finger pan).
            Vector2 midPrev = (p1 + p2) * 0.5f, midCurr = (t1.screenPosition + t2.screenPosition) * 0.5f;
            if ((midCurr - midPrev).sqrMagnitude > 0.25f) DragPan(midPrev, midCurr);
        }
    }

    private void TryDoubleTap(Vector2 pos)
    {
        float now = Time.unscaledTime;
        if (now - _lastTapTime <= doubleTapWindow &&
            Vector2.Distance(pos, _lastTapPos) <= TouchDp.Px(TouchDp.TapSlopDp) * 2.5f)
        {
            _lastTapTime = -10f;
            // Google Maps style: glide to player.
            _smoothTime = recenterSmoothTime;
            CenterOnSelection();
            AgentSelectionManager.NotifyDoubleTapConsumed();
        }
        else
        {
            _lastTapTime = now;
            _lastTapPos = pos;
        }
    }

    private void HandleEditorInput()
    {
#if UNITY_EDITOR || UNITY_STANDALONE || UNITY_WEBGL
        var keyboard = Keyboard.current;
        if (keyboard != null && !HooliganManager.UIKit.Wp15.Wp15Ftue.Locked)
        {
            Vector3 move = Vector3.zero;
            if (keyboard.wKey.isPressed) move += Vector3.forward;
            if (keyboard.sKey.isPressed) move += Vector3.back;
            if (keyboard.aKey.isPressed) move += Vector3.left;
            if (keyboard.dKey.isPressed) move += Vector3.right;
            if (move != Vector3.zero)
            {
                Vector3 fwd = transform.forward; fwd.y = 0; fwd.Normalize();
                Vector3 right = transform.right; right.y = 0; right.Normalize();
                PanBy((right * move.x + fwd * move.z) * keyboardPanSpeed * Time.deltaTime * ZoomFactor());
            }
            if (keyboard.upArrowKey.isPressed) Zoom(ZoomStep(1f, 0.35f) * Time.deltaTime);
            if (keyboard.downArrowKey.isPressed) Zoom(-ZoomStep(1f, 0.35f) * Time.deltaTime);
            if (keyboard.spaceKey.wasPressedThisFrame)
            {
                _smoothTime = recenterSmoothTime;
                CenterOnSelection();
            }
            if (keyboard.qKey.wasPressedThisFrame) RotateCamera(-45f);
            if (keyboard.eKey.wasPressedThisFrame) RotateCamera(45f);
        }

        var mouse = Mouse.current;
        if (mouse != null)
        {
            var position = mouse.position.ReadValue();
            if (mouse.leftButton.wasPressedThisFrame)
            {
                _mouseGesture = !RtsGestureController.BlocksCamera&&!IsPointerOverUI(position);
                _mouseDragged = false;
                _mouseStart = position;
            }
            if (_mouseGesture && mouse.leftButton.isPressed)
            {
                _mouseDragged |= Vector2.Distance(position, _mouseStart) > TouchDp.Px(TouchDp.TapSlopDp);
                if (_mouseDragged) DragPan(position - mouse.delta.ReadValue(), position);
            }
            if (mouse.leftButton.wasReleasedThisFrame)
            {
                _mouseGesture = false;
            }
            // Mouse wheel zoom is handled in HandleWheel (before the world-input gate).
            if (IsPointerOverUI(position)) return;

            // Editor: middle-mouse / right-mouse drag pan
            if (mouse.rightButton.isPressed || mouse.middleButton.isPressed)
            {
                Vector2 delta = mouse.delta.ReadValue();
                if (delta.sqrMagnitude > 0.01f)
                {
                    Vector2 curr = mouse.position.ReadValue();
                    DragPan(curr - delta, curr);
                }
            }

        }
#endif
    }

    private void DragPan(Vector2 prevScreen, Vector2 currScreen)
    {
        if (!GroundPointUnderScreen(prevScreen, out Vector3 worldPrev)) return;
        if (!GroundPointUnderScreen(currScreen, out Vector3 worldCurr)) return;

        Vector3 delta = (worldPrev - worldCurr) * dragPanSpeed * HooliganManager.UserSettings.PanSensitivity;
        if (invertDrag) delta = -delta;
        delta.y = 0f;
        _lastDragDelta = delta;
        PanBy(delta);
    }

    // One-finger drag inertia: the release velocity glides out and decays. A new touch stops it at once.
    private Vector3 _lastDragDelta, _inertia; private float _lastMoveTime;
    private const float InertiaDecay = 4.5f, InertiaMaxSpeed = 120f, InertiaMinSpeed = 0.6f;
    private void TrackInertia()
    {
        float dt = Mathf.Max(Time.unscaledDeltaTime, 1e-4f);
        var v = Vector3.ClampMagnitude(_lastDragDelta / dt, InertiaMaxSpeed);
        _inertia = Vector3.Lerp(_inertia, v, 0.5f); _lastMoveTime = Time.unscaledTime;
        _lastDragDelta = Vector3.zero;
    }
    private void StepInertia()
    {
        if (Touch.activeTouches.Count > 0 || _inertia.sqrMagnitude < InertiaMinSpeed * InertiaMinSpeed) { if (Touch.activeTouches.Count > 0) _inertia = Vector3.zero; return; }
        float dt = Time.unscaledDeltaTime;
        PanBy(_inertia * dt);
        _inertia *= Mathf.Exp(-InertiaDecay * dt);
    }

    /// <summary>The pan every input path ends in (touch drag, mouse drag, keyboard, inertia): world delta, clamped to the pan bounds. Public so the stream playtest drags through the real path.</summary>
    public void PanWorld(Vector3 worldDelta) => PanBy(worldDelta);

    private void PanBy(Vector3 worldDelta)
    {
        ClearFollow();
        _targetPosition += worldDelta;
        ClampXZ();
    }

    private void ClampXZ()
    {
        _targetPosition.x = Mathf.Clamp(_targetPosition.x, panMinX, panMaxX);
        _targetPosition.z = Mathf.Clamp(_targetPosition.z, panMinZ, panMaxZ);
    }

    private void Zoom(float amount)
    {
        if (_camera != null && _camera.orthographic)
        {
            _targetOrthoSize = Mathf.Clamp(_targetOrthoSize - amount, orthoMin, orthoMax);
            return;
        }

        Vector3 focusBefore = FocusFromTarget();
        _targetPosition.y = Mathf.Clamp(_targetPosition.y - amount, camMinHeight, camMaxHeight);
        Vector3 focusAfter = FocusFromTarget();
        Vector3 shift = focusBefore - focusAfter;
        shift.y = 0f;
        _targetPosition += shift;
        ClampXZ();
    }

    /// <summary>
    /// One zoom step. The city camera spans 18-180 m of height, so a fixed step (4.8 m) was
    /// ~4% at play height and read as "the wheel does nothing". Perspective steps scale with
    /// the current height (never below the authored fixed step); ortho keeps the fixed step.
    /// </summary>
    private float ZoomStep(float fixedScale, float heightFraction)
    {
        float fixedStep = scrollZoomSpeed * fixedScale;
        if (_camera != null && _camera.orthographic) return fixedStep;
        return Mathf.Max(fixedStep, _targetPosition.y * heightFraction);
    }

    public void ZoomIn()
    {
        Zoom(ZoomStep(0.9f, 0.2f));
    }

    public void ZoomOut()
    {
        Zoom(-ZoomStep(0.9f, 0.2f));
    }

    public void RotateCamera(float degrees = 45f)
    {
        if (Mathf.Approximately(degrees, 0f)) return;

        ClearFollow();
        Vector3 focus = FocusFromTarget();
        float height = Mathf.Clamp(_targetPosition.y - groundY, camMinHeight, camMaxHeight);

        isometricEuler.y = Mathf.Repeat(isometricEuler.y + degrees, 360f);
        transform.rotation = Quaternion.Euler(isometricEuler);

        float distance = height / Mathf.Max(0.05f, -transform.forward.y);
        _targetPosition = focus - transform.forward * distance;
        _targetPosition.y = groundY + height;
        _velocity = Vector3.zero;
        ClampXZ();

        PlayerPrefs.SetFloat("CityCameraYaw", isometricEuler.y);
    }

    private float ZoomFactor()
    {
        float denom = Mathf.Max(0.001f, camMinHeight);
        return Mathf.Clamp(_targetPosition.y / denom, 1f, 3.5f);
    }

    public void FocusOn(Vector3 worldPoint)
    {
        ClearFollow();
        _smoothTime = recenterSmoothTime;
        MoveFocus(worldPoint);
    }

    // Only the explicitly requested first-run lesson owns this camera jump.
    // Ordinary objectives, news and incidents continue to leave the camera alone.
    public void TutorialFocus(Vector3 worldPoint)
    {
        ClearFollow();MoveFocus(worldPoint);_velocity=Vector3.zero;
        transform.position=_targetPosition;
    }
    public void TutorialFrame(Bounds bounds)
    {
        ClearFollow();
        var ext=bounds.extents;
        float width=Vector3.Dot(new Vector3(Mathf.Abs(transform.right.x),Mathf.Abs(transform.right.y),Mathf.Abs(transform.right.z)),ext);
        float height=Vector3.Dot(new Vector3(Mathf.Abs(transform.up.x),Mathf.Abs(transform.up.y),Mathf.Abs(transform.up.z)),ext);
        float depth=Vector3.Dot(new Vector3(Mathf.Abs(transform.forward.x),Mathf.Abs(transform.forward.y),Mathf.Abs(transform.forward.z)),ext);
        float tangent=Mathf.Tan(_camera.fieldOfView*.5f*Mathf.Deg2Rad);
        float distance=Mathf.Max(width/(tangent*_camera.aspect*.72f),height/(tangent*.62f))+depth;
        float lift=Mathf.Clamp(distance*-transform.forward.y,camMinHeight,camMaxHeight);
        _targetPosition=bounds.center-transform.forward*(lift/Mathf.Max(.1f,-transform.forward.y));
        _velocity=Vector3.zero;ClampXZ();transform.position=_targetPosition;
    }
    // Only the tutorial's exclusive gesture surface calls these while time is paused.
    // They use the normal camera bounds and projection, with no world order path.
    public float TutorialZoomValue=>_camera&&_camera.orthographic?_camera.orthographicSize:transform.position.y;
    public void TutorialPan(Vector2 from,Vector2 to)
    {DragPan(from,to);_velocity=Vector3.zero;transform.position=_targetPosition;}
    public void TutorialZoom(float amount)
    {
        Zoom(amount);_velocity=Vector3.zero;transform.position=_targetPosition;
        if(_camera&&_camera.orthographic)_camera.orthographicSize=_targetOrthoSize;
    }

    /// <summary>25 Dec tutorial director: eased shot of a ground point from <paramref name="viewDistance"/> metres (0 = keep the zoom).
    /// Safe to call every frame (follow) or once (cut to the next target).</summary>
    public void TutorialShot(Vector3 worldPoint, float viewDistance)
    {
        ClearFollow(); _inertia = Vector3.zero; _smoothTime = .35f;
        if (viewDistance > 0f)
        {
            float y = Mathf.Clamp(groundY + viewDistance * -transform.forward.y, camMinHeight, camMaxHeight);
            var focus = FocusFromTarget(); float lift = (y - groundY) / Mathf.Max(.1f, -transform.forward.y);
            _targetPosition = focus - transform.forward * lift; _targetPosition.y = y;
        }
        MoveFocus(worldPoint);
    }

    private void MoveFocus(Vector3 worldPoint)
    {
        Vector3 currentFocus = FocusFromTarget();
        Vector3 shift = worldPoint - currentFocus;
        shift.y = 0f;
        _targetPosition += shift;
        ClampXZ();
    }

    public void CenterOnSelection()
    {
        if(!TryGetSelectionCentroid(out var centroid))return;
        var selection=AgentSelectionManager.instance?.SelectedAgents;
        AgentController first=null;bool spread=false;
        if(selection!=null)foreach(var member in selection)
        {
            if(!member||!member.IsAlive)continue;if(!first)first=member;
            var delta=CrewTrackingSystem.WorldPosition(member)-centroid;delta.y=0;if(delta.sqrMagnitude>45f*45f)spread=true;
        }
        if(spread)
        {
            var picked=AgentSelectionManager.LastPicked;
            bool selected=false;if(selection!=null)foreach(var member in selection)if(member==picked){selected=true;break;}
            CrewTrackingSystem.TrackMember(selected&&picked&&picked.IsAlive?picked:first);return;
        }
        FocusOn(centroid);_followSelection=true;
    }

    public void FollowSelection() { _followedMember=null;_followSelection = true; }
    public void FollowMember(AgentController member)
    {
        if(!member||!member.IsAlive)return;
        _followSelection=false;_followedMember=member;_smoothTime=recenterSmoothTime;
        MoveFocus(CrewTrackingSystem.WorldPosition(member));
    }
    public void ClearFollow(){_followSelection=false;_followedMember=null;}

    private bool TryGetSelectionCentroid(out Vector3 centroid)
    {
        centroid = Vector3.zero;
        int count = 0;

        var sel = AgentSelectionManager.instance != null ? AgentSelectionManager.instance.SelectedAgents : null;
        if (sel != null)
        {
            foreach (var a in sel)
                if (a != null && a.IsAlive) { centroid += CrewTrackingSystem.WorldPosition(a); count++; }
        }

        if (count == 0 && BattleManager.instance != null)
        {
            foreach (var a in BattleManager.instance.PlayerAgents)
                if (a != null && a.IsAlive) { centroid += CrewTrackingSystem.WorldPosition(a); count++; }
        }

        if (count == 0) return false;
        centroid /= count;
        return true;
    }

    private bool GroundPointUnderScreen(Vector2 screenPos, out Vector3 point)
    {
        point = Vector3.zero;
        if (_camera == null) return false;
        Ray ray = _camera.ScreenPointToRay(screenPos);
        Plane plane = new Plane(Vector3.up, new Vector3(0f, groundY, 0f));
        if (plane.Raycast(ray, out float enter))
        {
            point = ray.GetPoint(enter);
            return true;
        }
        return false;
    }

    private Vector3 FocusFromTarget()
    {
        Ray ray = new Ray(_targetPosition, transform.forward);
        Plane plane = new Plane(Vector3.up, new Vector3(0f, groundY, 0f));
        if (plane.Raycast(ray, out float enter))
            return ray.GetPoint(enter);
        return new Vector3(_targetPosition.x, groundY, _targetPosition.z);
    }

    public void ForceHeight(float y)
    {
        y = Mathf.Clamp(y, camMinHeight, camMaxHeight);
        _targetPosition = transform.position;
        _targetPosition.y = y;
        transform.position = _targetPosition;
        _velocity = Vector3.zero;
    }

    public void ConfigureCity(float fov, float height, float pitch)
    {
        ConfigureCity(fov, height, pitch, isometricEuler.y);
    }

    public void ConfigureCity(float fov, float height, float pitch, float yaw)
    {
        Vector3 focus=FocusFromTarget();
        isometricEuler.x=Mathf.Clamp(pitch,38,85);
        isometricEuler.y=Mathf.Repeat(yaw,360);
        _camera.fieldOfView=Mathf.Clamp(fov,40,85);
        transform.rotation=Quaternion.Euler(isometricEuler);
        float h=Mathf.Clamp(height,18,180);
        _targetPosition=focus-transform.forward*(h/Mathf.Max(.1f,transform.forward.y*-1));
        _velocity=Vector3.zero;
        PlayerPrefs.SetFloat("CityCameraFov",_camera.fieldOfView);
        PlayerPrefs.SetFloat("CityCameraHeight",h);
        PlayerPrefs.SetFloat("CityCameraPitch",isometricEuler.x);
        PlayerPrefs.SetFloat("CityCameraYaw",isometricEuler.y);
    }

    public static Vector3 SafeCityPosition(Vector3 start,Vector3 position)
    {
        // Check the camera body's real movement volume, not the entire sightline
        // to the ground focus (which would make every distant tower lift the view).
        float required=position.y;
        Vector3 delta=position-start;
        if(delta.sqrMagnitude>.01f)
        {
            foreach(var hit in Physics.SphereCastAll(start,1.2f,delta.normalized,delta.magnitude,~0,QueryTriggerInteraction.Ignore))
            {
                if(!IsCameraObstacle(hit.collider)) continue;
                required=Mathf.Max(required,hit.collider.bounds.max.y+3.5f);
            }
        }
        foreach(var collider in Physics.OverlapSphere(position,1.25f,~0,QueryTriggerInteraction.Ignore))
            if(IsCameraObstacle(collider))required=Mathf.Max(required,collider.bounds.max.y+3.5f);
        position.y=Mathf.Min(required,500f);
        return position;
    }

    static bool IsCameraObstacle(Collider collider)
    {
        if (!collider || collider.isTrigger || collider.bounds.size.y < 4f) return false;
        if (collider.GetComponentInParent<AgentController>() || collider.GetComponentInParent<EnemyController>() ||
            collider.GetComponentInParent<PedestrianController>()) return false;
        string n = collider.name.ToLowerInvariant();
        if (n.Contains("ground") || n.Contains("road") || n.Contains("sidewalk") || n.Contains("pavement")) return false;
        return collider.transform.root.name == "Demonstration" || n.Contains("building") || n.Contains("house") ||
               n.Contains("roof") || n.Contains("wall") || n.Contains("structure") || n.Contains("bridge");
    }

    public void ForceOrthoSize(float size)
    {
        _targetOrthoSize = Mathf.Clamp(size, orthoMin, orthoMax);
        if (_camera != null && _camera.orthographic)
            _camera.orthographicSize = _targetOrthoSize;
        _orthoVelocity = 0f;
    }

    private void HideAllJoysticks()
    {
        if (joystickVisualRoot != null) joystickVisualRoot.SetActive(false);
        if (joystick == null) joystick = FindObjectOfType<OnScreenStick>(true);
        if (joystick != null)
        {
            Transform root = joystick.transform;
            if (root.parent != null) root = root.parent;
            root.gameObject.SetActive(false);
        }
        foreach (var t in FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (t == null) continue;
            string n = t.name.ToLowerInvariant();
            if (n.Contains("joystick") || n == "dpad" || n.Contains("onscreenstick"))
                t.gameObject.SetActive(false);
        }
    }

    private static bool IsPointerOverUI(Vector2 screenPos)
    {
        if (HooliganManager.UIKit.Wp15.Wp15Ftue.Locked) return true;   // the lesson holds the camera
        var es = UnityEngine.EventSystems.EventSystem.current;
        if (es == null) return false;
        var eventData = new UnityEngine.EventSystems.PointerEventData(es) { position = screenPos };
        var results = new System.Collections.Generic.List<UnityEngine.EventSystems.RaycastResult>();
        es.RaycastAll(eventData, results);
        return results.Count > 0;
    }

    /// <summary>Diagnostics for fixtures: why the wheel would or would not zoom at this screen point.</summary>
    public static string DescribeWheelGate(Vector2 screenPos)
    {
        var parts = new System.Collections.Generic.List<string>
        {
            "mouse=" + (Mouse.current != null), "expanded=" + LiveMiniMap.IsExpanded, "modal=" + HudModalFocus.CentreModalOpen,
            "scroll=" + (Mouse.current != null ? Mouse.current.scroll.ReadValue().y.ToString("0.0") : "-"),
            "uiTakesWheel=" + IsPointerOverScrollableUI(screenPos)
        };
        var es = UnityEngine.EventSystems.EventSystem.current;
        if (es != null)
        {
            var results = new System.Collections.Generic.List<UnityEngine.EventSystems.RaycastResult>();
            es.RaycastAll(new UnityEngine.EventSystems.PointerEventData(es) { position = screenPos }, results);
            foreach (var hit in results)
                if (hit.gameObject)
                    parts.Add(hit.gameObject.name + (hit.gameObject.GetComponentInParent<UnityEngine.UI.ScrollRect>() ? "[scroll]" : "") +
                              (hit.gameObject.GetComponentInParent<UnityEngine.UI.Selectable>() ? "[control]" : ""));
        }
        return string.Join(" ", parts);
    }

    static readonly System.Collections.Generic.List<UnityEngine.EventSystems.RaycastResult> wheelHits =
        new System.Collections.Generic.List<UnityEngine.EventSystems.RaycastResult>();

    /// <summary>
    /// True only when the UI element that would itself receive this wheel event (the topmost hit's scroll
    /// handler, as uGUI delivers it) uses it: a list whose content actually overflows, a slider/scrollbar, or a
    /// view with its own wheel zoom (expanded map, tutorial spotlight). Plain buttons, labels and panels never
    /// take the wheel, so they no longer stop the city zoom.
    /// </summary>
    private static bool IsPointerOverScrollableUI(Vector2 screenPos)
    {
        var es = UnityEngine.EventSystems.EventSystem.current;
        if (es == null) return false;
        wheelHits.Clear();
        es.RaycastAll(new UnityEngine.EventSystems.PointerEventData(es) { position = screenPos }, wheelHits);
        if (wheelHits.Count == 0 || !wheelHits[0].gameObject) return false;
        var top = wheelHits[0].gameObject;
        wheelHits.Clear();
        if (top.GetComponentInParent<UnityEngine.UI.Slider>() || top.GetComponentInParent<UnityEngine.UI.Scrollbar>()) return true;
        var handler = UnityEngine.EventSystems.ExecuteEvents.GetEventHandler<UnityEngine.EventSystems.IScrollHandler>(top);
        if (!handler) return false;
        var list = handler.GetComponent<UnityEngine.UI.ScrollRect>();
        return !list || ListOverflows(list);
    }

    static bool ListOverflows(UnityEngine.UI.ScrollRect list)
    {
        if (!list.content) return false;
        var view = list.viewport ? list.viewport : (RectTransform)list.transform;
        Rect c = list.content.rect, v = view.rect;
        return (list.vertical && c.height > v.height + 1f) || (list.horizontal && c.width > v.width + 1f);
    }
}
