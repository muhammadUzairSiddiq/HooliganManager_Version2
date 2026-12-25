using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using HooliganManager.NewCity.UI;
using UnityEngine;
using UnityEngine.AI;

namespace HooliganManager.NewCity.Police
{
    /// <summary>
    /// WP10 P11: one police operation in one area: the clock and its screenplay beats, Public Order, objectives,
    /// the event feed and radio barks, clashes and fights, trouble markers, the one objective arrow, vans and custody,
    /// and the grade. Also the one-tap command flow of design section 4 (the HUD and the tap input call in here).
    /// </summary>
    public sealed class PoliceOperation : MonoBehaviour
    {
        public static PoliceOperation Instance { get; private set; }
        public static readonly List<CrowdGroup> Groups = new List<CrowdGroup>();
        public static readonly List<PoliceLine> Lines = new List<PoliceLine>();

        public sealed class Objective { public string Text; public bool Done, Failed; public bool Main = true; }
        public sealed class Beat { public float Minute; public string Name; public Action Act; public bool Fired; public float FiredAt; }
        public sealed class FeedLine { public string Text, Icon; public float Time; public Vector3 At; public bool HasPlace; }
        public sealed class Marker
        {
            public Transform Follow; public Vector3 At; public string Icon, Text;
            public GameObject Pin, Ring; public Action<PoliceTeam> Send; public Func<PoliceTeam> Suggest; public bool Done;
            public Func<Vector3> Where; public Func<bool> Live;   // 25 Dec: a call on a whole group (it moves with the group and closes itself when that is handled)
            public Vector3 Position => Where != null ? Where() : Follow ? Follow.position : At;
            /// <summary>25 Dec: a call with a team on its way is no longer the NEXT call (it comes back after 30 s when nobody solved it).</summary>
            public PoliceTeam Sent; public float SentAt;
            public bool Waiting => !Done && Send != null && !(Sent && Sent.Available > 0 && Time.time - SentAt < 30f);
        }
        public enum Context { None, Person, Group, Marker }

        public CityAreaId Area;
        public string Title = "OPERATION";
        /// <summary>22 Dec: campaign mission number 1-8 (0 = endless shift) and the difficulty factor of that mission (1 = authored).</summary>
        float endReachedAt;
        public int MissionNo; public float Difficulty = 1f;
        /// <summary>23 Dec lessons: no briefing card and no DEPLOY (the clock runs from the start); Allowed = the orders taught so far (null = all).</summary>
        public bool SkipBriefing, LessonPassed; public HashSet<TeamTask> Allowed;
        /// <summary>25 Dec: the first tutorial gives every order itself; officers who ran off to talk or arrest on their own left nobody for the next step (it hung at SEPARATE).</summary>
        public bool HoldReactions;
        public bool TaskLocked(TeamTask t) => Allowed != null && !Allowed.Contains(t);
        /// <summary>22 Dec: lets scenarios (city shift, matchday) add scorecard lines to the debrief before the career is saved.</summary>
        public event System.Action<System.Collections.Generic.List<string>> DebriefExtra;
        public string Card = "";
        public PoliceCareer Career;
        public float StartMinute = 14 * 60 + 30, EndMinute = 16 * 60 + 50;
        public float SecondsPerMinute = 1.5f;
        public float Minute { get; private set; }
        /// <summary>20 Dec, the operation flow of design section 6 on every area: BRIEFING (clock held, intel and
        /// objectives on the card, DEPLOY to start), DEPLOYMENT (teams to posts; ends at the first order or after 3 game
        /// minutes), LIVE (events and escalation), DEBRIEF (grade and the career consequences of section 9.4).</summary>
        public enum Phase { Briefing, Deployment, Live, Debrief }
        public Phase Stage { get; private set; } = Phase.Briefing;
        /// <summary>0 calm, 1 tension, 2 disorder, 3 serious disorder; driven by Public Order, it only rises.</summary>
        public int Escalation { get; private set; }
        public static readonly string[] EscalationNames = { "CALM", "TENSION", "DISORDER", "SERIOUS DISORDER" };
        public readonly List<string> Briefing = new List<string>();
        public readonly List<string> Debrief = new List<string>();
        public event Action<int> OnEscalation;
        public float PublicOrder { get; private set; } = 100f;
        public int ForceCount { get; private set; }
        public int Arrests, Booked, Bailed, Calms, FightsStarted, FightsStopped, Missiles, Injuries, Escorts;
        public bool Finished { get; private set; }
        public bool Failed { get; private set; }
        public string Grade { get; private set; } = "";
        public float FleeChance = .3f;
        public float CuffSeconds = 2f;
        public readonly List<Objective> Objectives = new List<Objective>();
        public readonly List<Beat> Beats = new List<Beat>();
        public readonly List<FeedLine> FeedLines = new List<FeedLine>();
        /// <summary>Every feed text of this operation (FeedLines keeps the last 12 for the panel).</summary>
        public readonly List<string> FeedHistory = new List<string>();
        public readonly List<string> Log = new List<string>();
        public readonly List<PoliceTeam> Teams = new List<PoliceTeam>();
        public readonly List<PoliceVanUnit> Vans = new List<PoliceVanUnit>();
        public readonly List<Marker> Markers = new List<Marker>();
        public readonly List<(CrowdPerson a, CrowdPerson b, float since)> Fights = new List<(CrowdPerson, CrowdPerson, float)>();
        public Vector3 ExitLane;
        public Vector3 CustodyDoor;
        public bool LiveBooking;
        public string RadioWho = "", RadioLine = "";
        public float RadioUntil;
        public string ToastText = ""; public float ToastUntil;
        public event Action Changed;

        // one-tap state (section 4)
        public PoliceTeam Selected { get; private set; }
        public TeamTask PendingTask { get; private set; } = TeamTask.Standby;
        public Context Ctx { get; private set; }
        public CrowdPerson CtxPerson { get; private set; }
        public CrowdGroup CtxGroup { get; private set; }
        public Marker CtxMarker { get; private set; }
        public CrowdGroup PendingEscort { get; private set; }
        public bool Following { get; private set; }
        public PoliceTeam FollowTeam { get; private set; }

        readonly HashSet<CrowdPerson> claimed = new HashSet<CrowdPerson>();
        readonly HashSet<(CrowdGroup, CrowdGroup)> clashes = new HashSet<(CrowdGroup, CrowdGroup)>();
        readonly Dictionary<(CrowdGroup, CrowdGroup), float> clashSince = new Dictionary<(CrowdGroup, CrowdGroup), float>();
        readonly HashSet<CrowdGroup> wasAngry = new HashSet<CrowdGroup>();
        float started, nextSlow;
        GameObject arrowPin; WorldUILabel arrowLabel; Func<Vector3> arrowAt; string arrowText;
        WorldUIOrderArrow orderArrow; float orderUntil;
        public string ObjectiveArrowText => arrowText;
        public Vector3 ObjectiveArrowPosition => arrowAt != null ? arrowAt() : Vector3.zero;

        void Awake() { Instance = this; }
        void OnDestroy()
        {
            if (Instance && Instance != this) return;   // 25 Dec: the next operation is built before this one is gone (next level on the same streets): the lists are its own by now
            Instance = null;
            foreach (var g in Groups.ToList()) if (g) Destroy(g.gameObject);
            Groups.Clear(); Lines.Clear(); BlockVans.Clear();
        }

        public void Begin()
        {
            started = Time.time; Minute = StartMinute;
            var arrow = PoliceMode.WorldUI("UI_OrderArrow", transform);
            if (arrow) { orderArrow = arrow.GetComponent<WorldUIOrderArrow>(); arrow.SetActive(false); }
            arrowPin = PoliceMode.WorldUI("UI_Pin_Objective", transform);
            var l = PoliceMode.WorldUI("UI_Label_Area", transform);
            if (l) arrowLabel = l.GetComponent<WorldUILabel>();
            if (arrowPin) arrowPin.SetActive(false);
            if (arrowLabel) arrowLabel.gameObject.SetActive(false);
            Note("begin " + Title);
            Stage = Phase.Briefing;
            BuildBriefing();
            if (!SkipBriefing && Teams.Count > 0 && Teams[0] && CityCameraRig.Instance) CityCameraRig.Instance.FocusOn(Teams[0].Eye, true);   // 25 Dec: the shift opens on the player's own officers, not on an empty yard
            Note("briefing");
            if (SkipBriefing) { Stage = Phase.Live; started = Time.time; Minute = StartMinute; Note("live (lesson, no briefing)"); }   // 23 Dec: lessons start on the street
        }

        // ------------------------------------------------------------------ 20 Dec: briefing, deployment, escalation

