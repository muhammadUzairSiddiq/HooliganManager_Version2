using System.Collections.Generic;
using UnityEngine;

namespace HooliganManager.NewCity.Police
{
    /// <summary>
    /// 22 Dec, M3 checklist 3 "Station management (light, 3 upgrade tracks x 3 levels)": Cells (capacity), Garage (vans), Training (arrest speed,
    /// riot gear = fewer injuries, an extra officer per team at level 3). Paid from the career budget, rank-gated, saved in the Police save.
    /// Pure logic (no UI): the station screen / report card calls <see cref="Buy"/>; <see cref="Apply"/> runs when an operation starts.
    /// </summary>
    public static class PoliceStation
    {
        public enum Track { Cells, Garage, Training }
        static readonly int[] Cost = { 300, 600, 1200 };
        static readonly int[] RankNeeded = { 0, 1, 2 };   // Constable, Sergeant, Inspector

        public static int Level(PoliceCareer c, Track t) => t == Track.Cells ? c.upCells : t == Track.Garage ? c.upGarage : c.upTraining;
        public static int NextCost(PoliceCareer c, Track t) { int l = Level(c, t); return l >= 3 ? -1 : Cost[l]; }
        static int RankIndex(PoliceCareer c) => System.Array.IndexOf(new[] { "Constable", "Sergeant", "Inspector", "Chief Inspector", "Superintendent" }, c.rank);

        public static string Describe(PoliceCareer c, Track t)
        {
            int l = Level(c, t); string name = t == Track.Cells ? "CELLS" : t == Track.Garage ? "GARAGE" : "TRAINING";
            string effect = t == Track.Cells ? "capacity " + (4 + 2 * l) : t == Track.Garage ? "vans " + (2 + (l >= 1 ? 1 : 0)) + (l >= 2 ? ", faster vans" : "") : "arrest " + (l * 10) + "% faster" + (l >= 2 ? ", riot gear" : "") + (l >= 3 ? ", +1 officer per team" : "");
            return $"{name} L{l}/3 · {effect}" + (l >= 3 ? " · MAX" : $" · next £{Cost[l]:N0}" + (RankIndex(c) < RankNeeded[l] ? " (rank locked)" : ""));
        }

        /// <summary>Why a purchase is not possible, or null.</summary>
        public static string CannotBuy(PoliceCareer c, Track t)
        {
            int l = Level(c, t);
            if (l >= 3) return "MAX LEVEL";
            if (RankIndex(c) < RankNeeded[l]) return "RANK TOO LOW";
            if (c.budget < Cost[l]) return "NOT ENOUGH BUDGET";
            return null;
        }

        public static bool Buy(PoliceCareer c, Track t)
        {
            if (CannotBuy(c, t) != null) return false;
            c.budget -= Cost[Level(c, t)];
            if (t == Track.Cells) c.upCells++; else if (t == Track.Garage) c.upGarage++; else c.upTraining++;
            Apply(c); PoliceSave.Save(c); return true;
        }

        /// <summary>Derive the live stats from the upgrade levels (idempotent): cells 4 + 2 per level, vans 2 (+1 from Garage 1), extra officer at Training 3.</summary>
        public static void Apply(PoliceCareer c)
        {
            int rk = RankIndex(c);   // 22 Dec rank unlocks: Sergeant = Rapid Response team, Inspector = Traffic Control team
            if (rk >= 1 && !c.teams.Exists(t => t.unit == UnitType.Rapid)) c.teams.Add(new TeamRecord { letter = "R", unit = UnitType.Rapid, size = 3 });
            if (rk >= 2 && !c.teams.Exists(t => t.unit == UnitType.Traffic)) c.teams.Add(new TeamRecord { letter = "T", unit = UnitType.Traffic, size = 3 });
            c.cells = 4 + 2 * c.upCells;
            c.vans = 2 + (c.upGarage >= 1 ? 1 : 0);
            foreach (var t in c.teams) { int baseSize = t.letter == "C" ? 6 : t.letter == "M" || t.letter == "K9" ? 2 : t.letter == "R" || t.letter == "T" ? 3 : 4; t.size = baseSize + (c.upTraining >= 3 && t.unit != UnitType.Mounted && t.unit != UnitType.Dog ? 1 : 0); }
        }

        /// <summary>Arrest-time factor for <see cref="PoliceOperation.CuffSeconds"/>: 1.0, 0.9, 0.8, 0.7 by Training level.</summary>
        public static float CuffFactor(PoliceCareer c) => 1f - .1f * c.upTraining;
        /// <summary>25 Dec: Garage 2 and 3 were sold without doing anything. Vans drive 20% / 40% faster.</summary>
        public static float VanFactor(PoliceCareer c) => c.upGarage >= 3 ? 1.4f : c.upGarage >= 2 ? 1.2f : 1f;
    }
}

namespace HooliganManager.NewCity.Police
{
    using HooliganManager.UIKit.Wp15;
    using UnityEngine.UI;

