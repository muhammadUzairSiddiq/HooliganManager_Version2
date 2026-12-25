using System;
using System.Linq;
using HooliganManager.NewCity.Police;
using UnityEngine;

namespace HooliganManager.UIKit.Wp15
{
    /// <summary>
    /// Police lessons step by step (25 Dec developer: "Police has no tutorial, the first time user is lost"). The same guide as Home: one hand, one line,
    /// only the shown thing reacts, the camera goes with the officers. Each lesson teaches one order: pick the team, tap the order, tap the place, watch it happen.
    /// The lesson itself (<see cref="PoliceLessons"/>) decides when it is passed; the guide only leads there, so Skip never breaks a lesson.
    /// </summary>
    public static class Wp15PoliceLevels
    {
        public static string IdOf(int level) => "plevel" + level;
        /// <summary>Playtests that give the orders by code switch the guide off.</summary>
        public static bool Off;

        static PoliceOperation op; static PoliceTeam team;
        static PoliceScenarios.LessonStage Stage => PoliceScenarios.Stage;

        public static void Attach(PoliceOperation operation)
        {
            if (Off || !operation || operation.MissionNo < PoliceLessons.First || operation.MissionNo > PoliceLessons.LaterLast) return;
            int level = operation.MissionNo - PoliceLessons.First + 1; op = operation; team = op.Teams.FirstOrDefault(t => t);
            if (!team) return;
            Wp15Ftue.ResetStep(IdOf(level)); if (PoliceLessons.Replaying) Wp15Ftue.ResetProgress(IdOf(level));
            var mine = op; var line = PoliceScenarios.StoryFor(level);
            op.HoldReactions = true;   // nobody acts before the player does
            var cfg = new Wp15Ftue.Config
            {
                Id = IdOf(level), Accent = Wp15Accent.Police, Light = true, SkipAll = SkipAll,
                Speaker = line.speaker, Role = line.role, Portrait = line.portrait, KeyArt = "Wp15/KeyArt/police",
                Story = level > 1 ? null : new[] { new Wp15StoryCard("Level 1 \u00B7 First day", "You are the police commander. You order teams, your officers do the rest."), new Wp15StoryCard("Level 1 \u00B7 First day", line.intro) },
                Alive = () => mine && !mine.Finished,
                Finished = done => { if (mine) mine.HoldReactions = false; },
            };
            Build(level, cfg);
            if (cfg.Steps.Count > 0) Wp15Ftue.Run(cfg).name = "WP15 FTUE " + cfg.Id;
        }

        /// <summary>"Skip tutorial": all seven lessons at once; the campaign starts with every order open.</summary>
        static void SkipAll()
        {
            var c = op ? op.Career : null; if (c == null) return;
            if (PoliceLessons.Replaying || op.MissionNo > PoliceLessons.Last) return;   // the later levels: only this guide goes, a practice replay is simply over
            PoliceLessons.UnlockAll(c); c.tutorialDone = true; PoliceSave.Save(c);
            PlayerProgression.SetLevel(PlayerProgression.Mode.Police, PlayerProgression.LevelCount(PlayerProgression.Mode.Police) + 1); Wp15HudGate.Reapply();
            PoliceMode.RunMission(Mathf.Clamp(c.mission, 1, PoliceCampaign.All.Length));
        }

