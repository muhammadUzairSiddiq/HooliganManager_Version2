using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.EnhancedTouch;
using UnityEngine.UI;
using Touch = UnityEngine.InputSystem.EnhancedTouch.Touch;

namespace HooliganManager.UIKit.Wp15
{
    /// <summary>
    /// WP15 drop-in for <see cref="TutorialSpotlight"/> (the view of <see cref="GuidedCityTutorial"/>, the Hooligan first-run tutorial).
    /// Same public API, so GuidedCityTutorial only changes its field type and Create() call. Lesson logic, saving, pausing and
    /// target binding stay in GuidedCityTutorial. Visuals: WP15 veil + gold ring + hand + docked coach card with BACK / SKIP PART / NEXT.
    /// Button GameObjects keep the old names (Previous, SkipPart, Continue) so GuidedTutorialPlaytest still finds them.
    /// </summary>
    public sealed class Wp15TutorialSpotlight : MonoBehaviour
    {
        public TutorialGesture Gesture { get; private set; }
        public Action Accepted, Skipped, Previous, Next;
        public Action<Vector2, Vector2> Panned;
        public Action<float> Zoomed;
        public Rect TargetScreenRect { get; private set; }
        public Rect CircleScreenRect { get; private set; }
        public bool Waiting { get; private set; }

        Wp15Coach coach; Wp15GestureSurface hit; int lesson = -1; float pinchDistance;
        string lastHeading, lastText, lastPrimary; Wp15Coach.CardKind lastKind; bool hasCard;

        public static Wp15TutorialSpotlight Create()
        {
            var coach = Wp15Coach.Create("FirstRunTutorialCanvas", 31000);
            var self = coach.gameObject.AddComponent<Wp15TutorialSpotlight>(); self.coach = coach;
            var h = Wp15Ui.Rect("OnlyAllowedTarget", coach.Root); h.anchorMin = h.anchorMax = new Vector2(.5f, .5f);
            self.hit = h.gameObject.AddComponent<Wp15GestureSurface>(); self.hit.owner = self; self.hit.color = new Color(1, 1, 1, .001f);
            h.gameObject.SetActive(false);
            coach.Primary.gameObject.name = "Continue"; coach.Secondary.gameObject.name = "Previous"; coach.SkipStepButton.gameObject.name = "SkipPart";
            coach.SkipStepButton.SetLabel("Skip part");
            coach.PrimaryPressed = () => self.Next?.Invoke();
            coach.SecondaryPressed = () => self.Previous?.Invoke();
            coach.SkipStepPressed = () => self.Skipped?.Invoke();
            coach.Veil(Wp15VeilMode.Block);
            return self;
        }

        public void SetLesson(int step, TutorialGesture gesture)
        {
            if (lesson == step && Gesture == gesture) return;
            lesson = step; Gesture = gesture; coach.Gesture = gesture; pinchDistance = 0; hit.ResetGesture();
            hit.gameObject.SetActive(false); coach.ClearTarget(); coach.UnlockDock(); TargetScreenRect = default; hasCard = false;
        }

