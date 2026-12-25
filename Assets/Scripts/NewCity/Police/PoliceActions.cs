using System.Collections;
using System.Collections.Generic;
using System.Linq;
using HooliganManager.NewCity.UI;
using UnityEngine;
using UnityEngine.AI;

namespace HooliganManager.NewCity.Police
{
    /// <summary>
    /// WP10 actions as coroutines on the operation: every step is a WP6 clip (trigger/bool) plus a timer in code, so
    /// it completes off screen too. The paired arrest clips of design section 5 do not exist yet: the stand-ins are
    /// Interact + Hit_Chest (grab), Fall (down), Arrest_Kneel (cuff), GetUp (up), as the design's "Have" column says.
    /// </summary>
    public static class PoliceActions
    {
        static readonly UnityEngine.AI.NavMeshPath probe = new UnityEngine.AI.NavMeshPath();
        /// <summary>There is a way on foot (a whole path, not one that ends at a fence) and it is not a long way round.</summary>
        static bool Reaches(Vector3 from, Vector3 to)
        {
            const int all = UnityEngine.AI.NavMesh.AllAreas;
            if (!UnityEngine.AI.NavMesh.SamplePosition(from, out var a, 2f, all) || !UnityEngine.AI.NavMesh.SamplePosition(to, out var b, 2f, all)) return false;
            if (!UnityEngine.AI.NavMesh.CalculatePath(a.position, b.position, all, probe) || probe.status != UnityEngine.AI.NavMeshPathStatus.PathComplete) return false;
            float len = 0f; var c = probe.corners; for (int i = 1; i < c.Length; i++) len += Vector3.Distance(c[i - 1], c[i]);
            return len < Vector3.Distance(from, to) * 2f + 14f;
        }
        /// <summary>An open place 7-16 m from the prisoner that he can walk to and the van can drive to.</summary>
        static bool OpenStop(Vector3 man, Vector3 van, out Vector3 stop)
        {
            const int all = UnityEngine.AI.NavMesh.AllAreas; stop = man; float best = float.MaxValue;
            for (int i = 0; i < 24; i++)
            {
                var at = man + Quaternion.Euler(0, i * 45f, 0) * Vector3.forward * (7f + i / 8 * 4.5f);
                if (!UnityEngine.AI.NavMesh.SamplePosition(at, out var h, 2f, all) || UnityEngine.AI.NavMesh.FindClosestEdge(h.position, out var edge, all) && edge.distance < 2.6f) continue;
                float cost = Vector3.Distance(h.position, man) + Vector3.Distance(h.position, van) * .5f; if (cost >= best || !Reaches(man, h.position)) continue;
                if (!UnityEngine.AI.NavMesh.CalculatePath(van, h.position, all, probe) || probe.status != UnityEngine.AI.NavMeshPathStatus.PathComplete) continue;
                best = cost; stop = h.position;
            }
            return best < float.MaxValue;
        }
        /// <summary>25 Dec: true while the main camera can see this ground point (a snap may only happen out of view).</summary>
        static bool OnScreen(Vector3 p) { var c = Camera.main; if (!c) return false; var v = c.WorldToViewportPoint(p + Vector3.up); return v.z > 0f && v.x > -.05f && v.x < 1.05f && v.y > -.05f && v.y < 1.05f; }
        static IEnumerator Until(System.Func<bool> done, float timeout)
        {
            float end = Time.time + timeout;
            while (!done() && Time.time < end) yield return null;
        }

        // ------------------------------------------------------------------ TALK

        public static IEnumerator Talk(PoliceOperation op, PoliceTeam team, CrowdPerson p)
        {
            if (!op.Claim(p)) yield break;
            var o = team.Take(1, p.Position).FirstOrDefault();
            if (!o) { op.Unclaim(p); yield break; }
            team.TalksGiven++;
            op.Toast($"{team.CallSign.ToUpperInvariant()} · 1 GOING (TALK)");
            p.Log("talk:approach");
            var prev = p.Current;
            yield return Until(() => { if (!p || !p.Free) return true; var by = p.Position + (o.transform.position - p.Position).normalized * 1.5f; if (Vector3.Distance(o.transform.position, p.Position) > 14f) o.Sprint(by); else o.Walk(by); return Vector3.Distance(o.transform.position, p.Position) < 2f; }, 40f);   // 25 Dec: he runs to a call far away, walks up to the man
            if (!p || !p.Free || Vector3.Distance(o.transform.position, p.Position) > 6f) { team.Release(o); op.Unclaim(p); yield break; }
            o.Stop(); p.Body.Stop(); p.Current = CrowdPerson.State.Talking;
            o.Face(p.Position); p.Body.Face(o.transform.position);
            o.IdleStyle(2); p.Body.IdleStyle(4);   // Idle_Talk / Idle_No (under the clips below)
            o.Trigger("PA_PoliceCalmPalms");       // O5a calm palms as the talk starts
            p.Log("talk:talking");
            yield return new WaitForSeconds(1.6f);
            o.SetBool("Talking", true);            // O5b talking until it resolves
            yield return new WaitForSeconds(1.4f);
            o.SetBool("Talking", false);
            if (!p) { o.IdleStyle(0); team.Release(o); yield break; }   // 26 Dec: he was taken away with his group while they talked
            bool riot = team.Unit == UnitType.Riot;
            if (p.Mood == PersonMood.Violent || riot && SimRandom.Value < .5f)
            {   // TALK fails on a violent man (and riot kit is not calming): he swings, it becomes an arrest
                o.Trigger(p.Body.Strike());
                p.Log("talk:failed");
                p.Current = CrowdPerson.State.Free; p.ForcedMood = (int)PersonMood.Violent;
                team.Release(o); op.Unclaim(p);
                op.Feed($"{team.CallSign}: TALK failed, he swung", "icon_alert");
                op.StartCoroutine(Arrest(op, team, p, false));
                yield break;
            }
            p.Calmed = true; p.ForcedMood = -1; p.Current = CrowdPerson.State.Free;
            o.Trigger("Point");                    // O6 "move along"
            p.Body.Trigger("MX_Dismiss");          // S13 calms down and walks off
            p.Body.IdleStyle(0);
            p.Log("talk:calmed");
            if (p.Group) p.Group.Anger = Mathf.Max(0, p.Group.Anger - (p.Ringleader ? .3f : .12f));
            op.Calmed(p);
            o.IdleStyle(0);
            team.Release(o); op.Unclaim(p);
        }

