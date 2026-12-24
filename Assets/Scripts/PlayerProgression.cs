using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Shared progression API (Hooligan + Police): a new player learns ONE thing per level, features open slowly.
/// Level numbers are 1-based; Level(mode) == LevelCount(mode)+1 means "every level done: full game".
/// The level table lives in ONE place (<see cref="Table"/>); a feature that is not in the table is always unlocked.
/// Saved inside the campaign (PlayerData.ProgHooligan / ProgPolice). Campaigns that already have progress start fully
/// unlocked, so nobody loses features. <see cref="UnlockAll"/> is the override for playtests (editor play runner turns it on).
/// </summary>
public static class PlayerProgression
{
    public enum Mode { Hooligan = 0, Police = 1 }

    /// <summary>Feature ids (strings so any lane can add one in the table below without touching other code).</summary>
    public static class F
    {
        // Hooligan
        public const string Select = "h.select", Move = "h.move", Attack = "h.attack", Guard = "h.guard", Hq = "h.hq", Recruit = "h.recruit",
            Patrol = "h.patrol", Retreat = "h.retreat", Matchday = "h.matchday", AwayDay = "h.awayday",
            // full game (after the last level): background systems the new player must not meet early
            Minimap = "h.minimap", Stats = "h.stats", Feed = "h.feed", HudFull = "h.hudfull",
            ShopOffers = "h.shopoffers", Heat = "h.heat", Morale = "h.morale", Events = "h.events", RivalRaids = "h.rivalraids", Popups = "h.popups",
            // earned by the campaign levels L8-L12 (HooliganCampaign)
            Scout = "h.scout", Split = "h.split", Settle = "h.settle", Run = "h.run", Leader = "h.leader";
        // Police: the new-player ladder (PoliceLessons): L1 move, L2 intervene, L3 arrest, L4 separate, L5 patrol/guard/block, L6 disperse/support, L7 escort, then the full campaign
        public const string PoliceSelect = "p.select", PoliceMove = "p.move", PoliceIntervene = "p.intervene", PoliceArrest = "p.arrest", PoliceSeparate = "p.separate",
            PolicePatrol = "p.patrol", PoliceDisperse = "p.disperse", PoliceEscort = "p.escort", PoliceFull = "p.full";
    }

    /// <summary>The level table: feature, mode, level at which it is unlocked. 0 = never locked. Edit ONLY here.</summary>
    static readonly (string feature, Mode mode, int level)[] Table =
    {
        (F.Select, Mode.Hooligan, 1), (F.Move, Mode.Hooligan, 1),
        (F.Attack, Mode.Hooligan, 2),
        (F.Guard, Mode.Hooligan, 3),
        (F.Hq, Mode.Hooligan, 4), (F.Recruit, Mode.Hooligan, 4),
        (F.Patrol, Mode.Hooligan, 5), (F.Retreat, Mode.Hooligan, 5),
        (F.Minimap, Mode.Hooligan, 2), (F.Stats, Mode.Hooligan, 4), (F.Feed, Mode.Hooligan, 5), (F.HudFull, Mode.Hooligan, 6),   // HUD pieces (Wp15HudGate)
        (F.Matchday, Mode.Hooligan, 6),
        (F.AwayDay, Mode.Hooligan, 7),
        (F.ShopOffers, Mode.Hooligan, 8), (F.Heat, Mode.Hooligan, 8), (F.Morale, Mode.Hooligan, 8),
        (F.Events, Mode.Hooligan, 8), (F.RivalRaids, Mode.Hooligan, 8), (F.Popups, Mode.Hooligan, 8),

        (F.PoliceSelect, Mode.Police, 1), (F.PoliceMove, Mode.Police, 1),
        (F.PoliceIntervene, Mode.Police, 2),
        (F.PoliceArrest, Mode.Police, 3),
        (F.PoliceSeparate, Mode.Police, 4),
        (F.PolicePatrol, Mode.Police, 5),
        (F.PoliceDisperse, Mode.Police, 6),
        (F.PoliceEscort, Mode.Police, 7),
        (F.PoliceFull, Mode.Police, 8),
    };

    /// <summary>Number of levels per mode. Hooligan: 7 (L7 = away day, then the full game). Police: 7 lessons (PoliceLessons), then the full campaign.</summary>
    public static int LevelCount(Mode mode) => mode == Mode.Hooligan ? 7 : 7;   // Police: the 7 lessons

    /// <summary>Raised when a feature opens (after <see cref="CompleteLevel"/>), with the feature id.</summary>
    public static event Action<string> OnUnlocked;
    /// <summary>Raised after a level was completed: (mode, level that was just finished).</summary>
    public static event Action<Mode, int> OnLevelCompleted;

    static bool unlockAllRuntime;
    const string SessionKey = "HM.Prog.UnlockAll", RealGatesKey = "HM.Prog.RealGates";
#if UNITY_EDITOR
    /// <summary>Editor only: true = the gates are real even on an isolated save (progression-hooligan playtest).</summary>
    public static bool EditorRealGates { set { UnityEditor.SessionState.SetBool(RealGatesKey, value); } }
#endif
    /// <summary>Playtest override: everything unlocked. Editor: on by default for play runners (they set the SessionState key); the progression playtest turns it off.</summary>
    public static bool UnlockAll
    {
        get
        {
#if UNITY_EDITOR
            if (UnityEditor.SessionState.GetBool(RealGatesKey, false)) return unlockAllRuntime;   // the progression playtest wants the real gates
            // every other editor playtest runs on an isolated save (EditorSaveOverride) or through the play runner: full command set, old behaviour
            if (UnityEditor.SessionState.GetBool(SessionKey, false) || !string.IsNullOrEmpty(SaveDataInLocal.EditorSaveOverride)) return true;
#endif
            return unlockAllRuntime;
        }
        set
        {
            unlockAllRuntime = value;
#if UNITY_EDITOR
            UnityEditor.SessionState.SetBool(SessionKey, value);
#endif
        }
    }

