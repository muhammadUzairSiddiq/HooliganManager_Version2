using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.AI;

namespace HooliganManager.UIKit.Wp15
{
    /// <summary>
    /// Hooligan FTUE (WP15, 23 Dec): Big Ray's 3-card story intro, then 7 real steps in the new city —
    /// select crew, move on a street, capture turf, recruit, matchday, away trip, shop — then 500 Cash + 20 Gems,
    /// badge "Firm Founder" and the Matchday planner unlock. Replaces the GuidedCityTutorial/FirstSessionGuide flow
    /// while it runs (see the GuidedCityTutorial patch); the old one stays as the fallback when this is switched off.
    /// </summary>
    public static class Wp15HooliganFtue
    {
        public const string Id = "hooligan";
        /// <summary>Kill switch for QA: false = the old guided tutorial runs as before.</summary>
        public static bool Enabled = true;

        static readonly HashSet<string> routes = new HashSet<string>();
        static bool hooked;

        /// <summary>
        /// Called from GuidedCityTutorial.Eligible(): returns true while this FTUE owns the Hooligan tutorial
        /// (starts it on first call). The old tutorial then stays off.
        /// </summary>
        public static bool Takeover(PlayerData d)
        {
            if (Wp15HooliganLevels.Takeover(d)) return true;   // 24 Dec: progression levels own the teaching for a brand-new campaign
            // 25 Dec: the first tutorial (7 open steps) and the guide before it are retired. A player only ever meets the locked lessons; the old one runs in its own playtest.
            if (!PlayerProgression.UnlockAll) return true;
            if (!Enabled || d == null) return false;
            if (Wp15Ftue.Running) return Wp15Ftue.Current.name.EndsWith(Id);
            if (Wp15Ftue.IsDone(Id) || !d.MobileTutorialRequired) return false;
            if (!BattleManager.instance || !BattleManager.instance.BattleActive || !AgentSelectionManager.instance) return false;
            Start(d); return true;
        }

        /// <summary>Settings › Replay tutorial (Hooligan).</summary>
        public static void Replay()
        {
            Wp15HooliganLevels.Replay(1);
        }

        static void Hook()
        {
            if (hooked) return; hooked = true;
            Wp15Router.Routed += a => { if (!string.IsNullOrEmpty(a)) routes.Add(a); };
        }
        static bool Routed(params string[] keys) { foreach (var r in routes) foreach (var k in keys) if (r == k || r.StartsWith(k + ":") || r.StartsWith("mode:" + k)) return true; return false; }

        static bool AwayReady(PlayerData d) => d != null && CityGameplay.HomeMode && CampaignMissions.HomeCleared(d) && !CampaignMissions.Completed(d, CampaignMissions.MissionCount);   // = ModernCityHud.AwayReady (private)
        static bool CrewAtHome() => AgentSelectionManager.instance && CityGameplay.Instance && AgentSelectionManager.instance.SelectedAgents.Any(a => a && a.IsAlive && CityBusinessSystem.HorizontalDistance(a.transform.position, CityGameplay.Instance.Home) < 32f);

        static AgentController Lead() => BattleManager.instance ? BattleManager.instance.PlayerAgents.FirstOrDefault(a => a && a.IsAlive) : null;

        /// <summary>A walkable point a short walk from the crew (pavement / road NavMesh only: no walls, no roofs).</summary>
        static Vector3? StreetNear(Vector3 from, float distance)
        {
            for (int i = 0; i < 8; i++)
            {
                float a = (i * 45f + 20f) * Mathf.Deg2Rad;
                var p = from + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * distance;
                if (NavMesh.SamplePosition(p, out var hit, 4f, NavMesh.AllAreas)) return hit.position;
            }
            return null;
        }