        // ------------------------------------------------------------------ ARREST → VAN

        /// <summary>Section 5 steps 1-7. `dogFirst`: the dog cuts a runner off and barks until the handler cuffs him.</summary>
        public static IEnumerator Arrest(PoliceOperation op, PoliceTeam team, CrowdPerson p, bool dogFirst)
        {
            if (!p || !p.Arrestable || !op.Claim(p)) yield break;
            var pair = team.Take(team.Unit == UnitType.Dog ? 1 : 2, p.Position);
            if (pair.Count == 0) { op.Unclaim(p); yield break; }
            team.ArrestsStarted++;
            if (p.Mood != PersonMood.Violent && !p.Ringleader) op.Force("arrest of an amber person");
            op.Toast($"{team.CallSign.ToUpperInvariant()} · {pair.Count} GOING (ARREST)");
            var a = pair[0]; var b = pair.Count > 1 ? pair[1] : null;
            PoliceBody dog = null;
            op.WatchArrest(team, a, p);   // 25 Dec: the camera goes with the officers who run

            // 1. close in: two officers jog in from two sides; he may run (dogs chase)
            p.Log("1 close in");
            if (!dogFirst && p.Mood == PersonMood.Violent && !p.Ringleader && p.Current == CrowdPerson.State.Free && (p.Runs || SimRandom.Value < op.FleeChance))
            {
                p.Current = CrowdPerson.State.Fleeing;
                if (p.Runs)
                {   // 25 Dec: he sees them coming at 9 m and only then runs, so the player sees the start of the chase
                    p.Runs = false; p.Current = CrowdPerson.State.Free;
                    yield return Until(() => { if (!p || !p.Arrestable) return true; a.Run(p.Position); if (b) b.Run(p.Position); return Vector3.Distance(a.transform.position, p.Position) < 9f; }, 30f);
                    if (!p || !p.Arrestable) { op.Unclaim(p); Done(team, pair); yield break; }
                    p.Current = CrowdPerson.State.Fleeing;
                }
                var runTo = PoliceOpenGround.Run(p.Position, p.Position - a.transform.position, 28f);   // 25 Dec: a straight stretch of open street, never behind a house
                p.Body.Sprint(runTo); p.Body.SetBool("Fleeing", true); p.Log("fled");   // S14 run, looking back
                op.AddMarker(p.transform, "icon_alert", "RUNNER");
                op.Feed("Runner!", "icon_alert");
            }
            if (p.Current == CrowdPerson.State.Fleeing)
            {
                var dogTeam = team.Unit == UnitType.Dog ? team : op.NearestFreeTeam(p.Position, t => t.Unit == UnitType.Dog && t.FreeDog(p.Position), 40f);
                dog = dogTeam ? dogTeam.FreeDog(p.Position) : null;
                if (dog)
                {   // dog off the lead, cuts him off, holds and barks (no bite in M3)
                    dogTeam.Busy.Add(dog);
                    op.Radio("Dog 1", "Runner. Dog's away.");
                    p.Log("dog chase");
                    yield return Until(() => { if (!p) return true; dog.Sprint(p.Position + p.transform.forward * 1.6f); return Vector3.Distance(dog.transform.position, p.Position) < 2f; }, 30f);
                    if (p) { p.Body.Stop(); p.Body.SetBool("Fleeing", false); p.Body.SetBool("Surrender", true); dog.Stop(); dog.Face(p.Position); dog.SetBool("Bark", true); p.Log("held by dog"); }   // S15 hands up to the dog (D3)
                }
                else
                {   // O28 foot chase: sprint, then the tackle inside 2 m
                    yield return Until(() => { if (!p) return true; a.Sprint(p.Position); if (b) b.Sprint(p.Position); return Vector3.Distance(a.transform.position, p.Position) < 2f; }, 30f);
                    if (p) { a.Stop(); a.Face(p.Position); a.Trigger("MX_Tackle"); p.Body.Stop(); p.Body.SetBool("Fleeing", false); p.Log("tackled"); yield return new WaitForSeconds(.9f); }
                }
                if (p) p.Body.SetBool("Fleeing", false);
            }
            if (!p) { Done(team, pair); yield break; }
            var side = Vector3.Cross(Vector3.up, (p.Position - a.transform.position).normalized);
            yield return Until(() =>
            {
                if (!p) return true;
                a.Run(p.Position - side * .9f); if (b) b.Run(p.Position + side * .9f);
                return Vector3.Distance(a.transform.position, p.Position) < 1.5f;
            }, 25f);
            if (!p) { Done(team, pair); yield break; }

            // 2-7: the WP6b paired arrest chain (clip map 5.6). The officer snaps to the suspect's right rear
            // (suspect.pos + suspect.rot * (0.42, 0, -0.20), same facing); each step starts on both Animators on the same
            // frame with Play(state, 0, 0); NavMesh steering is off on both until the step ends.
            p.Current = CrowdPerson.State.Held; p.Body.Stop(); p.Body.SetBool("Pushing", false); p.Body.SetBool("Chanting", false); p.Body.SetBool("Surrender", false);
            if (b) { b.Stop(); b.Face(p.Position); }   // the second officer covers
            p.Body.Face(p.Position + (p.Position - a.transform.position));   // the officer comes from behind
            p.Body.PairStart(); a.PairStart(); a.SnapTo(p.Body);
            void Step(string step) { a.PairPlay(step); p.Body.PairPlay(step); }

            // 2. grab (O10 + S7, 1.0 s)
            Step("Grab"); p.Log("2 grab");
            if (p.Group && p.Group.Anger > .6f) { foreach (var m in p.Group.Members.Where(m => m && m.Free && (m.Position - p.Position).sqrMagnitude < 9f).Take(2)) m.Body.SetBool("Pushing", true); }
            yield return new WaitForSeconds(1f);
            if (!p) { a.PairEnd(); Done(team, pair); yield break; }

            // 3. takedown: both end kneeling (O11 + S8, 1.5 s)
            Step("Takedown"); p.Log("3 down");
            yield return new WaitForSeconds(1.5f);
            if (!p) { a.PairEnd(); Done(team, pair); yield break; }

            // 4. cuff (O12 + S9, 2.0 s): the cuffs show from frame 30; the officer's left hand is held on the suspect's
            // right hand by IK (the 5-8 cm gap of the retargeted pair, WP6b 7.1)
            var wrists = p.Body.Anim && p.Body.Anim.isHuman ? p.Body.Anim.GetBoneTransform(HumanBodyBones.RightHand) : null;
            Step("Cuff"); a.HandTo(wrists, 1f); p.Log("4 cuff");
            var progress = op.ProgressRing(p.transform);
            float t0 = Time.time, cuffTime = Mathf.Max(2f, op.CuffSeconds) / Mathf.Max(.4f, team.Effort);   // 23 Dec: a tired team cuffs slower
            while (Time.time - t0 < cuffTime && p)
            {
                if (progress) progress.SetTension(Mathf.Clamp01((Time.time - t0) / cuffTime));
                if (Time.time - t0 >= 1f) p.PutOnCuffs();
                yield return null;
            }
            if (progress) Object.Destroy(progress.gameObject);
            if (!p) { a.PairEnd(); Done(team, pair); yield break; }
            p.PutOnCuffs(); p.Current = CrowdPerson.State.Cuffed;
            if (dog) { dog.SetBool("Bark", false); }
            op.Arrested(p, team);

            // 5. stand: both rise into the escort hold (O13 + S10, 1.8 s)
            Step("Stand"); p.Log("5 up");
            yield return new WaitForSeconds(1.8f);
            if (!p) { a.PairEnd(); Done(team, pair); yield break; }

            // 6. escort (O14 + S11 loops): the suspect walks the path at 0.8 m/s, the officer stays snapped at his arm;
            // the clips play at speed / 0.8. One officer leaves the team for this; the team works one short.
            if (b) team.Release(b);
            if (dog) { var dt = op.Teams.FirstOrDefault(t => t.Dogs.Contains(dog)); if (dt) dt.Busy.Remove(dog); }
            p.Current = CrowdPerson.State.Escorted; p.Log("6 walk");
            var van = op.VanFor(p.Position);
            if (van) van.Escorts++;
            team.Note = "ESCORTING 1";
            Step("Escort"); p.Body.PairSteer(true);
            {   // walk to the van's rear doors. The van may be re-chosen: if it is still far from the prisoner after 15 s and not parked
                // beside him, ask for the nearest one again (a new van drives to him). The arrival tolerance grows with the wait so a crowded
                // or off-mesh rear point cannot hold the pair for the whole 120 s.
                float tWalk = Time.time, recheck = tWalk + 15f; bool summoned = false;
                // 24 Dec bulk round (Tommo, wanted: 75 s = the hard limit, then placed at the doors from < 15 m): the pair stalled (crowd, kerb, a rear point off the
                // NavMesh). Every 6 s the progress is measured; a stall re-paths to the NavMesh point nearest the rear doors, a second stall with the van parked within
                // 15 m places him at the doors (the same hand-over the 75 s limit gave, 50 s sooner). The distance trace goes to the suspect's log for the report.
                float stallAt = tWalk + 6f, stallDist = float.MaxValue; int stalls = 0; Vector3 repath = Vector3.zero, repathRear = Vector3.zero; bool haveRepath = false;
                while (p && van && Time.time - tWalk < 75f)
                {
                    // 22 Dec: a van that already drove out (Gone) is never waited for: ask for another at once
                    if (van.Gone) { van.Escorts--; var fresh = op.VanFor(p.Position); if (!fresh || fresh.Gone) { van = null; break; } van = fresh; van.Escorts++; recheck = Time.time + 15f; }
                    if (haveRepath && (van.RearPoint - repathRear).sqrMagnitude > 2f) haveRepath = false;   // 25 Dec: the van has moved since: that spot is no longer at its doors
                    var rear = haveRepath ? repath : van.RearPoint;
                    if (van.Driving && Vector3.Distance(van.transform.position, p.Position) < 9f) { p.Body.Stop(); p.Body.PairSpeed(0f); a.SnapTo(p.Body); a.PairSpeed(0f); yield return null; continue; }   // 25 Dec: the van is turning in front of them: they wait, they do not walk into it
                    p.Body.WalkNow(rear, 1.2f);   // 24 Dec: 1.2 m/s (clips play at 1.5x, the limit): FAN ZONE 1 took 74 s at 0.8
                    a.SnapTo(p.Body);
                    a.PairSpeed(p.Body.Speed / .8f); p.Body.PairSpeed(p.Body.Speed / .8f);
                    float tol = 1.2f + .05f * (Time.time - tWalk);
                    if (Time.time >= stallAt)
                    {
                        stallAt = Time.time + 6f; float dNow = Vector3.Distance(p.Position, van.RearPoint);
                        if (van.Parked && dNow > tol && stallDist - dNow < 1.5f)
                        {   // moved less than 1.5 m closer in 6 s
                            stalls++; repathRear = van.RearPoint; p.Log($"stall {stalls} at {Time.time - tWalk:0} s, {dNow:0.0} m from the doors, van {(van.Parked ? "parked" : van.Driving ? "driving" : "idle")} at {van.transform.position:F0} ({van.Escorts} escorts), he is at {p.Position:F0}; {p.Body.Unstick()}");
                            if (UnityEngine.AI.NavMesh.SamplePosition(van.RearPoint, out var rh, 4f, UnityEngine.AI.NavMesh.AllAreas)) { repath = rh.position; haveRepath = true; p.Body.Stop(); }
                            if (van.Escorts <= 1 && !Reaches(p.Position, haveRepath ? repath : van.RearPoint) && OpenStop(p.Position, van.transform.position, out var stop))
                            {   // 25 Dec: the van stands behind a fence or a row of stalls: there is no way on foot, so it comes round to his side
                                p.Log($"no way on foot, the van drives to {stop:F0}"); haveRepath = false; op.StartCoroutine(van.DriveTo(stop, true));
                            }
                            else if (stalls >= 2)
                            {   // 25 Dec: never a snap: a second stall tries the other side of the doors (alternating), still on foot
                                var doorSide = van.transform.right * (stalls % 2 == 0 ? 2.2f : -2.2f);
                                if (UnityEngine.AI.NavMesh.SamplePosition(van.RearPoint + doorSide, out var sh, 3f, UnityEngine.AI.NavMesh.AllAreas)) { repath = sh.position; haveRepath = true; }
                            }
                        }
                        stallDist = dNow;
                    }
                    if (van.Parked && Vector3.Distance(p.Position, rear) < tol) break;
                    if (Time.time >= recheck)
                    {
                        recheck = Time.time + 15f;
                        if ((van.Destination - p.Position).magnitude > 35f)
                        {
                            van.Escorts--; var other = op.VanFor(p.Position); if (other && !other.Gone) { van = other; } van.Escorts++;
                        }
                    }
                    // 23 Dec: 6 s in (was 30 s: FAN ZONE 4 took 63 s) and the van is parked but still far from the prisoner (blocked road, off-mesh stop): it drives to him once
                    if (!summoned && Time.time - tWalk > 6f && !van.Driving && van.Escorts <= 1 /* 25 Dec: two escorts called the same van back and forth and neither reached it */ && Vector3.Distance(van.transform.position, p.Position) > 12f)
                    {
                        summoned = true;
                        op.StartCoroutine(van.ComeFor(p.Position));
                    }
                    yield return null;
                }
                if (p && van && !van.Gone && !van.Driving && Vector3.Distance(p.Position, van.RearPoint) < 4.6f)
                {   // 25 Dec: the van cuts its own hole in the NavMesh, so the walk ends up to 4 m from the doors. The last steps are walked too: the pair never jumps to the van
                    p.Body.PairSteer(false); float tLast = Time.time;
                    while (p && van && !van.Driving && Time.time - tLast < 5f)
                    {
                        var to = van.RearPoint - p.transform.position; to.y = 0; if (to.magnitude < .06f) break;
                        p.transform.position += Vector3.ClampMagnitude(to, 1.2f * Time.deltaTime);
                        p.transform.rotation = Quaternion.RotateTowards(p.transform.rotation, Quaternion.LookRotation(to), 240f * Time.deltaTime);
                        a.SnapTo(p.Body); a.PairSpeed(1.5f); p.Body.PairSpeed(1.5f);
                        yield return null;
                    }
                }
                // 75 s is the hard limit; a parked van within 15 m takes him anyway (he is placed at the doors), otherwise he waits cuffed
                if (p && van && !van.Gone && !van.Driving && Vector3.Distance(p.Position, van.RearPoint) > 3f && Vector3.Distance(p.Position, van.RearPoint) < 15f)
                {   // 25 Dec: a safety net only, and never in view (no visible teleport); logged so the playtest fails on it
                    p.Log("SNAP");
                    if (!OnScreen(p.Position)) p.Body.Place(van.RearPoint, van.transform.position);
                    else
                    {   // in view: keep walking him for up to 30 s more, the doors only take him once he is there
                        float tMore = Time.time; while (p && Time.time - tMore < 30f && Vector3.Distance(p.Position, van.RearPoint) > 3f) { p.Body.WalkNow(van.RearPoint, 1.2f); a.SnapTo(p.Body); yield return null; }
                        if (p && Vector3.Distance(p.Position, van.RearPoint) > 3f && !OnScreen(p.Position)) p.Body.Place(van.RearPoint, van.transform.position);
                    }
                }
                else if (p && van && (van.Gone || Vector3.Distance(p.Position, van.RearPoint) >= 15f)) { if (van) van.Escorts--; van = null; op.Feed("No van reached him: held in cuffs", "icon_alert", p.Position); }
            }
            if (van) van.Escorts--;
            if (!p) { a.PairEnd(); Done(team, new List<PoliceBody> { a }); team.Note = ""; yield break; }
            p.Body.PairSteer(false); p.Body.PairSpeed(1f); a.PairSpeed(1f);

            // 7. van (O15 + S12, 2.4 s): the pair faces the open rear doors, hand on the head, he steps up and in
            if (van)
            {
                yield return van.Doors(true);
                if (!p) { a.PairEnd(); team.Note = ""; team.Release(a); yield break; }
                p.Body.Place(van.RearPoint, van.transform.position); a.SnapTo(p.Body); a.HandTo(null, 0f);
                Step("Van"); p.Log("7 van");
                yield return new WaitForSeconds(2.4f);
                a.PairEnd();
                p.Current = CrowdPerson.State.InVan;
                p.Body.Agent.enabled = false;
                p.gameObject.SetActive(false);
                van.Load(p);
                yield return van.Doors(false);
                op.Feed($"{van.Name}: {van.Count}/{van.Capacity} in the cage", "icon_van");
            }
            else { a.PairEnd(); p.Body.PairEnd(); p.Body.SetBool("Cuffed", true); }   // no van: he waits cuffed (S10)
            team.Note = "";
            team.Release(a);
        }

