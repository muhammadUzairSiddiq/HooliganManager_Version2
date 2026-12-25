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
        public const float CardWidth = 960, CardTopFallback = 104, CardBottomInset = 214, ArrowBottomBand = 300, CardRead = 330, CardDo = 190, CardCompact = 104, CardResult = 170;

        public Action PrimaryPressed, SecondaryPressed, SkipStepPressed, SkipAllPressed;
        /// <summary>Block mode, tap inside the hole of a world target when the veil keeps the tap (letTargetThrough = false).</summary>
        public Action WorldTapped;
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
        TextMeshProUGUI progress, title, body; Image speaker; RectTransform rectRing, edgeArrow; CanvasGroup rectRingGroup; Image pill, portraitRing; RectTransform foot; readonly Image[] dots = new Image[12]; int stepTotal;
        RectTransform trackedUi; Transform trackedWorld; Transform worldAnchor; Vector3 worldOffset; Vector2 worldSize; Rect fixedScreen; bool hasFixed;
        Wp15VeilMode veilMode = Wp15VeilMode.Block; bool rectangular, passThrough = true, veilBuilt; float veilAlpha = .62f;
        Rect lastHole; bool showHand = true; bool dockBottom; float underSince = -1f;
        /// <summary>True while a world target is drawn under (or touching) the coach card.</summary>
        public bool TargetUnderCard { get; private set; }
        Rect CardScreenRect() { card.GetWorldCorners(corners); return Rect.MinMaxRect(corners[0].x, corners[0].y, corners[2].x, corners[2].y); }   // overlay canvas: world = screen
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
            vrt.gameObject.AddComponent<Wp15VeilTap>().Tapped = OnVeilTap;

            ring = Wp15Ui.Rect("Ring", Root); ring.anchorMin = ring.anchorMax = ring.pivot = new Vector2(.5f, .5f);
            ringImg = ring.gameObject.AddComponent<Image>(); ringImg.sprite = Wp15Atlas.Get("ring"); ringImg.color = T.reward; ringImg.raycastTarget = false;
            hand = MakeHand("Hand"); hand2 = MakeHand("Hand2");
            // 23 Dec: a HUD button gets a rectangular ring = button rect + 16 px; a street point off screen gets an edge arrow instead
            rectRing = Wp15Ui.Rect("RectRing", Root); rectRing.anchorMin = rectRing.anchorMax = rectRing.pivot = new Vector2(.5f, .5f);
            for (int e = 0; e < 4; e++)
            {
                var edge = Wp15Ui.Image("Edge" + e, rectRing, null, T.reward).rectTransform;
                edge.anchorMin = e == 0 ? new Vector2(0, 1) : e == 1 ? Vector2.zero : e == 2 ? Vector2.zero : new Vector2(1, 0);
                edge.anchorMax = e == 0 ? Vector2.one : e == 1 ? new Vector2(1, 0) : e == 2 ? new Vector2(0, 1) : Vector2.one;
                edge.pivot = e == 0 ? new Vector2(.5f, 1) : e == 1 ? new Vector2(.5f, 0) : e == 2 ? new Vector2(0, .5f) : new Vector2(1, .5f);
                edge.sizeDelta = e < 2 ? new Vector2(0, 6) : new Vector2(6, 0); edge.anchoredPosition = Vector2.zero;
            }
            rectRingGroup = rectRing.gameObject.AddComponent<CanvasGroup>(); rectRingGroup.blocksRaycasts = false; rectRingGroup.interactable = false;
            rectRing.gameObject.SetActive(false);
            edgeArrow = Wp15Ui.Image("EdgeArrow", Root, Wp15Atlas.Icon("back"), T.reward).rectTransform; edgeArrow.anchorMin = edgeArrow.anchorMax = edgeArrow.pivot = new Vector2(.5f, .5f);
            edgeArrow.sizeDelta = new Vector2(84, 84); edgeArrow.gameObject.AddComponent<Outline>().effectColor = new Color(0, 0, 0, .9f); edgeArrow.gameObject.SetActive(false);

            // 23 Dec coach redo (developer: "koi button kahin, koi aur kahin"): ONE card, always top-centre 16 px under the HUD top bar,
            // width 960, auto height. Row 1 portrait + STEP pill + title + dots, row 2 one instruction line, row 3 right-aligned footer.
            // Layout groups only: nothing is placed by hand inside the card, so nothing can overlap.
            card = Wp15Ui.Panel("CoachCard", Safe, Wp15Anchor.Top, 0, CardTopFallback, CardWidth, 200, null, null, true).rectTransform;
            for (int i = 0; i < card.childCount; i++) card.GetChild(i).gameObject.AddComponent<LayoutElement>().ignoreLayout = true;   // shadow, hatch, brackets
            var accent = Wp15Ui.Image("Accent", card, null, T.reward); Wp15Ui.FillWidth(accent.rectTransform, 18, 18, 0, 6); accent.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            var v = card.gameObject.AddComponent<VerticalLayoutGroup>();
            v.padding = new RectOffset(24, 24, 24, 24); v.spacing = 16; v.childAlignment = TextAnchor.UpperLeft;
            v.childControlWidth = true; v.childControlHeight = true; v.childForceExpandWidth = true; v.childForceExpandHeight = false;
            card.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            // row 1
            var head = Wp15Ui.Rect("Head", card); Fixed(head, -1, 88);
            var hl = head.gameObject.AddComponent<HorizontalLayoutGroup>(); hl.spacing = 16; hl.childAlignment = TextAnchor.MiddleLeft;
            hl.childControlWidth = true; hl.childControlHeight = true; hl.childForceExpandWidth = false; hl.childForceExpandHeight = false;
            var face = Wp15Ui.Rect("Portrait", head); Fixed(face, 88, 88);
            var disc = Wp15Ui.Image("Disc", face, Wp15Atlas.Get("circle"), T.ink0); Wp15Ui.Fill(disc.rectTransform);
            disc.gameObject.AddComponent<Mask>().showMaskGraphic = true;
            speaker = Wp15Ui.Image("Face", disc.transform, Wp15Atlas.Icon("user"), Color.white); Wp15Ui.Fill(speaker.rectTransform, 6, 6, 6, 6); speaker.preserveAspect = true;
            portraitRing = Wp15Ui.Image("Ring", face, Wp15Atlas.Get("ring"), T.police); Wp15Ui.Fill(portraitRing.rectTransform);
            tick = Wp15Ui.Image("Tick", head, Wp15Atlas.Icon("check"), T.firm).rectTransform; Fixed(tick, 56, 56); tick.GetComponent<Image>().preserveAspect = true;
            pill = Wp15Ui.Image("StepPill", head, Wp15Atlas.Get("pill"), T.police); pill.type = Image.Type.Sliced; Fixed(pill.rectTransform, 168, 48);
            progress = Wp15Ui.Text(pill.rectTransform, "", Wp15Anchor.Center, 0, 0, 168, 48, 26, Color.white, true, TextAlignmentOptions.Center); Wp15Ui.Fill(progress.rectTransform);
            title = Wp15Ui.Text(head, "", Wp15Anchor.TopLeft, 0, 0, 400, 56, 40, T.text, true);
            title.textWrappingMode = TextWrappingModes.NoWrap; title.overflowMode = TextOverflowModes.Ellipsis;
            var tle = title.gameObject.AddComponent<LayoutElement>(); tle.flexibleWidth = 1; tle.minWidth = 120; tle.preferredHeight = 56;
            var dotsRt = Wp15Ui.Rect("Dots", head); var dl = dotsRt.gameObject.AddComponent<HorizontalLayoutGroup>();
            dl.spacing = 8; dl.childAlignment = TextAnchor.MiddleRight; dl.childControlWidth = true; dl.childControlHeight = true; dl.childForceExpandWidth = false; dl.childForceExpandHeight = false;
            for (int i = 0; i < dots.Length; i++)
            {
                dots[i] = Wp15Ui.Image("Dot" + i, dotsRt, Wp15Atlas.Get("pill"), T.steel); dots[i].type = Image.Type.Sliced;
                Fixed(dots[i].rectTransform, 14, 12); dots[i].gameObject.SetActive(false);
            }

            // row 2: one instruction line (2 lines at most, never more)
            body = Wp15Ui.Text(card, "", Wp15Anchor.TopLeft, 0, 0, CardWidth - 48, 44, 32, T.text, false);
            body.alignment = TextAlignmentOptions.TopLeft; body.textWrappingMode = TextWrappingModes.Normal; body.maxVisibleLines = 2; body.overflowMode = TextOverflowModes.Ellipsis;
            body.enableAutoSizing = false; body.fontSize = 32;

            // row 3: footer, right-aligned, 24 px gaps
            foot = Wp15Ui.Rect("Footer", card); Fixed(foot, -1, T.buttonSmall);
            var fl = foot.gameObject.AddComponent<HorizontalLayoutGroup>(); fl.spacing = 24; fl.childAlignment = TextAnchor.MiddleRight;
            fl.childControlWidth = false; fl.childControlHeight = false; fl.childForceExpandWidth = false; fl.childForceExpandHeight = false;
            Secondary = Wp15Ui.Button(foot, "Back", "back", Wp15Accent.Steel, Wp15ButtonSize.Small, Wp15Anchor.TopLeft, 0, 0, 200);
            SkipStepButton = Wp15Ui.Button(foot, "Skip step", null, Wp15Accent.Steel, Wp15ButtonSize.Small, Wp15Anchor.TopLeft, 0, 0, 200);
            if (SkipStepButton.body) SkipStepButton.body.color = new Color(1, 1, 1, 0);   // text button
            SkipAllButton = Wp15Ui.Button(foot, "Skip tutorial", null, Wp15Accent.Steel, Wp15ButtonSize.Small, Wp15Anchor.TopLeft, 0, 0, 260);
            if (SkipAllButton.body) SkipAllButton.body.color = new Color(1, 1, 1, .28f);   // ghost button
            Primary = Wp15Ui.Button(foot, "Got it", "check", Wp15Accent.Firm, Wp15ButtonSize.Small, Wp15Anchor.TopLeft, 0, 0, 260);
            Primary.Clicked += () => { Consume(); PrimaryPressed?.Invoke(); };
            Secondary.Clicked += () => { Consume(); SecondaryPressed?.Invoke(); };
            SkipStepButton.Clicked += () => { Consume(); SkipStepPressed?.Invoke(); };
            SkipAllButton.Clicked += () => { Consume(); SkipAllPressed?.Invoke(); };
            Secondary.gameObject.SetActive(false);
            ClearTarget();
        }

        /// <summary>Locked tutorial: the tap landed on the veil. Inside the hole = the step's own action, anywhere else = the hand nudges.</summary>
        void OnVeilTap(Vector2 screen)
        {
            Consume();
            var r = Grow(TargetScreenRect, 12f * Mathf.Max(.01f, Canvas.scaleFactor));
            if (HasTarget && !passThrough && r.Contains(screen)) { WorldTapped?.Invoke(); return; }
            nudgeAt = Time.unscaledTime;
        }
        float nudgeAt = -9f;
        /// <summary>Open play: the card stays at the top (at the bottom it covered the FIGHT / PAY choice).</summary>
        public bool KeepTop;
        /// <summary>True when the lesson hands a tap at this point to the game: inside the ring of a target whose tap is not taken by the veil.</summary>
        public bool LetsThrough(Vector2 screen) => Canvas.gameObject.activeInHierarchy && HasTarget && passThrough && Grow(TargetScreenRect, 12f * Mathf.Max(.01f, Canvas.scaleFactor)).Contains(screen);

        static void Fixed(RectTransform rt, float w, float h)
        {
            var le = rt.gameObject.AddComponent<LayoutElement>();
            if (w >= 0) { le.minWidth = le.preferredWidth = w; le.flexibleWidth = 0; }
            if (h >= 0) { le.minHeight = le.preferredHeight = h; le.flexibleHeight = 0; }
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

        /// <summary>Fills the card. primary = null hides the main button. Same spot and same rows for every kind; Compact drops the
        /// instruction row, Result shows a tick in place of the step pill. Entry: pop for Read/Result, slide for Do/Compact.</summary>
        public void Card(CardKind kind, string progressText, string heading, string text, string primary, bool skipStep, bool skipAll, string secondary = null)
        {
            var T = Wp15Theme.Current;
            card.gameObject.SetActive(true);
            bool compact = kind == CardKind.Compact, result = kind == CardKind.Result;
            if (kind != CardKind.Result) { dockBottom = false; underSince = -1f; }   // a new step starts at the top again
            UiText.Set(title, heading ?? ""); title.color = result ? T.firm : T.text;
            tick.gameObject.SetActive(result);
            if (result) Wp15Motion.Pop(tick, .05f, .3f);
            pill.gameObject.SetActive(!result && stepTotal > 0);
            if (stepTotal <= 0 && !string.IsNullOrEmpty(progressText)) { pill.gameObject.SetActive(!result); UiText.Set(progress, progressText.ToUpperInvariant()); }
            body.gameObject.SetActive(!compact && !string.IsNullOrEmpty(text));
            UiText.Set(body, text ?? ""); body.maxVisibleLines = kind == CardKind.Read ? 4 : 2;   // Read cards (older tutorials) may need a short paragraph
            Primary.gameObject.SetActive(!string.IsNullOrEmpty(primary)); if (Primary.gameObject.activeSelf) Primary.SetLabel(primary);
            Secondary.gameObject.SetActive(!string.IsNullOrEmpty(secondary)); if (Secondary.gameObject.activeSelf) Secondary.SetLabel(secondary);
            SkipAllButton.gameObject.SetActive(skipAll && !Secondary.gameObject.activeSelf);
            SkipStepButton.gameObject.SetActive(skipStep);
            foot.gameObject.SetActive(Primary.gameObject.activeSelf || Secondary.gameObject.activeSelf || SkipAllButton.gameObject.activeSelf || SkipStepButton.gameObject.activeSelf);
            LayoutRebuilder.ForceRebuildLayoutImmediate(card);
            Dock();
            if (kind == CardKind.Read || result) Wp15Motion.Pop(card, 0f, .9f, .24f);
            else Wp15Motion.SlideIn(card, new Vector2(0, 80), 0f, .2f);
        }

        /// <summary>"STEP n/m" pill and one dot per step (done = accent, current = wide white, rest = steel).</summary>
        public void SetStep(int step, int total, Wp15Accent accent)
        {
            var T = Wp15Theme.Current; var a = T.Accent(accent);
            stepTotal = total;
            pill.color = a; progress.color = T.OnAccent(accent); portraitRing.color = a;
            UiText.Set(progress, "STEP " + step + "/" + total);
            for (int i = 0; i < dots.Length; i++)
            {
                bool on = i < total; if (dots[i].gameObject.activeSelf != on) dots[i].gameObject.SetActive(on);
                if (!on) continue;
                dots[i].color = i < step - 1 ? a : i == step - 1 ? T.text : T.steel;
                var le = dots[i].GetComponent<LayoutElement>(); le.minWidth = le.preferredWidth = i == step - 1 ? 32 : 14;
            }
        }

        public void HideCard() => card.gameObject.SetActive(false);
        /// <summary>FTUE: the typed instruction line.</summary>
        public TextMeshProUGUI BodyText => body;
        /// <summary>2D commander / leader portrait in the card's round frame (the "user" icon when none).</summary>
        public void SetSpeaker(Sprite portrait) { speaker.sprite = portrait ? portrait : Wp15Atlas.Icon("user"); }
        public void SetPrimaryEnabled(bool on) => Primary.Interactable = on;
        public void SetSecondaryEnabled(bool on) => Secondary.Interactable = on;

        /// <summary>HUD top bar the card sits under (set by ModernCityHud / PoliceScreenHud). Unity-null when gone.</summary>
        public static RectTransform TopBar;
        float topSlotY = CardTopFallback;
        static Rect Grow(Rect r, float m) => new Rect(r.x - m, r.y - m, r.width + 2f * m, r.height + 2f * m);
        /// <summary>Screen rect the card has (or would have) in its one standard slot: top-centre under the HUD top bar.</summary>
        Rect TopSlotScreenRect()
        {
            var r = CardScreenRect(); if (!dockBottom) return r;
            Safe.GetWorldCorners(corners); float top = corners[1].y - topSlotY * Mathf.Max(.01f, Canvas.scaleFactor);
            return new Rect(r.x, top - r.height, r.width, r.height);
        }

        /// <summary>Always the same spot: top-centre, 16 px under the HUD top bar (or the fallback inset when there is none).</summary>
        float dockedY = -1f, nextDock;
        void Dock(bool force = true)
        {
            float y = CardTopFallback;
            if (TopBar && TopBar.gameObject.activeInHierarchy)
            {
                TopBar.GetWorldCorners(corners);
                var cv = TopBar.GetComponentInParent<Canvas>(); var cam = cv && cv.renderMode != RenderMode.ScreenSpaceOverlay ? cv.worldCamera : null;
                var bottom = RectTransformUtility.WorldToScreenPoint(cam, corners[0]);
                if (RectTransformUtility.ScreenPointToLocalPointInRectangle(Safe, bottom, null, out var local))
                    y = Mathf.Max(24f, Safe.rect.yMax - local.y + 16f);
            }
            topSlotY = y;   // remembered while docked at the bottom: the UI-target rule tests the top slot, not the current spot
            if (dockBottom) { if (force || dockedY != -2f) { dockedY = -2f; Wp15Ui.Place(card, Wp15Anchor.Bottom, 0, CardBottomInset, CardWidth, card.sizeDelta.y); } return; }   // above the command tiles
            if (force || Mathf.Abs(y - dockedY) > 2f) { dockedY = y; Wp15Ui.Place(card, Wp15Anchor.Top, 0, y, CardWidth, card.sizeDelta.y); }
        }

        public void UnlockDock() { }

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

        void LateUpdate()
        {
            if (card && card.gameObject.activeSelf && Time.unscaledTime >= nextDock) { nextDock = Time.unscaledTime + .5f; Dock(false); }   // rotation / resize: follow the top bar
            Refresh();
        }

        void Refresh()
        {
            if (!veil) return;
            Rect sr = default; bool ui = false, arrow = false; Vector2 arrowAt = default; float arrowAngle = 0f;
            if (trackedUi && trackedUi.gameObject.activeInHierarchy)
            {
                trackedUi.GetWorldCorners(corners);
                var cv = trackedUi.GetComponentInParent<Canvas>(); var cam = cv && cv.renderMode != RenderMode.ScreenSpaceOverlay ? cv.worldCamera : null;
                Vector2 a = RectTransformUtility.WorldToScreenPoint(cam, corners[0]), b = RectTransformUtility.WorldToScreenPoint(cam, corners[2]);
                sr = Rect.MinMaxRect(Mathf.Min(a.x, b.x), Mathf.Min(a.y, b.y), Mathf.Max(a.x, b.x), Mathf.Max(a.y, b.y));
                ui = true;
            }
            else if (trackedWorld && trackedWorld.gameObject.activeInHierarchy)
            {
                var cam = Camera.main;
                if (cam)
                {
                    var p = cam.WorldToScreenPoint(trackedWorld.position + worldOffset);
                    float m = 40f;
                    bool onScreen = p.z > 0f && p.x > m && p.x < Screen.width - m && p.y > m && p.y < Screen.height - m;
                    if (onScreen) { float s = worldSize.x * Canvas.scaleFactor; sr = new Rect(p.x - s * .5f, p.y - s * .5f, s, s); }
                    else
                    {   // off screen: no ring / hand in empty space; an arrow points at it from the edge of the FREE zone:
                        // inside the safe area (notch), under the coach card, above the command bar + minimap band (24 Dec layout audit)
                        float s = Mathf.Max(.01f, Canvas.scaleFactor); var sa = Screen.safeArea;
                        float left = sa.xMin + 110f * s, right = sa.xMax - 110f * s, bottom = sa.yMin + ArrowBottomBand * s, top = sa.yMax - 110f * s;
                        if (card.gameObject.activeSelf) { var cr = CardScreenRect(); if (dockBottom) bottom = Mathf.Max(bottom, cr.yMax + 70f * s); else top = Mathf.Min(top, cr.yMin - 70f * s); }
                        if (top - bottom < 120f * s) { float mid = (top + bottom) * .5f; top = mid + 60f * s; bottom = mid - 60f * s; }
                        var c = new Vector2((left + right) * .5f, (top + bottom) * .5f);
                        var d = new Vector2(p.x, p.y) - c; if (p.z < 0f) d = -d; if (d.sqrMagnitude < 1f) d = Vector2.up;
                        float k = Mathf.Min((right - left) * .5f / Mathf.Max(1f, Mathf.Abs(d.x)), (top - bottom) * .5f / Mathf.Max(1f, Mathf.Abs(d.y)));
                        var at = c + d * k;
                        arrowAt = (at - new Vector2(Screen.width * .5f, Screen.height * .5f)) / s; arrowAngle = Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg + 180f;   // the "back" icon points left
                        arrow = true;
                    }
                }
            }
            else if (hasFixed) sr = fixedScreen;
            TargetScreenRect = sr;
            bool visible = sr.width > 1f;
            // 23 Dec: a world target must never sit under the card. Ftue pans once; if it is still under it 1.5 s later the card docks bottom-centre
            bool under = visible && !ui && card.gameObject.activeSelf && CardScreenRect().Overlaps(new Rect(sr.x - 24f, sr.y - 24f, sr.width + 48f, sr.height + 48f));
            TargetUnderCard = under;
            if (!under || KeepTop) underSince = -1f; else if (underSince < 0f) underSince = Time.unscaledTime;
            else if (!dockBottom && Time.unscaledTime - underSince > 1.5f) { dockBottom = true; Dock(); }
            if (visible && ui && card.gameObject.activeSelf)
            {   // 24 Dec layout audit: a UI target is never under the card. Top slot by default; a target in the top half that the
                // top slot would cover moves the card to the bottom slot at once (and back), no waiting
                bool wantBottom = sr.center.y > Screen.height * .5f && TopSlotScreenRect().Overlaps(Grow(sr, 16f));
                if (wantBottom != dockBottom) { dockBottom = wantBottom; Dock(); }
            }
            if (arrow != edgeArrow.gameObject.activeSelf) edgeArrow.gameObject.SetActive(arrow);
            if (arrow)
            {
                float bobA = Wp15Motion.Reduced ? 0f : Mathf.Sin(Time.unscaledTime * 5f) * 8f;
                edgeArrow.anchoredPosition = arrowAt - arrowAt.normalized * bobA; edgeArrow.localRotation = Quaternion.Euler(0, 0, arrowAngle);
            }

            // hole + pass-through: a HUD button gets its rect + 16 px, a street point a circle
            Rect hole = default, local = default;
            if (visible)
            {
                RectTransformUtility.ScreenPointToLocalPointInRectangle(Root, sr.min, null, out var lo);
                RectTransformUtility.ScreenPointToLocalPointInRectangle(Root, sr.max, null, out var hi);
                local = Rect.MinMaxRect(lo.x, lo.y, hi.x, hi.y);
                if (rectangular || ui) hole = Rect.MinMaxRect(local.xMin - 16, local.yMin - 16, local.xMax + 16, local.yMax + 16);
                else { float r = Mathf.Max(70f, local.size.magnitude * .5f + 16f); hole = new Rect(local.center - Vector2.one * r, Vector2.one * r * 2f); }
            }
            if (Mathf.Abs(hole.x - lastHole.x) > 1.5f || Mathf.Abs(hole.y - lastHole.y) > 1.5f || Mathf.Abs(hole.width - lastHole.width) > 1.5f || Mathf.Abs(hole.height - lastHole.height) > 1.5f)
            { veil.Hole = hole; veil.SetVerticesDirty(); lastHole = hole; }
            veil.Rectangular = rectangular || ui;
            veil.PassThroughScreenRect = visible && passThrough ? sr : default;

            // ring + hand
            bool handOn = visible && showHand;
            bool rectOn = visible && ui, circleOn = visible && !ui;
            if (ring.gameObject.activeSelf != circleOn) ring.gameObject.SetActive(circleOn);
            if (rectRing.gameObject.activeSelf != rectOn) rectRing.gameObject.SetActive(rectOn);
            if (handOn != hand.gameObject.activeSelf) hand.gameObject.SetActive(handOn);
            bool pinch = handOn && (Gesture == TutorialGesture.PinchIn || Gesture == TutorialGesture.PinchOut);
            if (pinch != hand2.gameObject.activeSelf) hand2.gameObject.SetActive(pinch);
            if (!visible) return;
            bool reduced = Wp15Motion.Reduced;
            float phase = reduced ? .5f : Mathf.Repeat(Time.unscaledTime * .85f, 1f);
            float bob = reduced ? 0f : Mathf.Sin(phase * Mathf.PI * 2f) * 10f;
            var center = hole.center;
            if (rectOn)
            {
                rectRing.anchoredPosition = center; rectRing.sizeDelta = hole.size;
                rectRingGroup.alpha = reduced ? 1f : .55f + .45f * Mathf.Abs(Mathf.Sin(phase * Mathf.PI * 2f));
            }
            else
            {
                float rr = rectangular ? Mathf.Max(hole.width, hole.height) * .5f : hole.width * .5f;
                float pulse = reduced ? 1f : 1f + .12f * Mathf.Repeat(Gesture == TutorialGesture.DoubleTap ? phase * 2f : phase, 1f);
                ring.anchoredPosition = center; ring.sizeDelta = Vector2.one * (rr * 2f + 24f) * pulse;
                var col = ringImg.color; col.a = reduced ? .9f : 1f - .7f * Mathf.Repeat(phase, 1f); ringImg.color = col;
            }
            if (!handOn) return;
            Vector2 tip = ui ? local.center : center;
            if (Gesture == TutorialGesture.Pan) tip.x += Mathf.Lerp(-90f, 90f, phase);
            if (pinch)
            {
                float gap = Mathf.Lerp(40f, 150f, Gesture == TutorialGesture.PinchOut ? phase : 1f - phase);
                PlaceHand(hand2, tip - new Vector2(gap, 0), bob, 18f); tip.x += gap;
            }
            PlaceHand(hand, tip, bob, -18f);
            { float n = Mathf.Clamp01((Time.unscaledTime - nudgeAt) / .45f); hand.localScale = Vector3.one * (1f + .35f * Mathf.Sin(n * Mathf.PI)); }   // a tap in the wrong place: the hand grows once
        }

        void PlaceHand(RectTransform rt, Vector2 tip, float bob, float rot)
        {
            // low targets (command bar) get the hand from above so it never leaves the screen
            bool fromAbove = tip.y < -Root.rect.height * .5f + 200f;
            rt.anchoredPosition = new Vector2(tip.x, tip.y + (fromAbove ? bob : -bob) - 6f);
            rt.localRotation = Quaternion.Euler(0, 0, rot + (fromAbove ? 180f : 0f));
        }
    }

    /// <summary>Reports taps that land on the coach veil (only while the veil blocks input).</summary>
    public sealed class Wp15VeilTap : MonoBehaviour, UnityEngine.EventSystems.IPointerClickHandler
    {
        public Action<Vector2> Tapped;
        public void OnPointerClick(UnityEngine.EventSystems.PointerEventData e) => Tapped?.Invoke(e.position);
    }
}
