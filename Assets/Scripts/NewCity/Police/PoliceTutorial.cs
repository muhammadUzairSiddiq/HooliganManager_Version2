using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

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
        Canvas canvas; RectTransform card, frame; Text titleText, bodyText, stepText; Button okButton, skipStepButton, skipAllButton, vanButton, endButton; Text okText;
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
            if (canvas) canvas.gameObject.SetActive(false);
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
                    if (vanButton) vanButton.gameObject.SetActive(index == 5 && op.Vans.Any(v => v && !v.Gone && !v.Driving && v.Count > 0));
                    if (endButton) endButton.gameObject.SetActive(index == 6 && !op.Finished);
                }
            }
            else if (mode == Mode.Result && Time.unscaledTime >= resultUntil) NextStep();
            else if (mode == Mode.Reading && index == 0 && op.Stage != PoliceOperation.Phase.Briefing) { }   // briefing already deployed: nothing to wait for
            UpdateFrame();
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
            if (canvas) Destroy(canvas.gameObject);
        }

        // ------------------------------------------------------------------ UI

        void BuildUi()
        {
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var cgo = new GameObject("Police Tutorial Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            cgo.transform.SetParent(transform, false);
            canvas = cgo.GetComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 60;
            var sc = cgo.GetComponent<CanvasScaler>(); sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; sc.referenceResolution = new Vector2(1920, 1080); sc.matchWidthOrHeight = .5f;
            var safe = new GameObject("SafeArea", typeof(RectTransform), typeof(HooliganManager.UIKit.SafeAreaFitter)); safe.transform.SetParent(cgo.transform, false);
            var srt = (RectTransform)safe.transform; srt.anchorMin = Vector2.zero; srt.anchorMax = Vector2.one; srt.offsetMin = srt.offsetMax = Vector2.zero;

            card = Box("Card", srt, new Vector2(.5f, 1), new Vector2(0, -150), new Vector2(820, 300), new Color(.04f, .06f, .08f, .92f));
            stepText = Txt(card, font, 20, TextAnchor.UpperLeft, new Vector2(20, -12), new Vector2(780, 26)); stepText.color = new Color(1f, .68f, .1f);
            titleText = Txt(card, font, 32, TextAnchor.UpperLeft, new Vector2(20, -40), new Vector2(780, 44)); titleText.fontStyle = FontStyle.Bold;
            bodyText = Txt(card, font, 24, TextAnchor.UpperLeft, new Vector2(20, -90), new Vector2(780, 130));
            (okButton, okText) = Btn(card, font, "GOT IT", new Vector2(.5f, 0), new Vector2(-230, 14), new Vector2(240, 64), OkTap);
            (skipStepButton, _) = Btn(card, font, "SKIP STEP", new Vector2(.5f, 0), new Vector2(40, 14), new Vector2(200, 64), SkipStep);
            (skipAllButton, _) = Btn(card, font, "SKIP ALL", new Vector2(.5f, 0), new Vector2(260, 14), new Vector2(180, 64), SkipAll);
            (vanButton, _) = Btn(srt, font, "SEND VAN", new Vector2(1, .5f), new Vector2(-16, -150), new Vector2(220, 80), () => { foreach (var v in op.Vans.ToList()) if (v && v.Count > 0 && !v.Driving) op.SendVan(v); });
            (endButton, _) = Btn(srt, font, "END SHIFT", new Vector2(1, .5f), new Vector2(-16, -150), new Vector2(220, 80), () => op.Finish(false));
            vanButton.gameObject.SetActive(false); endButton.gameObject.SetActive(false);
            frame = Box("Highlight", srt, new Vector2(0, 0), Vector2.zero, new Vector2(10, 10), new Color(0, 0, 0, 0));
            var amber = new Color(1f, .68f, .1f, 1f);   // four bars (an Outline effect on a transparent image would not draw)
            Bar(frame, new Vector2(0, 1), new Vector2(1, 1), new Vector2(.5f, 1), new Vector2(0, 6), amber); Bar(frame, new Vector2(0, 0), new Vector2(1, 0), new Vector2(.5f, 0), new Vector2(0, 6), amber);
            Bar(frame, new Vector2(0, 0), new Vector2(0, 1), new Vector2(0, .5f), new Vector2(6, 0), amber); Bar(frame, new Vector2(1, 0), new Vector2(1, 1), new Vector2(1, .5f), new Vector2(6, 0), amber);
            frame.GetComponent<Image>().raycastTarget = false; frame.gameObject.SetActive(false);
        }

        static void Bar(RectTransform parent, Vector2 aMin, Vector2 aMax, Vector2 pivot, Vector2 size, Color c)
        {
            var go = new GameObject("Bar", typeof(RectTransform), typeof(Image)); go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform; rt.anchorMin = aMin; rt.anchorMax = aMax; rt.pivot = pivot; rt.anchoredPosition = Vector2.zero; rt.sizeDelta = size;
            var im = go.GetComponent<Image>(); im.color = c; im.raycastTarget = false;
        }

        void Refresh()
        {
            if (!card) return;
            var s = steps[Mathf.Clamp(index, 0, steps.Count - 1)];
            stepText.text = $"POLICE TUTORIAL · STEP {index + 1} OF {steps.Count}";
            titleText.text = mode == Mode.Result ? "DONE: " + s.Title : s.Title;
            bodyText.text = mode == Mode.Reading ? s.Read : mode == Mode.Result ? s.Result : s.Goal;
            okButton.gameObject.SetActive(mode == Mode.Reading);
            skipStepButton.gameObject.SetActive(mode != Mode.Result);
            skipAllButton.gameObject.SetActive(mode == Mode.Reading);
            var rt = card; rt.sizeDelta = new Vector2(820, mode == Mode.Reading ? 330 : mode == Mode.Doing ? 210 : 150);
            ((RectTransform)bodyText.transform).sizeDelta = new Vector2(780, mode == Mode.Reading ? 160 : 70);
            ((RectTransform)skipStepButton.transform).anchoredPosition = mode == Mode.Reading ? new Vector2(40, 14) : new Vector2(0, 14);
            ((RectTransform)skipStepButton.transform).anchorMin = ((RectTransform)skipStepButton.transform).anchorMax = mode == Mode.Reading ? new Vector2(.5f, 0) : new Vector2(.5f, 0);
        }

        void UpdateFrame()
        {
            if (!frame) return;
            Button target = null;
            if (!string.IsNullOrEmpty(highlightName))
                foreach (var b in FindObjectsByType<Button>()) if (b && b.name == highlightName && b.gameObject.activeInHierarchy && !b.transform.IsChildOf(canvas.transform)) { target = b; break; }
            if (!target) { frame.gameObject.SetActive(false); return; }
            var c = new Vector3[4]; ((RectTransform)target.transform).GetWorldCorners(c);
            float k = 1f / canvas.scaleFactor; float pulse = 1f + .06f * Mathf.Sin(Time.unscaledTime * 6f);
            var size = new Vector2(c[2].x - c[0].x, c[2].y - c[0].y) * k;
            frame.gameObject.SetActive(true);
            frame.anchorMin = frame.anchorMax = Vector2.zero; frame.pivot = Vector2.zero;
            frame.sizeDelta = size * pulse; frame.anchoredPosition = new Vector2(c[0].x, c[0].y) * k - (size * (pulse - 1f)) * .5f;
        }

        static RectTransform Box(string name, Transform parent, Vector2 anchor, Vector2 pos, Vector2 size, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image)); go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform; rt.anchorMin = rt.anchorMax = anchor; rt.pivot = anchor; rt.anchoredPosition = pos; rt.sizeDelta = size;
            go.GetComponent<Image>().color = color; return rt;
        }

        static Text Txt(RectTransform parent, Font font, int size, TextAnchor align, Vector2 pos, Vector2 box)
        {
            var go = new GameObject("Text", typeof(RectTransform), typeof(Text)); go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform; rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0, 1); rt.anchoredPosition = pos; rt.sizeDelta = box;
            var t = go.GetComponent<Text>(); t.font = font; t.fontSize = size; t.alignment = align; t.color = Color.white; t.supportRichText = true; t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Truncate; return t;
        }

        static (Button, Text) Btn(Transform parent, Font font, string label, Vector2 anchor, Vector2 pos, Vector2 size, UnityEngine.Events.UnityAction act)
        {
            var go = new GameObject("Tutorial " + label, typeof(RectTransform), typeof(Image), typeof(Button)); go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform; rt.anchorMin = rt.anchorMax = anchor; rt.pivot = new Vector2(.5f, 0); rt.anchoredPosition = pos; rt.sizeDelta = size;
            go.GetComponent<Image>().color = new Color(.16f, .2f, .24f, 1f); go.GetComponent<Button>().onClick.AddListener(act);
            var t = Txt(rt, font, 26, TextAnchor.MiddleCenter, Vector2.zero, size); t.text = label; t.fontStyle = FontStyle.Bold;
            var trt = (RectTransform)t.transform; trt.anchorMin = Vector2.zero; trt.anchorMax = Vector2.one; trt.offsetMin = trt.offsetMax = Vector2.zero;
            return (go.GetComponent<Button>(), t);
        }
    }
}
