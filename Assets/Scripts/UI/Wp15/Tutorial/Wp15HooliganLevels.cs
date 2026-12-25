using System;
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
    /// L5 patrol + retreat, L6 first matchday, L7 the Home goals; then Away opens at its own level 1. The level table (what opens when) lives in PlayerProgression.
    /// Campaigns that already have progress, and playtests (UnlockAll), never see these levels.
    /// </summary>
    public static partial class Wp15HooliganLevels
    {
        public static string IdOf(int level) => "hlevel" + level;
        static readonly List<EnemyController> rivals = new List<EnemyController>();
        static readonly Dictionary<EnemyController, int> rivalLife = new Dictionary<EnemyController, int>();   // a fallen body is reused for somebody else: only the life spawned for the lesson counts
        static bool Up(EnemyController r) => r && r.IsAlive && r.gameObject.activeInHierarchy && rivalLife.TryGetValue(r, out var l) && l == r.LifeRevision;
        static readonly Dictionary<string, Vector3> orders = new Dictionary<string, Vector3>();
        static bool hooked;
        static float nextTry;

        /// <summary>QA/status: the level that is running now (0 = none).</summary>
        public static int Running { get { var c = Wp15Ftue.Current; return c && c.name.Contains("hlevel") ? int.TryParse(c.name.Substring(c.name.LastIndexOf("hlevel") + 6), out var n) ? n : 8 : 0; } }

        /// <summary>
        /// Called from Wp15HooliganFtue.Takeover each time the old tutorial asks if it may start: true while the levels own the Hooligan teaching
        /// (starts the next level when none runs). False for finished/old campaigns and for playtests (UnlockAll): the old FTUE path is unchanged.
        /// </summary>
        public static bool Takeover(PlayerData d)
        {
            if (d == null || PlayerProgression.UnlockAll) return false;
            if (!CityGameplay.HomeMode && TakeoverAway(d)) return true;   // the first trip has its own lesson, whatever the Home level says
            if (PlayerProgression.IsComplete(PlayerProgression.Mode.Hooligan))
            {   // basics done: rival-area campaign levels (only once their area is live)
                if (TakeoverCampaign(d)) return true;
                if (!CityGameplay.HomeMode || CampaignMissions.HomeCleared(d) || guideOff || !d.RecoveryGuidedStart) return false;   // Home unfinished (an older save, or Skip): the goals guide helps
                if (Wp15Ftue.Running || Time.unscaledTime < nextTry || Wp15LevelBanner.Showing || !BattleManager.instance || !BattleManager.instance.BattleActive || !AgentSelectionManager.instance || !CityGameplay.Instance) return true;
                nextTry = Time.unscaledTime + 1f; Start(7, d); return true;
            }
            if (!CityGameplay.HomeMode) return false;
            if (Wp15Ftue.Running) return true;                      // a level (or another FTUE) is on screen: the old tutorial stays off
            if (Time.unscaledTime < nextTry || Wp15LevelBanner.Showing || Wp15UnlockCoach.Showing) return true;   // one card at a time: banner first, then the next lesson
            var bm = BattleManager.instance;
            if (!bm || !bm.BattleActive || !AgentSelectionManager.instance || !CityGameplay.Instance) return true;
            nextTry = Time.unscaledTime + 1f;
            Start(PlayerProgression.Level(PlayerProgression.Mode.Hooligan), d);
            return true;
        }

        /// <summary>The short pause from the end of one lesson to the start of the next (and before the very first): nothing may be ordered in it. Ends by itself.</summary>
        public static bool BetweenLessons
        {
            get
            {
                var d = GameManager.Data;
                if (d == null || PlayerProgression.UnlockAll || PoliceCityMode.Active || HooliganManager.NewCity.Police.PoliceMode.Active || !NewCityHooligan.Active || !CityGameplay.HomeMode || PlayerProgression.Level(PlayerProgression.Mode.Hooligan) > 6) { pauseFrom = -1f; return false; }
                if (Wp15LevelBanner.Showing || Wp15UnlockCoach.Showing) { pauseFrom = Time.unscaledTime; return true; }
                if (pauseFrom < 0f || Time.unscaledTime - pauseSeen > 1f) pauseFrom = Time.unscaledTime;
                pauseSeen = Time.unscaledTime;
                return Time.unscaledTime - pauseFrom < 12f;
            }
        }
        static float pauseFrom = -1f, pauseSeen = -9f;

        /// <summary>"Skip tutorial": every lesson at once. The whole game is open, without six banners in a row.</summary>
        static void SkipAll()
        {
            var d = GameManager.Data; if (d == null || PlayerProgression.IsComplete(PlayerProgression.Mode.Hooligan)) return;
            guideOff = true;
            PlayerProgression.SetLevel(PlayerProgression.Mode.Hooligan, PlayerProgression.LevelCount(PlayerProgression.Mode.Hooligan) + 1);   // L7 too: after Skip no lesson comes back
            d.MobileTutorialRequired = false; d.MatchdayTutorialPending = false; d.LearnedSelection = true; d.LearnedMoveOrders = Mathf.Max(2, d.LearnedMoveOrders); GameManager.Save();
            Wp15HudGate.Reapply();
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

        /// <summary>A street point about <paramref name="distance"/> metres away that the crew can really walk to without a long way round.</summary>
        static Vector3? StreetNear(Vector3 from, float distance, float startAngle = 20f)
        {
            Vector3? any = null; var path = new NavMeshPath();
            // 25 Dec: start from where a lad really stands. The middle of the crew can lie inside a house, on a scrap of ground
            // with no way out: no point was found and the step sat there without a hand (level 3 after the fight).
            var middle = from; var lad = Living().OrderBy(a => (a.transform.position - middle).sqrMagnitude).FirstOrDefault();
            if (lad && (lad.transform.position - middle).sqrMagnitude < 400f) from = lad.transform.position;
            if (NavMesh.SamplePosition(from, out var start, 6f, NavMesh.AllAreas)) from = start.position;
            for (int pass = 0; pass < 3; pass++)
                for (int i = 0; i < 12; i++)
                {
                    float a = (i * 30f + startAngle) * Mathf.Deg2Rad;
                    var p = from + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * distance * (pass == 0 ? 1f : pass == 1 ? .7f : 1.5f);
                    if (!NavMesh.SamplePosition(p, out var hit, 3f, NavMesh.AllAreas) || !NavMesh.CalculatePath(from, hit.position, NavMesh.AllAreas, path) || path.status != NavMeshPathStatus.PathComplete) continue;
                    any ??= hit.position;
                    float len = 0f; for (int k = 1; k < path.corners.Length; k++) len += Vector3.Distance(path.corners[k - 1], path.corners[k]);
                    if (len <= distance * 1.35f && (hit.position - from).sqrMagnitude > 36f) return hit.position;
                }
            return any;
        }

        static List<AgentController> Living() => BattleManager.instance ? BattleManager.instance.PlayerAgents.Where(a => a && a.IsAlive && a.gameObject.activeInHierarchy).ToList() : new List<AgentController>();
        static Vector3? CrewCentre()
        {
            var l = Living(); if (l.Count == 0) return null;
            var c = Vector3.zero; foreach (var a in l) c += a.transform.position; return c / l.Count;
        }
        static bool AllSelected(AgentSelectionManager sel) { var l = Living(); return l.Count > 0 && l.All(a => a.IsSelected); }
        static RectTransform Hud(string id) => Wp15Ftue.FindButton(id);

        /// <summary>One walk step: the hand is on the street, one tap sends the whole crew, the camera walks with them, done on arrival (25 s at most).</summary>
        static Wp15FtueStep WalkStep(AgentSelectionManager sel, string goal, string tap, string result, Func<Vector3?> where)
        {
            Vector3? to = null; float sent = -1f, retry = 0f;
            return new Wp15FtueStep
            {
                Goal = goal, Result = result, WorldSize = 230f, Zoom = 27f,
                Enter = () => { sent = -1f; if (!AllSelected(sel)) sel.SelectAll(false); to = where(); },
                Say = () => sent < 0f ? tap : "They are on their way.",
                WorldTarget = () => { if (sent < 0f && !to.HasValue && Time.unscaledTime > retry) { retry = Time.unscaledTime + 1f; to = where(); } return sent < 0f ? to : null; },   // never a step without a hand
                CameraFocus = () => { var c = CrewCentre(); return c.HasValue && to.HasValue ? (c.Value + to.Value) * .5f : to; },
                WorldTap = () =>
                {
                    if (!to.HasValue) return;
                    sel.CommandSelectedMoveTo(to.Value);
                    if (sel.LastAcceptedOrderCount > 0) sent = Time.unscaledTime; else to = CrewCentre().HasValue ? StreetNear(CrewCentre().Value, 10f, UnityEngine.Random.value * 360f) : to;
                },
                Follow = () => CrewCentre(),
                Done = () => sent >= 0f && to.HasValue && (Living().Count(a => CityBusinessSystem.HorizontalDistance(a.transform.position, to.Value) < 7f) >= Mathf.Max(1, Living().Count - 1) || Time.unscaledTime - sent > 25f),
            };
        }

        static Wp15Ftue.Config Cfg(int level, string chapter, string line, int count)
        {
            var d = GameManager.Data;
            return new Wp15Ftue.Config
            {
                Id = IdOf(level), Accent = Wp15Accent.Firm, Light = true, SkipAll = level <= 6 ? SkipAll : (Action)null,
                Speaker = StoryLines.Get(PlayerProgression.Mode.Hooligan, level).speaker, Role = StoryLines.Get(PlayerProgression.Mode.Hooligan, level).role + " \u00B7 " + (string.IsNullOrEmpty(d?.FirmName) ? "North City Crew" : d.FirmName),
                Portrait = StoryLines.Get(PlayerProgression.Mode.Hooligan, level).portrait, KeyArt = "M2Presentation/MainMenuBackground",
                Story = level > 1 ? null : new[] { new Wp15StoryCard("Level " + level + " \u00B7 " + chapter, StoryLines.Intro(PlayerProgression.Mode.Hooligan, level)) },   // 25 Dec: one story card at the very start; later levels go straight to the action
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
                { var sl = StoryLines.Get(PlayerProgression.Mode.Hooligan, 8); Wp15UnlockCoach.Speak(sl.speaker, StoryLines.FullGame, sl.portrait); }   // level 8: the full game, one line with the speaker portrait (24 Dec)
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

        // ── L1: select one, let go, take the whole crew, walk to the pub ─────
        static Wp15Ftue.Config L1(AgentSelectionManager sel)
        {
            var cfg = Cfg(1, "The lads", "The lads are waiting at the pub. Pick them up and walk them over.", 4);
            Func<Vector3?> lead = () => Lead() ? Lead().transform.position + Vector3.up : (Vector3?)null;
            cfg.Steps.Add(new Wp15FtueStep
            {
                Goal = "Pick a lad", Instruction = "Tap your lad", Result = "Green ring: he follows your orders.",
                Enter = () => { sel.DeselectAll(); HealCrew(); },
                WorldTarget = lead, WorldSize = 190f, Zoom = 21f,
                WorldTap = () => { if (Lead()) sel.Select(Lead()); },
                Done = () => sel.SelectedAgents.Count > 0,
            });
            cfg.Steps.Add(new Wp15FtueStep
            {
                Goal = "Let him go", Instruction = "Tap him again", Result = "Ring gone: he stays where he is.",
                Enter = () => { if (sel.SelectedAgents.Count == 0 && Lead()) sel.Select(Lead()); },
                WorldTarget = lead, WorldSize = 190f, Zoom = 21f,
                WorldTap = () => sel.DeselectAll(),
                Done = () => sel.SelectedAgents.Count == 0,
            });
            cfg.Steps.Add(new Wp15FtueStep
            {
                Goal = "Take the whole crew", Instruction = "Tap SELECT ALL", Result = "That's your group. They move together.",
                Enter = () => sel.DeselectAll(),
                CameraFocus = () => CrewCentre(), Zoom = 25f,
                Button = () => Hud("firm.selectAll"),
                WorldTarget = () => Hud("firm.selectAll") ? null : lead(), WorldTap = () => sel.SelectAll(),
                Done = () => AllSelected(sel),
            });
            cfg.Steps.Add(WalkStep(sel, "Move the crew", "Tap the street", "Good lads. The firm's back together.", () =>
            {
                var c = CrewCentre(); if (!c.HasValue) return null;
                var pub = Point(CityPointIds.A1_PubTheCrown);
                return pub.HasValue && CityBusinessSystem.HorizontalDistance(c.Value, pub.Value) < 30f && CityBusinessSystem.HorizontalDistance(c.Value, pub.Value) > 9f ? pub : StreetNear(c.Value, 14f);
            }));
            return cfg;
        }

        // ── L2: attack three rivals (cannot be lost) ─────────────────────────
        static bool l2Ordered; static float l2Nudge;
        static Vector3? NearestRival()
        {
            var c = CrewCentre(); EnemyController best = null; float bd = float.MaxValue;
            foreach (var r in rivals) if (Up(r)) { float d = c.HasValue ? (r.transform.position - c.Value).sqrMagnitude : 0f; if (d < bd) { bd = d; best = r; } }
            return best ? best.transform.position + Vector3.up : (Vector3?)null;
        }
        static void AttackRivals(AgentSelectionManager sel)
        {
            if (!AllSelected(sel)) sel.SelectAll(false);
            foreach (var r in rivals) if (Up(r)) r.isHostile = true;   // a lesson fight: no police call
            var t = rivals.FirstOrDefault(Up); if (t) sel.CommandSelectedAttackTarget(t);
            l2Nudge = Time.unscaledTime + 6f;
        }
        static Wp15Ftue.Config L2(AgentSelectionManager sel)
        {
            var cfg = Cfg(2, "Rivals", "East Town sent three lads to test us. Show them the door.", 1);
            cfg.Steps.Add(new Wp15FtueStep
            {
                Goal = "Beat the rivals", Result = "They ran. The street saw it.",
                Enter = () => { HealCrew(); sel.SelectAll(false); l2Ordered = false; SpawnRivals(3); l2Spawns = 1; l2Pending = 0f; },
                Exit = ClearRivals,
                Zoom = 22f, WorldSize = 210f,
                Say = () => l2Ordered ? "Your lads fight on their own. Watch!" : sel.PendingCommand == AgentSelectionManager.TargetCommand.Attack ? "Now tap a rival in blue" : "Tap ATTACK",
                CameraFocus = () => { var a = CrewCentre(); var b = RivalCentre(); return a.HasValue && b.HasValue ? (a.Value + b.Value) * .5f : a; },
                Button = () => l2Ordered || sel.PendingCommand == AgentSelectionManager.TargetCommand.Attack ? null : Hud("rts.cmd1"),
                WorldTarget = () => l2Ordered ? null : NearestRival(),
                WorldTap = () => { if (sel.PendingCommand != AgentSelectionManager.TargetCommand.Attack) sel.CommandSelectedAttack(); l2Ordered = true; AttackRivals(sel); },
                Follow = () => { var a = CrewCentre(); var b = RivalCentre(); return a.HasValue && b.HasValue ? (a.Value + b.Value) * .5f : a; },
                Done = () =>
                {
                    if (!l2Ordered && orders.ContainsKey("ATTACK")) { l2Ordered = true; l2Nudge = Time.unscaledTime + 6f; }
                    if (l2Ordered && Time.unscaledTime > l2Nudge) AttackRivals(sel);   // a lad who lost his man is sent to the next one
                    return L2Watch();
                },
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
                l2Pending = 0f; l2Spawns++; HealCrew(); l2Ordered = false; orders.Remove("ATTACK"); SpawnRivals(3);
            }
            if (rivals.Count == 0) { if (l2Spawns >= 4) return true; l2Pending = Time.unscaledTime + 2f; return false; }
            if (!rivals.Any(Up)) return true;   // beaten (or gone: the target despawned)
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
                var p = from + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * 13f;
                var path = new NavMeshPath();
                if (NavMesh.SamplePosition(p, out var hit, 6f, NavMesh.AllAreas) && NavMesh.CalculatePath(from, hit.position, NavMesh.AllAreas, path) && path.status == NavMeshPathStatus.PathComplete) { spot = hit.position; break; }
            }
            for (int i = 0; i < n; i++)
            {
                var r = bm.SpawnMatchdayFighter(spot + new Vector3((i - 1) * 1.6f, 0, 0), "East Town", new Color(.78f, .14f, .12f), 40f, 1f, MatchdayUnitRole.RivalSupporter, "East Town \u00B7 scouts", true, true);
                if (!r) continue;
                r.isHostile = false;   // 25 Dec: they stand and wait until the player gives the order (they rushed the crew before the lesson was read)
                { var look = lead.transform.position - r.transform.position; look.y = 0f; if (look.sqrMagnitude > .1f) r.transform.rotation = Quaternion.LookRotation(look); }
                rivals.Add(r); rivalLife[r] = r.LifeRevision;
            }
        }
        static Vector3? RivalCentre()
        {
            var alive = rivals.Where(Up).ToList();
            if (alive.Count == 0) return null;
            var c = Vector3.zero; foreach (var r in alive) c += r.transform.position; return c / alive.Count + Vector3.up;
        }
        static void ClearRivals()
        {
            foreach (var r in rivals) if (Up(r)) RivalBodyPool.Release(r.gameObject);
            rivals.Clear(); rivalLife.Clear();
        }

        // ── L3: walk to a corner, then guard it ──────────────────────────────
        static Wp15Ftue.Config L3(AgentSelectionManager sel)
        {
            var cfg = Cfg(3, "The corner", "A corner is only ours while someone stands on it. Hold it.", 2);
            Vector3? corner = null; float held = -1f;
            Func<bool> aiming = () => RtsGestureController.Instance && RtsGestureController.Instance.Mode == RtsGestureController.InputMode.GuardArea;
            Func<Vector3?> pick = () =>
            {
                if (corner.HasValue) return corner;
                var c = CrewCentre(); if (!c.HasValue) return null;
                var p = Point(CityPointIds.A1_CornerChurchStreet);
                return corner = p.HasValue && CityBusinessSystem.HorizontalDistance(c.Value, p.Value) < 45f && CityBusinessSystem.HorizontalDistance(c.Value, p.Value) > 9f ? p : StreetNear(c.Value, 16f, 140f);
            };
            cfg.Steps.Add(WalkStep(sel, "Go to the corner", "Tap the corner", null, pick));
            cfg.Steps.Add(new Wp15FtueStep
            {
                Goal = "Guard the corner", Result = "They hold it. Nobody walks past.", WorldSize = 230f, Zoom = 25f,
                Enter = () => { orders.Remove("GUARD"); held = -1f; if (!AllSelected(sel)) sel.SelectAll(false); pick(); },
                Say = () => held >= 0f ? "They take their posts." : aiming() ? "Tap the corner" : "Tap GUARD",
                Button = () => held >= 0f || aiming() ? null : Hud("rts.cmd2"),
                WorldTarget = () => held >= 0f ? null : corner,
                CameraFocus = () => corner,
                WorldTap = () => { var g = RtsGestureController.Instance; if (!g || !corner.HasValue) return; if (!aiming()) g.BeginGuard(); if (!g.AcceptTargetPoint(corner.Value) && CrewCentre().HasValue) corner = CrewCentre(); },
                Follow = () => CrewCentre(),
                // the order is given: hold 2.5 s so the player sees them take their posts
                Done = () => { if (!orders.ContainsKey("GUARD")) return false; if (held < 0f) held = Time.unscaledTime; return Time.unscaledTime - held > 2.5f; },
            });
            return cfg;
        }

        // ── L4: HQ + recruit one ─────────────────────────────────────────────
        static Wp15Ftue.Config L4(AgentSelectionManager sel)
        {
            var cfg = Cfg(4, "Our place", "Every firm needs a front door. Build the HQ and take on a new lad.", 2);
            int recruits0 = 0; Vector3? walkTo = null;
            Func<bool> built = () => HomeTerritorySystem.Built(GameManager.Data, 0), building = () => HomeTerritorySystem.Instance && HomeTerritorySystem.Instance.IsBuilding;
            Func<Vector3?> home = () => CityGameplay.Instance ? CityGameplay.Instance.Home : (Vector3?)null;
            cfg.Steps.Add(new Wp15FtueStep
            {
                Goal = "Build your HQ", Result = "Our own front door.", Zoom = 30f,
                Enter = () => { TopUpCash(); if (!AllSelected(sel)) sel.SelectAll(false); },
                Say = () => building() ? "The lads build it. Watch them work." : Hud("firm.build0") ? "Tap BUILD" : "Tap HOOLIGAN MANAGER, top left",
                Button = () => building() || built() ? null : Hud("firm.build0") ?? Hud("firm.home"),
                Follow = () => home(), OnHint = TopUpCash,
                Done = () => built(),
            });
            cfg.Steps.Add(new Wp15FtueStep
            {
                Goal = "Take on a new lad", Result = "New face in the firm.", Zoom = 25f, WorldSize = 230f,
                Enter = () => { recruits0 = GameManager.Data.RecruitedAgents.Count; TopUpCash(); if (!AllSelected(sel)) sel.SelectAll(false); walkTo = null; },
                Say = () => !CrewAtHome() ? "Tap your HQ: bring the crew home" : Hud("firm.recruit") ? "Tap RECRUIT" : "Tap HOOLIGAN MANAGER, top left",
                Button = () => !CrewAtHome() ? null : Hud("firm.recruit") ?? Hud("firm.home"),
                WorldTarget = () => CrewAtHome() || walkTo.HasValue ? null : home(),
                WorldTap = () => { walkTo = home(); if (!AllSelected(sel)) sel.SelectAll(false); if (walkTo.HasValue) sel.CommandSelectedMoveTo(walkTo.Value); },
                Follow = () => CrewCentre(), OnHint = () => { walkTo = null; TopUpCash(); },
                Done = () => { if (GameManager.Data.RecruitedAgents.Count > recruits0) { ModernCityHud.Instance?.CloseSheet(); return true; } TopUpCash(); return false; },
            });
            return cfg;
        }

        // ── L5: patrol + retreat ─────────────────────────────────────────────
        static Wp15Ftue.Config L5(AgentSelectionManager sel)
        {
            var cfg = Cfg(5, "On the street", "Keep eyes on the streets. And know when to pull the lads back.", 2);
            Vector3? a = null, b = null; float sent = -1f;
            Func<RtsGestureController.InputMode> mode = () => RtsGestureController.Instance ? RtsGestureController.Instance.Mode : RtsGestureController.InputMode.Camera;
            cfg.Steps.Add(new Wp15FtueStep
            {
                Goal = "Patrol a route", Result = "They walk it back and forth.", WorldSize = 210f, Zoom = 30f,
                Enter = () =>
                {
                    orders.Remove("PATROL"); sent = -1f; if (!AllSelected(sel)) sel.SelectAll(false);
                    var c = CrewCentre(); if (c.HasValue) { a = StreetNear(c.Value, 8f, 20f) ?? c; b = StreetNear(a.Value, 14f, 200f) ?? StreetNear(a.Value, 10f, 90f); }
                },
                Say = () => sent >= 0f ? "Off they go." : mode() == RtsGestureController.InputMode.PatrolA ? "Tap the first point" : mode() == RtsGestureController.InputMode.PatrolB ? "Tap the second point"
                    : mode() == RtsGestureController.InputMode.PatrolReady ? "Tap START PATROL" : "Tap PATROL",
                Button = () => sent >= 0f ? null : mode() == RtsGestureController.InputMode.PatrolA || mode() == RtsGestureController.InputMode.PatrolB ? null
                    : mode() == RtsGestureController.InputMode.PatrolReady ? Hud("rts.patrolConfirm") : Hud("rts.cmd3"),
                WorldTarget = () => sent >= 0f ? null : mode() == RtsGestureController.InputMode.PatrolA ? a : mode() == RtsGestureController.InputMode.PatrolB ? b : null,
                CameraFocus = () => a.HasValue && b.HasValue ? (a.Value + b.Value) * .5f : CrewCentre(),
                WorldTap = () =>
                {
                    var g = RtsGestureController.Instance; if (!g) return;
                    var p = mode() == RtsGestureController.InputMode.PatrolA ? a : b;
                    if (p.HasValue && !g.AcceptTargetPoint(p.Value) && a.HasValue) b = StreetNear(a.Value, 12f, UnityEngine.Random.value * 360f);
                },
                Follow = () => sent >= 0f ? CrewCentre() : a.HasValue && b.HasValue ? (a.Value + b.Value) * .5f : CrewCentre(),
                Done = () => { if (!orders.ContainsKey("PATROL")) return false; if (sent < 0f) sent = Time.unscaledTime; return Time.unscaledTime - sent > 4f; },
            });
            cfg.Steps.Add(new Wp15FtueStep
            {
                Goal = "Pull them back", Instruction = "Tap RETREAT", Result = "Smart. A live firm is a strong firm.", Zoom = 30f,
                Enter = () => { orders.Remove("RETREAT"); sent = -1f; if (!AllSelected(sel)) sel.SelectAll(false); },
                Say = () => sent >= 0f ? "Straight home." : "Tap RETREAT",
                Button = () => sent >= 0f ? null : Hud("rts.cmd4"),
                Follow = () => CrewCentre(),
                Done = () => { if (!orders.ContainsKey("RETREAT")) return false; if (sent < 0f) sent = Time.unscaledTime; return Time.unscaledTime - sent > 3f; },
            });
            return cfg;
        }

        // ── L6: first matchday ───────────────────────────────────────────────
        static Wp15Ftue.Config L6(AgentSelectionManager sel)
        {
            var cfg = Cfg(6, "Matchday", "Saturday. The lads want to be at the ground.", 1);
            float next = 0f;
            Func<bool> auto = () => StadiumMatchdayActivity.Instance && StadiumMatchdayActivity.Instance.AutomaticMatchdaysEnabled;
            // 25 Dec: the match waits for an HQ. Who skipped level 4 has none and waited for ever: the guide now sends him there first.
            // And the first match starts about 10 seconds after this level opens (it was up to 100).
            Func<bool> noHq = () => StadiumMatchdayActivity.Instance && StadiumMatchdayActivity.Instance.WaitingForHeadquarters;
            Func<bool> building = () => HomeTerritorySystem.Instance && HomeTerritorySystem.Instance.IsBuilding;
            Action soon = () => { var d = GameManager.Data; if (d != null && d.MatchdayLastClosedDay == 0) d.HomeMatchdayWait = Mathf.Max(d.HomeMatchdayWait, StadiumMatchdayActivity.FirstMatchdayDelay - 10f); };
            cfg.Steps.Add(new Wp15FtueStep
            {
                Goal = "Start the matchday", Result = "Fans in. Keep it small, keep it ours.",   // 25 Dec: locked like every lesson (the match starts within seconds)
                Enter = () => { soon(); if (noHq()) { TopUpCash(); if (!AllSelected(sel)) sel.SelectAll(false); } else if (StadiumMatchdayControl.Instance) StadiumMatchdayControl.Instance.FocusTutorial(); },
                Say = () => noHq() ? building() ? "The lads build your HQ. The match comes next." : Hud("firm.build0") ? "No match without an HQ. Tap BUILD" : "Build your HQ first: tap HOOLIGAN MANAGER" : auto() ? "The match starts soon. Watch the stadium." : Hud("world.matchday.start") ? "Tap START MATCHDAY" : "Tap MATCHDAY at the stadium",
                Button = () => noHq() ? building() ? null : Hud("firm.build0") ?? Hud("firm.home") : auto() ? null : Hud("world.matchday.start") ?? Hud("world.matchday"),
                OnHint = () => { if (noHq()) { TopUpCash(); return; } if (StadiumMatchdayControl.Instance && Time.unscaledTime > next) { next = Time.unscaledTime + 60f; StadiumMatchdayControl.Instance.FocusTutorial(); } },
                Done = () => StadiumMatchdayActivity.Instance && StadiumMatchdayActivity.Instance.HasStarted,
            });
            return cfg;
        }

        // ── L7: finish the Home chapter. Open play: one goal at a time from the Home list, the place is marked on the street ──
        static bool guideOff;
        static Wp15Ftue.Config L7(AgentSelectionManager sel)
        {
            var cfg = Cfg(7, "Our town", "This town isn't ours yet. Finish the job.", 1);
            cfg.Free = true;   // no lock and no hand: these are real goals
            if (PlayerProgression.Level(PlayerProgression.Mode.Hooligan) == 7) cfg.GrantRewards = () => { EconomyService.Grant(Currency.Cash, 500, "levels_complete"); EconomyService.Grant(Currency.Gems, 20, "levels_complete"); };
            cfg.Finished = done => { if (!done) guideOff = true; Finish(7, done); };
            foreach (var s in CampaignMissions.Steps(GameManager.Data, 1)) if (!s.Complete) cfg.Steps.Add(HomeGoal(s.id));
            if (cfg.Steps.Count == 0) cfg.Steps.Add(HomeGoal("defence"));
            return cfg;
        }

        static bool StepDone(int mission, string id) { foreach (var s in CampaignMissions.Steps(GameManager.Data, mission)) if (s.id == id) return s.Complete; return true; }
        static string Count(int mission, string id) { foreach (var s in CampaignMissions.Steps(GameManager.Data, mission)) if (s.id == id && s.target > 1) return $" ({Mathf.Min(s.progress, s.target)} of {s.target})"; return ""; }
        static Vector3? NextCorner() => StreetTurfDirector.Instance && StreetTurfDirector.Instance.TryNextTarget(out var p) ? p : (Vector3?)null;

        static Wp15FtueStep HomeGoal(string id)
        {
            var st = new Wp15FtueStep { Free = true, WorldSize = 240f, Result = "Done. Next one.", Done = () => StepDone(1, id) };
            switch (id)
            {
                case "homebuild": st.Goal = "Build the HQ"; st.Instruction = "HOOLIGAN MANAGER, then build the HQ"; break;
                case "turf": st.Goal = "Take a corner"; st.Instruction = "Beat the crew on the marked corner, then stand on it"; st.WorldTarget = NextCorner; break;
                case "crew": st.Goal = "Six lads"; st.Say = () => "Recruit until you have six lads" + Count(1, id); break;
                case "training": st.Goal = "Train the crew"; st.Instruction = "HOOLIGAN MANAGER, then build the training ground"; break;
                case "matchday": st.Goal = "Play a matchday"; st.Instruction = "It starts by itself. Keep lads near the HQ"; break;
                case "hold": st.Goal = "Hold two corners"; st.Say = () => "Take the marked corner and leave a lad on GUARD" + Count(1, id); st.WorldTarget = NextCorner; break;
                case "repel": st.Goal = "Beat three raids"; st.Say = () => "Rivals raid you on matchday. Beat them" + Count(1, id); break;
                case "defence": st.Goal = "Defend the HQ"; st.Instruction = "HOOLIGAN MANAGER, then DEFEND. Hold the HQ"; st.Result = StoryLines.Outro(PlayerProgression.Mode.Hooligan, 7); break;
                default: st.Goal = "Know your crew"; st.Say = () => RecoveryProgression.OrientationHint(GameManager.Data); break;
            }
            return st;
        }

        // ── Away level 1 (Riverside): Away starts again from step 1 with its own short lesson, then the trip itself as open play ──
        public const string AwayId = "hlevelaway";
        static bool TakeoverAway(PlayerData d)
        {
            if (CityGameplay.HomeMode || NewCityHooligan.Area != CityAreaId.A4_RailwayStationYard || AwayTrips.Level(d) != 1 || guideOff) return false;
            if (Wp15Ftue.Running) return true;
            var bm = BattleManager.instance;
            if (Time.unscaledTime < nextTry || Wp15LevelBanner.Showing || !bm || !bm.BattleActive || !AgentSelectionManager.instance || !CityGameplay.Instance) return true;
            nextTry = Time.unscaledTime + 1f; Hook(); orders.Clear(); LevelRating.Begin(8);
            Wp15Ftue.ResetStep(AwayId); Wp15Ftue.Run(Away1(AgentSelectionManager.instance, d)).name = "WP15 FTUE " + AwayId;
            return true;
        }

        static Wp15Ftue.Config Away1(AgentSelectionManager sel, PlayerData d)
        {
            var cfg = Cfg(7, "Riverside", StoryLines.AwayIntro, 6);
            cfg.Id = AwayId; cfg.SkipAll = null; cfg.Finished = done => { d.ProgAway = 1; GameManager.Save(); if (!done) guideOff = true; };
            if (d.ProgAway < 1)
            {   // the lesson: locked like every lesson, only the shown button and the shown street react
                cfg.Story = new[] { new Wp15StoryCard("Away level 1 \u00B7 Riverside", StoryLines.AwayIntro) };
                cfg.Steps.Add(new Wp15FtueStep
                {
                    Goal = "Get the lads together", Instruction = "Tap SELECT ALL", Result = "Everybody is here.",
                    Enter = () => sel.DeselectAll(), CameraFocus = () => CrewCentre(), Zoom = 25f, Button = () => Hud("firm.selectAll"),
                    WorldTarget = () => Hud("firm.selectAll") || !Lead() ? null : Lead().transform.position + Vector3.up, WorldTap = () => sel.SelectAll(), Done = () => AllSelected(sel),
                });
                cfg.Steps.Add(WalkStep(sel, "Leave the station", "Tap the street", "Their ground now. Stay together.", () =>
                {
                    var c = CrewCentre(); if (!c.HasValue) return null; var corner = NextCorner();
                    if (!corner.HasValue) return StreetNear(c.Value, 14f);
                    var way = corner.Value - c.Value; way.y = 0f; return StreetNear(c.Value, 14f, Mathf.Atan2(way.z, way.x) * Mathf.Rad2Deg);   // towards the first corner
                }));
            }
            var turf = AwayGoal("turf", "Take a corner", "Beat the crew on the marked corner, then stand on it", "Corner taken."); turf.WorldTarget = NextCorner; turf.Follow = CrewBusy;
            turf.Enter = () => { d.ProgAway = 1; };
            cfg.Steps.Add(turf);
            var firms = AwayGoal("rivals", "Beat their lads", "Fight the rival firm on the streets", "They know your name now."); firms.Say = () => "Fight the rival firm on the streets" + Count(2, "rivals"); firms.Follow = CrewBusy; cfg.Steps.Add(firms);
            cfg.Steps.Add(AwayGoal("awaymatchday", "Win the away end", "Walk to the away end and GUARD it", "The end is yours."));
            cfg.Steps.Add(AwayGoal("extraction", "Bring them home", "Tap EXTRACT. Everybody goes back to the station", StoryLines.AwayOutro));
            return cfg;
        }
        static Wp15FtueStep AwayGoal(string id, string goal, string line, string result) => new Wp15FtueStep { Free = true, Goal = goal, Instruction = line, Result = result, WorldSize = 240f, Done = () => StepDone(2, id) };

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