        static void Done(PoliceTeam team, List<PoliceBody> pair)
        {
            foreach (var o in pair) { if (o) { if (o.Paired) o.PairEnd(); o.SetBoolOnce("Kneeling", false); o.SetBoolOnce("Escorting", false); } team.Release(o); }
            team.Note = "";
        }

        // ------------------------------------------------------------------ SEPARATE (riot): barriers out of the van

        public static IEnumerator BuildLine(PoliceTeam team, PoliceLine line)
        {
            var van = team.Van;
            if (!van) yield break;
            // the van drives to the nearest point behind the line if the line is more than 60 m away
            if (Vector3.Distance(van.transform.position, line.Centre) > 60f)
            {
                var stop = PoliceOpenGround.Near(line.Centre - line.Front * 14f, null, 20f);   // 25 Dec: not behind the houses
                yield return van.DriveTo(stop, true);
            }
            yield return van.Doors(true);
            int n = team.BarrierCount;
            var carriers = new List<(PoliceBody o, int slot)>();
            int next = 0;
            var model = PoliceMode.BarrierModel();
            while (line && !line.Breached && line.BarriersPlanted < n && team.Task == TeamTask.Separate && team.Line == line)
            {
                // free carriers (officers not yet on the line job) fetch one barrier each
                foreach (var o in team.Officers.Where(o => o && !team.Busy.Contains(o)).Take(Mathf.Max(0, n - next)).ToList())
                {
                    if (next >= n) break;
                    team.Busy.Add(o);
                    carriers.Add((o, next++));
                    team.StartCoroutine(Carry(team, o, line, next - 1, n, model));
                }
                yield return new WaitForSeconds(.5f);
            }
            if (van) yield return van.Doors(false);
        }

