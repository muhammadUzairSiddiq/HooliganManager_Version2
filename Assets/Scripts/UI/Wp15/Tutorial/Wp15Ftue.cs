using System;
using System.Collections.Generic;
using HooliganManager.NewCity;
using UnityEngine;

namespace HooliganManager.UIKit.Wp15
{
    /// <summary>One FTUE step: teaches one real action and waits for the real result.</summary>
    public sealed class Wp15FtueStep
    {
        public string Goal;            // banner title ("Capture turf")
        public string Instruction;     // banner line ("Tap the flag · hold the street for 10 s")
        public string Line;            // what the leader / commander says (typed)
        public string Waiting;         // coach footer ("Tap the flag")
        public string Result;          // short praise when done
        public string Unlock;          // feature id revealed by this step (Wp15Ftue.IsUnlocked)
        public string ButtonName;      // real UI button to spotlight (GameObject name, searched in active canvases)
        public Func<RectTransform> Button;        // or a direct button
        public Func<Vector3?> WorldTarget;        // or a world point to spotlight (street, flag, group)
        public Func<Vector3?> CameraFocus;        // camera auto-focus on enter (defaults to WorldTarget)
        public Func<bool> Done;                   // the real result
        public Action Enter, Exit;                // set-up (spawn, open a panel) and clean-up
        public TutorialGesture Gesture = TutorialGesture.Tap;
        public float WorldSize = 220f;
        public bool NeedsScene = true;            // false = the step also works outside the scene that started the tutorial (trips, shop)
        public string PrimaryLabel;               // optional card button that performs the real action (Send van, End shift)
        public Action Primary;
        public Action OnHint;                     // idle rescue (re-select the crew, top up cash...): runs with every repeated hint
    }

    /// <summary>
    /// The WP15 FTUE runner shared by the Hooligan and Police tutorials (top mobile strategy style):
    /// story intro → numbered goal banner (n/7) → one real action per step with spotlight, hand and camera focus →
    /// green stamp on the real result → reward modal (coins + gems + badge) → unlocks the next feature.
    /// Skip step / Skip tutorial are always on screen; progress is saved per step so a quit resumes the same step.
    /// Replay: Wp15Ftue.ResetProgress(id) then start again (Settings › Replay tutorial).
    /// </summary>
    public sealed class Wp15Ftue : MonoBehaviour
    {
        public sealed class Config
        {
            public string Id;                         // "hooligan" | "police" (save keys)
            public Wp15Accent Accent;
            public string Speaker, Role, Portrait, KeyArt;
            public Wp15StoryCard[] Story;
            public List<Wp15FtueStep> Steps = new List<Wp15FtueStep>();
            public string Badge, BadgeId, FinalUnlock, FinalUnlockText;
            public Wp15RewardItem[] RewardItems;      // display
            public Action GrantRewards;               // the real grant (EconomyService / police budget)
            public Action<bool> Finished;             // true = completed, false = skipped
            public Func<bool> Alive;                  // false = the scene that owns the steps is gone: stop quietly, keep the saved step
            public bool Light;                        // one-objective progression level: no "Tutorial complete" modal, no skip-all unlocks (Wp15HooliganLevels)
        }

        public static Wp15Ftue Current { get; private set; }
        public static bool Running => Current;
        public static event Action<string> Unlocked;

        const string RealPrefix = "HM_WP15_FTUE_";
        /// <summary>Editor playtests set a QA prefix so a run never touches the player's real tutorial progress.</summary>
        public static string QaPrefix;
        static string Prefix => string.IsNullOrEmpty(QaPrefix) ? RealPrefix : QaPrefix;

        // ---------- QA hooks (editor playtests ftue-hooligan / ftue-police; read-only apart from PressPrimary) ----------
        public int StepIndex => index;
        public int StepCount => cfg != null ? cfg.Steps.Count : 0;
        public Wp15FtueStep CurrentStep => step;
        public RectTransform Spotlit => found;
        public bool Ended => ended;
        public bool Celebrating => doneHold >= 0f;
        /// <summary>Same as tapping the coach card button (Send van, End shift, Open shop, Got it).</summary>
        public void PressPrimary() { if (coach != null) coach.PrimaryPressed?.Invoke(); }
        public static void MarkIntroSeen(string id) => PlayerPrefs.SetInt(Prefix + id + "_intro", 1);
        Config cfg; Wp15Coach coach; Wp15GoalBanner banner; Wp15TypedText typer; bool refocused;
        int index = -1; Wp15FtueStep step; float doneHold = -1f; float searchAt; RectTransform found; bool ended;
        public const float HintSeconds = 20f;     // idle hint, shared by every FTUE (Hooligan levels and Police lessons)
        float hintAt;

