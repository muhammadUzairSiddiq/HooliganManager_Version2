using System;
using System.Collections.Generic;
using System.Linq;
using HooliganManager.NewCity;
using UnityEngine;
using UnityEngine.AI;

namespace HooliganManager.UIKit.Wp15
{
    /// <summary>
    /// Hooligan campaign levels L8-L12 (24 Dec), same framework as L1-L7 (light Wp15Ftue per level, StoryLines rows 8-12, idle hints, clean retry).
    /// Dormant until the chapter's area is streamed: <see cref="HooliganCampaign.Next"/> is null while CityWorldLayout.LiveLaterAreas is empty.
    /// </summary>
    public static partial class Wp15HooliganLevels
    {
        static readonly List<Vector3> guardLog = new List<Vector3>();
        static bool campaignHooked;

        /// <summary>Basics are done: start the next campaign level when its area is live and the player is standing in it. True only while one runs.</summary>
        static bool TakeoverCampaign(PlayerData d)
        {
            if (Wp15Ftue.Running) return Wp15Ftue.Current.name.Contains("hlevel");
            var c = HooliganCampaign.Next();
            if (c == null || Time.unscaledTime < nextTry) return false;
            var bm = BattleManager.instance;
            if (!bm || !bm.BattleActive || !AgentSelectionManager.instance || !CityGameplay.Instance) return false;
            bool here = c.level == 12 ? CityGameplay.HomeMode && NewCityHooligan.Area == CityAreaId.A1_MarketStreet
                                      : !CityGameplay.HomeMode && NewCityHooligan.Area == c.area;
            if (!here) return false;
            nextTry = Time.unscaledTime + 1f;
            StartCampaign(c);
            return true;
        }

        static void StartCampaign(HooliganCampaign.Chapter c)
        {
            Hook();
            if (!campaignHooked) { campaignHooked = true; AgentSelectionManager.OrderIssued += (k, p) => { if (k == "GUARD") guardLog.Add(p); }; }
            orders.Clear(); guardLog.Clear(); LevelRating.Begin(c.level);
            Wp15Ftue.ResetStep(IdOf(c.level));
            var sel = AgentSelectionManager.instance;
            Wp15Ftue.Config cfg;
            switch (c.level)
            {
                case 8: cfg = C8(c, sel); break;
                case 9: cfg = C9(c, sel); break;
                case 10: cfg = C10(c, sel); break;
                case 11: cfg = C11(c, sel); break;
                default: cfg = C12(c, sel); break;
            }
            var outro = StoryLines.Outro(PlayerProgression.Mode.Hooligan, c.level);
            if (!string.IsNullOrEmpty(outro) && cfg.Steps.Count > 0) cfg.Steps[cfg.Steps.Count - 1].Result = outro;
            Wp15Ftue.Run(cfg).name = "WP15 FTUE " + IdOf(c.level);
        }

        static Wp15Ftue.Config CampCfg(HooliganCampaign.Chapter c)
        {
            var cfg = Cfg(c.level, c.title, "", 1);
            cfg.GrantRewards = () =>
            {
                if (c.cash > 0) EconomyService.Grant(Currency.Cash, c.cash, "campaign_l" + c.level);
                if (c.gems > 0) EconomyService.Grant(Currency.Gems, c.gems, "campaign_l" + c.level);
                var d = GameManager.Data; if (d != null && c.reputation > 0) d.Reputation += c.reputation;
            };
            cfg.Free = true;   // 25 Dec: these are real missions, not lessons: no tap lock
            cfg.Finished = done => { if (PlayerProgression.CampaignStage() == c.level - 8) PlayerProgression.CompleteCampaignStage(done ? -1 : 1); };   // skipping still opens the next level: never stuck
            return cfg;
        }

        // ── one rival group of a chapter: spawn, leader taunt, clean retry (same rules as L2) ──
#if UNITY_EDITOR
        public static string FightReport = "";   // campaign-play reads who is still in the fight
#endif
        sealed class Skirmish
        {
            readonly HooliganCampaign.Chapter c; readonly Func<int, Vector3> at; readonly int count; readonly string group;
            readonly List<EnemyController> list = new List<EnemyController>();
            readonly Dictionary<EnemyController, float> met = new Dictionary<EnemyController, float>();
            // 25 Dec: a fallen body goes back to the pool and comes back as somebody else (a corner guard). Only the life that was spawned here counts,
            // otherwise the mission waited for a stranger and could never be won.
            readonly Dictionary<EnemyController, int> life = new Dictionary<EnemyController, int>();
            bool Up(EnemyController r) => r && r.IsAlive && r.gameObject.activeInHierarchy && life.TryGetValue(r, out var l) && l == r.LifeRevision;
            int spawns; float pending, check; public bool Chase;   // Chase: pursue the crew a little slower than a crew sprint
            static float CrewSprint() { var bm = BattleManager.instance; if (!bm) return 0f; float s = 0f; int n = 0; foreach (var a in bm.PlayerAgents) if (a && a.IsAlive) { s += a.CurrentTravelSpeed; n++; } return n == 0 ? 0f : s / n; }
            public Skirmish(HooliganCampaign.Chapter chapter, int count, string group, Func<int, Vector3> at) { c = chapter; this.count = count; this.group = group; this.at = at; }

