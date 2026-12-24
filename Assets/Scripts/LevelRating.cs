using UnityEngine;

/// <summary>
/// 25 Dec real star rating (replaces the "always 3" of the level-complete banner). One star per goal, 1-3 stars per level:
///  Hooligan: 1 = level won; 2 = no lad lost (or police heat under 50 %); 3 = finished under the level's par time.
///  Police:   1 = won; 2 = no officer injured (or public order 80 or more); 3 = finished under par time.
/// A skipped level still opens the next one but earns 1 star only. Par times (seconds of game time) are in <see cref="Par"/>, ONE table.
/// <see cref="PlayerProgression.CompleteLevel"/> / <see cref="PlayerProgression.CompleteCampaignStage"/> call <see cref="Rate"/> themselves; the
/// banner shows <see cref="LastReasons"/> (one small line, a reason per star).
/// </summary>
public static class LevelRating
{
    /// <summary>Par times in seconds, index = level - 1. Hooligan L1-12 (L8-12 are the campaign levels), Police L1-10.</summary>
    public static readonly int[] ParHooligan = { 120, 180, 180, 240, 240, 300, 360, 420, 420, 480, 480, 600 };
    public static readonly int[] ParPolice = { 150, 180, 200, 240, 260, 280, 360, 400, 420, 480 };

    public static int Par(PlayerProgression.Mode mode, int level)
    {
        var t = mode == PlayerProgression.Mode.Hooligan ? ParHooligan : ParPolice;
        return t[Mathf.Clamp(level, 1, t.Length) - 1];
    }

    /// <summary>The three reason lines of the last rating (earned or missed), and which of them were earned.</summary>
    public static string[] LastReasons { get; private set; } = new string[3];
    public static bool[] LastEarned { get; private set; } = new bool[3];

    // Hooligan level run: start time, lads lost since the start
    static float startTime = -1f; static int killedAtStart; static int ratedLevel;

    /// <summary>Hooligan: a level run starts (the lessons / campaign chapter call this when they begin).</summary>
    public static void Begin(int level)
    {
        ratedLevel = level; startTime = Time.time;
        var bm = BattleManager.instance; killedAtStart = bm ? bm.PlayerAgentsKilled : 0;
    }

    static string Clock(float s) { int t = Mathf.Max(0, Mathf.RoundToInt(s)); return (t / 60) + ":" + (t % 60).ToString("00"); }

    /// <summary>Stars 1-3 for the level that was just won; fills <see cref="LastReasons"/>. skipped = the player skipped the level (1 star).</summary>
    public static int Rate(PlayerProgression.Mode mode, int level, bool skipped = false)
    {
        bool[] ok = new bool[3]; var r = LastReasons = new string[3]; LastEarned = ok;
        int par = Par(mode, level);
        if (skipped)
        {
            ok[0] = true; r[0] = "Level opened (skipped)"; r[1] = "Skipped: no bonus"; r[2] = "Skipped: no bonus";
            return 1;
        }
        ok[0] = true; r[0] = "Level won";
        float time; bool noLoss; string lossText;
        if (mode == PlayerProgression.Mode.Hooligan)
        {
            var bm = BattleManager.instance;
            int lost = bm ? Mathf.Max(0, bm.PlayerAgentsKilled - (ratedLevel == level ? killedAtStart : 0)) : 0;
            var lp = LivePoliceSystem.Instance; float heat = lp && lp.maxHeat > 0 ? (float)lp.CurrentHeat / lp.maxHeat : 0f;
            noLoss = lost == 0 || heat < .5f;
            lossText = lost == 0 ? "No lad lost" : heat < .5f ? "Heat under 50 %" : lost + " lad" + (lost > 1 ? "s" : "") + " lost, heat " + Mathf.RoundToInt(heat * 100) + " %";
            time = startTime >= 0f && ratedLevel == level ? Time.time - startTime : par;   // unknown start: counts as on par
        }
        else
        {
            var op = HooliganManager.NewCity.Police.PoliceMode.Op;
            int inj = op ? op.Injuries : 0; float order = op ? op.PublicOrder : 100f;
            noLoss = inj == 0 || order >= 80f;
            lossText = inj == 0 ? "No officer injured" : order >= 80f ? "Public order " + Mathf.RoundToInt(order) + " %" : inj + " officer" + (inj > 1 ? "s" : "") + " injured";
            time = op ? op.Elapsed : par;
        }
        ok[1] = noLoss; r[1] = lossText;
        ok[2] = time <= par; r[2] = (ok[2] ? "Under par " : "Over par ") + Clock(par) + " (" + Clock(time) + ")";
        return 1 + (ok[1] ? 1 : 0) + (ok[2] ? 1 : 0);
    }

    /// <summary>One rich-text line for the result screen: earned reasons in gold, missed ones muted.</summary>
    public static string Line()
    {
        var sb = new System.Text.StringBuilder();
        for (int i = 0; i < 3; i++)
        {
            if (string.IsNullOrEmpty(LastReasons[i])) continue;
            if (sb.Length > 0) sb.Append("   ");
            sb.Append(LastEarned[i] ? "<color=#FFD36B>" : "<color=#8D96A8>").Append(LastReasons[i]).Append("</color>");
        }
        return sb.ToString();
    }
}
