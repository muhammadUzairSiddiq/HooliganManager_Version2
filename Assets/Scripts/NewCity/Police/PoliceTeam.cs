using System.Collections.Generic;
using System.Linq;
using HooliganManager.NewCity.UI;
using UnityEngine;
using UnityEngine.AI;

namespace HooliganManager.NewCity.Police
{
    /// <summary>
    /// WP10 P8: a held police line across a street. Barriers (riot) are carried out of the van and planted; the line
    /// blocks the route with one carved NavMeshObstacle, and crowd pressure against it is answered with shield bashes
    /// (riot) or arms-out pushes (foot). Too much pressure breaches it (Public Order -15).
    /// </summary>
    public sealed class PoliceLine : MonoBehaviour
    {
        public PoliceTeam Team;
        public Vector3 A, B;
        /// <summary>Unit normal pointing at the threat side.</summary>
        public Vector3 Front;
        public bool Formed, Breached;
        public float Stress;
        public int BarriersPlanted;
        public int Bashes;
        public readonly List<GameObject> Barriers = new List<GameObject>();
        NavMeshObstacle obstacle;
        float nextBash;

        public Vector3 Centre => (A + B) * .5f;
        public float Length => Vector3.Distance(A, B);
        public Vector3 Along => (B - A).normalized;

        /// <summary>A line across the street at `centre`, facing `threat`; ends found on the NavMesh edges (max 13 m a side).</summary>
        public static PoliceLine Create(PoliceTeam team, Vector3 centre, Vector3 threat, Transform parent)
        {
            centre = PoliceMode.StreetSnap(centre, 6f);
            var front = threat - centre; front.y = 0;
            if (front.sqrMagnitude < .01f) front = Vector3.forward;
            front.Normalize();
            var along = Vector3.Cross(Vector3.up, front);
            Vector3 End(Vector3 dir)
            {
                var far = centre + dir * 13f;
                return NavMesh.Raycast(centre, far, out var edge, NavMesh.AllAreas) ? edge.position : far;
            }
            var go = new GameObject("Police line " + team.Letter);
            go.transform.SetParent(parent, false);
            var line = go.AddComponent<PoliceLine>();
            line.Team = team; line.Front = front;
            line.A = End(-along); line.B = End(along);
            if (line.Length < 3f) { line.A = centre - along * 4f; line.B = centre + along * 4f; }
            go.transform.SetPositionAndRotation(line.Centre, Quaternion.LookRotation(front));
            PoliceOperation.Lines.Add(line);
            return line;
        }

        /// <summary>Officer slot i of n, 0.9 m behind the line (police side).</summary>
        public Vector3 Slot(int i, int n)
        {
            float t = n <= 1 ? .5f : (i + .5f) / n;
            return Vector3.Lerp(A, B, t) - Front * .9f;
        }
        public Vector3 BarrierSlot(int i, int n) => Vector3.Lerp(A, B, n <= 1 ? .5f : (i + .5f) / n);

        public void Form()
        {
            if (Formed) return;
            Formed = true;
            obstacle = gameObject.AddComponent<NavMeshObstacle>();
            obstacle.shape = NavMeshObstacleShape.Box;
            obstacle.size = new Vector3(Length + .6f, 2f, .5f);
            obstacle.center = Vector3.up;
            obstacle.carving = true; obstacle.carveOnlyStationary = true;
            transform.rotation = Quaternion.LookRotation(Front);
        }

        public Vector3 Closest(Vector3 p)
        {
            var ab = B - A; float t = Mathf.Clamp01(Vector3.Dot(p - A, ab) / Mathf.Max(.01f, ab.sqrMagnitude));
            return A + ab * t;
        }

        /// <summary>Where a group coming from `from` stops: `gap` metres in front of the line on its own side.</summary>
        public Vector3 StopPoint(Vector3 from, float gap)
        {
            var c = Closest(from);
            float side = Mathf.Sign(Vector3.Dot(from - c, Front));
            if (side == 0) side = 1;
            return c + Front * side * gap;
        }

        public bool Crosses(Vector3 p, Vector3 q)
        {
            if (Breached || !Formed && BarriersPlanted == 0 && !Team.OnLine) return false;
            var a = A - Along * .6f; var b = B + Along * .6f;
            return SegmentsIntersect(new Vector2(p.x, p.z), new Vector2(q.x, q.z), new Vector2(a.x, a.z), new Vector2(b.x, b.z));
        }

        public static bool SegmentsIntersect(Vector2 p1, Vector2 p2, Vector2 q1, Vector2 q2)
        {
            float Cross(Vector2 u, Vector2 v) => u.x * v.y - u.y * v.x;
            var r = p2 - p1; var s = q2 - q1; float d = Cross(r, s);
            if (Mathf.Abs(d) < 1e-5f) return false;
            float t = Cross(q1 - p1, s) / d, u2 = Cross(q1 - p1, r) / d;
            return t >= 0 && t <= 1 && u2 >= 0 && u2 <= 1;
        }

