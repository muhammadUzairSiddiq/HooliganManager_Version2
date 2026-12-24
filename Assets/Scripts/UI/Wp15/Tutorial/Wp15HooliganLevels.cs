using System.Collections.Generic;
using System.Linq;
using HooliganManager.NewCity;
using UnityEngine;
using UnityEngine.AI;

namespace HooliganManager.UIKit.Wp15
{
    /// <summary>
    /// Hooligan progression levels (24 Dec): ONE objective on screen, 1 to 3 minutes, one new thing per level, one story line at the
    /// start and one at the end. Each level is a light <see cref="Wp15Ftue"/> run; finishing it calls PlayerProgression.CompleteLevel(Hooligan),
    /// which opens the next order/system. L1 select + move to the pub, L2 attack (3 rivals), L3 guard a corner, L4 HQ + recruit,
    /// L5 patrol + retreat, L6 first matchday, L7 away day, then the full game. The level table (what opens when) lives in PlayerProgression.
    /// Campaigns that already have progress, and playtests (UnlockAll), never see these levels.
    /// </summary>
    public static partial class Wp15HooliganLevels
    {
        public static string IdOf(int level) => "hlevel" + level;
        static readonly List<EnemyController> rivals = new List<EnemyController>();
        static readonly Dictionary<string, Vector3> orders = new Dictionary<string, Vector3>();
        static bool hooked;
        static float nextTry;

        /// <summary>QA/status: the level that is running now (0 = none).</summary>
        public static int Running { get { var c = Wp15Ftue.Current; return c && c.name.Contains("hlevel") ? int.Parse(c.name.Substring(c.name.LastIndexOf("hlevel") + 6)) : 0; } }

        /// <summary>
        /// Called from Wp15HooliganFtue.Takeover each time the old tutorial asks if it may start: true while the levels own the Hooligan teaching
        /// (starts the next level when none runs). False for finished/old campaigns and for playtests (UnlockAll): the old FTUE path is unchanged.
        /// </summary>
        public static bool Takeover(PlayerData d)
        {
            if (d == null || PlayerProgression.UnlockAll) return false;
            if (PlayerProgression.IsComplete(PlayerProgression.Mode.Hooligan)) return TakeoverCampaign(d);   // basics done: rival-area campaign levels (only once their area is live)
            if (Wp15Ftue.Running) return true;                      // a level (or another FTUE) is on screen: the old tutorial stays off
            if (Time.unscaledTime < nextTry) return true;
            var bm = BattleManager.instance;
            if (!bm || !bm.BattleActive || !AgentSelectionManager.instance || !CityGameplay.Instance) return true;
            nextTry = Time.unscaledTime + 1f;
            Start(PlayerProgression.Level(PlayerProgression.Mode.Hooligan), d);
            return true;
        }

        static void Hook()
        {
            if (hooked) return; hooked = true;
            AgentSelectionManager.OrderIssued += (kind, p) => orders[kind] = p;
        }

        static AgentController Lead() => BattleManager.instance ? BattleManager.instance.PlayerAgents.FirstOrDefault(a => a && a.IsAlive) : null;
        static bool Crew(Vector3 near, float radius) => BattleManager.instance && BattleManager.instance.PlayerAgents.Any(a => a && a.IsAlive && CityBusinessSystem.HorizontalDistance(a.transform.position, near) <= radius);
        static bool CrewAtHome() => AgentSelectionManager.instance && CityGameplay.Instance && AgentSelectionManager.instance.SelectedAgents.Any(a => a && a.IsAlive && CityBusinessSystem.HorizontalDistance(a.transform.position, CityGameplay.Instance.Home) < 32f);
        static Vector3? Point(string id) { var p = CityPointRegistry.Get(id); return p ? p.transform.position : (Vector3?)null; }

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

        static Wp15Ftue.Config Cfg(int level, string chapter, string line, int count)
        {
            var d = GameManager.Data;
            return new Wp15Ftue.Config
            {
                Id = IdOf(level), Accent = Wp15Accent.Firm, Light = true,
                Speaker = StoryLines.Get(PlayerProgression.Mode.Hooligan, level).speaker, Role = StoryLines.Get(PlayerProgression.Mode.Hooligan, level).role + " \u00B7 " + (string.IsNullOrEmpty(d?.FirmName) ? "North City Crew" : d.FirmName),
                Portrait = StoryLines.Get(PlayerProgression.Mode.Hooligan, level).portrait, KeyArt = "M2Presentation/MainMenuBackground",
                Story = new[] { new Wp15StoryCard("Level " + level + " \u00B7 " + chapter, StoryLines.Intro(PlayerProgression.Mode.Hooligan, level)) },
                Alive = () => BattleManager.instance && BattleManager.instance.BattleActive,
                Finished = completed => Finish(level, completed),
            };
        }

