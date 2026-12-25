using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using HooliganManager.NewCity;

namespace HooliganManager.UIKit.Wp15
{
    /// <summary>
    /// 24 Dec mockups 09 / 10 / 11 ("Floodlit Night"): the main menu's Crew, Missions and Ranks open these full-screen pages instead of
    /// the old DashboardScene town UI. Same frame as the Shop: blurred key art + dim, back chevron, title, currency pills. Units = mockup px x 1.25.
    /// The pages only read the save (PlayerData, FirmMissions, PlayerProgression); claims go through FirmMissions like the main menu.
    /// </summary>
    public abstract class Wp15FirmPage : Wp15Screen
    {
        protected RectTransform content;
        protected abstract string Title { get; }

        protected void Header()
        {
            var cover = Wp15CoverImage.Create(Back, Resources.Load<Texture2D>(Wp15CoverImage.MenuBackgroundPath));
            cover.image.color = new Color(.36f, .38f, .42f, 1f);
            var dim = Wp15Ui.Dim(Back, false); dim.color = new Color(.02f, .03f, .06f, .62f); dim.raycastTarget = true;   // 25 Dec: a tap on an empty place must not press the menu page below
            var back = Wp15Ui.IconButton(Safe, "back", "Back", Wp15Anchor.TopLeft, 60, 50, 110);
            back.Clicked += Hide;
            var title = Wp15Ui.Text(Safe, Title, Wp15Anchor.TopLeft, 200, 50, 700, 110, 80, T.text, true);
            var bar = Wp15CurrencyBar.Create(Safe, Wp15Anchor.TopRight, 60, 64, true, true);
            Enter(back, Wp15Enter.SlideDown, 0f); Enter(title, Wp15Enter.SlideDown, .03f); if (bar) Enter(bar, Wp15Enter.SlideDown, .06f);   // motion pass 2: header slides down
        }

        protected RectTransform NewContent(float left, float bottom, float right, float top)
        {
            if (content) Destroy(content.gameObject);
            content = Wp15Ui.Rect("Content", Safe); Wp15Ui.Fill(content, left, bottom, right, top);
            return content;
        }

        protected override void OnShown() => Rebuild();
        protected abstract void Rebuild();

        protected static PlayerData Data => GameManager.Data;

        /// <summary>A glass rail of tab buttons (like the Shop). The selected one is gold.</summary>
        protected static Wp15Button[] Rail(Transform parent, string[] names, string[] icons, System.Action<int> select)
        {
            var rail = Wp15Ui.Panel("Tabs", parent, Wp15Anchor.TopLeft, 60, 220, 370, names.Length * 110 + (names.Length - 1) * 10 + 40);
            if (parent.GetComponentInParent<Wp15FirmPage>() is Wp15FirmPage page) page.Enter(rail, Wp15Enter.SlideLeft, .06f);   // tabs slide in from the left
            var list = Wp15Ui.Rect("List", rail.transform); Wp15Ui.Fill(list, 20, 20, 20, 20); Wp15Ui.Column(list, 10);
            var bs = new Wp15Button[names.Length];
            for (int i = 0; i < names.Length; i++)
            {
                int k = i;
                bs[i] = Wp15Ui.Button(list, names[i], icons[i], Wp15Accent.Steel, Wp15ButtonSize.Medium, Wp15Anchor.TopLeft, 0, 0, 330);
                Wp15Ui.Size(bs[i], 330, 110);
                bs[i].Clicked += () => select(k);
            }
            return bs;
        }

        protected static Image GlassRow(Transform parent, string name, bool gold = false)
        {
            var r = Wp15Ui.Image(name, parent, Wp15Glass.Panel(false), gold ? new Color(1f, .78f, .38f, 1f) : Color.white);   // navy glass like the shop cards (gold for the player)
            r.type = Image.Type.Sliced; r.pixelsPerUnitMultiplier = 1.6f; return r;
        }

        /// <summary>Motion pass 2: the children of a list rise in one by one (fade + 24 px + scale), 50 ms apart.</summary>
        protected static void RiseChildren(Transform parent, float delay, float step = .05f)
        {
            if (!parent || !Application.isPlaying) return;
            var items = new RectTransform[parent.childCount];
            for (int i = 0; i < items.Length; i++) items[i] = parent.GetChild(i) as RectTransform;
            Wp15Motion.Rise(items, delay, step);
        }

        protected static void Line(Transform parent, float left, float right, float top)
        {
            var h = Wp15Glass.Hairline(parent, .6f); Wp15Ui.FillWidth(h.rectTransform, left, right, top, 2);
        }
    }

    // =====================================================================================================================
    /// <summary>Mockup 09: the crew as cards (unit portrait in the team frame, name, role, level, HP / STR) and the firm's stats.</summary>
    public sealed partial class Wp15CrewScreen : Wp15FirmPage
    {
        static Wp15CrewScreen instance; Wp15Button[] tabs; int tab;
        protected override string Title => "Crew";

        public static Wp15CrewScreen Open()
        {
            if (!instance) { instance = Create<Wp15CrewScreen>("WP15 Crew", 400); if (Application.isPlaying) DontDestroyOnLoad(instance.gameObject); }
            instance.spawnAt = null; instance.closed = null; instance.tab = 0;
            instance.canvas.sortingOrder = BattleManager.instance ? 30400 : 400;   // in a match: above the city HUD, below the popups
            instance.Show(); return instance;
        }

        /// <summary>24 Dec developer: the same page in Home territory. New lads appear at <paramref name="at"/>; <paramref name="onClosed"/> runs on Back.</summary>
        /// <summary>Opens on a tab: 0 Crew, 1 Recovery, 2 Power-ups, 3 Upgrades.</summary>
        public static Wp15CrewScreen OpenTab(int t) { var s = Open(); s.tab = Mathf.Clamp(t, 0, 3); s.Rebuild(); return s; }
        public static Wp15CrewScreen OpenInCity(Vector3 at, System.Action onClosed = null)
        { var s = Open(); s.spawnAt = at; s.closed = onClosed; return s; }