        /// <summary>A group pushes: stress builds with its anger and size; riot shields bash it back.</summary>
        public void Press(CrowdGroup g, float dt)
        {
            if (Breached || !Team) return;
            float crowd = Mathf.Clamp01(g.LiveCount / 10f) * Mathf.Max(.15f, g.Anger);
            float hold = Team.LineStrength;
            Stress += dt * crowd * (1.05f - hold) * .55f;
            if (Time.time > nextBash && g.Anger > .3f)
            {
                nextBash = Time.time + SimRandom.Range(1.8f, 2.8f);
                var o = Team.LineOfficers.OrderBy(x => SimRandom.Value).FirstOrDefault();
                if (o)
                {
                    if (Team.Unit == UnitType.Riot) { o.Trigger("Shield_Bash"); Stress = Mathf.Max(0, Stress - .14f); g.Anger = Mathf.Max(0, g.Anger - .02f); }
                    else if (Team.Unit == UnitType.Foot) { o.SetBool("Pushing", true); Stress = Mathf.Max(0, Stress - .04f); }
                    else Stress = Mathf.Max(0, Stress - .08f);
                    Bashes++;
                }
            }
            if (Stress >= 1f) Breach(g);
        }

        void Breach(CrowdGroup g)
        {
            Breached = true;
            if (obstacle) obstacle.enabled = false;
            foreach (var b in Barriers) if (b) b.transform.rotation *= Quaternion.Euler(80f, 0, 0);   // knocked flat
            foreach (var o in Team.LineOfficers) { o.Trigger("Hit_Knockback"); o.SetBool("Shield", false); o.SetBool("Pushing", false); }
            PoliceOperation.Instance?.LineBreached(this, g);
        }

        /// <summary>PUSH (second SEPARATE tap on the same line): the line steps forward 2 m with shield charges.</summary>
        public void Push()
        {
            if (Breached) return;
            A += Front * 2f; B += Front * 2f;
            transform.position = Centre;
            for (int i = 0; i < Barriers.Count; i++) if (Barriers[i]) Barriers[i].transform.position += Front * 2f;
            foreach (var o in Team.LineOfficers) o.Trigger(Team.Unit == UnitType.Riot ? "Shield_Charge" : "Push");
            foreach (var g in PoliceOperation.Groups)
                if (g.BlockedBy == this) { g.Anger = Mathf.Clamp01(g.Anger + .05f); foreach (var m in g.Members) if (m && m.Free && Vector3.Distance(m.Position, Closest(m.Position)) < 4f) m.Body.MoveTo(m.Position + Front * 2.5f, 1.2f); }
            PoliceOperation.Instance?.Force("PUSH on a line");
        }

        public void Lift()
        {
            PoliceOperation.Lines.Remove(this);
            foreach (var b in Barriers) if (b) Destroy(b);
            Destroy(gameObject);
        }

        void OnDestroy() => PoliceOperation.Lines.Remove(this);
    }

    /// <summary>
    /// WP10: a team (one unit type, a letter, a call sign, a task). The player gives the task; the team runs the
    /// behaviour of design section 3 on its own. Officers are NavMeshAgents with slot offsets.
    /// </summary>
    public sealed class PoliceTeam : MonoBehaviour
    {
        public string Letter = "A";
        public string CallSign = "Alpha";
        public UnitType Unit;
        public TeamTask Task = TeamTask.Standby;
        public readonly List<PoliceBody> Officers = new List<PoliceBody>();
        public readonly List<PoliceBody> Dogs = new List<PoliceBody>();
        public readonly HashSet<PoliceBody> Busy = new HashSet<PoliceBody>();
        public PoliceVanUnit Van;
        public Vector3 Home;
        public Vector3 Post;
        public Vector3 PatrolA, PatrolB;
        public CrowdGroup TargetGroup;
        public CrowdPerson TargetPerson;
        public Vector3 TargetPoint;
        public PoliceLine Line;
        public bool Selected;
        public string Note = "";
        /// <summary>Officers hurt this operation (a breached line); they miss the next one (section 9.4).</summary>
        public int InjuredThisOp;
        public int TalksGiven, ArrestsStarted;
        /// <summary>For the HUD: a task the game suggests (pulses).</summary>
        public TeamTask Suggested = TeamTask.Standby;
        WorldUILabel label;
        WorldUISquadRings rings;
        WorldUIRing selection;
        readonly List<LineRenderer> leads = new List<LineRenderer>();
        float nextTick, pauseUntil;
        int patrolLeg;
        bool lineBuilding;