        static IEnumerator Carry(PoliceTeam team, PoliceBody o, PoliceLine line, int slot, int n, GameObject model)
        {
            var van = team.Van;
            yield return Until(() => { if (!van) return true; o.Run(van.RearPoint); return Vector3.Distance(o.transform.position, van.RearPoint) < 1.6f; }, 60f);
            o.Stop(); if (van) o.Face(van.transform.position);
            o.Trigger("MX_Pick_Up");   // O17 lift the barrier off the van (barrier to both hands at frame ~120)
            yield return new WaitForSeconds(1.7f);
            GameObject barrier = null;
            if (model)
            {
                barrier = Object.Instantiate(model, o.transform);
                barrier.name = "Barrier (carried)";
                barrier.transform.localPosition = new Vector3(0, .25f, .55f);
                barrier.transform.localRotation = Quaternion.Euler(0, 90f, 0);
                foreach (var c in barrier.GetComponentsInChildren<Collider>()) Object.Destroy(c);
            }
            o.SetBool("Carrying", true);   // O18 carry walk
            var at = line ? line.BarrierSlot(slot, n) : o.transform.position;
            yield return Until(() => { if (!line) return true; o.MoveTo(at - line.Front * .8f, 2.6f); return Vector3.Distance(o.transform.position, at - line.Front * .8f) < 1.1f; }, 60f);
            o.Stop(); o.SetBool("Carrying", false);
            if (line && !line.Breached)
            {
                o.Face(at); o.Trigger("MX_Put_Down");   // O19 set it down (barrier to the world at frame ~170)
                yield return new WaitForSeconds(2.1f);
                if (!line) { if (barrier) Object.Destroy(barrier); team.Release(o); yield break; }   // 25 Dec: the line was lifted while he put it down; he stayed "busy" for the rest of the mission
                if (barrier)
                {
                    barrier.transform.SetParent(line.transform, true);
                    barrier.transform.position = at;
                    barrier.transform.rotation = Quaternion.LookRotation(line.Front) * Quaternion.Euler(0, 180f, 0);
                    barrier.name = "Barrier (planted)";
                    line.Barriers.Add(barrier);
                }
                line.BarriersPlanted++;
            }
            else if (barrier) Object.Destroy(barrier);
            team.Release(o);
        }