        public static bool IsUp => instance && instance.gameObject.activeInHierarchy;
        Vector3? spawnAt; System.Action closed;
        public override void Hide() { base.Hide(); var c = closed; closed = null; c?.Invoke(); }
        void OnDestroy() { if (instance == this) instance = null; }

        protected override void Build()
        {
            Header();
            tabs = Rail(Safe, new[] { "Crew", "Recovery", "Power-ups", "Upgrades" }, new[] { "crew", "medkit", "special", "attack" }, i => { if (i == tab) return; tab = i; Rebuild(); });
        }

        protected override void Rebuild()
        {
            for (int i = 0; i < tabs.Length; i++) tabs[i].SetAccent(i == tab ? Wp15Accent.Reward : Wp15Accent.Steel);
            { int hurt = 0; if (Data?.RecruitedAgents != null) foreach (var a in Data.RecruitedAgents) if (a != null && a.NeedsCare) hurt++; tabs[1].SetBadge(hurt); }
            if (tab == 1) { BuildRecovery(); return; }
            if (tab == 2) { BuildBoosts(); return; }
            if (tab == 3) { BuildUpgrades(); return; }
            NewContent(410, 0, 0, 0);
            var d = Data; var roster = new List<AgentData>();
            if (d?.RecruitedAgents != null) foreach (var a in d.RecruitedAgents) if (a != null) roster.Add(a);

            // ---- right: the firm (560 x full height)
            var side = Wp15Ui.Panel("Firm", content, Wp15Anchor.TopRight, 60, 220, 560, 1040);
            { var st = side.rectTransform; st.anchorMin = new Vector2(1, 0); st.anchorMax = new Vector2(1, 1); st.offsetMin = new Vector2(-620, 50); st.offsetMax = new Vector2(-60, -220); }
            var crest = Wp15Crest.Create(side.transform, Wp15Anchor.Top, 0, 40, 250, Data);   // 25 Dec: the player's chosen crest
            string firm = d != null && !string.IsNullOrEmpty(d.FirmName) ? d.FirmName : "Unnamed firm";   // "YOUR FIRM" is the eyebrow under it
            var fn = Wp15Ui.Text(side.transform, firm, Wp15Anchor.Top, 0, 300, 500, 70, 55, Color.white, true, TextAlignmentOptions.Center);
            fn.enableAutoSizing = true; fn.fontSizeMin = 34; fn.textWrappingMode = TextWrappingModes.NoWrap;
            var eb = Wp15Ui.Text(side.transform, "YOUR FIRM", Wp15Anchor.Top, 0, 372, 500, 34, 24, Wp15Glass.Gold, false, TextAlignmentOptions.Center); eb.characterSpacing = 12; eb.fontStyle = FontStyles.Bold;
            Line(side.transform, 40, 40, 430);
            float str = 0; foreach (var a in roster) str += a.Strength;
            int cap = BattleManager.instance ? BattleManager.instance.maxPlayerAgents : 12;   // the crew cap (BattleManager.maxPlayerAgents, 12 by default)
            Stat(side.transform, 470, "crew", "Lads", roster.Count + " / " + cap, Color.white);
            Stat(side.transform, 575, "attack", "Strength", Mathf.RoundToInt(str).ToString("N0"), Color.white);
            int morale = d != null ? d.FanMorale : 0;
            Stat(side.transform, 680, "rep", "Morale", morale + "%", morale >= 60 ? Wp15Theme.Hex(0x7CF0AE) : morale >= 35 ? Wp15Glass.Gold : Wp15Theme.Hex(0xFF9BA1));
            var rec = Wp15Ui.Button(side.transform, "Recruit", "plus", Wp15Accent.Firm, Wp15ButtonSize.Large, Wp15Anchor.Bottom, 0, 100, 480);
            rec.Primary(); rec.Clicked += Recruit;
            Wp15Ui.Text(side.transform, d != null ? $"£{HomeTerritorySystem.RecruitCost(d):N0} per lad" : "", Wp15Anchor.Bottom, 0, 40, 500, 44, 28, Wp15Glass.Muted, false, TextAlignmentOptions.Center);
            Wp15Motion.In(side, new Vector2(260, 0), .08f);   // from the right

            // ---- left: the cards (scrolls when the crew is big)
            if (roster.Count == 0) { Empty(); return; }
            // 25 Dec (18:9 bug): viewport (mask + transparent raycast plate so a drag anywhere scrolls) -> content (grid + fitter).
            // Wp15FitGrid picks 3-5 columns from the real width and spreads them, so the cards fill the space up to the firm panel.
            var view = Wp15Ui.Rect("Cards", content); Wp15Ui.Fill(view, 60, 50, 60 + 560 + 40, 220);
            var sr = Wp15Ui.ScrollList(view, out var grid, "Grid");   // 25 Dec: the shared scroll helper (mask + hit plate + top-stretch content + fitter)
            var gl = grid.gameObject.AddComponent<GridLayoutGroup>(); gl.cellSize = new Vector2(390, 505); gl.spacing = new Vector2(40, 30); gl.startAxis = GridLayoutGroup.Axis.Horizontal;
            gl.padding = new RectOffset(0, 0, 8, 40); gl.childAlignment = TextAnchor.UpperCenter;
            gl.constraint = GridLayoutGroup.Constraint.FixedColumnCount; gl.constraintCount = 4;
            view.gameObject.AddComponent<Wp15FitGrid>().grid = gl;
            float maxStr = 1f; foreach (var a in roster) maxStr = Mathf.Max(maxStr, a.Strength);
            var pops = new List<RectTransform>();
            for (int i = 0; i < roster.Count; i++) pops.Add(Card(grid, roster[i], i == 0, maxStr));
            if (!CrewRecruitment.Full(d)) pops.Add(FreeSlot(grid));
            Wp15Ui.ScrollRefresh(sr, true);
            Wp15Motion.Rise(pops.ToArray(), .1f, .05f);   // cards rise in, 50 ms apart
        }

