using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Ids = HooliganManager.NewCity.CityPointIds;

namespace HooliganManager.NewCity.Police
{
    /// <summary>
    /// 24 Dec: Police lessons L8-L10, played after the seven basic lessons, each in one of the later areas (gated by
    /// <see cref="CityWorldLayout.LiveLaterAreas"/> through <see cref="PoliceLessons.NextLater"/>, so none of this runs before the area is streamed).
    /// L8 A7 East Docks: a fight in the container yard with three entrances; BLOCK two (vans or barriers), DISPERSE through the third.
    /// L9 A8 Old Town: ESCORT the away fans from the church square out through the narrow lanes; the mounted unit holds the market cross.
    /// L10 A5 Seafront: two firms come from the arcades and the beach; KETTLE them (two lines, or a line and a van) and ARREST both ringleaders.
    /// One-tap controls as everywhere (tap the team, tap the order, tap the place or person). Positions are the baked key points (read from the scene; offsets checked for a complete NavMesh path, see Open)
    /// (CityPointIds) and snap to pavement/road; tune them against the baked area when it goes live. Story lines are Sergeant Hale's (portrait "commander").
    /// </summary>
    public static partial class PoliceScenarios
    {
        static readonly StoryLines.Line[] LaterStory =
        {
            new StoryLines.Line("Sergeant Hale", "Public order", "commander", "Docks. Fight in the container yard. Block two gates, push through the third.", "Yard cleared. Old Town needs you next."),
            new StoryLines.Line("Sergeant Hale", "Public order", "commander", "Old Town. Walk the away fans out. Mounted holds the market cross.", "Fans out, no clash. The seafront is next."),
            new StoryLines.Line("Sergeant Hale", "Public order", "commander", "Seafront. Two firms, one promenade. Kettle them, take the ringleaders.", "Promenade held. The whole city is yours."),
        };

        /// <summary>Story row of lesson 1-10: lessons 1-7 come from the shared table, 8-10 from <see cref="LaterStory"/>.</summary>
        static StoryLines.Line StoryFor(int level) => level >= 8 ? LaterStory[Mathf.Clamp(level - 8, 0, 2)] : StoryLines.Get(PlayerProgression.Mode.Police, level);

        /// <summary>Key point plus an offset in metres; falls back to the area centre when the point is missing.</summary>
        static Vector3 PA(string id, float dx, float dz) => Snap(PoliceMode.Point(id, areaShift) + D(dx, dz));

        /// <summary>
        /// 25 Dec: a spot near a baked key point that the units can really walk to. The wanted offset is tried first; if it is not on the NavMesh or no
        /// complete path leads there from <paramref name="from"/> (the bay), a ring of candidates around the key point (6, 10, 14 m, 8 directions) is tried.
        /// Falls back to the snapped key point itself, so a lesson never starts on an unreachable spot. Logs the spots that had to move.
        /// </summary>
        static Vector3 Open(Vector3 anchor, Vector3 from, float dx, float dz)
        {
            var want = Snap(anchor + D(dx, dz));
            if (Reaches(from, want)) return want;
            for (int ring = 1; ring <= 3; ring++)
                for (int k = 0; k < 8; k++)
                {
                    float a = k * Mathf.PI / 4f, r = 2f + ring * 4f;
                    var c = Snap(anchor + D(Mathf.Cos(a) * r, Mathf.Sin(a) * r));
                    if (Reaches(from, c)) { Debug.Log($"[PoliceLater] spot {anchor + D(dx, dz)} not reachable from the bay, using {c}"); return c; }
                }
            Debug.LogWarning($"[PoliceLater] no reachable spot near {anchor}; using the key point itself");
            return Snap(anchor);
        }

        static bool Reaches(Vector3 from, Vector3 to)
        {
            if (!UnityEngine.AI.NavMesh.SamplePosition(to, out var hit, 3f, UnityEngine.AI.NavMesh.AllAreas)) return false;
            if (!UnityEngine.AI.NavMesh.SamplePosition(from, out var start, 6f, UnityEngine.AI.NavMesh.AllAreas)) return true;   // no start on the mesh: cannot judge, accept
            var path = new UnityEngine.AI.NavMeshPath();
            return UnityEngine.AI.NavMesh.CalculatePath(start.position, hit.position, UnityEngine.AI.NavMesh.AllAreas, path) && path.status == UnityEngine.AI.NavMeshPathStatus.PathComplete;
        }