        static void Start(PlayerData d)
        {
            Hook(); routes.Clear();
            var sel = AgentSelectionManager.instance;
            int recruits0 = 0, zones0 = 0, cash0 = 0, gems0 = 0, sup0 = 0, dailyDay = 0;
            bool awaySeen = false, awayReady = false, dailyReady = false;
            AgentController[] moved = new AgentController[0]; int[] revisions = new int[0];
            StreetTurfDirector.Corner corner = null;
            Vector3? street = null; TerritoryControlPoint turf = null;

            var cfg = new Wp15Ftue.Config
            {
                Id = Id, Accent = Wp15Accent.Firm,
                Speaker = "Big Ray", Role = "Firm leader \u00B7 " + (string.IsNullOrEmpty(d.FirmName) ? "North City Crew" : d.FirmName),
                Portrait = "leader", KeyArt = "M2Presentation/MainMenuBackground",
                Story = new[]
                {
                    new Wp15StoryCard("Chapter 1 \u00B7 The firm", "North City used to fear us. Tonight we take it back, street by street."),
                    new Wp15StoryCard("Chapter 1 \u00B7 The rivals", "The East Town lot want our turf, and the police watch every corner."),
                    new Wp15StoryCard("Chapter 1 \u00B7 Your call", "Do what I show you and the firm grows. Let's go."),
                },
                Alive = () => BattleManager.instance && BattleManager.instance.BattleActive,
                Free = true,
                Badge = "Firm Founder", BadgeId = "firm_founder",
                FinalUnlock = "matchday_planner", FinalUnlockText = "Matchday planner",
                RewardItems = new[] { Wp15RewardItem.Of(Currency.Cash, 500), Wp15RewardItem.Of(Currency.Gems, 20) },
                GrantRewards = () => { EconomyService.Grant(Currency.Cash, 500, "ftue_hooligan"); EconomyService.Grant(Currency.Gems, 20, "ftue_hooligan"); },
                Finished = completed =>
                {
                    var data = GameManager.Data;
                    if (data != null) { data.MobileTutorialRequired = false; data.LearnedSelection = true; data.LearnedMoveOrders = Mathf.Max(2, data.LearnedMoveOrders); GameManager.Save(); }
                },
            };

            cfg.Steps.Add(new Wp15FtueStep
            {
                Goal = "Select your crew", Instruction = "Tap a green member",
                Line = "These are your lads. Tap one of them and he's yours to command.",
                Waiting = "Tap a green member", Result = "Ring under his feet: he's listening.", Unlock = "crew_card",
                Enter = () => sel.DeselectAll(),
                WorldTarget = () => Lead() ? Lead().transform.position + Vector3.up : (Vector3?)null, WorldSize = 180f,
                Done = () => sel.SelectedAgents.Count > 0,
            });
            cfg.Steps.Add(new Wp15FtueStep
            {
                Goal = "Move on a street", Instruction = "Tap the highlighted street",
                Line = "Tap that street. Long orders run, short ones walk.",
                Result = "Any street works the same way. Tap and go.", Unlock = "move",
                Enter = () =>
                {
                    if (sel.SelectedAgents.Count == 0 && Lead()) sel.ToggleSelect(Lead());
                    moved = sel.SelectedAgents.Where(a => a).ToArray(); revisions = moved.Select(a => a.OrderRevision).ToArray();
                    street = Lead() ? StreetNear(Lead().transform.position, 14f) : null;
                },
                WorldTarget = () => street, WorldSize = 200f,
                // Real move order: AgentController.OrderRevision rises on every accepted order (LearnedMoveOrders stops at 2, so it is not used).
                Done = () => { for (int i = 0; i < moved.Length; i++) if (moved[i] && moved[i].OrderRevision != revisions[i]) return true; return false; },
            });
            float turfSince = 0f, turfRetry = 0f;
            System.Action resolveTurf = () =>
            {   // 23 Dec: resolved again while the step waits; at step entry the street corners may not exist yet (ftue-hooligan STUCK, no target)
                var lead = Lead(); var from = lead ? lead.transform.position : Vector3.zero;
                var dir = StreetTurfDirector.Instance;   // new city: street corners (StreetTurfDirector.cs:20)
                corner = dir ? dir.Corners.Where(c => c != null && !c.ours).OrderBy(c => c.lads.Count(l => l)).ThenBy(c => (c.point - from).sqrMagnitude).FirstOrDefault() : null;
                turf = corner == null ? Object.FindObjectsByType<TerritoryControlPoint>(FindObjectsInactive.Exclude).Where(t => t && !t.IsCaptured).OrderBy(t => (t.transform.position - from).sqrMagnitude).FirstOrDefault() : null;
            };
            cfg.Steps.Add(new Wp15FtueStep
            {
                Goal = "Capture turf", Instruction = "Tap the flag \u00B7 hold the corner",
                Line = "That corner is turf. Send the lads, clear it and hold it. Then it's ours.",
                Result = "Turf taken. Every corner pays cash and builds the firm's name.", Unlock = "turf_map",
                Enter = () => { zones0 = GameManager.Data.CityCapturedZones?.Count ?? 0; turfSince = Time.unscaledTime; turfRetry = 0f; resolveTurf(); },
                WorldTarget = () =>
                {
                    if (corner == null && !turf && Time.unscaledTime >= turfRetry) { turfRetry = Time.unscaledTime + 1f; resolveTurf(); }
                    return corner != null ? corner.point + Vector3.up * 2f : turf ? turf.transform.position + Vector3.up * 2f : (Vector3?)null;
                },
                WorldSize = 240f,
                // no turf in this area at all after 12 s: the step closes instead of hanging the tutorial
                Done = () => (GameManager.Data.CityCapturedZones?.Count ?? 0) > zones0 || (corner != null && corner.ours) || (turf && turf.IsCaptured)
                    || (corner == null && !turf && Time.unscaledTime - turfSince > 12f),
            });
            cfg.Steps.Add(new Wp15FtueStep
            {
                Goal = "Recruit", Instruction = "HOME \u203A RECRUIT ONE",
                Line = "We need numbers. Take the lads home, open HOME and recruit one. No headquarters yet? Build it first.",
                Result = "New face in the firm. Two or more lads and Matchday opens.", Unlock = "recruitment",
                Enter = () =>
                {
                    var d = GameManager.Data; recruits0 = d.RecruitedAgents.Count;
                    // 23 Dec: a new firm cannot afford HQ + one recruit, so the rows were disabled and the step hung (ftue-hooligan STUCK at Recruit).
                    // The tutorial stakes the difference once.
                    int need = (HomeTerritorySystem.Built(d, 0) ? 0 : HomeTerritorySystem.Cost(d, 0)) + HomeTerritorySystem.RecruitCost(d);
                    if (d.Money < need) EconomyService.Grant(Currency.Cash, need - d.Money, "ftue_recruit");
                },
                // ModernCityHud.cs:67 "firm.home", :273 "firm.build0" (HQ row), :277 "firm.recruit" (RECRUIT ONE row).
                // HomeTerritorySystem.RecruitOne (482) needs: HQ built, the price in cash, a selected member within 32 m of Home.
                Button = () =>
                {
                    var data = GameManager.Data;
                    if (!HomeTerritorySystem.Built(data, 0))
                    {   // while the lads build HQ the BUILD row is disabled: point at nothing and wait (a new order would pull a worker off the site)
                        if (HomeTerritorySystem.Instance && HomeTerritorySystem.Instance.IsBuilding) return null;
                        return Wp15Ftue.FindButton("firm.build0") ?? Wp15Ftue.FindButton("firm.home");
                    }
                    if (!CrewAtHome()) return null;   // world target: walk a selected member home first
                    return Wp15Ftue.FindButton("firm.recruit") ?? Wp15Ftue.FindButton("firm.home");
                },
                WorldTarget = () => HomeTerritorySystem.Instance && HomeTerritorySystem.Instance.IsBuilding ? (Vector3?)null : CityGameplay.Instance && BattleManager.instance ? CityGameplay.Instance.Home : (Vector3?)null, WorldSize = 260f,
                Done = () => GameManager.Data.RecruitedAgents.Count > recruits0,
            });
            cfg.Steps.Add(new Wp15FtueStep
            {
                Goal = "Matchday", Instruction = "Tap MATCHDAY \u00B7 START",
                Line = "Matchday is why we're here. Open it at the stadium, read the plan and start it.",
                Result = "The police set cordons on Matchday. Guard the HQ and the stadium approach.", Unlock = "matchday",
                Enter = () => { if (StadiumMatchdayControl.Instance) StadiumMatchdayControl.Instance.FocusTutorial(); },
                // StadiumMatchdayControl.cs:25 "world.matchday", :172 "world.matchday.start".
                Button = () => Wp15Ftue.FindButton("world.matchday.start") ?? Wp15Ftue.FindButton("world.matchday"),
                Done = () => StadiumMatchdayActivity.Instance && StadiumMatchdayActivity.Instance.HasStarted,
            });
            cfg.Steps.Add(new Wp15FtueStep
            {
                Goal = "Away trip", Instruction = "HOME \u203A AWAY TRIPS \u203A PLAN TRIP",
                Line = "Away days build a name. When Home is cleared, HOME shows Away trips: pick travellers and go.",
                Result = "Away trips are on your map. Clear Home to open the planner.", Unlock = "away_trips",
                NeedsScene = false,
                Enter = () => { awaySeen = false; awayReady = AwayReady(GameManager.Data); },
                // Planner only opens after the Home chapter (CityMissionHUD.cs:464). "Got it" always ends it, so a new player is never stuck here.
                PrimaryLabel = "Got it",
                Primary = () => awaySeen = true,
                Button = () => awayReady ? Wp15Ftue.FindButton("firm.home") : null,
                Done = () => awaySeen || Wp15AwayScreen.IsUp,
            });
            cfg.Steps.Add(new Wp15FtueStep
            {
                Goal = "Shop", Instruction = "OPEN SHOP \u203A Daily free \u203A Claim",
                Line = "One more thing. Open the shop: there's a free reward every day. Tap today's card to claim it.",
                Result = "Free stuff every day. Don't miss it.", Unlock = "shop",
                NeedsScene = false,
                Enter = () =>
                {
                    routes.Remove("shop"); cash0 = EconomyService.Balance(Currency.Cash); gems0 = EconomyService.Balance(Currency.Gems); sup0 = EconomyService.Balance(Currency.Supplies);
                    dailyReady = DailyRewardService.Status(out _, out dailyDay) == DailyStatus.Ready;
                },
                PrimaryLabel = "Open shop",
                Primary = () => GamePurchasesService.OpenShop(),   // same route as Manage › OPTIONAL STORE (ModernCityHud.cs:251) → Wp15Router "shop"
                // Wp15ShopScreen.cs:137 today's card "Day<i>" gets a Button at :145 while the reward is ready.
                Button = () => Routed("shop") && dailyReady ? Wp15Ftue.FindButton("Day" + dailyDay) : null,
                Done = () => dailyReady
                    ? DailyRewardService.Status(out _, out _) != DailyStatus.Ready || EconomyService.Balance(Currency.Cash) > cash0 || EconomyService.Balance(Currency.Gems) > gems0 || EconomyService.Balance(Currency.Supplies) > sup0
                    : Routed("shop"),   // already claimed today: opening the shop is the lesson
            });

            Wp15Ftue.Run(cfg).name = "WP15 FTUE " + Id;
        }
    }
}