        static void Stat(Transform parent, float y, string icon, string label, string value, Color valueColor)
        {
            var ic = Wp15Ui.Image("Icon_" + icon, parent, Wp15Anchor.TopLeft, 40, y, 84, 84, Wp15Atlas.Icon(icon), Color.white); ic.preserveAspect = true;
            Wp15Ui.Text(parent, label, Wp15Anchor.TopLeft, 140, y + 14, 220, 56, 36, Wp15Glass.Body);
            Wp15Ui.Text(parent, value, Wp15Anchor.TopRight, 40, y + 8, 200, 70, 52, valueColor, true, TextAlignmentOptions.MidlineRight);
        }

        RectTransform Card(Transform parent, AgentData a, bool leader, float maxStr)
        {
            var card = Wp15Ui.Panel("Lad_" + a.AgentName, parent, Wp15Anchor.TopLeft, 0, 0, 390, 505);
            if (leader) { var o = card.gameObject.AddComponent<Outline>(); o.effectColor = new Color(Wp15Glass.Gold.r, Wp15Glass.Gold.g, Wp15Glass.Gold.b, .9f); o.effectDistance = new Vector2(2, -2); }
            var slot = Wp15Ui.Rect("Portrait", card.transform, Wp15Anchor.TopLeft, 20, 20, 350, 275);
            var frame = Wp15PortraitFrame.Build(slot, Wp15PortraitTeam.Crew);
            frame.Set(LadLooks.Avatar(a), Wp15Crest.For(Data)); frame.SetSelected(false);
            if (leader) Wp15Ui.Tag(card.transform, "Leader", Wp15Glass.Gold, Wp15Theme.Hex(0x3A2205), Wp15Anchor.TopLeft, 34, 34, 44, 26);
            var lv = Wp15Ui.Image("Level", card.transform, Wp15Anchor.TopRight, 34, 250, 76, 76, Wp15Atlas.Get("circle"), Wp15Glass.Gold);
            { var s = lv.gameObject.AddComponent<Shadow>(); s.effectColor = Wp15Theme.Hex(0x7E4E0B); s.effectDistance = new Vector2(0, -5); }
            Wp15Ui.Text(lv.transform, (a.FightLevel + 1).ToString(), Wp15Anchor.Center, 0, 0, 70, 70, 38, Wp15Theme.Hex(0x3A2205), true, TextAlignmentOptions.Center);
            var nm = Wp15Ui.Text(card.transform, a.AgentName, Wp15Anchor.TopLeft, 26, 308, 300, 56, 46, Color.white, true);
            nm.enableAutoSizing = true; nm.fontSizeMin = 30; nm.textWrappingMode = TextWrappingModes.NoWrap;
            string role = !string.IsNullOrEmpty(a.ManagementRole) ? Cap(a.ManagementRole) : leader ? "Leader" : "Lad";
            Wp15Ui.Text(card.transform, leader && role != "Leader" ? "Leader · " + role : role, Wp15Anchor.TopLeft, 26, 364, 340, 36, 28, Wp15Glass.Muted);
            Bar(card.transform, 418, "HP", a.MaxHp > 0 ? a.CurrentHp / a.MaxHp : 1f, Wp15Theme.Hex(0x22B862));
            Bar(card.transform, 452, "STR", a.Strength / maxStr, Wp15Glass.Gold);
            return card.rectTransform;
        }

        static string Cap(string s) => string.IsNullOrEmpty(s) ? s : char.ToUpperInvariant(s[0]) + s.Substring(1).ToLowerInvariant();

        static void Bar(Transform parent, float y, string label, float v, Color c)
        {
            var t = Wp15Ui.Text(parent, label, Wp15Anchor.TopLeft, 26, y - 6, 70, 30, 22, Wp15Glass.Muted); t.fontStyle = FontStyles.Bold; t.characterSpacing = 6;
            Wp15Ui.Meter(parent, Wp15Anchor.TopLeft, 96, y, 268, 15, Mathf.Clamp01(v), c).Animate(Mathf.Clamp01(v), .7f, .3f);
        }

        RectTransform FreeSlot(Transform parent)
        {
            var d0 = Data; var card = Wp15Ui.Panel("FreeSlot", parent, Wp15Anchor.TopLeft, 0, 0, 390, 505);
            card.color = new Color(1, 1, 1, .6f);
            var ic = Wp15Ui.Image("Icon", card.transform, Wp15Anchor.Top, 0, 120, 150, 150, Wp15Atlas.Icon("crew"), Color.white); ic.preserveAspect = true;
            Wp15Ui.Text(card.transform, "Free slot", Wp15Anchor.Top, 0, 290, 340, 50, 38, Color.white, true, TextAlignmentOptions.Center);
            Wp15Ui.Text(card.transform, d0 != null ? $"Tap to recruit\n£{HomeTerritorySystem.RecruitCost(d0):N0}" : "Tap to recruit", Wp15Anchor.Top, 0, 345, 340, 80, 28, Wp15Glass.Muted, false, TextAlignmentOptions.Center);
            var b = card.gameObject.AddComponent<Button>(); b.transition = Selectable.Transition.None; b.onClick.AddListener(Recruit);
            return card.rectTransform;
        }

        void Empty()
        {
            var box = Wp15Ui.Panel("Empty", content, Wp15Anchor.TopLeft, 60, 220, 1680, 1040);
            { var bt = box.rectTransform; bt.anchorMin = Vector2.zero; bt.anchorMax = Vector2.one; bt.offsetMin = new Vector2(60, 50); bt.offsetMax = new Vector2(-(60 + 560 + 40), -220); }
            var crest = Wp15Crest.Create(box.transform, Wp15Anchor.Center, 0, -170, 340, Data);
            Wp15Ui.Text(box.transform, "Recruit your first lads", Wp15Anchor.Center, 0, 60, 1200, 90, 70, Color.white, true, TextAlignmentOptions.Center);
            Wp15Ui.Text(box.transform, "Pay once and a new lad joins your crew straight away.", Wp15Anchor.Center, 0, 140, 1200, 50, 32, Wp15Glass.Muted, false, TextAlignmentOptions.Center);
            var b = Wp15Ui.Button(box.transform, "Recruit", "plus", Wp15Accent.Firm, Wp15ButtonSize.Large, Wp15Anchor.Center, 0, 260, 480);
            b.Primary(); b.Clicked += Recruit;
            Wp15Motion.In(box, new Vector2(0, -24), .06f);
        }