        public string UnitName => Unit == UnitType.Riot ? "RIOT" : Unit == UnitType.Mounted ? "MOUNTED" : Unit == UnitType.Dog ? "DOGS" : Unit == UnitType.Rapid ? "RAPID RESPONSE" : Unit == UnitType.Traffic ? "TRAFFIC CONTROL" : "FOOT";
        /// <summary>22 Dec (client refs): "Team A (Patrol)", "Team B (Intervention)", "Team C (Crowd Control)": the role is what the team is doing now.</summary>
        public string RoleName
        {
            get
            {
                switch (Task)
                {
                    case TeamTask.Patrol: return "Patrol";
                    case TeamTask.Intervene: return "Intervention";
                    case TeamTask.Separate: case TeamTask.Block: return "Crowd Control";
                    case TeamTask.Escort: return "Escort";
                    case TeamTask.Retreat: return "Retreat";
                    case TeamTask.Move: return "Moving";
                    case TeamTask.Guard: return "Security";
                    case TeamTask.Disperse: return "Dispersal";
                    case TeamTask.Support: return "Support";
                }
                return Unit == UnitType.Rapid ? "Rapid Response" : Unit == UnitType.Traffic ? "Traffic Control" : "Standby";
            }
        }
        public string TeamTitle => $"Team {Letter} ({RoleName})";
        /// <summary>Squad card numbers (client ref 1 and 3): health = officers not lost to injury this operation; stamina drains on heavy tasks and recovers on light ones.</summary>
        public float Stamina = 100f;
        public float HealthPercent => Strength + InjuredThisOp <= 0 ? 100f : 100f * Strength / (Strength + InjuredThisOp);
        public PoliceTeam TargetTeam;
        public PoliceVanUnit BlockVan;
        /// <summary>23 Dec: stamina effect. 1 above 40 % stamina, falling to 0.55 at 0 %: scales walk/run/sprint speed, line strength and arrest speed.</summary>
        public float Effort => Stamina >= 40f ? 1f : Mathf.Lerp(.55f, 1f, Mathf.Max(0f, Stamina) / 40f);
        readonly Dictionary<PoliceBody, Vector3> baseSpeeds = new Dictionary<PoliceBody, Vector3>();
        bool tiredWarned;
        public string TaskName
        {
            get
            {
                switch (Task)
                {
                    case TeamTask.Patrol: return "PUBLIC SAFETY";
                    case TeamTask.Intervene: return "INTERVENTION";
                    case TeamTask.Separate: return "CROWD SEPARATION";
                    case TeamTask.Escort: return "ESCORT";
                    case TeamTask.Retreat: return "RETREAT";
                    case TeamTask.Move: return "MOVE";
                    case TeamTask.Guard: return "GUARD";
                    case TeamTask.Disperse: return "DISPERSE";
                    case TeamTask.Block: return "BLOCK";
                    case TeamTask.Support: return "SUPPORT";
                }
                return "STANDBY";
            }
        }
        public string Icon => Unit == UnitType.Riot ? "icon_shield" : Unit == UnitType.Mounted ? "icon_horse" : Unit == UnitType.Dog ? "icon_alert" : "icon_patrol";
        public int Strength => Officers.Count(o => o);
        public int Available => Officers.Count(o => o && !Busy.Contains(o));
        public bool OnLine => Task == TeamTask.Separate && Line && Line.Formed;
        public IEnumerable<PoliceBody> LineOfficers => Task == TeamTask.Separate ? Officers.Where(o => o && !Busy.Contains(o)) : Enumerable.Empty<PoliceBody>();
        /// <summary>How well this team holds a line (section 3): riot with shields best, foot breaks under pressure.</summary>
        public float LineStrength
        {
            get
            {
                float full = Unit == UnitType.Riot ? .95f : Unit == UnitType.Mounted ? .85f : Unit == UnitType.Dog ? .8f : .55f;
                if (Unit == UnitType.Riot && Line && Line.BarriersPlanted == 0) full -= .15f;
                return full * Effort * Mathf.Clamp01((float)Available / Mathf.Max(1, Strength));
            }
        }
        /// <summary>Where a camera should look: the officer nearest to the middle of the team. The plain average of a split team lies on a roof between them.</summary>
        public Vector3 Eye
        {
            get
            {
                var c = Centre; var best = c; float d = float.MaxValue;
                foreach (var o in Officers) if (o) { float k = (o.transform.position - c).sqrMagnitude; if (k < d) { d = k; best = o.transform.position; } }
                return best;
            }
        }
        public Vector3 Centre
        {
            get
            {
                Vector3 s = Vector3.zero; int n = 0;
                foreach (var o in Officers) if (o && !Busy.Contains(o)) { s += o.transform.position; n++; }
                return n > 0 ? s / n : Home;
            }
        }
        public bool Free => Task == TeamTask.Standby || Task == TeamTask.Patrol || Task == TeamTask.Retreat && Available == Strength;