        /// <summary>The briefing card: objectives, the force on duty, and the carry-over intel of section 9.4.</summary>
        void BuildBriefing()
        {
            Briefing.Clear();
            Briefing.Add($"{Card}");
            foreach (var o in Objectives) if (!string.IsNullOrEmpty(o.Text)) Briefing.Add((o.Main ? "OBJECTIVE  " : "BONUS  ") + o.Text);
            Briefing.Add("ON DUTY  " + string.Join(", ", Teams.Select(t => $"{t.CallSign} ({t.Strength})")));
            if (Career != null)
            {
                var hurt = Career.teams.Where(t => t.injured > 0).Select(t => $"{t.letter} -{t.injured}").ToList();
                if (hurt.Count > 0) Briefing.Add("INJURED (miss this op)  " + string.Join(", ", hurt));
                var firms = Groups.Where(g => g && FirmOf(g) != null).Select(FirmOf).Distinct().ToList();
                foreach (var f in firms) Briefing.Add($"INTEL  {f} turnout strength {Career.Firm(f).strength}");
                if (Career.intel) Briefing.Add("INTEL  a booked ringleader talked: the ambush route will be marked early");
                if (!string.IsNullOrEmpty(Career.checkpoint)) Briefing.Add($"RETRY  from the checkpoint: {Career.checkpoint}");
                Briefing.Add($"{Career.rank} · £{Career.budget:N0} · cells {Career.cells - Career.cellsUsed}/{Career.cells} free · vans {Career.vans}");
            }
        }

        /// <summary>DEPLOY on the briefing card: the clock starts and the teams go to their posts.</summary>
        public void Deploy()
        {
            if (Stage != Phase.Briefing) return;
            Stage = Phase.Deployment; started = Time.time; Minute = StartMinute;
            Note("deploy");
            Radio("Bronze", "Teams to your posts. Suggested tasks are on the bar.");
            Changed?.Invoke();
        }

        void GoLive(string why)
        {
            if (Stage != Phase.Deployment) return;
            Stage = Phase.Live; Note("live (" + why + ")");
        }

        /// <summary>The escalation ladder: Public Order 70 / 45 / 20 raise it one step each, once. Each step is
        /// heard on the radio, raises the anger of every free group and draws the objective arrow to the worst one.</summary>
        void CheckEscalation()
        {
            int level = PublicOrder < 20 ? 3 : PublicOrder < 45 ? 2 : PublicOrder < 70 ? 1 : 0;
            while (Escalation < level)
            {
                Escalation++;
                Note($"escalation {Escalation} {EscalationNames[Escalation]}");
                Feed("ESCALATION: " + EscalationNames[Escalation], "icon_alert");
                Radio("Silver", Escalation == 1 ? "Tension rising. Get between them before it goes." : Escalation == 2 ? "This is disorder now. Arrests on sight for anyone throwing." : "Serious disorder. Hold the lines, everything else waits.");
                foreach (var g in Groups) if (g && g.LiveCount > 0 && !g.Dispersed) g.Anger = Mathf.Min(1f, g.Anger + .04f * Escalation);
                var worst = Groups.Where(g => g && g.LiveCount > 0 && !g.Dispersed).OrderByDescending(g => g.Anger).FirstOrDefault();
                if (worst) { var w = worst; Urgent(EscalationNames[Escalation] + " · " + w.Title, () => w.Centre, () => w && w.LiveCount > 0 && !w.Dispersed && w.Anger > .45f, 8); }
                OnEscalation?.Invoke(Escalation);
            }
        }

        /// <summary>The story mission each area opens with (section 9.6: 1 First Shift A1, 2 Town Hall Protest A3,
        /// 3 Friendly at Riverside A2, 4 The Away Train A4).</summary>
        public static int MissionOf(CityAreaId area) => area == CityAreaId.A1_MarketStreet ? 1 : area == CityAreaId.A3_CivicSquare ? 2 : area == CityAreaId.A2_StadiumQuarter ? 3 : 4;

        /// <summary>Which career firm a group belongs to (section 9.4: Riverside, the away club, North End).</summary>
        public static string FirmOf(CrowdGroup g)
        {
            if (!g) return null;
            if (g.Title != null && g.Title.Contains("NORTH END")) return "North End";
            if (g.Side == GroupSide.Firm || g.Title != null && (g.Title.Contains("RIVERSIDE") || g.Title.Contains("QUAY"))) return "Riverside";
            if (g.Side == GroupSide.Away) return "Portgate";
            return null;
        }

        public void Note(string line) { Log.Add($"{Clock} {line}"); }
        public string Clock { get { int m = Mathf.FloorToInt(Minute); return $"{m / 60:00}:{m % 60:00}"; } }
        public float Elapsed => Time.time - started;

        public Beat At(string hhmm, string name, Action act)
        {
            var p = hhmm.Split(':');
            var b = new Beat { Minute = int.Parse(p[0]) * 60 + int.Parse(p[1]), Name = name, Act = act };
            Beats.Add(b); return b;
        }

        public Objective AddObjective(string text, bool main = true) { var o = new Objective { Text = text, Main = main }; Objectives.Add(o); return o; }

        // ------------------------------------------------------------------ the loop

        void Update()
        {
            if (Finished) { UpdateArrow(); return; }
            if (Stage == Phase.Briefing) { started = Time.time; Minute = StartMinute; return; }
            if (Stage == Phase.Deployment && Minute >= StartMinute + 3) GoLive("deployment window over");
            Minute = Mathf.Min(EndMinute, StartMinute + (Time.time - started) / Mathf.Max(.05f, SecondsPerMinute));
            for (int i = 0; i < Beats.Count; i++)   // beats may schedule more beats (index loop)
            {
                var b = Beats[i];
                if (!b.Fired && Minute >= b.Minute)
                {
                    b.Fired = true; b.FiredAt = Time.time;
                    Note("beat " + b.Name);
                    try { b.Act?.Invoke(); } catch (Exception e) { Debug.LogException(e); }
                }
            }
            if (Time.time > nextSlow) { nextSlow = Time.time + .5f; SlowTick(.5f); }
            UpdateArrow();
            if (orderArrow && orderArrow.gameObject.activeSelf && Time.time > orderUntil) orderArrow.gameObject.SetActive(false);
            for (int i = Markers.Count - 1; i >= 0; i--)
            {
                var m = Markers[i];
                if (m.Live != null && !m.Live()) m.Done = true;
                if (m.Done || m.Where == null && m.Follow == null && m.At == Vector3.zero) { RemoveMarker(m); continue; }
                var p = m.Position;
                if (m.Pin) m.Pin.transform.position = p + Vector3.up * (2.8f * NewCityHooligan.DisplayScale);
                if (m.Ring) m.Ring.transform.position = p + Vector3.up * .05f;
            }
            FollowCamera();
            NewCityHooligan.RefreshDisplayScale();
            if (Minute >= EndMinute)
            {   // 23 Dec: the clock never ends the shift while a prisoner is still being walked to the van (grace of 60 s, then it ends anyway)
                if (endReachedAt <= 0f) endReachedAt = Time.time;
                bool escorting = false;
                foreach (var g in Groups) { foreach (var m in g.Members) if (m && m.Current == CrowdPerson.State.Escorted) { escorting = true; break; } if (escorting) break; }
                if (!escorting || Time.time - endReachedAt > 60f) Finish(false);
            }
        }

        readonly List<(string text, Func<Vector3> at, Func<bool> active, int priority)> urgent = new List<(string, Func<Vector3>, Func<bool>, int)>();
        /// <summary>Register an urgent thing; the objective arrow always shows the active one with the highest priority
        /// and moves on when it is handled (section 4.6).</summary>
        public void Urgent(string text, Func<Vector3> at, Func<bool> active, int priority) => urgent.Add((text, at, active, priority));

        void PickArrow()
        {
            (string text, Func<Vector3> at, Func<bool> active, int priority) best = default; bool any = false;
            foreach (var u in urgent)
            {
                bool on; try { on = u.active(); } catch { on = false; }
                if (on && (!any || u.priority > best.priority)) { best = u; any = true; }
            }
            if (!any) { if (arrowText != null) ClearArrow(); return; }
            if (best.text != arrowText) ObjectiveArrow(best.text, best.at);
        }