        /// <summary>24 Dec developer: recruiting happens right here. It never leaves the page; playing Home is the PLAY button's job.</summary>
        void Recruit()
        {
            if (Data == null) { Wp15Toast.Show("Press PLAY to start your firm first"); return; }
            if (CrewRecruitment.Full(Data)) { Wp15Toast.Show("Crew is full"); return; }
            if (!EconomyService.CanAfford(Currency.Cash, HomeTerritorySystem.RecruitCost(Data))) { Wp15Toast.Show($"You need £{HomeTerritorySystem.RecruitCost(Data):N0}"); return; }
            Wp15Popups.Confirm("New lad?", "Recruit a lad", "They join your crew straight away.", "crew", Currency.Cash, HomeTerritorySystem.RecruitCost(Data), "Recruit", () =>
            {
                var lad = CrewRecruitment.Recruit(Data, out string error, spawnAt);
                Wp15Toast.Show(lad != null ? lad.AgentName + " joined your crew" : error);
                if (lad == null) return;
                Rebuild();
                var mm = FindFirstObjectByType<Wp15MainMenuScreen>(); if (mm) mm.Refresh();
            });
        }
    }

    // =====================================================================================================================
    /// <summary>Mockup 10: Daily objectives (claim), the campaign levels (Hooligan L1-L12, Police L1-L7) and the firm missions.</summary>
    public sealed class Wp15MissionsScreen : Wp15FirmPage
    {
        static Wp15MissionsScreen instance;
        protected override string Title => "Missions";
        Wp15Button[] tabs; int tab;

        public static Wp15MissionsScreen Open(int tab = 0)
        {
            if (!instance) { instance = Create<Wp15MissionsScreen>("WP15 Missions", 400); if (Application.isPlaying) DontDestroyOnLoad(instance.gameObject); }
            instance.tab = Mathf.Clamp(tab, 0, 2); instance.Show(); return instance;
        }
        void OnDestroy() { if (instance == this) instance = null; }

        protected override void Build()
        {
            Header();
            tabs = Rail(Safe, new[] { "Daily", "Campaign", "Firm" }, new[] { "bell", "flag", "crest" }, i => { int dir = i > tab ? 1 : -1; if (i == tab) return; tab = i; Rebuild(); Wp15Motion.In(content, new Vector2(220 * dir, 0)); });   // tab switch cross-slides
        }

        protected override void Rebuild()
        {
            for (int i = 0; i < tabs.Length; i++) tabs[i].SetAccent(i == tab ? Wp15Accent.Reward : Wp15Accent.Steel);
            NewContent(470, 50, 60, 220);
            var d = Data;
            if (tab == 0)
            {
                var list = d != null ? FirmMissions.Get(d, 1) : new FirmMissions.Mission[0];
                var box = Wp15Ui.Panel("Objectives", content, Wp15Anchor.TopLeft, 0, 0, 1870, 790); Wp15Ui.FillWidth(box.rectTransform, 0, 0, 0, 790);
                Wp15Ui.Text(box.transform, "Today's objectives", Wp15Anchor.TopLeft, 40, 26, 800, 60, 50, T.text, true);
                Wp15Ui.Text(box.transform, d != null ? $"Matchday {Mathf.Max(1, d.MatchDay)}" : "", Wp15Anchor.TopRight, 40, 34, 600, 44, 32, Wp15Glass.Muted, false, TextAlignmentOptions.MidlineRight);
                var view0 = Wp15Ui.Rect("View", box.transform); Wp15Ui.Fill(view0, 30, 20, 30, 110);
                var sr = Wp15Ui.ScrollList(view0, out var rows, "Rows"); Wp15Ui.Column(rows, 12);
                if (list.Length == 0) Wp15Ui.Text(rows, "Start a career to get objectives", Wp15Anchor.TopLeft, 0, 0, 1200, 60, 34, Wp15Glass.Muted);
                foreach (var m in list) MissionRow(rows, d, m, true);
                Wp15Ui.ScrollRefresh(sr, true);
                RiseChildren(rows, .08f);
                Campaign(content, 820, PlayerProgression.Mode.Hooligan, 250);
            }
            else if (tab == 1)
            {
                Campaign(content, 0, PlayerProgression.Mode.Hooligan, 330);
                Campaign(content, 360, PlayerProgression.Mode.Police, 330);
                var play = Wp15Ui.Button(content, "Play next level", "play", Wp15Accent.Firm, Wp15ButtonSize.Large, Wp15Anchor.TopLeft, 0, 740, 620);
                play.Primary(); play.Clicked += () => { Hide(); Wp15Router.Request(Wp15Router.Play); };
            }
            else
            {
                var list = d != null ? FirmMissions.Get(d, 0) : new FirmMissions.Mission[0];
                var box = Wp15Ui.Panel("FirmMissions", content, Wp15Anchor.TopLeft, 0, 0, 1870, 1080);
                { var bt = box.rectTransform; bt.anchorMin = Vector2.zero; bt.anchorMax = Vector2.one; bt.offsetMin = bt.offsetMax = Vector2.zero; }
                Wp15Ui.Text(box.transform, "Firm missions", Wp15Anchor.TopLeft, 40, 26, 800, 60, 50, T.text, true);
                var view = Wp15Ui.Rect("View", box.transform); Wp15Ui.Fill(view, 30, 30, 30, 110);
                var sr = Wp15Ui.ScrollList(view, out var rows, "Rows"); Wp15Ui.Column(rows, 12);
                if (list.Length == 0) Wp15Ui.Text(rows, "Start a career to see the firm's missions", Wp15Anchor.TopLeft, 0, 0, 1200, 60, 34, Wp15Glass.Muted);
                foreach (var m in list) MissionRow(rows, d, m, false);
                Wp15Ui.ScrollRefresh(sr, true);
                RiseChildren(rows, .08f);
            }
        }

