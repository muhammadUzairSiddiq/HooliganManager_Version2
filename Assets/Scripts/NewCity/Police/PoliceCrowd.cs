using System.Collections.Generic;
using HooliganManager.NewCity.UI;
using UnityEngine;

namespace HooliganManager.NewCity.Police
{
    /// <summary>WP10: one live firm member, fan, protester or suspect.</summary>
    public sealed class CrowdPerson : MonoBehaviour
    {
        public enum State { Free, Talking, Fleeing, Held, Cuffed, Escorted, InVan, Booked, Gone }

        public PoliceBody Body { get; private set; }
        public CrowdGroup Group;
        public State Current = State.Free;
        public bool Ringleader;
        public string Nickname;
        /// <summary>Personal temper added to the group's anger (some lads are always worse).</summary>
        public float Temper;
        /// <summary>Forced read for scripted beats (the flare holder, the glass thrower): -1 = follow the group.</summary>
        public int ForcedMood = -1;
        public bool Calmed;
        public bool Spotted;
        /// <summary>25 Dec: he stands still until officers come for him, then he always runs (the shoplifter of lesson 3).</summary>
        public bool Runs;
        public PersonMood Mood { get; private set; }
        public readonly List<string> Chain = new List<string>();
        WorldUIRing ring;
        GameObject cuffs;

        public static CrowdPerson Create(PoliceBody body, CrowdGroup group, float temper)
        {
            var p = body.gameObject.AddComponent<CrowdPerson>();
            p.Body = body; p.Group = group; p.Temper = temper;
            return p;
        }

        public bool Free => Current == State.Free;
        public bool Arrestable => Current == State.Free || Current == State.Talking || Current == State.Fleeing;
        public Vector3 Position => transform.position;

        public void Log(string step) { Chain.Add(step); }

        public void UpdateMood()
        {
            if (!Free && Current != State.Fleeing) { Mood = Current == State.Talking ? PersonMood.Rowdy : Mood; ShowRing(); return; }
            float heat = (Group ? Group.Anger : 0f) + Temper - (Calmed ? .35f : 0f);
            Mood = ForcedMood >= 0 ? (PersonMood)ForcedMood : heat > .78f ? PersonMood.Violent : heat > .48f ? PersonMood.Rowdy : PersonMood.Calm;
            if (Ringleader && Group && Group.Anger > .3f && Mood == PersonMood.Calm) Mood = PersonMood.Rowdy;
            ShowRing();
        }

        /// <summary>Suspect ring (section 10): none when calm, amber when rowdy, red when violent; ringleaders always
        /// once spotted (solid band).</summary>
        void ShowRing()
        {
            bool show = Current <= State.Held && (Mood != PersonMood.Calm || (Ringleader && Spotted));
            if (!show) { if (ring && ring.gameObject.activeSelf) ring.gameObject.SetActive(false); return; }
            if (!ring)
            {
                var go = PoliceMode.WorldUI("UI_SelectionRing", transform);
                if (!go) return;
                go.name = "Suspect ring";
                go.transform.localPosition = Vector3.up * .05f;
                ring = go.GetComponent<WorldUIRing>();
                if (!ring) return;
                ring.overrideColour = true;
            }
            if (!ring.gameObject.activeSelf) ring.gameObject.SetActive(true);
            var c = Mood == PersonMood.Violent || (Ringleader && Spotted) ? WorldUIStyle.Alert : WorldUIStyle.Amber;
            float r = (Ringleader ? .85f : .6f) * Mathf.Max(1f, NewCityHooligan.DisplayScale * .8f);
            if (ring.colour != c || Mathf.Abs(ring.radius - r) > .05f)
            {
                ring.colour = c; ring.radius = r; ring.band = Ringleader ? WorldUIRing.Band.Solid : WorldUIRing.Band.Glow;
                ring.Rebuild();
            }
        }

        /// <summary>The cuffs stay on his wrists from the cuff step on (section 5).</summary>
        public void PutOnCuffs()
        {
            if (cuffs) return;
            Transform hand = null;
            if (Body.Anim && Body.Anim.isHuman) hand = Body.Anim.GetBoneTransform(HumanBodyBones.RightHand);
            cuffs = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(cuffs.GetComponent<Collider>());
            cuffs.name = "Cuffs";
            cuffs.GetComponent<Renderer>().sharedMaterial = PoliceMode.FlatMaterial(new Color(.08f, .08f, .09f));
            cuffs.transform.SetParent(hand ? hand : transform, false);
            cuffs.transform.localPosition = hand ? Vector3.zero : new Vector3(0, 1f, -.18f);
            cuffs.transform.localScale = hand ? new Vector3(.09f, .05f, .09f) : new Vector3(.16f, .05f, .06f);
        }
        public bool HasCuffs => cuffs;
    }