        // ---------- progress (PlayerPrefs: never touches the game save) ----------
        public static int SavedStep(string id) => PlayerPrefs.GetInt(Prefix + id + "_step", 0);
        public static bool IsDone(string id) => PlayerPrefs.GetInt(Prefix + id + "_done", 0) == 1;
        public static bool HasBadge(string badgeId) => PlayerPrefs.GetInt(Prefix + "badge_" + badgeId, 0) == 1;
        public static bool IsUnlocked(string feature) => PlayerPrefs.GetInt(Prefix + "unlock_" + feature, 0) == 1;
        public static void ResetProgress(string id) { PlayerPrefs.DeleteKey(Prefix + id + "_step"); PlayerPrefs.DeleteKey(Prefix + id + "_done"); PlayerPrefs.DeleteKey(Prefix + id + "_intro"); PlayerPrefs.Save(); }
        /// <summary>Forgets the saved step and done flag but keeps "intro seen" (a level restarted after a scene change must not replay its story card).</summary>
        public static void ResetStep(string id) { PlayerPrefs.DeleteKey(Prefix + id + "_step"); PlayerPrefs.DeleteKey(Prefix + id + "_done"); PlayerPrefs.Save(); }
        static void Unlock(string feature)
        {
            if (string.IsNullOrEmpty(feature) || IsUnlocked(feature)) return;
            PlayerPrefs.SetInt(Prefix + "unlock_" + feature, 1); Unlocked?.Invoke(feature);
        }

        public static Wp15Ftue Run(Config cfg)
        {
            if (Current) Current.End(false, true);
            var go = new GameObject("WP15 FTUE " + cfg.Id); DontDestroyOnLoad(go);
            var f = go.AddComponent<Wp15Ftue>(); f.cfg = cfg; Current = f;
            f.index = Mathf.Clamp(SavedStep(cfg.Id), 0, Mathf.Max(0, cfg.Steps.Count - 1)) - 1;
            bool introSeen = PlayerPrefs.GetInt(Prefix + cfg.Id + "_intro", 0) == 1;
            if (!introSeen && cfg.Story != null && cfg.Story.Length > 0)
                Wp15StoryIntro.Play(cfg.Speaker, cfg.Role, cfg.Portrait, cfg.KeyArt, cfg.Accent, cfg.Story, () => { if (f) { PlayerPrefs.SetInt(Prefix + cfg.Id + "_intro", 1); f.Begin(); } });
            else f.Begin();
            return f;
        }

        void Begin()
        {
            coach = Wp15Coach.Create("WP15 FTUE coach", 30000, transform);
            coach.SkipStepPressed = () => Advance(true);
            coach.SkipAllPressed = () => End(false);
            coach.PrimaryPressed = () => { if (doneHold >= 0f) doneHold = 0f; else if (step != null && step.Primary != null) step.Primary(); };
            coach.SetSpeaker(Wp15Atlas.Icon(cfg.Accent == Wp15Accent.Police ? "radio" : "crest"));   // 24 Dec developer: emblems, no characters
            banner = Wp15GoalBanner.Create(coach.Safe, cfg.Steps.Count);
            Advance(false);
        }

        void Advance(bool skipped)
        {
            if (step != null) { try { step.Exit?.Invoke(); } catch (Exception e) { Debug.LogException(e); } }
            if (skipped && step != null) Unlock(step.Unlock);
            index++; doneHold = -1f; found = null; searchAt = 0f; refocused = false;
            hintAt = Time.unscaledTime + HintSeconds;
            if (index >= cfg.Steps.Count) { Complete(); return; }
            PlayerPrefs.SetInt(Prefix + cfg.Id + "_step", index); PlayerPrefs.Save();
            step = cfg.Steps[index];
            try { step.Enter?.Invoke(); } catch (Exception e) { Debug.LogException(e); }
            coach.SetStep(index + 1, cfg.Steps.Count, cfg.Accent); banner.Hide();   // 23 Dec coach redo: step pill + dots live in the one coach card
            coach.Gesture = step.Gesture;
            coach.Card(Wp15Coach.CardKind.Do, cfg.Speaker, step.Goal, Instruction(step), step.PrimaryLabel, true, true);
            BindTyper();
            veilState = 0; VeilFor(false);   // Retarget below sets the dim when the step has a target
            coach.SetHand(true);
            var focus = (step.CameraFocus ?? step.WorldTarget)?.Invoke();
            if (focus.HasValue) Focus(focus.Value);
            Retarget();
        }

