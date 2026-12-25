using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Ids = HooliganManager.NewCity.CityPointIds;

namespace HooliganManager.NewCity.Police
{
    /// <summary>
    /// 23 Dec developer feedback: "Police is too much for a new player. Basic tasks first, then slowly more."
    /// A new Police career starts on seven short levels, each with ONE objective, ONE new thing and one story line at each end:
    /// L1 MOVE a team to a shopkeeper, L2 INTERVENE in an argument, L3 ARREST a shoplifter (the van comes by itself),
    /// L4 two teams SEPARATE two small groups, L5 PATROL and GUARD, L6 (A2 matchday) DISPERSE and SUPPORT, L7 the Town Hall protest with every team and ESCORT.
    /// After L7 the normal campaign (dispatch, budget, cells) takes over. Locked orders are refused (<see cref="PoliceOperation.TaskLocked"/>),
    /// and a lesson only runs its own incidents, so nothing else (dispatches, budget pressure, extra incidents) happens early.
    /// A career from before the lessons plays them first; its missions, money and rank stay as they are.
    /// Progress lives in <c>PoliceCareer.lesson</c> (levels finished); <see cref="Complete"/> / <see cref="Completed"/> are the only places that touch it.
    /// </summary>
    public static class PoliceLessons
    {
        public const int First = 101, Last = 107;   // Mission.No of the lessons (the campaign missions are 1..8)

        /// <summary>Playtests: true = lessons on, false = off; null = automatic (on for the real save, off on an isolated editor save so the A1-A4 scenario tests stay intact).</summary>
        public static bool? Force;
        /// <summary>True while a Settings replay (ReplayAsPractice) is the pick, so the stale-lesson guard in Setup lets it run.</summary>
        public static bool Replaying;
        public static bool Enabled
        {
            get
            {
                if (Force.HasValue) return Force.Value;
                if (!string.IsNullOrEmpty(PoliceSave.OverridePath)) return false;   // every automated check uses an isolated police save: it keeps the A1-A4 scenarios
#if UNITY_EDITOR
                return string.IsNullOrEmpty(SaveDataInLocal.EditorSaveOverride);
#else
                return true;
#endif
            }
        }

        public static readonly PoliceCampaign.Mission[] All =
        {
            M(1, "FIRST DAY ON THE BEAT", CityAreaId.A1_MarketStreet, "One team on the street. Select it and MOVE it to the shopkeeper."),
            M(2, "A WORD ON THE CORNER", CityAreaId.A1_MarketStreet, "Two locals are arguing. INTERVENE and calm them."),
            M(3, "CAUGHT RED-HANDED", CityAreaId.A1_MarketStreet, "A shoplifter runs from the shop. ARREST him; the van comes by itself."),
            M(4, "KEEP THEM APART", CityAreaId.A1_MarketStreet, "Two small groups square up. Use both teams and SEPARATE them."),
            M(5, "EYES ON THE STREET", CityAreaId.A1_MarketStreet, "PATROL the street, then GUARD the Crown."),
            M(6, "MATCHDAY MORNING", CityAreaId.A2_StadiumQuarter, "At the stadium: DISPERSE a restless group and SUPPORT a team."),
            M(7, "TOWN HALL PROTEST", CityAreaId.A3_CivicSquare, "Every team, and ESCORT. Keep the march and the counter-protest apart."),
        };
        static PoliceCampaign.Mission M(int n, string title, CityAreaId area, string brief) =>
            new PoliceCampaign.Mission { No = First + n - 1, Lesson = n, Title = title, Area = area, Kind = PoliceCampaign.Kind.Story, Brief = brief, ShiftMinutes = 40 };

