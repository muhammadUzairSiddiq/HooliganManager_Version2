using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace HooliganManager.UIKit.Wp15
{
    /// <summary>
    /// 25 Dec developer: the away planner in the new look (it replaces the old AWAY MODE / MISSION 04 town screen). Left the five trips
    /// (won, next, locked), right the picked trip: the rival firm, the job, reward and fare, the travelling crew and one START TRIP button.
    /// Opens over the menu (AWAY card) and over the city (PLAN TRIP); Back goes to where the player came from.
    /// </summary>
    public sealed class Wp15AwayScreen : Wp15FirmPage
    {
        static Wp15AwayScreen instance;
        protected override string Title => "Away days";
        int shown; bool leaving;
        const int MaxCrew = 12;

        public static Wp15AwayScreen Open()
        {
            if (!instance) { instance = Create<Wp15AwayScreen>("WP15 Away", 400); if (Application.isPlaying) DontDestroyOnLoad(instance.gameObject); }
            instance.shown = Mathf.Min(AwayTrips.Count, AwayTrips.Level(Data)); instance.leaving = false;
            instance.canvas.sortingOrder = BattleManager.instance ? 30400 : 400;
            instance.Show(); return instance;
        }
        public static bool IsUp => instance && instance.gameObject.activeInHierarchy;
        void OnDestroy() { if (instance == this) instance = null; }
        protected override void Build() => Header();

        static bool Fit(AgentData a) => a != null && a.IsAlive;
        static void EnsurePick(PlayerData d)
        {
            d.SelectedAwayAgentIds ??= new List<string>();
            d.SelectedAwayAgentIds.RemoveAll(id => d.RecruitedAgents == null || !d.RecruitedAgents.Any(a => Fit(a) && a.AgentId == id));
            if (!d.DeploymentSelectionCustomized && d.RecruitedAgents != null) d.SelectedAwayAgentIds = d.RecruitedAgents.Where(Fit).Take(MaxCrew).Select(a => a.AgentId).ToList();
        }

        protected override void Rebuild()
        {
            NewContent(60, 50, 60, 220); var d = Data; if (d == null) return;
            BattleManager.instance?.PersistBattleProgress(); EnsurePick(d);
            int level = AwayTrips.Level(d);

            // ---- left: the five trips
            var list = Wp15Ui.Rect("Trips", content, Wp15Anchor.TopLeft, 0, 0, 720, 1080);
            { list.anchorMin = new Vector2(0, 0); list.anchorMax = new Vector2(0, 1); list.offsetMin = Vector2.zero; list.offsetMax = new Vector2(720, 0); }
            var v = Wp15Ui.Column(list, 14); v.childControlHeight = v.childForceExpandHeight = true;
            foreach (var trip in AwayTrips.All)
            {
                var t = trip; bool won = t.no < level, open = t.no == level, sel = t.no == shown;
                var row = GlassRow(list, "Trip_" + t.no, sel); Wp15Ui.Size(row, 720, 200); row.gameObject.AddComponent<LayoutElement>().flexibleHeight = 1;
                if (!won && !open) row.color = new Color(row.color.r, row.color.g, row.color.b, .6f);
                var disc = Wp15Ui.Image("No", row.transform, Wp15Anchor.Left, 28, 0, 108, 108, Wp15Atlas.Get("circle"), won ? Wp15Theme.Hex(0x22B862) : open ? Wp15Glass.Gold : new Color(1, 1, 1, .16f));
                Wp15Ui.Text(disc.transform, t.no.ToString(), Wp15Anchor.Center, 0, 0, 100, 100, 58, open ? Wp15Theme.Hex(0x3A2205) : Color.white, true, TextAlignmentOptions.Center);
                Wp15Ui.Text(row.transform, t.name, Wp15Anchor.Left, 166, -26, 420, 60, 48, Color.white, true);
                Wp15Ui.Text(row.transform, won ? "Won" : open ? "vs " + t.firm : $"Win trip {t.no - 1} first", Wp15Anchor.Left, 166, 32, 430, 44, 30, won ? Wp15Theme.Hex(0x7CF0AE) : open ? Wp15Glass.GoldLight : Wp15Glass.Muted);
                Wp15Ui.Image("State", row.transform, Wp15Anchor.Right, 34, 0, 80, 80, Wp15Atlas.Icon(won ? "check" : open ? "coach" : "lock"), Color.white).preserveAspect = true;
                row.raycastTarget = true; var hit = row.gameObject.AddComponent<Button>(); hit.transition = Selectable.Transition.None; hit.onClick.AddListener(() => { if (shown == t.no) return; shown = t.no; Wp15Sfx.Pop(); Rebuild(); });
            }

            // ---- right: the picked trip
            var p = AwayTrips.All[Mathf.Clamp(shown, 1, AwayTrips.Count) - 1]; bool now = p.no == level, done = p.no < level;
            var box = Wp15Ui.Panel("Trip", content, Wp15Anchor.TopLeft, 750, 0, 1500, 1080); Wp15Ui.Fill(box.rectTransform, 750, 0, 0, 0); var b = box.transform;
            var eb = Wp15Ui.Text(b, "AWAY LEVEL " + p.no, Wp15Anchor.TopLeft, 44, 30, 600, 34, 26, Wp15Glass.Gold); eb.characterSpacing = 14; eb.fontStyle = FontStyles.Bold;
            Wp15Ui.Text(b, p.name, Wp15Anchor.TopLeft, 44, 64, 900, 100, 86, Color.white, true);
            var ln = Wp15Ui.Text(b, p.line, Wp15Anchor.TopLeft, 44, 168, 1300, 50, 34, Wp15Glass.Body); Wp15Ui.FillWidth(ln.rectTransform, 44, 44, 168, 50);
            Line(b, 40, 40, 236);
            var facts = Wp15Ui.Rect("Facts", b, Wp15Anchor.TopLeft, 40, 260, 1400, 190); Wp15Ui.FillWidth(facts, 40, 40, 260, 190);
            var fr = Wp15Ui.Row(facts, 18, TextAnchor.MiddleLeft, true); fr.childControlWidth = fr.childForceExpandWidth = fr.childControlHeight = fr.childForceExpandHeight = true;
            int fare = AwayTrips.Fare(d, p);
            Fact(facts, "attack", p.firm, "Rivals: " + p.risk.ToLowerInvariant()); Fact(facts, "helmet", p.police, "Police"); Fact(facts, "coach", fare == 0 ? "Free" : "£" + fare.ToString("N0"), "Travel");
            Fact(facts, "trophy", "£" + AwayTrips.Reward(p).ToString("N0"), "Reward");

            var roster = d.RecruitedAgents?.Where(a => a != null).ToList() ?? new List<AgentData>();
            int going = d.SelectedAwayAgentIds.Count;
            Wp15Ui.Text(b, "Who travels?", Wp15Anchor.TopLeft, 44, 486, 500, 56, 44, Color.white, true);
            Wp15Ui.Text(b, $"{going} picked · {p.minCrew} needed", Wp15Anchor.TopRight, 44, 490, 560, 48, 32, going >= p.minCrew ? Wp15Theme.Hex(0x7CF0AE) : Wp15Theme.Hex(0xFF9BA1), false, TextAlignmentOptions.MidlineRight);
            var view = Wp15Ui.Rect("Lads", b); { view.anchorMin = new Vector2(0, 0); view.anchorMax = new Vector2(1, 1); view.offsetMin = new Vector2(40, 220); view.offsetMax = new Vector2(-40, -556); }
            var sr = Wp15Ui.ScrollList(view, out var grid, "Grid"); var gl = grid.gameObject.AddComponent<GridLayoutGroup>(); gl.cellSize = new Vector2(150, 200); gl.spacing = new Vector2(20, 16); gl.padding = new RectOffset(6, 6, 6, 6);
            foreach (var a in roster) Lad(grid, d, a);
            Wp15Ui.ScrollRefresh(sr, true);
            if (roster.Count == 0) Wp15Ui.Text(b, "No lads yet. Recruit on the Crew page.", Wp15Anchor.TopLeft, 44, 590, 900, 50, 32, Wp15Glass.Muted);

            string why = done ? "You won this ground." : !now ? $"Win trip {p.no - 1} first." : going < p.minCrew ? $"Pick at least {p.minCrew} lads." : !EconomyService.CanAfford(Currency.Cash, fare) ? $"You need £{fare:N0} for the trip." : "The others stay and hold Home.";
            Wp15Ui.Text(b, why, Wp15Anchor.BottomLeft, 44, 78, 560, 60, 32, Wp15Glass.Body);
            bool needCrew = now && roster.Count(Fit) < p.minCrew;
            var go = Wp15Ui.Button(b, done ? "Won" : !now ? "Locked" : needCrew ? "Get lads ready" : "Start trip", needCrew ? "crew" : now ? "play" : null, now ? Wp15Accent.Firm : Wp15Accent.Steel, Wp15ButtonSize.Large, Wp15Anchor.BottomRight, 40, 40, 620);
            go.Interactable = now; if (now) go.Primary();
            go.Clicked += () => { if (needCrew) { Hide(); Wp15CrewScreen.OpenTab(roster.Count < p.minCrew ? 0 : 1); } else StartTrip(p); };
        }

        static void Fact(Transform parent, string icon, string value, string label)
        {
            var c = GlassRow(parent, "Fact_" + label); var le = c.gameObject.AddComponent<LayoutElement>(); le.minWidth = le.preferredWidth = 0; le.flexibleWidth = 1;
            Wp15Ui.Image("Icon", c.transform, Wp15Anchor.TopLeft, 16, 16, 76, 76, Wp15Atlas.Icon(icon), Color.white).preserveAspect = true;
            var l = Wp15Ui.Text(c.transform, label, Wp15Anchor.TopLeft, 104, 16, 100, 76, 28, Wp15Glass.Muted); Wp15Ui.FillWidth(l.rectTransform, 104, 12, 16, 76); l.enableAutoSizing = true; l.fontSizeMin = 20; l.fontSizeMax = 28;
            var t = Wp15Ui.Text(c.transform, value, Wp15Anchor.TopLeft, 20, 106, 100, 64, 44, Color.white, true); Wp15Ui.FillWidth(t.rectTransform, 20, 14, 106, 64); t.enableAutoSizing = true; t.fontSizeMin = 24; t.fontSizeMax = 44; t.textWrappingMode = TextWrappingModes.NoWrap;
        }

        void Lad(Transform grid, PlayerData d, AgentData a)
        {
            bool fit = Fit(a), on = d.SelectedAwayAgentIds.Contains(a.AgentId);
            var cell = Wp15Ui.Rect("Lad_" + a.AgentName, grid, Wp15Anchor.TopLeft, 0, 0, 150, 200);
            var plate = cell.gameObject.AddComponent<Image>(); plate.color = new Color(0, 0, 0, .002f);
            var slot = Wp15Ui.Rect("Portrait", cell, Wp15Anchor.Top, 0, 8, 130, 130);
            var f = Wp15PortraitFrame.Build(slot, Wp15PortraitTeam.Crew); f.Set(LadLooks.Avatar(a), Wp15Crest.For(d)); f.SetSelected(on);
            if (!on) Wp15Ui.Group(slot).alpha = fit ? .55f : .3f;
            if (on) Wp15Ui.Image("Tick", cell, Wp15Anchor.TopRight, 0, 0, 54, 54, Wp15Atlas.Icon("check"), Color.white).preserveAspect = true;
            Wp15Ui.Meter(cell, Wp15Anchor.Top, 0, 144, 126, 10, a.MaxHp > 0 ? Mathf.Clamp01(a.CurrentHp / a.MaxHp) : 0, a.CurrentHp > a.MaxHp * .4f ? Wp15Theme.Hex(0x22B862) : Wp15Glass.Gold);
            Wp15Ui.Text(cell, fit ? a.AgentName : "Hurt", Wp15Anchor.Top, 0, 158, 150, 38, 26, fit ? Color.white : Wp15Theme.Hex(0xFF9BA1), false, TextAlignmentOptions.Center);
            var hit = cell.gameObject.AddComponent<Button>(); hit.transition = Selectable.Transition.None;
            hit.onClick.AddListener(() =>
            {
                if (!fit) { Wp15Toast.Show(a.AgentName + " is knocked out. Heal him on the Crew page"); return; }
                d.DeploymentSelectionCustomized = true; if (!d.SelectedAwayAgentIds.Remove(a.AgentId)) { if (d.SelectedAwayAgentIds.Count >= MaxCrew) return; d.SelectedAwayAgentIds.Add(a.AgentId); }
                Wp15Sfx.Pop(); GameManager.Save(); Rebuild();
            });
        }

        void StartTrip(AwayTrips.Trip t)
        {
            var d = Data; if (leaving || d == null || !GameManager.instance || !AwayTrips.CanTravel(d, t)) return;
            EnsurePick(d); int fare = AwayTrips.Fare(d, t);
            if (d.SelectedAwayAgentIds.Count < t.minCrew) { Wp15Toast.Show($"Pick at least {t.minCrew} lads"); return; }
            if (fare > 0 && !EconomyService.TrySpend(Currency.Cash, fare, "away_fare", false)) { Wp15Toast.Show($"You need £{fare:N0} for the trip"); return; }
            leaving = true;
            d.MatchdayTravelCredit = Mathf.Max(0, d.MatchdayTravelCredit - (t.fare - fare));
            d.LastSelectedDestination = t.name; d.LastAwayTripMatchday = d.MatchDay; d.DestinationVisitCounts ??= new SerializableDictionary<string, int>();
            d.DestinationVisitCounts.Set(t.name, d.DestinationVisitCounts.GetOrDefault(t.name, 0) + 1);
            GameManager.Save();
            var bot = d.RivalBots?.Find(x => x.firmName == t.bot);
            HooliganManager.NewCity.NewCityHooliganEntry.Request(); Wp15LoadingScreen.NextMode = "away";
            GameManager.instance.StartRivalFight(bot != null ? Mathf.Max(4, bot.fans) : t.rivals, bot != null ? bot.strength : t.strength, t.reward, bot != null ? bot.firmName : t.firm);
            Hide();
        }
    }
}
