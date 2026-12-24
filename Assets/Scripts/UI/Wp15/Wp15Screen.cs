using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace HooliganManager.UIKit.Wp15
{
    public enum Wp15Enter : byte { Pop, SlideLeft, SlideRight, SlideUp, SlideDown, Fade }

    /// <summary>
    /// Base for WP15 full screens. Owns a Screen Space Overlay canvas (2400x1080 Expand) with a SafeArea child; subclasses build
    /// once in <see cref="Build"/> and register entry motions with <see cref="Enter"/>. Show() replays the entry choreography,
    /// Hide() runs a fast exit (fade + 0.96 scale, 160 ms) and deactivates.
    /// </summary>
    public abstract class Wp15Screen : MonoBehaviour
    {
        struct Entry { public RectTransform rt; public Wp15Enter kind; public float delay; public Vector2 home; public bool moved; }
        readonly List<Entry> entries = new List<Entry>(24);
        protected RectTransform Safe, Back;     // Back = full-bleed (behind safe area), Safe = interactive UI
        protected Canvas canvas;
        CanvasGroup group; bool built; float hideAt = -1f;

        protected static Wp15Theme T => Wp15Theme.Current;
        protected abstract void Build();

        /// <summary>Creates the screen on its own canvas. sortingOrder: screens 10, HUD 20, popups 500.</summary>
        public static TScreen Create<TScreen>(string name, int sortingOrder = 10, Transform parent = null) where TScreen : Wp15Screen
        {
            var safe = Wp15Ui.CanvasRoot(name, parent, sortingOrder, out var canvas);
            var s = canvas.gameObject.AddComponent<TScreen>();
            s.canvas = canvas; s.Safe = safe; s.EnsureBuilt();
            return s;
        }

        protected virtual void Awake() => EnsureBuilt();

        void EnsureBuilt()
        {
            if (built) return;
            if (!canvas) canvas = GetComponent<Canvas>();
            if (!canvas)
            {
                canvas = gameObject.AddComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                Wp15Ui.ConfigureScaler(gameObject.AddComponent<CanvasScaler>()); gameObject.AddComponent<GraphicRaycaster>();
            }
            if (!Safe) { var s = transform.Find("SafeArea"); Safe = s ? (RectTransform)s : null; }
            if (!Safe) { Safe = Wp15Ui.Rect("SafeArea", transform); Wp15Ui.Fill(Safe); Safe.gameObject.AddComponent<SafeAreaFitter>(); }
            Back = Wp15Ui.Rect("Backdrop", transform); Wp15Ui.Fill(Back); Back.SetAsFirstSibling();
            group = Wp15Ui.Group(this);
            built = true;
            Build();
        }

        protected void Enter(Component c, Wp15Enter kind, float delay)
        {
            if (!c) return;
            entries.Add(new Entry { rt = (RectTransform)c.transform, kind = kind, delay = delay });
        }

        public virtual void Show()
        {
            EnsureBuilt();
            RestoreHomes();   // a Show during the exit puts every element back first
            hideAt = -1f; gameObject.SetActive(true);
            group.alpha = 1f; group.blocksRaycasts = true; ((RectTransform)transform).localScale = Vector3.one;
            Wp15Motion.Open((RectTransform)transform, group, 0f, .97f);   // 23 Dec juice: whole screen scale-punch + fade in
            bool hud = this is Wp15RtsHud;
            if (!hud) { Wp15Juice.Wipe(HooliganManager.NewCity.Police.PoliceMode.Active); Wp15Sfx.Whoosh(); }   // 24 Dec flair: diagonal team-colour wipe on screen changes + whoosh
            for (int i = 0; i < entries.Count; i++) Play(entries[i], !hud);
            OnShown();
        }

        protected virtual void OnShown() { }

        /// <summary>Direction each kind travels in from (and back out to).</summary>
        static Vector2 Offset(Wp15Enter kind)
        {
            switch (kind)
            {
                case Wp15Enter.SlideLeft: return new Vector2(-260, 0);
                case Wp15Enter.SlideRight: return new Vector2(260, 0);
                case Wp15Enter.SlideUp: return new Vector2(0, -200);
                case Wp15Enter.SlideDown: return new Vector2(0, 160);
                default: return Vector2.zero;
            }
        }

        static void Play(Entry e, bool fade)
        {
            switch (e.kind)
            {
                case Wp15Enter.Pop: Wp15Motion.Pop(e.rt, e.delay); break;
                case Wp15Enter.Fade: var g = Wp15Ui.Group(e.rt); Wp15Motion.FadeTo(g, 0f, 1f, Wp15Motion.SlideTime, e.delay); break;
                default:
                    Wp15Motion.SlideIn(e.rt, Offset(e.kind), e.delay);
                    // 24 Dec motion pass: slides also fade in (not on the HUD, where Wp15HudGate owns the element alpha)
                    if (fade) Wp15Motion.FadeTo(Wp15Ui.Group(e.rt), 0f, 1f, Wp15Motion.SlideTime * .8f, e.delay);
                    break;
            }
            // 24 Dec motion pass: rows / columns deal their children in one by one (scale only: layout groups own the positions)
            var layout = e.rt.GetComponent<HorizontalOrVerticalLayoutGroup>();
            if (layout && e.rt.childCount > 1)
            {
                int n = 0;
                for (int c = 0; c < e.rt.childCount; c++)
                    if (e.rt.GetChild(c) is RectTransform child && child.gameObject.activeSelf) Wp15Motion.Pop(child, e.delay + .06f + n++ * .05f, .7f, .3f);
            }
        }

        public virtual void Hide()
        {
            if (!gameObject.activeSelf || hideAt >= 0f) return;
            group.blocksRaycasts = false;
            Wp15Motion.FadeTo(group, group.alpha, 0f, .18f);
            // 24 Dec motion pass: the exit is the entry in reverse and faster: slides leave toward the edge they came from, pops shrink
            bool hud = this is Wp15RtsHud;
            if (!Wp15Motion.Reduced)
            {
                for (int i = entries.Count - 1, k = 0; i >= 0; i--)
                {
                    var e = entries[i]; if (!e.rt || !e.rt.gameObject.activeInHierarchy) continue;
                    float d = Mathf.Min(.06f, k++ * .012f);
                    if (e.kind == Wp15Enter.Pop) { Wp15Motion.Complete(e.rt); e.home = e.rt.anchoredPosition; e.moved = true; Wp15Motion.ScaleTo(e.rt, .8f, .15f, d, Wp15Motion.Ease.InCubic); }
                    else if (e.kind != Wp15Enter.Fade) { Wp15Motion.Complete(e.rt); e.home = e.rt.anchoredPosition; e.moved = true; Wp15Motion.SlideOut(e.rt, Offset(e.kind) * .6f, d, .15f); }
                    entries[i] = e;
                }
                if (!hud) Wp15Sfx.Whoosh(true);
            }
            hideAt = Time.unscaledTime + (Wp15Motion.Reduced ? 0f : .2f);
        }

        void RestoreHomes()
        {
            for (int i = 0; i < entries.Count; i++)
            {
                var e = entries[i]; if (!e.moved) continue;
                if (e.rt) { Wp15Motion.Kill(e.rt); e.rt.anchoredPosition = e.home; e.rt.localScale = Vector3.one; }
                e.moved = false; entries[i] = e;
            }
        }

        protected virtual void Update()
        {
            if (hideAt >= 0f && Time.unscaledTime >= hideAt) { hideAt = -1f; RestoreHomes(); gameObject.SetActive(false); }
        }

        protected static void Go(string action) => Wp15Router.Request(action);
        protected static Action Route(string action) => () => Wp15Router.Request(action);
    }
}