        // ------------------------------------------------------------------ barrier reset (A2 14:48)

        public static IEnumerator ResetBarrier(PoliceOperation op, PoliceTeam team, Transform barrier, System.Action done)
        {
            var o = team.Take(2, barrier.position);
            if (o.Count == 0) yield break;
            op.Toast($"{team.CallSign.ToUpperInvariant()} · {o.Count} GOING (BARRIER)");
            yield return Until(() => { foreach (var x in o) x.Run(barrier.position + (x.transform.position - barrier.position).normalized * 1.2f); return o.All(x => Vector3.Distance(x.transform.position, barrier.position) < 2.2f); }, 40f);
            foreach (var x in o) { x.Stop(); x.Face(barrier.position); x.Trigger("Interact"); }
            yield return new WaitForSeconds(.8f);
            float t = 0; var from = barrier.rotation; var to = Quaternion.Euler(0, barrier.eulerAngles.y, 0);
            while (t < 1f) { t += Time.deltaTime / .6f; barrier.rotation = Quaternion.Slerp(from, to, t); yield return null; }
            done?.Invoke();
            foreach (var x in o) team.Release(x);
        }
    }

    /// <summary>
    /// WP10 P7: a police van that drives (kinematic along a NavMesh path), opens its WP5 doors (0.35 s tweens), flashes
    /// its blue lights, carries up to 4 prisoners in the cage and drives out by the exit lane.
    /// </summary>
    public sealed class PoliceVanUnit : MonoBehaviour
    {
        public string Name = "Van 1";
        public int Capacity = 4;
        public readonly List<CrowdPerson> Cage = new List<CrowdPerson>();
        public bool Parked = true;
        public bool Driving;
        public bool Gone;
        public bool Riot;
        /// <summary>Escorts walking a prisoner to this van (20 Dec: an idle van with none drives to a far arrest).</summary>
        public int Escorts;
        Transform rearL, rearR;
        Quaternion rearL0, rearR0;
        readonly List<Renderer> blues = new List<Renderer>();
        bool lights;
        WorldUILabel label;
        public int Count => Cage.Count;
        public int Delivered;
        /// <summary>True for a van that was parked in the area scene (adopted), false for one that drove in.</summary>
        public bool Adopted;