        void SlowTick(float dt)
        {
            PickArrow();
            // clashes between hostile groups with no line between them (−1 per second, fights start)
            for (int i = 0; i < Groups.Count; i++)
                for (int j = i + 1; j < Groups.Count; j++)
                {
                    var a = Groups[i]; var b = Groups[j];
                    if (!a || !b || !a.Hostile(b) || a.LiveCount == 0 || b.LiveCount == 0) continue;
                    var key = (a, b);
                    float d = Vector3.Distance(a.Centre, b.Centre);
                    bool clash = !Fights.Any(f => f.a && f.b && (f.a.Group == a && f.b.Group == b || f.a.Group == b && f.b.Group == a)) && d < Mathf.Max(7f, (a.Radius + b.Radius) * .8f) && !LineBetween(a.Centre, b.Centre) && !a.Dispersed && !b.Dispersed;
                    if (clash)
                    {
                        if (clashes.Add(key)) { clashSince[key] = Time.time; FightsStarted++; Order(-8, $"clash: {a.Title} and {b.Title}"); Feed($"CLASH: {a.Title} v {b.Title}", "icon_alert"); GroupCall("CLASH", "icon_alert", () => (a.Centre + b.Centre) * .5f, () => a && b && Clashing(a) && Clashing(b), t => HoldGroup(t, a), UnitType.Riot); OnClash?.Invoke(a, b); }
                        Order(-1f * dt, null);
                        a.Anger = Mathf.Min(1, a.Anger + .03f); b.Anger = Mathf.Min(1, b.Anger + .03f);
                        foreach (var m in a.Members.Concat(b.Members))
                            if (m && m.Free && (Time.frameCount + m.Body.Id * 7) % 45 == 0) { m.Body.Strike(); m.ForcedMood = (int)PersonMood.Violent; }   // WP6b S17: combo order, each fighter on his own beat
                    }
                    else if (clashes.Remove(key)) { Feed($"{a.Title} and {b.Title} apart", "icon_check"); FightsStopped++; Order(+5, "clash ended"); foreach (var m in a.Members.Concat(b.Members)) if (m) m.ForcedMood = -1; }
                }
            // scripted fights (two people): punches; −1 per 5 s; +5 when stopped
            for (int i = Fights.Count - 1; i >= 0; i--)
            {
                var (a, b, since) = Fights[i];
                bool on = a && b && a.Free && b.Free && !a.Calmed && !b.Calmed;
                if (!on)
                {
                    Fights.RemoveAt(i); FightsStopped++; Order(+5, "fight stopped"); Feed("Fight stopped", "icon_check");
                    foreach (var m in Markers.Where(x => x.Text == "FIGHT" && (x.Follow == (a ? a.transform : null) || x.Follow == (b ? b.transform : null)))) m.Done = true;
                    continue;
                }
                if (Mathf.Repeat(Time.time - since, .9f) < dt)
                {   // WP6b S17: they trade blows in turn, each through his combo (jab, cross, hook); the hit reaction follows the zone
                    bool aSwings = (int)((Time.time - since) / .9f) % 2 == 0;
                    var (hitter, target) = aSwings ? (a, b) : (b, a);
                    hitter.Body.Face(target.Position); target.Body.Trigger(hitter.Body.Strike());
                }
                if (Mathf.Repeat(Time.time - since, 5f) < dt) Order(-1, null);
            }
            // a group calmed or sent home without force (+6)
            foreach (var g in Groups)
            {
                if (!g) continue;
                if (g.Anger > .5f) wasAngry.Add(g);
                else if (g.Anger < .2f && wasAngry.Remove(g)) { Order(+6, $"{g.Title} calmed"); Feed($"{g.Title} calmed down", "icon_check"); }
            }
            // vans: full ones leave (transport); in A3 the van books live at the custody door
            foreach (var v in Vans.ToList())
                if (v && !v.Driving && !v.Gone && (v.Count >= v.Capacity || v.Count > 0 && ReadyToLeave(v))) SendVan(v);
            Changed?.Invoke();
        }

        /// <summary>25 Dec developer: "once he is in the van it drives away". The van leaves by itself when its doors are shut and nobody else nearby is on the way to it.
        /// (The replayed First Shift guide teaches SEND VAN, so there it waits for the button.)</summary>
        bool ReadyToLeave(PoliceVanUnit v)
        {
            if (v.Escorts > 0 || v.DoorsOpen || v.BlockActive || Time.time - v.LoadedAt < 1.2f) return false;
            var guide = HooliganManager.UIKit.Wp15.Wp15Ftue.Current; if (PoliceTutorial.Instance || guide && !guide.name.Contains("plevel")) return false;
            foreach (var g in Groups) if (g) foreach (var m in g.Members)
                if (m && (m.Current == CrowdPerson.State.Held || m.Current == CrowdPerson.State.Cuffed || m.Current == CrowdPerson.State.Escorted) && Vector3.Distance(m.Position, v.transform.position) < 40f) return false;
            return true;
        }

        public event Action<CrowdGroup, CrowdGroup> OnClash;
        public bool Clashing(CrowdGroup g) => clashes.Any(c => c.Item1 == g || c.Item2 == g);
        public int ClashCount => clashes.Count;

        /// <summary>23 Dec: vans parked across a street by BLOCK (they separate groups like a barrier line and carve the NavMesh).</summary>
        public static readonly List<PoliceVanUnit> BlockVans = new List<PoliceVanUnit>();
        public static bool LineBetween(Vector3 a, Vector3 b) => Lines.Any(l => l && l.Crosses(a, b)) || BlockVans.Any(v => v && v.Blocks(a, b));
        public static PoliceLine LineCrossing(Vector3 a, Vector3 b) => Lines.FirstOrDefault(l => l && (l.Formed || l.Team.OnLine || l.BarriersPlanted > 0) && l.Crosses(a, b));

        public float PolicePresence(Vector3 p, float r)
        {
            int n = 0; float r2 = r * r;
            foreach (var t in Teams) foreach (var o in t.Officers) if (o && (o.transform.position - p).sqrMagnitude < r2) n++;
            return n;
        }

        public PoliceTeam NearestFreeTeam(Vector3 p, Func<PoliceTeam, bool> filter = null, float within = 1e4f)
        {   // stable pick: distance in 3 m bands (busy teams count 1.6x farther), ties by the team's fixed order. Two teams a few cm apart
            // (a NavMesh frame difference) used to flip the choice between runs; now a band decides, then the roster order.
            PoliceTeam best = null; int bestBand = int.MaxValue;
            for (int i = 0; i < Teams.Count; i++)
            {
                var t = Teams[i];
                if (!t || t.Available == 0 || filter != null && !filter(t)) continue;
                float d = (t.Centre - p).magnitude * (t.Free ? 1f : 1.6f);
                if (d > within) continue;
                int band = Mathf.RoundToInt(d / 3f);
                if (band < bestBand) { bestBand = band; best = t; }
            }
            return best;
        }

        // ------------------------------------------------------------------ score

        /// <summary>Public Order change (section 9.1). At 0 the operation fails: the lose rule is PENDING CLIENT
        /// (open question 1), implemented as written: fail, then retry from the checkpoint.</summary>
        public void Order(float delta, string why)
        {
            if (Finished) return;
            PublicOrder = Mathf.Clamp(PublicOrder + delta, HoldReactions && delta < 0f ? Mathf.Min(PublicOrder, 60f) : 0f, 100f);   // 25 Dec: nobody loses while the guide is still showing the taps
            if (why != null) Note($"order {(delta >= 0 ? "+" : "")}{delta:0} {why} -> {PublicOrder:0}");
            CheckEscalation();
            if (PublicOrder <= 0f) Finish(true);
        }

        public void Force(string why) { ForceCount++; Order(-4, "force: " + why); }

        public void Feed(string text, string icon, Vector3? at = null)
        {
            FeedLines.Add(new FeedLine { Text = text, Icon = icon, Time = Time.time, At = at ?? Vector3.zero, HasPlace = at.HasValue });
            FeedHistory.Add(text);
            if (FeedLines.Count > 12) FeedLines.RemoveAt(0);
            Note("feed " + text);
        }

        /// <summary>Portrait id of the last radio speaker (StoryLines, e.g. "commander" = Sergeant Hale); the HUD can show it beside the line.</summary>
        public string RadioPortrait;
        public void Radio(string who, string line, string portrait = null)
        {
            RadioWho = who; RadioLine = line; RadioPortrait = portrait; RadioUntil = Time.time + 3.5f;
            var speaker = Teams.FirstOrDefault(t => t && who.StartsWith(t.CallSign));   // WP6b O4: the bark comes from an officer of that team
            var officer = speaker && speaker.Unit != UnitType.Mounted ? speaker.Officers.FirstOrDefault(o => o && !speaker.Busy.Contains(o)) : null;   // riders: H6 radio layer not authored on AC_Rider
            if (officer) officer.Trigger("PA_PoliceRadio");
            Note($"radio {who}: {line}");
        }

        public void Toast(string text) { ToastText = text; ToastUntil = Time.time + 2.2f; Note("toast " + text); }