        static void Build(int level, Wp15Ftue.Config cfg)
        {
            var s = Stage; if (s == null && level != 7) return;
            switch (level)
            {
                case 1:
                    Order(cfg, TeamTask.Move, "Move", "Now tap the street by Mr Patel", () => s.At, () => op.TapGround(s.At));
                    cfg.Steps.Add(Watch("On the way", "They walk over to Mr Patel.", () => Near(s.At, 7f), "Your team is there. That calms a street."));
                    break;
                case 2:
                    cfg.Steps.Add(Look("The call", "Two men argue at the Crown.", () => s.A ? s.A.Centre : s.At));
                    Order(cfg, TeamTask.Intervene, "Intervene", "Now tap the two men", () => s.A ? s.A.Centre : s.At, () => op.TapGround(s.A ? s.A.Centre : s.At, s.A));
                    cfg.Steps.Add(Watch("Talk first", "Your officers talk them down.", () => op.Calms > 0 || !s.A || s.A.Anger < .2f, "Calm again. No arrest needed."));
                    break;
                case 3:
                    cfg.Steps.Add(Look("The call", "That man robbed the shop.", () => s.Man ? s.Man.Position : s.At));
                    Order(cfg, TeamTask.Arrest, "Arrest", "Now tap the thief", () => s.Man ? s.Man.Position + Vector3.up : s.At, () => { if (s.Man) op.TapGround(s.Man.Position, s.Man.Group, s.Man); });
                    cfg.Steps.Add(Watch("The chase", "He runs! Your officers go after him.", () => op.Arrests > 0, "Cuffed. Now to the van.", () => op.ChasePoint ?? (s.Man ? s.Man.Position : (Vector3?)null), 60f));
                    cfg.Steps.Add(Watch("To the van", "They walk him to the van.", () => !s.Man || s.Man.Current >= CrowdPerson.State.InVan || op.Booked > 0, "He is in the van. Clean arrest.", () => s.Man ? op.WithVan(s.Man.Position) : (Vector3?)null, 60f));
                    { float left = 0f; cfg.Steps.Add(new Wp15FtueStep { Goal = "Job done", Instruction = "The van takes him to the station. Your officers stay on the street.", Zoom = 27f, Enter = () => left = Time.unscaledTime,
                        Follow = () => Time.unscaledTime - left > 3f && team ? team.Eye : (Vector3?)null, Done = () => Time.unscaledTime - left > 6.5f, Result = "The street is calm again." }); }
                    break;
                case 4:
                    cfg.Steps.Add(Look("The call", "Two groups are squaring up.", () => Middle(s)));
                    Order(cfg, TeamTask.Separate, "Separate", "Now tap between the groups", () => Middle(s), () => op.TapGround(Middle(s)), null, null, 36f);
                    cfg.Steps.Add(Watch("Hold the line", "They form a line between them.", () => op.LessonPassed, "The line holds. Nobody got through.", () => Near(Middle(s), 14f) ? Middle(s) : (Vector3?)team.Eye, 60f));
                    break;
                case 5:
                    Order(cfg, TeamTask.Patrol, "Patrol", "Now tap the street", () => s.At, () => op.TapGround(s.At));
                    cfg.Steps.Add(Watch("On patrol", "Your team walks the street.", () => s.A, "Lads gather at the Crown.", null, 60f));
                    Order(cfg, TeamTask.Guard, "Guard", "Now tap the Crown", () => s.A ? s.A.Centre : s.At, () => op.TapGround(s.A ? s.A.Centre : s.At));
                    cfg.Steps.Add(Watch("On guard", "They stand guard at the Crown.", () => op.LessonPassed, "Nobody starts trouble in front of you."));
                    break;
                case 6:
                    cfg.Steps.Add(Look("Matchday", "This group blocks the way to the fan zone.", () => s.A ? s.A.Centre : s.At));
                    Order(cfg, TeamTask.Disperse, "Disperse", "Now tap the group", () => s.A ? s.A.Centre : s.At, () => op.TapGround(s.A ? s.A.Centre : s.At, s.A));
                    float moved = -1f; bool Moved() { if (moved < 0f && (!s.A || s.A.Dispersed || s.A.LiveCount == 0)) moved = Time.unscaledTime; return moved >= 0f; }
                    cfg.Steps.Add(Watch("Clear the way", "Your officers move them on.", () => Moved() && Time.unscaledTime - moved > 3f, "The way is free.", () => Moved() && s.A ? Vector3.Lerp(s.A.Centre, team.Eye, .5f) : (Vector3?)team.Eye, 60f));
                    break;
                case 8:
                {   // BLOCK two gates, DISPERSE through the third
                    PoliceTeam one = Free(0), two = Free(1), three = Free(2); bool Gone(CrowdGroup g) => !g || g.Dispersed || g.LiveCount == 0;
                    cfg.Steps.Add(Look("The call", "A fight in the yard. It has three gates.", () => s.At));
                    Order(cfg, TeamTask.Block, "Block", "Now tap the first gate", () => s.Places[0], () => op.TapGround(s.Places[0]), one);
                    Order(cfg, TeamTask.Block, "Block", "Now tap the second gate", () => s.Places[1], () => op.TapGround(s.Places[1]), two);
                    cfg.Steps.Add(Watch("Two gates shut", "Your teams close both gates.", () => At(one, s.Places[0]) && At(two, s.Places[1]), "Only one way out is left.", () => two ? two.Eye : s.At, 60f));
                    Order(cfg, TeamTask.Disperse, "Disperse", "Now tap the first group", () => s.A ? s.A.Centre : s.At, () => op.TapGround(s.A ? s.A.Centre : s.At, s.A), three, () => Gone(s.A));
                    cfg.Steps.Add(Watch("Clear the yard", "Your officers push them out.", () => Gone(s.A), "One group is gone.", () => three ? three.Eye : s.At, 60f));
                    Order(cfg, TeamTask.Disperse, "Disperse", "Now tap the other group", () => s.B ? s.B.Centre : s.At, () => op.TapGround(s.B ? s.B.Centre : s.At, s.B), three, () => Gone(s.B));
                    cfg.Steps.Add(Watch("Clear the yard", "Now the second group.", () => Gone(s.B), "The yard is empty.", () => three ? three.Eye : s.At, 60f));
                    break;
                }
                case 9:
                {   // ESCORT the away fans, the mounted unit holds the cross
                    PoliceTeam walk = Free(0), horse = op.Teams.FirstOrDefault(t => t && t.Unit == UnitType.Mounted);
                    PoliceTeam clear = Free(1); bool LadsGone() => !s.B || s.B.Dispersed || s.B.LiveCount == 0;
                    cfg.Steps.Add(Look("The call", "Away fans in the church square. Walk them out.", () => s.A ? s.A.Centre : s.At));
                    cfg.Steps.Add(Look("In the way", "Local lads wait for them. Move the lads first.", () => s.B ? s.B.Centre : s.At));
                    Order(cfg, TeamTask.Disperse, "Disperse", "Now tap the local lads", () => s.B ? s.B.Centre : s.At, () => op.TapGround(s.B ? s.B.Centre : s.At, s.B), clear, LadsGone);
                    cfg.Steps.Add(Watch("Clear the way", "Your officers move them on.", LadsGone, "The way is free.", () => clear ? clear.Eye : s.At, 60f));
                    if (horse) Order(cfg, TeamTask.Guard, "Guard", "Now tap the market cross", () => s.Places[0], () => op.TapGround(s.Places[0]), horse);
                    Order(cfg, TeamTask.Escort, "Escort", "Now tap the away fans", () => s.A ? s.A.Centre : s.At, () => op.TapGround(s.A ? s.A.Centre : s.At, s.A), walk);
                    cfg.Steps.Add(Watch("Out of town", "Your team walks them to the station road.", () => s.Delivered != null && s.Delivered(), "They are out. No clash.", () => s.A && s.A.LiveCount > 0 ? s.A.Centre : (Vector3?)null, 150f));
                    break;
                }
                case 10:
                {   // two lines, then both ringleaders
                    PoliceTeam one = Free(0), two = Free(1), three = Free(2);
                    CrowdPerson a = s.A ? s.A.Ringleader : null, b = s.B ? s.B.Ringleader : null; bool Taken(CrowdPerson p) => !p || p.Current >= CrowdPerson.State.Held;
                    cfg.Steps.Add(Look("The call", "Two firms on the promenade.", () => s.At));
                    Order(cfg, TeamTask.Separate, "Separate", "Now tap in front of the first firm", () => s.Places[0], () => op.TapGround(s.Places[0]), one);
                    Order(cfg, TeamTask.Separate, "Separate", "Now tap in front of the other firm", () => s.Places[1], () => op.TapGround(s.Places[1]), two);
                    cfg.Steps.Add(Watch("Lock them in", "Two lines hold the firms apart.", () => PoliceOperation.Lines.Count(l => l && l.Formed) >= 2, "Nobody gets past.", () => two ? two.Eye : s.At, 60f));
                    foreach (var boss in new[] { a, b })
                    {
                        var p = boss; if (!p) continue;
                        Order(cfg, TeamTask.Arrest, "Arrest", "Now tap their leader", () => p ? p.Position + Vector3.up : s.At, () => { if (p) op.TapGround(p.Position, p.Group, p); }, three, () => Taken(p));
                        cfg.Steps.Add(Watch("Take him", "Your officers go in for him.", () => !p || p.Current >= CrowdPerson.State.InVan, "He is in the van.", () => p ? op.WithVan(p.Position) : (Vector3?)null, 90f));
                    }
                    break;
                }
                default:
                    cfg.Steps.Add(new Wp15FtueStep
                    {
                        Goal = "Your first big day", Instruction = "Read the plan, then tap DEPLOY", Zoom = 34f, Button = () => Wp15Ftue.FindButton("DEPLOY"),
                        CameraFocus = () => team ? team.Eye : (Vector3?)null, Done = () => op.Stage != PoliceOperation.Phase.Briefing,
                    });
                    // 25 Dec: the big day is guided too, call by call (it was "follow the arrow" and nine seconds later the player was alone)
                    Call(cfg, "COUNTER", "The march is calm. A second group is coming.", "Block their way", "Your riot team puts a line in front of them.", "They stop at the line.");
                    Call(cfg, "BOTTLE", "Watch the groups. Trouble starts with one man.", "He threw a bottle", "Two officers go and arrest him.", "Good call.");
                    Call(cfg, "RINGLEADER", "Somebody is winding them up.", "The ringleader", "Take him and the rest go home.", "Without him they calm down.");
                    float from = -1f;
                    cfg.Steps.Add(new Wp15FtueStep
                    {
                        Goal = "You are in command", Instruction = "A red pin is a call. Tap it, tap SEND.", Free = true,
                        Enter = () => { from = Time.unscaledTime; op.HoldReactions = false; }, Done = () => Time.unscaledTime - from > 9f, Result = "Every order is open now.",
                    });
                    break;
            }
        }

