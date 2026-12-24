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
        static readonly int[] Cost = { 1500, 3500, 7000 };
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
    }
}

namespace HooliganManager.NewCity.Police
{
    using UnityEngine.UI;

    /// <summary>The STATION sheet (opened from the report card): the three tracks, their level and a BUY button each. Built on demand, legacy uGUI like <see cref="PoliceHud"/>.</summary>
    public sealed class PoliceStationPanel : MonoBehaviour
    {
        PoliceCareer career; GameObject panel; readonly List<(Text t, Button b, Text bt, PoliceStation.Track track)> rows = new List<(Text, Button, Text, PoliceStation.Track)>(); Text head, msg;

        public static PoliceStationPanel Show(PoliceCareer c, Transform parent)
        {
            var go = new GameObject("Police Station Panel"); go.transform.SetParent(parent, false);
            var p = go.AddComponent<PoliceStationPanel>(); p.career = c; p.Build(); return p;
        }

        void Build()
        {
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var cgo = new GameObject("Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster)); cgo.transform.SetParent(transform, false);
            var cv = cgo.GetComponent<Canvas>(); cv.renderMode = RenderMode.ScreenSpaceOverlay; cv.sortingOrder = 55;
            var sc = cgo.GetComponent<CanvasScaler>(); sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; sc.referenceResolution = new Vector2(1920, 1080); sc.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;   // 24 Dec: one 16:9 rule
            panel = cgo; var bg = Make("Panel", cgo.transform, new Vector2(.5f, .5f), Vector2.zero, new Vector2(1100, 560), new Color(.04f, .06f, .08f, .96f));
            head = Label(bg, font, 30, TextAnchor.UpperCenter, new Vector2(0, -16), new Vector2(1060, 44));
            for (int i = 0; i < 3; i++)
            {
                var tr = (PoliceStation.Track)i; float y = -90 - i * 110;
                var t = Label(bg, font, 24, TextAnchor.MiddleLeft, new Vector2(-520, y), new Vector2(760, 90), new Vector2(.5f, 1));
                var b = Make("Buy", bg, new Vector2(.5f, 1), new Vector2(380, y - 5), new Vector2(260, 80), new Color(.16f, .2f, .24f, 1f));
                var bt = Label(b, font, 24, TextAnchor.MiddleCenter, Vector2.zero, new Vector2(260, 80), new Vector2(.5f, .5f)); bt.text = "BUY";
                var btn = b.gameObject.AddComponent<Button>(); btn.onClick.AddListener(() => { if (!PoliceStation.Buy(career, tr)) msg.text = PoliceStation.CannotBuy(career, tr) ?? ""; else msg.text = "UPGRADED"; Refresh(); });
                rows.Add((t, btn, bt, tr));
            }
            msg = Label(bg, font, 24, TextAnchor.MiddleCenter, new Vector2(0, -430), new Vector2(1000, 40), new Vector2(.5f, 1));
            var close = Make("Close", bg, new Vector2(.5f, 0), new Vector2(0, 16), new Vector2(240, 70), new Color(.16f, .2f, .24f, 1f));
            Label(close, font, 26, TextAnchor.MiddleCenter, Vector2.zero, new Vector2(240, 70), new Vector2(.5f, .5f)).text = "CLOSE";
            close.gameObject.AddComponent<Button>().onClick.AddListener(() => Destroy(gameObject));
            Refresh();
        }

        void Refresh()
        {
            head.text = $"STATION · {career.rank} · budget £{career.budget:N0}";
            foreach (var r in rows) { r.t.text = PoliceStation.Describe(career, r.track); r.bt.text = PoliceStation.Level(career, r.track) >= 3 ? "MAX" : "BUY £" + PoliceStation.NextCost(career, r.track).ToString("N0"); }
        }

        static RectTransform Make(string name, Transform parent, Vector2 anchor, Vector2 pos, Vector2 size, Color c)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image)); go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform; rt.anchorMin = rt.anchorMax = rt.pivot = anchor; rt.anchoredPosition = pos; rt.sizeDelta = size; go.GetComponent<Image>().color = c; return rt;
        }

        static Text Label(RectTransform parent, Font font, int size, TextAnchor align, Vector2 pos, Vector2 box, Vector2? anchor = null)
        {
            var go = new GameObject("Text", typeof(RectTransform), typeof(Text)); go.transform.SetParent(parent, false);
            var a = anchor ?? new Vector2(.5f, 1); var rt = (RectTransform)go.transform; rt.anchorMin = rt.anchorMax = rt.pivot = a; rt.anchoredPosition = pos; rt.sizeDelta = box;
            var t = go.GetComponent<Text>(); t.font = font; t.fontSize = size; t.alignment = align; t.color = Color.white; t.raycastTarget = false; t.horizontalOverflow = HorizontalWrapMode.Wrap; return t;
        }
    }
}