        /// <summary>24 Dec: the later lessons L8-L10 (missions 108-110) in the new areas, played after the seven basic lessons. They are offered only while their area is streamed (<see cref="CityWorldLayout.LiveLaterAreas"/>), so nothing reaches a build before the area is live.</summary>
        public static readonly PoliceCampaign.Mission[] Later =
        {
            M(8, "CONTAINER YARD FIGHT", CityAreaId.A7_EastDocks, "A fight in the container yard has three entrances. BLOCK two with vans or barriers, then DISPERSE the fight through the third."),
            M(9, "CHURCH SQUARE TO THE STATION", CityAreaId.A8_OldTown, "ESCORT the away fans from the church square through the narrow lanes. Hold the market cross with the mounted unit."),
            M(10, "HOLD THE PROMENADE", CityAreaId.A5_Seafront, "Two firms come from the arcades and the beach. KETTLE them with lines and vans, then ARREST the ringleaders."),
        };
        public const int LaterLast = 110;
        /// <summary>The later lesson the career plays next (ladder finished, area live), or null.</summary>
        public static PoliceCampaign.Mission NextLater(PoliceCareer c)
        {
            if (!Enabled || c == null || c.lesson < 7 || c.lesson >= 10) return null;
            var m = Later[c.lesson - 7];
            return CityWorldLayout.Streamed(m.Area) ? m : null;
        }
        /// <summary>A lesson that is passed only by doing it (the clock or a lost target means retry): L1-L6 and L8-L10; L7 keeps its scenario end.</summary>
        public static bool MustBePassed(int missionNo) => missionNo >= First && missionNo < First + 6 || missionNo >= First + 7;

        /// <summary>True while the career is still on the lesson ladder.</summary>
        public static bool Active(PoliceCareer c) =>
            Enabled && c != null && c.lesson < 7;   // 25 Dec: an old career that never did the lessons gets them too (its missions, money and rank stay); Skip tutorial ends them at once

        public static int Completed(PoliceCareer c) => c == null ? 0 : c.lesson;
        public static void Complete(PoliceCareer c, int level)
        {
            if (c == null || level <= c.lesson) return;
            c.lesson = Mathf.Clamp(level, 0, 10); if (c.lesson >= 7) c.tutorialDone = true;   // the campaign never teaches the basics a second time
            try { for (int i = 0; i < 8 && PlayerProgression.Level(PlayerProgression.Mode.Police) <= c.lesson && PlayerProgression.CompleteLevel(PlayerProgression.Mode.Police); i++) { } }   // mirror into the shared progression (unlock events for the UI)
            catch (Exception e) { Debug.LogException(e); }
        }
        /// <summary>Playtests / dev: skip the ladder.</summary>
        public static void UnlockAll(PoliceCareer c) { if (c != null) c.lesson = 7; }

        /// <summary>The lesson the next operation plays, or null when the ladder is over (or off).</summary>
        public static PoliceCampaign.Mission Next(PoliceCareer c) => Active(c) ? All[Mathf.Clamp(c.lesson, 0, 6)] : null;
        public static PoliceCampaign.Mission ByNo(int no) => All.FirstOrDefault(m => m.No == no) ?? Later.FirstOrDefault(m => m.No == no);

        /// <summary>Settings > Replay basics (Police): plays lesson 1 again as practice. Changes no progress (Complete never lowers a level, nothing re-locks); no-op while an operation is running. Returns true when the lesson started.</summary>
        public static bool ReplayAsPractice()
        {
            var op = PoliceMode.Op;
            if (op && !op.Finished) return false;
            var m = ByNo(First); if (m == null) return false;
            PoliceCampaign.Current = m; Replaying = true;
            PoliceMode.RunPicked(m.Area);
            return true;
        }

        /// <summary>The orders a level has taught so far (null = all).</summary>
        static string Feature(TeamTask t)
        {
            switch (t)
            {
                case TeamTask.Move: return PlayerProgression.F.PoliceMove;
                case TeamTask.Intervene: return PlayerProgression.F.PoliceIntervene;
                case TeamTask.Arrest: return PlayerProgression.F.PoliceArrest;
                case TeamTask.Separate: case TeamTask.Retreat: return PlayerProgression.F.PoliceSeparate;
                case TeamTask.Patrol: case TeamTask.Guard: case TeamTask.Block: return PlayerProgression.F.PolicePatrol;
                case TeamTask.Disperse: case TeamTask.Support: return PlayerProgression.F.PoliceDisperse;
                case TeamTask.Escort: return PlayerProgression.F.PoliceEscort;
            }
            return PlayerProgression.F.PoliceMove;
        }