        static void LaterLesson(PoliceOperation op, CityArea area, Transform root, List<PoliceVanUnit> vans, PoliceCampaign.Mission mission)
        {
            int level = mission.Lesson;
            op.SkipBriefing = true;
            op.Title = mission.Title; op.Card = "LESSON " + level + " OF 10 · " + (level == 8 ? "EAST DOCKS" : level == 9 ? "OLD TOWN" : "SEAFRONT");
            op.StartMinute = 12 * 60; op.EndMinute = 12 * 60 + 600; op.SecondsPerMinute = 4f;   // ends only when the objective is done (PoliceLessons.MustBePassed)
            string bayA = level == 8 ? Ids.A7_PoliceBayQuay : level == 9 ? Ids.A8_PoliceBayWestgate : Ids.A5_PoliceBayParade;
            string bayB = level == 8 ? Ids.A7_PoliceBayDockGate : level == 9 ? Ids.A8_PoliceBaySouthgate : Ids.A5_PoliceBayWheel;
            op.ExitLane = PA(level == 8 ? Ids.A7_LaneNorth : level == 9 ? Ids.A8_LaneNorth : Ids.A5_LaneWest, 0, 0);
            int slot = 0;
            var bayFrom = PA(bayA, 0, 0);   // 25 Dec: every offset spot below is checked against the NavMesh path from this bay (Open)
            var mountedAt = level == 9 ? Open(PA(Ids.A8_CornerMarketCross, 0, 0), bayFrom, 12, 0) : Open(PA(bayB, 0, 0), bayFrom, 8, 4);
            SpawnForce(op, root, vans, r =>
            {
                if (r.unit == UnitType.Mounted) return (mountedAt, 90f);
                if (r.letter == "K9" || r.unit == UnitType.Rapid || r.unit == UnitType.Traffic) return ((Vector3, float)?)null;
                int i = slot++;
                return (Open(PA(i % 2 == 0 ? bayA : bayB, 0, 0), bayFrom, 4 * (i / 2), -3), 0f);
            });
            if (op.Vans.Count == 0) { var v = PoliceVanUnit.Spawn("Van 1", false, Open(PA(bayA, 0, 0), bayFrom, -10, 0), 90, root); op.Vans.Add(v); }
            var obj = op.AddObjective(mission.Brief);
            curLevel = level;
            op.StartCoroutine(Say(op, 1.5f, "Control", ""));
            switch (level)
            {
                case 8: LaterDocks(op, root, obj); break;
                case 9: LaterOldTown(op, root, obj); break;
                default: LaterSeafront(op, root, obj); break;
            }
            op.DebriefExtra += d => d.Add("STORY  " + LaterStory[level - 8].outro);
        }

        static bool Covered(PoliceOperation op, Vector3 gate, float range = 10f) =>
            PoliceOperation.BlockVans.Any(v => v && Vector3.Distance(v.transform.position, gate) < range)
            || PoliceOperation.Lines.Any(l => l && l.Formed && Vector3.Distance(l.Centre, gate) < range)
            || op.Teams.Any(t => t && (t.Task == TeamTask.Block || t.Task == TeamTask.Guard || t.Task == TeamTask.Separate) && Vector3.Distance(t.Centre, gate) < range);

        static void LaterDocks(PoliceOperation op, Transform root, PoliceOperation.Objective obj)
        {
            var yard = PA(Ids.A7_CornerContainerYard, 0, 0);
            var gates = new[] { PA(Ids.A7_GateBonded, 0, 0), PA(Ids.A7_GateStadiumRoad, 0, 0), PA(Ids.A7_GateDockGate, 0, 0) };   // the yard fence's three real gaps (areas-lane)
            var yardFrom = PA(Ids.A7_PoliceBayQuay, 0, 0);
            foreach (var gt in gates) if (!Reaches(yardFrom, gt)) Debug.LogWarning("[PoliceLater] L8 gate not reachable from the quay bay: " + gt);   // a baked gate the teams cannot walk to
            var a = SpawnGroup(op, root, "DOCK LADS", GroupSide.Home, 5, Open(yard, yardFrom, -3, 0), .6f, null, .25f);
            var b = SpawnGroup(op, root, "QUAY LADS", GroupSide.Away, 5, Open(yard, yardFrom, 3, 0), .6f, null, .25f);
            op.ObjectiveArrow("CONTAINER YARD · THREE GATES", () => { foreach (var g in gates) if (!Covered(op, g)) return g; return a ? a.Centre : yard; });
            op.StartCoroutine(Heat(op, a, b));
            float held = 0f, goneAt = -1f;
            op.StartCoroutine(Watch(op, obj, () =>
            {
                int blocked = gates.Count(g => Covered(op, g));
                if (blocked >= 2) held += .4f;
                bool gone = (!a || a.Dispersed || a.LiveCount == 0) && (!b || b.Dispersed || b.LiveCount == 0);
                if (gone && goneAt < 0) goneAt = Time.time;
                return gone && (held > 6f || Time.time - goneAt > 40f);   // a fight that is over for 40 s ends the lesson even when a gate was missed
            }, "Control", "", "", "Tap a team, tap BLOCK, tap a gate; do it for two gates. Then DISPERSE the fight through the third.", () => false));
        }