        void Start()
        {
            var l = PoliceMode.WorldUI("UI_Label_Group", null);
            if (l) { l.name = "Team label " + Letter; label = l.GetComponent<WorldUILabel>(); PoliceMode.Track(l); }
            var r = PoliceMode.WorldUI("UI_SquadRings", null);
            if (r) { r.name = "Squad rings " + Letter; rings = r.GetComponent<WorldUISquadRings>(); PoliceMode.Track(r); }
            var s = PoliceMode.WorldUI("UI_SelectionRing", null);
            if (s) { s.name = "Selection " + Letter; selection = s.GetComponent<WorldUIRing>(); s.SetActive(false); PoliceMode.Track(s); }
            if (rings) rings.SetMembers(Officers.Where(o => o).Select(o => o.transform).Concat(Dogs.Where(d => d).Select(d => d.transform)));
            if (rings && Unit == UnitType.Mounted) { rings.radius = .9f; rings.width = .16f; }   // 19 Dec: the mounted foot ring in proportion to the half-size horse
            if (Unit == UnitType.Dog)
                for (int i = 0; i < Dogs.Count && i < Officers.Count; i++)
                {
                    var lead = new GameObject("Lead").AddComponent<LineRenderer>();
                    lead.transform.SetParent(transform, false);
                    lead.positionCount = 2; lead.widthMultiplier = .035f; lead.sharedMaterial = PoliceMode.FlatMaterial(new Color(.1f, .1f, .1f));
                    lead.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    leads.Add(lead);
                }
        }

        // ------------------------------------------------------------------ orders

        public void Order(TeamTask task, Vector3 point, CrowdGroup group = null, CrowdPerson person = null)
        {
            if (BlockVan && task != TeamTask.Guard) { BlockVan.SetBlock(false); BlockVan = null; }   // 23 Dec: any other order lifts the van block
            if (Line && (task != TeamTask.Separate || Vector3.Distance(Line.Centre, point) > 6f)) { Line.Lift(); Line = null; foreach (var o in Officers) if (o) { o.SetBool("Shield", false); o.SetBool("Pushing", false); } }
            if (TargetGroup && TargetGroup.Escort == this && task != TeamTask.Escort) TargetGroup.Escort = null;
            Task = task; TargetPoint = point; TargetGroup = group; TargetPerson = person; Post = point;
            pauseUntil = 0; patrolLeg = 0; lineBuilding = false;
            Note = "";
            switch (task)
            {
                case TeamTask.Patrol:
                    PatrolA = Centre; PatrolB = point;
                    if (Vector3.Distance(PatrolA, PatrolB) < 12f) { PatrolA = point - (point - Centre).normalized * 18f; }
                    break;
                case TeamTask.Separate:
                    var threat = group ? group.Centre : NearestHostile(point, 80f) is CrowdGroup g ? g.Centre : point + (point - Centre).normalized * 10f;
                    Line = PoliceLine.Create(this, point, threat, transform.parent);
                    lineBuilding = true;
                    if (Unit == UnitType.Riot) PoliceOperation.Instance?.StartCoroutine(PoliceActions.BuildLine(this, Line));
                    break;
                case TeamTask.Escort:
                    if (group) { group.Escort = this; group.Hold = false; PoliceOperation.Instance?.Feed($"{CallSign}: escorting {group.Title}", "icon_patrol", group.Centre); }   // 23 Dec: feedback on the order
                    break;
                case TeamTask.Retreat:
                    Post = Van ? Van.RearPoint : Home;
                    break;
                case TeamTask.Disperse:
                    if (!TargetGroup) TargetGroup = NearestHostile(point, 40f);
                    break;
                case TeamTask.Support:
                    TargetTeam = PoliceOperation.Instance ? PoliceOperation.Instance.SupportTarget(this) : null;
                    if (TargetTeam) PoliceOperation.Instance.Feed($"{CallSign}: supporting {TargetTeam.CallSign}", "icon_patrol", TargetTeam.Centre);   // 23 Dec: feedback on the order
                    break;
            }
            foreach (var o in Officers) if (o && !Busy.Contains(o)) o.Trigger("Point");
        }

        CrowdGroup NearestHostile(Vector3 p, float within)
        {
            CrowdGroup best = null; float bd = within * within;
            foreach (var g in PoliceOperation.Groups)
            {
                if (!g || g.LiveCount == 0 || g.Side == GroupSide.Home && g.Anger < .3f) continue;
                float d = (g.Centre - p).sqrMagnitude;
                if (d < bd) { bd = d; best = g; }
            }
            return best;
        }

