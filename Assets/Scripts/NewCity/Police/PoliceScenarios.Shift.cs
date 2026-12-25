using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.AI;

namespace HooliganManager.NewCity.Police
{
    /// <summary>
    /// 22 Dec, M3 checklist 2.4 "Normal city shift": calm start, then rising calls. Each call has a countdown; when it runs out
    /// the call ESCALATES one step (argument -> fight -> brawl, runner -> gets away, vandal -> gang, gathering -> firm). Shift goals
    /// sit in the objective list, the end is the debrief with grade A-D plus a shift scorecard. Runs in any area (calls come from the
    /// area's pubs, shops and corners); the same director drives the campaign shifts (5, 6) and the endless shift.
    /// </summary>
    public static partial class PoliceScenarios
    {
        sealed class ShiftCall
        {
            public string Kind; public int Stage; public float Raised, Deadline; public Vector3 At; public CrowdGroup Group; public CrowdPerson Runner;
            public PoliceOperation.Marker Marker; public bool Resolved, Lost; public string Place; public float EndedAt; public bool Walking, Cleaned;
        }

        static void CityShift(PoliceOperation op, CityArea area, Transform root, List<PoliceVanUnit> vans, PoliceCampaign.Mission m)
        {
            var career = op.Career; float diff = m != null ? m.Difficulty : 1f + Mathf.Min(.6f, (career != null ? career.shiftsDone : 0) * .05f);
            op.Difficulty = diff;
            op.Title = m != null ? m.Title : "ENDLESS SHIFT";
            op.Card = (area.DisplayName ?? "CITY").ToUpperInvariant() + " · CITY SHIFT" + (m != null ? " · MISSION " + m.No : "");
            int minutes = m != null ? m.ShiftMinutes : 90;
            op.StartMinute = (m != null && m.Twist == PoliceCampaign.Twist.NightShift) || area.Id == CityAreaId.A3_CivicSquare ? 20 * 60 : 18 * 60;
            op.EndMinute = op.StartMinute + minutes; op.SecondsPerMinute = 8f;   // 90 game minutes = 12 real minutes (checklist: 10-15)

            // station bay, exit lane, force
            var bay = AreaPoint(area, CityPointType.PoliceBay, V(0, 0));
            var lanes = AreaPoints(area, CityPointType.SpawnLane).Where(p => (p - bay).sqrMagnitude > 20f * 20f).OrderBy(p => (p - bay).sqrMagnitude).ToList();
            var lane = lanes.Count > 0 ? lanes[0] : bay + D(60, 0);
            op.ExitLane = lane;
            int slot = 0;
            SpawnForce(op, root, vans, r =>
            {
                if (r.unit == UnitType.Riot) return null;   // riot units are for matchdays
                var at = Snap(bay + D(-6 + 5 * slot++, -3)); return (at, 0f);
            });
            if (!op.Vans.Any(v => v && !v.Riot)) { var v = PoliceVanUnit.Spawn("Van 1", false, Snap(bay + D(-12, 3)), 90, root); op.Vans.Add(v); }
            if (m != null && m.Twist == PoliceCampaign.Twist.FullCells && career != null) career.cellsUsed = Mathf.Max(career.cellsUsed, career.cells - 2);

            // shift goals (section 2.4)
            int goalCalls = m != null ? m.CallGoal : 5 + Mathf.Min(4, (career != null ? career.shiftsDone : 0) / 2), goalArrests = m != null ? m.ArrestGoal : 2;
            var oCalls = op.AddObjective($"Respond to {goalCalls} calls"); var oArrest = op.AddObjective($"Arrest {goalArrests} offenders");
            var oOrder = op.AddObjective("Keep public order above 80%"); var oNext = op.AddObjective("", false);
            var calls = new List<ShiftCall>(); int raised = 0, answered = 0, lost = 0;
            op.EvaluateAtEnd = o => o == oCalls ? answered >= goalCalls : o == oArrest ? op.Arrests >= goalArrests : o == oOrder ? op.PublicOrder >= 80f : o == oNext ? lost == 0 : o.Done;   // 25 Dec: the live line is the bonus "lose no call" at the end (it never counted: grade A was out of reach)

            var spots = ShiftSpots(area, bay);
            op.Radio("Control", m != null ? m.Brief : "Quiet start. Patrol your area. Calls will come.");

            IEnumerator Director()
            {
                while (op.Stage == PoliceOperation.Phase.Briefing) yield return null;
                float next = Time.time + 18f, regen = Time.time + 20f;
                while (!op.Finished)
                {
                    float progress = Mathf.Clamp01((op.Minute - op.StartMinute) / Mathf.Max(1f, minutes));
                    int open = calls.Count(c => !c.Resolved && !c.Lost);
                    if (Time.time >= next && open < 2 + Mathf.RoundToInt(progress * 2) && progress < .92f)
                    {
                        var c = Raise(op, root, calls, spots, progress, diff, m); if (c != null) raised++;
                        next = Time.time + Mathf.Lerp(32f, 14f, progress) / diff;
                    }
                    foreach (var c in calls.ToList())
                    {
                        if (c.Resolved || c.Lost) continue;
                        if (Handled(c)) { c.Resolved = true; c.EndedAt = Time.time; answered++; if (c.Marker != null) c.Marker.Done = true; op.Feed($"CALL HANDLED: {c.Kind} · {c.Place}", "icon_check"); op.Order(+2, "call handled"); }
                        else if (Time.time >= c.Deadline) { Escalate(op, root, c, ref lost); }
                    }
                    foreach (var done in calls) if ((done.Resolved || done.Lost) && !done.Cleaned) Cleanup(op, done);
                    if (open == 0 && Time.time >= regen) { regen = Time.time + 20f; op.Order(+1, "quiet street"); }
                    // goal text with live numbers, and the most urgent call with its countdown (no 3D text: this is the screen list)
                    oCalls.Text = $"Respond to {goalCalls} calls  ({answered}/{goalCalls})"; oCalls.Done = answered >= goalCalls;
                    oArrest.Text = $"Arrest {goalArrests} offenders  ({op.Arrests}/{goalArrests})"; oArrest.Done = op.Arrests >= goalArrests;
                    oOrder.Text = $"Keep public order above 80%  ({op.PublicOrder:0}%)"; oOrder.Failed = op.PublicOrder < 80f && progress > .5f;
                    var urgent = calls.Where(c => !c.Resolved && !c.Lost).OrderBy(c => c.Deadline).FirstOrDefault();
                    oNext.Text = urgent == null ? "No open calls" : $"NEXT: {urgent.Kind} · {urgent.Place} · {Mathf.Max(0, Mathf.CeilToInt(urgent.Deadline - Time.time))} s" + (urgent.Stage > 0 ? " (escalated)" : "");
                    yield return new WaitForSeconds(.5f);
                }
            }
            op.StartCoroutine(Director());

            op.DebriefExtra += d =>
            {
                oNext.Text = lost == 0 ? "Lose no call" : $"Lose no call  ({lost} lost)";
                int unanswered = calls.Count(c => !c.Resolved);
                d.Add($"SHIFT  calls {answered}/{raised} handled · {lost} escalated beyond control · {unanswered} still open at the end");
                d.Add($"SHIFT  goals: calls {answered}/{goalCalls} · arrests {op.Arrests}/{goalArrests} · order {op.PublicOrder:0}% (target 80%)");
                d.Add($"SHIFT  talked down {op.Calms} · fights stopped {op.FightsStopped}/{op.FightsStarted} · booked {op.Booked} · bailed {op.Bailed} · injuries {op.Injuries}");
                if (career != null && !op.Failed) { int score = answered * 100 + op.Arrests * 50 + Mathf.RoundToInt(op.PublicOrder); if (score > career.bestShiftScore) { career.bestShiftScore = score; d.Add($"SHIFT  new best score {score}"); } }
            };
        }

