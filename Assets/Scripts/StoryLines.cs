/// <summary>
/// The ONE story table for the basic levels, both modes (24 Dec). One short arc per mode, every line at most 10 words, UK tone, no swearing,
/// no real club names. Each level has an intro (said by the speaker, icon + name) and an outro that hooks the next level.
/// Hooligan: a new lad joins the firm, proves himself, holds the corner, builds the HQ, runs the street, first matchday, away day, leads the firm.
/// Police: a probationer's first shift, calms the street, first arrest, leads two teams, walks the beat, matchday command, protest command, inspector.
/// Hooligan rows 8-12 are the rival-area campaign levels (HooliganCampaign); the full game opens after level 7 (FullGame line). Police level 8 has an intro only. Both lanes read this file and only edit their own mode's rows.
/// </summary>
public static class StoryLines
{
    public struct Line
    {
        public string speaker, role, portrait, intro, outro;
        public Line(string speaker, string role, string portrait, string intro, string outro) { this.speaker = speaker; this.role = role; this.portrait = portrait; this.intro = intro; this.outro = outro; }
    }

    // index 0 = level 1. Hooligan speaker: Big Ray (portrait "leader"). Police speaker: Sergeant Hale (portrait "commander").
    static readonly Line[] Hooligan =
    {
        new Line("Big Ray", "The gaffer", "leader", "New lad? Welcome. Meet the lads at the pub.", "Good start. Now prove you can fight."),
        new Line("Big Ray", "The gaffer", "leader", "East Town are sniffing round. Show them who you are.", "They ran. Now hold our corner."),
        new Line("Big Ray", "The gaffer", "leader", "A corner's only ours while we stand on it.", "Held it. Time we had our own place."),
        new Line("Big Ray", "The gaffer", "leader", "Every firm needs a front door. Build the HQ.", "HQ's up. Now walk the streets."),
        new Line("Big Ray", "The gaffer", "leader", "Walk the streets. Know when to pull back.", "The streets know you. Saturday's coming."),
        new Line("Big Ray", "The gaffer", "leader", "Matchday. Keep it tidy, keep it ours.", "Good day's work. Now finish the job here."),
        new Line("Big Ray", "The gaffer", "leader", "This town isn't ours yet. Finish the job.", "Town's ours. Now they know our name."),
        // 8-12: campaign levels in the rival areas (HooliganCampaign), each hooks the next
        new Line("Big Ray", "The gaffer", "leader", "North End next. Bramley Boys hold the estate.", "Estate's ours. The docks are next."),
        new Line("Big Ray", "The gaffer", "leader", "Dock Rats set a trap. Cover every entrance.", "Trap sprung on them. Old Town calls."),
        new Line("Big Ray", "The gaffer", "leader", "Old Town. Fight the yard, then face the square.", "Old Town bowed. One more to chase."),
        new Line("Big Ray", "The gaffer", "leader", "Seafront run. Hit the arcade, then get out.", "Clean getaway. They're all coming for us."),
        new Line("Big Ray", "The gaffer", "leader", "Every firm wants our HQ. Hold it.", "You're the top firm now, gaffer."),
    };

    static readonly Line[] Police =
    {
        new Line("Sergeant Hale", "Public order", "commander", "Day one. Send Alpha to Mr Patel's shop.", "Good. Being there is the job."),
        new Line("Sergeant Hale", "Public order", "commander", "Two locals arguing. Intervene, talk first.", "Calm holds. Now someone needs arresting."),
        new Line("Sergeant Hale", "Public order", "commander", "Shoplifter running. Arrest him, by the book.", "Clean arrest. You can lead two teams."),
        new Line("Sergeant Hale", "Public order", "commander", "Two groups squaring up. Separate them.", "Line held. Time to walk the beat."),
        new Line("Sergeant Hale", "Public order", "commander", "Quiet spell. Patrol, then guard the Crown.", "Quiet streets. Matchday needs you tomorrow."),
        new Line("Sergeant Hale", "Public order", "commander", "Matchday. Disperse the fans, support your team.", "Cordon held. A protest is gathering."),
        new Line("Sergeant Hale", "Public order", "commander", "Town Hall protest. Every team, and escort.", "Command suits you. The inspector wants you."),
        new Line("Sergeant Hale", "Public order", "commander", "Inspector now. The whole city is yours.", ""),
    };

    public const int Levels = 12;
    /// <summary>Shown once when the 7 basic levels are done (the full game opens).</summary>
    public const string FullGame = "Town's ours. Away days are open when you are ready.";
    /// <summary>The first away trip (Riverside): its own level 1.</summary>
    public const string AwayIntro = "Their ground, their rules. Stay tight.", AwayOutro = "First ground ticked off. North End next.";

    /// <summary>Row for level 1..8 of the mode (clamped); never null fields.</summary>
    public static Line Get(PlayerProgression.Mode mode, int level)
    {
        var t = mode == PlayerProgression.Mode.Hooligan ? Hooligan : Police;
        return t[System.Math.Max(0, System.Math.Min(t.Length - 1, level - 1))];
    }
    public static string Intro(PlayerProgression.Mode mode, int level) => Get(mode, level).intro ?? "";
    public static string Outro(PlayerProgression.Mode mode, int level) => Get(mode, level).outro ?? "";
}