        public void Select(bool on)
        {
            Selected = on;
            if (selection) selection.gameObject.SetActive(on);
        }

        /// <summary>Take n free officers nearest a point out of the team (they rejoin with <see cref="Release"/>).</summary>
        public List<PoliceBody> Take(int n, Vector3 near)
        {
            var list = Officers.Where(o => o && !Busy.Contains(o)).OrderBy(o => (o.transform.position - near).sqrMagnitude).Take(n).ToList();
            foreach (var o in list) { Busy.Add(o); o.SetBool("Shield", false); o.SetBool("Pushing", false); o.SetBool("Arresting", false); }
            return list;
        }
        public void Release(PoliceBody o) { if (o) Busy.Remove(o); }
        public PoliceBody FreeDog(Vector3 near) => Dogs.Where(d => d && !Busy.Contains(d)).OrderBy(d => (d.transform.position - near).sqrMagnitude).FirstOrDefault();

        // ------------------------------------------------------------------ behaviour

        void Update()
        {
            UpdatePresentation();
            if (Time.time < nextTick) return;
            nextTick = Time.time + .3f;
            switch (Task)
            {
                case TeamTask.Standby: Formation(Post == Vector3.zero ? Home : Post, false); break;
                case TeamTask.Patrol: Patrol(); break;
                case TeamTask.Intervene: Intervene(); break;
                case TeamTask.Separate: Separate(); break;
                case TeamTask.Escort: EscortTick(); break;
                case TeamTask.Retreat: Formation(Post, true); break;
                case TeamTask.Move: Formation(Post, (Centre - Post).sqrMagnitude > 900f); if ((Centre - Post).sqrMagnitude < 12f) { Task = TeamTask.Standby; Note = ""; } break;
                case TeamTask.Guard: Formation(Post, false); Note = "HOLDING"; break;
                case TeamTask.Disperse: DisperseTick(); break;
                case TeamTask.Support: SupportTick(); break;
            }
            Heel();
            AutoReact();
            bool heavy = Task == TeamTask.Intervene || Task == TeamTask.Disperse || Task == TeamTask.Retreat || Task == TeamTask.Support || OnLine || Busy.Count > 0;
            Stamina = Mathf.Clamp(Stamina + (heavy ? -.22f : .6f), 0f, 100f);   // per .3 s tick: about -0.7 %/s heavy (exhausted after ~100 s of a fight), +2 %/s light
            float eff = Effort;
            foreach (var o in Officers)
            {
                if (!o) continue;
                if (!baseSpeeds.TryGetValue(o, out var bs)) baseSpeeds[o] = bs = new Vector3(o.WalkSpeed, o.RunSpeed, o.SprintSpeed);
                o.WalkSpeed = bs.x * eff; o.RunSpeed = bs.y * eff; o.SprintSpeed = bs.z * eff;   // 23 Dec: low stamina = slower
            }
            var opx = PoliceOperation.Instance;
            if (Stamina < 25f && !tiredWarned) { tiredWarned = true; if (opx) opx.Feed($"{CallSign} is exhausted: slower, weaker. Rest them (STANDBY / GUARD).", "icon_alert", Centre); }
            else if (Stamina > 55f) tiredWarned = false;
        }

        void Formation(Vector3 at, bool run)
        {
            int i = 0; var free = Officers.Where(o => o && !Busy.Contains(o)).ToList();
            foreach (var o in free)
            {
                var slot = at + new Vector3(((i % 3) - 1) * 1.4f, 0, -(i / 3) * 1.4f); i++;
                if ((o.transform.position - slot).sqrMagnitude > 1.2f) { if (run) o.Run(slot); else o.Walk(slot); }
                else { o.Stop(); o.IdleStyle(Task == TeamTask.Standby ? 1 : 0); }
            }
        }

        void Patrol()
        {
            // pairs walk the street end to end; at each end they stop and look around (Walk_Patrol, Idle)
            var end = patrolLeg % 2 == 0 ? PatrolB : PatrolA;
            if (Time.time < pauseUntil) return;
            bool all = true; int i = 0;
            foreach (var o in Officers.Where(o => o && !Busy.Contains(o)))
            {
                var pairOffset = new Vector3((i % 2) * 1.1f, 0, (i / 2) * 7f * (patrolLeg % 2 == 0 ? -1 : 1)); i++;
                var slot = end + pairOffset;
                o.Walk(slot);
                if ((o.transform.position - slot).sqrMagnitude > 2.5f) all = false;
            }
            if (all) { patrolLeg++; pauseUntil = Time.time + 3.2f; foreach (var o in Officers) if (o && !Busy.Contains(o)) { o.Stop(); o.IdleStyle(0); o.Trigger("MX_Look_Around"); } }   // WP6b O3
        }

