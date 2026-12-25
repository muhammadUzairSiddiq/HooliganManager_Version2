using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.AI;
using Ids = HooliganManager.NewCity.CityPointIds;
using Random = UnityEngine.Random;

namespace HooliganManager.NewCity.Police
{
    /// <summary>
    /// WP10 P12: the screenplays of design section 7 as data on the operation clock. A2 "Kick-off" (7.4), A3 "Town Hall
    /// Protest" with Muster and live custody (7.1, 7.6), A4 "Away Train" with the regional train and the level crossing
    /// (7.3), A1 "First Shift" (7.6, mission 1). Names marked * are placeholders for client sign-off.
    /// Clock: one game minute = SecondsPerMinute real seconds (compressed so an operation is 2-4 minutes).
    /// </summary>
    public static partial class PoliceScenarios
    {
        /// <summary>19 Dec developer feedback: the mounted unit (horse and rider together) at 50% of its WP6 size.</summary>
        public const float HorseScale = .5f;

        public static void Setup(PoliceOperation op, CityArea area, Transform root)
        {
            areaShift = new Vector3(area.GroundRect.center.x, 0, area.GroundRect.center.y);
            Random.InitState(1009 + (int)area.Id);
            SimRandom.Begin(1009 + (int)area.Id);   // the Police AI rolls from its own stream (seeded in playtests, fresh in normal play)
            parked = ParkedVanSpots(area);
            var vans = new List<PoliceVanUnit>();   // live vans come per unit (SpawnForce) or on demand
            var mission = PoliceCampaign.Current;   // 22 Dec: the campaign table decides what this operation is (set by PoliceMode.RunMission / Run)
            if (mission != null && mission.Lesson > 0 && !PoliceLessons.Enabled && !PoliceLessons.Replaying) mission = PoliceCampaign.Pick(area.Id);   // 24 Dec: a lesson picked earlier (before the isolated save was set) never survives into a run with lessons off
            op.MissionNo = mission != null ? mission.No : 0; op.Difficulty = mission != null ? mission.Difficulty : 1f;
            if (mission != null && mission.Lesson > 0) { Lesson(op, area, root, vans, mission); return; }   // 23 Dec: the new-player ladder
            if (mission != null && mission.Kind == PoliceCampaign.Kind.Shift) { CityShift(op, area, root, vans, mission); return; }
            if (mission == null && PoliceCampaign.EndlessRequested) { CityShift(op, area, root, vans, null); return; }
            switch (area.Id)
            {
                case CityAreaId.A2_StadiumQuarter: KickOff(op, root, vans); break;
                case CityAreaId.A3_CivicSquare: TownHallProtest(op, root, vans); break;
                case CityAreaId.A4_RailwayStationYard: AwayTrain(op, root, vans, area); break;
                default: FirstShift(op, root, vans); break;
            }
            if (mission != null) op.Title = mission.Title;   // 25 Dec: mission 7 "Derby Day" was called KICK-OFF on every screen
            if (area.Id != CityAreaId.A1_MarketStreet) { int breaches = 0; op.OnBreach += l => breaches++; op.DebriefExtra += d => Scorecard(op, d, breaches); }   // 22 Dec: matchday scorecard (section 2.5)
        }

        // ------------------------------------------------------------------ spawning

        static string CallSign(string letter)
        {
            switch (letter) { case "A": return "Alpha"; case "B": return "Bravo"; case "C": return "Charlie"; case "D": return "Delta"; case "E": return "Echo"; case "M": return "Mike 1"; case "K9": return "Dog 1"; case "R": return "Rapid 1"; case "T": return "Traffic 1"; }
            return letter;
        }

        /// <summary>19 Dec: the parked police vans of the area dressing are merged static scenery (draw-call budget), so
        /// they stay parked. Live vans spawn only for the units that use one (riot teams carry their barriers from it;
        /// custody vans come on demand, see PoliceOperation): a few live vans instead of every parked van.
        /// This returns the parked spots, so a live van never lands on top of a parked one.</summary>
        static List<Vector3> ParkedVanSpots(CityArea area)
        {
            var spots = new List<Vector3>();
            foreach (var t in area.GetComponentsInChildren<Transform>(true))
                if ((t.name == "PoliceVan" || t.name == "PoliceRiotVan") && t.parent && (t.parent.name == "Vehicles" || t.parent.name == "Police Vehicles")) spots.Add(t.position);
            return spots;
        }

        static List<Vector3> parked = new List<Vector3>();

        /// <summary>A live van beside a unit: on the NavMesh, 7-12 m behind or beside its post, clear of parked vans.</summary>
        static PoliceVanUnit LiveVan(PoliceOperation op, Transform root, Vector3 at, float yaw, bool riot)
        {
            var rot = Quaternion.Euler(0, yaw, 0);
            Vector3[] offsets = { new Vector3(-7, 0, -4), new Vector3(7, 0, -4), new Vector3(0, 0, -9), new Vector3(-10, 0, 2), new Vector3(10, 0, 2), new Vector3(0, 0, -13) };
            Vector3 best = at + rot * offsets[0];
            foreach (var o in offsets)
            {
                var c = at + rot * o;
                if (!UnityEngine.AI.NavMesh.SamplePosition(c, out var hit, 3f, UnityEngine.AI.NavMesh.AllAreas) || !Reaches(at, hit.position)) continue;   // 25 Dec: not on the beach behind the sea wall
                bool clear = parked.All(s => (s - hit.position).sqrMagnitude > 36f) && op.Vans.All(v => !v || (v.transform.position - hit.position).sqrMagnitude > 36f);
                if (clear) { best = hit.position; break; }
            }
            var van = PoliceVanUnit.Spawn((riot ? "Riot van " : "Van ") + (op.Vans.Count + 1), riot, best, yaw + 90f, root);
            op.Vans.Add(van);
            return van;
        }

        static PoliceVanUnit NearestVan(List<PoliceVanUnit> vans, Vector3 p, HashSet<PoliceVanUnit> used, bool riot = false)
        {
            var v = vans.Where(x => x && !used.Contains(x) && (!riot || x.Riot)).OrderBy(x => (x.transform.position - p).sqrMagnitude).FirstOrDefault()
                    ?? vans.Where(x => x && !used.Contains(x)).OrderBy(x => (x.transform.position - p).sqrMagnitude).FirstOrDefault();
            if (v) used.Add(v);
            return v;
        }