        /// <summary>A new van (it drives in from a lane). WP4/WP5 vehicle models import with the headlights at -Z, so the
        /// model sits turned 180 degrees under a root whose +Z is the van's front.</summary>
        public static PoliceVanUnit Spawn(string name, bool riot, Vector3 at, float yaw, Transform parent)
        {
            var model = NewCityHooligan.KitModel(riot ? "Vehicles/PoliceRiotVan" : "Vehicles/PoliceVan");
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);
            if (NavMesh.SamplePosition(at, out var hit, 8f, NavMesh.AllAreas)) at = hit.position;
            root.transform.SetPositionAndRotation(at, Quaternion.Euler(0, yaw, 0));
            var van = root.AddComponent<PoliceVanUnit>();
            van.Name = name; van.Riot = riot;
            if (model)
            {
                var m = Instantiate(model, root.transform, false);
                HooliganManager.NewCity.VehicleSizing.Apply(m, riot ? "PoliceRiotVan" : "PoliceVan");   // 24 Dec: van class length
                m.name = "Model";
                m.transform.localRotation = Quaternion.Euler(0, 180f, 0);
                van.Rig(m.transform);
            }
            return van;
        }

        /// <summary>A van parked by the area dressing (police vans are kept out of the static batches for this): it
        /// becomes live in Police mode. The root stays in the area scene, so the area unload removes it.</summary>
        public static PoliceVanUnit Adopt(Transform model, string name)
        {
            var root = new GameObject(name);
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(root, model.gameObject.scene);
            var front = -model.forward; front.y = 0;
            root.transform.SetPositionAndRotation(model.position, Quaternion.LookRotation(front.sqrMagnitude > .01f ? front.normalized : Vector3.forward));
            model.SetParent(root.transform, true);
            var van = root.AddComponent<PoliceVanUnit>();
            van.Name = name; van.Riot = model.name.StartsWith("PoliceRiotVan"); van.Adopted = true;
            van.Rig(model);
            return van;
        }

        void Rig(Transform m)
        {
            foreach (var c in m.GetComponentsInChildren<Collider>()) Destroy(c);
            rearL = FindDeep(m, "Door_RearLeft"); rearR = FindDeep(m, "Door_RearRight");
            if (rearL) rearL0 = rearL.localRotation;
            if (rearR) rearR0 = rearR.localRotation;
            foreach (var r in m.GetComponentsInChildren<Renderer>()) if (r.name.StartsWith("Light_Blue")) { blues.Add(r); r.enabled = false; }
            Merge(m);
            NewCityHooligan.RegisterDisplay(m, m.localScale.x, NewCityHooligan.VehicleMax);
        }

        static readonly Dictionary<string, (Mesh mesh, Material[] mats)> merged = new Dictionary<string, (Mesh, Material[])>();