        readonly HashSet<PoliceBody> pushedBack = new HashSet<PoliceBody>();
        void Intervene()
        {
            var target = TargetPerson && TargetPerson.Arrestable ? TargetPerson.Position : TargetGroup && TargetGroup.LiveCount > 0 ? TargetGroup.Centre : TargetPoint;
            if (Unit == UnitType.Mounted && TargetGroup && TargetGroup.LiveCount > 0)
            {   // a sweep: the horses walk slowly through the crowd; people step aside (3 m) and the anger drops
                var through = TargetGroup.Centre + (TargetGroup.Centre - Centre).normalized * 6f;
                foreach (var o in Officers.Where(o => o && !Busy.Contains(o))) o.MoveTo(through, 1.7f);
                foreach (var m in TargetGroup.Members)   // S16 ends once clear of every horse
                    if (m && m.Body.GetBool("BackingOff") && Officers.All(h => !h || (m.Position - h.transform.position).sqrMagnitude > 20f)) m.Body.SetBoolOnce("BackingOff", false);
                foreach (var m in TargetGroup.Members)
                    foreach (var h in Officers)
                        if (m && m.Free && h && (m.Position - h.transform.position).sqrMagnitude < 9f)
                        {
                            var away = m.Position - h.transform.position; away.y = 0;
                            m.Body.MoveTo(m.Position + away.normalized * 3.2f, 1.1f); m.Body.Face(h.transform.position); m.Body.SetBoolOnce("BackingOff", true);   // WP6b S16
                            TargetGroup.Anger = Mathf.Max(0, TargetGroup.Anger - .01f);
                        }
                if (Vector3.Distance(Centre, TargetGroup.Centre) < 4f) TargetGroup.Hold = true;
                return;
            }
            int j = 0;
            foreach (var o in Officers.Where(o => o && !Busy.Contains(o)))
            {
                var slot = target + Quaternion.Euler(0, j * 70f, 0) * Vector3.forward * 3f; j++;
                if ((o.transform.position - slot).sqrMagnitude > 4f) { o.Run(slot); pushedBack.Remove(o); }
                else { o.Stop(); if (Unit != UnitType.Mounted && TargetPerson && TargetPerson.Mood == PersonMood.Violent && pushedBack.Add(o)) { o.Face(TargetPerson.Position); o.Trigger("PA_PolicePushBack"); } }   // WP6b O9 once on arrival
            }
            if (TargetPerson && !TargetPerson.Arrestable) TargetPerson = null;
            if (!TargetPerson && (!TargetGroup || TargetGroup.LiveCount == 0) && Vector3.Distance(Centre, TargetPoint) < 5f && Busy.Count == 0)
            {
                if (!AnyNear(TargetPoint, 25f)) { Task = TeamTask.Standby; Post = TargetPoint; }
            }
        }

        bool AnyNear(Vector3 p, float r)
        {
            foreach (var g in PoliceOperation.Groups) foreach (var m in g.Members)
                    if (m && m.Free && m.Mood == PersonMood.Violent && (m.Position - p).sqrMagnitude < r * r) return true;
            return false;
        }

        float lineStartAt, lineLastTick;
        void Separate()
        {
            if (!Line) return;
            if (Unit == UnitType.Riot && lineBuilding) { if (Line.BarriersPlanted >= BarrierCount || !Van) { lineBuilding = false; } else return; }
            var free = Officers.Where(o => o && !Busy.Contains(o)).ToList();
            int n = free.Count; bool formed = n > 0; int inPlace = 0;
            if (lineStartAt <= 0f || Time.time - lineLastTick > 3f) lineStartAt = Time.time;   // a new Separate order restarts the timer
            lineLastTick = Time.time;
            for (int i = 0; i < n; i++)
            {
                var o = free[i]; var slot = Line.Slot(i, n);
                if ((o.transform.position - slot).sqrMagnitude > 2.4f) { o.Run(slot); formed = false; }   // 23 Dec: 1.55 m tolerance (was .77 m: one officer jammed by the planted barriers or a neighbour kept a 26 m line from ever forming)
                else
                {
                    o.Stop(); o.Face(slot + Line.Front);
                    if (Unit == UnitType.Riot) o.SetBoolOnce("Shield", true);
                    else if (Unit == UnitType.Foot) o.SetBoolOnce("Pushing", AnyPressing());
                }
            }
            foreach (var o in free) if (o && (o.transform.position - Line.Slot(free.IndexOf(o), n)).sqrMagnitude <= 2.4f) inPlace++;
            if (!formed && n > 0 && inPlace >= Mathf.CeilToInt(n * .7f) && Time.time - lineStartAt > 20f) formed = true;   // most of the team is on the line after 20 s: it holds
            if (formed && !Line.Formed) { Line.Form(); PoliceOperation.Instance?.Feed(CallSign + ": line formed", "icon_block"); }
        }
        public int BarrierCount => Mathf.Clamp(Mathf.CeilToInt(Line ? Line.Length / 2.6f : 4), 2, 6);
        bool AnyPressing() { foreach (var g in PoliceOperation.Groups) if (g.BlockedBy == Line) return true; return false; }