        static PoliceTeam SpawnTeam(PoliceOperation op, Transform root, TeamRecord rec, Vector3 at, float yaw, PoliceVanUnit van)
        {
            var go = new GameObject("Team " + rec.letter);
            go.transform.SetParent(root, false);
            var t = go.AddComponent<PoliceTeam>();
            t.Letter = rec.letter; t.CallSign = CallSign(rec.letter); t.Unit = rec.unit; t.Home = at; t.Post = at; t.Van = van;
            var rot = Quaternion.Euler(0, yaw, 0);
            int n = Mathf.Max(1, rec.size - rec.injured);
            for (int i = 0; i < n; i++)
            {
                var pos = at + rot * new Vector3(((i % 3) - 1) * 1.5f, 0, -(i / 3) * 1.6f);
                PoliceBody b;
                switch (rec.unit)
                {
                    case UnitType.Riot:
                        b = PoliceBody.Spawn($"{t.CallSign} {i + 1}", NewCityHooligan.Character(NewCityHooligan.PoliceRiot), pos, yaw, go.transform);
                        b.WalkSpeed = 1.2f; b.RunSpeed = 3f; b.SprintSpeed = 3f; break;
                    case UnitType.Mounted:
                        pos = at + rot * new Vector3((i - .5f) * 2.6f, 0, 0);
                        b = PoliceBody.Spawn($"{t.CallSign} rider {i + 1}", NewCityHooligan.Character("Police_Horse_Mounted"), pos, yaw, go.transform, .45f, PoliceBody.FitMounted);
                        b.WalkSpeed = 1.7f; b.RunSpeed = 3.5f; b.SprintSpeed = 6f; break;
                    default:
                        b = PoliceBody.Spawn($"{t.CallSign} {i + 1}", NewCityHooligan.Character(rec.unit == UnitType.Dog ? NewCityHooligan.PoliceHandler : NewCityHooligan.PoliceFoot), pos, yaw, go.transform);
                        if (rec.unit == UnitType.Rapid) { b.WalkSpeed = 1.6f; b.RunSpeed = 4.6f; b.SprintSpeed = 6.5f; }   // 22 Dec Rapid Response: the fast team (cars abstracted as speed)
                        break;
                }
                b.IdleStyle(1);
                t.Officers.Add(b);
                if (rec.unit == UnitType.Dog)
                {
                    var d = PoliceBody.SpawnDog($"{t.CallSign} dog {i + 1}", pos + rot * Vector3.right * .9f, yaw, go.transform);
                    t.Dogs.Add(d);
                }
            }
            op.Teams.Add(t);
            return t;
        }

        static List<PoliceTeam> SpawnForce(PoliceOperation op, Transform root, List<PoliceVanUnit> vans, Func<TeamRecord, (Vector3 at, float yaw)?> place)
        {
            var used = new HashSet<PoliceVanUnit>();
            var teams = new List<PoliceTeam>();
            foreach (var rec in op.Career.teams)
            {
                var p = place(rec);
                if (p == null) continue;
                var van = rec.unit == UnitType.Riot ? LiveVan(op, root, p.Value.at, p.Value.yaw, true) : null;   // 19 Dec: only riot units bring a van (barriers)
                CityCrowd.KeepClear(p.Value.at, 6f);
                teams.Add(SpawnTeam(op, root, rec, p.Value.at, p.Value.yaw, van));
            }
            return teams;
        }

        static string[] Protesters => NewCityHooligan.Neutral;   // 20 Dec: a civic protest is townspeople in their own clothes (WP6b Neutral)

        /// <summary>26 Dec: the home fans had 145 m to walk in the 45 seconds before kick-off, so "All fans in before kick-off" could not be won.</summary>
        static List<Vector3> LastPart(List<Vector3> way, float metres)
        {
            float left = 0f; for (int i = way.Count - 1; i > 0; i--) { left += Vector3.Distance(way[i], way[i - 1]); if (left >= metres) return way.GetRange(i - 1, way.Count - i + 1); }
            return way;
        }
        static string Hhmm(float minute) => $"{(int)minute / 60:00}:{(int)minute % 60:00}";
        static System.Collections.IEnumerator CallWhenSeen(PoliceOperation op, CrowdGroup g, System.Action call)
        {
            float end = Time.time + 12f; while (Time.time < end && g && !PoliceOpenGround.Seen(g.Centre)) yield return new WaitForSeconds(.4f);
            if (g && op && !op.Finished) call();
        }

        public static CrowdGroup SpawnGroup(PoliceOperation op, Transform root, string title, GroupSide side, int count, Vector3 at, float anger, string ringleader = null, float temper = .22f)
        {
            at = Street(at);   // 25 Dec: every group stands in the open
            CityCrowd.KeepClear(at, 8f + Mathf.Sqrt(count) * 1.2f);
            var go = new GameObject("Group " + title);
            go.transform.SetParent(root, false);
            go.transform.position = at;
            var g = go.AddComponent<CrowdGroup>();
            g.Title = title; g.Side = side; g.Anger = anger;
            for (int i = 0; i < count; i++)
            {
                float ang = SimRandom.Range(0f, 6.2831853f), rad = Mathf.Sqrt(SimRandom.Value) * Mathf.Sqrt(count) * .9f;   // 22 Dec: spawn jitter from the seeded Police stream (UnityEngine.Random is shared with visuals: A2 runs diverged)
                var off = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * rad;
                var pos = at + new Vector3(off.x, 0, off.y);
                GameObject prefab = side == GroupSide.Away || side == GroupSide.Counter ? NewCityHooligan.RivalFan(title + i) :
                    side == GroupSide.Protest ? NewCityHooligan.Character(Protesters[i % Protesters.Length]) : NewCityHooligan.HomeFan(title + i);
                if (i == 0 && ringleader != null && side != GroupSide.Protest)   // WP6b section 3: Josh (blazer) is the top boy, the ringleader target
                    prefab = NewCityHooligan.Character(side == GroupSide.Away || side == GroupSide.Counter ? NewCityHooligan.RivalLeader : NewCityHooligan.HomeLeader);
                var body = PoliceBody.Spawn($"{title} {i + 1}", prefab, pos, SimRandom.Range(0f, 360f), go.transform);
                var p = CrowdPerson.Create(body, g, SimRandom.Range(0f, temper));
                if (i == 0 && ringleader != null) { p.Ringleader = true; p.Nickname = ringleader; p.Temper = temper + .1f; }
                g.Add(p);
            }
            PoliceOperation.Groups.Add(g);
            return g;
        }