        public void Present(string part, string heading, string text, Rect screenRect, bool waiting, bool hasTarget, string caption = "NEXT", bool rectangular = false, bool passThrough = false, bool canContinue = true)
        {
            Waiting = waiting;
            bool visible = hasTarget && screenRect.width > 1;
            bool compact = waiting && !canContinue && !visible;
            bool longWait = compact && text != null && text.StartsWith("Need more time");

            // veil: blocks everything except the target; faint while the player watches the crew walk
            coach.Veil(Wp15VeilMode.Block, waiting ? .18f : .58f, rectangular, passThrough);
            if (visible && !waiting) coach.TargetScreen(screenRect); else coach.ClearTarget();
            coach.SetHand(visible && !waiting);
            TargetScreenRect = visible && !waiting ? screenRect : default;

            // the card is rebuilt only when its content changes (Present runs every frame from GuidedCityTutorial)
            bool result = waiting && !visible && GuidedCityTutorial.Instance && GuidedCityTutorial.Instance.ShowingResult;
            var kind = compact ? Wp15Coach.CardKind.Compact : result ? Wp15Coach.CardKind.Result : visible && !waiting ? Wp15Coach.CardKind.Do : Wp15Coach.CardKind.Read;
            string primary = !hasTarget && !waiting ? caption : "NEXT";
            // compared field by field: no per-frame string building
            if (!hasCard || kind != lastKind || !string.Equals(heading, lastHeading) || !string.Equals(text, lastText) || !string.Equals(primary, lastPrimary))
            {
                hasCard = true; lastKind = kind; lastHeading = heading; lastText = text; lastPrimary = primary;
                coach.Card(kind, part, heading, text, compact ? null : Label(primary), compact ? longWait : true, false, compact ? null : "Back");
            }
            coach.SetPrimaryEnabled(canContinue);
            coach.SetSecondaryEnabled(lesson > 0 && (!waiting || canContinue));

            // exclusive touch proxy over the target (pan/pinch/double-tap lessons and world targets)
            bool proxy = visible && !waiting && !passThrough;
            if (hit.gameObject.activeSelf != proxy) hit.gameObject.SetActive(proxy);
            if (proxy)
            {
                RectTransformUtility.ScreenPointToLocalPointInRectangle(coach.Root, screenRect.center, null, out var c);
                float k = 1f / Mathf.Max(.01f, coach.Canvas.scaleFactor);
                var rt = (RectTransform)hit.transform; rt.anchoredPosition = c;
                rt.sizeDelta = new Vector2(Mathf.Max(96f, screenRect.width * k), Mathf.Max(96f, screenRect.height * k));
            }
            float radius = Mathf.Max(70f * coach.Canvas.scaleFactor, screenRect.size.magnitude * .5f + 16f * coach.Canvas.scaleFactor);
            CircleScreenRect = visible ? new Rect(screenRect.center - Vector2.one * radius, Vector2.one * radius * 2f) : default;
        }

        static string Label(string caption) => string.IsNullOrEmpty(caption) ? "Next" : caption.Length > 1 ? char.ToUpperInvariant(caption[0]) + caption.Substring(1).ToLowerInvariant() : caption;

        public void ClickTarget() { if (!Waiting) Accepted?.Invoke(); }
        public void BlockInteraction() { coach.Veil(Wp15VeilMode.Block, .58f, false, false); hit.gameObject.SetActive(false); TargetScreenRect = default; }
        public void PanTarget(Vector2 previousPosition, Vector2 position) { if (!Waiting && Gesture == TutorialGesture.Pan) Panned?.Invoke(previousPosition, position); }
        public void ZoomTarget(float amount)
        {
            if (Waiting || !hit.gameObject.activeInHierarchy) return;
            if (Gesture == TutorialGesture.PinchOut && amount > 0 || Gesture == TutorialGesture.PinchIn && amount < 0) Zoomed?.Invoke(amount);
        }

        void OnEnable() { if (!EnhancedTouchSupport.enabled) EnhancedTouchSupport.Enable(); }

        void Update()
        {
            if (Gesture != TutorialGesture.PinchIn && Gesture != TutorialGesture.PinchOut) { pinchDistance = 0; return; }
            var touches = Touch.activeTouches;
            if (touches.Count == 2 && TargetScreenRect.Contains(touches[0].screenPosition) && TargetScreenRect.Contains(touches[1].screenPosition))
            {
                float d = Vector2.Distance(touches[0].screenPosition, touches[1].screenPosition);
                if (pinchDistance > 0) ZoomTarget((d - pinchDistance) * .05f);
                pinchDistance = d;
            }
            else pinchDistance = 0;
        }
    }

    /// <summary>Invisible touch proxy over the tutorial target: tap, double tap, pan, scroll-zoom (same rules as TutorialGestureSurface).</summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class Wp15GestureSurface : Image, IPointerClickHandler, IBeginDragHandler, IDragHandler, IEndDragHandler, IScrollHandler
    {
        public Wp15TutorialSpotlight owner; float lastTap = -10; bool dragged;
        public void ResetGesture() { lastTap = -10; dragged = false; }
        public void OnPointerClick(PointerEventData e)
        {
            if (dragged) { dragged = false; return; }
            if (owner.Gesture == TutorialGesture.Tap) owner.ClickTarget();
            else if (owner.Gesture == TutorialGesture.DoubleTap)
            { if (Time.unscaledTime - lastTap <= .35f) { lastTap = -10; owner.ClickTarget(); } else lastTap = Time.unscaledTime; }
        }
        public void OnBeginDrag(PointerEventData e) { dragged = true; }
        public void OnDrag(PointerEventData e) => owner.PanTarget(e.position - e.delta, e.position);
        public void OnEndDrag(PointerEventData e) { }
        public void OnScroll(PointerEventData e) => owner.ZoomTarget(e.scrollDelta.y * .08f);
    }
}