    /// <summary>
    /// WP10 P4: a crowd group with a leader, live members in formation around him, an anger (mood) level, a route and
    /// pressure against police lines. Its tag ("RIVERSIDE FIRM (16)" with a tension bar) and tension disc are the
    /// approved WP12 crowd presentation.
    /// </summary>
    public sealed class CrowdGroup : MonoBehaviour
    {
        public string Title = "GROUP";
        public GroupSide Side;
        public readonly List<CrowdPerson> Members = new List<CrowdPerson>();
        [Range(0, 1)] public float Anger = .2f;
        public float Pressure;
        public readonly List<Vector3> Route = new List<Vector3>();
        public int RouteIndex;
        public bool Moving;
        public bool Running;
        public bool Hold;
        public bool Arrived;
        public bool Dispersed;
        /// <summary>Set while a police team escorts this group (section 3 ESCORT).</summary>
        public PoliceTeam Escort;
        public bool EscortHalted;
        public System.Action<CrowdGroup> OnArrived;
        public PoliceLine BlockedBy;
        public float Spacing = 1.15f;
        public float AngerRate = 1f;
        WorldUILabel tag;
        WorldUITension disc;
        Vector3 facing = Vector3.forward;
        float nextTick, nextIdle; int idleTick;
        readonly HashSet<CrowdPerson> atLineSet = new HashSet<CrowdPerson>();
        readonly List<Vector3> offsets = new List<Vector3>();

        public bool Hostile(CrowdGroup other)
        {
            if (!other || other == this) return false;
            switch (Side)
            {
                case GroupSide.Firm: return other.Side == GroupSide.Away;
                case GroupSide.Away: return other.Side == GroupSide.Firm || other.Side == GroupSide.Home;
                case GroupSide.Home: return other.Side == GroupSide.Away;
                case GroupSide.Protest: return other.Side == GroupSide.Counter;
                case GroupSide.Counter: return other.Side == GroupSide.Protest;
            }
            return false;
        }

        public WorldUITeam Team => Side == GroupSide.Away || Side == GroupSide.Counter ? WorldUITeam.Rival : Side == GroupSide.Protest ? WorldUITeam.Neutral : WorldUITeam.Home;

        public int LiveCount { get { int n = 0; foreach (var m in Members) if (m && m.Free) n++; return n; } }
        public CrowdPerson Leader { get { foreach (var m in Members) if (m && m.Free) return m; return null; } }
        public CrowdPerson Ringleader { get { foreach (var m in Members) if (m && m.Ringleader) return m; return null; } }

        public Vector3 Centre
        {
            get
            {
                Vector3 s = Vector3.zero; int n = 0;
                foreach (var m in Members) if (m && (m.Free || m.Current == CrowdPerson.State.Talking)) { s += m.Position; n++; }
                return n > 0 ? s / n : transform.position;
            }
        }

        public float Radius
        {
            get
            {
                var c = Centre; float r = 2f;
                foreach (var m in Members) if (m && m.Free) r = Mathf.Max(r, Vector3.Distance(m.Position, c) + .8f);
                return Mathf.Min(r, 12f);
            }
        }

        public void Add(CrowdPerson p)
        {
            Members.Add(p);
            int i = offsets.Count;
            // a loose block: rows of 4 behind the leader, jittered so it does not read as a parade
            int row = i / 4, col = i % 4;
            var off = new Vector3((col - 1.5f) * Spacing + SimRandom.Range(-.3f, .3f), 0, -row * Spacing + SimRandom.Range(-.3f, .3f));
            offsets.Add(i == 0 ? Vector3.zero : off);
        }

        public void SetRoute(IEnumerable<Vector3> points, bool run = false)
        {
            Route.Clear(); Route.AddRange(points); RouteIndex = 0; Moving = Route.Count > 0; Running = run; Arrived = false;
        }
        public void Go(Vector3 point, bool run = false) => SetRoute(new[] { point }, run);

        public void Disperse(Vector3 exit)
        {
            Dispersed = true; Hold = false; Escort = null;
            SetRoute(new[] { exit });
        }

        void Start()
        {
            var tagGo = PoliceMode.WorldUI("UI_Label_Crowd", null);
            if (tagGo) { tagGo.name = "Tag " + Title; tag = tagGo.GetComponent<WorldUILabel>(); }
            var discGo = PoliceMode.WorldUI("UI_TensionRing", null);
            if (discGo) { discGo.name = "Disc " + Title; disc = discGo.GetComponent<WorldUITension>(); }
            PoliceMode.Track(tagGo); PoliceMode.Track(discGo);
        }

        void Update()
        {
            if (Time.time < nextTick) return;
            float dt = Time.time - (nextTick - .25f);
            nextTick = Time.time + .25f;
            Tick(Mathf.Clamp(dt, 0f, .5f));
        }