        static void Finish(int level, bool completed = true)
        {   // skipping a level still opens the next one: a new player is never stuck
            if (PlayerProgression.Level(PlayerProgression.Mode.Hooligan) != level) return;
            PlayerProgression.CompleteLevel(PlayerProgression.Mode.Hooligan, completed ? -1 : 1);   // 25 Dec: real rating (LevelRating); a skipped level = 1 star
            if (PlayerProgression.IsComplete(PlayerProgression.Mode.Hooligan))
            {
                var data = GameManager.Data;
                if (data != null) { data.MobileTutorialRequired = false; data.MatchdayTutorialPending = false; data.LearnedSelection = true; data.LearnedMoveOrders = Mathf.Max(2, data.LearnedMoveOrders); GameManager.Save(); }
                Wp15Ftue.ResetProgress("hooligan"); PlayerPrefs.SetInt("HM_WP15_FTUE_hooligan_done", 1);   // the old 7-step FTUE is replaced by the levels
                { var sl = StoryLines.Get(PlayerProgression.Mode.Hooligan, 8); Wp15UnlockCoach.Speak(sl.speaker, sl.intro, sl.portrait); }   // level 8: the full game, one line with the speaker portrait (24 Dec)
            }
        }

        static void Start(int level, PlayerData d)
        {
            Hook(); orders.Clear(); LevelRating.Begin(level);
            Wp15Ftue.ResetStep(IdOf(level));   // keeps "intro seen": a restart after a scene change does not replay the story card
            var sel = AgentSelectionManager.instance;
            Wp15Ftue.Config cfg;
            switch (level)
            {
                case 1: cfg = L1(sel); break;
                case 2: cfg = L2(sel); break;
                case 3: cfg = L3(sel); break;
                case 4: cfg = L4(sel); break;
                case 5: cfg = L5(sel); break;
                case 6: cfg = L6(sel); break;
                default: cfg = L7(sel); break;
            }
            var outro = StoryLines.Outro(PlayerProgression.Mode.Hooligan, level);   // the closing line hooks the next level
            if (!string.IsNullOrEmpty(outro) && cfg.Steps.Count > 0) cfg.Steps[cfg.Steps.Count - 1].Result = outro;
            Wp15Ftue.Run(cfg).name = "WP15 FTUE " + IdOf(level);
        }

        // ── L1: select the crew, move to the pub ─────────────────────────────
        static Wp15Ftue.Config L1(AgentSelectionManager sel)
        {
            var cfg = Cfg(1, "The lads", "The lads are waiting at the pub. Pick them up and walk them over.", 2);
            cfg.Steps.Add(new Wp15FtueStep
            {
                Goal = "Select your crew", Instruction = "Tap a green member", Waiting = "Tap a green member",
                Line = "Tap one of the lads. He's yours.", Result = "Ring under his feet: he's listening.",
                Enter = () => sel.DeselectAll(),
                WorldTarget = () => Lead() ? Lead().transform.position + Vector3.up : (Vector3?)null, WorldSize = 180f,
                Done = () => sel.SelectedAgents.Count > 0,
            });
            Vector3? pub = null;
            cfg.Steps.Add(new Wp15FtueStep
            {
                Goal = "Meet the lads", Instruction = "Tap the street by the pub", Gesture = TutorialGesture.Tap,
                Line = "Tap the street outside the pub. They walk there.", Result = "Good lads. The firm's back together.",
                Enter = () =>
                {
                    if (sel.SelectedAgents.Count == 0 && Lead()) sel.ToggleSelect(Lead());
                    pub = Point(CityPointIds.A1_PubTheCrown) ?? (Lead() ? StreetNear(Lead().transform.position, 30f) : null);
                },
                WorldTarget = () => pub, WorldSize = 240f,
                OnHint = () => Reselect(sel),
                Done = () => pub.HasValue && sel.SelectedAgents.Any(a => a && a.IsAlive && CityBusinessSystem.HorizontalDistance(a.transform.position, pub.Value) < 10f),
            });
            return cfg;
        }