        static string IconFor(string id) =>
            id.StartsWith("campaign_") ? "flag" : id.EndsWith("crew") ? "crew" : id.EndsWith("morale") ? "rep" : id.EndsWith("funds") ? "cur_cash" : id.EndsWith("training") ? "attack" : "run";

        void MissionRow(Transform parent, PlayerData d, FirmMissions.Mission m, bool claimable)
        {
            bool claimed = FirmMissions.Claimed(d, m.id), ready = !claimed && m.progress >= m.target;
            var row = GlassRow(parent, "Mission_" + m.id, claimable && ready); Wp15Ui.Size(row, 1810, 116);
            var le = row.gameObject.AddComponent<LayoutElement>(); le.preferredHeight = 116; le.minHeight = 116;
            if (claimed) row.color = new Color(row.color.r, row.color.g, row.color.b, row.color.a * .6f);
            string ic = IconFor(m.id);
            Wp15Ui.Image("Icon", row.transform, Wp15Anchor.Left, 20, 0, 96, 96, ic.StartsWith("cur_") ? Wp15Atlas.Get(ic) : Wp15Atlas.Icon(ic), Color.white).preserveAspect = true;
            string title = System.Globalization.CultureInfo.InvariantCulture.TextInfo.ToTitleCase((m.title ?? "").ToLowerInvariant());
            var tt = Wp15Ui.Text(row.transform, title, Wp15Anchor.Left, 140, 0, 760, 70, 40, claimed ? Wp15Glass.Muted : Color.white, true);
            tt.enableAutoSizing = true; tt.fontSizeMin = 26; tt.textWrappingMode = TextWrappingModes.NoWrap; tt.overflowMode = TextOverflowModes.Ellipsis;
            float p = m.target > 0 ? Mathf.Clamp01(m.progress / (float)m.target) : 1f;
            string prog = m.target >= 1000 ? $"{Mathf.Min(m.progress, m.target) / 1000f:0.#}k / {m.target / 1000f:0.#}k" : $"{Mathf.Min(m.progress, m.target)} / {m.target}";
            Wp15Ui.Text(row.transform, "Progress", Wp15Anchor.TopRight, 650, 22, 200, 36, 26, Wp15Glass.Muted);
            Wp15Ui.Text(row.transform, prog, Wp15Anchor.TopRight, 500, 22, 220, 36, 28, Color.white, true, TextAlignmentOptions.MidlineRight);
            Wp15Ui.Meter(row.transform, Wp15Anchor.TopRight, 500, 70, 420, 16, p, claimed ? Wp15Theme.Hex(0x22B862) : Wp15Glass.Gold).Animate(p, .7f, .2f + row.transform.GetSiblingIndex() * .05f);
            Wp15Ui.Image("Reward", row.transform, Wp15Anchor.Right, 370, 0, 80, 80, Wp15Atlas.Get("cur_cash"), Color.white).preserveAspect = true;
            Wp15Ui.Text(row.transform, m.reward.ToString("N0"), Wp15Anchor.Right, 250, 0, 120, 60, 40, Color.white, true);
            if (claimable && ready)
            {
                var b = Wp15Ui.Button(row.transform, "Claim", null, Wp15Accent.Firm, Wp15ButtonSize.Small, Wp15Anchor.Right, 20, 0, 210);
                string id = m.id; int reward = m.reward; b.Primary();
                if (Application.isPlaying) { var hb = b.gameObject.AddComponent<Wp15Heartbeat>(); hb.period = 2.4f; hb.punch = 1.06f; hb.degrees = 5f; }   // ready: wobbles
                b.Clicked += () =>
                {
                    if (!FirmMissions.Claim(GameManager.Data, id)) return;
                    GameManager.Save(); Wp15Toast.Show($"+{reward:N0} cash");
                    ClaimFlash(row.rectTransform, (RectTransform)b.transform);
                    Invoke(nameof(Rebuild), Wp15Motion.Reduced ? 0f : .6f);
                };
            }
            else
            {
                string state = claimed ? "Claimed" : m.body != null && m.body.Contains("[LOCKED]") ? "Locked" : m.body != null && m.body.Contains("[ACTIVE]") ? "Active" : "In progress";
                var c = claimed ? Wp15Theme.Hex(0x7CF0AE) : state == "Locked" ? Wp15Glass.Muted : Wp15Glass.Body;
                Wp15Ui.Text(row.transform, state, Wp15Anchor.Right, 20, 0, 210, 60, 30, c, true, TextAlignmentOptions.Center);
            }
        }

        /// <summary>Motion pass 2: a claimed row flashes gold, a check pops where the button was, coins fly to the cash pill and it bumps.</summary>
        static void ClaimFlash(RectTransform row, RectTransform button)
        {
            Wp15Juice.FlyReward(button, "cur_cash");
            if (!Application.isPlaying || Wp15Motion.Reduced) return;
            var flash = Wp15Ui.Image("Flash", row, Wp15Glass.Panel(false), new Color(1f, .82f, .4f, .9f)); flash.type = Image.Type.Sliced; flash.raycastTarget = false; Wp15Ui.Fill(flash.rectTransform);
            Wp15Motion.FadeTo(Wp15Ui.Group(flash), 1f, 0f, .5f, .05f);
            button.gameObject.SetActive(false);
            var check = Wp15Ui.Image("Check", row, Wp15Anchor.Right, 90, 0, 80, 80, Wp15Atlas.Icon("check"), Color.white); check.preserveAspect = true;
            Wp15Motion.Pop(check.rectTransform, .05f, .3f); Wp15Motion.Punch(row, 1.03f);
            Wp15Motion.Burst(check.rectTransform, Wp15Glass.Gold, 14, .05f, 160f);
        }

