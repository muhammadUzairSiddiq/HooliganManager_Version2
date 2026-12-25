using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace HooliganManager.NewCity.Police
{
    /// <summary>
    /// Developer UI rule (19 Dec): the SCREEN UI of the old city stays the same in the new city. This rebuilds the old
    /// Police HUD panels (PoliceCityMode.BuildHud: same LandscapeUI/ReferenceHudSkin calls, frame and positions) and binds
    /// them to the new-city operation:
    /// top panel (caption + DISPATCH + SAVE &amp; MENU), shift-task rail with ticks and SHOW ME, dispatch log, coach strip
    /// (radio / next call + SEND), the transport card (resources + FOLLOW), the selected-officers panel (one row per team,
    /// SELECT ALL / DESELECT) and the compact minimap (old LiveMiniMap frame: 330 x 220 bottom-right, MINIMAP / N, + / -)
    /// showing the new-city area. The approved 3D world UI and PoliceHud's task/context bar, toast, briefing and report
    /// cards are unchanged.
    /// </summary>
    public sealed class PoliceScreenHud : MonoBehaviour
    {
        PoliceOperation op;
        PoliceHud hud;
        Canvas canvas;
        RectTransform frame;
        TextMeshProUGUI caption, shiftTitle, coachText, squadTitle, transportText, followLabel, coachLabel;
        readonly ReferenceObjectiveTick[] ticks = new ReferenceObjectiveTick[4];
        readonly TextMeshProUGUI[] taskTitles = new TextMeshProUGUI[4], taskProgress = new TextMeshProUGUI[4];
        readonly List<(Button b, TextMeshProUGUI t, PoliceTeam team)> rows = new List<(Button, TextMeshProUGUI, PoliceTeam)>();
        readonly Dictionary<PoliceTeam, HooliganManager.UIKit.Wp15.Wp15PortraitFrame> frames = new Dictionary<PoliceTeam, HooliganManager.UIKit.Wp15.Wp15PortraitFrame>();   // 24 Dec theme
        readonly Dictionary<PoliceTeam, (RectTransform hp, RectTransform sta)> bars = new Dictionary<PoliceTeam, (RectTransform, RectTransform)>();
        // 23 Dec simple HUD: icon chips, goal icons, feed toasts, HP / STA rings
        HooliganManager.UIKit.Wp15.Wp15StatChip chipBudget, chipCells, chipVans; int shownBudget = int.MinValue;
        HooliganManager.UIKit.Wp15.Wp15CompactRail compactRail; HooliganManager.UIKit.Wp15.Wp15FeedToasts toasts; int fedLines = -1;
        readonly Dictionary<PoliceTeam, HooliganManager.UIKit.Wp15.Wp15Rings> rings = new Dictionary<PoliceTeam, HooliganManager.UIKit.Wp15.Wp15Rings>();

        static RectTransform SquadBar(Transform parent, float y, Color c)
        {
            var track = new GameObject("BarTrack", typeof(RectTransform), typeof(Image)); track.transform.SetParent(parent, false);
            var trt = (RectTransform)track.transform; trt.anchorMin = new Vector2(0, 0); trt.anchorMax = new Vector2(1, 0); trt.pivot = new Vector2(.5f, 0); trt.offsetMin = new Vector2(10, y); trt.offsetMax = new Vector2(-10, y + 4);
            var im = track.GetComponent<Image>(); im.color = new Color(.16f, .2f, .22f, .9f); im.raycastTarget = false;
            var fill = new GameObject("BarFill", typeof(RectTransform), typeof(Image)); fill.transform.SetParent(track.transform, false);
            var frt = (RectTransform)fill.transform; frt.anchorMin = Vector2.zero; frt.anchorMax = Vector2.one; frt.offsetMin = frt.offsetMax = Vector2.zero;
            var fi = fill.GetComponent<Image>(); fi.color = c; fi.raycastTarget = false; return frt;
        }
        readonly Dictionary<TextMeshProUGUI, string> shown = new Dictionary<TextMeshProUGUI, string>();
        // minimap
        RectTransform mapFrame, iconLayer; RawImage feed; RenderTexture mapRt; Rect area; float zoom = 1f;
        readonly List<Image> dots = new List<Image>();
        float nextDots;

        public static PoliceScreenHud Attach(PoliceOperation operation, PoliceHud policeHud)
        {
            var s = policeHud.gameObject.AddComponent<PoliceScreenHud>();
            s.op = operation; s.hud = policeHud;
            s.Build();
            return s;
        }

        public string Caption => caption ? caption.text : "";
        public string ShiftTitle => shiftTitle ? shiftTitle.text : "";
        public int TeamRows => rows.Count;
        public bool MinimapReady => feed && feed.texture && (feed.texture == mapRt || feed.texture == CityMinimapPicture.Texture);
        public string[] PanelNames => frame ? new[] { "Top", "ShiftTasks", "NewsFeed", "Coach", "Transport", "Officers", "Minimap" }.Where(n => frame.Find(n)).ToArray() : new string[0];

        void Build()
        {
            var cgo = new GameObject("PoliceCommandCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            cgo.transform.SetParent(transform, false);
            canvas = cgo.GetComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 30;   // under PoliceHud's cards (40)
            LandscapeUI.ConfigureLandscapeScaler(cgo.GetComponent<CanvasScaler>());
            var safe = LandscapeUI.Rect("Safe", cgo.transform, 0, 0, 1600, 900); LandscapeUI.Stretch(safe);
            HooliganManager.UIKit.Wp15.Wp15HudSkin.Attach(cgo.transform);   // 23 Dec HUD pass 2: same WP15 skin as the Hooligan HUD (rows added later are skinned within a second)
            frame = LandscapeUI.Rect("Frame", safe, 0, 0, 1600, 900);
            var viewport = safe.gameObject.AddComponent<LandscapeViewport>(); viewport.frame = frame; viewport.Fit();

            // Top panel
            var top = LandscapeUI.Panel("Top", frame, 16, 14, 1568, 58, true); ReferenceHudSkin.Card(top); HooliganManager.UIKit.Wp15.Wp15Coach.TopBar = top.rectTransform;   // the tutorial card sits 16 px under it
            caption = LandscapeUI.Text("Career", frame, "", 36, 22, 1040, 42, 22, LandscapeUI.White, true); ReferenceHudSkin.Type(caption);
            caption.richText = true; caption.enableAutoSizing = true; caption.fontSizeMin = 15; caption.fontSizeMax = 22;
            LandscapeUI.Button("Dispatch", frame, "DISPATCH", 1110, 20, 220, 46).onClick.AddListener(Send);   // WP10 has no dispatch sheet: DISPATCH sends to the next open call
            LandscapeUI.Button("Menu", frame, "SAVE & MENU", 1340, 20, 226, 46).onClick.AddListener(ExitToMenu);

            // Shift tasks (objectives rail)
            var rail = LandscapeUI.Panel("ShiftTasks", frame, ReferenceHudSkin.RailX, ReferenceHudSkin.ObjectiveTop, ReferenceHudSkin.RailWidth, ReferenceHudSkin.ObjectiveHeight, true).rectTransform;
            ReferenceHudSkin.RailFrame(rail.GetComponent<Image>()); ReferenceHudSkin.Header(rail, ReferenceHudSkin.HeaderHeight);
            shiftTitle = LandscapeUI.Text("Stage", rail, "", 12, 4, ReferenceHudSkin.RailWidth - 24, 31, 21, LandscapeUI.White, true); ReferenceHudSkin.Type(shiftTitle);
            shiftTitle.enableAutoSizing = true; shiftTitle.fontSizeMin = 13; shiftTitle.fontSizeMax = 21;
            for (int i = 0; i < taskTitles.Length; i++)
            {
                var slot = LandscapeUI.Rect("TaskRow" + i, rail, 8, 44 + i * 40, ReferenceHudSkin.RailWidth - 16, 38);
                ticks[i] = LandscapeUI.Rect("TaskCheck" + i, slot, 5, 9, 20, 20).gameObject.AddComponent<ReferenceObjectiveTick>(); ticks[i].raycastTarget = false;
                taskTitles[i] = LandscapeUI.Text("TaskTitle" + i, slot, "", 34, 0, ReferenceHudSkin.RailWidth - 104, 38, 19, LandscapeUI.White); ReferenceHudSkin.Type(taskTitles[i]);
                taskTitles[i].enableAutoSizing = true; taskTitles[i].fontSizeMin = 12; taskTitles[i].fontSizeMax = 17; taskTitles[i].richText = true;
                taskProgress[i] = LandscapeUI.Text("TaskProgress" + i, slot, "", ReferenceHudSkin.RailWidth - 70, 0, 52, 38, 18, LandscapeUI.White, true, TextAlignmentOptions.Right); ReferenceHudSkin.Type(taskProgress[i]);
            }
            LandscapeUI.Button("ShowMe", rail, "SHOW ME", 8, 202, ReferenceHudSkin.RailWidth - 16, 33).onClick.AddListener(ShowMe);
            compactRail = HooliganManager.UIKit.Wp15.Wp15SimpleHud.Enabled ? HooliganManager.UIKit.Wp15.Wp15CompactRail.Attach(rail, taskTitles.Length, 44, 40, (RectTransform)rail.Find("ShowMe"), ticks) : null;

            // EVENT FEED: the old city news feed panel (CityNewsFeed: same rail, header, rows, icon, timestamp), fed by the
            // operation feed (beats, arrests, bookings, escalation)
            BuildNewsFeed();

            // Coach strip: radio bark, or the next call with SEND
            var coach = LandscapeUI.Panel("Coach", frame, ReferenceHudSkin.RailX + ReferenceHudSkin.RailWidth + 12, ReferenceHudSkin.ObjectiveTop, 860, 48, true).rectTransform;
            coach.name = "Coach"; ReferenceHudSkin.Card(coach.GetComponent<Image>());
            coachText = LandscapeUI.Text("Headline", coach, "", 12, 4, 600, 40, 20, LandscapeUI.White, true); coachText.richText = true; coachText.overflowMode = TextOverflowModes.Ellipsis; ReferenceHudSkin.Type(coachText);
            var send = LandscapeUI.Button("Send", coach, "SEND", 620, 4, 230, 40, "dark");
            var sendImage = send.GetComponent<Image>(); if (sendImage) sendImage.color = new Color(.16f, .45f, .85f, 1f);
            coachLabel = send.GetComponentInChildren<TextMeshProUGUI>();
            send.onClick.AddListener(Send);

            // Transport card (top right): resources + FOLLOW
            var transport = LandscapeUI.Panel("Transport", frame, 1312, 84, 274, 150, true).rectTransform; ReferenceHudSkin.Card(transport.GetComponent<Image>());
            var follow = LandscapeUI.Button("Follow", transport, "FOLLOW", 10, 8, 254, 40); follow.onClick.AddListener(() => op.ToggleFollow());
            {   // 23 Dec progression: level 1 = objective rail, team portraits, MOVE and SAVE & MENU only
                HooliganManager.UIKit.Wp15.Wp15HudGate.Gate(transport.gameObject, HooliganManager.UIKit.Wp15.Wp15HudGate.Stats);
                HooliganManager.UIKit.Wp15.Wp15HudGate.Gate(follow.gameObject, HooliganManager.UIKit.Wp15.Wp15HudGate.Full);
                HooliganManager.UIKit.Wp15.Wp15HudGate.Gate(frame, "Dispatch", HooliganManager.UIKit.Wp15.Wp15HudGate.Full);
                HooliganManager.UIKit.Wp15.Wp15HudGate.Gate(frame, "Coach", HooliganManager.UIKit.Wp15.Wp15HudGate.Full, true);   // radio strip steps aside for the coach card (same slot)
            }
            followLabel = follow.GetComponentInChildren<TextMeshProUGUI>();
            transportText = LandscapeUI.Text("Resources", transport, "", 12, 54, 250, 88, 16, LandscapeUI.White); transportText.richText = true; ReferenceHudSkin.Type(transportText);
            if (HooliganManager.UIKit.Wp15.Wp15SimpleHud.Enabled)
            {   // budget, cells (bar) and free vans as icon + number
                transportText.gameObject.SetActive(false);
                chipBudget = HooliganManager.UIKit.Wp15.Wp15StatChip.Create(transport, "Budget", HooliganManager.UIKit.Wp15.Wp15Atlas.Currency(Currency.Cash), 12, 56, 250, 40, Color.white, false);
                chipCells = HooliganManager.UIKit.Wp15.Wp15StatChip.Create(transport, "Cells", HooliganManager.UIKit.Wp15.Wp15Atlas.Icon("cell"), 12, 100, 124, 42, HooliganManager.UIKit.Wp15.Wp15Theme.Current.police, true);
                chipVans = HooliganManager.UIKit.Wp15.Wp15StatChip.Create(transport, "Vans", HooliganManager.UIKit.Wp15.Wp15Atlas.Icon("van"), 142, 100, 120, 42, HooliganManager.UIKit.Wp15.Wp15Theme.Current.police, false);
            }

            // Selected officers (bottom left): one row per team
            var squad = LandscapeUI.Panel("Officers", frame, ReferenceHudSkin.RailX, ReferenceHudSkin.SquadTop, ReferenceHudSkin.SquadWidth, 900 - 12 - ReferenceHudSkin.SquadTop, true).rectTransform;
            ReferenceHudSkin.RailFrame(squad.GetComponent<Image>()); ReferenceHudSkin.Header(squad, 44);
            squadTitle = LandscapeUI.Text("Selection", squad, "", 11, 6, ReferenceHudSkin.SquadWidth - 22, 34, 19, LandscapeUI.White, true); ReferenceHudSkin.Type(squadTitle);
            var roster = LandscapeUI.Scroll("OfficerRoster", squad, 8, 50, ReferenceHudSkin.SquadWidth - 16, 900 - 12 - ReferenceHudSkin.SquadTop - 104).content;
            var rosterLayout = roster.GetComponent<VerticalLayoutGroup>(); if (rosterLayout) rosterLayout.spacing = 6;
            foreach (var t in op.Teams)
            {
                var team = t;
                var button = LandscapeUI.Button("Team" + t.Letter, roster, "", 0, 0, ReferenceHudSkin.SquadWidth - 36, 50); LandscapeUI.LayoutSize(button.gameObject, ReferenceHudSkin.SquadWidth - 36, 50);
                button.onClick.AddListener(() => { if (op.Selected == team) op.Deselect(); else op.SelectTeam(team); });
                var label = button.GetComponentInChildren<TextMeshProUGUI>(); label.fontSizeMax = 18; label.fontSizeMin = 13; label.richText = true; label.alignment = TextAlignmentOptions.Left;
                rows.Add((button, label, team)); label.alignment = TextAlignmentOptions.TopLeft;
                if (HooliganManager.UIKit.Wp15.Wp15SimpleHud.Enabled)
                {   // compact portrait: team letter in a disc, HP ring outside, STA ring inside
                    var face = HooliganManager.UIKit.Wp15.Wp15SimpleHud.Img("Face", button.transform, 9, 7, 36, 36, HooliganManager.UIKit.Wp15.Wp15Atlas.Get("circle"), HooliganManager.UIKit.Wp15.Wp15Theme.Current.police);
                    HooliganManager.UIKit.Wp15.Wp15SimpleHud.Label("Letter", face.transform, 0, 0, 36, 36, 22, Color.white, true, TextAlignmentOptions.Center).text = team.Letter;
                    rings[team] = HooliganManager.UIKit.Wp15.Wp15Rings.Around(face.rectTransform, 46);
                    if (HooliganManager.UIKit.Wp15.Wp15PortraitFrame.Use)
                    {   // 24 Dec theme: steel-blue team frame with the officer portrait; the team letter moves to a corner tag
                        face.enabled = false;
                        var fr = HooliganManager.UIKit.Wp15.Wp15PortraitFrame.Build(face.rectTransform, HooliganManager.UIKit.Wp15.Wp15PortraitTeam.Police);
                        var ot = PoliceManager.instance && PoliceManager.instance.policeRegistry ? PoliceManager.instance.policeRegistry.officerTypes : null;
                        Sprite pic = UnitPortraits.ForPoliceUnit(team.Unit) ?? (ot && ot.entries.Count > 0 ? ot.GetPortraitByIndex(op.Teams.IndexOf(team) % ot.entries.Count) : null);
                        fr.Set(pic, HooliganManager.UIKit.Wp15.Wp15Atlas.Icon("helmet"));
                        frames[team] = fr;
                        if (pic && face.transform.Find("Letter") is RectTransform lt)
                        {
                            lt.SetAsLastSibling(); lt.anchorMin = lt.anchorMax = lt.pivot = new Vector2(1f, 0f); lt.sizeDelta = new Vector2(16, 16); lt.anchoredPosition = new Vector2(3, -3);
                            var ltx = lt.GetComponent<TextMeshProUGUI>(); if (ltx) { ltx.fontSize = 13; ltx.enableAutoSizing = false; ltx.outlineWidth = .3f; ltx.outlineColor = new Color32(0, 0, 0, 220); }
                        }
                        else if (face.transform.Find("Letter") is RectTransform lt2) { lt2.SetAsLastSibling(); }
                    }
                    label.rectTransform.offsetMin = new Vector2(62, label.rectTransform.offsetMin.y);
                }
                else                 bars[team] = (SquadBar(button.transform, 4, new Color(.36f, 1f, .32f)), SquadBar(button.transform, 10, new Color(1f, .68f, .1f)));   // 22 Dec (client ref 1/3): health and stamina bars on the squad card
            }
            // SELECT ALL: orders go to one team at a time in WP10, so it steps through the teams on duty
            var all = LandscapeUI.Button("SelectAll", squad, "SELECT ALL", 8, 900 - 12 - ReferenceHudSkin.SquadTop - 48, 140, 38); all.onClick.AddListener(NextTeam);
            var none = LandscapeUI.Button("DeselectAll", squad, "DESELECT", ReferenceHudSkin.SquadWidth - 148, 900 - 12 - ReferenceHudSkin.SquadTop - 48, 140, 38); none.onClick.AddListener(() => op.Deselect());
            if (op.Teams.Count < 2) { all.gameObject.SetActive(false); none.gameObject.SetActive(false); }   // 25 Dec: one team = nothing to step through

            BuildMinimap();
            FitToFrame();
        }

        /// <summary>4:3 / 21:9: the logical frame grows beyond 1600x900, so edge panels are re-anchored to their edges (bottom panels sit on the
        /// bottom edge) and the title bar gets separate slots: the caption (title + clock) stretches in the space left of the right-anchored
        /// DISPATCH / SAVE &amp; MENU buttons and wraps/shrinks instead of running under them. Identical to the authored layout at 16:9.</summary>
        void FitToFrame()
        {
            var L = HooliganManager.UIKit.ResponsiveLayout.Reference;
            void A(string name, float? forceX = null) { if (frame.Find(name) is RectTransform r) HooliganManager.UIKit.ResponsiveLayout.AnchorChild(r, L, forceX); }
            A("Top"); A("ShiftTasks", 0f); A("NewsFeed", 0f); A("Coach", 0f); A("Transport", 1f); A("Minimap", 1f);
            A("Dispatch", 1f); A("Menu", 1f);
            if (caption)
            {   // left slot: from the left margin up to 14 px before DISPATCH (220 + 226 + gaps + right margin)
                var c = caption.rectTransform; c.anchorMin = new Vector2(0, 1); c.anchorMax = new Vector2(1, 1); c.pivot = new Vector2(0, 1);
                c.offsetMin = new Vector2(36, c.offsetMin.y); c.offsetMax = new Vector2(-(1600 - 1110 + 14), c.offsetMax.y);
                c.sizeDelta = new Vector2(c.sizeDelta.x, 46);
                caption.textWrappingMode = TextWrappingModes.Normal; caption.overflowMode = TextOverflowModes.Ellipsis; caption.fontSizeMin = 12;   // stacks to two lines / shrinks
            }
            // Officers: top fixed under the news feed, bottom on the bottom edge (grows with the frame)
            if (frame.Find("Officers") is RectTransform squad)
            {
                squad.anchorMin = new Vector2(0, 0); squad.anchorMax = new Vector2(0, 1); squad.pivot = new Vector2(0, 1);
                squad.offsetMin = new Vector2(squad.offsetMin.x, 12); squad.offsetMax = new Vector2(squad.offsetMax.x, -ReferenceHudSkin.SquadTop);
                if (squad.Find("OfficerRoster") is RectTransform roster)
                {
                    roster.anchorMin = Vector2.zero; roster.anchorMax = Vector2.one; roster.pivot = new Vector2(.5f, .5f);
                    roster.offsetMin = new Vector2(8, 56); roster.offsetMax = new Vector2(-8, -50);
                }
                if (squad.Find("SelectAll") is RectTransform sa) { sa.anchorMin = sa.anchorMax = sa.pivot = new Vector2(0, 0); sa.anchoredPosition = new Vector2(8, 8); }
                if (squad.Find("DeselectAll") is RectTransform da) { da.anchorMin = da.anchorMax = da.pivot = new Vector2(1, 0); da.anchoredPosition = new Vector2(-8, 8); }
            }
        }

        // ------------------------------------------------------------------ EVENT FEED (old CityNewsFeed panel)

        RectTransform newsPanel; GameObject newsBody; ScrollRect newsScroll; TextMeshProUGUI newsHeader, newsToggle;
        readonly List<(GameObject root, TextMeshProUGUI clock, TextMeshProUGUI text, RawImage icon)> newsRows = new List<(GameObject, TextMeshProUGUI, TextMeshProUGUI, RawImage)>();
        bool newsOpen = true; int newsShown = -1, newsUnread;
        const int NewsWidth = ReferenceHudSkin.RailWidth, NewsHeader = ReferenceHudSkin.HeaderHeight, NewsHeight = ReferenceHudSkin.NewsHeight, NewsMessage = NewsWidth - 111;
        public int NewsRows => newsShown < 0 ? 0 : newsShown;
        public string NewsLatest => op && op.FeedLines.Count > 0 ? op.FeedLines[op.FeedLines.Count - 1].Text : "";

        void BuildNewsFeed()
        {
            var card = LandscapeUI.Panel("NewsFeed", frame, ReferenceHudSkin.RailX, ReferenceHudSkin.NewsTop, NewsWidth, NewsHeight, true); HooliganManager.UIKit.Wp15.Wp15HudGate.Gate(card.gameObject, HooliganManager.UIKit.Wp15.Wp15HudGate.Feed);   // 23 Dec progression
            newsPanel = card.rectTransform; ReferenceHudSkin.RailFrame(card); ReferenceHudSkin.Header(newsPanel, NewsHeader);
            var header = LandscapeUI.Button("NewsToggle", newsPanel, "EVENT FEED", 4, 1, NewsWidth - 8, NewsHeader - 2);
            ((Image)header.targetGraphic).color = Color.clear;
            header.onClick.AddListener(() => { newsOpen = !newsOpen; newsShown = -1; });
            newsHeader = header.GetComponentInChildren<TextMeshProUGUI>();
            LandscapeUI.Place(newsHeader.rectTransform, 8, 0, NewsWidth - 64, NewsHeader - 2);
            newsHeader.alignment = TextAlignmentOptions.Left; newsHeader.fontSizeMin = 18; newsHeader.fontSizeMax = 23; ReferenceHudSkin.Type(newsHeader);
            newsToggle = LandscapeUI.Text("ToggleMark", header.transform, "−", NewsWidth - 48, 0, 32, NewsHeader - 2, 24, LandscapeUI.Muted, true, TextAlignmentOptions.Center);
            newsBody = LandscapeUI.Rect("NewsBody", newsPanel, 6, NewsHeader + 5, NewsWidth - 12, NewsHeight - NewsHeader - 12).gameObject;
            newsScroll = LandscapeUI.Scroll("NewsHistory", newsBody.transform, 0, 0, NewsWidth - 12, NewsHeight - NewsHeader - 12);
            var layout = newsScroll.content.GetComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(3, 3, 0, 2); layout.spacing = 4; layout.childControlHeight = true;
            newsScroll.movementType = ScrollRect.MovementType.Clamped;
            if (HooliganManager.UIKit.Wp15.Wp15SimpleHud.Enabled) { newsOpen = false; toasts = HooliganManager.UIKit.Wp15.Wp15FeedToasts.Police = HooliganManager.UIKit.Wp15.Wp15FeedToasts.Attach(newsPanel, NewsHeader, NewsWidth, () => !newsOpen, () => { newsOpen = true; newsShown = -1; }); }
        }

        void RefreshNews()
        {
            int count = Mathf.Min(op.FeedLines.Count, CityNewsFeed.MaximumEntries);
            if (toasts)
            {   // new lines since the last refresh (FeedHistory grows; FeedLines keeps the last 12)
                int total = op.FeedHistory.Count; if (fedLines < 0 || total < fedLines) fedLines = total;
                int fresh = Mathf.Min(total - fedLines, Mathf.Min(2, op.FeedLines.Count));
                for (int k = op.FeedLines.Count - fresh; k < op.FeedLines.Count; k++) { var fl = op.FeedLines[k]; string ic = fl.Icon ?? ""; toasts.Push(CityNewsFeed.Compact(fl.Text), ic.Contains("alert") || ic.Contains("fight")); }
                fedLines = total;
            }
            if (count == newsShown) return;
            newsUnread += Mathf.Max(0, count - Mathf.Max(0, newsShown)); if (newsOpen) newsUnread = 0;
            newsShown = count;
            newsBody.SetActive(newsOpen); newsPanel.sizeDelta = new Vector2(NewsWidth, newsOpen ? NewsHeight : NewsHeader);
            int first = op.FeedLines.Count - count;
            while (newsRows.Count < count)
            {   // CityNewsFeed.CreateRow
                var image = LandscapeUI.Image("NewsEntry", newsScroll.content, 0, 0, NewsWidth - 18, 66, null, new Color32(5, 17, 27, 255));
                LandscapeUI.LayoutSize(image.gameObject, NewsWidth - 18, 66);
                LandscapeUI.Image("RowSeparator", image.transform, 0, 0, NewsWidth - 18, 1, null, new Color32(40, 59, 72, 255));
                var clock = LandscapeUI.Text("Timestamp", image.transform, "", NewsWidth - 75, 6, 48, 23, 16, LandscapeUI.Muted, false, TextAlignmentOptions.Right);
                var text = LandscapeUI.Text("Message", image.transform, "", 42, 6, NewsMessage, 54, 19, LandscapeUI.White, false);
                ReferenceHudSkin.Type(clock); ReferenceHudSkin.Type(text); text.enableAutoSizing = false; text.alignment = TextAlignmentOptions.TopLeft;
                var icon = ReferenceHudSkin.StatusIcon(image.transform, 10, 2, 7, 38);
                var rt = text.rectTransform; rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = new Vector2(42, 5); rt.offsetMax = new Vector2(-63, -6);
                newsRows.Add((image.gameObject, clock, text, icon));
            }
            for (int i = 0; i < newsRows.Count; i++)
            {
                var row = newsRows[i]; row.root.SetActive(i < count); if (i >= count) continue;
                var f = op.FeedLines[first + i];
                string message = CityNewsFeed.Compact(f.Text); row.text.text = message; row.text.richText = false;
                var le = row.root.GetComponent<LayoutElement>(); le.minHeight = 60; le.preferredHeight = Mathf.Clamp(row.text.GetPreferredValues(message, NewsMessage, 0).y + 14, 59, 96);
                int s = (int)f.Time; row.clock.text = $"{s / 60:00}:{s % 60:00}";
                string ic = f.Icon ?? "";
                int glyph = ic.Contains("alert") || ic.Contains("fight") ? 9 : ic.Contains("check") ? 6 : ic.Contains("cross") ? 3 : 8;   // CityNewsFeed channel glyphs (Police 8)
                ReferenceHudSkin.SetStatusIcon(row.icon, glyph);
            }
            newsHeader.text = "EVENT FEED" + (newsUnread > 0 ? "  ·  " + newsUnread + " NEW" : "");
            newsToggle.text = newsOpen ? "−" : "+";
            if (newsOpen) { Canvas.ForceUpdateCanvases(); newsScroll.verticalNormalizedPosition = 0; }
        }

        // ------------------------------------------------------------------ minimap (old compact frame)

        void BuildMinimap()
        {
            var border = LandscapeUI.Panel("Minimap", frame, 1600 - 18 - 334, 900 - 18 - 224, 334, 224, true); HooliganManager.UIKit.Wp15.Wp15HudGate.Gate(border.gameObject, HooliganManager.UIKit.Wp15.Wp15HudGate.Minimap);   // 23 Dec progression
            border.color = new Color(.025f, .08f, .10f, .98f);
            mapFrame = LandscapeUI.Rect("Frame", border.transform, 2, 2, 330, 220);
            mapFrame.gameObject.AddComponent<RectMask2D>();
            feed = LandscapeUI.Rect("Feed", mapFrame, 0, 0, 330, 220).gameObject.AddComponent<RawImage>();
            feed.raycastTarget = true;
            var tap = feed.gameObject.AddComponent<Button>(); tap.transition = Selectable.Transition.None; tap.onClick.AddListener(MapTap);
            var wash = LandscapeUI.Rect("TacticalWash", mapFrame, 0, 0, 330, 220).gameObject.AddComponent<Image>();
            wash.color = new Color(.01f, .02f, .03f, .08f); wash.raycastTarget = false;
            iconLayer = LandscapeUI.Rect("Icons", mapFrame, 0, 0, 330, 220); HooliganManager.UIKit.Wp15.Wp15MinimapLook.Outline(iconLayer);   // 23 Dec: 1 px dark outline on dots
            var strip = LandscapeUI.Rect("MapHeader", mapFrame, 0, 0, 330, 30).gameObject.AddComponent<Image>(); strip.color = new Color(.03f, .07f, .10f, .92f); strip.raycastTarget = false;   // 25 Dec: the title has its own bar, as on the Hooligan map
            var heading = LandscapeUI.Text("MapHeading", mapFrame, "MINIMAP", 10, 4, 200, 23, 15, LandscapeUI.White, true); heading.raycastTarget = false;
            var north = LandscapeUI.Text("MapNorth", mapFrame, "N", 300, 4, 22, 23, 15, LandscapeUI.White, true); north.raycastTarget = false;
            LandscapeUI.Button("MapZoomIn", mapFrame, "+", 290, 36, 32, 32).onClick.AddListener(() => zoom = Mathf.Clamp(zoom * .8f, .35f, 1f));
            LandscapeUI.Button("MapZoomOut", mapFrame, "-", 290, 74, 32, 32).onClick.AddListener(() => zoom = Mathf.Clamp(zoom * 1.25f, .35f, 1f));
            foreach (var n in new[] { "MapZoomIn", "MapZoomOut" }) { var t = mapFrame.Find(n)?.GetComponentInChildren<TextMeshProUGUI>(); if (t) { LandscapeUI.Place(t.rectTransform, 0, 0, 32, 32); t.enableAutoSizing = false; t.fontSize = 24; t.overflowMode = TextOverflowModes.Overflow; } }   // 25 Dec: the standard side margins left no room for the sign on a 32 px button
            StartCoroutine(RenderMapOnce());
        }

        /// <summary>The area map is rendered once (top-down orthographic, the area camera rect), so the minimap costs no
        /// draw calls per frame; units are UI dots on top.</summary>
        System.Collections.IEnumerator RenderMapOnce()
        {
            yield return null; yield return null;
            var a = AreaLoader.Instance ? AreaLoader.Instance.CurrentArea : null;
            area = a ? a.CameraRect : new Rect(-120, -120, 240, 240);
            float aspect = 330f / 220f;
            // 25 Dec: the same city picture as Home / Matchday; the live top-down shot below is only the fallback
            for (int wait = 0; !CityMinimapPicture.Texture && wait < 300; wait++) yield return null;
            if (CityMinimapPicture.Texture) { picture = true; feed.texture = CityMinimapPicture.Texture; yield break; }
            var c = area.center; float half = Mathf.Max(area.height * .5f, area.width * .5f / aspect) + 6f;
            area = new Rect(c.x - half * aspect, c.y - half, half * 2 * aspect, half * 2);
            mapRt = new RenderTexture(660, 440, 16, RenderTextureFormat.ARGB32) { name = "Police minimap" };
            var go = new GameObject("Police minimap camera"); go.transform.SetParent(transform, false);
            var cam = go.AddComponent<Camera>();
            cam.orthographic = true; cam.orthographicSize = half; cam.aspect = aspect;
            cam.transform.SetPositionAndRotation(new Vector3(c.x, 200f, c.y), Quaternion.Euler(90f, 0, 0));
            cam.nearClipPlane = 1f; cam.farClipPlane = 400f; cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(.05f, .08f, .09f);
            cam.cullingMask = ~(1 << 5);   // no UI layer
            cam.targetTexture = mapRt; cam.enabled = false; HooliganManager.UIKit.Wp15.Wp15MinimapLook.Register(cam);   // 23 Dec: lighter streets
            cam.Render();
            cam.targetTexture = null; Destroy(go);
            feed.texture = mapRt; HooliganManager.UIKit.Wp15.Wp15MinimapLook.Lift(feed.rectTransform);   // 23 Dec: a little lighter
        }

        bool picture;
        Vector2 MapPoint(Vector3 world)
        {
            var view = View();
            if (picture) { var p = CityMinimapPicture.Plane(world); return new Vector2((p.x - view.xMin) / view.width * 330f, (p.y - view.yMin) / view.height * 220f); }
            float u = Mathf.InverseLerp(view.xMin, view.xMax, world.x), v = Mathf.InverseLerp(view.yMin, view.yMax, world.z);
            return new Vector2(u * 330f, v * 220f);
        }

        Rect View()
        {
            var focus = CityCameraRig.Instance ? CityCameraRig.Instance.Focus : new Vector3(area.center.x, 0, area.center.y);
            if (picture) { var p = CityMinimapPicture.Plane(focus); float half = 95f * zoom; return new Rect(p.x - half * 1.5f, p.y - half, half * 3f, half * 2f); }
            float w = area.width * zoom, h = area.height * zoom;
            float x = Mathf.Clamp(focus.x - w * .5f, area.xMin, area.xMax - w), y = Mathf.Clamp(focus.z - h * .5f, area.yMin, area.yMax - h);
            return new Rect(x, y, w, h);
        }

        void MapTap()
        {
            if (!CityCameraRig.Instance || area.width <= 0) return;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(mapFrame, UnityEngine.InputSystem.Pointer.current != null ? UnityEngine.InputSystem.Pointer.current.position.ReadValue() : Vector2.zero, canvas.worldCamera, out var local);
            var r = mapFrame.rect; var view = View();
            var world = new Vector3(Mathf.Lerp(view.xMin, view.xMax, Mathf.InverseLerp(r.xMin, r.xMax, local.x)), 0, Mathf.Lerp(view.yMin, view.yMax, Mathf.InverseLerp(r.yMin, r.yMax, local.y)));
            if (picture) world = CityMinimapPicture.Ground(new Vector2(world.x, world.z));
            op.StopFollow(); CityCameraRig.Instance.FocusOn(world);
        }

        Image Dot(int i)
        {
            while (dots.Count <= i)
            {
                var d = LandscapeUI.Rect("Dot", iconLayer, 0, 0, 10, 10).gameObject.AddComponent<Image>(); d.raycastTarget = false;
                var rt = d.rectTransform; rt.anchorMin = rt.anchorMax = Vector2.zero; rt.pivot = new Vector2(.5f, .5f);
                dots.Add(d);
            }
            return dots[i];
        }

        void RefreshMap()
        {
            if (!feed || area.width <= 0 || Time.unscaledTime < nextDots) return;
            nextDots = Time.unscaledTime + .2f;
            var view = View();
            feed.uvRect = picture ? CityMinimapPicture.Crop(view.center, view.height * .5f, 1.5f) : new Rect((view.xMin - area.xMin) / area.width, (view.yMin - area.yMin) / area.height, view.width / area.width, view.height / area.height);
            int n = 0;
            void Put(Vector3 world, Color c, float size)
            {
                var p = MapPoint(world); if (p.x < 0 || p.y < 0 || p.x > 330 || p.y > 220) return;
                var d = Dot(n++); d.color = c; d.rectTransform.anchoredPosition = p; d.rectTransform.sizeDelta = Vector2.one * size;
                if (!d.gameObject.activeSelf) d.gameObject.SetActive(true);
            }
            foreach (var g in PoliceOperation.Groups) if (g && g.LiveCount > 0)
                    Put(g.Centre, g.Side == GroupSide.Away ? new Color(.3f, .55f, 1f) : g.Side == GroupSide.Protest || g.Side == GroupSide.Counter ? new Color(.85f, .85f, .85f) : new Color(1f, .25f, .2f), 9f + Mathf.Min(10f, g.LiveCount * .5f));
            foreach (var t in op.Teams) if (t && t.Strength > 0) Put(t.Centre, t.Selected ? new Color(.45f, 1f, .45f) : new Color(.84f, .93f, .1f), t.Selected ? 12f : 9f);
            foreach (var m in op.Markers) if (m != null && !m.Done) Put(m.Position, new Color(1f, .68f, .1f), 8f);
            for (int i = n; i < dots.Count; i++) if (dots[i].gameObject.activeSelf) dots[i].gameObject.SetActive(false);
        }

        // ------------------------------------------------------------------ buttons

        void ShowMe()
        {
            if (!CityCameraRig.Instance) return;
            var m = op.Markers.FirstOrDefault(x => x != null && !x.Done);
            var at = op.ObjectiveArrowText != null ? op.ObjectiveArrowPosition : m != null ? m.Position : op.Teams.Count > 0 ? op.Teams[0].Centre : Vector3.zero;
            op.StopFollow(); CityCameraRig.Instance.FocusOn(at);
        }

        void Send()
        {
            var m = op.Markers.FirstOrDefault(x => x != null && x.Waiting);
            if (m == null) { ShowMe(); return; }
            op.TapMarker(m); op.MarkerSend();
        }

        void NextTeam()
        {
            if (op.Teams.Count == 0) return;
            int i = op.Selected ? op.Teams.IndexOf(op.Selected) : -1;
            for (int k = 1; k <= op.Teams.Count; k++) { var t = op.Teams[(i + k) % op.Teams.Count]; if (t && t.Available > 0) { op.SelectTeam(t); return; } }
        }

        public void ExitToMenu()
        {
            if (op.Career != null) PoliceSave.Save(op.Career);
            PoliceMode.End();
            GameManager.LoadScene(GameManager.SCENE_MAIN_MENU, "OPERATION SAVED", "Police career stored apart from the firm.");
        }

        // ------------------------------------------------------------------ refresh

        void Set(TextMeshProUGUI t, string s) { if (!t) return; if (shown.TryGetValue(t, out var was) && was == s) return; shown[t] = s; t.text = s; }

        float nextText;
        // 23 Dec (GC pass): the caption/objective/squad strings were rebuilt every frame (interpolation, LINQ); 10 Hz is invisible and Set() skips unchanged text anyway
        void Update()
        {
            if (!op) return;
            if (Time.unscaledTime >= nextText) { nextText = Time.unscaledTime + .1f; RefreshTexts(); }
            RefreshMap();
        }

        void RefreshTexts()
        {
            if (!op) return;
            float po = op.PublicOrder;
            string poColour = po >= 60 ? "5CFF52" : po >= 35 ? "FFAE1A" : "FF4A3A";
            string esc = op.Escalation > 0 ? $" · <color=#{(op.Escalation >= 2 ? "FF4A3A" : "FFAE1A")}>{PoliceOperation.EscalationNames[op.Escalation]}</color>" : "";
            Set(caption, $"POLICE · {op.Title} · {op.Clock} · <color=#{poColour}>PUBLIC ORDER {po:0}</color>{esc}");
            Set(shiftTitle, op.MatchCard != null ? $"{op.Stage.ToString().ToUpperInvariant()} · {op.MatchCard}" : $"{op.Stage.ToString().ToUpperInvariant()} · {op.Card}");
            PoliceOperation.Objective firstOpen = null;   // the goal being worked on: breathing icon
            for (int k = 0; k < op.Objectives.Count && firstOpen == null; k++) { var x = op.Objectives[k]; if (x != null && x.Main && !x.Done && !x.Failed) firstOpen = x; }
            for (int i = 0; i < taskTitles.Length; i++)
            {
                var o = i < op.Objectives.Count ? op.Objectives[i] : null;
                if (ticks[i].gameObject.activeSelf != (o != null)) ticks[i].gameObject.SetActive(o != null);
                ticks[i].SetComplete(o != null && o.Done && !o.Failed);
                Set(taskTitles[i], o == null ? "" : (o.Failed && !compactRail ? "<color=#FF4A3A>" + o.Text + "</color>" : o.Text) + (o.Main ? "" : " <color=#9BADB5>(bonus)</color>"));
                Set(taskProgress[i], o == null || compactRail ? "" : o.Failed ? "FAIL" : o.Done ? "DONE" : "");
                if (compactRail) compactRail.SetRow(i, o == null ? HooliganManager.UIKit.Wp15.Wp15GoalState.None : o.Failed ? HooliganManager.UIKit.Wp15.Wp15GoalState.Failed : o.Done ? HooliganManager.UIKit.Wp15.Wp15GoalState.Done : o == firstOpen ? HooliganManager.UIKit.Wp15.Wp15GoalState.Current : HooliganManager.UIKit.Wp15.Wp15GoalState.Pending);
            }
            RefreshNews();
            bool radio = Time.time < op.RadioUntil;
            if (radio) HooliganManager.UIKit.Wp15.Wp15UnlockCoach.Speak(op.RadioWho, op.RadioLine, op.RadioPortrait);   // 24 Dec: the line + speaker portrait in the coach slot (deduped, one message at a time)
            var next = op.Markers.FirstOrDefault(x => x != null && x.Waiting);
            bool strip = op.Stage != PoliceOperation.Phase.Briefing && (radio || next != null || !string.IsNullOrEmpty(op.ObjectiveArrowText));   // 25 Dec: no empty bar behind the briefing card
            var coachRow = coachText.transform.parent; if (coachRow.localScale.x > .5f != strip) coachRow.localScale = strip ? Vector3.one : Vector3.zero;
            Set(coachText, radio ? $"<b>{op.RadioWho.ToUpperInvariant()}:</b> {op.RadioLine}" : next != null ? $"NEXT: {next.Text}" : op.ObjectiveArrowText ?? "");
            Set(coachLabel, next != null ? "SEND" : "SHOW ME");
            var c = op.Career;
            int vansFree = op.Vans.Count(v => v && !v.Gone && !v.Riot && v.Count < v.Capacity);
            if (chipBudget)
            {
                if (c != null)
                {
                    if (c.budget != shownBudget) { shownBudget = c.budget; chipBudget.SetText("\u00A3" + HooliganManager.UIKit.Wp15.Wp15SimpleHud.Short(c.budget)); chipBudget.Tint(c.budget < 0 ? HooliganManager.UIKit.Wp15.Wp15SimpleHud.Bad : Color.white); }
                    chipCells.Set(c.cellsUsed, c.cells, c.cells > 0 ? c.cellsUsed / (float)c.cells : 0f);
                    chipVans.Set(vansFree);
                }
            }
            else             Set(transportText, c != null ? $"£{c.budget:N0} budget\nCELLS {c.cellsUsed}/{c.cells} · VANS {vansFree}\n{c.rank}" : "");
            Set(followLabel, op.Following ? "FOLLOWING" : "FOLLOW");
            Set(squadTitle, op.Selected ? $"SELECTED OFFICERS ({op.Selected.Available})" : "SELECTED OFFICERS (0)");
            foreach (var (b, t, team) in rows)
            {
                if (!team) continue;
                string note = team.Note.Length > 0 ? " · " + team.Note : team.Busy.Count > 0 ? $" · {team.Busy.Count} ON A CALL" : "";
                if (rings.TryGetValue(team, out var ring)) { ring.Set(team.HealthPercent / 100f, team.Stamina / 100f); Set(t, $"{team.TeamTitle}\n<size=80%>{team.Available}/{team.Strength}{note}</size>"); }
                else                 Set(t, $"{team.TeamTitle} · {team.UnitName}\n<size=80%>{team.Available}/{team.Strength} on duty · HP {team.HealthPercent:0}% · STA {team.Stamina:0}%{note}</size>");
                if (bars.TryGetValue(team, out var br)) { br.hp.anchorMax = new Vector2(Mathf.Clamp01(team.HealthPercent / 100f), 1); br.sta.anchorMax = new Vector2(Mathf.Clamp01(team.Stamina / 100f), 1); }
                t.color = team.Selected ? new Color(.35f, .8f, 1f) : team.Available == 0 ? LandscapeUI.Muted : LandscapeUI.White;
                if (frames.TryGetValue(team, out var fr)) fr.SetSelected(team.Selected);
            }
        }

        /// <summary>Captures: draw this canvas into the camera for one render (as PoliceHud).</summary>
        public void ForCapture(Camera cam, bool on)
        {
            if (!canvas) return;
            canvas.renderMode = on ? RenderMode.ScreenSpaceCamera : RenderMode.ScreenSpaceOverlay;
            canvas.worldCamera = on ? cam : null; canvas.planeDistance = 1.2f;
            Canvas.ForceUpdateCanvases();
        }

        void OnDestroy() { if (mapRt) { mapRt.Release(); Destroy(mapRt); } }
    }
}