    static PlayerData Data => GameManager.Data;

    /// <summary>Migration: a campaign with real progress starts fully unlocked; a brand-new one starts on level 1.</summary>
    public static void Ensure(PlayerData d)
    {
        if (d == null || d.ProgVersion >= 1) return;
        d.ProgVersion = 1;
        bool fresh = d.RecoveryGuidedStart && d.CurrentLevel <= 1 && (d.CompletedCampaignMissions == null || d.CompletedCampaignMissions.Count == 0);
        d.ProgHooligan = fresh ? 1 : LevelCount(Mode.Hooligan) + 1;
        d.ProgPolice = fresh ? 1 : LevelCount(Mode.Police) + 1;
    }

    /// <summary>Current level of the mode (1..LevelCount, or LevelCount+1 when all levels are done).</summary>
    public static int Level(Mode mode)
    {
        var d = Data; if (d == null) return LevelCount(mode) + 1;
        Ensure(d);
        return Mathf.Clamp(mode == Mode.Hooligan ? d.ProgHooligan : d.ProgPolice, 1, LevelCount(mode) + 1);
    }

    public static bool IsComplete(Mode mode) => UnlockAll || Level(mode) > LevelCount(mode);

    /// <summary>Is the feature open? Unknown ids and "no save yet" are open (never block by accident).</summary>
    public static bool IsUnlocked(string feature)
    {
        if (UnlockAll || string.IsNullOrEmpty(feature)) return true;
        for (int i = 0; i < Table.Length; i++)
            if (Table[i].feature == feature)
            {
                // 24 Dec: the Police ladder is the lessons (PoliceLessons); with lessons off (isolated tests, old careers) every Police order is open
                if (Table[i].mode == Mode.Police && !HooliganManager.NewCity.Police.PoliceLessons.Enabled) return true;
                return Level(Table[i].mode) >= Table[i].level;
            }
        for (int i = 0; i < CampaignTable.Length; i++)
            if (CampaignTable[i].feature == feature) return CampaignStage() >= CampaignTable[i].stage;
        return true;
    }

    /// <summary>Level at which the feature opens (0 when it is never locked / unknown).</summary>
    public static int UnlockLevel(string feature)
    {
        for (int i = 0; i < Table.Length; i++) if (Table[i].feature == feature) return Table[i].level;
        return 0;
    }

    /// <summary>Features that open when the mode reaches <paramref name="level"/>.</summary>
    public static List<string> FeaturesOf(Mode mode, int level)
    {
        var l = new List<string>();
        for (int i = 0; i < Table.Length; i++) if (Table[i].mode == mode && Table[i].level == level) l.Add(Table[i].feature);
        return l;
    }

    /// <summary>The current level is finished: the next one opens, its features raise <see cref="OnUnlocked"/>, the campaign is saved.</summary>
    public static bool CompleteLevel(Mode mode)
    {
        var d = Data; if (d == null) return false;
        Ensure(d);
        int cur = Level(mode);
        if (cur > LevelCount(mode)) return false;
        if (mode == Mode.Hooligan) d.ProgHooligan = cur + 1; else d.ProgPolice = cur + 1;
        GameManager.Save();
        try { OnLevelCompleted?.Invoke(mode, cur); } catch (Exception e) { Debug.LogException(e); }
        foreach (var f in FeaturesOf(mode, cur + 1))
        {
            try { OnUnlocked?.Invoke(f); } catch (Exception e) { Debug.LogException(e); }
        }
        return true;
    }

    // ── Hooligan campaign levels L8-L12 (rival areas A6, A7, A8, A5 + the home finale; see HooliganCampaign) ──
    public const int CampaignCount = 5;
    /// <summary>Campaign levels finished after the basics (0..5). Level shown to the player = 8 + stage.</summary>
    public static int CampaignStage()
    {
        var d = Data; if (d == null) return 0;
        Ensure(d);
        return Mathf.Clamp(d.ProgCampaign, 0, CampaignCount);
    }

    /// <summary>Features earned by finishing a campaign level (stage needed to have them): extra orders/lessons, never locks for old play.</summary>
    static readonly (string feature, int stage)[] CampaignTable =
    {
        (F.Scout, 1), (F.Split, 2), (F.Settle, 3), (F.Run, 4), (F.Leader, 5),
    };

    /// <summary>The current campaign level is won: rewards are the caller's job, this opens the next level and its feature, saves, raises the events.</summary>
    public static bool CompleteCampaignStage()
    {
        var d = Data; if (d == null) return false;
        Ensure(d);
        if (d.ProgCampaign >= CampaignCount) return false;
        d.ProgCampaign++;
        GameManager.Save();
        try { OnLevelCompleted?.Invoke(Mode.Hooligan, 7 + d.ProgCampaign); } catch (Exception e) { Debug.LogException(e); }
        for (int i = 0; i < CampaignTable.Length; i++)
            if (CampaignTable[i].stage == d.ProgCampaign) { try { OnUnlocked?.Invoke(CampaignTable[i].feature); } catch (Exception e) { Debug.LogException(e); } }
        return true;
    }

    /// <summary>Test/debug: set the level directly (no events, no save).</summary>
    public static void SetLevel(Mode mode, int level)
    {
        var d = Data; if (d == null) return;
        Ensure(d);
        level = Mathf.Clamp(level, 1, LevelCount(mode) + 1);
        if (mode == Mode.Hooligan) d.ProgHooligan = level; else d.ProgPolice = level;
    }
}