        /// <summary>One call of a big mission: wait for its red pin, tap the pin, tap SEND, watch.</summary>
        static void Call(Wp15Ftue.Config cfg, string marker, string waiting, string goal, string going, string result)
        {
            PoliceOperation.Marker m = null; bool gone = false; float from = 0f;
            bool Over() => gone || m != null && (m.Done || m.Sent);
            cfg.Steps.Add(new Wp15FtueStep
            {
                Goal = "Watch", Instruction = waiting, Zoom = 36f, Enter = () => from = Time.unscaledTime, Follow = () => PoliceOperation.Groups.Where(g => g && g.LiveCount > 0).Select(g => (Vector3?)g.Centre).FirstOrDefault(),
                Done = () => { m = op.Markers.FirstOrDefault(x => x.Text == marker && !x.Done); if (m == null && Time.unscaledTime - from > 60f) gone = true; return m != null || gone; },
            });
            cfg.Steps.Add(new Wp15FtueStep
            {
                Goal = goal, Instruction = "Tap the red pin", Zoom = 27f, WorldSize = 230f, Enter = () => { if (op.Selected) op.Deselect(); }, WorldTarget = () => m != null && !Over() && op.Ctx != PoliceOperation.Context.Marker ? m.Position + Vector3.up : (Vector3?)null,
                WorldTap = () => { if (m != null) op.TapMarker(m); }, Done = () => Over() || op.Ctx == PoliceOperation.Context.Marker,
            });
            cfg.Steps.Add(new Wp15FtueStep
            {
                Goal = goal, Instruction = "Tap SEND", Zoom = 27f, CameraFocus = () => m != null ? m.Position : (Vector3?)null, Enter = () => { if (!Over() && op.Ctx != PoliceOperation.Context.Marker) op.TapMarker(m); },
                Button = () => Wp15Ftue.FindButton("Btn_Context0"), Done = Over,
            });
            cfg.Steps.Add(Watch(goal, going, () => gone || m == null || m.Done, result, () => op.ChasePoint ?? (m != null && m.Sent ? m.Sent.Eye : m != null && !m.Done ? m.Position : (Vector3?)null), 24f));
        }