        static void LaterOldTown(PoliceOperation op, Transform root, PoliceOperation.Objective obj)
        {
            var square = PA(Ids.A8_Square, 0, 0);
            var cross = PA(Ids.A8_CornerMarketCross, 0, 0);
            var dest = PA(Ids.A8_Extraction, 0, 0);   // the station road out of the old town
            var away = SpawnGroup(op, root, "AWAY FANS", GroupSide.Away, 8, square, .35f, null, .25f);
            foreach (var m in away.Members) if (m) m.Body.SetBoolOnce("Chanting", true);
            away.Hold = true;
            op.EscortDestination[away] = dest;
            var lads = SpawnGroup(op, root, "LOCAL LADS", GroupSide.Firm, 4, Open(cross, square, 6, 0), .5f, null, .25f);
            var heckleAt = Open(square, cross, 8, 0);
            op.StartCoroutine(HeckleLater(op, lads, heckleAt));
            bool delivered = false; float deliveredAt = -1f, heldCross = 0f;
            op.OnEscortDelivered += g => { if (g == away) { delivered = true; deliveredAt = Time.time; } };
            op.ObjectiveArrow("AWAY FANS · CHURCH SQUARE", () => away ? away.Centre : square);
            op.AddMarker(away.Members[0].transform, "icon_people", "AWAY FANS", default, t => op.Issue(t, TeamTask.Escort, dest, away, null));
            op.StartCoroutine(Watch(op, obj, () =>
            {
                bool mounted = op.Teams.Any(t => t && t.Unit == UnitType.Mounted);
                if (mounted && op.Teams.Any(t => t && t.Unit == UnitType.Mounted && Vector3.Distance(t.Centre, cross) < 14f)) heldCross += .4f;
                return delivered && (!mounted || heldCross > 4f || Time.time - deliveredAt > 30f);
            }, "Control", "", "", "Tap a team, tap ESCORT, then the away fans. Send the mounted unit to the market cross.", () => !away || away.LiveCount == 0));
        }

        /// <summary>The local lads drift toward the church square so the narrow lanes need a mounted unit at the cross.</summary>
        static IEnumerator HeckleLater(PoliceOperation op, CrowdGroup lads, Vector3 square)
        {
            yield return new WaitForSeconds(20f);
            if (op && !op.Finished && lads && lads.LiveCount > 0) lads.Go(square, false);
        }

        static void LaterSeafront(PoliceOperation op, Transform root, PoliceOperation.Objective obj)
        {
            var prom = PA(Ids.A5_CornerPromenade, 0, 0);
            var arcade = SpawnGroup(op, root, "ARCADE FIRM", GroupSide.Firm, 6, PA(Ids.A5_CornerArcade, 0, 0), .55f, "Arcade boss*", .3f);
            var beach = SpawnGroup(op, root, "BEACH FIRM", GroupSide.Away, 6, PA(Ids.A5_CornerBeach, 0, 0), .55f, "Beach boss*", .3f);
            arcade.Go(prom, false); beach.Go(prom, false);
            op.ObjectiveArrow("PROMENADE", () => prom);
            foreach (var g in new[] { arcade, beach })
            {
                var boss = g.Ringleader; if (!boss) continue;
                op.AddMarker(boss.transform, "icon_alert", "RINGLEADER", default, t => op.StartCoroutine(PoliceActions.Arrest(op, t, boss, false)));
            }
            float kettle = 0f;
            op.StartCoroutine(Watch(op, obj, () =>
            {
                int lines = PoliceOperation.Lines.Count(l => l && l.Formed);
                bool pen = lines >= 2 || (lines >= 1 && PoliceOperation.BlockVans.Count > 0);
                if (pen) kettle += .4f;
                return kettle > 8f && (op.Arrests >= 2 || kettle > 60f);   // a held kettle for 60 s ends it even when a boss slipped away
            }, "Control", "", "", "Tap SEPARATE and draw a line across the promenade; do it twice. Then ARREST the two ringleaders.", () => op.Arrests < 2 && arcade && beach && arcade.LiveCount == 0 && beach.LiveCount == 0));
        }
    }
}