        public bool Claim(CrowdPerson p) => p && claimed.Add(p);
        public void Unclaim(CrowdPerson p) { if (p) claimed.Remove(p); }
        public bool Claimed(CrowdPerson p) => claimed.Contains(p);
        public bool Chased(CrowdPerson p) => claimed.Contains(p);

        public void Arrested(CrowdPerson p, PoliceTeam team)
        {
            Arrests++;
            Note($"arrested {(p.Nickname ?? p.name)} by {team.CallSign}");
            Feed($"{team.CallSign}: one in cuffs{(p.Ringleader ? " (ringleader)" : "")}", "icon_arrest", p.Position);
            if (p.Ringleader && p.Group)
            {   // a ringleader calms his whole group; half of them go home; intel for the next operation
                p.Group.Anger = Mathf.Max(0, p.Group.Anger - .4f);
                if (Career != null) Career.intel = true;
                Radio("Bronze", "Good. Without him they've got nothing.");
            }
            foreach (var m in Markers.Where(x => x.Follow == p.transform)) m.Done = true;
            OnArrest?.Invoke(p);
        }
        public event Action<CrowdPerson> OnArrest;

        public void Calmed(CrowdPerson p) { Calms++; Order(+2, "talked down"); Feed("Talked down", "icon_check", p.Position); foreach (var m in Markers.Where(x => x.Follow == p.transform)) m.Done = true; }

        public void LineBreached(PoliceLine line, CrowdGroup g)
        {
            Order(-15, "line breached");
            Injuries++; if (line.Team) line.Team.InjuredThisOp++;   // 20 Dec: a broken line costs an officer for the next operation (9.4)
            var hurt = line.Team ? line.Team.LineOfficers.FirstOrDefault(o => o) : null;   // WP6b O25b-d, O26
            if (hurt) StartCoroutine(Hurt(hurt, line.Team));
            Feed($"LINE BREACHED: {line.Team.CallSign}", "icon_alert", line.Centre);
            Radio(line.Team.CallSign, "We can't hold them!");
            foreach (var o in Objectives.Where(x => x.Text.Contains("barrier line"))) o.Failed = true;
            OnBreach?.Invoke(line);
        }
        public event Action<PoliceLine> OnBreach;
        /// <summary>23 Dec: an officer hurt on a breached line falls, gets up, falls back to the team's van (or home), recovers there for 20 s as "busy" (the team works one short) and returns.</summary>
        System.Collections.IEnumerator Hurt(PoliceBody o, PoliceTeam team)
        {
            if (team) team.Busy.Add(o);
            o.Stop(); o.Frozen = true; o.Trigger("Fall");
            yield return new WaitForSeconds(4f);
            if (!o) yield break;
            o.Trigger("GetUp"); o.SetBool("Injured", true);
            yield return new WaitForSeconds(1.2f);
            if (o) o.Frozen = false;
            if (!team) yield break;
            var rest = team.Van ? team.Van.RearPoint : team.Home;
            Feed($"{team.CallSign}: officer down, falling back to the van", "icon_alert", o ? o.transform.position : rest);
            float give = Time.time + 25f;
            while (o && Time.time < give && Vector3.Distance(o.transform.position, rest) > 1.6f) { o.Walk(rest); yield return null; }
            if (o) o.Stop();
            yield return new WaitForSeconds(20f);
            if (!o) yield break;
            o.SetBool("Injured", false); team.Release(o);
            Feed($"{team.CallSign}: officer back on duty", "icon_check", o.transform.position);
        }

        public void EscortDelivered(PoliceTeam team, CrowdGroup g)
        {
            Escorts++;
            bool clean = !Clashing(g);
            Order(clean ? +10 : 0, "escort delivered");
            Feed($"{team.CallSign}: {g.Title} delivered", "icon_check");
            OnEscortDelivered?.Invoke(g);
        }
        public event Action<CrowdGroup> OnEscortDelivered;

        // ------------------------------------------------------------------ world markers and arrows

        public WorldUITension ProgressRing(Transform over)
        {
            var go = PoliceMode.WorldUI("UI_TensionRing", null);
            if (!go) return null;
            go.name = "Cuffing progress";
            go.transform.position = over.position + Vector3.up * .06f;
            var t = go.GetComponent<WorldUITension>();
            t.radius = 1.1f; t.width = .22f; t.alarmAt = 1.1f; t.maxFill = .2f; t.Rebuild(); t.SetTension(0);
            return t;
        }

        /// <summary>A trouble marker: pulsing red ring with an icon (fist, flare, barrier, runner) that opens SEND.</summary>
        public Marker AddMarker(Transform follow, string icon, string text, Vector3 at = default, Action<PoliceTeam> send = null, Func<PoliceTeam> suggest = null)
        {
            var m = new Marker { Follow = follow, At = at, Icon = icon, Text = text, Send = send, Suggest = suggest };
            m.Pin = PoliceMode.WorldUI("UI_Pin_Alert", transform);
            if (m.Pin && m.Pin.GetComponent<WorldUIPin>() is WorldUIPin pin) { pin.customIcon = icon; pin.pulse = true; pin.Rebuild(); }
            m.Ring = PoliceMode.WorldUI("UI_TroubleZone", transform);
            if (m.Ring && m.Ring.GetComponent<WorldUIRing>() is WorldUIRing ring) ring.Set(WorldUITeam.Alert, 3f);
            Markers.Add(m);
            Note("marker " + text);
            return m;
        }
        /// <summary>25 Dec: every big moment of a mission (the firm leaves the pub, the fan zone surges, the counter-protest...) is a call with one SEND tap,
        /// not only an arrow: a first-time player answered every call he saw and still lost the order.</summary>
        public Marker GroupCall(string text, string icon, Func<Vector3> at, Func<bool> live, Action<PoliceTeam> send, UnitType? best = null)
        {
            var m = AddMarker(null, icon, text, at(), send, best == null ? (Func<PoliceTeam>)null : () => NearestFreeTeam(at(), t => t.Unit == best.Value));
            m.Where = at; m.Live = live; return m;
        }

        void RemoveMarker(Marker m)
        {
            if (m.Pin) Destroy(m.Pin);
            if (m.Ring) Destroy(m.Ring);
            Markers.Remove(m);
            if (CtxMarker == m) CloseContext();
        }

        /// <summary>The one objective arrow (section 4.6): a bobbing pin with words over the most urgent thing.</summary>
        public void ObjectiveArrow(string text, Func<Vector3> at)
        {
            arrowText = text; arrowAt = at;
            Note("arrow " + text);
            if (arrowLabel) arrowLabel.Set(text, -1, WorldUITeam.Objective, "icon_flag");
        }
        public void ClearArrow() { arrowText = null; arrowAt = null; }

        void UpdateArrow()
        {
            bool on = arrowAt != null && !Finished;
            if (arrowPin && arrowPin.activeSelf != on) arrowPin.SetActive(on);
            if (arrowLabel && arrowLabel.gameObject.activeSelf != on) arrowLabel.gameObject.SetActive(on);
            if (!on) return;
            var p = arrowAt();
            float s = NewCityHooligan.DisplayScale, bob = Mathf.Sin(Time.time * 3f) * .35f;
            if (arrowPin) arrowPin.transform.position = p + Vector3.up * ((4.2f + bob) * s);
            if (arrowLabel) arrowLabel.transform.position = p + Vector3.up * ((6.1f + bob) * s);
        }

        void ShowOrder(PoliceTeam t, Vector3 target)
        {
            if (!orderArrow) return;
            orderArrow.gameObject.SetActive(true);
            orderArrow.SetPath(t.Centre + Vector3.up * .05f, target + Vector3.up * .05f);
            orderUntil = Time.time + 3f;
        }

        // ------------------------------------------------------------------ vans and custody

        /// <summary>The van that takes a prisoner arrested near `p`: the nearest one with cage room; if none, a van is
        /// called in from the exit lane (Garage level permitting).</summary>
        int vanSerial = 1;
        public PoliceVanUnit VanFor(Vector3 p)
        {   // 20 Dec: the nearest van with cage room (a driving van counts at its destination). An idle one with no escort drives over to a far arrest;
            // if even the nearest van is more than 35 m away (or busy at the other end), another is called from the exit lane while the cap allows.
            PoliceVanUnit v = null; float bd = float.MaxValue;
            foreach (var x in Vans) { if (!x || x.Gone || x.Riot || x.BlockActive || x.Count >= x.Capacity) continue; float dd = (x.Destination - p).magnitude; if (dd < bd) { bd = dd; v = x; } }
            int inUse = Vans.Count(x => x && !x.Riot && !x.Gone);   // 22 Dec: vans that already drove out no longer count against the cap (escorts waited 110-120 s for a van that could never be called)
            bool canCall = Career == null || inUse < Career.vans + 2;
            if (v)
            {
                if (!v.Driving && v.Escorts == 0 && (bd > 14f || bd > 7f && !v.DoorsInView))   // 12 s walk at 0.8 m/s at most
                {
                    StartCoroutine(v.ComeFor(p)); Radio("Control", $"{v.Name} coming to you.");
                    return v;
                }
                if (bd <= 35f || !canCall) return v;
            }
            if (!canCall) return null;
            var nv = PoliceVanUnit.Spawn("Van " + (++vanSerial), false, ExitLane, 0, transform);
            Vans.Add(nv);
            StartCoroutine(nv.ComeFor(p));
            Radio("Control", $"{nv.Name} on its way to you.");
            return nv;
        }