        /// <summary>A strip of level tiles: done (green + check), next (gold), locked (lock). Hooligan = 7 basics + 5 campaign levels.</summary>
        static void Campaign(Transform parent, float top, PlayerProgression.Mode mode, float height)
        {
            bool police = mode == PlayerProgression.Mode.Police;
            int basics = PlayerProgression.LevelCount(mode), total = PlayerProgression.MissionLevels(mode);   // Hooligan 12, Police 10 (L8-10 stay locked until they exist)
            bool none = GameManager.Data == null;
            int done = none ? 0 : Mathf.Clamp(PlayerProgression.Level(mode) - 1, 0, basics) + (police ? 0 : PlayerProgression.CampaignStage());
            var box = Wp15Ui.Panel(police ? "PoliceLevels" : "HooliganLevels", parent, Wp15Anchor.TopLeft, 0, top, 1870, height); Wp15Ui.FillWidth(box.rectTransform, 0, 0, top, height);
            Wp15Ui.Text(box.transform, police ? "Police career" : "Hooligan campaign", Wp15Anchor.TopLeft, 40, 22, 800, 60, 48, T.text, true);
            Wp15Ui.Text(box.transform, $"{done} / {total} levels  ·  {(none ? 0 : PlayerProgression.TotalStars(mode))} / {total * PlayerProgression.MaxStars} stars", Wp15Anchor.TopRight, 40, 30, 700, 44, 32, Wp15Glass.Muted, false, TextAlignmentOptions.MidlineRight);
            var row = Wp15Ui.Rect("Tiles", box.transform); Wp15Ui.Fill(row, 40, 30, 40, 100);
            var hl = Wp15Ui.Row(row, 14, TextAnchor.MiddleLeft, true); hl.childControlHeight = true; hl.childForceExpandHeight = true; hl.childControlWidth = true; hl.childForceExpandWidth = true;
            for (int n = 1; n <= total; n++)   // tiles share the full width (12 Hooligan, 10 Police)
            {
                bool isDone = n <= done, next = n == done + 1;
                var t = Wp15Ui.Image("L" + n, row, Wp15Glass.Panel(false), isDone ? new Color(.55f, 1f, .7f, 1f) : next ? new Color(1f, .8f, .4f, 1f) : new Color(1, 1, 1, .45f));
                t.type = Image.Type.Sliced; t.pixelsPerUnitMultiplier = 2.2f;
                { var le = t.gameObject.AddComponent<LayoutElement>(); le.minWidth = 0; le.preferredWidth = 0; le.flexibleWidth = 1; }   // 25 Dec: every tile gets the same share of the row (locked tiles were squeezed)
                if (next) { var o = t.gameObject.AddComponent<Outline>(); o.effectColor = Wp15Glass.Gold; o.effectDistance = new Vector2(3, -3); }
                if (!isDone && !next) { Wp15Ui.Image("Lock", t.transform, Wp15Anchor.Center, 0, 0, 70, 70, Wp15Atlas.Icon("lock"), new Color(1, 1, 1, .75f)).preserveAspect = true; continue; }
                Wp15Ui.Text(t.transform, police || n <= 7 ? n.ToString() : n == 12 ? "HQ" : "A" + (n - 6), Wp15Anchor.Center, 0, -14, 120, 70, 56, Color.white, true, TextAlignmentOptions.Center);
                if (isDone) Wp15Premium.Stars(t.transform, Wp15Anchor.Center, 0, 40, PlayerProgression.GetStars(mode, n), PlayerProgression.MaxStars, 34);   // best stars (cc4358f1)
                else { var nx = Wp15Ui.Text(t.transform, "NEXT", Wp15Anchor.Center, 0, 40, 120, 30, 20, Wp15Glass.GoldLight, false, TextAlignmentOptions.Center); nx.fontStyle = FontStyles.Bold; nx.characterSpacing = 6; if (Application.isPlaying) nx.gameObject.AddComponent<Wp15Pulse>().amount = .12f; }
            }
            RiseChildren(row, .2f + top * .0004f, .04f);   // motion pass 2: tiles rise in
        }
    }

    // =====================================================================================================================
    /// <summary>
    /// Mockup 11: a league table of the city's firms on glass (medals for 1-3), the player's row in gold and pinned at the bottom.
    /// No online board yet: the other firms are simulated around the player's own rank (PlayerData.Ranking / HighestRankingReached),
    /// reputation and wins, so the table always agrees with the save.
    /// </summary>
    public sealed class Wp15RanksScreen : Wp15FirmPage
    {
        static Wp15RanksScreen instance;
        protected override string Title => "Ranks";
        Wp15Button season, allTime; bool showAllTime;
        const int Firms = 20, Shown = 7;

        static readonly string[] Names =
        {
            "East Docks Crew", "North End Firm", "Old Town Casuals", "Seafront Mob", "Station Road Boys", "Civic Square Lot", "Terrace Rats",
            "Bonded Street Lads", "Mill Lane Mob", "Westgate Firm", "Southgate Boys", "Harbour Wall Crew", "Victoria Street Lot", "Tower Block Boys",
            "Stadium Road Firm", "Market Hall Casuals", "Quayside Lads", "High Street Mob", "Chapel Row Crew",
        };

        public static Wp15RanksScreen Open()
        {
            if (!instance) { instance = Create<Wp15RanksScreen>("WP15 Ranks", 400); if (Application.isPlaying) DontDestroyOnLoad(instance.gameObject); }
            instance.Show(); return instance;
        }
        void OnDestroy() { if (instance == this) instance = null; }

        protected override void Build()
        {
            Header();
            season = Wp15Ui.Button(Safe, "This season", null, Wp15Accent.Reward, Wp15ButtonSize.Small, Wp15Anchor.Top, -160, 62, 300);
            allTime = Wp15Ui.Button(Safe, "All time", null, Wp15Accent.Steel, Wp15ButtonSize.Small, Wp15Anchor.Top, 160, 62, 300);
            season.Clicked += () => { showAllTime = false; Rebuild(); };
            allTime.Clicked += () => { showAllTime = true; Rebuild(); };
        }

