using UnityEngine;

namespace HooliganManager.UIKit.Wp15
{
    /// <summary>
    /// WP15 visuals for <see cref="FirstSessionGuide"/> (the 6 soft Hooligan lessons after the guided tutorial: select, move, group,
    /// split, build HQ, train). The lesson rules stay in FirstSessionGuide.TryLesson; this replaces its Outline glow and the 3D
    /// "TAP THIS STREET" world label (mobile rule: no 3D world text) with a slim coach strip, a gold ring + hand on the REAL control,
    /// and a screen-space ring + hand on the suggested street. No veil: the player keeps full control (this guide never blocks).
    /// </summary>
    public sealed class Wp15FirstSessionCoach : MonoBehaviour
    {
        public static Wp15FirstSessionCoach Instance { get; private set; }
        public static bool Active => Instance && Instance.isActiveAndEnabled;

        ModernCityHud hud; RectTransform frame; Wp15Coach coach; float next; int shownStep = -1; string shownText;

        /// <summary>Called from FirstSessionGuide.Ensure (one-line patch).</summary>
        public static void Attach(ModernCityHud owner, RectTransform root)
        {
            var c = owner.GetComponent<Wp15FirstSessionCoach>(); if (!c) c = owner.gameObject.AddComponent<Wp15FirstSessionCoach>();
            c.hud = owner; c.frame = root;
        }

        void Awake() { Instance = this; }
        void OnDestroy() { if (Instance == this) Instance = null; if (coach) Destroy(coach.gameObject); }

        void Update()
        {
            if (Time.unscaledTime < next) return; next = Time.unscaledTime + .15f;   // same cadence as FirstSessionGuide
            var d = GameManager.Data;
            if (GuidedCityTutorial.BlocksInput || !frame || !FirstSessionGuide.TryLesson(d, out var lesson)) { Hide(); return; }
            if (!coach)
            {
                coach = Wp15Coach.Create("WP15 First Session Coach", 25);
                coach.Veil(Wp15VeilMode.None);
                coach.PrimaryPressed = () => { var g = FirstSessionGuide.Instance; if (g) g.Guide(); };
                coach.SkipStepPressed = () => { if (GameManager.Data != null) { GameManager.Data.FirstSessionCoachHidden = true; GameManager.Save(); } Hide(); };
            }
            if (!coach.Canvas.gameObject.activeSelf) coach.Show();
            if (lesson.step != shownStep || !string.Equals(lesson.text, shownText))
            {
                if (lesson.step != shownStep && shownStep > 0) Wp15Motion.Punch(coach.Primary.transform as RectTransform, 1.1f);
                shownStep = lesson.step; shownText = lesson.text; coach.UnlockDock();
                coach.Card(Wp15Coach.CardKind.Compact, null, lesson.title, lesson.text, Title(lesson.button), true, false);
                coach.SkipStepButton.SetLabel("Hide");
            }
            // ring + hand: the street during the move lesson, otherwise the real HUD control
            var guide = FirstSessionGuide.Instance;
            if (lesson.step == 2 && guide && guide.SuggestedStreetVisible) { coach.Gesture = TutorialGesture.Tap; coach.TargetWorldPoint(guide.SuggestedStreetPoint, 170f); }
            else
            {
                string path = lesson.target == "CrewAccess" ? "SelectionCoach/CrewAccess" : lesson.target;
                var t = frame.Find(path) as RectTransform;
                if (t && t.gameObject.activeInHierarchy) coach.Target(t); else coach.ClearTarget();
            }
        }

        void Hide() { if (coach && coach.Canvas.gameObject.activeSelf) coach.Hide(); shownStep = -1; }

        static string Title(string s) => string.IsNullOrEmpty(s) ? null : char.ToUpperInvariant(s[0]) + s.Substring(1).ToLowerInvariant();
    }
}