        /// <summary>SEND VAN (or full): drive out along the exit lane; in A3 it books live at the custody door.</summary>
        public void SendVan(PoliceVanUnit v)
        {
            if (!v || v.Driving || v.Gone || v.Count == 0) return;
            Feed($"{v.Name} leaving with {v.Count}", "icon_van");
            StartCoroutine(LiveBooking && CustodyDoor != Vector3.zero ? BookAtCustody(v) : Transport(v));
        }

        IEnumerator Transport(PoliceVanUnit v)
        {
            int n = v.Count;
            yield return v.DriveOut(ExitLane);
            foreach (var pr in v.Cage.ToList()) Book(pr);   // 22 Dec: the van reaches the station: each prisoner is booked (cell free) or bailed, in every area (tutorial step "book at station")
            v.Cage.Clear();
            Note($"transport {v.Name} {n}");
        }

        /// <summary>Section 5 step 9 live: the van backs up to custody, each prisoner is walked to the custody door and
        /// goes in; booked only if a cell is free, otherwise released on bail.</summary>
        IEnumerator BookAtCustody(PoliceVanUnit v)
        {
            var bay = CustodyDoor + (v.transform.position - CustodyDoor).normalized * 7f;
            yield return v.DriveTo(bay, true);
            yield return v.Doors(true);
            foreach (var p in v.Cage.ToList())
            {
                if (!p) continue;
                p.gameObject.SetActive(true);
                p.Body.Agent.enabled = true;
                p.Body.Place(v.RearPoint, CustodyDoor);
                p.Current = CrowdPerson.State.Escorted;
                float end = Time.time + 25f;
                while (p && Time.time < end && Vector3.Distance(p.Position, CustodyDoor) > 1.4f) { p.Body.MoveTo(CustodyDoor, 1.3f); yield return null; }
                // WP6b O31 + S19 (A3 live custody): the nearest free officer writes the booking while the prisoner sits on the bench
                var desk = PoliceBody.All.Where(o => o && o.isActiveAndEnabled && !o.Paired && !o.Rider && !o.Dog && o.Has("Interact") && Vector3.Distance(o.transform.position, CustodyDoor) < 25f)
                    .OrderBy(o => (o.transform.position - CustodyDoor).sqrMagnitude).FirstOrDefault();
                if (p) { p.Body.Stop(); p.Body.SetBool("Benched", true); }
                if (desk) { desk.Face(p ? p.Position : CustodyDoor); desk.Trigger("Interact"); }
                yield return new WaitForSeconds(2.2f);
                if (p) p.Body.SetBool("Benched", false);
                Book(p);
                if (p) p.gameObject.SetActive(false);
                yield return new WaitForSeconds(.4f);
            }
            v.Cage.Clear();
            yield return v.Doors(false);
        }

        public void Book(CrowdPerson p)
        {
            bool cell = Career == null || Career.cellsUsed < Career.cells;
            if (cell)
            {
                Booked++; if (Career != null) { Career.cellsUsed++; Career.bookedTotal++; if (p && p.Ringleader) Career.ringleadersBooked++; }
                if (p) { p.Current = CrowdPerson.State.Booked; p.Log("9 booked"); }
                Order(p && p.Ringleader ? +4 : 0, "booked");
                Feed("Booked in custody", "icon_check");
            }
            else
            {
                Bailed++; if (Career != null) Career.bailedTotal++;
                if (p) { p.Current = CrowdPerson.State.Gone; p.Log("9 bailed"); }
                Feed("No cell free: released on bail", "icon_cross");
            }
        }

        // ------------------------------------------------------------------ end and grade

        public void Finish(bool failed)
        {
            if (Finished) return;
            if (PoliceLessons.MustBePassed(MissionNo) && !LessonPassed) failed = true;   // 24 Dec: a lesson is passed only by doing it; the clock or a lost target means retry
            Finished = true; Failed = failed;
            foreach (var o in Objectives) if (!o.Done && !o.Failed && o.Main && !failed) o.Done = EvaluateAtEnd?.Invoke(o) ?? true;
            int missed = Objectives.Count(o => o.Main && (o.Failed || !o.Done));
            if (failed) Grade = "D";
            else if (PublicOrder >= 80 && missed == 0 && ForceCount <= 1) Grade = "A";
            else if (PublicOrder >= 60 && missed <= 1) Grade = "B";
            else if (PublicOrder >= 40 && missed < 2) Grade = "C";
            else Grade = "D";
            Note($"finish grade {Grade} order {PublicOrder:0} missed {missed} force {ForceCount} failed {failed}");
            if (failed) Radio("Control", "Public Order lost. Operation failed: retry from the checkpoint. (Lose rule pending client.)");
            if (Career != null)
            {
                foreach (var v in Vans) if (v && !v.Gone && v.Count > 0) { Career.prisonersInTransit += v.Count; }
                Career.history.Add(new OperationRecord { operation = Title, area = Area.ToString(), grade = Grade, publicOrder = Mathf.RoundToInt(PublicOrder), arrests = Arrests, booked = Booked, force = ForceCount, failed = failed, when = DateTime.Now.ToString("s") });
                // 20 Dec: the consequences of section 9.4, written to the career and listed on the debrief card
                Debrief.Clear();
                int inTransit = Vans.Where(v => v && !v.Gone).Sum(v => v.Count);
                int budget0 = Career.budget, xp0 = Career.xp; string rank0 = Career.rank;
                Career.budget += failed ? 0 : (Grade == "A" ? 200 : Grade == "B" ? 160 : Grade == "C" ? 130 : 100);
                Career.AddXp(failed ? 20 : 100 + Arrests * 15 + (Grade == "A" ? 120 : Grade == "B" ? 60 : 0));
                Career.checkpoint = failed ? Title : "";
                Debrief.Add($"BUDGET  £{budget0:N0} -> £{Career.budget:N0}" + (failed ? " (no grant: failed)" : $" (grant, grade {Grade} bonus, £50 x {Booked} booked)"));
                Debrief.Add($"XP  {xp0} -> {Career.xp}" + (Career.rank != rank0 ? $"  ·  PROMOTED to {Career.rank}" : $"  ·  {Career.rank}"));
                foreach (var firm in Groups.Where(g => g && FirmOf(g) != null).GroupBy(FirmOf))
                {
                    var rec = Career.Firm(firm.Key); int s0 = rec.strength;
                    bool leaderLifted = firm.Any(g => g.Ringleader && g.Ringleader.Current >= CrowdPerson.State.Cuffed);
                    rec.strength = Mathf.Clamp(rec.strength + (failed ? 2 : leaderLifted ? -2 : 0), 6, 40);
                    Debrief.Add($"FIRM  {firm.Key} strength {s0} -> {rec.strength}" + (failed ? " (they won the day)" : leaderLifted ? " (ringleader lifted)" : " (no ringleader lifted)"));
                    if (leaderLifted && !failed) Career.intel = true;
                }
                // injured officers miss the next operation: last op's injured are back now, this op's are out
                foreach (var rec in Career.teams)
                {
                    var team = Teams.FirstOrDefault(t => t.Letter == rec.letter);
                    rec.injured = team ? Mathf.Min(rec.size - 1, team.InjuredThisOp) : 0;
                }
                int hurt = Career.teams.Sum(t => t.injured);
                Debrief.Add(hurt > 0 ? $"INJURED  {hurt} officer(s) miss the next operation: {string.Join(", ", Career.teams.Where(t => t.injured > 0).Select(t => t.letter + " -" + t.injured))}" : "INJURED  none");
                Debrief.Add($"CUSTODY  booked {Booked}, bailed {Bailed}, in vans to custody {inTransit}, cells {Career.cellsUsed}/{Career.cells}");
                bool lessonOp = MissionNo >= PoliceLessons.First;
                if (lessonOp && !failed) { PoliceLessons.Complete(Career, MissionNo - PoliceLessons.First + 1); Debrief.Add(PoliceLessons.NextLater(Career) != null ? $"NEXT  lesson {Career.lesson + 1} of 10: {PoliceLessons.NextLater(Career).Title}" : Career.lesson >= 7 ? "NEXT  the full campaign is unlocked" : $"NEXT  lesson {Career.lesson + 1} of 7"); }
                else if (!failed && Grade != "D" && MissionNo > 0 && MissionNo < PoliceLessons.First && Career.mission == MissionNo) { Career.mission++; Debrief.Add($"NEXT  mission {Career.mission} unlocked"); }
                else Debrief.Add(failed ? $"NEXT  retry {Title} from the checkpoint" : $"NEXT  mission {Career.mission}");
                try { DebriefExtra?.Invoke(Debrief); } catch (Exception e) { Debug.LogException(e); }
                if (lessonOp) { }
                else if (MissionNo > 0) { while (Career.missionGrades.Count < MissionNo) Career.missionGrades.Add(""); if (!failed && string.CompareOrdinal(Grade, Career.missionGrades[MissionNo - 1] == "" ? "Z" : Career.missionGrades[MissionNo - 1]) < 0) Career.missionGrades[MissionNo - 1] = Grade; }
                else if (!failed) Career.shiftsDone++;
                Note("debrief " + string.Join(" | ", Debrief));
                PoliceSave.Save(Career);
            }
            Stage = Phase.Debrief;
            foreach (var t in Teams) if (t && !failed) foreach (var o in t.Officers) if (o && !t.Busy.Contains(o) && o.Anim && o.Has("MX_Salute")) o.Trigger("MX_Salute");   // WP6b O32 the day closes
            Changed?.Invoke();
        }
        public Func<Objective, bool> EvaluateAtEnd;

