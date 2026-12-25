using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace HooliganManager.NewCity.Police
{
    /// <summary>WP10 unit types (design section 2).</summary>
    public enum UnitType { Foot, Riot, Mounted, Dog, Rapid, Traffic }

    /// <summary>WP10 team tasks (design section 3).</summary>
    public enum TeamTask { Standby, Patrol, Intervene, Separate, Escort, Retreat, Move, Guard, Disperse, Block, Support, Arrest }

    /// <summary>Suspect read: white (calm supporter), amber (rowdy, TALK calms him), red (violent, ARREST).</summary>
    public enum PersonMood { Calm, Rowdy, Violent }

    /// <summary>Which side a crowd group is on; decides colour, who is hostile to whom.</summary>
    public enum GroupSide { Home, Firm, Away, Protest, Counter }

    [Serializable]
    public sealed class TeamRecord
    {
        public string letter = "A";
        public UnitType unit;
        public int size = 4;
        public int injured;
    }

    [Serializable]
    public sealed class FirmRecord
    {
        public string name = "Riverside";
        public int strength = 20;
    }

    [Serializable]
    public sealed class OperationRecord
    {
        public string operation;
        public string area;
        public string grade;
        public int publicOrder;
        public int arrests;
        public int booked;
        public int force;
        public bool failed;
        public string when;
    }

    /// <summary>
    /// WP10 P1: the Police career, saved to its own file (<see cref="PoliceSave"/>). The Hooligan save and the old
    /// police save are never read or written by the new mode.
    /// </summary>
    [Serializable]
    public sealed class PoliceCareer
    {
        public int version = 2;
        public int mission = 1;
        public string rank = "Constable";
        public int xp;
        public int budget = 1000;
        public int cells = 4;
        public int cellsUsed;
        public int vans = 2;
        public int horses = 2;
        public int prisonersInTransit;
        public int bookedTotal;
        public int bailedTotal;
        public int ringleadersBooked;
        public bool intel;
        public string checkpoint = "";
        /// <summary>22 Dec: best grade per campaign mission (index 0 = mission 1), endless shifts finished, station upgrade levels (cells, garage, training: 0-3) and the tutorial flag.</summary>
        public List<string> missionGrades = new List<string>();
        public int shiftsDone, bestShiftScore;
        public int upCells, upGarage, upTraining;
        public bool tutorialDone;
        /// <summary>23 Dec: levels of the new-player ladder finished (0-7, see PoliceLessons).</summary>
        public int lesson;
        public List<TeamRecord> teams = new List<TeamRecord>();
        public List<FirmRecord> firms = new List<FirmRecord>();
        public List<OperationRecord> history = new List<OperationRecord>();

        /// <summary>The starting force (section 2): A Foot, B Foot, C Riot, the Mounted section and the K9 section.
        /// The design unlocks mounted (mission 3) and dogs (mission 5) in the career; the M3 review build starts with
        /// both so every unit type can be judged (open in Implementation_Status).</summary>
        public static PoliceCareer NewCareer()
        {
            var c = new PoliceCareer();
            c.teams.Add(new TeamRecord { letter = "A", unit = UnitType.Foot, size = 4 });
            c.teams.Add(new TeamRecord { letter = "B", unit = UnitType.Foot, size = 4 });
            c.teams.Add(new TeamRecord { letter = "C", unit = UnitType.Riot, size = 6 });
            c.teams.Add(new TeamRecord { letter = "M", unit = UnitType.Mounted, size = 2 });
            c.teams.Add(new TeamRecord { letter = "K9", unit = UnitType.Dog, size = 2 });
            c.firms.Add(new FirmRecord { name = "Riverside", strength = 16 });
            c.firms.Add(new FirmRecord { name = "Portgate", strength = 14 });
            c.firms.Add(new FirmRecord { name = "North End", strength = 10 });
            return c;
        }

        public FirmRecord Firm(string name)
        {
            foreach (var f in firms) { if (f.name != null && f.name.EndsWith("*")) f.name = f.name.TrimEnd('*'); if (f.name == name) return f; }   // 26 Dec: the star marked a working name and was readable in the game; older saves still have it
            var n = new FirmRecord { name = name, strength = 12 };
            firms.Add(n); return n;
        }

        static readonly string[] Ranks = { "Constable", "Sergeant", "Inspector", "Chief Inspector", "Superintendent" };
        /// <summary>XP thresholds for the ranks (section 9.4); tuning values.</summary>
        public void AddXp(int amount)
        {
            xp += Mathf.Max(0, amount);
            int r = xp >= 4000 ? 4 : xp >= 2200 ? 3 : xp >= 1000 ? 2 : xp >= 350 ? 1 : 0;
            rank = Ranks[r];
        }
    }

    /// <summary>Save file &lt;save&gt;.police-nc.json. Automated checks set <see cref="OverridePath"/> to an isolated file.</summary>
    public static class PoliceSave
    {
        public static string OverridePath;
        public static string FilePath => !string.IsNullOrEmpty(OverridePath) ? OverridePath : Path.Combine(Application.persistentDataPath, "HooliganManager.police-nc.json");

        public static PoliceCareer Load()
        {
            try
            {
                if (File.Exists(FilePath))
                {
                    var c = JsonUtility.FromJson<PoliceCareer>(File.ReadAllText(FilePath));
                    if (c != null && c.teams.Count > 0) return c;
                }
            }
            catch (Exception e) { Debug.LogWarning("WP10: police save unreadable, starting a new career: " + e.Message); }
            return PoliceCareer.NewCareer();
        }

        public static void Save(PoliceCareer career)
        {
            var dir = Path.GetDirectoryName(FilePath);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            File.WriteAllText(FilePath, JsonUtility.ToJson(career, true));
        }
    }
}