        /// <summary>20 Dec carry-over (section 9.4): a firm's turnout follows its career strength (the new-career
        /// strengths give the authored sizes); a booked ringleader lowers it by 2, a lost operation raises it by 2.</summary>
        static int Turnout(PoliceOperation op, string firm, int authored)
        {
            if (op.Career == null) return authored;
            int baseline = firm == "Riverside" ? 16 : firm == "Portgate" ? 14 : 10;
            return Mathf.Clamp(Mathf.RoundToInt(authored * op.Career.Firm(firm).strength / (float)baseline * op.Difficulty), Mathf.Max(1, authored / 2), authored * 3);   // 22 Dec: campaign difficulty scales the turnout
        }

        static Vector3 P(string id, float x, float z) => PoliceMode.Point(id, new Vector3(x, 0, z));
        /// <summary>23 Dec (seamless city): A2/A3/A4 are shifted in the world after stream-layout:apply. V() takes area-local design coordinates and adds the area shift (0 before apply).</summary>
        static Vector3 areaShift;
        /// <summary>A plain offset (no area shift): added to a world position that already comes from a CityPoint or Snap.</summary>
        static Vector3 D(float x, float z) => new Vector3(x, 0, z);
        static Vector3 V(float x, float z) => new Vector3(x + areaShift.x, 0, z + areaShift.z);

        static void EnterGate(PoliceOperation op, CrowdGroup g)
        {   // fans go in: they leave the live cast one by one at the gate
            op.StartCoroutine(Enter(g));
        }
        static IEnumerator Enter(CrowdGroup g)
        {
            foreach (var m in g.Members.ToList())
            {
                if (!m || !m.Free) continue;
                m.Current = CrowdPerson.State.Gone; m.gameObject.SetActive(false);
                yield return new WaitForSeconds(.25f);
            }
        }