        /// <summary>The orders level <paramref name="level"/> has taught so far, from the shared level table in PlayerProgression (null = all).</summary>
        public static HashSet<TeamTask> Allowed(int level)
        {
            if (level >= 7) return null;
            var s = new HashSet<TeamTask>();
            foreach (TeamTask t in Enum.GetValues(typeof(TeamTask))) if (PlayerProgression.UnlockLevel(Feature(t)) <= level) s.Add(t);
            return s;
        }
    }

    public static partial class PoliceScenarios
    {
        /// <summary>Builds the lesson of <paramref name="mission"/> (Mission.Lesson 1-7). L7 is the full Town Hall protest.</summary>
        static void Lesson(PoliceOperation op, CityArea area, Transform root, List<PoliceVanUnit> vans, PoliceCampaign.Mission mission)
        {
            int level = mission.Lesson; curLevel = level; stage = null;
            op.Allowed = PoliceLessons.Allowed(level);
            if (level >= 8) { LaterLesson(op, area, root, vans, mission); return; }
            if (level == 7)
            {
                TownHallProtest(op, root, vans);
                op.Title = "TOWN HALL PROTEST";
                op.StartCoroutine(Say(op, 2f, "Control", ""));
                op.DebriefExtra += d => d.Add("STORY  Handled the Town Hall. The full force is yours now: dispatches, budget and cells come next.");
                return;
            }
            op.SkipBriefing = true;
            op.Title = mission.Title; op.Card = "LESSON " + level + " OF 7 · " + (area.Id == CityAreaId.A2_StadiumQuarter ? "STADIUM QUARTER" : "MARKET STREET");
            op.StartMinute = 12 * 60; op.EndMinute = 12 * 60 + 600; op.SecondsPerMinute = 4f;   // no time-out: a lesson ends only when its objective is done (so the clock can never grant it)
            op.ExitLane = area.Id == CityAreaId.A2_StadiumQuarter ? P(Ids.A2_GateMain, 0, 0) : P(Ids.A1_LaneSouth, 70, -95);
            string[] letters = level <= 3 ? new[] { "A" } : level == 4 ? new[] { "A", "B" } : new[] { "A", "B", "C" };
            var bay = area.Id == CityAreaId.A2_StadiumQuarter ? P(Ids.A2_GateMain, 0, -10) : P(Ids.A1_PoliceBay, -20, 4.6f);
            SpawnForce(op, root, vans, r => !letters.Contains(r.letter) ? ((Vector3, float)?)null : (Snap(bay + D(r.letter == "A" ? -4 : r.letter == "B" ? 4 : 0, r.letter == "C" ? -7 : -3)), 0f));
            if (op.Vans.Count == 0) { var v = PoliceVanUnit.Spawn("Van 1", false, Snap(bay + D(-10, 0)), 90, root); op.Vans.Add(v); }
            var obj = op.AddObjective(mission.Brief);
            switch (level)
            {
                case 1: Lesson1(op, root, obj); break;
                case 2: Lesson2(op, root, obj); break;
                case 3: Lesson3(op, root, obj); break;
                case 4: Lesson4(op, root, obj); break;
                case 5: Lesson5(op, root, obj); break;
                default: Lesson6(op, root, obj); break;
            }
        }