            public Vector3? Centre()
            {
                var alive = list.Where(Up).ToList();
                if (alive.Count == 0) return null;
                var s = Vector3.zero; foreach (var r in alive) s += r.transform.position; return s / alive.Count + Vector3.up;
            }
            public void Clear()
            {
                foreach (var r in list) if (Up(r)) RivalBodyPool.Release(r.gameObject);
                list.Clear(); met.Clear(); life.Clear();
            }
            public void Spawn()
            {
                Clear(); var bm = BattleManager.instance; var lead = Lead(); if (!bm || !lead) return;
                for (int i = 0; i < count; i++)
                {
                    var p = at(i);
                    var r = bm.SpawnMatchdayFighter(p, c.firm, c.colour, c.hp, c.dmg, MatchdayUnitRole.RivalSupporter, c.firm + " \u00B7 " + group, true, true);
                    if (!r) continue;
                    r.isHostile = true; if (Chase) r.CapChaseSpeed(CrewSprint() * .92f); r.AlertToTarget(lead); list.Add(r); life[r] = r.LifeRevision;
                }
                if (list.Count > 0 && spawns == 0) Wp15Toast.Show(c.leader + ": " + c.taunt);
                spawns++;
            }
            /// <summary>True when the group is beaten (or gone). Wipe-out / under 25% health: group leaves, crew healed and revived, fresh group after 3 s; 4 failed spawns count as done.</summary>
            public bool Watch()
            {
                var bm = BattleManager.instance; if (!bm) return false;
                if (pending > 0f) { if (Time.unscaledTime < pending) return false; pending = 0f; HealCrew(); Spawn(); }
                if (list.Count == 0) { if (spawns >= 4) return true; pending = Time.unscaledTime + 2f; return false; }
                if (!list.Any(Up)) return true;
                if (Time.unscaledTime < check) return false;
                check = Time.unscaledTime + 1f;
                // 25 Dec: a police stop calms every rival near it for good, so the mission could never end. Once the officers let go, they fight on.
                var lead = Lead();
                if (lead && !PoliceIntervention.HoldsCrew(lead) && !RivalSettlement.IsSettled(c.firm))
                    foreach (var r in list)
                        if (Up(r) && !r.isHostile && !r.IsEscorting && !PoliceIntervention.HoldsRival(r)) { r.HoldFire(false); r.isHostile = true; r.AlertToTarget(lead); }
                // Who met the crew and is now far away for 8 s has run: he is beaten (nobody should have to search the map for the last one).
                for (int i = 0; i < list.Count; i++)
                {
                    var r = list[i]; if (!Up(r)) continue;
                    float d = float.MaxValue; foreach (var a in bm.PlayerAgents) if (a && a.IsAlive) d = Mathf.Min(d, CityBusinessSystem.HorizontalDistance(a.transform.position, r.transform.position));
                    if (d < 12f) met[r] = 0f;
                    else if (d > 45f && met.TryGetValue(r, out var gone)) { if (gone >= 8f) RivalBodyPool.Release(r.gameObject); else met[r] = gone + 1f; }
                }
#if UNITY_EDITOR
                FightReport = string.Join("; ", list.Select(r => !r ? "gone" : !r.IsAlive ? "down" : !Up(r) ? "down, body reused" : !r.gameObject.activeInHierarchy ? "left" : $"up {r.CurrentHp:0}hp hostile {r.isHostile} police {PoliceIntervention.HoldsRival(r)} escort {r.IsEscorting} at {r.transform.position:0}"));
#endif
                float hp = 0f, max = 0f; int alive = 0;
                foreach (var a in bm.PlayerAgents) if (a && a.Data != null) { max += a.Data.MaxHp; if (a.IsAlive) { alive++; hp += a.CurrentHp; } }
                if (alive == 0 || max > 0f && hp < max * .25f) { Clear(); pending = Time.unscaledTime + 3f; }
                return false;
            }
        }

