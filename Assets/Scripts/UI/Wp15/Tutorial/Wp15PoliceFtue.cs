using System.Collections.Generic;
using System.Linq;
using HooliganManager.NewCity.Police;
using UnityEngine;
using UnityEngine.AI;

namespace HooliganManager.UIKit.Wp15
{
    /// <summary>
    /// Police FTUE (WP15, 23 Dec), per the client's 09 Dec words: the player is the commander and orders TEAMS;
    /// officers act on their own. Commander Hale's 3-card intro, then 7 real steps inside Shift 1 (A1):
    /// teams, patrol, intervene, separate, arrest, van, end shift. Each step waits for the real result in
    /// PoliceOperation (selection, OnOrder, arrests, bookings, Finished). Reward: +1,000 budget + 20 Gems,
    /// badge "First Shift", unlocks Shift 2. Started from PoliceTutorial.Attach (patch) instead of the old card flow.
    /// </summary>
    public static class Wp15PoliceFtue
    {
        public const string Id = "police";
        const string OldReplayKey = "HM_PoliceTutorialReplay";
        /// <summary>Kill switch for QA: false = the old PoliceTutorial runs as before.</summary>
        public static bool Enabled = true;

        /// <summary>Settings › Replay tutorial (Police): same route as the old one (mission 1 on A1).</summary>
        public static void Replay() { Wp15Ftue.ResetProgress(Id); PoliceTutorial.ReplayNow(); }

        static Vector3? Walkable(Vector3 p) => NavMesh.SamplePosition(p, out var hit, 5f, NavMesh.AllAreas) ? hit.position : (Vector3?)null;

        /// <summary>A walkable street point 10-26 m from the team (8 directions per ring). The old single offset fell inside a building
        /// in some areas, so the Patrol step had no target and hung (ftue-police STUCK, 23 Dec).</summary>
        static Vector3? PatrolPoint(Vector3 c)
        {
            var first = Walkable(c + new Vector3(-16, 0, 12)); if (first.HasValue && (first.Value - c).sqrMagnitude > 64f) return first;
            for (float r = 12f; r <= 26f; r += 7f)
                for (int k = 0; k < 8; k++)
                {
                    float a = k * Mathf.PI * .25f; var p = Walkable(c + new Vector3(Mathf.Cos(a) * r, 0, Mathf.Sin(a) * r));
                    if (p.HasValue && (p.Value - c).sqrMagnitude > 64f) return p;
                }
            return null;
        }