        /// <summary>Row 2 of the card: ONE instruction line, at most 70 characters (the long story line stays out of the card).</summary>
        static string Instruction(Wp15FtueStep s)
        {
            var t = !string.IsNullOrEmpty(s.Instruction) ? s.Instruction : s.Line ?? "";
            return t.Length <= 70 ? t : t.Substring(0, 69).TrimEnd() + "\u2026";
        }

        void BindTyper()
        {
            var body = coach.BodyText; if (!body) return;
            typer = Wp15TypedText.On(body); typer.Play(Instruction(step));
        }

        void Update()
        {
            if (ended || step == null || coach == null) return;
            if (step.NeedsScene && cfg.Alive != null && !cfg.Alive()) { End(false, true); return; }
            if (doneHold >= 0f)
            {
                doneHold -= Time.unscaledDeltaTime;
                if (doneHold <= 0f) Advance(false);
                return;
            }
            if (Time.unscaledTime >= searchAt) { searchAt = Time.unscaledTime + .25f; Retarget(); }
            bool done = false;
            try { done = step.Done != null && step.Done(); } catch (Exception e) { Debug.LogException(e); }
            if (done) Succeed();
            else if (Time.unscaledTime >= hintAt) { hintAt = Time.unscaledTime + HintSeconds; Hint(); }
        }

        /// <summary>Gentle idle hint: the instruction line types again, the card pulses, the target is searched again and the hand shows. Repeats every 20 s until the step is done.</summary>
        void Hint()
        {
            try { step.OnHint?.Invoke(); } catch (Exception e) { Debug.LogException(e); }
            BindTyper(); coach.SetHand(true); Retarget();
            if (coach.Safe) Wp15Motion.Punch(coach.Safe, 1.04f);
        }

        void Retarget()
        {
            if (step.Button != null)
            {
                var b = step.Button(); if (b) { if (b != found) { found = b; coach.Target(b); } VeilFor(true); return; }
                // 23 Dec: the step says "no button now" (e.g. PATROL already armed): drop the stale spotlight, or a second tap on it disarms the order (ftue-police stuck at Patrol)
                if (string.IsNullOrEmpty(step.ButtonName)) found = null;
            }
            if (!string.IsNullOrEmpty(step.ButtonName))
            {
                if (!found || !found.gameObject.activeInHierarchy) found = FindButton(step.ButtonName);
                if (found) { coach.Target(found); VeilFor(true); return; }
            }
            var w = step.WorldTarget?.Invoke();
            if (w.HasValue)
            {
                coach.TargetWorldPoint(w.Value, step.WorldSize);
                if (coach.TargetUnderCard && !refocused) { refocused = true; Focus(w.Value); }   // never under the card: pan once; the coach docks the card at the bottom if it stays under
                VeilFor(true);
                return;
            }
            coach.ClearTarget(); VeilFor(false);
        }

        /// <summary>unity-lane 23 Dec: with no target the 0.55 veil dimmed the whole screen with no hole (steps 3 and 5). Dim only around a real target; light tint otherwise.</summary>
        void VeilFor(bool hasTarget)
        {
            int want = hasTarget ? 1 : 2; if (veilState == want) return; veilState = want;
            coach.Veil(Wp15VeilMode.Soft, hasTarget ? .55f : .18f, false, true);
        }
        int veilState;

        /// <summary>
        /// Real button for a step, 4x per second while a step waits. Order: TutorialAnchor id (city HUD, matchday, minimap:
        /// "firm.home", "firm.recruit", "world.matchday"...), then uGUI Selectable by name ("TeamA", PoliceHud "Button PATROL"),
        /// then WP15 buttons ("Btn_&lt;label&gt;", "IconBtn_&lt;name&gt;": Wp15Button is not a Selectable).
        /// </summary>
        public static RectTransform FindButton(string name)
        {
            if (string.IsNullOrEmpty(name)) return null;
            var tagged = TutorialAnchor.Find(name);
            if (tagged) return (RectTransform)tagged.transform;
            foreach (var b in FindObjectsByType<UnityEngine.UI.Selectable>(FindObjectsInactive.Exclude))
                if (b.name == name || b.name == "Button " + name) return (RectTransform)b.transform;
            foreach (var b in FindObjectsByType<Wp15Button>(FindObjectsInactive.Exclude))
                if (b.name == "Btn_" + name || b.name == "IconBtn_" + name) return (RectTransform)b.transform;
            return null;
        }