        // ------------------------------------------------------------------ calls

        static ShiftCall Raise(PoliceOperation op, Transform root, List<ShiftCall> calls, List<(Vector3 at, string name)> spots, float progress, float diff, PoliceCampaign.Mission m)
        {
            if (spots.Count == 0) return null;
            var spot = spots[SimRandom.Range(0, spots.Count)];
            // do not stack two calls on the same place
            if (calls.Any(c => !c.Resolved && !c.Lost && (c.At - spot.at).sqrMagnitude < 15f * 15f)) return null;
            float roll = SimRandom.Value * (1f + progress);
            string kind = roll < .45f ? "ARGUMENT" : roll < .8f ? "SHOPLIFTER" : roll < 1.2f ? "VANDALISM" : "FIRM GATHERING";
            if (m != null && m.Twist == PoliceCampaign.Twist.ExtraFirm && progress > .3f && !calls.Any(c => c.Kind == "FIRM GATHERING")) kind = "FIRM GATHERING";
            var c0 = new ShiftCall { Kind = kind, Raised = Time.time, Place = spot.name.ToUpperInvariant(), At = Street(spot.at) };
            c0.Deadline = Time.time + (kind == "SHOPLIFTER" ? 40f : kind == "FIRM GATHERING" ? 80f : 60f) / diff;
            switch (kind)
            {
                case "ARGUMENT":
                    c0.Group = SpawnGroup(op, root, "ARGUMENT", GroupSide.Home, 3, c0.At, .5f, null, .12f);
                    op.Radio("Control", $"Argument outside {spot.name}."); break;
                case "SHOPLIFTER":
                    c0.Group = SpawnGroup(op, root, "SHOPLIFTER", GroupSide.Home, 1, c0.At, .9f);
                    c0.Runner = c0.Group.Members[0]; c0.Runner.ForcedMood = (int)PersonMood.Violent; c0.Runner.Current = CrowdPerson.State.Fleeing; c0.Runner.Nickname = "shoplifter";
                    var away = PoliceOpenGround.Run(c0.At, FleePoint(c0.At, spots) - c0.At, 60f);   // 25 Dec: on the open street, in view
                    c0.Runner.Body.Sprint(away);
                    op.Radio("Control", $"Shoplifter running from {spot.name}."); break;
                case "VANDALISM":
                    c0.Group = SpawnGroup(op, root, "VANDALS", GroupSide.Home, 1, c0.At, .7f, null, .2f);
                    c0.Group.Members[0].ForcedMood = (int)PersonMood.Violent;
                    op.Radio("Control", $"Criminal damage at {spot.name}."); break;
                default:
                    c0.Group = SpawnGroup(op, root, "LADS AT " + spot.name.ToUpperInvariant(), GroupSide.Firm, Turnout(op, "Riverside", 5), c0.At, .4f, "Ringleader (wanted)", .2f);
                    if (c0.Group.Ringleader) c0.Group.Ringleader.Spotted = true;
                    op.Radio("Bronze", $"Wanted man with a group at {spot.name}. Lift him before it grows."); break;
            }
            AttachMarker(op, c0);
            op.Feed($"CALL: {kind} · {c0.Place}", "icon_alert", c0.At);
            var cc = c0; op.Urgent($"{kind} · {c0.Place}", () => cc.Runner ? cc.Runner.Position : cc.Group ? cc.Group.Centre : cc.At, () => !cc.Resolved && !cc.Lost, 4 + cc.Stage);
            calls.Add(c0); return c0;
        }