        /// <summary>Rival spawn: the area's real entry lanes (RivalEntry, then the reinforcement streets), a few metres apart.</summary>
        static Vector3 Entry(int i)
        {
            var ids = NewCityHooligan.RivalReinforcements; var p = Point(ids[i % ids.Length]) ?? (Lead() ? Lead().transform.position : Vector3.zero);
            return Ring(p, i, 6, 3f);
        }

        /// <summary>Where the crew stands: the camera starts a fight on them (the rivals start up to 190 m away and come running).</summary>
        static Vector3? CrewSpot() => Lead() ? Lead().transform.position : (Vector3?)null;
        /// <summary>The same, only while they run or fight: standing still, the map stays where the player left it.</summary>
        static Vector3? CrewBusy()
        {
            var bm = BattleManager.instance; if (!bm) return null; Vector3 s = Vector3.zero; int n = 0; AgentController first = null;
            foreach (var a in bm.PlayerAgents)
            {
                if (!a || !a.IsAlive || a.CurrentState == AgentController.State.Idle) continue;
                if (!first) first = a; if (CityBusinessSystem.HorizontalDistance(a.transform.position, first.transform.position) > 14f) continue;
                s += a.transform.position; n++;
            }
            return n == 0 ? (Vector3?)null : s / n;
        }

        /// <summary>25 Dec: rivals hold the place the card names. They used to enter at the edge of the map, up to 190 m away, where the camera cannot follow the fight.</summary>
        static Func<int, Vector3> At(Vector3? place) => i => place.HasValue ? Ring(place.Value, i, 6, 3f) : Entry(i);

        static Vector3? PointOrStreet(string id, float fallbackDistance)
            => Point(id) ?? (Lead() ? StreetNear(Lead().transform.position, fallbackDistance) : null);

        /// <summary>Walkable spots on a ring around a centre (NavMesh only: pavement/road, never walls).</summary>
        static Vector3 Ring(Vector3 centre, int i, int n, float radius, float phase = 0f)
        {
            float a = (phase + i * 360f / Mathf.Max(1, n)) * Mathf.Deg2Rad;
            var p = centre + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * radius;
            return NavMesh.SamplePosition(p, out var hit, 8f, NavMesh.AllAreas) ? hit.position : centre;
        }

        // ── L8 North End: scout the estate, clear the rec ground ──
        static Wp15Ftue.Config C8(HooliganCampaign.Chapter c, AgentSelectionManager sel)
        {
            var cfg = CampCfg(c); Vector3? estate = null, rec = null; Skirmish fight = null;
            cfg.Steps.Add(new Wp15FtueStep
            {
                Goal = "Scout the estate", Instruction = "Tap SCOUT, then the estate street", Waiting = "Tap SCOUT, then the street", Line = "Send a scout first.", Result = "Eyes on them. Now hit them.",
                Enter = () => { orders.Remove("SCOUT"); if (sel.SelectedAgents.Count == 0) sel.SelectAll(false); estate = PointOrStreet(CityPointIds.A6_CornerEstateYard, 30f); },
                OnHint = () => Reselect(sel), WorldTarget = () => estate, WorldSize = 240f,
                Done = () => orders.ContainsKey("SCOUT"),
            });
            cfg.Steps.Add(new Wp15FtueStep
            {
                Goal = "Clear the rec ground", Instruction = "Attack the " + c.firm, Waiting = "Tap ATTACK, then a rival", Line = "Show them the door.", Result = "Rec ground cleared.",
                Enter = () => { HealCrew(); rec = PointOrStreet(CityPointIds.A6_CornerRecGround, 30f); fight = new Skirmish(c, c.rivals, "rec ground", At(rec)); fight.Spawn(); },
                Exit = () => fight?.Clear(), CameraFocus = CrewSpot, Follow = CrewBusy, OnHint = () => Reselect(sel),
                WorldTarget = () => fight?.Centre() ?? rec, WorldSize = 260f, Done = () => fight != null && fight.Watch(),
            });
            return cfg;
        }

