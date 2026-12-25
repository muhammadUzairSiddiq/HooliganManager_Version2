using System.Collections.Generic;
using System.Linq;
using HooliganManager.NewCity;

namespace HooliganManager.NewCity.Police
{
    /// <summary>
    /// 22 Dec (M3 checklist 3, "a short Police campaign of 8 missions"): the mission table. Missions 1-4 are the authored
    /// story operations (First Shift A1, Town Hall Protest A3, Friendly at Riverside A2, The Away Train A4); 5-8 replay the
    /// city on a harder footing with a twist each (city shifts and matchdays). After mission 8 the career plays endless
    /// shifts for XP. The career (separate Police save) holds <c>mission</c> = the next mission to play (9 = campaign done).
    /// </summary>
    public static class PoliceCampaign
    {
        public enum Kind { Story, Shift }
        public enum Twist { None, FullCells, ExtraFirm, NightShift, CupFinal }

        public sealed class Mission
        {
            public int No; public string Title, Brief; public CityAreaId Area; public Kind Kind; public float Difficulty = 1f; public Twist Twist;
            public int ShiftMinutes = 90, CallGoal = 5, ArrestGoal = 2;
            /// <summary>1-7 for the new-player lessons (No 101-107), else 0.</summary>
            public int Lesson;
        }

        public static readonly Mission[] All =
        {
            new Mission { No = 1, Title = "FIRST SHIFT",            Area = CityAreaId.A1_MarketStreet,     Kind = Kind.Story, Brief = "Your first day on Market Street. Learn the controls: calls, arrests, the van." },
            new Mission { No = 2, Title = "TOWN HALL PROTEST",      Area = CityAreaId.A3_CivicSquare,      Kind = Kind.Story, Brief = "A march and a counter-protest meet at the Town Hall. Keep them apart." },
            new Mission { No = 3, Title = "FRIENDLY AT RIVERSIDE",  Area = CityAreaId.A2_StadiumQuarter,   Kind = Kind.Story, Brief = "Riverside v Portgate. Two firms, one stadium, a barrier line to hold." },
            new Mission { No = 4, Title = "THE AWAY TRAIN",         Area = CityAreaId.A4_RailwayStationYard, Kind = Kind.Story, Brief = "The away fans arrive by train. Escort them out without a clash." },
            new Mission { No = 5, Title = "LATE SHIFT ON THE HIGH STREET", Area = CityAreaId.A1_MarketStreet, Kind = Kind.Shift, Difficulty = 1.2f, CallGoal = 6, ArrestGoal = 2, Twist = Twist.ExtraFirm,
                          Brief = "Pubs are turning out. Calls come faster and a firm is gathering at the Market Cross." },
            new Mission { No = 6, Title = "NIGHT SHIFT, CIVIC SQUARE", Area = CityAreaId.A3_CivicSquare, Kind = Kind.Shift, Difficulty = 1.3f, CallGoal = 7, ArrestGoal = 3, Twist = Twist.FullCells,
                          Brief = "The cells are almost full. Every booking counts: bail is the price of a full cell." },
            new Mission { No = 7, Title = "DERBY DAY",              Area = CityAreaId.A2_StadiumQuarter,   Kind = Kind.Story, Difficulty = 1.4f, Twist = Twist.ExtraFirm,
                          Brief = "Riverside brought extra lads. The same barriers, a much bigger firm." },
            new Mission { No = 8, Title = "CUP FINAL NIGHT",        Area = CityAreaId.A4_RailwayStationYard, Kind = Kind.Story, Difficulty = 1.5f, Twist = Twist.CupFinal,
                          Brief = "The biggest day of the season. Both firms, the whole force, no mistakes." },
        };

        /// <summary>The mission the next operation plays (null = none: legacy area scenario).</summary>
        public static Mission Current;
        /// <summary>Set by the menu for an endless shift in the area given to PoliceMode.Run.</summary>
        public static bool EndlessRequested;

        public static Mission Get(int no) => All.FirstOrDefault(m => m.No == no);

        /// <summary>Run(area) from the city HUD / menu: the career's next mission when it is in this area, else the story mission of the area.</summary>
        public static Mission Pick(CityAreaId area)
        {
            EndlessRequested = false; PoliceLessons.Replaying = false;
            var career = PoliceSave.Load();
            var lesson = PoliceLessons.Next(career) ?? PoliceLessons.NextLater(career);
            if (lesson != null) FitOrders(lesson.Lesson);   // 25 Dec: the buttons always fit the lesson (a new Hooligan game used to set them back to level 1: no ARREST button in lesson 3)
            if (lesson != null) return Current = lesson;   // 23 Dec: a new career starts on the lesson ladder
            // review 24 Dec: an old Police career (progress, but the shared progression of a brand-new Hooligan save sits on level 1) would keep its HUD pieces/orders locked: open them (no events, saved with the next save)
            if (PoliceLessons.Enabled && PlayerProgression.Level(PlayerProgression.Mode.Police) <= PlayerProgression.LevelCount(PlayerProgression.Mode.Police)) PlayerProgression.SetLevel(PlayerProgression.Mode.Police, PlayerProgression.LevelCount(PlayerProgression.Mode.Police) + 1);
            var next = Get(career.mission);
            if (next != null && next.Area == area) return Current = next;
            if (next == null && career.mission > All.Length) { EndlessRequested = true; return Current = null; }   // campaign finished: endless shifts
            return Current = All.FirstOrDefault(m => m.Area == area && m.Kind == Kind.Story && m.No <= 4);
        }

        /// <summary>25 Dec: the order buttons always fit the lesson; from level 8 on every order is open (a new Hooligan game had closed ARREST in level 3 and DISPERSE in level 8 again).</summary>
        static void FitOrders(int lesson)
        {
            int want = lesson <= 7 ? lesson : PlayerProgression.LevelCount(PlayerProgression.Mode.Police) + 1;
            if (PlayerProgression.Level(PlayerProgression.Mode.Police) != want) PlayerProgression.SetLevel(PlayerProgression.Mode.Police, want);
        }

        /// <summary>25 Dec: where the menu starts Police: the area of the career's next lesson or mission (it always opened Market Street, so mission 1 came back for ever).</summary>
        public static CityAreaId StartArea()
        {
            var c = PoliceSave.Load(); var m = PoliceLessons.Next(c) ?? PoliceLessons.NextLater(c) ?? Get(c.mission);
            return m != null ? m.Area : CityAreaId.A1_MarketStreet;
        }

        /// <summary>Play a specific mission (replay allowed for any mission up to the career's next one).</summary>
        public static bool Select(int no)
        {
            var career = PoliceSave.Load();
            if (no >= PoliceLessons.First) { var lm = PoliceLessons.ByNo(no); if (lm == null || lm.Lesson - 1 > career.lesson) return false; EndlessRequested = false; Current = lm; FitOrders(lm.Lesson); return true; }
            var m = Get(no);
            if (m == null || no > career.mission) return false;
            EndlessRequested = false; Current = m; return true;
        }

        public static void SelectEndless() { EndlessRequested = true; Current = null; }
        public static string Describe(Mission m, PoliceCareer c)
        {
            string grade = c != null && m.No - 1 < c.missionGrades.Count ? c.missionGrades[m.No - 1] : "";
            return $"{m.No}. {m.Title}" + (grade != "" ? $"  [{grade}]" : c != null && m.No > c.mission ? "  [locked]" : "");
        }
    }
}