        static void AttachMarker(PoliceOperation op, ShiftCall c)
        {
            if (c.Marker != null) c.Marker.Done = true;
            var g = c.Group; var follow = c.Runner ? c.Runner.transform : g && g.Members.Count > 0 && g.Members[0] ? g.Members[0].transform : null;
            Action<PoliceTeam> send;
            if (c.Kind == "ARGUMENT" && c.Stage == 0) send = t => { var p = g.Members.Where(x => x && x.Free).OrderByDescending(x => x.Temper).FirstOrDefault(); if (!p) return;
                // 25 Dec: the whole team goes; one of them does the talking, the others stand by
                var from = t.Centre; if (Vector3.Distance(from, c.At) > 12f) op.Issue(t, TeamTask.Move, c.At + (from - c.At).normalized * 6f, null, null);
                op.StartCoroutine(PoliceActions.Talk(op, t, p)); };
            else if (c.Kind == "SHOPLIFTER" || c.Kind == "VANDALISM") send = t => { var p = g.Members.FirstOrDefault(x => x && x.Arrestable); if (p) op.StartCoroutine(PoliceActions.Arrest(op, t, p, false)); };
            else send = t => op.Issue(t, c.Stage > 0 || c.Kind != "FIRM GATHERING" ? TeamTask.Intervene : TeamTask.Intervene, c.At, g, null);
            string label = c.Stage == 0 ? c.Kind : c.Kind == "ARGUMENT" ? "FIGHT" : c.Kind == "FIRM GATHERING" ? "FIRM" : "BRAWL";
            c.Marker = op.AddMarker(follow, c.Stage == 0 && c.Kind == "ARGUMENT" ? "icon_people" : "icon_alert", label, c.At, send,
                () => op.NearestFreeTeam(follow ? follow.position : c.At, t => c.Kind == "SHOPLIFTER" ? t.Unit == UnitType.Dog : t.Unit != UnitType.Mounted && t.Unit != UnitType.Dog)   // 25 Dec: dogs for runners, patrols for the rest (one dog team did the whole shift)
                      ?? op.NearestFreeTeam(follow ? follow.position : c.At, t => t.Unit != UnitType.Mounted));
        }