        /// <summary>20 Dec budget: the van body, cab doors, wheels and fixed lights become one mesh with one submesh per
        /// material (the kit vans use two or three), shared by every live van of that model, so a van is a few draws
        /// instead of one per part plus its shadow. The rear doors (they open) and the blue lights (they flash) stay apart.</summary>
        void Merge(Transform m)
        {
            var parts = m.GetComponentsInChildren<MeshRenderer>().Where(r => !blues.Contains(r) && !(rearL && r.transform.IsChildOf(rearL)) && !(rearR && r.transform.IsChildOf(rearR))).ToList();
            var lower = NewCityMeshMerge.LowerLods(m); parts.RemoveAll(lower.Contains);
            if (parts.Count < 2 || !NewCityMeshMerge.Readable(parts)) return;   // 25 Dec: an unreadable van merged into an empty mesh: only its rear doors showed
            string key = (Riot ? "riot:" : "van:") + string.Join(",", parts.Select(r => r.name));
            if (!merged.TryGetValue(key, out var built))
            {
                var byMat = new Dictionary<Material, List<CombineInstance>>();
                var toLocal = m.worldToLocalMatrix;
                foreach (var r in parts)
                {
                    var f = r.GetComponent<MeshFilter>(); if (!f || !f.sharedMesh) continue;
                    var mats = r.sharedMaterials;
                    for (int s = 0; s < f.sharedMesh.subMeshCount && s < mats.Length; s++)
                    {
                        if (!mats[s]) continue;
                        if (!byMat.TryGetValue(mats[s], out var l)) { l = new List<CombineInstance>(); byMat[mats[s]] = l; }
                        l.Add(new CombineInstance { mesh = f.sharedMesh, subMeshIndex = s, transform = toLocal * r.localToWorldMatrix });
                    }
                }
                var perMat = new List<CombineInstance>(); var matList = new List<Material>();
                foreach (var kv in byMat)
                {
                    var part = new Mesh { indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
                    part.CombineMeshes(kv.Value.ToArray(), true, true);
                    perMat.Add(new CombineInstance { mesh = part, transform = Matrix4x4.identity }); matList.Add(kv.Key);
                }
                var mesh = new Mesh { name = "Live van merged " + key.GetHashCode(), indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
                mesh.CombineMeshes(perMat.ToArray(), false, true);
                mesh.RecalculateUVDistributionMetrics();   // 25 Dec: texture streaming needs it
                foreach (var c in perMat) Destroy(c.mesh);
                built = (mesh, matList.ToArray());
                merged[key] = built;
            }
            var go = new GameObject("Merged body");
            go.transform.SetParent(m, false);
            go.AddComponent<MeshFilter>().sharedMesh = built.mesh;
            var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterials = built.mats;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            foreach (var r in parts) r.enabled = false;
            foreach (var r in lower) r.enabled = false;
            foreach (var g in m.GetComponentsInChildren<LODGroup>()) g.enabled = false;
        }

        static Transform FindDeep(Transform t, string name)
        {
            if (t.name == name) return t;
            foreach (Transform c in t) { var f = FindDeep(c, name); if (f) return f; }
            return null;
        }

        /// <summary>Where prisoners and barriers go in and out: 1.4 m behind the rear doors, on the NavMesh.</summary>
        public Vector3 RearPoint
        {
            get
            {
                var p = (Driving && driveFace.HasValue ? driveTarget - driveFace.Value * RearGap : transform.position - transform.forward * RearGap);   // on its way: where the doors will be, so nobody walks towards a moving van
                return NavMesh.SamplePosition(p, out var hit, 3f, NavMesh.AllAreas) ? hit.position : p;
            }
        }

        void Start()
        {
            var l = PoliceMode.WorldUI("UI_Label_Group", null);
            if (l) { l.name = "Van label " + Name; label = l.GetComponent<WorldUILabel>(); PoliceMode.Track(l); }
        }

        void Update()
        {
            if (lights && blues.Count > 0)
            {
                bool on = Mathf.Repeat(Time.time, .5f) < .25f;
                for (int i = 0; i < blues.Count; i++) blues[i].enabled = (i % 2 == 0) == on;
            }
            if (label)
            {
                bool show = Count > 0 && !Gone;
                if (label.gameObject.activeSelf != show) label.gameObject.SetActive(show);
                if (show)
                {
                    label.transform.position = transform.position + Vector3.up * (3.6f * NewCityHooligan.DisplayScale);
                    string title = Name.ToUpperInvariant() + " CAGE";
                    if (label.count != Count || label.title != title) { label.subtitle = Count >= Capacity ? "FULL" : ""; label.Set(title, Count, WorldUITeam.Police, "icon_van"); }
                }
            }
        }

        public void Lights(bool on)
        {
            lights = on;
            if (!on) foreach (var r in blues) r.enabled = false;
        }

        public IEnumerator Doors(bool open)
        {
            float t = 0;
            var l0 = rearL ? rearL.localRotation : Quaternion.identity; var r0 = rearR ? rearR.localRotation : Quaternion.identity;
            // WP5: barn doors hinge at the outer edges, Y +100 / -100 from the closed pose (local, about the hinge pivot)
            var l1 = rearL0 * Quaternion.Euler(0, open ? 100f : 0f, 0); var r1 = rearR0 * Quaternion.Euler(0, open ? -100f : 0f, 0);
            while (t < 1f)
            {
                t += Time.deltaTime / .35f;
                if (rearL) rearL.localRotation = Quaternion.Slerp(l0, l1, t);
                if (rearR) rearR.localRotation = Quaternion.Slerp(r0, r1, t);
                yield return null;
            }
            DoorsOpen = open;
        }
        public bool DoorsOpen { get; private set; }
        /// <summary>Where the van is, or where it is driving to.</summary>
        public Vector3 Destination => Driving ? driveTarget : transform.position;
        Vector3 driveTarget;

        // ---- 23 Dec BLOCK: parked across a street, carving the NavMesh
        public bool BlockActive { get; private set; }
        NavMeshObstacle obstacle; Vector3 blockAxis; float blockHalf;

        public void SetBlock(bool on)
        {
            BlockActive = on;
            if (on)
            {
                if (!obstacle)
                {   // size from the renderers with the van turned to identity (world AABB == local box)
                    var keep = transform.rotation; transform.rotation = Quaternion.identity;
                    Bounds b = default; bool first = true;
                    foreach (var r in GetComponentsInChildren<MeshRenderer>(true)) { if (first) { b = r.bounds; first = false; } else b.Encapsulate(r.bounds); }
                    if (first) b = new Bounds(transform.position + Vector3.up, new Vector3(2.4f, 2.2f, 5.8f));
                    obstacle = gameObject.AddComponent<NavMeshObstacle>();
                    obstacle.shape = NavMeshObstacleShape.Box; obstacle.carving = true; obstacle.carveOnlyStationary = true;
                    obstacle.center = b.center - transform.position; obstacle.size = b.size;
                    transform.rotation = keep;
                }
                obstacle.enabled = true;
                bool longZ = obstacle.size.z >= obstacle.size.x;
                blockAxis = longZ ? transform.forward : transform.right; blockAxis.y = 0; blockAxis.Normalize();
                blockHalf = (longZ ? obstacle.size.z : obstacle.size.x) * .5f + 1.5f;   // 1.5 m beyond each end: nobody squeezes round the corner
                if (!PoliceOperation.BlockVans.Contains(this)) PoliceOperation.BlockVans.Add(this);
            }
            else
            {
                if (obstacle) obstacle.enabled = false;
                PoliceOperation.BlockVans.Remove(this);
            }
        }

        void OnDestroy() { PoliceOperation.BlockVans.Remove(this); }

        /// <summary>True if the segment a-b crosses this blocking van's long axis (XZ).</summary>
        public bool Blocks(Vector3 a, Vector3 b)
        {
            if (!BlockActive || Gone) return false;
            var c = transform.position; var p = c - blockAxis * blockHalf; var q = c + blockAxis * blockHalf;
            return Cross2(a, b, p, q);
        }

        static bool Cross2(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
        {
            float d1 = Side(c, d, a), d2 = Side(c, d, b), d3 = Side(a, b, c), d4 = Side(a, b, d);
            return d1 * d2 < 0f && d3 * d4 < 0f;
        }
        static float Side(Vector3 a, Vector3 b, Vector3 p) => (b.x - a.x) * (p.z - a.z) - (b.z - a.z) * (p.x - a.x);

        public float LoadedAt { get; private set; }
        public void Load(CrowdPerson p) { if (!Cage.Contains(p)) Cage.Add(p); LoadedAt = Time.time; }

        static float RearGap => 3.4f * Mathf.Max(1f, NewCityHooligan.DisplayScale * .7f);
        Vector3? driveFace;

        /// <summary>The rear doors point at the camera (its yaw never turns), so a hand-over at them is in plain view.</summary>
        public bool DoorsInView => Vector3.Dot(transform.forward, Quaternion.Euler(0, CityCameraRig.Design.Yaw, 0) * Vector3.forward) > .2f;

        /// <summary>25 Dec developer: "the van cannot be seen at the arrest, show its doors opening". The van comes to a prisoner and stops just past him,
        /// along the street, with its rear doors towards him and towards the camera. Without room for that it stops beside him as before.</summary>
        public IEnumerator ComeFor(Vector3 man)
        {
            var view = Quaternion.Euler(0, CityCameraRig.Design.Yaw, 0) * Vector3.forward; const int all = NavMesh.AllAreas;
            float best = float.MaxValue; Vector3 stop = man, face = Vector3.zero, turn = man; var from = transform.position;
            for (int i = 0; i < 4; i++)
            {
                var h = Quaternion.Euler(0, i * 90f, 0) * Vector3.forward; if (Vector3.Dot(h, view) < .2f) continue;
                var side = new Vector3(h.z, 0, -h.x);
                for (float ahead = RearGap + 3f; ahead <= RearGap + 9f; ahead += 2f)
                    for (int l = -2; l <= 2; l++)
                        for (int s = -1; s <= 1; s += 2)
                        {
                            var at = man + h * ahead + side * (l * 1.6f); var t = at - h * 3f + side * (s * 3.2f);
                            float cost = Vector3.Distance(from, t) * .2f + ahead + Mathf.Abs(l); if (cost >= best) continue;
                            if (Taken(at) || !Street(at) || !Street(at + h * 2.8f) || !Street(at - h * 2.8f) || !Street(at - h * RearGap) || !Street(t) || !PoliceOpenGround.Seen(at - h * RearGap)) continue;
                            if (NavMesh.Raycast(man, at - h * RearGap, out _, all) || NavMesh.Raycast(t, at, out _, all)) continue;
                            best = cost; stop = at; face = h; turn = t;
                        }
            }
            if (best < float.MaxValue)
            {
                var via = new List<Vector3>();
                var past = turn - face * 7f;   // coming from behind him: drive by on the side, never through him
                if (Vector3.Dot(from - man, face) < -4f && Street(past)) via.Add(past);
                via.Add(turn);
                return DriveTo(stop, true, 9f, via, face);
            }
            var near = man + (from - man).normalized * 7f; for (int i = 1; i < 8 && Taken(near); i++) near = man + Quaternion.Euler(0, i * 45f, 0) * (from - man).normalized * 7f;
            return DriveTo(NavMesh.SamplePosition(near, out var hit, 8f, all) ? hit.position : near, true);
        }
        /// <summary>26 Dec: another van stands there or is on its way there (two vans stood inside each other at the fan zone).</summary>
        public bool Taken(Vector3 at) { var op = PoliceMode.Op; if (!op) return false; foreach (var v in op.Vans) if (v && v != this && !v.Gone && ((v.Driving ? v.driveTarget : v.transform.position) - at).sqrMagnitude < 40f) return true; return false; }
        static bool Street(Vector3 p) => NavMesh.SamplePosition(p, out var h, .8f, NavMesh.AllAreas) && h.position.y < PoliceMode.StreetY + PoliceMode.MaxAboveStreet;

        /// <summary>Kinematic drive along a NavMesh path at up to 9 m/s with lights; optional points on the way and a heading to end with.</summary>
        public static float SpeedFactor = 1f;   // the Garage track of the station
        public IEnumerator DriveTo(Vector3 target, bool withLights, float speed = 9f, List<Vector3> via = null, Vector3? face = null)
        {
            speed *= SpeedFactor;
            driveTarget = target; driveFace = face; Parked = false; Driving = true; Lights(withLights);
            var path = new NavMeshPath();
            var corners = new List<Vector3>();
            var legs = via != null ? new List<Vector3>(via) : new List<Vector3>(); legs.Add(target); var at = transform.position;
            foreach (var leg in legs)
            {
                if (NavMesh.CalculatePath(at, leg, NavMesh.AllAreas, path) && path.corners.Length > 1) corners.AddRange(path.corners.Skip(1));
                else corners.Add(leg);
                at = leg;
            }
            float v = 0;
            foreach (var c in corners)
            {
                float t0 = Time.time;
                while (true)
                {
                    var d = c - transform.position; d.y = 0;
                    if (d.magnitude < .6f) break;
                    // 19 Dec: slow for sharp turns so a corner inside the turning circle is reached instead of orbited
                    // (a live van spawns at any heading); a stuck corner gives up after 12 s
                    if (Time.time - t0 > 12f) { transform.position = new Vector3(c.x, transform.position.y, c.z); break; }
                    var want = Quaternion.LookRotation(d.normalized);
                    float angle = Quaternion.Angle(transform.rotation, want);
                    float k = Mathf.Clamp01(1f - angle / 100f);
                    v = Mathf.MoveTowards(v, speed * Mathf.Max(.12f, k) * Mathf.Clamp01(d.magnitude / 4f + .25f), Time.deltaTime * 6f);
                    transform.rotation = Quaternion.RotateTowards(transform.rotation, want, Time.deltaTime * (90f + 150f * (1f - k)));
                    transform.position += transform.forward * Mathf.Min(v * Time.deltaTime, d.magnitude);
                    yield return null;
                }
            }
            if (face.HasValue)
            {   // the last few degrees: roll on slowly until it stands along the street
                var want = Quaternion.LookRotation(face.Value); float t0 = Time.time;
                while (Quaternion.Angle(transform.rotation, want) > 1f && Time.time - t0 < 3f)
                {
                    transform.rotation = Quaternion.RotateTowards(transform.rotation, want, Time.deltaTime * 80f);
                    transform.position += transform.forward * (.8f * Time.deltaTime);
                    yield return null;
                }
            }
            Driving = false; driveFace = null; Parked = true; Lights(false);
        }

        /// <summary>Transport (section 5 step 8): drive out with lights along the exit lane, then the prisoners count as
        /// in transit (booked at A3 custody, or live in A3 by <see cref="PoliceOperation"/>).</summary>
        public IEnumerator DriveOut(Vector3 lane)
        {
            yield return DriveTo(lane, true);
            Gone = true;
            Delivered += Count;
            gameObject.SetActive(false);
        }
    }
}