        void Succeed()
        {
            Unlock(step.Unlock);
            banner.Complete();
            GameFeedback.Emit(GameFeedbackEvent.TaskComplete);
            coach.SetHand(false); coach.Veil(Wp15VeilMode.None);
            coach.Card(Wp15Coach.CardKind.Result, cfg.Speaker, step.Goal + " \u2713", string.IsNullOrEmpty(step.Result) ? "Done." : step.Result, null, false, false);
            BindTyperText(step.Result);
            doneHold = 1.4f;
        }

        void BindTyperText(string text)
        {
            var body = coach.BodyText; if (!body || string.IsNullOrEmpty(text)) return;
            typer = Wp15TypedText.On(body); typer.Play(text);
        }

        void Complete()
        {
            step = null; banner.Hide(); coach.Hide();
            if (cfg.Light)
            {
                try { cfg.GrantRewards?.Invoke(); } catch (Exception e) { Debug.LogException(e); }
                PlayerPrefs.SetInt(Prefix + cfg.Id + "_done", 1); PlayerPrefs.DeleteKey(Prefix + cfg.Id + "_step"); PlayerPrefs.Save();
                GameFeedback.Emit(GameFeedbackEvent.Reward);
                End(true); return;
            }
            Unlock(cfg.FinalUnlock);
            if (!string.IsNullOrEmpty(cfg.BadgeId)) PlayerPrefs.SetInt(Prefix + "badge_" + cfg.BadgeId, 1);
            try { cfg.GrantRewards?.Invoke(); } catch (Exception e) { Debug.LogException(e); }
            PlayerPrefs.SetInt(Prefix + cfg.Id + "_done", 1); PlayerPrefs.DeleteKey(Prefix + cfg.Id + "_step"); PlayerPrefs.Save();
            GameFeedback.Emit(GameFeedbackEvent.Reward);
            Wp15Result.Show(new Wp15ResultSpec
            {
                victory = true, title = "Tutorial complete",
                subtitle = (cfg.Accent == Wp15Accent.Police ? "Police" : "Hooligan") + " tutorial · " + cfg.Steps.Count + " of " + cfg.Steps.Count + " steps · badge " + cfg.Badge,
                mode = cfg.Accent == Wp15Accent.Police ? Wp15HudMode.Police : Wp15HudMode.Hooligan,
                stats = new[] { ("Badge", cfg.Badge), ("New", cfg.FinalUnlockText) },
                rewards = cfg.RewardItems,
                onContinue = () => End(true),
            });
        }

        /// <summary>Ends the tutorial. Skipping counts as done (no reward), so it never blocks play; Settings › Replay restarts it.</summary>
        public void End(bool completed, bool silent = false)
        {
            if (ended) return; ended = true;
            if (step != null) { try { step.Exit?.Invoke(); } catch (Exception e) { Debug.LogException(e); } }
            if (!completed && !silent)
            {
                PlayerPrefs.SetInt(Prefix + cfg.Id + "_done", 1); PlayerPrefs.DeleteKey(Prefix + cfg.Id + "_step");
                foreach (var s in cfg.Steps) Unlock(s.Unlock);
                Unlock(cfg.FinalUnlock); PlayerPrefs.Save();
            }
            if (Current == this) Current = null;
            if (!silent) { try { cfg.Finished?.Invoke(completed); } catch (Exception e) { Debug.LogException(e); } }
            Destroy(gameObject);
        }

        void OnDestroy() { if (Current == this) Current = null; }

        /// <summary>Camera auto-focus: new-city rig first (Police + new city), then the legacy touch camera.</summary>
        public static void Focus(Vector3 point)
        {
            var rig = CityCameraRig.Instance;
            if (rig)
            {   // 23 Dec: the target lands in the lower-middle of the screen (36% up), never under the top coach card
                if (rig.GroundPoint(new Vector2(Screen.width * .5f, Screen.height * .5f), out var mid) && rig.GroundPoint(new Vector2(Screen.width * .5f, Screen.height * .36f), out var low))
                { var off = mid - low; off.y = 0f; if (off.sqrMagnitude < 60f * 60f) point += off; }
                rig.FocusOn(point); return;
            }
            if (CameraPanTouchOnly.Instance) CameraPanTouchOnly.Instance.FocusOn(point);
        }
    }
}