        // ── L2: attack three rivals ──────────────────────────────────────────
        static Wp15Ftue.Config L2(AgentSelectionManager sel)
        {
            var cfg = Cfg(2, "Rivals", "East Town sent three lads to test us. Show them the door.", 1);
            cfg.Steps.Add(new Wp15FtueStep
            {
                Goal = "Beat the rivals", Instruction = "Tap ATTACK, then a rival", Waiting = "Tap ATTACK, then a rival",
                Line = "Order the attack. Select the crew, tap ATTACK, tap a rival.", Result = "They ran. The street saw it.",
                Enter = () => { HealCrew(); if (sel.SelectedAgents.Count == 0) sel.SelectAll(false); SpawnRivals(3); l2Spawns = 1; l2Pending = 0f; },
                OnHint = () => Reselect(sel),
                Exit = ClearRivals,
                WorldTarget = () => RivalCentre(), WorldSize = 260f, Gesture = TutorialGesture.Tap,
                Done = () => L2Watch(),
            });
            return cfg;
        }


        // ── soft-lock guards: no dead ends ───────────────────────────────────
        static void Reselect(AgentSelectionManager sel) { if (sel && sel.SelectedAgents.Count(a => a && a.IsAlive) == 0) { sel.DeselectAll(); sel.SelectAll(false); } }

        /// <summary>Every crew member back to full health (also revives a downed one): the lesson fights are never lost for good.</summary>
        static void HealCrew()
        {
            var d = GameManager.Data; var bm = BattleManager.instance; if (d?.RecruitedAgents == null || !bm) return;
            foreach (var a in d.RecruitedAgents.ToArray()) if (a != null && a.MaxHp > 0f) { a.FullHeal(); bm.RestoreRecoveredAgent(a); }
        }

        /// <summary>L4: HQ + one recruit must stay affordable even if the cash was spent in between.</summary>
        static void TopUpCash()
        {
            var d = GameManager.Data; if (d == null) return;
            int need = (HomeTerritorySystem.Built(d, 0) ? 0 : HomeTerritorySystem.Cost(d, 0)) + HomeTerritorySystem.RecruitCost(d);
            if (HomeTerritorySystem.Instance && HomeTerritorySystem.Instance.IsBuilding) need = HomeTerritorySystem.RecruitCost(d);
            if (d.Money < need) EconomyService.Grant(Currency.Cash, need - d.Money, "level4_stake");
        }

        static int l2Spawns; static float l2Pending, l2Check;
        /// <summary>
        /// L2 done check, called every frame. Done when all 3 rivals are beaten. Clean retry instead of a lost fight: if the crew is wiped out or
        /// below 25% health while rivals still stand, the rivals leave, the crew is healed and 3 fresh rivals come after 3 s. A failed spawn
        /// is retried; after 4 failures the level counts as done (no dead end).
        /// </summary>
        static bool L2Watch()
        {
            var bm = BattleManager.instance; if (!bm) return false;
            if (l2Pending > 0f)
            {
                if (Time.unscaledTime < l2Pending) return false;
                l2Pending = 0f; l2Spawns++; HealCrew(); SpawnRivals(3);
            }
            if (rivals.Count == 0) { if (l2Spawns >= 4) return true; l2Pending = Time.unscaledTime + 2f; return false; }
            if (rivals.All(r => !r || !r.IsAlive || !r.gameObject.activeInHierarchy)) return true;   // beaten (or gone: the target despawned)
            if (Time.unscaledTime < l2Check) return false;
            l2Check = Time.unscaledTime + 1f;
            float hp = 0f, max = 0f; int alive = 0;
            foreach (var a in bm.PlayerAgents) if (a && a.Data != null) { max += a.Data.MaxHp; if (a.IsAlive) { alive++; hp += a.CurrentHp; } }
            if (alive == 0 || max > 0f && hp < max * .25f)
            {
                ClearRivals(); l2Pending = Time.unscaledTime + 3f;
                GameFeedback.Emit(GameFeedbackEvent.TaskComplete);
            }
            return false;
        }