        /// <summary>22 Dec: a finished call's people walk away after 20 s and the group is destroyed once nobody of it is in custody or near a police team
        /// (a 12-minute shift must not accumulate groups). Never pops anyone out in front of the player: 60 s after the call ended it only needs distance from teams.</summary>
        static void Cleanup(PoliceOperation op, ShiftCall c)
        {
            var g = c.Group; if (!g) { c.Cleaned = true; return; }
            float since = Time.time - c.EndedAt;
            if (since < 20f) return;
            if (g.Members.Any(m => m && m.Current >= CrowdPerson.State.Cuffed && m.Current < CrowdPerson.State.Booked)) return;   // still in the arrest / van chain
            if (!c.Walking && !g.Dispersed)
            {
                c.Walking = true;
                var away = Snap(g.Centre + (g.Centre - (op.Teams.FirstOrDefault(t => t) ? op.Teams.First(t => t).Centre : g.Centre + D(1, 0))).normalized * 60f);
                g.Disperse(away);
            }
            bool seen = g.Members.Any(m => m && m.isActiveAndEnabled && op.Teams.Any(t => t && (t.Centre - m.Position).sqrMagnitude < 30f * 30f));
            if (seen && since < 90f) return;
            if (seen) return;   // never remove people the commander can see
            foreach (var m in g.Members) if (m && m.Current != CrowdPerson.State.Booked) { m.Current = CrowdPerson.State.Gone; m.gameObject.SetActive(false); }
            PoliceOperation.Groups.Remove(g); UnityEngine.Object.Destroy(g.gameObject);
            c.Cleaned = true;
        }

        /// <summary>22 Dec: a flee target the runner can really reach on foot: one of the area's authored call spots (pavement points) at least 40 m away whose NavMesh path from the runner
        /// is complete; the old random 60 m offset could land in a courtyard pocket or against a wall.</summary>
        static Vector3 FleePoint(Vector3 from, List<(Vector3 at, string name)> spots)
        {
            var path = new NavMeshPath();
            var far = spots.Where(s => (s.at - from).sqrMagnitude > 40f * 40f && (s.at - from).sqrMagnitude < 140f * 140f).OrderBy(s => SimRandom.Value).Take(4).ToList();
            foreach (var s in far)
                if (NavMesh.CalculatePath(from, s.at, NavMesh.AllAreas, path) && path.status == NavMeshPathStatus.PathComplete) return s.at;
            return from + D(0, 0) + (spots.Count > 0 ? (spots[0].at - from) * .3f : V(20, 20));   // nothing valid: a short hop towards a call spot (still snapped by the caller)
        }

        static bool Handled(ShiftCall c)
        {
            var g = c.Group; if (!g) return true;
            if (g.LiveCount == 0) return true;
            if (c.Runner) return !c.Runner.Arrestable;
            return g.Anger < .25f && g.Members.All(x => !x || !x.Free || x.Mood != PersonMood.Violent);
        }