        // ── L9 East Docks: three entrances, then hold the yard ──
        static Wp15Ftue.Config C9(HooliganCampaign.Chapter c, AgentSelectionManager sel)
        {
            var cfg = CampCfg(c); Vector3[] gates = new Vector3[3]; Skirmish fight = null;
            Func<int> covered = () => { int n = 0; foreach (var g in gates) if (guardLog.Any(p => CityBusinessSystem.HorizontalDistance(p, g) < 16f)) n++; return n; };
            cfg.Steps.Add(new Wp15FtueStep
            {
                Goal = "Cover the entrances", Instruction = "Split the crew: GUARD each marked entrance", Waiting = "GUARD all three entrances", Line = "Three ways in. Cover them all.", Result = "All three covered. Let them come.",
                Enter = () =>
                {
                    var yard = PointOrStreet(CityPointIds.A7_CornerContainerYard, 30f) ?? Vector3.zero;
                    var real = NewCityHooligan.YardEntrances;   // the real fence gaps (A7)
                    for (int i = 0; i < 3; i++) gates[i] = i < real.Length ? (Point(real[i]) ?? Ring(yard, i, 3, 20f, 90f)) : Ring(yard, i, 3, 20f, 90f);
                    guardLog.Clear(); if (sel.SelectedAgents.Count == 0) sel.SelectAll(false);
                },
                OnHint = () => Reselect(sel),
                WorldTarget = () => { for (int i = 0; i < 3; i++) if (!guardLog.Any(p => CityBusinessSystem.HorizontalDistance(p, gates[i]) < 16f)) return gates[i]; return null; }, WorldSize = 240f,
                Done = () => covered() >= 3,
            });
            cfg.Steps.Add(new Wp15FtueStep
            {
                Goal = "Hold the yard", Instruction = "Beat the " + c.firm + " at every entrance", Waiting = "Hold the yard", Line = "They come from all three sides.", Result = "Yard held.",
                Enter = () => { HealCrew(); fight = new Skirmish(c, c.rivals, "yard", i => Ring(gates[i % 3], i, 6, 2f)); fight.Spawn(); },
                Exit = () => fight?.Clear(), CameraFocus = CrewSpot, Follow = CrewBusy, OnHint = () => Reselect(sel),
                WorldTarget = () => fight?.Centre(), WorldSize = 260f, Done = () => fight != null && fight.Watch(),
            });
            return cfg;
        }

        // ── L10 Old Town: win the Shambles yard, then settle the square (beat them or PAY) ──
        static Wp15Ftue.Config C10(HooliganCampaign.Chapter c, AgentSelectionManager sel)
        {
            var cfg = CampCfg(c); Vector3? yard = null, square = null; Skirmish a = null, b = null;
            cfg.Steps.Add(new Wp15FtueStep
            {
                Goal = "Win the Shambles yard", Instruction = "Attack the " + c.firm, Waiting = "Tap ATTACK, then a rival", Line = "The yard first.", Result = "Yard won. Now the square.",
                Enter = () => { HealCrew(); if (sel.SelectedAgents.Count == 0) sel.SelectAll(false); yard = PointOrStreet(CityPointIds.A8_CornerShambles, 30f); a = new Skirmish(c, c.rivals / 2, "Shambles", At(yard)); a.Spawn(); },
                Exit = () => a?.Clear(), CameraFocus = CrewSpot, Follow = CrewBusy, OnHint = () => Reselect(sel),
                WorldTarget = () => a?.Centre() ?? yard, WorldSize = 260f, Done = () => a != null && a.Watch(),
            });
            cfg.Steps.Add(new Wp15FtueStep
            {
                Goal = "Settle the square", Instruction = "Beat them, or tap PAY to settle", Waiting = "Beat them or tap PAY", Line = "Fight, or pay them off. Your call.", Result = "Square settled.",
                Enter = () => { orders.Remove("PAY"); HealCrew(); square = PointOrStreet(CityPointIds.A8_Square, 30f); b = new Skirmish(c, c.rivals - c.rivals / 2, "square", At(square)); b.Spawn(); },
                Exit = () => b?.Clear(), CameraFocus = CrewSpot, Follow = CrewBusy, OnHint = () => Reselect(sel),
                WorldTarget = () => b?.Centre() ?? square, WorldSize = 260f, Done = () => b != null && (orders.ContainsKey("PAY") || b.Watch()),
            });
            return cfg;
        }