        void EscortTick()
        {
            var g = TargetGroup;
            if (!g || g.LiveCount == 0) { Task = TeamTask.Standby; Post = Centre; return; }
            if (g.Arrived && g.Route.Count > 0) { PoliceOperation.Instance?.EscortDelivered(this, g); Task = TeamTask.Standby; Post = Centre; g.Escort = null; return; }
            if (!g.Moving && !g.Arrived && TargetPoint != Vector3.zero) g.Go(TargetPoint);
            // slots: front, flanks, rear around the column (horses at the front, riot at the rear: the operation picks teams)
            var c = g.Centre; float r = g.Radius + 1.6f;
            var dir = (g.Route.Count > 0 && g.RouteIndex < g.Route.Count ? g.Route[g.RouteIndex] - c : Vector3.forward); dir.y = 0;
            if (dir.sqrMagnitude < .01f) dir = Vector3.forward;
            var rot = Quaternion.LookRotation(dir.normalized);
            var free = Officers.Where(o => o && !Busy.Contains(o)).ToList();
            for (int i = 0; i < free.Count; i++)
            {
                float ang = free.Count == 1 ? 0 : -90f + 180f * i / (free.Count - 1) + (i % 2 == 0 ? 0 : 180f);
                var slot = c + rot * (Quaternion.Euler(0, ang, 0) * Vector3.forward * r);
                if ((free[i].transform.position - slot).sqrMagnitude > 2f) free[i].MoveTo(slot, (free[i].transform.position - slot).sqrMagnitude > 64f ? free[i].RunSpeed : 1.5f);
                else free[i].Stop();
            }
        }

        /// <summary>Dogs walk at heel on a lead (handler i, dog i), off the lead only while chasing.</summary>
        void Heel()
        {
            for (int i = 0; i < Dogs.Count && i < Officers.Count; i++)
            {
                var d = Dogs[i]; var h = Officers[i];
                if (!d || !h || Busy.Contains(d)) continue;
                var slot = h.transform.position + h.transform.right * .9f + h.transform.forward * .3f;
                if ((d.transform.position - slot).sqrMagnitude > .5f) d.MoveTo(slot, Mathf.Max(1.4f, h.Speed + .6f)); else { d.Stop(); d.Face(d.transform.position + h.transform.forward); }
                d.SetBoolOnce("Alert", Task == TeamTask.Separate || Task == TeamTask.Intervene);
            }
        }

        /// <summary>Section 3 automatic reactions: patrols TALK amber people and arrest red ones within 18 m; dogs
        /// chase runners within 40 m; mounted spot ringleaders within 35 m.</summary>
        float lastReactNote;
        void ReactNote(PoliceOperation op, string what)
        {   // the feed shows that an automatic reaction happened (client: "automatically react if trouble starts"), at most once per 8 s per team
            if (Time.time - lastReactNote < 8f || Task == TeamTask.Intervene) return;
            lastReactNote = Time.time; op.Feed($"{CallSign} reacting: {what}", "icon_patrol", Centre);
        }

        /// <summary>DISPERSE: walk up to the group, then move it on (the existing crowd Disperse route). Dispersing an angry group counts as force.</summary>
        void DisperseTick()
        {
            var op = PoliceOperation.Instance; var g = TargetGroup;
            if (!g || g.Dispersed || g.LiveCount == 0) { Note = ""; Task = TeamTask.Standby; Post = Centre; return; }
            var c = Centre;
            if (Vector3.Distance(c, g.Centre) > 10f) { Formation(g.Centre + (c - g.Centre).normalized * 7f, true); Note = "MOVING IN"; return; }
            var away = g.Centre + (g.Centre - c).normalized * 70f;
            if (UnityEngine.AI.NavMesh.SamplePosition(away, out var h, 40f, UnityEngine.AI.NavMesh.AllAreas)) away = h.position;
            foreach (var o in Officers) if (o && !Busy.Contains(o)) o.Trigger("Point");   // 23 Dec: the officers wave them on as the group moves
            g.Disperse(away);
            if (op) { if (g.Anger > .5f) op.Force("dispersal of " + g.Title); op.Feed($"{CallSign}: {g.Title} moved on", "icon_check", g.Centre); }
            Note = ""; Task = TeamTask.Standby; Post = c;
        }