    /// <summary>The STATION page (opened from the result): the three tracks, their level and one buy button each.
    /// 25 Dec: new UI (it was the old grey sheet) and closing it brings the result back, so nobody is left in a finished mission.</summary>
    public sealed class PoliceStationPanel : MonoBehaviour
    {
        PoliceCareer career; System.Action closed; RectTransform box;

        public static PoliceStationPanel Show(PoliceCareer c, Transform parent, System.Action onClosed = null)
        {
            var go = new GameObject("WP15 Police station"); go.transform.SetParent(parent, false);
            var p = go.AddComponent<PoliceStationPanel>(); p.career = c; p.closed = onClosed;
            var safe = Wp15Ui.CanvasRoot("WP15 Police station canvas", go.transform, 30400, out _);
            var dim = Wp15Ui.Dim(safe.parent); dim.transform.SetAsFirstSibling();
            p.box = Wp15Ui.Panel("Station", safe, Wp15Anchor.Center, 0, 0, 1500, 900).rectTransform;
            p.Refresh(null); return p;
        }

        void Refresh(string message)
        {
            for (int i = box.childCount - 1; i >= 0; i--) { var old = box.GetChild(i); if (old.name.StartsWith("St_")) { old.SetParent(null); Destroy(old.gameObject); } }
            var page = Wp15Ui.Rect("St_Page", box); Wp15Ui.Fill(page);
            Wp15Ui.Text(page, "Police station", Wp15Anchor.TopLeft, 50, 34, 800, 80, 64, Color.white, true);
            Wp15Ui.Text(page, message ?? "Upgrades stay for good.", Wp15Anchor.TopLeft, 50, 116, 900, 44, 30, Wp15Glass.Body);
            Wp15Ui.Text(page, "\u00A3" + career.budget.ToString("N0"), Wp15Anchor.TopRight, 50, 34, 500, 80, 56, Wp15Glass.Gold, true, TMPro.TextAlignmentOptions.MidlineRight);
            Wp15Ui.Text(page, career.rank, Wp15Anchor.TopRight, 50, 116, 500, 44, 30, Wp15Glass.Muted, false, TMPro.TextAlignmentOptions.MidlineRight);
            string[] icons = { "cell", "van", "helmet" }, names = { "Cells", "Garage", "Training" };
            for (int i = 0; i < 3; i++)
            {
                var track = (PoliceStation.Track)i; int level = PoliceStation.Level(career, track); var why = PoliceStation.CannotBuy(career, track);
                var row = Wp15Ui.Panel("Row_" + names[i], page, Wp15Anchor.TopLeft, 50, 190 + i * 180, 1400, 162).rectTransform;
                Wp15Ui.Image("Icon", row, Wp15Anchor.Left, 24, 0, 110, 110, Wp15Atlas.Icon(icons[i]), Color.white).preserveAspect = true;
                Wp15Ui.Text(row, names[i], Wp15Anchor.TopLeft, 160, 24, 420, 56, 44, Color.white, true);
                Wp15Ui.Text(row, Effect(track, level), Wp15Anchor.TopLeft, 160, 86, 640, 42, 29, Wp15Glass.Body);
                for (int k = 0; k < 3; k++) Wp15Ui.Image("Pip" + k, row, Wp15Anchor.Right, 380 + (2 - k) * 62, 0, 52, 22, Wp15Atlas.Get("pill"), k < level ? Wp15Theme.Hex(0x3FA2FF) : Wp15Theme.Current.track).type = Image.Type.Sliced;
                var buy = Wp15Ui.Button(row, level >= 3 ? "Max" : why == "RANK TOO LOW" ? (level == 1 ? "Sergeant" : "Inspector") : "\u00A3" + PoliceStation.NextCost(career, track).ToString("N0"), why == "RANK TOO LOW" ? "lock" : null, Wp15Accent.Police, Wp15ButtonSize.Medium, Wp15Anchor.Right, 26, 0, 310);
                buy.name = "Btn_Buy_" + names[i]; buy.Interactable = why == null; int n = i;
                buy.Clicked += () => Refresh(PoliceStation.Buy(career, track) ? names[n] + " upgraded" : "Not enough money yet");
            }
            var back = Wp15Ui.Button(page, "Back", "back", Wp15Accent.Steel, Wp15ButtonSize.Medium, Wp15Anchor.Bottom, 0, 34, 360); back.name = "Btn_StationBack";
            back.Clicked += () => { var after = closed; Destroy(gameObject); after?.Invoke(); };
        }

        /// <summary>What the next level brings (or what the full track gives), in one short line.</summary>
        static string Effect(PoliceStation.Track t, int level)
        {
            if (t == PoliceStation.Track.Cells) return level >= 3 ? "10 prisoners fit" : $"Room for {4 + 2 * level} prisoners, next {6 + 2 * level}";
            if (t == PoliceStation.Track.Garage) return level == 0 ? "Next: a third van" : level == 1 ? "Next: vans 20% faster" : level == 2 ? "Next: vans 40% faster" : "Three vans, 40% faster";
            return level == 0 ? "Next: arrests 10% faster" : level == 1 ? "Next: 20% faster, riot gear" : level == 2 ? "Next: one more officer in every team" : "Fully trained";
        }
    }
}