        struct Row { public int rank; public string name; public int rep, wins; public bool me; }

        /// <summary>
        /// The other 19 firms: a smooth spread from the top (about 4,000 rep early, about 12,500 late) down to the bottom (300 to 1,500),
        /// with wins from 12-41 down to 1-5, all scaled by the player's campaign progress. Seeded by the season (10 matchdays each), so
        /// the table stays the same within a season. Your rank comes from your real reputation among them.
        /// </summary>
        List<Row> Table()
        {
            var d = Data;
            int myRep = d != null ? Mathf.Max(0, d.Reputation) : 0, myWins = d != null ? Mathf.Max(0, d.Wins) : 0;
            string me = d != null && !string.IsNullOrEmpty(d.FirmName) ? d.FirmName : "Your firm";
            float p = d == null ? 0f : Mathf.Clamp01((PlayerProgression.Level(PlayerProgression.Mode.Hooligan) - 1 + PlayerProgression.CampaignStage()) / (float)PlayerProgression.MissionLevels(PlayerProgression.Mode.Hooligan));
            int season = d == null ? 1 : 1 + Mathf.Max(0, d.MatchDay - 1) / 10;
            var rng = new System.Random(season * 7919 + 17);
            float top = Mathf.Lerp(4000f, 12480f, p), bottom = Mathf.Lerp(300f, 1500f, p), wTop = Mathf.Lerp(12f, 41f, p), wBot = Mathf.Lerp(1f, 5f, p);
            if (showAllTime) { top *= 2.4f; bottom *= 2.4f; wTop *= 2.5f; wBot *= 2.5f; }
            var names = new List<string>(Names);
            for (int i = names.Count - 1; i > 0; i--) { int j = rng.Next(i + 1); (names[i], names[j]) = (names[j], names[i]); }   // a new order each season
            var rows = new List<Row>();
            for (int i = 0; i < Firms - 1; i++)
            {
                float t = i / (float)(Firms - 2);
                float rep = top * Mathf.Pow(bottom / top, t) * (1f + ((float)rng.NextDouble() - .5f) * .08f);
                float wins = Mathf.Lerp(wTop, wBot, Mathf.Pow(t, .8f)) + rng.Next(-1, 2);
                rows.Add(new Row { name = names[i], rep = Mathf.RoundToInt(rep / 10f) * 10, wins = Mathf.Max(0, Mathf.RoundToInt(wins)) });
            }
            rows.Add(new Row { name = me, rep = myRep, wins = myWins, me = true });
            rows.Sort((a, b) => b.rep != a.rep ? b.rep.CompareTo(a.rep) : b.wins.CompareTo(a.wins));
            for (int i = 0; i < rows.Count; i++) { var r = rows[i]; r.rank = i + 1; rows[i] = r; }
            return rows;

        }

        protected override void Rebuild()
        {
            season.SetAccent(showAllTime ? Wp15Accent.Steel : Wp15Accent.Reward); allTime.SetAccent(showAllTime ? Wp15Accent.Reward : Wp15Accent.Steel);
            NewContent(0, 0, 0, 0);
            var box = Wp15Ui.Panel("Table", content, Wp15Anchor.Top, 0, 220, 1860, 1080);
            { var bt = box.rectTransform; bt.anchorMin = new Vector2(.5f, 0); bt.anchorMax = new Vector2(.5f, 1); bt.sizeDelta = new Vector2(1860, 0); bt.offsetMin = new Vector2(-930, 50); bt.offsetMax = new Vector2(930, -220); }
            Head(box.transform, "RANK", Wp15Anchor.TopLeft, 40, 150, TextAlignmentOptions.Center);
            Head(box.transform, "FIRM", Wp15Anchor.TopLeft, 340, 300, TextAlignmentOptions.MidlineLeft);
            Head(box.transform, "REPUTATION", Wp15Anchor.TopRight, 260, 330, TextAlignmentOptions.MidlineRight);
            Head(box.transform, "WINS", Wp15Anchor.TopRight, 60, 160, TextAlignmentOptions.MidlineRight);
            var table = Table(); Row mine = default; foreach (var r in table) if (r.me) mine = r;
            var pops = new List<RectTransform>();
            for (int i = 0; i < Shown && i < table.Count; i++) pops.Add(Line(box.transform, table[i], 92 + i * 118));
            var pinLine = Wp15Glass.Hairline(box.transform, .6f);
            { var pl = pinLine.rectTransform; pl.anchorMin = new Vector2(0, 0); pl.anchorMax = new Vector2(1, 0); pl.pivot = new Vector2(.5f, 0); pl.sizeDelta = new Vector2(-80, 2); pl.anchoredPosition = new Vector2(0, 170); }
            var pin = Line(box.transform, mine, 0); { pin.anchorMin = new Vector2(0, 0); pin.anchorMax = new Vector2(1, 0); pin.pivot = new Vector2(.5f, 0); pin.sizeDelta = new Vector2(-60, 108); pin.anchoredPosition = new Vector2(0, 40); }
            Wp15Motion.Rise(pops.ToArray(), .1f, .05f);   // rows cascade in
            var youGlow = Wp15Ui.Image("YouGlow", box.transform, Wp15Atlas.Get("glow"), new Color(Wp15Glass.Gold.r, Wp15Glass.Gold.g, Wp15Glass.Gold.b, .35f)); youGlow.raycastTarget = false;
            { var g = youGlow.rectTransform; g.anchorMin = new Vector2(0, 0); g.anchorMax = new Vector2(1, 0); g.pivot = new Vector2(.5f, 0); g.sizeDelta = new Vector2(40, 200); g.anchoredPosition = new Vector2(0, -6); }
            youGlow.transform.SetSiblingIndex(pin.GetSiblingIndex());
            if (Application.isPlaying) { youGlow.gameObject.AddComponent<Wp15Pulse>().fade = youGlow; Wp15Motion.In(pin, new Vector2(0, -140), .1f + pops.Count * .05f + .1f); Wp15Motion.In(youGlow, new Vector2(0, -140), .1f + pops.Count * .05f + .1f); }   // "You" slides up last
        }