        static Vector3 Middle(PoliceScenarios.LessonStage s) => s.A && s.B ? (s.A.Centre + s.B.Centre) * .5f : s.At;
        /// <summary>The n-th foot team (Alpha, Bravo, Charlie), or the last one there is.</summary>
        static PoliceTeam Free(int n) { var foot = op.Teams.Where(t => t && t.Unit != UnitType.Mounted && t.Officers.Count > 1).OrderBy(t => t.Letter).ToList(); return foot.Count > 0 ? foot[Mathf.Min(n, foot.Count - 1)] : team; }
        static bool At(PoliceTeam t, Vector3 place) => !t || Vector3.Distance(t.Eye, place) < 11f;
        static bool Near(Vector3 at, float radius) => team && op.Teams.Any(t => t && t.Available > 0 && Vector3.Distance(t.Eye, at) < radius);

        /// <summary>The camera shows what the call is about before the first tap.</summary>
        static Wp15FtueStep Look(string goal, string line, Func<Vector3> at)
        {
            float from = 0f;
            return new Wp15FtueStep { Goal = goal, Instruction = line, Zoom = 25f, Enter = () => from = Time.unscaledTime, CameraFocus = () => at(), Follow = () => at(), Done = () => Time.unscaledTime - from > 2.6f };
        }

