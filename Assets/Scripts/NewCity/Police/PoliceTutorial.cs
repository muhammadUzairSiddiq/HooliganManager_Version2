using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using HooliganManager.UIKit.Wp15;

namespace HooliganManager.NewCity.Police
{
    /// <summary>
    /// 22 Dec, M3 checklist 3 "Police tutorial (about 7 steps, real buttons only)". Runs inside mission 1 (First Shift, A1) the first time
    /// Police mode is played, or on demand from Settings (<see cref="RequestReplay"/>). Every step: an instruction card that PAUSES the game
    /// (GOT IT resumes), then the game runs and the tutorial WAITS for the real action and its real result (selection, order, claim, cuffs,
    /// prisoner in the van, booking, end of shift). A pulsing frame sits on the real button. Each step has SKIP STEP; the card has SKIP TUTORIAL.
    /// Nothing is simulated: the tutorial only watches <see cref="PoliceOperation"/> and spawns one stationary offender for the call step.
    /// Progress is stored in the Police save only (<c>tutorialDone</c>), never in the Hooligan save.
    /// </summary>
    public sealed class PoliceTutorial : MonoBehaviour
    {
        const string ReplayKey = "HM_PoliceTutorialReplay";
        public static PoliceTutorial Instance { get; private set; }
        public static void RequestReplay() { PlayerPrefs.SetInt(ReplayKey, 1); PlayerPrefs.Save(); }
        /// <summary>Settings "Replay Police tutorial": flag + start mission 1 (call inside NewCity_Persistent).</summary>
        public static void ReplayNow() { RequestReplay(); PoliceMode.RunMission(1); }
        public static bool ReplayRequested => PlayerPrefs.GetInt(ReplayKey, 0) == 1;

        /// <summary>True when this operation should start the tutorial (mission 1 on A1, first time or replay).</summary>
        public static bool Wanted(PoliceOperation op) =>
            op && op.Career != null && op.MissionNo == 1 && op.Area == CityAreaId.A1_MarketStreet && (ReplayRequested || (!op.Career.tutorialDone && !SimRandom.Deterministic && string.IsNullOrEmpty(PoliceSave.OverridePath)));   // automated runs (seeded or isolated save) never get the tutorial unless replay is requested

        public static PoliceTutorial Attach(PoliceOperation op, Transform root)
        {
            if (HooliganManager.UIKit.Wp15.Wp15PoliceFtue.TryStart(op, root)) return null;   // 23 Dec: WP15 FTUE (story intro, goal banner, 7 real steps, reward); Enabled=false brings this flow back
            var go = new GameObject("Police Tutorial"); go.transform.SetParent(root, false);
            var t = go.AddComponent<PoliceTutorial>(); t.op = op; t.Begin(); return t;
        }

        sealed class Step
        {
            public string Title, Read, Goal, Result, Button; public Func<bool> Done; public Action Enter;
        }

        PoliceOperation op; readonly List<Step> steps = new List<Step>();
        int index = -1; enum Mode { Reading, Doing, Result, Finished }
        Mode mode = Mode.Finished; float resultUntil; float savedScale = 1f; bool paused;
        CrowdPerson offender; Transform root;
        Wp15PoliceTutorialView view;   // 23 Dec: WP15 hand-holding view (dim veil, ring + hand on the real button, coach card)
        string highlightName; float lastStepAt;
        bool orderedPatrol;
        public int StepIndex => index; public int StepCount => steps.Count; public string CurrentTitle => index >= 0 && index < steps.Count ? steps[index].Title : "";
        public bool Active => mode != Mode.Finished;
        public string Log = "";

        void Begin()
        {
            Instance = this; root = transform.parent;
            op.OnOrder += (t, task) => { if (task == TeamTask.Patrol) orderedPatrol = true; };
            steps.Add(new Step
            {
                Title = "SELECT YOUR TEAM", Button = "DEPLOY",
                Read = "You are the police commander. You give orders to TEAMS; the officers carry them out on their own.\n\nTap DEPLOY on the briefing card, then tap TEAM A on the left to select it.",
                Goal = "Tap DEPLOY, then tap TEAM A.", Result = "Team A is selected. Its ring and task bar show.",
                Done = () => op.Stage != PoliceOperation.Phase.Briefing && op.Selected != null
            });
            steps.Add(new Step
            {
                Title = "SEND THEM ON PATROL", Button = "PATROL",
                Read = "A patrol team walks an area and calms trouble before it starts.\n\nTap PATROL on the bottom bar, then tap a spot on the street. One arrow shows where they go.",
                Goal = "Tap PATROL, then tap the street.", Result = "Patrol ordered. You can change any order at any time.",
                Done = () => orderedPatrol
            });
            steps.Add(new Step
            {
                Title = "RESPOND TO A CALL", Button = "",
                Read = "Calls appear in the EVENT FEED and as a marker in the world. A man is causing trouble nearby.\n\nTap ARREST on the bottom bar, then tap him (or tap him and choose ARREST). The team you selected goes.",
                Goal = "Tap ARREST, then tap the man.", Result = "Officers are on their way to him.",
                Enter = () => offender = PoliceScenarios.TutorialOffender(op, root),
                Done = () => offender && (op.Claimed(offender) || !offender.Arrestable)
            });
            steps.Add(new Step
            {
                Title = "THE ARREST", Button = "FOLLOW",
                Read = "Watch it happen: the officers approach, take him down and cuff him. Press FOLLOW to keep the camera on the team.",
                Goal = "Wait for the cuffs.", Result = "Arrested. One officer now walks him away.",
                Done = () => offender && offender.Current >= CrowdPerson.State.Cuffed
            });
            steps.Add(new Step
            {
                Title = "ESCORT TO THE VAN", Button = "",
                Read = "The arresting officer walks the prisoner to the van and puts him in the cage. That officer is busy meanwhile, so the team covers less ground: that is the trade-off.",
                Goal = "Wait until he is in the van.", Result = "He is in the van's cage.",
                Done = () => offender && offender.Current >= CrowdPerson.State.InVan
            });
            steps.Add(new Step
            {
                Title = "BOOK HIM AT THE STATION", Button = "SEND VAN",
                Read = "A van leaves when it is full, or when you press SEND VAN. At the station each prisoner is booked if a cell is free, otherwise released on bail.",
                Goal = "Press SEND VAN and wait for the booking.", Result = "Booked. That counts towards your grade and career XP.",
                Done = () => op.Booked + op.Bailed >= 1
            });
            steps.Add(new Step
            {
                Title = "END OF SHIFT", Button = "END SHIFT",
                Read = "The shift ends when the clock runs out. Your grade (A to D) comes from Public Order, your goals and how little force you used. Keep an eye on the Public Order bar: at zero the operation is lost and you retry.",
                Goal = "Let the clock run out, or press END SHIFT.", Result = "Shift report. Tutorial complete.",
                Done = () => op.Finished
            });
            BuildUi();
            NextStep();
        }

