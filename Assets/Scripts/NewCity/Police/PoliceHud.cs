using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace HooliganManager.NewCity.Police
{
    /// <summary>
    /// WP10 P13 HUD (design section 10) on one canvas: operation card and Public Order meter (top centre), radio bark,
    /// objectives and event feed (top left), resources and FOLLOW (top right), team cards (left), the task bar or the
    /// context bar (bottom centre), order toasts and the report card. Also the tap input of section 4: a tap picks the
    /// nearest marker, person, officer or group tag within 5% of the screen height; a drag pans (CityCameraRig) and
    /// never selects. The tactical map is not built yet.
    /// </summary>
    public sealed class PoliceHud : MonoBehaviour
    {
        PoliceOperation op;
        float orderAt = -10f, seenToastUntil = -1f, quietToastUntil = -2f;
        void OrderPing(PoliceTeam team, TeamTask task)
        {
            if (!this || !team) return;
            orderAt = Time.time;
            HooliganManager.UIKit.Wp15.Wp15WorldPing.Ping(null, team.Centre, HooliganManager.UIKit.Wp15.Wp15HudBridge.Icon(task), HooliganManager.UIKit.Wp15.Wp15Theme.Current.police);
        }
        void OnDestroy() { if (op) op.OnOrder -= OrderPing; }
        Canvas canvas;
        RectTransform root;
        Font font;
        Text cardText, cardSubText, orderText, radioText, objectivesText, feedText, resourcesText, toastText, contextRead, reportText, followText;
        Image orderFill;
        GameObject radioPanel, taskBar, contextBar, reportPanel, toastPanel, briefPanel; HooliganManager.UIKit.Wp15.Wp15Button deployButton;
        Text briefText;
        (Button b, Text t) nextButton;

        /// <summary>22 Dec: NEXT MISSION / NEXT SHIFT / REPLAY on the report card (campaign progress is in the Police save).</summary>
        public int NextTarget()
        {
            int cur = op.MissionNo; var c = op.Career;
            if (cur == 0) return 0;
            if (cur >= PoliceLessons.First) { if (op.Failed || c == null) return cur; return c.lesson >= 7 && PoliceLessons.NextLater(c) == null ? Mathf.Clamp(c.mission, 1, PoliceCampaign.All.Length) : PoliceLessons.First + c.lesson; }   // 23 Dec: next lesson, then the campaign
            if (c != null && !op.Failed && c.mission > cur) return cur + 1 > PoliceCampaign.All.Length ? 0 : cur + 1;
            return cur;
        }
        public void NextTap() { PoliceMode.RunMission(NextTarget()); }
        readonly List<(Button b, Text t, PoliceTeam team, Image bar)> cards = new List<(Button, Text, PoliceTeam, Image)>();
        readonly List<(Button b, Text t, TeamTask task)> taskButtons = new List<(Button, Text, TeamTask)>();
        readonly List<(Button b, Text t)> contextButtons = new List<(Button, Text)>();
        readonly Dictionary<Text, string> shown = new Dictionary<Text, string>();
        Vector2 pressAt; float pressTime; bool pressing; bool pressOverUi;
        public int Taps { get; private set; }
        public string LastPick { get; private set; } = "";

        static readonly Color Panel = new Color(.04f, .06f, .08f, .78f);
        static readonly Color Green = new Color(.36f, 1f, .32f);
        static readonly Color Amber = new Color(1f, .68f, .1f);
        static readonly Color Red = new Color(1f, .2f, .16f);

        public void Bind(PoliceOperation operation)
        {
            op = operation;
            Build();
        }

        // ------------------------------------------------------------------ build

        void Build()
        {
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var cgo = new GameObject("Police HUD (WP10)", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            cgo.transform.SetParent(transform, false);
            canvas = cgo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 40;
            var scaler = cgo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; scaler.referenceResolution = new Vector2(1920, 1080); scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;   // 24 Dec responsive: match .5 cut the edges on wide phones and iPads; Expand keeps the whole 1920x1080 frame on screen
            // WP14 req 7: every panel is anchored to a corner or edge of the SafeArea (notch / home bar), not the raw canvas
            var safeGo = new GameObject("SafeArea", typeof(RectTransform), typeof(HooliganManager.UIKit.SafeAreaFitter));
            safeGo.transform.SetParent(cgo.transform, false);
            var safeRt = (RectTransform)safeGo.transform; safeRt.anchorMin = Vector2.zero; safeRt.anchorMax = Vector2.one; safeRt.offsetMin = safeRt.offsetMax = Vector2.zero;
            root = safeRt;
            if (!EventSystem.current)
            {
                var es = new GameObject("EventSystem", typeof(EventSystem), typeof(UnityEngine.InputSystem.UI.InputSystemUIInputModule));
                es.transform.SetParent(transform, false);
            }

            // top centre: operation card + Public Order
            var card = PanelAt("Operation card", new Vector2(.5f, 1), new Vector2(0, -14), new Vector2(760, 112));
            // 20 Dec: title and clock on line 1 (best fit, one line), the operation card on its own smaller line 2; one long
            // line overflowed into the clock on narrow screens ("MUSTER 11:00" over the time)
            cardText = Label(card, "", 30, TextAnchor.UpperCenter, new Vector2(0, -6), new Vector2(740, 38));
            cardText.resizeTextForBestFit = true; cardText.resizeTextMinSize = 18; cardText.resizeTextMaxSize = 30;
            cardSubText = Label(card, "", 18, TextAnchor.UpperCenter, new Vector2(0, -44), new Vector2(740, 24));
            cardSubText.color = new Color(.78f, .82f, .86f);
            var bg = PanelAt("Order bar", new Vector2(.5f, 1), new Vector2(0, -72), new Vector2(560, 30), card);
            bg.GetComponent<Image>().color = new Color(.18f, .2f, .22f, .9f);
            var fill = new GameObject("Fill", typeof(RectTransform), typeof(Image));
            fill.transform.SetParent(bg, false);
            var frt = (RectTransform)fill.transform; frt.anchorMin = Vector2.zero; frt.anchorMax = Vector2.one; frt.offsetMin = new Vector2(3, 3); frt.offsetMax = new Vector2(-3, -3);
            orderFill = fill.GetComponent<Image>(); orderFill.type = Image.Type.Filled; orderFill.fillMethod = Image.FillMethod.Horizontal;
            orderFill.sprite = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 4, 4), Vector2.one * .5f);
            orderText = Label(bg, "", 20, TextAnchor.MiddleCenter, Vector2.zero, new Vector2(560, 30));

            // radio bark
            radioPanel = PanelAt("Radio", new Vector2(.5f, 1), new Vector2(0, -136), new Vector2(980, 56)).gameObject;
            radioText = Label((RectTransform)radioPanel.transform, "", 26, TextAnchor.MiddleCenter, Vector2.zero, new Vector2(960, 56));

            // top left: objectives + feed
            var obj = PanelAt("Objectives", new Vector2(0, 1), new Vector2(16, -14), new Vector2(560, 236));
            objectivesText = Label(obj, "", 22, TextAnchor.UpperLeft, new Vector2(14, -10), new Vector2(536, 120), new Vector2(0, 1));
            feedText = Label(obj, "", 20, TextAnchor.UpperLeft, new Vector2(14, -132), new Vector2(536, 100), new Vector2(0, 1));

            // top right: resources + FOLLOW
            var res = PanelAt("Resources", new Vector2(1, 1), new Vector2(-16, -82), new Vector2(430, 54));
            resourcesText = Label(res, "", 22, TextAnchor.MiddleCenter, Vector2.zero, new Vector2(420, 54));
            followText = Button(root, "FOLLOW", new Vector2(1, .5f), new Vector2(-16, 120), new Vector2(170, 96), () => op.ToggleFollow()).t;

            // left: team cards
            int i = 0;
            foreach (var t in op.Teams)
            {
                var team = t;
                var b = Button(root, "", new Vector2(0, 1), new Vector2(16, -270 - i * 96), new Vector2(380, 88), () => { op.SelectTeam(team); });
                b.t.alignment = TextAnchor.MiddleLeft; b.t.fontSize = 21;
                ((RectTransform)b.t.transform).offsetMin = new Vector2(22, 0);
                var bar = new GameObject("Unit bar", typeof(RectTransform), typeof(Image));
                bar.transform.SetParent(b.b.transform, false);
                var brt = (RectTransform)bar.transform; brt.anchorMin = new Vector2(0, 0); brt.anchorMax = new Vector2(0, 1); brt.sizeDelta = new Vector2(10, 0); brt.anchoredPosition = new Vector2(5, 0);
                bar.GetComponent<Image>().color = Green;
                cards.Add((b.b, b.t, team, bar.GetComponent<Image>()));
                i++;
            }

            // bottom: task bar
            taskBar = new GameObject("Task bar", typeof(RectTransform)); taskBar.transform.SetParent(root, false);
            var trt = (RectTransform)taskBar.transform; trt.anchorMin = trt.anchorMax = new Vector2(.5f, 0); trt.pivot = new Vector2(.5f, 0); trt.anchoredPosition = new Vector2(0, 18); trt.sizeDelta = new Vector2(1000, 100);
            // 22 Dec (client refs 1, 3, 4): MOVE / PATROL / INTERVENE / SEPARATE / ARREST / RETREAT on the main row, GUARD / DISPERSE / BLOCK / SUPPORT / ESCORT on the second
            var tasks = new[] { TeamTask.Move, TeamTask.Patrol, TeamTask.Intervene, TeamTask.Separate, TeamTask.Arrest, TeamTask.Retreat, TeamTask.Guard, TeamTask.Disperse, TeamTask.Block, TeamTask.Support, TeamTask.Escort };
            trt.sizeDelta = new Vector2(1000, 144);
            for (int k = 0; k < tasks.Length; k++)
            {
                var task = tasks[k]; int row = k < 6 ? 0 : 1, col = k < 6 ? k : k - 6;
                var b = Button(trt, task.ToString().ToUpperInvariant(), new Vector2(0, 0), new Vector2(6 + col * 164, row == 0 ? 74 : 0), new Vector2(156, 68), () => TaskTap(task), new Vector2(0, 0));
                b.t.fontSize = 22;
                taskButtons.Add((b.b, b.t, task));
            }
            HooliganManager.UIKit.Wp15.Wp15HudBridge.AttachPolice(this, tasks);   // 23 Dec: WP15 task tiles (same names, TaskTap)
            op.OnOrder += OrderPing;   // 23 Dec simple HUD: order feedback on the map (icon over the team, pulse ring, tick) instead of a confirmation toast

            // bottom: context bar (person / group / marker)
            contextBar = new GameObject("Context bar", typeof(RectTransform), typeof(Image)); contextBar.transform.SetParent(root, false);
            contextBar.GetComponent<Image>().color = Panel;
            var crt = (RectTransform)contextBar.transform; crt.anchorMin = crt.anchorMax = new Vector2(.5f, 0); crt.pivot = new Vector2(.5f, 0); crt.anchoredPosition = new Vector2(0, 18); crt.sizeDelta = new Vector2(860, 160);
            contextRead = Label(crt, "", 24, TextAnchor.MiddleCenter, new Vector2(0, -6), new Vector2(840, 44));
            for (int k = 0; k < 3; k++)
            {
                int idx = k;
                var b = Button(crt, "", new Vector2(0, 0), new Vector2(16 + k * 280, 10), new Vector2(268, 96), () => ContextTap(idx), new Vector2(0, 0));
                b.b.name = "Old_Context" + k; contextButtons.Add(b);
            }

            // toast + report
            toastPanel = PanelAt("Toast", new Vector2(.5f, 0), new Vector2(0, 390), new Vector2(620, 52)).gameObject;
            toastText = Label((RectTransform)toastPanel.transform, "", 24, TextAnchor.MiddleCenter, Vector2.zero, new Vector2(600, 52));
            // 23 Dec: the toast sits over the command tiles; it is a message, so taps go through it (ftue-police: ARREST / SEPARATE taps were blocked by Toast)
            foreach (var g in toastPanel.GetComponentsInChildren<Graphic>(true)) g.raycastTarget = false;
            var rep = PanelAt("Report card", new Vector2(.5f, .5f), Vector2.zero, new Vector2(900, 720));   // 20 Dec: room for the debrief
            reportPanel = rep.gameObject;
            reportText = Label(rep, "", 24, TextAnchor.UpperCenter, new Vector2(0, -16), new Vector2(860, 580));
            Button(rep, "RETRY", new Vector2(.5f, 0), new Vector2(-300, 20), new Vector2(260, 96), () => PoliceMode.Retry(), new Vector2(.5f, 0));
            Button(rep, "CONTINUE", new Vector2(.5f, 0), new Vector2(0, 20), new Vector2(260, 96), () => reportPanel.SetActive(false), new Vector2(.5f, 0));
            Button(rep, "STATION", new Vector2(1, 1), new Vector2(-12, -12), new Vector2(190, 64), () => { if (op.Career != null) PoliceStationPanel.Show(op.Career, transform); }, new Vector2(1, 1));
            nextButton = Button(rep, "NEXT MISSION", new Vector2(.5f, 0), new Vector2(300, 20), new Vector2(260, 96), NextTap, new Vector2(.5f, 0));
            reportPanel.SetActive(false);

            // 20 Dec: the briefing card (clock held until DEPLOY)
            var brief = PanelAt("Briefing card", new Vector2(.5f, .5f), new Vector2(0, 40), new Vector2(900, 440));
            briefPanel = brief.gameObject;
            briefText = Label(brief, "", 26, TextAnchor.UpperLeft, new Vector2(28, -22), new Vector2(844, 410), new Vector2(0, 1));
            Button(brief, "DEPLOY", new Vector2(.5f, 0), Vector2.zero + new Vector2(0, 22), new Vector2(320, 96), () => DeployTap(), new Vector2(.5f, 0));
            if (HooliganManager.UIKit.Wp15.Wp15HudBridge.Enabled)
            {   // 23 Dec coach redo: DEPLOY is a real WP15 primary button above the command tiles (the old one sat in a see-through card)
                var oldDeploy = brief.Find("Button DEPLOY"); if (oldDeploy) oldDeploy.gameObject.SetActive(false);
                deployButton = HooliganManager.UIKit.Wp15.Wp15Ui.Button(root, "DEPLOY", "play", HooliganManager.UIKit.Wp15.Wp15Accent.Police, HooliganManager.UIKit.Wp15.Wp15ButtonSize.Large, HooliganManager.UIKit.Wp15.Wp15Anchor.Bottom, 0, 200, 440).Primary();
                deployButton.Clicked += DeployTap; deployButton.gameObject.SetActive(false);
                HooliganManager.UIKit.Wp15.Wp15HudSkin.Attach(root);   // Barlow + metal on the briefing / report cards, toast and task bars
            }

            // 19 Dec developer rule: the old city screen UI stays. The old top panel, objectives rail, EVENT FEED, crew panel
            // and minimap (PoliceScreenHud) replace this HUD's operation card, radio, objectives/feed, resources, FOLLOW and
            // team cards; the task / context bars, toast, briefing and report cards and the 3D world UI stay.
            foreach (var n in new[] { "Operation card", "Radio", "Objectives", "Resources" }) { var x = root.Find(n); if (x) x.gameObject.SetActive(false); }
            followText.transform.parent.gameObject.SetActive(false);
            foreach (var c in cards) c.b.gameObject.SetActive(false);
            ScreenHud = PoliceScreenHud.Attach(op, this);
        }

        /// <summary>DEPLOY on the briefing card (also the playtest's tap).</summary>
        public void DeployTap() { op.Deploy(); if (briefPanel) briefPanel.SetActive(false); if (deployButton) deployButton.gameObject.SetActive(false); }
        public PoliceScreenHud ScreenHud { get; private set; }
        public bool BriefingShown => briefPanel && briefPanel.activeSelf;
        public string BriefingText => briefText ? briefText.text : "";
        public string ReportText => reportText ? reportText.text : "";

        RectTransform PanelAt(string name, Vector2 anchor, Vector2 pos, Vector2 size, RectTransform parent = null)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent ? parent : root, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = anchor; rt.pivot = anchor; rt.anchoredPosition = pos; rt.sizeDelta = size;
            go.GetComponent<Image>().color = Panel;
            return rt;
        }

        Text Label(RectTransform parent, string s, int size, TextAnchor align, Vector2 pos, Vector2 box, Vector2? anchor = null)
        {
            var go = new GameObject("Text", typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            var a = anchor ?? new Vector2(.5f, align == TextAnchor.UpperCenter || align == TextAnchor.UpperLeft ? 1 : .5f);
            rt.anchorMin = rt.anchorMax = a; rt.pivot = a; rt.anchoredPosition = pos; rt.sizeDelta = box;
            var t = go.GetComponent<Text>();
            t.font = font; t.fontSize = size; t.alignment = align; t.color = Color.white; t.text = s; t.supportRichText = true;
            t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Truncate;
            t.raycastTarget = false;
            return t;
        }

        (Button b, Text t) Button(RectTransform parent, string label, Vector2 anchor, Vector2 pos, Vector2 size, UnityEngine.Events.UnityAction onClick, Vector2? pivot = null)
        {
            var go = new GameObject("Button " + label, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = anchor; rt.pivot = pivot ?? anchor; rt.anchoredPosition = pos; rt.sizeDelta = size;
            go.GetComponent<Image>().color = Panel;
            var b = go.GetComponent<Button>();
            b.onClick.AddListener(onClick);
            var t = Label(rt, label, 24, TextAnchor.MiddleCenter, Vector2.zero, size);
            var trt = (RectTransform)t.transform; trt.anchorMin = Vector2.zero; trt.anchorMax = Vector2.one; trt.offsetMin = trt.offsetMax = Vector2.zero;
            t.fontStyle = FontStyle.Bold;
            return (b, t);
        }

        void Set(Text t, string s) { if (!t) return; if (shown.TryGetValue(t, out var was) && was == s) return; shown[t] = s; t.text = s; }

        // ------------------------------------------------------------------ taps on the HUD

        public void TaskTap(TeamTask task)
        {
            if (!op.Selected) return;
            var why = op.CannotDo(op.Selected, task);
            if (why != null) { op.Toast($"{op.Selected.CallSign.ToUpperInvariant()} {why}"); return; }
            op.TaskButton(task);
        }

        public void ContextTap(int index)
        {
            switch (op.Ctx)
            {
                case PoliceOperation.Context.Person: op.PersonAction(index == 0 ? "ARREST" : index == 1 ? "TALK" : "LEAVE"); break;
                case PoliceOperation.Context.Group: op.GroupAction(index == 0 ? TeamTask.Separate : index == 1 ? TeamTask.Escort : TeamTask.Intervene); break;
                case PoliceOperation.Context.Marker: if (index == 0) op.MarkerSend(); else op.CloseContext(); break;
            }
        }

        // ------------------------------------------------------------------ frame

        float nextRefreshAt;
        void Update()
        {
            if (!op) return;
            HandlePointer();
            if (CityCameraRig.Instance && CityCameraRig.Instance.IsDragging) op.StopFollow();
            if (Time.unscaledTime >= nextRefreshAt) { nextRefreshAt = Time.unscaledTime + .1f; Refresh(); }   // 23 Dec GC pass: strings and LINQ at 10 Hz, not every frame
        }

        void Refresh()
        {
            Set(cardText, $"<b>{op.Title}</b>  ·  {op.Clock}");
            if (deployButton && deployButton.gameObject.activeSelf != (op.Stage == PoliceOperation.Phase.Briefing)) deployButton.gameObject.SetActive(op.Stage == PoliceOperation.Phase.Briefing);
            // no briefing text block while the tutorial coaches: its card and the objectives rail carry the briefing
            bool briefOn = op.Stage == PoliceOperation.Phase.Briefing && !(deployButton && HooliganManager.UIKit.Wp15.Wp15Ftue.Running);
            if (briefPanel && !briefOn && briefPanel.activeSelf) briefPanel.SetActive(false);   // also Live from frame 1 (lessons: SkipBriefing)
            if (briefPanel && briefOn)
            {
                if (!briefPanel.activeSelf) briefPanel.SetActive(true);
                Set(briefText, $"<size=34><b>{op.Title}</b></size>   BRIEFING · {op.Clock}\n\n" + string.Join("\n", op.Briefing));
                var card = (RectTransform)briefPanel.transform; float fit = Mathf.Clamp(briefText.preferredHeight + 52f, 200f, 440f);   // 25 Dec: the card ends where its text ends (half of it was empty)
                if (deployButton && Mathf.Abs(card.sizeDelta.y - fit) > 4f) card.sizeDelta = new Vector2(card.sizeDelta.x, fit);
            }
            string esc = op.Escalation > 0 ? $"  ·  <color=#{(op.Escalation >= 2 ? "FF4A3A" : "FFAE1A")}>{PoliceOperation.EscalationNames[op.Escalation]}</color>" : "";
            Set(cardSubText, $"{op.Stage.ToString().ToUpperInvariant()}  ·  {op.Card}{esc}");
            float po = op.PublicOrder;
            orderFill.fillAmount = po / 100f;
            orderFill.color = po >= 60 ? Green : po >= 35 ? Amber : (Mathf.Repeat(Time.time, .6f) < .3f ? Red : new Color(.6f, .1f, .08f));
            Set(orderText, $"PUBLIC ORDER  {po:0}");
            bool radio = Time.time < op.RadioUntil;
            if (radioPanel.activeSelf != (radio && !ScreenHud)) radioPanel.SetActive(radio && !ScreenHud);   // the coach strip carries the radio
            if (radio) Set(radioText, $"<b>{op.RadioWho.ToUpperInvariant()}:</b> {op.RadioLine}");
            Set(objectivesText, string.Join("\n", op.Objectives.Select(o => (o.Failed ? "<color=#FF4A3A>FAILED</color> " : o.Done ? "<color=#5CFF52>DONE</color> " : "• ") + o.Text + (o.Main ? "" : " (bonus)"))));
            Set(feedText, string.Join("\n", op.FeedLines.Skip(Mathf.Max(0, op.FeedLines.Count - 3)).Select(f => "<color=#C8D0D8>" + f.Text + "</color>")));
            var c = op.Career;
            int vansFree = op.Vans.Count(v => v && !v.Gone && !v.Riot && v.Count < v.Capacity);
            Set(resourcesText, c != null ? $"£{c.budget:N0}  ·  CELLS {c.cellsUsed}/{c.cells}  ·  VANS {vansFree}" : "");
            Set(followText, op.Following ? "FOLLOWING" : "FOLLOW");

            foreach (var (b, t, team, bar) in cards)
            {
                if (!team) continue;
                string note = team.Note.Length > 0 ? " · " + team.Note : "";
                Set(t, $"<b>{team.Letter}</b>  {team.UnitName} · {team.TaskName}\n<size=18>{team.Available}/{team.Strength}{note}</size>");
                b.GetComponent<Image>().color = team.Selected ? new Color(.12f, .32f, .14f, .92f) : Panel;
                bar.color = team.Unit == UnitType.Riot ? new Color(.25f, .55f, 1f) : team.Unit == UnitType.Mounted ? Amber : team.Unit == UnitType.Dog ? new Color(.85f, .85f, .9f) : Green;
            }

            bool showTasks = op.Selected && op.Ctx == PoliceOperation.Context.None && !op.Finished;
            if (HooliganManager.UIKit.Wp15.Wp15HudBridge.PoliceTaskBar(op, showTasks)) showTasks = false;   // WP15 bar shown instead
            if (taskBar.activeSelf != showTasks) taskBar.SetActive(showTasks);
            if (showTasks)
                foreach (var (b, t, task) in taskButtons)
                {
                    bool armed = op.PendingTask == task;
                    bool suggested = op.Selected.Suggested == task && Mathf.Repeat(Time.time, 1f) < .5f;
                    bool can = op.CannotDo(op.Selected, task) == null;
                    b.GetComponent<Image>().color = armed ? new Color(.12f, .42f, .16f, .95f) : suggested ? new Color(.2f, .32f, .2f, .9f) : Panel;
                    t.color = can ? Color.white : new Color(1, 1, 1, .4f);
                    Set(t, armed ? "TAP TARGET" : task == TeamTask.Separate && op.Selected.OnLine ? "PUSH" : task.ToString().ToUpperInvariant());
                }

            bool showCtx = op.Ctx != PoliceOperation.Context.None && !op.Finished;
            bool newBar = HooliganManager.UIKit.Wp15.Wp15HudBridge.Enabled; if (newBar && !context) context = HooliganManager.UIKit.Wp15.Wp15PoliceContext.Create(transform, i => ContextTap(i));
            if (contextBar.activeSelf != (showCtx && !newBar)) contextBar.SetActive(showCtx && !newBar);
            if (newBar && !showCtx) context.Show(false, null, null, null);
            if (showCtx)
            {
                string[] labels; string read;
                if (op.Ctx == PoliceOperation.Context.Person) { labels = new[] { "ARREST", "TALK", "LEAVE" }; read = op.PersonRead(op.CtxPerson); }
                else if (op.Ctx == PoliceOperation.Context.Group)
                {
                    var g = op.CtxGroup;
                    labels = new[] { Best(g, TeamTask.Separate, "SEPARATE"), Best(g, TeamTask.Escort, "ESCORT"), Best(g, TeamTask.Intervene, "INTERVENE") };
                    read = g ? $"{g.Title} ({g.LiveCount}) · {(g.Anger > .75f ? "ANGRY" : g.Anger > .45f ? "ROWDY" : "CALM")}" : "";
                }
                else { var m = op.CtxMarker; var s = m?.Suggest?.Invoke() ?? (m != null ? op.NearestFreeTeam(m.Position) : null); labels = new[] { "SEND" + (s ? " " + s.Letter : ""), "CLOSE", "" }; read = m?.Text ?? ""; }
                if (newBar)
                {
                    if (op.Ctx == PoliceOperation.Context.Marker) { labels[0] = labels[0].Length > 5 ? "Send Team " + labels[0].Substring(5) : "No team free"; labels[1] = Nice(labels[1]); }
                    else for (int k = 0; k < labels.Length; k++) labels[k] = Nice(labels[k].Split((char)10)[0]);
                    context.Show(true, op.Ctx.ToString(), Nice(read), labels);
                }
                else Set(contextRead, read);
                for (int k = 0; !newBar && k < contextButtons.Count; k++)
                {
                    bool on = !string.IsNullOrEmpty(labels[k]);
                    if (contextButtons[k].b.gameObject.activeSelf != on) contextButtons[k].b.gameObject.SetActive(on);
                    Set(contextButtons[k].t, labels[k]);
                    bool pulse = k == 0 && Mathf.Repeat(Time.time, 1f) < .5f;
                    contextButtons[k].b.GetComponent<Image>().color = pulse ? new Color(.2f, .32f, .2f, .92f) : Panel;
                }
            }

            if (op.ToastUntil != seenToastUntil) { seenToastUntil = op.ToastUntil; if (HooliganManager.UIKit.Wp15.Wp15SimpleHud.Enabled && Time.time - orderAt < .3f) quietToastUntil = op.ToastUntil; }   // the toast an accepted order raises is replaced by the ping; refusals still show
            bool toast = Time.time < op.ToastUntil && op.ToastUntil != quietToastUntil;
            if (toastPanel.activeSelf != toast) toastPanel.SetActive(toast);
            if (toast) Set(toastText, op.ToastText);

            if (op.Finished && !reportShown)
            {
                reportShown = true; reportPanel.SetActive(true);
                { int nt = NextTarget(); if (nextButton.t) nextButton.t.text = nt == 0 ? "NEXT SHIFT" : nt == op.MissionNo ? (op.Failed ? "RETRY MISSION" : "REPLAY") : "NEXT MISSION"; if (nextButton.b) nextButton.b.gameObject.SetActive(!op.Failed); }
                Set(reportText, op.Failed
                    ? $"<size=40><b>OPERATION FAILED</b></size>\nPublic Order reached 0.\nRetry from the checkpoint.\n<size=20><color=#C8D0D8>(Lose rule pending client sign-off)</color></size>\n\nArrests {op.Arrests} · Force {op.ForceCount}\n<size=19><color=#C8D0D8>{string.Join("\n", op.Debrief)}</color></size>"
                    : $"<size=34><b>{op.Title}</b></size>\n<size=80><b>{op.Grade}</b></size>\nPublic Order {op.PublicOrder:0} · Arrests {op.Arrests} · Booked {op.Booked}\nForce used {op.ForceCount} · Fights stopped {op.FightsStopped}\n{string.Join("\n", op.Objectives.Select(o => (o.Done ? "<color=#5CFF52>DONE</color> " : "<color=#FF4A3A>MISSED</color> ") + o.Text))}\n<size=19><color=#C8D0D8>{string.Join("\n", op.Debrief)}</color></size>");
                if (HooliganManager.UIKit.Wp15.Wp15HudBridge.PoliceReport(this, op)) reportPanel.SetActive(false);   // 23 Dec: Wp15Result instead of the report card (ReportText still filled)
            }
        }
        bool reportShown;

        HooliganManager.UIKit.Wp15.Wp15PoliceContext context;
        static string Nice(string s) => string.IsNullOrEmpty(s) ? "" : s.Substring(0, 1) + s.Substring(1).ToLowerInvariant();
        string Best(CrowdGroup g, TeamTask task, string label)
        {
            var t = g ? op.BestFor(g, task) : null;
            return t ? $"{label}\n<size=18>{t.Letter} · {t.UnitName}</size>" : label;
        }

        // ------------------------------------------------------------------ tap input (section 4)

        void HandlePointer()
        {
            Vector2 pos; bool down;
            var touch = Touchscreen.current;
            if (touch != null && touch.primaryTouch.press.isPressed) { pos = touch.primaryTouch.position.ReadValue(); down = true; }
            else if (Mouse.current != null) { pos = Mouse.current.position.ReadValue(); down = Mouse.current.leftButton.isPressed; }
            else return;
            if (down && !pressing)
            {
                pressing = true; pressAt = pos; pressTime = Time.unscaledTime;
                pressOverUi = EventSystem.current && EventSystem.current.IsPointerOverGameObject(touch != null && touch.primaryTouch.press.isPressed ? touch.primaryTouch.touchId.ReadValue() : -1);
            }
            else if (!down && pressing)
            {
                pressing = false;
                bool tap = (pos - pressAt).magnitude < Screen.height * .02f && Time.unscaledTime - pressTime < .45f;
                if (tap && !pressOverUi && !HooliganManager.UIKit.Wp15.Wp15Ftue.BlocksTap(pos)) Tap(pos);
            }
        }

        public Vector2 ScreenOf(Vector3 world)
        {
            var cam = Camera.main;
            return cam ? (Vector2)cam.WorldToScreenPoint(world) : Vector2.zero;
        }

        /// <summary>One tap at a screen point: the nearest marker, person or officer within 5% of the screen height;
        /// otherwise a group whose ground disc contains the point; otherwise the ground.</summary>
        public void Tap(Vector2 screen)
        {
            Taps++;
            var cam = Camera.main; if (!cam || !op) return;
            float radius = Screen.height * .05f, best = radius;
            object pick = null;
            float s = NewCityHooligan.DisplayScale;
            void Try(object o, Vector3 world, float bonus = 0)
            {
                var sp = cam.WorldToScreenPoint(world); if (sp.z < 0) return;
                float d = Vector2.Distance(screen, sp) - bonus;
                if (d < best) { best = d; pick = o; }
            }
            foreach (var m in op.Markers) Try(m, m.Position + Vector3.up * 2.8f * s, radius * .3f);
            foreach (var g in PoliceOperation.Groups)
                if (g) foreach (var p in g.Members) if (p && p.gameObject.activeInHierarchy && p.Arrestable) Try(p, p.Position + Vector3.up * .9f * s);
            foreach (var t in op.Teams)
                if (t) foreach (var o in t.Officers) if (o) Try(t, o.transform.position + Vector3.up * .9f * s);
            foreach (var g in PoliceOperation.Groups)
                if (g && g.LiveCount > 0) Try(g, g.Centre + Vector3.up * 2.6f * s, radius * .2f);   // the tag

            Vector3 ground = Vector3.zero; bool hasGround = CityCameraRig.Instance ? CityCameraRig.Instance.GroundPoint(screen, out ground) : GroundPlane(cam, screen, out ground);
            if (pick == null && hasGround)
                foreach (var g in PoliceOperation.Groups)
                    if (g && g.LiveCount > 0 && (g.Centre - ground).sqrMagnitude < g.Radius * g.Radius && !(op.Selected && op.PendingTask != TeamTask.Standby)) { pick = g; break; }

            switch (pick)
            {
                case PoliceOperation.Marker m: LastPick = "marker " + m.Text; op.TapMarker(m); break;
                case CrowdPerson p: LastPick = "person " + (p.Nickname ?? p.name); op.TapPerson(p); break;
                case PoliceTeam t:
                    if (op.Selected && op.PendingTask != TeamTask.Standby && op.Selected != t) { LastPick = "ground (on team)"; op.TapGround(t.Centre); }
                    else { LastPick = "team " + t.CallSign; op.SelectTeam(t); }
                    break;
                case CrowdGroup g: LastPick = "group " + g.Title; op.TapGroup(g); break;
                default:
                    LastPick = hasGround ? $"ground {ground.x:0},{ground.z:0}" : "nothing";
                    if (hasGround) op.TapGround(ground);
                    break;
            }
        }

        static bool GroundPlane(Camera cam, Vector2 screen, out Vector3 p)
        {
            var ray = cam.ScreenPointToRay(screen); p = Vector3.zero;
            if (Mathf.Abs(ray.direction.y) < 1e-4f) return false;
            float t = -ray.origin.y / ray.direction.y; if (t < 0) return false;
            p = ray.origin + ray.direction * t; return true;
        }

        /// <summary>Captures: draw this canvas into the camera (Screen Space - Camera) for one render.</summary>
        public void ForCapture(Camera cam, bool on)
        {
            if (!canvas) return;
            canvas.renderMode = on ? RenderMode.ScreenSpaceCamera : RenderMode.ScreenSpaceOverlay;
            canvas.worldCamera = on ? cam : null; canvas.planeDistance = 1f;
            Canvas.ForceUpdateCanvases();
            if (ScreenHud) ScreenHud.ForCapture(cam, on);
        }
    }
}