        /// <summary>25 Dec: who and what the lesson on the street is about (the step by step guide points at them).</summary>
        public sealed class LessonStage { public CrowdGroup A, B; public CrowdPerson Man; public Vector3 At; public Vector3[] Places = new Vector3[0]; public Func<bool> Delivered; }
        static LessonStage stage; public static LessonStage Stage => stage;
        static int curLevel;   // the lesson being built (its story lines come from StoryLines, the one global table)
        static IEnumerator Say(PoliceOperation op, float after, string who, string line)
        {
            var sl = curLevel > 0 ? StoryFor(curLevel) : default;   // 24 Dec: the intro is the table's; the how-to instruction is the toast hint
            if (!string.IsNullOrEmpty(sl.intro)) { who = string.IsNullOrEmpty(sl.speaker) ? who : sl.speaker; line = sl.intro; }
            yield return new WaitForSeconds(after); if (HooliganManager.UIKit.Wp15.Wp15Ftue.Running && curLevel == 1) yield break;   // level 1 opens with the same line on the story card
            if (op && !op.Finished) op.Radio(who, line, sl.portrait);
        }

        /// <summary>Waits for <paramref name="done"/>, says the closing line, then ends the shift as a success (the ONLY place a lesson is passed: a clock that runs out counts as a retry).
        /// Soft-lock guards: after 20 s without an order the hint is said again (radio + toast); if <paramref name="lost"/> turns true (target gone) the lesson ends as a retry.</summary>
        static IEnumerator Watch(PoliceOperation op, PoliceOperation.Objective obj, Func<bool> done, string endWho, string endLine, string story, string hint = null, Func<bool> lost = null)
        {
            float lastOrder = Time.time - 14f, lastHint = Time.time - 14f;   // the how-to hint shows after 6 s without an order, then every 20 s
            var sl = StoryFor(Mathf.Clamp(op.MissionNo - PoliceLessons.First + 1, 1, 10));
            if (!string.IsNullOrEmpty(sl.outro)) { endWho = string.IsNullOrEmpty(sl.speaker) ? endWho : sl.speaker; endLine = sl.outro; }
            Action<PoliceTeam, TeamTask> onOrder = (t, k) => lastOrder = Time.time;
            op.OnOrder += onOrder;
            while (op && !op.Finished && !done())
            {
                if (lost != null && lost()) { op.OnOrder -= onOrder; op.Radio("Control", "We lost him. Reset and try that one again."); yield return new WaitForSeconds(3f); if (op && !op.Finished) op.Finish(true); yield break; }
                if (HooliganManager.UIKit.Wp15.Wp15Ftue.Running) lastHint = Time.time;   // the guide is on screen: one voice at a time
                if (hint != null && Time.time - Mathf.Max(lastOrder, lastHint) > 20f) { lastHint = Time.time; op.Radio("Control", hint); op.Toast(hint); }
                yield return new WaitForSeconds(.4f);
            }
            if (op) op.OnOrder -= onOrder;
            if (!op || op.Finished) yield break;
            op.LessonPassed = true; obj.Done = true; op.Radio(endWho, endLine, sl.portrait); op.Feed("LESSON COMPLETE", "icon_check");
            op.DebriefExtra += d => d.Add("STORY  " + (string.IsNullOrEmpty(sl.outro) ? story : sl.outro));
            yield return new WaitForSeconds(4f);
            if (op && !op.Finished) op.Finish(false);
        }

        static void Lesson1(PoliceOperation op, Transform root, PoliceOperation.Objective obj)
        {
            var at = Street(P(Ids.A1_ShopPatels, -49, 8.5f) + D(0, -3));
            var g = SpawnGroup(op, root, "SHOPKEEPER", GroupSide.Protest /* his own clothes, not the green of the fans */, 1, at, 0f); stage = new LessonStage { A = g, At = g.Centre };
            op.StartCoroutine(Say(op, 1.5f, "Control", ""));
            op.ObjectiveArrow("MR PATEL · THE SHOP", () => g ? g.Centre : at);
            op.Urgent("MOVE TO MR PATEL", () => g ? g.Centre : at, () => !obj.Done, 5);
            op.StartCoroutine(Watch(op, obj, () => op.Teams.Any(t => t && t.Available > 0 && Vector3.Distance(t.Centre, g ? g.Centre : at) < 7f),
                "Control", "", "", "Tap Alpha, tap MOVE, then tap the ground by Mr Patel."));
        }