        /// <summary>SUPPORT: stay beside the team that needs help (and, via AutoReact, deal with trouble around it).</summary>
        void SupportTick()
        {
            var op = PoliceOperation.Instance;
            if (!TargetTeam || TargetTeam.Available == 0) { TargetTeam = op ? op.SupportTarget(this) : null; if (!TargetTeam) { Note = ""; Task = TeamTask.Standby; Post = Centre; return; } }
            var t = TargetTeam; var tc = t.Centre; var c = Centre;
            Formation(tc + (c - tc).normalized * 4f, (tc - c).sqrMagnitude > 400f); Note = "SUPPORTING " + t.CallSign.ToUpperInvariant();
        }

        void AutoReact()
        {
            var op = PoliceOperation.Instance; if (!op || op.Finished || op.HoldReactions) return;
            var c = Centre;
            if (Unit == UnitType.Mounted)
                foreach (var g in PoliceOperation.Groups) foreach (var m in g.Members)
                        if (m && m.Ringleader && !m.Spotted && (m.Position - c).sqrMagnitude < 35f * 35f)
                        {
                            m.Spotted = true;
                            var helper = op.NearestFreeTeam(m.Position, t => t.Unit == UnitType.Foot || t.Unit == UnitType.Dog);
                            op.Radio("Mike 1", $"{(helper ? "Mike 1 to " + helper.CallSign + ", " : "")}{m.Nickname ?? "ringleader"} in the {g.Title.ToLowerInvariant()}. Marked.");
                        }
            if (Unit == UnitType.Dog)
                foreach (var g in PoliceOperation.Groups) foreach (var m in g.Members)
                        if (m && m.Current == CrowdPerson.State.Fleeing && !op.Chased(m) && (m.Position - c).sqrMagnitude < 40f * 40f && FreeDog(m.Position))
                        { op.StartCoroutine(PoliceActions.Arrest(op, this, m, true)); return; }
            if (Task == TeamTask.Patrol || Task == TeamTask.Intervene || Task == TeamTask.Support || Task == TeamTask.Guard || Task == TeamTask.Standby && Unit != UnitType.Riot)
            {
                float r = Task == TeamTask.Intervene || Task == TeamTask.Support ? 25f : Task == TeamTask.Guard ? 12f : Task == TeamTask.Patrol ? 22f : 18f;   // 22 Dec: the Public Safety (patrol) team reacts to trouble in its area by itself
                foreach (var g in PoliceOperation.Groups) foreach (var m in g.Members)
                    {
                        if (!m || !m.Free || op.Claimed(m) || (m.Position - c).sqrMagnitude > r * r) continue;
                        if (m.Mood == PersonMood.Violent && Available >= 2 && Effort > .6f && Unit != UnitType.Mounted && !(g.LiveCount > 3 * Available && g.Anger > .8f))
                        { ReactNote(op, "arresting"); op.StartCoroutine(PoliceActions.Arrest(op, this, m, false)); return; }
                        if (m.Mood == PersonMood.Rowdy && Available >= 1 && Unit == UnitType.Foot && Task != TeamTask.Separate)
                        { ReactNote(op, "talking him down"); op.StartCoroutine(PoliceActions.Talk(op, this, m)); return; }
                    }
            }
        }

        void UpdatePresentation()
        {
            var c = Centre;
            if (label)
            {
                label.transform.position = c + Vector3.up * (3.2f * NewCityHooligan.DisplayScale);
                string title = TeamTitle;
                string sub = UnitName + (Note.Length > 0 ? " · " + Note : "");
                if (label.title != title || label.count != Available || label.subtitle != sub) { label.subtitle = sub; label.Set(title, Available, WorldUITeam.Police, Icon); }
            }
            if (selection && Selected)
            {
                selection.transform.position = c + Vector3.up * .04f;
                float r = 2.6f + Strength * .25f;
                if (Mathf.Abs(selection.radius - r) > .1f) selection.Set(WorldUITeam.Police, r);
            }
            for (int i = 0; i < leads.Count; i++)
            {
                var d = i < Dogs.Count ? Dogs[i] : null; var h = i < Officers.Count ? Officers[i] : null;
                bool on = d && h && !Busy.Contains(d) && (d.transform.position - h.transform.position).sqrMagnitude < 9f;
                leads[i].enabled = on;
                if (!on) continue;
                float s = NewCityHooligan.DisplayScale;
                leads[i].SetPosition(0, h.transform.position + h.transform.right * .25f * s + Vector3.up * .95f * s);
                leads[i].SetPosition(1, d.transform.position + Vector3.up * .55f * s);
            }
        }

        void OnDestroy()
        {
            if (label) Destroy(label.gameObject);
            if (rings) Destroy(rings.gameObject);
            if (selection) Destroy(selection.gameObject);
        }
    }
}