        // ------------------------------------------------------------------ one-tap command flow (section 4)

        public void SelectTeam(PoliceTeam t)
        {
            if (Selected) Selected.Select(false);
            Selected = Selected == t ? null : t;
            if (Selected) { Selected.Select(true); Note("select " + t.CallSign); }
            PendingTask = TeamTask.Standby; CloseContext(false);
            Changed?.Invoke();
        }

        public void Deselect() { if (Selected) Selected.Select(false); Selected = null; PendingTask = TeamTask.Standby; Changed?.Invoke(); }

        /// <summary>Task button: arm it; the next world tap is the target. A second tap with no target repeats the last
        /// target (PATROL again, PUSH the line).</summary>
        public void TaskButton(TeamTask task)
        {
            if (!Selected) return;
            if (PendingTask == task)
            {
                if (task == TeamTask.Separate && Selected.Line && Selected.OnLine) { Selected.Line.Push(); Toast($"{Selected.CallSign.ToUpperInvariant()} · PUSH"); }
                else if (task == TeamTask.Escort && Selected.TargetGroup && Selected.TargetGroup.Escort == Selected) { var g = Selected.TargetGroup; g.Hold = !g.Hold; Toast(g.Hold ? "COLUMN HOLDING" : "COLUMN MOVING"); }
                else if (Selected.TargetPoint != Vector3.zero) Issue(Selected, task, Selected.TargetPoint, Selected.TargetGroup, null);
                PendingTask = TeamTask.Standby; Changed?.Invoke(); return;
            }
            if (task == TeamTask.Support) { var tgt = SupportTarget(Selected); if (!tgt) Toast("NO TEAM NEEDS SUPPORT"); else Issue(Selected, task, tgt.Centre, null, null); PendingTask = TeamTask.Standby; Changed?.Invoke(); return; }
            if (task == TeamTask.Retreat) { Issue(Selected, task, Selected.Van ? Selected.Van.RearPoint : Selected.Home, null, null); PendingTask = TeamTask.Standby; Changed?.Invoke(); return; }
            PendingTask = task; Note("task armed " + task);
            Changed?.Invoke();
        }

        /// <summary>Whether a team can take a task, and why not (shown on tap).</summary>
        public string CannotDo(PoliceTeam t, TeamTask task)
        {
            if (t.Available == 0) return "BUSY";
            if (TaskLocked(task)) return "NOT YET: A LATER LESSON";
            if (task == TeamTask.Escort && t.Unit == UnitType.Riot) return "RIOT CANNOT ESCORT (TOO SLOW)";
            if (task == TeamTask.Patrol && t.Unit == UnitType.Riot) return "RIOT DOES NOT PATROL";
            return null;
        }

        public void Issue(PoliceTeam t, TeamTask task, Vector3 point, CrowdGroup group, CrowdPerson person)
        {
            if (task == TeamTask.Block) { if (BlockWithVan(t, point, group)) return; task = TeamTask.Separate; }   // 23 Dec: BLOCK parks a van across the street; with no van free it falls back to a barrier line
            var why = CannotDo(t, task);
            if (why != null) { Toast($"{t.CallSign.ToUpperInvariant()} {why}"); return; }
            // 23 Dec: a tap between two groups can land off the baked mesh (buildings grew 0.1 m with the 0.6 agent radius): widen the search before refusing, so SEPARATE / INTERVENE never die silently
            if (!NavMesh.SamplePosition(point, out var hit, 8f, NavMesh.AllAreas) && !NavMesh.SamplePosition(point, out hit, 30f, NavMesh.AllAreas)) { Toast($"{t.CallSign.ToUpperInvariant()} · NO PATH"); return; }
            if (task == TeamTask.Separate && t.Line && t.Line.Formed && Vector3.Distance(t.Line.Centre, hit.position) < 6f) { t.Line.Push(); Toast($"{t.CallSign.ToUpperInvariant()} · PUSH"); OnOrder?.Invoke(t, task); return; }
            t.Order(task, hit.position, group, person);
            ShowOrder(t, hit.position);
            Toast($"{t.CallSign.ToUpperInvariant()} · {t.Available} GOING");
            Note($"order {t.CallSign} {task} {hit.position.x:0},{hit.position.z:0}{(group ? " " + group.Title : "")}");
            if (Stage == Phase.Deployment) GoLive("first order");
            OnOrder?.Invoke(t, task);
            Changed?.Invoke();
        }
        public event Action<PoliceTeam, TeamTask> OnOrder;

        public void TapPerson(CrowdPerson p)
        {
            if (Selected && PendingTask != TeamTask.Standby) { TapGround(p.Position, p.Group, p); return; }
            Ctx = Context.Person; CtxPerson = p; CtxGroup = null; CtxMarker = null;
            Note("tap person " + (p.Nickname ?? p.name) + " " + p.Mood);
            Changed?.Invoke();
        }

        public string PersonRead(CrowdPerson p)
        {
            if (!p) return "";
            if (p.Ringleader && (p.Spotted || p.Mood != PersonMood.Calm)) return "RINGLEADER · ARREST (sends 2)";
            switch (p.Mood)
            {
                case PersonMood.Violent: return "VIOLENT · ARREST (sends 2)";
                case PersonMood.Rowdy: return "ROWDY · TALK calms him";
            }
            return "SUPPORTER · leave him";
        }

        public void PersonAction(string action)
        {
            var p = CtxPerson; CloseContext(false);
            if (!p) return;
            Note($"person action {action} on {(p.Nickname ?? p.name)}");
            if (action == "LEAVE") { Changed?.Invoke(); return; }
            if (action == "ARREST" && p.Mood == PersonMood.Calm && !(p.Ringleader && p.Spotted))
            { Radio("Bronze", "He's done nothing. We don't nick supporters for walking."); return; }
            var team = Selected && Selected.Available > 0 ? Selected :
                NearestFreeTeam(p.Position, t => action == "TALK" ? t.Unit == UnitType.Foot : t.Unit != UnitType.Mounted);
            if (!team) { Toast("NO TEAM FREE"); return; }
            if (action == "TALK" && team.Unit != UnitType.Foot)
            { Toast(team.Unit == UnitType.Dog ? "DOGS CANNOT TALK" : team.Unit == UnitType.Mounted ? "MOUNTED CANNOT TALK" : $"{team.CallSign.ToUpperInvariant()} · RIOT KIT IS NOT CALMING"); if (team.Unit != UnitType.Riot) return; }
            orderFrame = Time.frameCount;
            if (action == "TALK") StartCoroutine(PoliceActions.Talk(this, team, p));
            else StartCoroutine(PoliceActions.Arrest(this, team, p, false));
            ShowOrder(team, p.Position);
            Changed?.Invoke();
        }

        public void TapGroup(CrowdGroup g)
        {
            if (Selected && PendingTask != TeamTask.Standby) { TapGround(g.Centre, g, null); return; }
            if (PendingEscort == null) { Ctx = Context.Group; CtxGroup = g; CtxPerson = null; CtxMarker = null; Note("tap group " + g.Title); Changed?.Invoke(); }
            else TapGround(g.Centre, g, null);
        }