        static void Lesson2(PoliceOperation op, Transform root, PoliceOperation.Objective obj)
        {
            var at = Street(P(Ids.A1_PubTheCrown, 12.5f, 8.5f) + D(0, -3));
            var g = SpawnGroup(op, root, "ARGUMENT", GroupSide.Home, 2, at, .6f, null, .12f); stage = new LessonStage { A = g, At = at };
            op.StartCoroutine(Say(op, 1.5f, "Control", ""));
            op.ObjectiveArrow("ARGUMENT · THE CROWN", () => g ? g.Centre : at);
            op.AddMarker(g.Members[0].transform, "icon_people", "ARGUMENT", default, t => op.Issue(t, TeamTask.Intervene, at, g, null));
            op.StartCoroutine(Watch(op, obj, () => op.Calms >= 1 || !g || g.Anger < .2f,
                "Control", "", "", "Tap Alpha, tap INTERVENE, then tap the two people arguing."));
        }

        static void Lesson3(PoliceOperation op, Transform root, PoliceOperation.Objective obj)
        {
            var g = SpawnGroup(op, root, "SHOPLIFTER", GroupSide.Home, 1, Snap(P(Ids.A1_ShopPatels, -49, 8.5f) + D(0, -3)), .9f);
            var p = g.Members[0]; p.ForcedMood = (int)PersonMood.Violent; p.Runs = true; p.Nickname = "shoplifter";   // 25 Dec: he stands on the pavement until they come for him, then runs along the open street (he used to run behind the houses at once)
            stage = new LessonStage { A = g, Man = p, At = p.Position };
            op.StartCoroutine(Say(op, 1.5f, "Control", ""));
            op.AddMarker(p.transform, "icon_alert", "RUNNER", default, t => op.StartCoroutine(PoliceActions.Arrest(op, t, p, false)));
            op.ObjectiveArrow("RUNNER · PATEL'S", () => p ? p.Position : g.Centre);
            float arrested = -1f;
            op.StartCoroutine(Watch(op, obj, () => { if (op.Arrests >= 1 && arrested < 0) arrested = Time.time; return op.Booked >= 1 || op.Vans.Any(v => v && v.Count > 0 && v.Driving && Time.time - v.LoadedAt > 6f) || (arrested > 0 && Time.time - arrested > 60f); },
                "Control", "", "", "Tap Alpha, tap ARREST, then tap the runner. The van will come.", () => !p || Vector3.Distance(p.Position, g.Centre) > 120f));
        }

        static void Lesson4(PoliceOperation op, Transform root, PoliceOperation.Objective obj)
        {
            var cross = PoliceOpenGround.Stretch(P(Ids.A1_CornerMarketCross, -8, -14), 9f, out var along, op.Teams.Count > 0 ? op.Teams[0].Centre : (Vector3?)null);   // 25 Dec: on the open road, face to face (one group stood in a walled yard)
            var a = SpawnGroup(op, root, "LOCAL LADS", GroupSide.Home, 3, Snap(cross - along * 9f), .5f, null, .2f);
            var b = SpawnGroup(op, root, "RIVERSIDE LADS", GroupSide.Away /* 25 Dec: Firm and Home are friends in the same green, there was nobody to separate */, 3, Snap(cross + along * 9f), .5f, null, .2f);
            op.StartCoroutine(Say(op, 1.5f, "Control", ""));
            op.ObjectiveArrow("MARKET CROSS", () => cross);
            op.StartCoroutine(Heat(op, a, b)); stage = new LessonStage { A = a, B = b, At = (a.Centre + b.Centre) * .5f };
            float held = -1f;
            op.StartCoroutine(Watch(op, obj, () => { bool line = PoliceOperation.Lines.Any(l => l && l.Formed); if (line && held < 0) held = Time.time; if (!line) held = -1f; return held > 0 && Time.time - held > 5f; },
                "Control", "", "", "Tap SEPARATE, then tap the ground between the two groups.", () => !a && !b));
        }