        // ── L11 Seafront: hit the arcade, then run for the extraction with the Prom Mob on your heels ──
        static Wp15Ftue.Config C11(HooliganCampaign.Chapter c, AgentSelectionManager sel)
        {
            var cfg = CampCfg(c); Vector3? arcade = null, exit = null; Skirmish chase = null;
            LineRenderer line = null; int samples = 0, onRoute = 0; float nextSample = 0f; CityPoint route = null;
            Func<Vector3, bool> nearRoute = p =>
            {
                if (!route) return false;
                for (int k = 0; k <= 20; k++) if (CityBusinessSystem.HorizontalDistance(p, route.RoutePosition(k / 20f)) < 7f) return true;
                return false;
            };
            cfg.Steps.Add(new Wp15FtueStep
            {
                Goal = "Hit the arcade", Instruction = "Move the crew to the arcade", Waiting = "Tap the arcade street", Line = "In and out. Be quick.", Result = "Arcade hit. They're on to you.",
                Enter = () => { if (sel.SelectedAgents.Count == 0) sel.SelectAll(false); arcade = PointOrStreet(CityPointIds.A5_CornerArcade, 30f); },
                Follow = CrewBusy, OnHint = () => Reselect(sel), WorldTarget = () => arcade, WorldSize = 240f,
                Done = () => arcade.HasValue && Crew(arcade.Value, 12f),
            });
            cfg.Steps.Add(new Wp15FtueStep
            {
                Goal = "Run for the extraction", Instruction = "Follow the path to the exit, stay ahead", Waiting = "Get to the exit", Line = "Don't stop. Don't fight.", Result = "Clean getaway.",
                Enter = () =>
                {
                    HealCrew(); exit = PointOrStreet(NewCityHooligan.ExtractionPoint ?? CityPointIds.A5_Extraction, 40f);
                    chase = new Skirmish(c, c.rivals, "chasers", Entry) { Chase = true }; chase.Spawn();
                    samples = onRoute = 0; route = CityPointRegistry.Get(NewCityHooligan.RunRoute ?? CityPointIds.A5_RouteRun);
                    if (route && route.Spline != null)
                    {
                        var go = new GameObject("L11RunPath"); line = go.AddComponent<LineRenderer>();
                        line.positionCount = 21; line.widthMultiplier = .7f; line.alignment = LineAlignment.TransformZ; line.numCapVertices = 4;
                        line.material = new Material(Shader.Find("Sprites/Default")); line.startColor = line.endColor = new Color(1f, .85f, .2f, .85f);
                        for (int k = 0; k <= 20; k++) line.SetPosition(k, route.RoutePosition(k / 20f) + Vector3.up * .15f);
                        go.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
                    }
                },
                Exit = () => { chase?.Clear(); if (line) UnityEngine.Object.Destroy(line.gameObject); },
                CameraFocus = CrewSpot, Follow = CrewBusy, OnHint = () => Reselect(sel), WorldTarget = () => exit, WorldSize = 260f,
                Done = () =>
                {
                    if (Time.unscaledTime >= nextSample && BattleManager.instance)
                    {
                        nextSample = Time.unscaledTime + 1f;
                        var a = BattleManager.instance.PlayerAgents.FirstOrDefault(x => x && x.IsAlive);
                        if (a) { samples++; if (nearRoute(a.transform.position)) onRoute++; }
                    }
                    bool done = exit.HasValue && Crew(exit.Value, 10f);
                    if (done && samples >= 5 && onRoute >= samples * .7f) { EconomyService.Grant(Currency.Cash, 300, "campaign_l11_route"); Wp15Toast.Show("Clean run: +300"); }
                    return done;
                },
            });
            return cfg;
        }

        // ── L12 home finale: every firm raids the HQ ──
        static Wp15Ftue.Config C12(HooliganCampaign.Chapter c, AgentSelectionManager sel)
        {
            var cfg = CampCfg(c); Skirmish fight = null;
            cfg.GrantRewards += () => { Wp15Toast.Show(StoryLines.Outro(PlayerProgression.Mode.Hooligan, 12)); };
            cfg.Steps.Add(new Wp15FtueStep
            {
                Goal = "Hold the HQ", Instruction = "Beat every firm at the gates", Waiting = "Hold the HQ", Line = "All four firms at once.", Result = "HQ held.",
                Enter = () =>
                {
                    HealCrew(); if (sel.SelectedAgents.Count == 0) sel.SelectAll(false);
                    var home = CityGameplay.Instance ? CityGameplay.Instance.Home : Vector3.zero;
                    fight = new Skirmish(c, c.rivals, "siege", Entry); fight.Spawn();
                },
                Exit = () => fight?.Clear(), CameraFocus = CrewSpot, Follow = CrewBusy, OnHint = () => Reselect(sel),
                WorldTarget = () => fight?.Centre(), WorldSize = 280f, Done = () => fight != null && fight.Watch(),
            });
            return cfg;
        }
    }
}