        /// <summary>The best team for a group task pulses and goes on a tap: riot for SEPARATE, foot for ESCORT,
        /// mounted or riot for INTERVENE.</summary>
        public PoliceTeam BestFor(CrowdGroup g, TeamTask task)
        {
            Func<PoliceTeam, bool> f = task == TeamTask.Separate ? t => t.Unit == UnitType.Riot :
                task == TeamTask.Escort ? t => t.Unit == UnitType.Foot : (Func<PoliceTeam, bool>)(t => t.Unit == UnitType.Mounted || t.Unit == UnitType.Riot);
            return (Selected && Selected.Available > 0 ? Selected : null) ?? NearestFreeTeam(g.Centre, f) ?? NearestFreeTeam(g.Centre, t => task != TeamTask.Escort || t.Unit != UnitType.Riot);
        }

        public void GroupAction(TeamTask task)
        {
            var g = CtxGroup; CloseContext(false);
            if (!g) return;
            var team = BestFor(g, task);
            if (!team) { Toast("NO TEAM FREE"); return; }
            Note($"group action {task} on {g.Title} -> {team.CallSign}");
            if (task == TeamTask.Separate) HoldGroup(team, g);
            else if (task == TeamTask.Escort)
            {
                if (EscortDestination.TryGetValue(g, out var dest)) Issue(team, TeamTask.Escort, dest, g, null);
                else { PendingEscort = g; Selected = team; team.Select(true); PendingTask = TeamTask.Escort; Toast("TAP WHERE THEY MUST GO"); }
            }
            else Issue(team, TeamTask.Intervene, g.Centre, g, null);
            Changed?.Invoke();
        }

        /// <summary>A barrier line in front of this group.</summary>
        public void HoldGroup(PoliceTeam team, CrowdGroup g)
        {
            if (!team || !g) return;
            {   // the line goes on the street between this group and the nearest rival group (or ahead on its route)
                var rival = Groups.Where(x => x && x != g && x.Hostile(g) && x.LiveCount > 0).OrderBy(x => (x.Centre - g.Centre).sqrMagnitude).FirstOrDefault();
                Vector3 at;
                if (rival && Vector3.Distance(rival.Centre, g.Centre) < 90f) at = Vector3.Lerp(g.Centre, rival.Centre, .4f);
                else if (g.Moving && g.RouteIndex < g.Route.Count) at = g.Centre + (g.Route[g.RouteIndex] - g.Centre).normalized * Mathf.Min(14f, Vector3.Distance(g.Centre, g.Route[g.RouteIndex]));
                else at = g.Centre + (team.Centre - g.Centre).normalized * 8f;
                Issue(team, TeamTask.Separate, at, g, null);
            }
        }
        /// <summary>Scenario-known destinations for ESCORT (the away fans to the East Gate...).</summary>
        public readonly Dictionary<CrowdGroup, Vector3> EscortDestination = new Dictionary<CrowdGroup, Vector3>();

        /// <summary>22 Dec: the team that most needs backup: busy or hurt teams and teams on INTERVENE / SEPARATE / ESCORT, nearest first (null if none).</summary>
        public PoliceTeam SupportTarget(PoliceTeam me)
        {
            return Teams.Where(x => x && x != me && x.Strength > 0 && (x.Task == TeamTask.Intervene || x.Task == TeamTask.Separate || x.Task == TeamTask.Escort || x.Available < x.Strength))
                        .OrderBy(x => (x.Centre - me.Centre).sqrMagnitude).FirstOrDefault();
        }

        public CrowdPerson NearestPerson(Vector3 p, float within)
        {
            CrowdPerson best = null; float bd = within * within;
            foreach (var g in Groups) { if (!g) continue; foreach (var m in g.Members) { if (!m || !m.Arrestable) continue; float d = (m.Position - p).sqrMagnitude; if (d < bd) { bd = d; best = m; } } }
            return best;
        }

        // 22 Dec: matchday card (client ref 3: crests, score, half, clock). The score is display only (seeded goal minutes); it does not change play.
        public string HomeClub, AwayClub; public float KickOffMinute = -1f;
        readonly List<(float minute, bool home)> goals = new List<(float, bool)>();
        public void SetMatch(string home, string away, float kickOff)
        {
            HomeClub = home; AwayClub = away; KickOffMinute = kickOff; goals.Clear();
            int n = SimRandom.Range(1, 5);
            for (int i = 0; i < n; i++) { float m = SimRandom.Range(4, 41) + (SimRandom.Value < .5f ? 0 : 60); goals.Add((kickOff + m, SimRandom.Value < .55f)); }
        }
        /// <summary>Null when this operation is not a match. Phases from kick-off: 1ST HALF 0-45, HALF TIME 45-60, 2ND HALF 60-105, FULL TIME.</summary>
        public string MatchCard
        {
            get
            {
                if (KickOffMinute < 0f) return null;
                float m = Minute - KickOffMinute;
                string half = m < 0 ? "PRE-MATCH" : m < 45 ? "1ST HALF" : m < 60 ? "HALF TIME" : m < 105 ? "2ND HALF" : "FULL TIME";
                int clock = m < 0 ? 0 : m < 45 ? Mathf.FloorToInt(m) : m < 60 ? 45 : m < 105 ? Mathf.FloorToInt(m) - 15 : 90;
                int h = goals.Count(g => g.home && g.minute <= Minute), a = goals.Count(g => !g.home && g.minute <= Minute);
                return $"{HomeClub} {h}-{a} {AwayClub} · {half}" + (m >= 0 && m < 105 && !(m >= 45 && m < 60) ? $" {clock}:00" : "");
            }
        }

        /// <summary>23 Dec, BLOCK (client refs 3 and 4): a free van drives to the point and parks across the street (long axis across the approach of the nearest hostile group).
        /// While parked it carves the NavMesh (fans route around it) and separates groups like a barrier line. The team guards it; any other order from the team lifts the block.</summary>
        public bool BlockWithVan(PoliceTeam t, Vector3 point, CrowdGroup threat)
        {
            if (CannotDo(t, TeamTask.Guard) != null || !NavMesh.SamplePosition(point, out var hit, 8f, NavMesh.AllAreas)) return false;
            PoliceVanUnit v = (t.Van && !t.Van.Gone && !t.Van.Driving && t.Van.Count == 0 && !t.Van.BlockActive) ? t.Van : null;
            if (!v) v = Vans.Where(x => x && !x.Gone && !x.Driving && x.Count == 0 && x.Escorts == 0 && !x.BlockActive).OrderBy(x => (x.transform.position - hit.position).sqrMagnitude).FirstOrDefault();
            if (!v) return false;
            if (t.BlockVan) { t.BlockVan.SetBlock(false); t.BlockVan = null; }
            var rival = threat ?? Groups.Where(g => g && g.LiveCount > 0 && !g.Dispersed && (g.Side != GroupSide.Home || g.Anger > .3f)).OrderBy(g => (g.Centre - hit.position).sqrMagnitude).FirstOrDefault();
            var dir = rival ? rival.Centre - hit.position : hit.position - t.Centre; dir.y = 0;
            if (dir.sqrMagnitude < .01f) dir = Vector3.forward;
            for (int i = 1; i <= 4 && v.Taken(hit.position); i++) if (NavMesh.SamplePosition(point + Vector3.Cross(Vector3.up, dir.normalized) * ((i % 2 == 0 ? -1 : 1) * 6.5f * ((i + 1) / 2)), out var free, 3f, NavMesh.AllAreas) && !v.Taken(free.position)) { hit = free; break; }   // beside the van that is there already
            Issue(t, TeamTask.Guard, hit.position + dir.normalized * -3f, null, null);   // the team holds just behind the van
            t.BlockVan = v;
            StartCoroutine(BlockRoutine(v, hit.position, dir.normalized, t));
            Feed($"{t.CallSign}: {v.Name} going across the street", "icon_block", hit.position);
            return true;
        }

        IEnumerator BlockRoutine(PoliceVanUnit v, Vector3 pos, Vector3 approach, PoliceTeam t)
        {
            v.SetBlock(false);
            yield return v.DriveTo(pos, true);
            if (!v || v.Gone || t.BlockVan != v) yield break;   // the team was re-ordered while the van drove
            v.transform.rotation = Quaternion.LookRotation(Vector3.Cross(Vector3.up, approach).normalized);   // nose across the approach
            v.Lights(true); v.SetBlock(true);
            Note($"block {v.Name} at {pos.x:0},{pos.z:0}");
            Feed($"{t.CallSign}: {v.Name} across the street, lights on", "icon_block", pos);   // 23 Dec: the block is confirmed in the feed
        }

