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
        struct Entry { public RectTransform rt; public Wp15Enter kind; public float delay; }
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
            hideAt = -1f; gameObject.SetActive(true);
            group.alpha = 1f; group.blocksRaycasts = true; ((RectTransform)transform).localScale = Vector3.one;
            Wp15Motion.Open((RectTransform)transform, group, 0f, .97f);   // 23 Dec juice: whole screen scale-punch + fade in
            if (!(this is Wp15RtsHud)) Wp15Juice.Wipe(HooliganManager.NewCity.Police.PoliceMode.Active);   // 24 Dec flair: diagonal team-colour wipe on screen changes
            for (int i = 0; i < entries.Count; i++) Play(entries[i]);
            OnShown();
        }

        protected virtual void OnShown() { }

        static void Play(Entry e)
        {
            switch (e.kind)
            {
                case Wp15Enter.Pop: Wp15Motion.Pop(e.rt, e.delay); break;
                case Wp15Enter.SlideLeft: Wp15Motion.SlideIn(e.rt, new Vector2(-260, 0), e.delay); break;
                case Wp15Enter.SlideRight: Wp15Motion.SlideIn(e.rt, new Vector2(260, 0), e.delay); break;
                case Wp15Enter.SlideUp: Wp15Motion.SlideIn(e.rt, new Vector2(0, -200), e.delay); break;
                case Wp15Enter.SlideDown: Wp15Motion.SlideIn(e.rt, new Vector2(0, 160), e.delay); break;
                default: var g = Wp15Ui.Group(e.rt); Wp15Motion.FadeTo(g, 0f, 1f, Wp15Motion.SlideTime, e.delay); break;
            }
        }

        public virtual void Hide()
        {
            if (!gameObject.activeSelf) return;
            group.blocksRaycasts = false;
            Wp15Motion.FadeTo(group, group.alpha, 0f, .16f);
            hideAt = Time.unscaledTime + (Wp15Motion.Reduced ? 0f : .17f);
        }

        protected virtual void Update()
        {
            if (hideAt >= 0f && Time.unscaledTime >= hideAt) { hideAt = -1f; gameObject.SetActive(false); }
        }

        protected static void Go(string action) => Wp15Router.Request(action);
        protected static Action Route(string action) => () => Wp15Router.Request(action);
    }
}