        static void SpawnRivals(int n)
        {
            ClearRivals();
            var bm = BattleManager.instance; var lead = Lead(); if (!bm || !lead) return;
            Vector3 from = lead.transform.position, spot = from;
            for (int i = 0; i < 12; i++)
            {
                float a = (i * 30f + 10f) * Mathf.Deg2Rad;
                var p = from + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * 22f;
                var path = new NavMeshPath();
                if (NavMesh.SamplePosition(p, out var hit, 6f, NavMesh.AllAreas) && NavMesh.CalculatePath(from, hit.position, NavMesh.AllAreas, path) && path.status == NavMeshPathStatus.PathComplete) { spot = hit.position; break; }
            }
            for (int i = 0; i < n; i++)
            {
                var r = bm.SpawnMatchdayFighter(spot + new Vector3((i - 1) * 1.6f, 0, 0), "East Town", new Color(.78f, .14f, .12f), 45f, 3.5f, MatchdayUnitRole.RivalSupporter, "East Town \u00B7 scouts", true, true);
                if (!r) continue;
                r.isHostile = true; r.AlertToTarget(lead);
                rivals.Add(r);
            }
        }
        static Vector3? RivalCentre()
        {
            var alive = rivals.Where(r => r && r.IsAlive && r.gameObject.activeInHierarchy).ToList();
            if (alive.Count == 0) return null;
            var c = Vector3.zero; foreach (var r in alive) c += r.transform.position; return c / alive.Count + Vector3.up;
        }
        static void ClearRivals()
        {
            foreach (var r in rivals) if (r && r.IsAlive && r.gameObject.activeInHierarchy) RivalBodyPool.Release(r.gameObject);
            rivals.Clear();
        }

        // ── L3: guard one corner ─────────────────────────────────────────────
        static Wp15Ftue.Config L3(AgentSelectionManager sel)
        {
            var cfg = Cfg(3, "The corner", "A corner is only ours while someone stands on it. Hold it.", 1);
            Vector3? corner = null; int hints = 0;
            cfg.Steps.Add(new Wp15FtueStep
            {
                Goal = "Guard the corner", Instruction = "Tap GUARD, then the marked corner", Waiting = "Tap GUARD, then the corner",
                Line = "Select the lads, tap the corner, choose GUARD.", Result = "They hold it. Nobody walks past.",
                Enter = () =>
                {
                    orders.Remove("GUARD");
                    if (sel.SelectedAgents.Count == 0) sel.SelectAll(false);
                    corner = Point(CityPointIds.A1_CornerChurchStreet) ?? (Lead() ? StreetNear(Lead().transform.position, 25f) : null);
                },
                WorldTarget = () => corner, WorldSize = 240f,
                OnHint = () => { hints++; Reselect(sel); },
                // a guard order near the corner; after two idle hints any guard order counts (no dead end if the corner is awkward)
                Done = () => orders.TryGetValue("GUARD", out var p) && (hints >= 2 || corner.HasValue && CityBusinessSystem.HorizontalDistance(p, corner.Value) < 30f),
            });
            return cfg;
        }

        // ── L4: HQ + recruit one ─────────────────────────────────────────────
        static Wp15Ftue.Config L4(AgentSelectionManager sel)
        {
            var cfg = Cfg(4, "Our place", "Every firm needs a front door. Build the HQ and take on a new lad.", 1);
            int recruits0 = 0;
            cfg.Steps.Add(new Wp15FtueStep
            {
                Goal = "Build HQ, recruit one", Instruction = "HOME \u203A BUILD HQ \u203A RECRUIT ONE", Waiting = "Open HOME",
                Line = "Open HOME, build the HQ, recruit one.", Result = "New face in the firm.",
                Enter = () =>
                {
                    var d = GameManager.Data; recruits0 = d.RecruitedAgents.Count;
                    int need = (HomeTerritorySystem.Built(d, 0) ? 0 : HomeTerritorySystem.Cost(d, 0)) + HomeTerritorySystem.RecruitCost(d);
                    if (d.Money < need) EconomyService.Grant(Currency.Cash, need - d.Money, "level4_stake");   // a new firm cannot afford both: staked once
                    if (sel.SelectedAgents.Count == 0) sel.SelectAll(false);
                },
                Button = () =>
                {
                    var data = GameManager.Data;
                    if (!HomeTerritorySystem.Built(data, 0))
                    {
                        if (HomeTerritorySystem.Instance && HomeTerritorySystem.Instance.IsBuilding) return null;
                        return Wp15Ftue.FindButton("firm.build0") ?? Wp15Ftue.FindButton("firm.home");
                    }
                    if (!CrewAtHome()) return null;
                    return Wp15Ftue.FindButton("firm.recruit") ?? Wp15Ftue.FindButton("firm.home");
                },
                WorldTarget = () => HomeTerritorySystem.Instance && HomeTerritorySystem.Instance.IsBuilding ? (Vector3?)null : CityGameplay.Instance ? CityGameplay.Instance.Home : (Vector3?)null, WorldSize = 260f,
                OnHint = TopUpCash,
                Done = () => { if (GameManager.Data.RecruitedAgents.Count > recruits0) return true; TopUpCash(); return false; },
            });
            return cfg;
        }