        /// <summary>Starts the FTUE on this operation. Returns false when switched off (the caller then runs the old tutorial).</summary>
        public static bool TryStart(PoliceOperation op, Transform root)
        {
            if (!Enabled || !op) return false;
            if (PlayerPrefs.GetInt(OldReplayKey, 0) == 1) Wp15Ftue.ResetProgress(Id);   // a replay always starts at step 1

            op.HoldReactions = true;   // until the shift ends: every step finds the whole team free
            var orders = new List<TeamTask>();
            op.OnOrder += (t, task) => orders.Add(task);
            PoliceTeam teamA = null; CrowdGroup home = null, away = null; CrowdPerson offender = null;
            int arrests0 = 0, booked0 = 0; Vector3? patrolAt = null;   // cached once per arming (WorldTarget runs 4x per second)
            System.Func<PoliceTeam> A = () => teamA ? teamA : (teamA = op.Teams.FirstOrDefault(t => t));
            System.Func<Vector3?> between = () => home && away && home.Members.Count > 0 && away.Members.Count > 0 ? (home.Centre + away.Centre) * .5f : (Vector3?)null;

            var cfg = new Wp15Ftue.Config
            {
                Id = Id, Accent = Wp15Accent.Police,
                Speaker = "Commander Hale", Role = "Public order command", Portrait = "commander", KeyArt = "Wp15/KeyArt/police",
                Story = new[]
                {
                    new Wp15StoryCard("Shift 1 \u00B7 Harbourne Precinct", "Harbourne is a powder keg on matchdays. You run the command room now."),
                    new Wp15StoryCard("Shift 1 \u00B7 Command", "Two firms, one city. Your teams act on their own: you give the orders."),
                    new Wp15StoryCard("Shift 1 \u00B7 On the radio", "Your first shift starts now. I'll be on the radio."),
                },
                Alive = () => op,
                Badge = "First Shift", BadgeId = "first_shift",
                FinalUnlock = "police_shift2", FinalUnlockText = "Shift 2 and Matchday duty",
                RewardItems = new[] { new Wp15RewardItem("cur_cash", "+1,000"), Wp15RewardItem.Of(Currency.Gems, 20) },
                GrantRewards = () => { if (op && op.Career != null) op.Career.budget += 1000; EconomyService.Grant(Currency.Gems, 20, "ftue_police"); },
                Finished = completed =>
                {
                    if (op && op.Career != null) { op.Career.tutorialDone = true; PoliceSave.Save(op.Career); }
                    PlayerPrefs.DeleteKey(OldReplayKey); PlayerPrefs.Save();
                    if (!completed && op && !op.Finished) { }   // skipping never ends the shift: the player keeps playing it
                },
            };

            cfg.Steps.Add(new Wp15FtueStep
            {
                Goal = "Teams", Instruction = "Tap DEPLOY, then TEAM A", Zoom = 28f,
                Say = () => op.Stage == PoliceOperation.Phase.Briefing ? "Tap DEPLOY" : "Tap TEAM A",
                Line = "You don't steer officers one by one. You order teams. Deploy, then pick Team A.",
                Result = "Team A is yours. Officers follow the team's order on their own.", Unlock = "team_cards",
                // PoliceHud.cs:168 "Button DEPLOY" (briefing), PoliceScreenHud.cs:120 "TeamA".
                Button = () => Wp15Ftue.FindButton(op.Stage == PoliceOperation.Phase.Briefing ? "DEPLOY" : "TeamA"),
                CameraFocus = () => A() ? A().Centre : (Vector3?)null,
                Done = () => op.Stage != PoliceOperation.Phase.Briefing && op.Selected,   // the shift goes Live only on the first order (PoliceOperation.Issue), so Live is not required here
            });
            cfg.Steps.Add(new Wp15FtueStep
            {
                Goal = "Patrol", Instruction = "PATROL, then tap the street", Zoom = 28f,
                Say = () => !op.Selected ? "Tap TEAM A" : op.PendingTask == TeamTask.Patrol ? "Now tap the street" : "Tap PATROL",
                Line = "A visible patrol calms the street. Tap PATROL, then tap where they should walk.",
                Result = "They walk the beat until you change it. One arrow shows the objective.", Unlock = "patrol",
                Enter = () => orders.Clear(),
                // PoliceHud.cs:135 task bar: "Button " + TeamTask.ToString().ToUpper(). OnOrder is raised in PoliceOperation.Issue (:717).
                Button = () => !op.Selected ? Wp15Ftue.FindButton("TeamA") : op.PendingTask == TeamTask.Patrol ? null : Wp15Ftue.FindButton("PATROL"),
                WorldTarget = () => { if (op.PendingTask != TeamTask.Patrol || !A()) { patrolAt = null; return null; } if (!patrolAt.HasValue) patrolAt = PatrolPoint(A().Centre); return patrolAt; }, WorldSize = 200f,
                CameraFocus = () => A() ? A().Centre : (Vector3?)null,
                Done = () => orders.Contains(TeamTask.Patrol),
            });
            cfg.Steps.Add(new Wp15FtueStep
            {
                Goal = "Intervene", Instruction = "Tap the call, then send Team A", Zoom = 31f,
                Say = () => !op.Selected ? "Tap TEAM A" : op.PendingTask == TeamTask.Intervene ? "Now tap the two groups" : "Tap INTERVENE",
                Line = "Call coming in: two groups squaring up on the next street. Send Team A.",
                Result = "On scene. Now keep them apart before it kicks off.", Unlock = "event_feed",
                Enter = () =>
                {
                    orders.Clear();
                    var c = A() ? A().Centre : Vector3.zero;
                    var p1 = Walkable(c + new Vector3(18, 0, 20)) ?? c; var p2 = Walkable(c + new Vector3(26, 0, 26)) ?? c;
                    home = PoliceScenarios.SpawnGroup(op, root, "NORTH LADS", GroupSide.Firm, 4, p1, .35f, null, .12f);
                    away = PoliceScenarios.SpawnGroup(op, root, "EAST TOWN", GroupSide.Away, 4, p2, .35f, null, .12f);
                    op.Radio("Control", "Two groups facing off ahead of you, Alpha. Respond.");
                    op.Feed("CALL: groups facing off", "icon_alert", (p1 + p2) * .5f);
                },
                Button = () => !op.Selected ? Wp15Ftue.FindButton("TeamA") : op.PendingTask == TeamTask.Intervene ? null : Wp15Ftue.FindButton("INTERVENE"),   // armed: spotlight moves to the groups
                WorldTarget = between, WorldSize = 260f,
                Done = () => orders.Contains(TeamTask.Intervene) || orders.Contains(TeamTask.Move) || (A() && between().HasValue && (A().Centre - between().Value).sqrMagnitude < 12f * 12f),
            });
            cfg.Steps.Add(new Wp15FtueStep
            {
                Goal = "Separate the groups", Instruction = "SEPARATE, then tap between them", Zoom = 28f,
                Say = () => !op.Selected ? "Tap TEAM A" : op.PendingTask == TeamTask.Separate ? "Now tap between them" : "Tap SEPARATE",
                Line = "They're squaring up. Tap SEPARATE, then tap between them. Team A forms a line and holds them apart.",
                Result = "Line holds. Public order rises while nobody fights.", Unlock = "contain",
                Enter = () => orders.Clear(),
                Button = () => !op.Selected ? Wp15Ftue.FindButton("TeamA") : op.PendingTask == TeamTask.Separate ? null : Wp15Ftue.FindButton("SEPARATE"),   // PoliceHud.cs:135; BLOCK falls back to Separate (Issue :707)
                WorldTarget = between, CameraFocus = between, WorldSize = 260f,
                Done = () => orders.Contains(TeamTask.Separate) || orders.Contains(TeamTask.Block) || orders.Contains(TeamTask.Disperse),
            });
            cfg.Steps.Add(new Wp15FtueStep
            {
                Goal = "Arrest", Instruction = "ARREST, then tap the offender", Zoom = 25f,
                Say = () => offender && !offender.Arrestable ? "The team takes him down. Watch." : !op.Selected ? "Tap TEAM A" : op.PendingTask == TeamTask.Arrest ? "Now tap the offender" : "Tap ARREST",
                Follow = () => offender ? offender.Position : (Vector3?)null,
                Line = "One of them won't calm down. Tap ARREST, then tap him. Your team takes him down.",
                Result = "Cuffed. Only arrest who you must: heavy hands anger the crowd.", Unlock = "arrest",
                Enter = () => { arrests0 = op.Arrests; offender = PoliceScenarios.TutorialOffender(op, root); },
                Button = () => !offender || !offender.Arrestable ? null : !op.Selected ? Wp15Ftue.FindButton("TeamA") : op.PendingTask == TeamTask.Arrest ? null : Wp15Ftue.FindButton("ARREST"),   // PoliceHud.cs:135; without a team the offender marker itself arrests (PoliceScenarios.Shift.cs:232)
                WorldTarget = () => offender && offender.Arrestable ? offender.Position + Vector3.up : (Vector3?)null, WorldSize = 190f,
                Done = () => op.Arrests > arrests0 || (offender && offender.Current >= CrowdPerson.State.Cuffed),
            });
            cfg.Steps.Add(new Wp15FtueStep
            {
                Goal = "Van", Instruction = "Escort to the van \u00B7 SEND VAN", Zoom = 27f,
                Say = () => op.Vans.Any(v => v && v.Count > 0 && !v.Driving) ? "He is in. Tap SEND VAN" : "They walk him to the van. Watch.",
                PointAtPrimary = () => op.Vans.Any(v => v && v.Count > 0 && !v.Driving),
                Follow = () => offender ? offender.Position : (Vector3?)null,
                Line = "Walk him to the van, then send it. He's booked at the station.",
                Result = "Booked. Cells are limited: every arrest costs space.", Unlock = "vans",
                Enter = () => booked0 = op.Booked + op.Bailed,
                PrimaryLabel = "Send van",
                Primary = () => { foreach (var v in op.Vans.ToList()) if (v && v.Count > 0 && !v.Driving) op.SendVan(v); },
                // 23 Dec: spotlight the van he is walked to (the offender himself needs no tap here), then SEND VAN on the card
                // 25 Dec: no ring on the van (it asked for a tap that did nothing): the camera follows the walk, then the hand points at SEND VAN
                Done = () => op.Booked + op.Bailed > booked0 || (offender && offender.Current >= CrowdPerson.State.Booked),   // Book() bails instead when cells are full
            });
            cfg.Steps.Add(new Wp15FtueStep
            {
                Goal = "End shift", Instruction = "Tap END SHIFT", PointAtPrimary = () => true,
                Line = "That's the job. End the shift and read the report: it grades order, arrests and force.",
                Result = "Shift over.", Unlock = "shift_report",
                PrimaryLabel = "End shift",
                Primary = () => { if (op && !op.Finished) op.Finish(false); },
                Done = () => op.Finished,
            });

            Wp15Ftue.Run(cfg).name = "WP15 FTUE " + Id;
            return true;
        }
    }
}
