using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace HooliganManager.UIKit.Wp15
{
    /// <summary>None: no veil. Soft: dim drawn but every tap reaches the game (world taps, real buttons). Block: dim blocks all input except the hole.</summary>
    public enum Wp15VeilMode { None, Soft, Block }

    /// <summary>
    /// WP15 hand-holding layer shared by every tutorial (Hooligan guided tutorial, first-session coach, Police tutorial).
    /// One overlay canvas: dim veil with a hole around the REAL control, gold ring, animated hand, docked coach card.
    /// The tutorial logic stays in its owner; this only draws and reports button presses.
    /// Per frame: target tracking with cached arrays, the veil mesh is rebuilt only when the hole moves by more than 1.5 px.
    /// </summary>
    public sealed class Wp15Coach : MonoBehaviour
    {
        public const float CardWidth = 940, CardRead = 330, CardDo = 190, CardCompact = 104, CardResult = 170;

        public Action PrimaryPressed, SecondaryPressed, SkipStepPressed, SkipAllPressed;
        public TutorialGesture Gesture = TutorialGesture.Tap;

        public Canvas Canvas { get; private set; }
        public RectTransform Root { get; private set; }      // full screen, pivot centre (veil, hand, hole live here)
        public RectTransform Safe { get; private set; }      // card lives here
        public Wp15Button Primary { get; private set; }
        public Wp15Button Secondary { get; private set; }
        public Wp15Button SkipStepButton { get; private set; }
        public Wp15Button SkipAllButton { get; private set; }
        /// <summary>Screen-space rect of the current target (default when none).</summary>
        public Rect TargetScreenRect { get; private set; }
        public bool HasTarget => TargetScreenRect.width > 0;

        TutorialVeil veil; RectTransform hand, hand2, ring, card, tick; Image ringImg;
        TextMeshProUGUI progress, title, body; Image speaker;
        RectTransform trackedUi; Transform trackedWorld; Transform worldAnchor; Vector3 worldOffset; Vector2 worldSize; Rect fixedScreen; bool hasFixed;
        Wp15VeilMode veilMode = Wp15VeilMode.Block; bool rectangular, passThrough = true, veilBuilt; float veilAlpha = .62f;
        Rect lastHole; bool cardTop = true, dockLocked; bool showHand = true;
        static readonly Vector3[] corners = new Vector3[4];

        public static Wp15Coach Create(string name = "WP15 Coach", int sortingOrder = 30000, Transform parent = null)
        {
            var safe = Wp15Ui.CanvasRoot(name, parent, sortingOrder, out var canvas);
            var c = canvas.gameObject.AddComponent<Wp15Coach>();
            c.Canvas = canvas; c.Safe = safe; c.Root = (RectTransform)canvas.transform; c.Build();
            return c;
        }

        void Build()
        {
            var T = Wp15Theme.Current;
            var vrt = Wp15Ui.Rect("Veil", Root); Wp15Ui.Fill(vrt); vrt.SetAsFirstSibling();
            veil = vrt.gameObject.AddComponent<TutorialVeil>(); veil.color = new Color(T.ink0.r, T.ink0.g, T.ink0.b, veilAlpha); veil.raycastTarget = true;

            ring = Wp15Ui.Rect("Ring", Root); ring.anchorMin = ring.anchorMax = ring.pivot = new Vector2(.5f, .5f);
            ringImg = ring.gameObject.AddComponent<Image>(); ringImg.sprite = Wp15Atlas.Get("ring"); ringImg.color = T.reward; ringImg.raycastTarget = false;
            hand = MakeHand("Hand"); hand2 = MakeHand("Hand2");

            card = Wp15Ui.Panel("CoachCard", Safe, Wp15Anchor.Top, 0, 150, CardWidth, CardRead, null, null, true).rectTransform;
            var accent = Wp15Ui.Image("Accent", card, null, T.reward); Wp15Ui.FillWidth(accent.rectTransform, 18, 18, 0, 6);
            progress = Wp15Ui.Text(card, "", Wp15Anchor.TopRight, 30, 22, 300, 36, 24, T.reward, true, TextAlignmentOptions.MidlineRight);
            title = Wp15Ui.Text(card, "", Wp15Anchor.TopLeft, 34, 18, CardWidth - 360, 56, T.h2, T.text, true);
            tick = Wp15Ui.Image("Tick", card, Wp15Anchor.TopLeft, 30, 22, 50, 50, Wp15Atlas.Icon("check"), T.firm).rectTransform;
            body = Wp15Ui.Text(card, "", Wp15Anchor.TopLeft, 34, 84, CardWidth - 68, 130, T.bodySize, T.text);
            speaker = Wp15Ui.Image("Speaker", card, Wp15Anchor.Left, -224, 0, 210, 250, null, Color.white); speaker.preserveAspect = true; speaker.gameObject.SetActive(false);   // FTUE: leader / commander bust beside the card
            body.alignment = TextAlignmentOptions.TopLeft;
            SkipAllButton = Wp15Ui.Button(card, "Skip tutorial", null, Wp15Accent.Steel, Wp15ButtonSize.Small, Wp15Anchor.BottomLeft, 30, 26, 250);
            SkipStepButton = Wp15Ui.Button(card, "Skip step", null, Wp15Accent.Steel, Wp15ButtonSize.Small, Wp15Anchor.Bottom, 0, 26, 230);
            Secondary = Wp15Ui.Button(card, "Back", "back", Wp15Accent.Steel, Wp15ButtonSize.Small, Wp15Anchor.BottomLeft, 30, 26, 200);
            Primary = Wp15Ui.Button(card, "Got it", "check", Wp15Accent.Firm, Wp15ButtonSize.Small, Wp15Anchor.BottomRight, 30, 26, 260);
            Primary.Clicked += () => { Consume(); PrimaryPressed?.Invoke(); };
            Secondary.Clicked += () => { Consume(); SecondaryPressed?.Invoke(); };
            SkipStepButton.Clicked += () => { Consume(); SkipStepPressed?.Invoke(); };
            SkipAllButton.Clicked += () => { Consume(); SkipAllPressed?.Invoke(); };
            Secondary.gameObject.SetActive(false);
            ClearTarget();
        }

        static void Consume() => AgentSelectionManager.ConsumeUiPointer();   // the tap that hits the card must not also order the crew

        RectTransform MakeHand(string name)
        {
            var rt = Wp15Ui.Rect(name, Root); rt.anchorMin = rt.anchorMax = new Vector2(.5f, .5f); rt.pivot = new Vector2(.34f, 1f); rt.sizeDelta = new Vector2(96, 130);
            var g = rt.gameObject.AddComponent<TutorialHand>(); g.raycastTarget = false; g.color = Color.white;
            var o = rt.gameObject.AddComponent<Outline>(); o.effectColor = new Color(0, 0, 0, .9f); o.effectDistance = new Vector2(3, -3);
            rt.gameObject.SetActive(false); return rt;
        }

        // ------------------------------------------------------------ card

        public enum CardKind { Read, Do, Compact, Result }

        /// <summary>Fills the card. primary = null hides the main button. Entry: pop for Read/Result, slide for Do/Compact.</summary>
        public void Card(CardKind kind, string progressText, string heading, string text, string primary, bool skipStep, bool skipAll, string secondary = null)
        {
            var T = Wp15Theme.Current;
            card.gameObject.SetActive(true);
            bool compact = kind == CardKind.Compact, result = kind == CardKind.Result;
            float h = kind == CardKind.Read ? CardRead : kind == CardKind.Do ? CardDo : compact ? CardCompact : CardResult;
            card.sizeDelta = new Vector2(CardWidth, h); Dock();
            UiText.Set(progress, progressText ?? "");
            UiText.Set(title, heading ?? ""); title.color = result ? T.firm : T.text;
            Wp15Ui.Place(title.rectTransform, Wp15Anchor.TopLeft, result ? 96 : 34, compact ? 24 : 18, CardWidth - (result ? 420 : 360), 56);
            tick.gameObject.SetActive(result); if (result) Wp15Motion.Pop(tick, .05f, .3f);
            body.gameObject.SetActive(!compact);
            UiText.Set(body, text ?? "");
            Wp15Ui.Place(body.rectTransform, Wp15Anchor.TopLeft, 34, 84, CardWidth - 68, kind == CardKind.Read ? 130 : kind == CardKind.Do ? 70 : 60);
            if (compact) { UiText.Set(title, (heading ?? "") + "  <size=70%><color=#A9B7C6>" + (text ?? "") + "</color></size>"); }
            Primary.gameObject.SetActive(!string.IsNullOrEmpty(primary)); if (Primary.gameObject.activeSelf) Primary.SetLabel(primary);
            if (compact) Wp15Ui.Place((RectTransform)Primary.transform, Wp15Anchor.Right, 20, 0, 260, 72);
            else Wp15Ui.Place((RectTransform)Primary.transform, Wp15Anchor.BottomRight, 30, 26, 260, 72);
            Secondary.gameObject.SetActive(!string.IsNullOrEmpty(secondary) && !compact); if (Secondary.gameObject.activeSelf) Secondary.SetLabel(secondary);
            SkipAllButton.gameObject.SetActive(skipAll && !compact && !Secondary.gameObject.activeSelf);
            SkipStepButton.gameObject.SetActive(skipStep);
            if (compact) Wp15Ui.Place((RectTransform)SkipStepButton.transform, Wp15Anchor.Right, Primary.gameObject.activeSelf ? 300 : 20, 0, 200, 72);
            else Wp15Ui.Place((RectTransform)SkipStepButton.transform, Wp15Anchor.Bottom, 0, 26, 230, 72);
            if (kind == CardKind.Read || result) Wp15Motion.Pop(card, 0f, .9f, .24f);
            else Wp15Motion.SlideIn(card, new Vector2(0, cardTop ? 80 : -80), 0f, .2f);
        }

        public void HideCard() => card.gameObject.SetActive(false);
        /// <summary>FTUE: the typed body line and the speaker bust beside the card.</summary>
        public TextMeshProUGUI BodyText => body;
        public void SetSpeaker(Sprite portrait) { speaker.sprite = portrait; speaker.gameObject.SetActive(portrait); }
        public void SetPrimaryEnabled(bool on) => Primary.Interactable = on;
        public void SetSecondaryEnabled(bool on) => Secondary.Interactable = on;

        /// <summary>Card goes to the half of the screen away from the target; it stays put until <see cref="UnlockDock"/> (no jumping inside one step).</summary>
        void Dock()
        {
            if (!dockLocked && HasTarget) { cardTop = TargetScreenRect.center.y < Screen.height * .5f; dockLocked = true; }
            else if (!HasTarget && !dockLocked) cardTop = true;
            float h = card.sizeDelta.y;
            if (cardTop) Wp15Ui.Place(card, Wp15Anchor.Top, 0, 150, CardWidth, h);
            else Wp15Ui.Place(card, Wp15Anchor.Bottom, 0, 220, CardWidth, h);   // above the HUD command bar (170 + gap)
        }

        public void UnlockDock() => dockLocked = false;

        // ------------------------------------------------------------ veil + target

        public void Veil(Wp15VeilMode mode, float alpha = .62f, bool rect = false, bool letTargetThrough = true)
        {
            if (mode == veilMode && Mathf.Approximately(alpha, veilAlpha) && rect == rectangular && letTargetThrough == passThrough && veilBuilt) return;   // called every frame by the spotlight
            veilBuilt = true;
            veilMode = mode; veilAlpha = alpha; rectangular = rect; passThrough = letTargetThrough;
            veil.gameObject.SetActive(mode != Wp15VeilMode.None);
            veil.raycastTarget = mode == Wp15VeilMode.Block;
            var T = Wp15Theme.Current; veil.color = new Color(T.ink0.r, T.ink0.g, T.ink0.b, alpha);
            veil.Rectangular = rect; lastHole = new Rect(-9999, 0, 0, 0);
        }

        public void Target(RectTransform uiTarget) { trackedUi = uiTarget; trackedWorld = null; hasFixed = false; Refresh(); }
        public void TargetWorld(Transform t, Vector3 offset, float screenSize = 150f) { trackedWorld = t; worldOffset = offset; worldSize = new Vector2(screenSize, screenSize); trackedUi = null; hasFixed = false; Refresh(); }
        public void TargetWorldPoint(Vector3 point, float screenSize = 150f) { if (!worldAnchor) { worldAnchor = new GameObject("WP15 Coach world target").transform; worldAnchor.SetParent(transform, false); } worldAnchor.position = point; TargetWorld(worldAnchor, Vector3.zero, screenSize); }
        public void TargetScreen(Rect screenRect) { fixedScreen = screenRect; hasFixed = screenRect.width > 1; trackedUi = null; trackedWorld = null; Refresh(); }
        public void ClearTarget() { trackedUi = null; trackedWorld = null; hasFixed = false; Refresh(); }
        public void SetHand(bool on) { showHand = on; Refresh(); }

        public void Show() { Canvas.gameObject.SetActive(true); }
        public void Hide() { Canvas.gameObject.SetActive(false); }

        void LateUpdate() => Refresh();

        void Refresh()
        {
            if (!veil) return;
            Rect sr = default;
            if (trackedUi && trackedUi.gameObject.activeInHierarchy)
            {
                trackedUi.GetWorldCorners(corners);
                var cv = trackedUi.GetComponentInParent<Canvas>(); var cam = cv && cv.renderMode != RenderMode.ScreenSpaceOverlay ? cv.worldCamera : null;
                Vector2 a = RectTransformUtility.WorldToScreenPoint(cam, corners[0]), b = RectTransformUtility.WorldToScreenPoint(cam, corners[2]);
                sr = Rect.MinMaxRect(Mathf.Min(a.x, b.x), Mathf.Min(a.y, b.y), Mathf.Max(a.x, b.x), Mathf.Max(a.y, b.y));
            }
            else if (trackedWorld && trackedWorld.gameObject.activeInHierarchy)
            {
                var cam = Camera.main;
                if (cam)
                {
                    var p = cam.WorldToScreenPoint(trackedWorld.position + worldOffset);
                    if (p.z > 0f) { float s = worldSize.x * Canvas.scaleFactor / 1.0f; sr = new Rect(p.x - s * .5f, p.y - s * .5f, s, s); }
                }
            }
            else if (hasFixed) sr = fixedScreen;
            TargetScreenRect = sr;
            bool visible = sr.width > 1f;

            // hole + pass-through
            Rect hole = default;
            if (visible)
            {
                RectTransformUtility.ScreenPointToLocalPointInRectangle(Root, sr.min, null, out var lo);
                RectTransformUtility.ScreenPointToLocalPointInRectangle(Root, sr.max, null, out var hi);
                var local = Rect.MinMaxRect(lo.x, lo.y, hi.x, hi.y);
                if (rectangular) hole = Rect.MinMaxRect(local.xMin - 10, local.yMin - 10, local.xMax + 10, local.yMax + 10);
                else { float r = Mathf.Max(70f, local.size.magnitude * .5f + 16f); hole = new Rect(local.center - Vector2.one * r, Vector2.one * r * 2f); }
            }
            if (Mathf.Abs(hole.x - lastHole.x) > 1.5f || Mathf.Abs(hole.y - lastHole.y) > 1.5f || Mathf.Abs(hole.width - lastHole.width) > 1.5f || Mathf.Abs(hole.height - lastHole.height) > 1.5f)
            { veil.Hole = hole; veil.SetVerticesDirty(); lastHole = hole; }
            veil.PassThroughScreenRect = visible && passThrough ? sr : default;

            // ring + hand
            bool handOn = visible && showHand;
            ring.gameObject.SetActive(visible);
            if (handOn != hand.gameObject.activeSelf) hand.gameObject.SetActive(handOn);
            bool pinch = handOn && (Gesture == TutorialGesture.PinchIn || Gesture == TutorialGesture.PinchOut);
            if (pinch != hand2.gameObject.activeSelf) hand2.gameObject.SetActive(pinch);
            if (!visible) return;
            bool reduced = Wp15Motion.Reduced;
            float phase = reduced ? .5f : Mathf.Repeat(Time.unscaledTime * .85f, 1f);
            float bob = reduced ? 0f : Mathf.Sin(phase * Mathf.PI * 2f) * 10f;
            var c = hole.center; float rr = rectangular ? Mathf.Max(hole.width, hole.height) * .5f : hole.width * .5f;
            float pulse = reduced ? 1f : 1f + .12f * Mathf.Repeat(Gesture == TutorialGesture.DoubleTap ? phase * 2f : phase, 1f);
            ring.anchoredPosition = c; ring.sizeDelta = Vector2.one * (rr * 2f + 24f) * pulse;
            var col = ringImg.color; col.a = reduced ? .9f : 1f - .7f * Mathf.Repeat(phase, 1f); ringImg.color = col;
            if (!handOn) return;
            Vector2 tip = c;
            if (Gesture == TutorialGesture.Pan) tip.x += Mathf.Lerp(-90f, 90f, phase);
            if (pinch)
            {
                float gap = Mathf.Lerp(40f, 150f, Gesture == TutorialGesture.PinchOut ? phase : 1f - phase);
                PlaceHand(hand2, tip - new Vector2(gap, 0), bob, 18f); tip.x += gap;
            }
            PlaceHand(hand, tip, bob, -18f);
        }

        void PlaceHand(RectTransform rt, Vector2 tip, float bob, float rot)
        {
            // low targets (command bar) get the hand from above so it never leaves the screen
            bool fromAbove = tip.y < -Root.rect.height * .5f + 200f;
            rt.anchoredPosition = new Vector2(tip.x, tip.y + (fromAbove ? bob : -bob) - 6f);
            rt.localRotation = Quaternion.Euler(0, 0, rot + (fromAbove ? 180f : 0f));
        }
    }
}
