using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace HooliganManager.NewCity
{
    /// <summary>
    /// Reference RTS camera (City_Layout_Design.md section 6): fixed yaw, fixed vertical FOV, pitch that
    /// tilts slightly with zoom, distance to a ground focus point. One-finger drag or mouse drag pans
    /// (the ground point under the finger stays under the finger), pinch or wheel zooms, and the focus
    /// is clamped to the loaded area's camera rect. Taps shorter than the drag threshold are left to
    /// gameplay input. Gestures that start on UI are ignored.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CityCameraRig : MonoBehaviour
    {
        [Header("Reference framing")]
        [SerializeField] float yaw = 45f;
        [SerializeField] float verticalFov = Design.Fov;
        [SerializeField] float defaultDistance = Design.Default;
        [SerializeField] float minDistance = Design.Min;
        [SerializeField] float maxDistance = Design.Max;
        [Tooltip("Pitch at min / default / max distance (degrees down from horizontal).")]
        [SerializeField] Vector3 pitchNearDefaultFar = new Vector3(46f, 40f, 38f);

        /// <summary>WP9b reframe to police_ref_1/3 (Camera_Match.md, 15 Dec): lower oblique pitch, slightly narrower
        /// FOV, further out so the default frame covers the stadium plus the blocks round it. Awake applies these
        /// over the values serialised in the persistent scene, so this is the one source.</summary>
        public static class Design
        {
            // 19 Dec camera match to police_ref_1/3 (Camera_Match.md): lower pitch + wider lens = more perspective, the street grid
            // running diagonally into the distance; 76 m keeps characters ~50 px. Max is a ceiling: each area lowers it so the
            // frame never shows past its ground + backdrop ring (MaxFor).
            // 20 Dec developer: zoom-out cut again so about half as much city is on screen at once (ground area ~ distance^2:
            // 90 -> 60 m max is 44% of the old area; default 76 -> 54 m). Mobile draw calls, triangles and memory.
            // 25 Dec developer (asked twice): characters bigger, the default view starts closer (54 -> 38 m) and zooms in to 16 m.
            public const float Yaw = 45f, Fov = 40f, Default = 38f, Min = 16f, Max = 60f;
            public static readonly Vector3 Pitch = new Vector3(44f, 37f, 35f);
        }

        [Header("Input feel")]
        [SerializeField] float dragThresholdPixels = 12f;
        [SerializeField] float wheelZoomPerNotch = .07f;
        [SerializeField] float zoomSmoothTime = .32f;   // 19 Dec: eased, a pinch no longer jumps min-max in ~2 s
        [SerializeField] float zoomMaxSpeed = 26f;      // m/s ceiling on the eased zoom
        [SerializeField] float pinchResponse = .6f;     // pinch factor exponent (<1 = gentler)
        [SerializeField] float inertiaDamping = 7f;
        [SerializeField] float focusGlideSeconds = .45f;

        [SerializeField] Camera cam;

        public static CityCameraRig Instance { get; private set; }
        public bool InputEnabled { get; set; } = true;
        public Camera Camera => cam;
        public Vector3 Focus => focus;
        public float Distance => distance;
        public float TargetDistance => targetDistance;
        public float Yaw => yaw;
        public float VerticalFov => verticalFov;
        public float DefaultDistance => defaultDistance;
        public float MinDistance => minDistance;
        public float MaxDistance => maxDistance;
        public Vector3 PitchCurve => pitchNearDefaultFar;
        public float Pitch => PitchFor(distance);
        public Rect Bounds => bounds;
        public bool IsDragging => dragging;
        /// <summary>Last gesture state read (for automated input checks).</summary>
        public string DebugGesture { get; private set; } = "";
        /// <summary>Set by automated checks only; builds DebugGesture each frame.</summary>
        public static bool Diagnostics;
        public int InputFrames { get; private set; }
        /// <summary>Raised after the pose changes (focus, zoom).</summary>
        public event Action Moved;

        Vector3 focus;
        float distance, targetDistance, zoomVelocity;
        Rect bounds = new Rect(-1000, -1000, 2000, 2000);
        Vector3 inertia;
        // gesture state
        bool pressed, dragging, blockedByUi;
        Vector2 pressStart, lastPointer;
        float lastPinch;
        int lastTouchCount;
        // glide
        Vector3 glideFrom, glideTo; float glideT = 1;

        public void Configure(Camera camera) { cam = camera; }

        /// <summary>Editor tuning: write the reference values (Camera_Match.md).</summary>
        public void SetReference(float yawDeg, float fov, float dDefault, float dMin, float dMax, Vector3 pitchCurve)
        {
            yaw = yawDeg; verticalFov = fov; defaultDistance = dDefault; minDistance = dMin; maxDistance = dMax; pitchNearDefaultFar = pitchCurve;
            distance = targetDistance = Mathf.Clamp(distance <= 0 ? dDefault : distance, dMin, dMax);
            ApplyPose();
        }

        void Awake()
        {
            Instance = this;
            yaw = Design.Yaw; verticalFov = Design.Fov; defaultDistance = Design.Default; minDistance = Design.Min;
            maxDistance = Design.Max; pitchNearDefaultFar = Design.Pitch;
            if (!cam) cam = GetComponentInChildren<Camera>();
            distance = targetDistance = defaultDistance;
            focus = transform.position; focus.y = 0;
            ApplyPose();
        }

        void OnDestroy() { if (Instance == this) Instance = null; }

        public float PitchFor(float d)
        {
            if (d <= defaultDistance)
                return Mathf.Lerp(pitchNearDefaultFar.x, pitchNearDefaultFar.y, Mathf.InverseLerp(minDistance, defaultDistance, d));
            return Mathf.Lerp(pitchNearDefaultFar.y, pitchNearDefaultFar.z, Mathf.InverseLerp(defaultDistance, maxDistance, d));
        }

        /// <summary>Camera position and rotation for a focus point and distance (used by captures too).</summary>
        public void PoseFor(Vector3 focusPoint, float dist, out Vector3 position, out Quaternion rotation)
        {
            rotation = Quaternion.Euler(PitchFor(dist), yaw, 0);
            position = focusPoint - rotation * Vector3.forward * dist;
        }

        public void SetBounds(Rect cameraRect)
        {
            bounds = cameraRect;
            focus = Clamp(focus);
            ApplyPose();
        }

        public void FocusOn(Vector3 point, bool instant = false)
        {
            point.y = 0; inertia = Vector3.zero;
            if (instant) { glideT = 1; focus = Clamp(point); ApplyPose(); return; }
            glideFrom = focus; glideTo = Clamp(point); glideT = 0;
        }

        Vector3 followVelocity;
        /// <summary>25 Dec tutorial director: called every frame, eases the focus after a moving point (no restarted glide = no jerks).</summary>
        public void FollowTo(Vector3 point, float smooth = .35f)
        {
            point.y = 0; glideT = 1; inertia = Vector3.zero;
            focus = Vector3.SmoothDamp(focus, Clamp(point), ref followVelocity, smooth, Mathf.Infinity, Time.unscaledDeltaTime);
        }

        public void ResetZoom() { SetDistance(defaultDistance, true); }

        public void SetDistance(float d, bool instant = false)
        {
            targetDistance = Mathf.Clamp(d, minDistance, MaxZoom);
            if (instant) { distance = targetDistance; zoomVelocity = 0; ApplyPose(); }
        }

        // ---------------------------------------------------------------- 19 Dec: view bounds (frustum footprint stays inside)

        Rect view; bool hasView; float fitMax = float.MaxValue, fitAspect = -1;
        /// <summary>Largest zoom-out for this area: the frame's ground footprint fits the area ground + backdrop ring.</summary>
        public float MaxZoom => Mathf.Min(maxDistance, fitMax);
        public Rect ViewBounds => view;

        /// <summary>World rect the whole frame must stay inside (area ground plus its backdrop ring).</summary>
        public void SetViewBounds(Rect world)
        {
            view = world; hasView = true; fitAspect = -1;
            RefitZoom();
            focus = Clamp(focus);
            ApplyPose();
        }

        /// <summary>Ground footprint of the frame relative to the focus (x/z offsets) at a distance.</summary>
        public Rect Footprint(float d)
        {
            float aspect = cam ? cam.aspect : 16f / 9f;
            var rot = Quaternion.Euler(PitchFor(d), yaw, 0);
            var pos = -(rot * Vector3.forward) * d;
            float th = Mathf.Tan(verticalFov * .5f * Mathf.Deg2Rad), tw = th * aspect;
            float x0 = float.MaxValue, x1 = float.MinValue, z0 = float.MaxValue, z1 = float.MinValue;
            for (int i = 0; i < 4; i++)
            {
                var dir = rot * new Vector3((i & 1) == 0 ? -tw : tw, (i & 2) == 0 ? -th : th, 1f);
                float t = dir.y < -1e-3f ? -pos.y / dir.y : 2000f;   // a ray at or above the horizon: treat as very far
                var g = pos + dir * Mathf.Min(t, 2000f);
                x0 = Mathf.Min(x0, g.x); x1 = Mathf.Max(x1, g.x); z0 = Mathf.Min(z0, g.z); z1 = Mathf.Max(z1, g.z);
            }
            return Rect.MinMaxRect(x0, z0, x1, z1);
        }

        void RefitZoom()
        {
            if (!hasView) { fitMax = float.MaxValue; return; }
            fitAspect = cam ? cam.aspect : 16f / 9f;
            float lo = minDistance, hi = maxDistance;
            if (Fits(hi)) { fitMax = hi; return; }
            for (int i = 0; i < 24; i++) { float m = (lo + hi) * .5f; if (Fits(m)) lo = m; else hi = m; }
            fitMax = lo;
            bool Fits(float d) { var f = Footprint(d); return f.width <= view.width && f.height <= view.height; }
        }

        public Vector3 Clamp(Vector3 p)
        {
            p.y = 0;
            if (hasView)
            {
                if (cam && !Mathf.Approximately(cam.aspect, fitAspect)) { RefitZoom(); if (targetDistance > MaxZoom) targetDistance = MaxZoom; }
                var f = Footprint(Mathf.Max(distance, 1f));
                float xa = view.xMin - f.xMin, xb = view.xMax - f.xMax, za = view.yMin - f.yMin, zb = view.yMax - f.yMax;
                p.x = xa <= xb ? Mathf.Clamp(p.x, xa, xb) : (xa + xb) * .5f;
                p.z = za <= zb ? Mathf.Clamp(p.z, za, zb) : (za + zb) * .5f;
                return p;
            }
            p.x = Mathf.Clamp(p.x, bounds.xMin, bounds.xMax);
            p.z = Mathf.Clamp(p.z, bounds.yMin, bounds.yMax);
            return p;
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            if (InputEnabled && !HooliganManager.UIKit.Wp15.Wp15Ftue.Locked) ReadInput(dt); else CancelGesture();

            if (glideT < 1)
            {
                glideT = Mathf.Min(1, glideT + dt / Mathf.Max(.01f, focusGlideSeconds));
                focus = Vector3.Lerp(glideFrom, glideTo, Mathf.SmoothStep(0, 1, glideT));
            }
            else if (!dragging && inertia.sqrMagnitude > .0001f)
            {
                focus = Clamp(focus + inertia * dt);
                inertia *= Mathf.Exp(-inertiaDamping * dt);
            }
            if (!Mathf.Approximately(distance, targetDistance))
            {
                distance = Mathf.SmoothDamp(distance, targetDistance, ref zoomVelocity, zoomSmoothTime, zoomMaxSpeed, dt);
                if (Mathf.Abs(distance - targetDistance) < .01f) distance = targetDistance;
            }
        }

        void LateUpdate() => ApplyPose();

        public void ApplyPose()
        {
            if (!cam) return;
            if (hasView && glideT >= 1) focus = Clamp(focus);   // zooming out near an edge eases the focus inwards
            PoseFor(focus, distance, out var pos, out var rot);
            transform.position = focus;
            cam.transform.SetPositionAndRotation(pos, rot);
            cam.fieldOfView = verticalFov;
            Moved?.Invoke();
        }

        // ---------------------------------------------------------------- input

        void ReadInput(float dt)
        {
            InputFrames++;
            var touch = Touchscreen.current;
            int touches = 0;
            Vector2 t0 = default, t1 = default;
            if (touch != null)
            {
                foreach (var t in touch.touches)
                {
                    if (!t.press.isPressed) continue;
                    if (touches == 0) t0 = t.position.ReadValue(); else if (touches == 1) t1 = t.position.ReadValue();
                    touches++;
                }
            }
            if (Diagnostics) DebugGesture = $"touches {touches} last {lastTouchCount} pressed {pressed} drag {dragging} ui {blockedByUi} pinch {lastPinch:0} target {targetDistance:0.0}";
            if (touches > 0) { HandleTouches(touches, t0, t1, dt); return; }
            if (lastTouchCount > 0) { EndGesture(); lastTouchCount = 0; }

            var mouse = Mouse.current;
            if (mouse == null) return;
            float scroll = mouse.scroll.ReadValue().y;
            if (Mathf.Abs(scroll) > .01f && !PointerOverUi(-1))
            {
                float notches = Mathf.Abs(scroll) > 20f ? scroll / 120f : scroll;
                ZoomAround(mouse.position.ReadValue(), Mathf.Pow(1f - wheelZoomPerNotch, notches));
            }
            bool down = mouse.leftButton.isPressed || mouse.middleButton.isPressed || mouse.rightButton.isPressed;
            PointerDrag(down, mouse.position.ReadValue(), -1, dt);
        }

        void HandleTouches(int count, Vector2 a, Vector2 b, float dt)
        {
            if (count >= 2)
            {
                float pinch = Vector2.Distance(a, b);
                Vector2 mid = (a + b) * .5f;
                if (lastTouchCount < 2)
                {
                    // second finger landed: switch from pan to pinch without a jump
                    dragging = true; pressed = true; lastPinch = pinch; lastPointer = mid;
                    blockedByUi = blockedByUi || PointerOverUi(0);
                }
                else if (!blockedByUi)
                {
                    if (pinch > 1f && lastPinch > 1f) ZoomAround(mid, Mathf.Pow(lastPinch / pinch, pinchResponse));
                    PanBetween(lastPointer, mid, dt);
                    lastPinch = pinch; lastPointer = mid;
                }
                lastTouchCount = count;
                return;
            }
            if (lastTouchCount >= 2) { lastPointer = a; lastTouchCount = 1; return; }
            lastTouchCount = 1;
            PointerDrag(true, a, 0, dt);
        }

        void PointerDrag(bool down, Vector2 pointer, int pointerId, float dt)
        {
            if (down && !pressed)
            {
                pressed = true; dragging = false; pressStart = lastPointer = pointer; inertia = Vector3.zero;
                blockedByUi = PointerOverUi(pointerId);
                return;
            }
            if (!down) { if (pressed) EndGesture(); return; }
            if (blockedByUi) return;
            if (!dragging && (pointer - pressStart).sqrMagnitude >= dragThresholdPixels * dragThresholdPixels)
            {
                dragging = true; glideT = 1;
                PanBetween(pressStart, pointer, dt);
                lastPointer = pointer;
                return;
            }
            if (dragging) { PanBetween(lastPointer, pointer, dt); lastPointer = pointer; }
        }

        void EndGesture() { pressed = false; dragging = false; blockedByUi = false; }
        void CancelGesture() { EndGesture(); inertia = Vector3.zero; lastTouchCount = 0; }

        void PanBetween(Vector2 from, Vector2 to, float dt)
        {
            if (!GroundPoint(from, out var a) || !GroundPoint(to, out var b)) return;
            Vector3 delta = a - b; delta.y = 0; HandAt = Time.unscaledTime;
            focus = Clamp(focus + delta);
            if (dt > 0) inertia = Vector3.Lerp(inertia, delta / dt, .5f);
            ApplyPose();
        }

        /// <summary>When the player last moved or zoomed the map by hand: anything that follows the crew waits until the hand is off.</summary>
        public float HandAt { get; private set; } = -99f;

        void ZoomAround(Vector2 pointer, float factor)
        {
            HandAt = Time.unscaledTime;
            glideT = 1;
            float before = targetDistance;
            targetDistance = Mathf.Clamp(targetDistance * factor, minDistance, MaxZoom);
            if (Mathf.Approximately(before, targetDistance)) return;
            // Keep the ground point under the pointer roughly fixed while zooming.
            if (GroundPoint(pointer, out var under))
            {
                float k = 1f - targetDistance / before;
                focus = Clamp(focus + (under - focus) * k * .5f);
            }
        }

        /// <summary>Ground (y = 0) point under a screen position using the current pose.</summary>
        public bool GroundPoint(Vector2 screen, out Vector3 world)
        {
            world = default;
            if (!cam) return false;
            var ray = cam.ScreenPointToRay(screen);
            var ground = new Plane(Vector3.up, Vector3.zero);
            if (!ground.Raycast(ray, out float enter)) return false;
            world = ray.GetPoint(enter);
            return true;
        }

        static bool PointerOverUi(int pointerId)
        {
            // With InputSystemUIInputModule a negative id means "the pointer used last" (mouse or touch).
            var es = EventSystem.current;
            return es && es.IsPointerOverGameObject();
        }
    }
}