        static void Head(Transform parent, string text, Wp15Anchor a, float x, float w, TextAlignmentOptions align)
        {
            var t = Wp15Ui.Text(parent, text, a, x, 30, w, 40, 24, Wp15Glass.Gold, false, align); t.fontStyle = FontStyles.Bold; t.characterSpacing = 10;
        }

        static readonly Color[] Medal = { Wp15Theme.Hex(0xF2B544), Wp15Theme.Hex(0xC9D2DE), Wp15Theme.Hex(0xD08A4E) };
        static readonly Color[] MedalInk = { Wp15Theme.Hex(0x3A2205), Wp15Theme.Hex(0x2A313B), Wp15Theme.Hex(0x3A1E07) };
        static readonly Color[] CrestTint = { new Color(1f, 1f, 1f), new Color(.75f, .85f, 1f), new Color(1f, .78f, .78f), new Color(.85f, .75f, 1f), new Color(1f, .9f, .7f), new Color(.75f, 1f, .9f) };

        RectTransform Line(Transform parent, Row r, float top)
        {
            var row = GlassRow(parent, "Rank_" + r.rank, r.me);
            Wp15Ui.FillWidth(row.rectTransform, 30, 30, top, 108);
            if (r.me) { var o = row.gameObject.AddComponent<Outline>(); o.effectColor = Wp15Glass.Gold; o.effectDistance = new Vector2(2, -2); }
            if (r.rank <= 3)
            {
                var m = Wp15Ui.Image("Medal", row.transform, Wp15Anchor.Left, 75, 0, 84, 84, Wp15Atlas.Get("circle"), Medal[r.rank - 1]);
                if (Application.isPlaying) { var mg = Wp15Ui.Image("Shine", m.transform, Wp15Atlas.Get("glow"), new Color(1f, 1f, 1f, .5f)); mg.raycastTarget = false; Wp15Ui.Fill(mg.rectTransform, -30, -30, -30, -30); mg.transform.SetAsFirstSibling(); var pu = mg.gameObject.AddComponent<Wp15Pulse>(); pu.fade = mg; pu.fadeMin = .1f; pu.speed = 1.6f + r.rank * .3f; }   // medal shine
                var s = m.gameObject.AddComponent<Shadow>(); s.effectColor = new Color(0, 0, 0, .45f); s.effectDistance = new Vector2(0, -5);
                Wp15Ui.Text(m.transform, r.rank.ToString(), Wp15Anchor.Center, 0, 0, 80, 80, 44, MedalInk[r.rank - 1], true, TextAlignmentOptions.Center);
            }
            else Wp15Ui.Text(row.transform, r.rank.ToString(), Wp15Anchor.Left, 40, 0, 150, 70, 44, Wp15Glass.Body, true, TextAlignmentOptions.Center);
            if (r.me) Wp15Crest.Create(row.transform, Wp15Anchor.Left, 210, 0, 90, Data);   // 25 Dec: the player's crest
            else Wp15Ui.Image("Crest", row.transform, Wp15Anchor.Left, 210, 0, 90, 90, Wp15Atlas.Icon("crest"), CrestTint[r.rank % CrestTint.Length]).preserveAspect = true;
            var nm = Wp15Ui.Text(row.transform, r.name, Wp15Anchor.Left, 320, 0, 820, 70, 44, Color.white, true);
            nm.enableAutoSizing = true; nm.fontSizeMin = 30; nm.textWrappingMode = TextWrappingModes.NoWrap;
            if (r.me) Wp15Ui.Tag(row.transform, "You", Wp15Glass.Gold, Wp15Theme.Hex(0x3A2205), Wp15Anchor.Right, 640, 0, 44, 26);
            Wp15Ui.Image("Rep", row.transform, Wp15Anchor.Right, 420, 0, 60, 60, Wp15Atlas.Icon("rep"), Color.white).preserveAspect = true;
            Wp15Ui.Text(row.transform, r.rep.ToString("N0"), Wp15Anchor.Right, 230, 0, 190, 70, 44, Color.white, true, TextAlignmentOptions.MidlineRight);
            Wp15Ui.Text(row.transform, r.wins.ToString("N0"), Wp15Anchor.Right, 30, 0, 160, 70, 44, Color.white, true, TextAlignmentOptions.MidlineRight);
            return row.rectTransform;
        }
    }
}

namespace HooliganManager.UIKit.Wp15
{
    /// <summary>
    /// 25 Dec: sets a grid's column count from the viewport's real width (3-5 cards of 390 at 1920x1080 / 2400x1080) and spreads
    /// the spare width into the gaps (40-90), so the cards fill the space. Runs only when the width changes, never per frame otherwise.
    /// </summary>
    public sealed class Wp15FitGrid : MonoBehaviour
    {
        public GridLayoutGroup grid; public int minColumns = 1, maxColumns = 5; public float minGap = 40f, maxGap = 90f;
        float lastW = -1f;
        void OnEnable() { lastW = -1f; Fit(); }
        void OnRectTransformDimensionsChange() => Fit();
        void LateUpdate() { if (lastW < 0f) Fit(); }
        void Fit()
        {
            if (!grid) return;
            float w = ((RectTransform)transform).rect.width;
            if (w <= 1f || Mathf.Abs(w - lastW) < .5f) return;
            lastW = w;
            float cell = grid.cellSize.x;
            int n = Mathf.Clamp(Mathf.FloorToInt((w + minGap) / (cell + minGap)), minColumns, maxColumns);
            float gap = n > 1 ? Mathf.Clamp((w - n * cell) / (n - 1), minGap, maxGap) : 0f;
            grid.constraintCount = n; grid.spacing = new Vector2(gap, grid.spacing.y);
            LayoutRebuilder.MarkLayoutForRebuild((RectTransform)grid.transform);
        }
    }
}