        public void TapMarker(Marker m) { Ctx = Context.Marker; CtxMarker = m; CtxPerson = null; CtxGroup = null; Note("tap marker " + m.Text); Changed?.Invoke(); }

        public void MarkerSend()
        {
            var m = CtxMarker; CloseContext(false);
            if (m == null) return;
            var team = (Selected && Selected.Available > 0 ? Selected : null) ?? m.Suggest?.Invoke() ?? NearestFreeTeam(m.Position, t => t.Unit != UnitType.Mounted);
            if (!team) { Toast("NO TEAM FREE"); return; }
            orderFrame = Time.frameCount; m.Sent = team; m.SentAt = Time.time;
            sentTeam = team; sentCall = m; sentFrom = Time.unscaledTime; sentEnd = -1f; sentOrder = orderFrame;   // the camera goes with the officers
            if (m.Send != null) m.Send(team); else Issue(team, TeamTask.Intervene, m.Position, null, null);
            ShowOrder(team, m.Position);
            Toast($"{team.CallSign.ToUpperInvariant()} · SENT");
            Note($"send {team.CallSign} to {m.Text}");
        }

        public void TapGround(Vector3 point, CrowdGroup group = null, CrowdPerson person = null)
        {
            if (Selected && PendingTask != TeamTask.Standby)
            {
                var t = Selected; var task = PendingTask;
                PendingTask = TeamTask.Standby; orderFrame = Time.frameCount;
                if (task == TeamTask.Arrest) { var tp = person ?? NearestPerson(point, 8f); if (tp && tp.Arrestable) { Note("arrest armed on " + (tp.Nickname ?? tp.name)); StartCoroutine(PoliceActions.Arrest(this, t, tp, false)); Toast($"{t.CallSign.ToUpperInvariant()} · ARREST"); Changed?.Invoke(); } else Toast("TAP A PERSON TO ARREST"); return; }
                if (task == TeamTask.Disperse && !group && person) group = person.Group;
                if (task == TeamTask.Escort && PendingEscort) { var g = PendingEscort; PendingEscort = null; Issue(t, TeamTask.Escort, point, g, null); }
                else if (task == TeamTask.Escort && group) { Issue(t, TeamTask.Escort, EscortDestination.TryGetValue(group, out var d) ? d : t.Home, group, null); }
                else if (task == TeamTask.Intervene && person) Issue(t, task, point, null, person);
                else Issue(t, task, point, group, null);
                return;
            }
            CloseContext();
            if (Selected) Deselect();
        }

        public void CloseContext(bool notify = true)
        {
            Ctx = Context.None; CtxPerson = null; CtxGroup = null; CtxMarker = null;
            if (notify) Changed?.Invoke();
        }

        public void ToggleFollow(PoliceTeam t = null)
        {
            t = t ? t : Selected;
            Following = !Following && t; FollowTeam = Following ? t : null;
            Note("follow " + (Following ? t.CallSign : "off"));
            Changed?.Invoke();
        }
        public void StopFollow() { sentTeam = null; sentCall = null; chaseCop = null; chaseMan = null; if (Following) { Following = false; FollowTeam = null; Changed?.Invoke(); } }

        // 25 Dec developer: "the camera stood on one officer while two others ran after him". The camera goes with the arrest the player ordered:
        // the running officer and his man stay in the picture until the cuffs are on. A drag of the map gives the camera back at once.
        // the same for SEND: the team runs to the call in view, then the team and the people of the call stay together in the picture
        PoliceTeam sentTeam; Marker sentCall; float sentFrom, sentEnd = -1f; int sentOrder;
        /// <summary>Where the camera goes with the team that was sent (null = nobody on the way).</summary>
        public Vector3? SentPoint
        {
            get
            {
                if (!sentTeam || sentCall == null || sentTeam.Available == 0) return null;
                Vector3 t = SentLead, c = sentCall.Position;
                return Vector3.Distance(t, c) < 24f ? (t + c) * .5f : t + (c - t).normalized * 8f;
            }
        }
        /// <summary>The officer of the sent team nearest to the call (TALK and ARREST send one or two men, the rest stay).</summary>
        Vector3 SentLead { get { Vector3 c = sentCall.Position, best = sentTeam.Centre; float d = float.MaxValue; foreach (var o in sentTeam.Officers) if (o) { float x = (o.transform.position - c).sqrMagnitude; if (x < d) { d = x; best = o.transform.position; } } return best; } }
        public PoliceTeam SentTeam => sentTeam;
        PoliceTeam chaseTeam; PoliceBody chaseCop; CrowdPerson chaseMan; int orderFrame = -1, chaseOrder; float chaseEnd = -1f, chaseFrom;
        /// <summary>Called by the arrest when its officers are chosen; only an arrest the player ordered (same frame) or one of the followed team takes the camera.</summary>
        public void WatchArrest(PoliceTeam team, PoliceBody cop, CrowdPerson man)
        {
            if (Time.frameCount != orderFrame && !(sentTeam && sentTeam == team) && !(Following && FollowTeam == team)) return;
            chaseTeam = team; chaseCop = cop; chaseMan = man; chaseEnd = -1f; chaseFrom = Time.unscaledTime; chaseOrder = orderFrame;
        }
        /// <summary>The middle of the running arrest (null = none): the tutorial camera and FOLLOW use the same point.</summary>
        public Vector3? ChasePoint
        {
            get
            {
                if (!chaseCop || !chaseMan) return null;
                Vector3 c = chaseCop.transform.position, m = chaseMan.Position;
                if (chaseMan.Current >= CrowdPerson.State.Cuffed) return WithVan(m);   // on the way to the van: the man, then the man and the van
                return Vector3.Distance(c, m) < 26f ? (c + m) * .5f : c + (m - c).normalized * 8f;   // far apart: with the officer, looking the way he runs
            }
        }
        /// <summary>25 Dec: once the van is close, the picture holds the man and the van together, so the open doors are seen.</summary>
        public Vector3 WithVan(Vector3 man)
        {
            PoliceVanUnit van = null; float best = 16f;
            foreach (var v in Vans) { if (!v || v.Gone) continue; float d = Vector3.Distance(v.transform.position, man); if (d < best) { best = d; van = v; } }
            return van ? Vector3.Lerp(man, van.transform.position, .5f) : man;
        }
        void FollowCamera()
        {
            var rig = CityCameraRig.Instance; if (!rig || HooliganManager.UIKit.Wp15.Wp15Ftue.Locked) return;   // a locked lesson has its own camera
            // the whole arrest: the chase, the cuffs, the walk, the van's doors; two seconds later the camera goes back to the officers. A drag of the map, a new order or another team ends it at once
            if (chaseMan && (rig.HandAt > chaseFrom || orderFrame != chaseOrder || Selected && Selected != chaseTeam || Time.unscaledTime - chaseFrom > 150f)) { chaseMan = null; chaseCop = null; }
            if (chaseMan && chaseMan.Current >= CrowdPerson.State.InVan)
            {
                if (chaseEnd < 0f) chaseEnd = Time.unscaledTime;
                float since = Time.unscaledTime - chaseEnd;
                if (since < 2f) return;
                if (since < 4.5f && chaseTeam) { rig.FollowTo(chaseTeam.Eye); return; }
                chaseMan = null; chaseCop = null;
            }
            var chase = ChasePoint;
            if (chase.HasValue && PendingTask == TeamTask.Standby && !(Following && FollowTeam && FollowTeam != chaseTeam))
            {
                if (rig.TargetDistance > 34f) rig.SetDistance(30f);
                rig.FollowTo(chase.Value); return;
            }
            if (sentTeam && sentCall != null)
            {
                if (rig.HandAt > sentFrom || orderFrame != sentOrder || Selected && Selected != sentTeam || PendingTask != TeamTask.Standby || Time.unscaledTime - sentFrom > 60f || chaseMan) { sentTeam = null; sentCall = null; }
                else
                {
                    if (sentEnd < 0f && (sentCall.Done || Vector3.Distance(SentLead, sentCall.Position) < 9f)) sentEnd = Time.unscaledTime;
                    var go = SentPoint; if (go.HasValue) { if (rig.TargetDistance > 34f) rig.SetDistance(30f); rig.FollowTo(sentCall.Done ? SentLead : go.Value); }
                    if (sentEnd > 0f && Time.unscaledTime - sentEnd > 5f) { sentTeam = null; sentCall = null; }
                    return;
                }
            }
            if (Following && FollowTeam) rig.FollowTo(FollowTeam.Eye);   // was FocusOn every frame: that restarts the glide each time, so the camera stood still
        }
    }
}