        // ------------------------------------------------------------------ flow

        void NextStep()
        {
            index++; lastStepAt = Time.unscaledTime;
            if (index >= steps.Count) { Complete(); return; }
            var s = steps[index];
            try { s.Enter?.Invoke(); } catch (Exception e) { Debug.LogException(e); }
            mode = Mode.Reading; SetPause(true); highlightName = null;
            Log += $"step {index + 1} {s.Title}\n";
            Refresh();
        }

        void SetPause(bool on)
        {
            if (on && !paused) { savedScale = Time.timeScale <= 0f ? 1f : Time.timeScale; Time.timeScale = 0f; paused = true; }
            else if (!on && paused) { Time.timeScale = savedScale; paused = false; }
        }

        void OkTap() { if (mode != Mode.Reading) return; mode = Mode.Doing; SetPause(false); highlightName = HighlightFor(steps[index]); Refresh(); }
        void SkipStep() { if (mode == Mode.Finished) return; Log += $"skip {index + 1}\n"; SetPause(false); NextStep(); }
        void SkipAll() { Log += "skip all\n"; Complete(); }

        void Complete()
        {
            mode = Mode.Finished; SetPause(false);
            if (op && op.Career != null) { op.Career.tutorialDone = true; PoliceSave.Save(op.Career); }
            PlayerPrefs.DeleteKey(ReplayKey);
            if (view) view.Hide();
            Log += "complete\n";
        }

        void Update()
        {
            if (mode == Mode.Finished || !op) return;
            if (mode == Mode.Doing)
            {
                var s = steps[index];
                if (s.Done != null && s.Done()) { mode = Mode.Result; resultUntil = Time.unscaledTime + 2.2f; highlightName = null; Refresh(); }
                else
                {
                    highlightName = HighlightFor(s);
                    // SEND VAN / END SHIFT are tutorial buttons (the game has no SEND VAN control on the HUD yet)
                    if (view) view.SetActionButtons(index == 5 && VanReady(), index == 6 && !op.Finished);
                }
            }
            else if (mode == Mode.Result && Time.unscaledTime >= resultUntil) NextStep();
            else if (mode == Mode.Reading && index == 0 && op.Stage != PoliceOperation.Phase.Briefing) { }   // briefing already deployed: nothing to wait for
            if (view) view.SetTargetButton(mode == Mode.Doing ? highlightName : null);
        }

        string HighlightFor(Step s)
        {
            if (index == 0) return op.Stage == PoliceOperation.Phase.Briefing ? "Button DEPLOY" : "TeamA";
            if (index == 1) return op.Selected ? "Button PATROL" : "TeamA";
            if (index == 2) return op.Selected ? "Button ARREST" : "TeamA";
            if (index == 3) return "Follow";
            return null;
        }

        void OnDestroy()
        {
            SetPause(false);
            if (Instance == this) Instance = null;
            if (view) Destroy(view.gameObject);
        }

        // ------------------------------------------------------------------ UI

        void BuildUi()
        {
            view = Wp15PoliceTutorialView.Create(transform, OkTap, SkipStep, SkipAll, SendVans, () => op.Finish(false));
        }

        bool VanReady()
        {
            var vans = op.Vans;   // plain loop: no LINQ/closure allocation every frame
            for (int i = 0; i < vans.Count; i++) { var v = vans[i]; if (v && !v.Gone && !v.Driving && v.Count > 0) return true; }
            return false;
        }

        void SendVans() { foreach (var v in op.Vans.ToList()) if (v && v.Count > 0 && !v.Driving) op.SendVan(v); }

        void Refresh()
        {
            if (!view) return;
            var s = steps[Mathf.Clamp(index, 0, steps.Count - 1)];
            if (mode == Mode.Reading) view.ShowRead(index, steps.Count, s.Title, s.Read);
            else if (mode == Mode.Doing) view.ShowDo(index, steps.Count, s.Title, s.Goal, index == 3 || index == 4);   // arrest + escort: watch, do not tap
            else if (mode == Mode.Result) view.ShowResult(index, steps.Count, "Done: " + s.Title, s.Result);
            // steps 3-5 follow the tutorial offender with a screen-space pin (call, arrest, escort)
            view.SetWorldPin(index >= 2 && index <= 4 && offender && mode != Mode.Result ? offender.transform : null, index == 2 ? "arrest" : "escort");
        }
    }
}