        static Material puff;
        static GameObject Flare(Transform holder)
        {
            var go = new GameObject("Flare (red smoke)");
            go.transform.SetParent(holder, false);
            go.transform.localPosition = new Vector3(.3f, 2.1f, .2f);
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main; main.startLifetime = 2.6f; main.startSpeed = 1.1f; main.startSize = new ParticleSystem.MinMaxCurve(.5f, .9f); main.maxParticles = 36; main.startRotation = new ParticleSystem.MinMaxCurve(0f, 6.28f);
            main.startColor = new Color(.95f, .12f, .08f, .75f); main.simulationSpace = ParticleSystemSimulationSpace.World;
            var em = ps.emission; em.rateOverTime = 14f;
            var shape = ps.shape; shape.shapeType = ParticleSystemShapeType.Cone; shape.angle = 12f; shape.radius = .05f;
            go.transform.localRotation = Quaternion.Euler(-90, 0, 0);
            var r = go.GetComponent<ParticleSystemRenderer>();
            // 25 Dec: soft round puffs that grow and fade (it was a stack of solid red squares)
            var grow = ps.sizeOverLifetime; grow.enabled = true; grow.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0, .5f, 1, 2.2f));
            var fade = ps.colorOverLifetime; fade.enabled = true; var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(new Color(1f, .75f, .55f), 0f), new GradientColorKey(Color.white, .15f), new GradientColorKey(new Color(.75f, .7f, .7f), 1f) }, new[] { new GradientAlphaKey(.9f, 0f), new GradientAlphaKey(.55f, .4f), new GradientAlphaKey(0f, 1f) }); fade.color = g;
            if (!puff)
            {
                var tex = new Texture2D(64, 64, TextureFormat.RGBA32, true) { name = "Soft puff", wrapMode = TextureWrapMode.Clamp }; var px = new Color32[64 * 64];
                for (int y = 0; y < 64; y++) for (int x = 0; x < 64; x++) { float d = Mathf.Clamp01(1f - new Vector2(x - 31.5f, y - 31.5f).magnitude / 31.5f); px[y * 64 + x] = new Color32(255, 255, 255, (byte)(255 * d * d * (3 - 2 * d))); }
                tex.SetPixels32(px); tex.Apply(true, true);
                puff = new Material(Shader.Find("Sprites/Default")) { name = "Flare smoke", mainTexture = tex };
            }
            r.sharedMaterial = puff;
            return go;
        }

        // ------------------------------------------------------------------ A2 Stadium Quarter: "Kick-off" (7.4)

        static void KickOff(PoliceOperation op, Transform root, List<PoliceVanUnit> vans)
        {
            op.Title = "KICK-OFF"; op.Card = "RIVERSIDE v PORTGATE · KO 15:00"; op.SetMatch("RIVERSIDE FC", "PORTGATE", 15 * 60);
            op.StartMinute = 14 * 60 + 30; op.EndMinute = 16 * 60 + 50; op.SecondsPerMinute = 1.5f;
            op.ExitLane = P(Ids.A2_LaneWestHome, -125, -20);
            var teams = SpawnForce(op, root, vans, r =>
                r.letter == "A" ? (V(-42, -25), 0f) : r.letter == "B" ? (V(-33, -25), 0f) : r.letter == "C" ? (V(-24, -25), 0f) :
                r.letter == "K9" ? (V(-15, -25), 0f) : r.unit == UnitType.Rapid ? (V(-6, -25), 0f) : r.unit == UnitType.Traffic ? (V(-51, -25), 0f) : r.unit == UnitType.Mounted ? (P(Ids.A2_HoldingMounted, -36, 3), 90f) : ((Vector3, float)?)null);
            if (!op.Vans.Any(v => v && !v.Riot)) LiveVan(op, root, P(Ids.A2_BarrierFanZone, 0, -10), 0f, false);   // a prisoner van staged by the fan zone (the exit lane is 175 m away: 56 s to arrive, escorts walked 110 s)
            var A = teams.FirstOrDefault(t => t.Letter == "A"); var C = teams.FirstOrDefault(t => t.Letter == "C");
            var M = teams.FirstOrDefault(t => t.Unit == UnitType.Mounted);

            var homeRoute = LastPart(PoliceOpenGround.SeenWay(PoliceMode.RoutePoints(Ids.A2_RouteHomeMain)), 40f);   // 25 Dec: the away fans came from behind the stadium, their flare call was a wall on the screen
            var awayRoute = PoliceOpenGround.SeenWay(PoliceMode.RoutePoints(Ids.A2_RouteAway));
            var home = SpawnGroup(op, root, "HOME FANS", GroupSide.Home, 10, homeRoute.Count > 0 ? homeRoute[0] : V(-120, -15), .1f);
            var away = SpawnGroup(op, root, "AWAY FANS", GroupSide.Away, 12, awayRoute.Count > 0 ? awayRoute[0] : V(100, 112), .3f, null, .3f);
            var firm = SpawnGroup(op, root, "RIVERSIDE FIRM", GroupSide.Firm, Turnout(op, "Riverside", 14), Street(P(Ids.A2_PubFirm, -66, 63.5f) + D(4, 2)), .38f, "Big Col", .3f);
            var pen = P(Ids.A2_GateEast, 70, 18.5f);
            op.EscortDestination[away] = pen;
            var split = P(Ids.A2_BarrierFanZone, 50, 4);

            var o1 = op.AddObjective("All fans in before kick-off, no gate closed");
            var o2 = op.AddObjective("Keep the firms apart");
            var o3 = op.AddObjective("No barrier line breached");
            op.OnClash += (a, b) => { if (a.Side == GroupSide.Firm || b.Side == GroupSide.Firm) o2.Failed = true; };
            op.OnBreach += l => o3.Failed = true;
            op.EvaluateAtEnd = o => o == o2 ? !o2.Failed : o == o3 ? !o3.Failed : o.Done;
            home.OnArrived = g => EnterGate(op, g);
            away.OnArrived = g => { g.Hold = true; op.Feed("Away fans in the pen", "icon_check"); };

            op.Urgent("AWAY FANS · STATION ROAD", () => away.Centre, () => op.Minute < 14 * 60 + 40 && !away.Arrived, 1);
            op.Urgent("FIRM · GATE STREET", () => firm.Centre, () => firm.Moving && !firm.Dispersed && firm.LiveCount > 0 && !firm.BlockedBy, 3);

            op.At("14:30", "gates open", () =>
            {
                op.Radio("Control", "Gates open. Away lot coming up Station Road.");
                home.SetRoute(homeRoute.Skip(1)); away.SetRoute(awayRoute.Skip(1));
                foreach (var m in firm.Members) if (m) m.Body.SetBoolOnce("Chanting", true);
                if (C) C.Suggested = TeamTask.Separate;
                if (M) M.Suggested = TeamTask.Intervene;
                if (A) A.Suggested = TeamTask.Patrol;
            });
            op.At("14:40", "firm leaves the pub", () =>
            {
                op.Radio("Mike 1", "Twenty-plus off the pub, heading east.");
                firm.Anger = Mathf.Max(firm.Anger, .55f);
                firm.SetRoute(new[] { V(-50, 76), V(-46, 84), V(30, 86), V(96, 80), V(96, 34) }.Select(Snap));
                op.Feed("Firm leaving the pub", "icon_alert", firm.Centre);
                op.StartCoroutine(CallWhenSeen(op, firm, () => op.GroupCall("FIRM", "icon_people", () => firm.Centre, () => firm.Moving && !firm.Dispersed && firm.LiveCount > 0 && !firm.BlockedBy, t => op.HoldGroup(t, firm), UnitType.Riot)));   // 26 Dec: they come out behind the pub; the call waits until the camera can see them
            });
            Transform barrier = null; bool barrierUp = false;
            op.At("14:48", "barrier dragged over", () =>
            {
                var model = PoliceMode.BarrierModel();
                var at = Snap(split + D(0, 7));
                if (model)
                {
                    var b = UnityEngine.Object.Instantiate(model, root); b.name = "Barrier (dragged)";
                    b.transform.SetPositionAndRotation(at, Quaternion.Euler(0, 90f, 0) * Quaternion.Euler(85f, 0, 0));
                    barrier = b.transform;
                }
                var lad = home.Members.Concat(firm.Members).FirstOrDefault(m => m && m.Free);
                if (lad) lad.Body.SetBool("Pushing", true);   // S5 push on the barrier (bool hold on AC_Fan)
                op.Radio("Alpha", "Barrier's down, fan zone.");
                op.Missiles++;
                var mk = op.AddMarker(null, "icon_block", "BARRIER", at, t =>
                {
                    if (barrier) op.StartCoroutine(PoliceActions.ResetBarrier(op, t, barrier, () => { barrierUp = true; op.Order(+2, "barrier reset"); op.Feed("Barrier reset", "icon_check"); }));
                }, () => op.NearestFreeTeam(at, t => t.Unit == UnitType.Foot));
                mk.Live = () => !barrierUp;   // 25 Dec: the call stayed open after the barrier was back up
                op.Urgent("BARRIER DOWN · FAN ZONE", () => at, () => !barrierUp && op.Minute < 15 * 60, 4);
                op.StartCoroutine(AutoReset(op, at, () => barrierUp, t => { mk.Done = true; mk.Send(t); }));
            });
            op.At("14:55", "flare in the away queue", () => op.StartCoroutine(CallWhenSeen(op, away, () =>   // 26 Dec: the call came while they walked behind the stadium
            {
                if (!barrierUp) { op.Feed("Home and away routes mixing at the split", "icon_alert"); home.Anger += .15f; away.Anger += .2f; }
                var holder = away.Members.Where(m => m && m.Free && !m.Ringleader).OrderBy(m => SimRandom.Value).FirstOrDefault();
                if (!holder) return;
                holder.ForcedMood = (int)PersonMood.Violent; holder.Nickname = "flare holder";
                holder.Body.Trigger("Cheer");
                Flare(holder.transform);
                op.Missiles++; op.Order(-3, "flare");
                op.Radio("Control", "Pyro, East Gate queue.");
                var flare = op.AddMarker(holder.transform, "icon_alert", "FLARE", default, t => op.StartCoroutine(PoliceActions.Arrest(op, t, holder, false)));
                op.Urgent("FLARE · EAST GATE QUEUE", () => holder ? holder.Position : pen, () => holder && holder.Free, 5);
                op.At(Hhmm(op.Minute + 10), "flare left alone", () => { if (holder && holder.Free && !(flare.Sent && flare.Sent.Available < flare.Sent.Strength)) {   // 25 Dec: no penalty while officers are on their way to him
                    op.Order(-5, "flare left"); away.Anger = Mathf.Min(1, away.Anger + .25f); } });
            })));
            op.At("15:00", "kick-off", () =>
            {
                op.Radio("Control", "Kick-off. Late ones running for the gates.");
                op.Feed("KICK-OFF", "icon_flag");
                bool homeIn = home.Arrived || home.LiveCount == 0;
                bool awayIn = away.Arrived || Vector3.Distance(away.Centre, pen) < 25f;
                if (homeIn && awayIn) o1.Done = true; else o1.Failed = true;
                foreach (var m in home.Members) if (m && m.Free) m.Body.Run(homeRoute.Last());
                if (A) A.Suggested = TeamTask.Patrol;
            });
            op.At("15:20", "fight at the Matchday Grill", () =>
            {
                var grill = Street(P(Ids.A2_ShopGrill, 0, 2.2f) + D(0, -3));
                var h = SpawnGroup(op, root, "GRILL QUEUE", GroupSide.Home, 2, grill, .6f);
                var a = SpawnGroup(op, root, "LATE AWAY FAN", GroupSide.Away, 1, grill + D(1.2f, 0), .6f);
                var p1 = h.Members[0]; var p2 = a.Members[0];
                p1.ForcedMood = p2.ForcedMood = (int)PersonMood.Violent;
                op.Fights.Add((p1, p2, Time.time)); op.FightsStarted++; op.Order(-8, "fight at the grill");
                op.AddMarker(p1.transform, "icon_alert", "FIGHT", default, t => op.Issue(t, TeamTask.Intervene, grill, h, null));
                op.Urgent("FIGHT · MATCHDAY GRILL", () => grill, () => op.Fights.Any(f => f.a == p1 || f.b == p2), 6);
            });
            op.At("15:45", "half-time", () =>
            {
                op.Radio("Bronze", "Half-time. Watch the pub.");
                if (firm.LiveCount > 0 && !firm.Dispersed) { firm.Anger = Mathf.Min(1, firm.Anger + .15f); foreach (var m in firm.Members) if (m && m.Free) m.Body.SetBoolOnce("Chanting", true); }
            });
            op.At("15:58", "hold the split", () =>
            {
                op.Radio("Bronze", "Put a line at the fan zone before they score.");
                op.GroupCall("FAN ZONE", "icon_block", () => split, () => op.Minute < 16 * 60 + 20 && !PoliceOperation.Lines.Any(l => l && !l.Breached && Vector3.Distance(l.Centre, split) < 20f), t => op.Issue(t, TeamTask.Separate, split, null, null));
            });
            op.At("16:20", "goal Riverside", () =>
            {
                op.Radio("Mike 1", "They're on the barriers.");
                op.Feed("GOAL RIVERSIDE", "icon_flag");
                var zone = SpawnGroup(op, root, "FAN ZONE", GroupSide.Home, 8, P(Ids.A2_FanZone, 18, 4) + D(14, 0), .75f);
                foreach (var m in zone.Members) m.Body.Trigger("Celebrate");
                zone.Go(Snap(split + D(18, 2)), true);
                bool lineAtSplit = PoliceOperation.Lines.Any(l => l && !l.Breached && Vector3.Distance(l.Centre, split) < 20f);
                if (!lineAtSplit)
                {
                    op.Order(-15, "split breached"); o3.Failed = true;
                    op.Feed("FAN ZONE SPLIT BREACHED", "icon_alert", split);
                }
                op.Urgent("GOAL · FAN ZONE SPLIT", () => zone.Centre, () => zone.Moving && zone.LiveCount > 0, 7);
            });
            op.At("16:50", "full time", () =>
            {
                op.Radio("Control", "Full time. Checkpoint.");
                // WP6b clip map: Riverside won (goal 16:20); the away side is defeated at the final whistle, the home side celebrates
                foreach (var g in PoliceOperation.Groups) foreach (var m in g.Members)
                    if (m && m.Free && (g.Side == GroupSide.Away || g.Side == GroupSide.Home)) m.Body.Trigger(g.Side == GroupSide.Away ? "MX_Defeated" : "Cheer");
            });
        }

        static IEnumerator AutoReset(PoliceOperation op, Vector3 at, Func<bool> done, Action<PoliceTeam> send)
        {   // patrol pairs reset a fallen barrier on their own if they are close (section 3 PATROL)
            while (!done() && !op.Finished)
            {
                var t = op.Teams.FirstOrDefault(x => x && x.Task == TeamTask.Patrol && x.Available >= 2 && Vector3.Distance(x.Centre, at) < 18f);
                if (t) { op.Feed($"{t.CallSign} resetting the barrier", "icon_block"); send(t); yield break; }
                yield return new WaitForSeconds(1f);
            }
        }

        static Vector3 Snap(Vector3 p) => PoliceMode.StreetSnap(p, 10f);
        /// <summary>25 Dec developer: "no task inside or behind a building". The nearest open ground the camera sees and the first team can walk to.</summary>
        static Vector3 Street(Vector3 p) { var t = PoliceMode.Op ? PoliceMode.Op.Teams.FirstOrDefault(x => x) : null; return PoliceOpenGround.Near(Snap(p), t ? t.Eye : (Vector3?)null); }

        // ------------------------------------------------------------------ A3 Civic Square: Muster + "Town Hall Protest" (7.1, 7.6)

        static void TownHallProtest(PoliceOperation op, Transform root, List<PoliceVanUnit> vans)
        {
            op.Title = "TOWN HALL PROTEST"; op.Card = "MUSTER 11:00 · PROTEST AT NOON";
            op.StartMinute = 11 * 60; op.EndMinute = 12 * 60; op.SecondsPerMinute = 2.2f;
            op.ExitLane = P(Ids.A3_LaneEast, 95, 30);
            op.LiveBooking = true;
            op.CustodyDoor = Snap(P(Ids.A3_Custody, 77, 10.5f));
            Vector3 Bay(int i) => P(Ids.A3_PoliceBay(i), 68.2f + (i - 1) * 3.6f, 0) + D(0, -4.5f);
            var teams = SpawnForce(op, root, vans, r =>
                r.letter == "A" ? (Bay(1), 0f) : r.letter == "B" ? (Bay(3), 0f) : r.letter == "C" ? (Bay(5), 0f) :
                r.letter == "K9" ? (Bay(6) + D(2, 0), 0f) : r.unit == UnitType.Rapid ? (Bay(2), 0f) : r.unit == UnitType.Traffic ? (Bay(4), 0f) : r.unit == UnitType.Mounted ? (P(Ids.A3_Stable, 86, -5) + D(-5, -6), 270f) : ((Vector3, float)?)null);
            var C = teams.FirstOrDefault(t => t.Letter == "C"); var A = teams.FirstOrDefault(t => t.Letter == "A");

            var march = PoliceOpenGround.SeenWay(PoliceMode.RoutePoints(Ids.A3_RouteProtest));
            var bus = PoliceOpenGround.SeenWay(PoliceMode.RoutePoints(Ids.A3_RouteBus));
            var protest = SpawnGroup(op, root, "TOWN HALL PROTEST", GroupSide.Protest, 14, march.Count > 0 ? march[0] : V(95, 30), .22f, null, .2f);
            var counter = SpawnGroup(op, root, "COUNTER-PROTEST", GroupSide.Counter, 10, bus.Count > 0 ? bus[0] : V(-60, -8), .42f, "Dazza", .3f);
            var westRoad = Snap(V(-32, -8));

            var o1 = op.AddObjective("Keep the march and the counter-protest apart");
            var o2 = op.AddObjective("No barrier line breached");
            var o3 = op.AddObjective("Book every prisoner at custody", false);
            op.OnClash += (a, b) => o1.Failed = true;
            op.OnBreach += l => o2.Failed = true;
            op.EvaluateAtEnd = o => o == o1 ? !o1.Failed : o == o2 ? !o2.Failed : o.Done;

            op.Urgent("COUNTER-PROTEST · WEST ROAD", () => counter.Centre, () => counter.LiveCount > 0 && !counter.Dispersed && !counter.BlockedBy, 2);

            op.At("11:00", "muster", () =>
            {
                op.Radio("Control", "Town Hall protest at noon. Counter lot gathering at the bus station.");
                if (CityCameraRig.Instance) CityCameraRig.Instance.FocusOn(V(70, -4), true);
                foreach (var t in teams) foreach (var o in t.Officers) if (o) o.IdleStyle(1);   // Idle_FoldArms beside the vans
                if (C) C.Suggested = TeamTask.Separate;
                if (A) A.Suggested = TeamTask.Patrol;
            });
            op.At("11:01", "briefing", () =>
            {
                op.Radio("Bronze", "Nobody gets to the square who shouldn't. Nobody.");
                foreach (var t in teams) if (t.Officers.Count > 0 && t.Officers[0]) t.Officers[0].Trigger("Point");
                if (teams.Count > 0 && teams[0].Officers.Count > 0 && teams[0].Officers[0]) teams[0].Officers[0].SetBool("Talking", true);   // WP6b O30 the briefer talks, the rest fold their arms
            });
            op.At("11:03", "deploy", () => { if (teams.Count > 0 && teams[0].Officers.Count > 0 && teams[0].Officers[0]) teams[0].Officers[0].SetBool("Talking", false); if (CityCameraRig.Instance) CityCameraRig.Instance.FocusOn(V(10, -6)); });
            op.At("11:04", "march sets off", () =>
            {
                protest.SetRoute(march.Skip(1));
                foreach (var m in protest.Members) if (m) m.Body.SetBoolOnce("Chanting", true);
                op.Feed("Protest march on Hall Street", "icon_people", protest.Centre);
            });
            op.At("11:08", "counter-group out of the bus station", () =>
            {
                counter.SetRoute(bus.Skip(1));
                op.Radio("Control", "Counter-group leaving the bus station. Twenty yards from trouble.");
                op.GroupCall("COUNTER", "icon_people", () => counter.Centre, () => counter.LiveCount > 0 && !counter.Dispersed && !counter.BlockedBy, t => op.HoldGroup(t, counter), UnitType.Riot);
            });
            op.At("11:18", "bottle thrown", () =>
            {
                var thrower = counter.Members.Where(m => m && m.Free && !m.Ringleader).OrderBy(m => SimRandom.Value).FirstOrDefault();
                if (!thrower) return;
                thrower.ForcedMood = (int)PersonMood.Violent; thrower.Nickname = "bottle thrower";
                thrower.Body.Face(protest.Centre); thrower.Body.Trigger("Throw");
                op.Missiles++; op.Order(-3, "bottle thrown");
                op.Radio("Charlie", "Bottle over from the counter lot.");
                op.AddMarker(thrower.transform, "icon_alert", "BOTTLE", default, t => op.StartCoroutine(PoliceActions.Arrest(op, t, thrower, false)));
                op.Urgent("BOTTLE THROWER · CIVIC SQUARE", () => thrower ? thrower.Position : counter.Centre, () => thrower && thrower.Free, 5);
            });
            op.At("11:28", "ringleader marked", () =>
            {
                var r = counter.Ringleader;
                if (!r || !r.Free) return;
                r.Spotted = true; r.ForcedMood = (int)PersonMood.Violent;
                op.Radio("Bronze", "That's Dazza. Lift him and the rest go home.");
                op.AddMarker(r.transform, "icon_alert", "RINGLEADER", default, t => op.StartCoroutine(PoliceActions.Arrest(op, t, r, false)));
                op.Urgent("RINGLEADER · DAZZA", () => r ? r.Position : counter.Centre, () => r && r.Free, 6);
            });
            op.At("11:35", "counter pushes", () =>
            {
                if (counter.LiveCount == 0 || counter.Dispersed) return;
                counter.Anger = Mathf.Min(1, counter.Anger + .2f);
                counter.Go(Snap(protest.Centre), false);
            });
            op.At("11:50", "march disperses", () =>
            {
                protest.Disperse(op.ExitLane);
                op.Feed("March heading home", "icon_check");
                var r = counter.Ringleader;
                if (!r || !r.Free || counter.Anger < .4f) { counter.Disperse(Snap(bus.Count > 0 ? bus[0] : V(-60, -8))); }
            });
            op.At("11:58", "vans to custody", () => { foreach (var v in op.Vans.ToList()) if (v && v.Count > 0) op.SendVan(v); });
            op.At("12:00", "end", () => o3.Done = op.Arrests == 0 || op.Booked + op.Bailed >= op.Arrests);
        }

        // ------------------------------------------------------------------ A4 Railway Station Yard: "Away Train" (7.3)

        static void AwayTrain(PoliceOperation op, Transform root, List<PoliceVanUnit> vans, CityArea area)
        {
            op.Title = "AWAY TRAIN"; op.Card = "PORTGATE TRAIN DUE 13:45";
            op.StartMinute = 13 * 60 + 44; op.EndMinute = 14 * 60 + 30; op.SecondsPerMinute = 2.4f;
            op.ExitLane = P(Ids.A4_LaneWest, -115, -34);
            var teams = SpawnForce(op, root, vans, r =>
                r.letter == "A" ? (V(20, -16), 0f) : r.letter == "B" ? (V(26, -16), 0f) : r.letter == "C" ? (V(34, -17), 0f) :
                r.letter == "K9" ? (V(46, -16), 0f) : r.unit == UnitType.Rapid ? (V(52, -16), 0f) : r.unit == UnitType.Traffic ? (V(14, -16), 0f) : r.unit == UnitType.Mounted ? (V(12, -20), 0f) : ((Vector3, float)?)null);
            var train = PoliceTrain.Create(area, root, op);
            var route = PoliceOpenGround.SeenWay(PoliceMode.RoutePoints(Ids.A4_RouteAway));   // 25 Dec: they waited for their escort behind the station building
            var arrival = route.Count > 0 ? Snap(route[0]) : Snap(P(Ids.A4_Arrival, 0, 25));
            var south = Snap(PoliceOpenGround.SeenEnd(route, P(Ids.A4_LaneSouth, 67, -76)));
            CrowdGroup away = null, core = null, ambush = null, north = null;

            var o1 = op.AddObjective("Get the away fans to the stadium road: no clash");
            var o2 = op.AddObjective("Keep the firms apart");
            op.OnClash += (a, b) => { o2.Failed = true; if (a == away || b == away) o1.Failed = true; };
            op.OnEscortDelivered += g => { if (g == away && !o1.Failed) o1.Done = true; };
            op.EvaluateAtEnd = o => o == o2 ? !o2.Failed : o == o1 ? o1.Done || away && away.Arrived && !o1.Failed : o.Done;

            op.Urgent("AWAY TRAIN · PLATFORM 1", () => P(Ids.A4_Arrival, 0, 25), () => away == null, 1);
            op.At("13:44", "crossing alarm", () =>
            {
                op.Radio("Control", "Portgate train in. Big lot.");
                train.Arrive(-8f, () =>
                {
                    away = SpawnGroup(op, root, "AWAY FANS", GroupSide.Away, 12, arrival, .35f, null, .3f);
                    foreach (var m in away.Members) if (m) m.Body.SetBoolOnce("Chanting", true);
                    away.SetRoute(route.Skip(1).Take(2));
                    away.OnArrived = g => { if (g.Route.Count > 0 && (g.Route.Last().z - areaShift.z < -60 || Vector3.Distance(g.Centre, south) < 12f)) g.Hold = true; }; // area-local z (A4 is shifted by -180)
                    op.EscortDestination[away] = south;
                    op.Urgent("AWAY FANS · FORECOURT", () => away.Centre, () => away && !away.Escort && !away.Arrived, 2);
                    op.Feed("Away fans off the train", "icon_people", away.Centre);
                    op.GroupCall("ESCORT", "icon_people", () => away.Centre, () => away && away.LiveCount > 0 && !away.Escort && !away.Arrived, t => op.Issue(t, TeamTask.Escort, south, away, null), UnitType.Foot);
                });
                core = SpawnGroup(op, root, "AWAY CORE", GroupSide.Away, Turnout(op, "Portgate", 4), Snap(P(Ids.A4_ShopCafe, -49, -19.5f) + D(3, 3)), .5f, "Portgate leader", .32f);
            });
            op.At("13:50", "core hangs back", () => op.Radio("Mike 1", "Their lads aren't moving with the rest."));
            op.At("13:55", "Riverside ambush", () =>
            {
                int size = Mathf.Clamp(op.Career.Firm("Riverside").strength / 2, 4, 10);
                ambush = SpawnGroup(op, root, "RIVERSIDE FIRM", GroupSide.Firm, size, PoliceOpenGround.SeenStart(Snap(P(Ids.A4_LaneWest, -115, -34) + D(6, 0)), Snap(V(-8, -10))), .55f, op.Career.intel ? null : "Big Col", .3f);
                ambush.Go(Snap(V(-8, -10)), false);
                op.Radio("Bronze", "Here they come. Keep them apart.");
                op.GroupCall("FIRM", "icon_people", () => ambush.Centre, () => ambush.LiveCount > 0 && !ambush.Dispersed && !ambush.BlockedBy, t => op.HoldGroup(t, ambush), UnitType.Riot);
                op.Urgent("RIVERSIDE FIRM · STATION APPROACH", () => ambush.Centre, () => ambush.LiveCount > 0 && !ambush.Dispersed && !ambush.BlockedBy, 4);
            });
            op.At("14:00", "North End at the crossing", () =>
            {
                north = SpawnGroup(op, root, "NORTH END", GroupSide.Firm, Turnout(op, "North End", 6), Snap(P(Ids.A4_Corner, 59.5f, 59.6f)), .5f, null, .3f);
                north.SetRoute(new[] { Snap(V(66, 44)), Snap(V(66, 10)), Snap(P(Ids.A4_TaxiRank, 58.5f, -9)) });
                op.Radio("Control", "North End lads at the crossing. Train due.");
                op.GroupCall("NORTH END", "icon_people", () => north.Centre, () => north.LiveCount > 0 && north.Moving && !north.Dispersed && !north.BlockedBy, t => op.HoldGroup(t, north));
                op.Urgent("NORTH END · LEVEL CROSSING", () => north.Centre, () => north.LiveCount > 0 && north.Moving && !north.BlockedBy, 3);
            });
            op.At("14:02", "train in three", () => op.Radio("Alpha", "Train in three. Hold them or run them?"));
            op.At("14:05", "runner to the taxi rank", () =>
            {
                if (!core || core.LiveCount == 0) return;
                var r = core.Ringleader ?? core.Leader;
                if (!r || !r.Free) return;
                r.ForcedMood = (int)PersonMood.Violent;
                r.Current = CrowdPerson.State.Fleeing;
                r.Body.Sprint(Street(P(Ids.A4_TaxiRank, 58.5f, -9)));
                core.Go(Snap(P(Ids.A4_TaxiRank, 58.5f, -9)), true);
                op.Radio("Dog 1", "Runner, taxi rank.");
                op.AddMarker(r.transform, "icon_alert", "RUNNER", default, t => op.StartCoroutine(PoliceActions.Arrest(op, t, r, false)));
                op.Urgent("RUNNER · TAXI RANK", () => r ? r.Position : core.Centre, () => r && r.Arrestable && r.Current == CrowdPerson.State.Fleeing, 6);
            });
            op.At("14:20", "column leaves", () =>
            {
                if (away && !away.Escort && !away.Arrived) { away.SetRoute(route.Skip(3)); op.Feed("Away fans walking on without an escort", "icon_alert"); }
            });
        }

        // ------------------------------------------------------------------ A1 Market Street: Mission 1 "First Shift" (7.6)

        static void FirstShift(PoliceOperation op, Transform root, List<PoliceVanUnit> vans)
        {
            op.Title = "FIRST SHIFT"; op.Card = "MARKET STREET · CITY SHIFT";
            op.StartMinute = 12 * 60; op.EndMinute = 12 * 60 + 48; op.SecondsPerMinute = 2.2f;   // 20 Dec: 48 min so the last arrest reaches the van
            op.ExitLane = P(Ids.A1_LaneSouth, 70, -95);
            var teams = SpawnForce(op, root, vans, r =>
                r.letter == "A" ? (P(Ids.A1_PoliceBay, -20, 4.6f) + D(-4, -3), 0f) : r.letter == "B" ? (P(Ids.A1_PoliceBay, -20, 4.6f) + D(4, -3), 0f) : r.unit == UnitType.Rapid ? (P(Ids.A1_PoliceBay, -20, 4.6f) + D(0, -7), 0f) : r.unit == UnitType.Traffic ? (P(Ids.A1_PoliceBay, -20, 4.6f) + D(-8, -7), 0f) : ((Vector3, float)?)null);
            if (op.Vans.Count == 0) { var v = PoliceVanUnit.Spawn("Van 1", false, V(-30, 4.6f), 90, root); op.Vans.Add(v); }
            var o1 = op.AddObjective("Answer every call");
            int answered = 0, calls = 0;
            void Call() { calls++; }
            op.OnArrest += p => answered++;
            op.EvaluateAtEnd = o => answered + op.Calms >= Mathf.Max(1, calls - 1);

            op.At("12:01", "start of shift", () => op.Radio("Control", "Quiet one, Alpha. Shout if it isn't."));
            op.At("12:02", "shoplifter", () =>
            {
                Call();
                var g = SpawnGroup(op, root, "SHOPLIFTER", GroupSide.Home, 1, Snap(P(Ids.A1_ShopPatels, -49, 8.5f) + D(0, -3)), .9f);
                var p = g.Members[0]; p.ForcedMood = (int)PersonMood.Violent; p.Current = CrowdPerson.State.Fleeing; p.Nickname = "shoplifter";
                p.Body.Sprint(PoliceOpenGround.Run(p.Position, Vector3.right, 45f));   // 25 Dec: along the high street, never through the back yards
                op.Radio("Control", "Shoplifter running from Patel's.");
                op.AddMarker(p.transform, "icon_alert", "RUNNER", default, t => op.StartCoroutine(PoliceActions.Arrest(op, t, p, false)));
                op.Urgent("RUNNER · PATEL'S", () => p ? p.Position : V(-49, 8), () => p && p.Arrestable, 6);
            });
            op.At("12:10", "argument outside the Crown", () =>
            {
                Call();
                var g = SpawnGroup(op, root, "CROWN REGULARS", GroupSide.Home, 4, Snap(P(Ids.A1_PubTheCrown, 12.5f, 8.5f) + D(0, -3)), .56f, null, .12f);
                op.Radio("Control", "Argument outside the Crown.");
                op.AddMarker(g.Members[0].transform, "icon_people", "ARGUMENT", default, t => { var p = g.Members.Where(m => m && m.Free).OrderByDescending(m => m.Temper).FirstOrDefault(); if (p) op.StartCoroutine(PoliceActions.Talk(op, t, p)); });
                op.Urgent("ARGUMENT · THE CROWN", () => g.Centre, () => g.Anger > .45f, 4);
            });
            op.At("12:18", "fight in the chippy queue", () =>
            {
                Call();
                var at = Street(P(Ids.A1_ShopGoldenFry, 41.5f, 8.5f) + D(0, -3));
                var g = SpawnGroup(op, root, "CHIPPY QUEUE", GroupSide.Home, 2, at, .8f);
                op.Fights.Add((g.Members[0], g.Members[1], Time.time)); op.FightsStarted++; op.Order(-8, "fight in the queue");
                foreach (var m in g.Members) m.ForcedMood = (int)PersonMood.Violent;
                op.AddMarker(g.Members[0].transform, "icon_alert", "FIGHT", default, t => op.Issue(t, TeamTask.Intervene, at, g, null));
                op.Urgent("FIGHT · GOLDEN FRY", () => at, () => g.LiveCount > 0 && g.Members.Any(m => m && m.Free && m.Mood == PersonMood.Violent), 5);
            });
            op.At("12:26", "wanted ringleader", () =>
            {
                Call();
                var g = SpawnGroup(op, root, "MARKET CROSS LADS", GroupSide.Firm, Turnout(op, "Riverside", 5), Snap(P(Ids.A1_CornerMarketCross, -8, -14)), .4f, "Tommo (wanted)", .2f);
                var r = g.Ringleader; r.Spotted = true;
                op.Radio("Bronze", "Wanted man at the Market Cross. Lift him while his mates watch.");
                op.Urgent("WANTED · MARKET CROSS", () => r ? r.Position : g.Centre, () => r && r.Free, 7);
            });
        }
    }
}