        /// <summary>One order in three taps, each its own step: the team, the order button, the place.</summary>
        static void Order(Wp15Ftue.Config cfg, TeamTask task, string name, string tap, Func<Vector3> at, Action act, PoliceTeam who = null, Func<bool> over = null, float zoom = 27f)
        {
            var team = who ? who : Wp15PoliceLevels.team; bool Over() => over != null && over();   // nothing left to order: the step closes itself
            string button = task.ToString().ToUpperInvariant(); bool sent = false;
            RectTransform Team() => Wp15Ftue.FindButton("Team" + team.Letter);
            cfg.Steps.Add(new Wp15FtueStep
            {
                Goal = "Pick your team", Instruction = "Tap Team " + team.Letter, Zoom = 25f, Enter = () => { sent = false; if (op.Selected) op.Deselect(); },
                Button = Team, CameraFocus = () => team ? team.Eye : (Vector3?)null, Done = () => op.Selected == team || Over(),
            });
            cfg.Steps.Add(new Wp15FtueStep
            {
                Goal = name, Zoom = 25f, Say = () => op.Selected == team ? "Tap " + button : "Tap Team " + team.Letter,
                Button = () => op.Selected == team ? Wp15Ftue.FindButton(button) : Team(), CameraFocus = () => team ? team.Eye : (Vector3?)null, Done = () => op.Selected == team && op.PendingTask == task || Over(),
            });
            cfg.Steps.Add(new Wp15FtueStep
            {
                Goal = name, Instruction = tap, Zoom = zoom, WorldSize = 230f, WorldTarget = () => sent ? (Vector3?)null : at(),
                WorldTap = () => { if (op.Selected != team) op.SelectTeam(team); if (op.PendingTask != task) op.TaskButton(task); sent = true; act(); },
                Done = () => sent || Over(),
            });
        }

        /// <summary>The officers do it, the camera goes with them. Moves on by itself after <paramref name="most"/> seconds, so nobody is ever stuck.</summary>
        static Wp15FtueStep Watch(string goal, string line, Func<bool> done, string result, Func<Vector3?> follow = null, float most = 45f)
        {
            float from = 0f;
            return new Wp15FtueStep { Goal = goal, Instruction = line, Result = result, Zoom = 27f, Enter = () => from = Time.unscaledTime, Follow = follow ?? (() => team ? team.Eye : (Vector3?)null), Done = () => done() || Time.unscaledTime - from > most };
        }
    }
}