        void Tick(float dt)
        {
            Members.RemoveAll(m => !m);
            var leader = Leader;
            int live = LiveCount;
            if (live == 0) { ShowTag(false); return; }

            // ---- mood (section 3: a patrol pair within 20 m halves the rate; rivals within 25 m raise it)
            bool hostileNear = false;
            foreach (var g in PoliceOperation.Groups)
                if (Hostile(g) && g.LiveCount > 0 && (g.Centre - Centre).sqrMagnitude < 25f * 25f) { hostileNear = true; break; }
            float presence = PoliceOperation.Instance ? PoliceOperation.Instance.PolicePresence(Centre, 20f) : 0;
            float rate = hostileNear ? .035f : -.012f;
            if (BlockedBy) rate += .02f;
            if (rate > 0 && presence > 0) rate *= .5f;
            if (Dispersed) rate = -.05f;
            Anger = Mathf.Clamp01(Anger + rate * AngerRate * dt);
            foreach (var m in Members) if (m) m.UpdateMood();

            // ---- movement along the route, blocked by police lines, halted by the escort
            Vector3 target = leader.Position;
            BlockedBy = null;
            EscortHalted = false;
            if (Escort)
                foreach (var g in PoliceOperation.Groups)
                    if (Hostile(g) && g.LiveCount > 0 && !g.Dispersed && (g.Centre - Centre).sqrMagnitude < 30f * 30f && !PoliceOperation.LineBetween(g.Centre, Centre)) { EscortHalted = true; break; }
            if (Moving && !Hold && !EscortHalted && RouteIndex < Route.Count)
            {
                target = Route[RouteIndex];
                var line = PoliceOperation.LineCrossing(leader.Position, target);
                if (line)
                {
                    BlockedBy = line;
                    target = line.StopPoint(leader.Position, 2.4f);
                    Pressure = Mathf.Min(1f, Pressure + dt * (.08f + Anger * .25f));
                    line.Press(this, dt);
                }
                else Pressure = Mathf.Max(0, Pressure - dt * .2f);
                if (!line && (leader.Position - Route[RouteIndex]).sqrMagnitude < 2.6f * 2.6f)
                {
                    RouteIndex++;
                    if (RouteIndex >= Route.Count) { Moving = false; Arrived = true; OnArrived?.Invoke(this); }
                }
            }
            else Pressure = Mathf.Max(0, Pressure - dt * .2f);

            var flat = target - leader.Position; flat.y = 0;
            if (flat.sqrMagnitude > 1f) facing = flat.normalized;
            var rot = Quaternion.LookRotation(facing);
            bool walking = Moving && !Hold && !EscortHalted && flat.sqrMagnitude > .5f;
            float speed = Running ? leader.Body.RunSpeed : Escort ? 1.25f : leader.Body.WalkSpeed;
            int idx = 0;
            foreach (var m in Members)
            {
                var off = idx < offsets.Count ? offsets[idx] : Vector3.zero; idx++;
                if (!m || !m.Free) continue;
                if (m == leader) { if (walking) m.Body.MoveTo(target, speed); else m.Body.Stop(); }
                else
                {
                    var slot = leader.Position + rot * off;
                    if ((m.Position - slot).sqrMagnitude > .8f) m.Body.MoveTo(slot, (m.Position - slot).sqrMagnitude > 16f ? m.Body.RunSpeed : speed);
                    else if (!walking) { m.Body.Stop(); m.Body.Face(m.Position + facing); }
                }
                bool atLine = BlockedBy && Vector3.Distance(m.Position, BlockedBy.Closest(m.Position)) < 3.6f;
                if (atLine && Anger > .35f && atLineSet.Add(m)) m.Body.Trigger("MX_Taunt");   // WP6b S4: taunt once on reaching the line
                else if (!atLine) atLineSet.Remove(m);
                m.Body.SetBoolOnce("Pushing", atLine && Anger > .35f);
                m.Body.SetBoolOnce("Chanting", !atLine && !walking && Anger > .45f && !Dispersed);
            }
            if (!walking && Time.time > nextIdle)
            {
                nextIdle = Time.time + 4.5f; idleTick++;
                foreach (var m in Members) if (m && m.Free && m.Current != CrowdPerson.State.Talking) m.Body.IdleStyle((m.Body.Id + idleTick) % (Anger > .45f ? 3 : 4));   // deterministic per person, no chance
            }
            ShowTag(true);
        }

        void ShowTag(bool show)
        {
            if (tag && tag.gameObject.activeSelf != show) tag.gameObject.SetActive(show);
            if (disc && disc.gameObject.activeSelf != show) disc.gameObject.SetActive(show);
            if (!show) return;
            var c = Centre; float r = Radius;
            if (disc)
            {
                disc.transform.position = c + Vector3.up * .04f;
                if (Mathf.Abs(disc.radius - r) > .3f) { disc.radius = r; disc.Rebuild(); }
                disc.SetTension(Mathf.Max(Anger, Pressure));
            }
            if (tag)
            {
                tag.transform.position = c + Vector3.up * (2.6f * NewCityHooligan.DisplayScale);
                int n = LiveCount;
                if (tag.title != Title || tag.count != n || tag.team != Team) tag.Set(Title, n, Team, "icon_people");
                float m = Mathf.Round(Mathf.Max(Anger, Pressure) * 10f) / 10f;
                if (Mathf.Abs(tag.meter - m) > .01f) tag.SetMeter(m);
            }
        }

        void OnDestroy()
        {
            if (tag) Destroy(tag.gameObject);
            if (disc) Destroy(disc.gameObject);
        }
    }
}