        /// <summary>The two groups get angrier until a line stands between them, so the lesson has a reason to be done.</summary>
        static IEnumerator Heat(PoliceOperation op, CrowdGroup a, CrowdGroup b)
        {
            while (op && !op.Finished && a && b)
            {
                if (!PoliceOperation.Lines.Any(l => l && l.Formed)) { a.Anger = Mathf.Min(.8f, a.Anger + .01f); b.Anger = Mathf.Min(.8f, b.Anger + .01f); }
                yield return new WaitForSeconds(1f);
            }
        }

        static void Lesson5(PoliceOperation op, Transform root, PoliceOperation.Objective obj)
        {
            var crown = Street(P(Ids.A1_PubTheCrown, 12.5f, 8.5f) + D(0, -3)); stage = new LessonStage { At = crown };
            op.StartCoroutine(Say(op, 1.5f, "Control", ""));
            op.ObjectiveArrow("PATROL THE STREET", () => crown);
            float patrol = 0f, guard = 0f; bool lads = false;
            op.StartCoroutine(Watch(op, obj, () =>
            {
                foreach (var t in op.Teams) if (t) { if (t.Task == TeamTask.Patrol) patrol += .4f; if (t.Task == TeamTask.Guard) guard += .4f; }
                if (patrol > 8f && !lads) { lads = true; stage.A = SpawnGroup(op, root, "ROWDY LADS", GroupSide.Home, 3, crown, .45f, null, .15f); op.Radio("Control", "Lads are gathering at the Crown. GUARD it, or BLOCK the road with the riot van."); }
                return patrol > 8f && (guard > 5f || PoliceOperation.BlockVans.Count > 0);
            }, "Control", "", "", "Tap a team, tap PATROL, tap the street. Then GUARD the Crown."));
        }

        static void Lesson6(PoliceOperation op, Transform root, PoliceOperation.Objective obj)
        {
            var from = op.Teams.Count > 0 ? op.Teams[0].Centre : P(Ids.A2_FanZone, 0, 0); var fz = Street(P(Ids.A2_FanZone, 0, 0)); int fewest = int.MaxValue;
            for (int i = 0; i < 12; i++)
            {   // 25 Dec: 25 m from the officers, in the open, where the fewest background fans stand (it was in the middle of them and gone before the officers moved)
                var c = PoliceOpenGround.Near(from + Quaternion.Euler(0, i * 30f, 0) * Vector3.forward * 25f, from, 6f); float d = Vector3.Distance(c, from);
                if (d < 19f || d > 32f || !PoliceOpenGround.Open(c)) continue;
                int people = CityCrowd.CountNear(c, 13f) + CityCrowd.CountNear((c + from) * .5f, 8f); if (people < fewest) { fewest = people; fz = c; }
            }
            CityCrowd.KeepClear(fz, 15f); CityCrowd.KeepClear((fz + from) * .5f, 9f);
            var g = SpawnGroup(op, root, "RESTLESS FANS", GroupSide.Home, 6, fz, .5f, null, .18f); stage = new LessonStage { A = g, At = fz };
            op.StartCoroutine(Say(op, 1.5f, "Control", ""));
            op.ObjectiveArrow("FAN ZONE", () => g ? g.Centre : fz);
            float support = 0f, dispersedAt = -1f;
            op.StartCoroutine(Watch(op, obj, () =>
            {
                foreach (var t in op.Teams) if (t && t.Task == TeamTask.Support) support += .4f;
                bool gone = !g || g.Dispersed || g.LiveCount == 0;
                if (gone && dispersedAt < 0) dispersedAt = Time.time;
                // SUPPORT only works while another team needs help, so it cannot be a hard requirement: 25 s after the group moved on the lesson ends anyway
                return gone && (support > 5f || Time.time - dispersedAt > (HooliganManager.UIKit.Wp15.Wp15PoliceLevels.Off ? 25f : 3f));   // the guided player is not left waiting
            }, "Control", "", "", "Tap a team, tap DISPERSE, tap the group. Then SUPPORT with another team."));
        }
    }
}