        // ── L5: patrol + retreat ─────────────────────────────────────────────
        static Wp15Ftue.Config L5(AgentSelectionManager sel)
        {
            var cfg = Cfg(5, "On the street", "Keep eyes on the streets. And know when to pull the lads back.", 2);
            cfg.Steps.Add(new Wp15FtueStep
            {
                Goal = "Patrol a route", Instruction = "Tap PATROL, then point A and point B", Waiting = "Tap PATROL, then A and B",
                Line = "Pick two points. The lads walk the route and watch it.", Result = "They walk it back and forth.",
                Enter = () => { orders.Remove("PATROL"); if (sel.SelectedAgents.Count == 0) sel.SelectAll(false); },
                OnHint = () => Reselect(sel),
                Done = () => orders.ContainsKey("PATROL"),
            });
            cfg.Steps.Add(new Wp15FtueStep
            {
                Goal = "Pull them back", Instruction = "Tap RETREAT", Waiting = "Tap RETREAT",
                Line = "Trouble? Tap RETREAT and the lads run home.", Result = "Smart. A live firm is a strong firm.",
                Enter = () => { orders.Remove("RETREAT"); if (sel.SelectedAgents.Count == 0) sel.SelectAll(false); },
                OnHint = () => Reselect(sel),
                Done = () => orders.ContainsKey("RETREAT"),
            });
            return cfg;
        }

        // ── L6: first matchday ───────────────────────────────────────────────
        static Wp15Ftue.Config L6(AgentSelectionManager sel)
        {
            var cfg = Cfg(6, "Matchday", "Saturday. The lads want to be at the ground.", 1);
            cfg.Steps.Add(new Wp15FtueStep
            {
                Goal = "Start the matchday", Instruction = "Tap MATCHDAY \u00B7 START", Waiting = "Tap MATCHDAY",
                Line = "Open it at the stadium, read the plan and start it.", Result = "Fans in. Keep it small, keep it ours.",
                Enter = () => { if (StadiumMatchdayControl.Instance) StadiumMatchdayControl.Instance.FocusTutorial(); },
                Button = () => Wp15Ftue.FindButton("world.matchday.start") ?? Wp15Ftue.FindButton("world.matchday"),
                OnHint = () => { if (StadiumMatchdayControl.Instance) StadiumMatchdayControl.Instance.FocusTutorial(); },
                Done = () => StadiumMatchdayActivity.Instance && StadiumMatchdayActivity.Instance.HasStarted,
            });
            return cfg;
        }

        // ── L7: a real away day, then the full game ──────────────────────────
        static Wp15Ftue.Config L7(AgentSelectionManager sel)
        {
            var cfg = Cfg(7, "Away day", "Next stop: their ground. Plan the trip and take the lads.", 1);
            cfg.GrantRewards = () => { EconomyService.Grant(Currency.Cash, 500, "levels_complete"); EconomyService.Grant(Currency.Gems, 20, "levels_complete"); };
            cfg.Steps.Add(new Wp15FtueStep
            {
                Goal = "Play the away day", Instruction = "HOME \u203A AWAY TRIPS \u203A PLAN TRIP", Waiting = "Open HOME",
                Line = "Open HOME, pick AWAY TRIPS, plan the trip and go.", Result = "That's the firm. The whole city is open.",
                NeedsScene = false,   // the trip changes the scene; the level finishes on arrival at the away ground
                Button = () => Wp15Ftue.FindButton("firm.home"),
                Done = () => !CityGameplay.HomeMode && BattleManager.instance && BattleManager.instance.BattleActive,
            });
            return cfg;
        }

        // ── Settings › Replay basics ─────────────────────────────────────────
        /// <summary>True once the player is past level 1 (or the campaign is old/complete): "Replay basics" is worth showing.</summary>
        public static bool HasSeenBasics => PlayerProgression.UnlockAll || PlayerProgression.Level(PlayerProgression.Mode.Hooligan) > 1;
        /// <summary>Replays one lesson (default level 1) as practice: nothing is locked again and no progression changes.</summary>
        public static void Replay(int level = 1)
        {
            if (Wp15Ftue.Running || !BattleManager.instance || !BattleManager.instance.BattleActive) return;
            level = Mathf.Clamp(level, 1, PlayerProgression.LevelCount(PlayerProgression.Mode.Hooligan));
            Start(level, GameManager.Data);
        }

    }
}