        /// <summary>The countdown ran out: the call gets worse (and its countdown restarts), or at the last stage it is lost.</summary>
        static void Escalate(PoliceOperation op, Transform root, ShiftCall c, ref int lost)
        {
            var g = c.Group; c.Stage++;
            switch (c.Kind)
            {
                case "ARGUMENT" when c.Stage == 1:
                    foreach (var m in g.Members) if (m) m.ForcedMood = (int)PersonMood.Violent;
                    if (g.Members.Count >= 2) { op.Fights.Add((g.Members[0], g.Members[1], Time.time)); op.FightsStarted++; }
                    g.Anger = Mathf.Max(g.Anger, .8f); op.Order(-8, "argument became a fight");
                    op.Feed($"ESCALATED: argument is now a FIGHT · {c.Place}", "icon_alert", c.At); op.Radio("Control", "It's kicked off. Fight outside " + c.Place.ToLowerInvariant() + "."); break;
                case "VANDALISM" when c.Stage == 1:
                    g.Anger = 1f; op.Order(-6, "vandalism spreading");
                    op.Feed($"ESCALATED: more join the damage · {c.Place}", "icon_alert", c.At); break;
                case "FIRM GATHERING" when c.Stage == 1:
                    g.Anger = Mathf.Min(1f, g.Anger + .3f); op.Order(-6, "firm gathering growing");
                    foreach (var m in g.Members) if (m) m.Body.SetBoolOnce("Chanting", true);
                    op.Feed($"ESCALATED: the firm is growing · {c.Place}", "icon_alert", c.At); break;
                default:
                    c.Lost = true; c.EndedAt = Time.time; lost++; g.Anger = Mathf.Max(g.Anger, .6f);
                    op.Order(c.Kind == "SHOPLIFTER" ? -5 : -10, "call lost: " + c.Kind);
                    op.Feed($"CALL LOST: {c.Kind} · {c.Place}", "icon_cross", c.At); op.Radio("Control", "We've lost that one. Nobody there in time.");
                    if (c.Marker != null) c.Marker.Done = true;
                    if (c.Runner && c.Runner.Arrestable) { c.Runner.Current = CrowdPerson.State.Gone; c.Runner.gameObject.SetActive(false); }   // the shoplifter got clean away
                    return;
            }
            c.Deadline = Time.time + 45f / Mathf.Max(1f, op.Difficulty);
            AttachMarker(op, c);
        }

        /// <summary>Tutorial step 3: one stationary offender about 22 m from the first team (a call the player answers by tapping him).</summary>
        public static CrowdPerson TutorialOffender(PoliceOperation op, Transform root)
        {
            var team = op.Teams.FirstOrDefault(t => t) ; var from = team ? team.Centre : V(0, 0);
            var at = Street(from + D(0, 22));
            var g = SpawnGroup(op, root, "TROUBLEMAKER", GroupSide.Home, 1, at, .85f, null, .1f);
            var p = g.Members[0]; p.ForcedMood = (int)PersonMood.Violent; p.Nickname = "troublemaker";
            op.Radio("Control", "Man causing trouble ahead of you, Alpha. Tap him.");
            op.Feed("CALL: man causing trouble", "icon_alert", at);
            op.AddMarker(p.transform, "icon_alert", "TROUBLE", default, t => op.StartCoroutine(PoliceActions.Arrest(op, t, p, false)));
            op.Urgent("TROUBLEMAKER", () => p ? p.Position : at, () => p && p.Arrestable, 9);
            return p;
        }

        // ------------------------------------------------------------------ places

        static IEnumerable<CityPoint> InArea(CityArea area, params CityPointType[] types) =>
            CityPointRegistry.All.Where(p => p && types.Contains(p.Type) && p.Area == area);
        static Vector3 AreaPoint(CityArea area, CityPointType t, Vector3 fallback) { var p = InArea(area, t).FirstOrDefault(); return p ? p.Position : fallback; }
        static List<Vector3> AreaPoints(CityArea area, CityPointType t) => InArea(area, t).Select(p => p.Position).ToList();

        /// <summary>Where calls happen: the area's pubs, shops and corners at least 25 m from the station bay, on the NavMesh.</summary>
        static List<(Vector3 at, string name)> ShiftSpots(CityArea area, Vector3 bay)
        {
            var list = InArea(area, CityPointType.Pub, CityPointType.Shop, CityPointType.Corner, CityPointType.Gate, CityPointType.Square, CityPointType.TaxiRank, CityPointType.BusStop)
                .Where(p => (p.Position - bay).sqrMagnitude > 25f * 25f)
                .Select(p => (Snap(p.Position + D(0, -3)), p.DisplayName)).ToList();
            return list;
        }

        /// <summary>Scorecard lines (sections 2.4 and 2.5): incidents prevented, arrests, injuries, barriers held.</summary>
        static void Scorecard(PoliceOperation op, List<string> d, int breaches)
        {
            int formed = PoliceOperation.Lines.Count(l => l && l.Formed);
            d.Add($"SCORECARD  incidents prevented {op.FightsStopped + op.Calms} · arrests {op.Arrests} · booked {op.Booked} · injuries {op.Injuries}");
            d.Add($"SCORECARD  barrier lines formed {formed} · breached {breaches} · barriers held {Mathf.Max(0, formed - breaches)} · grade {op.Grade}");
        }
    }
}
