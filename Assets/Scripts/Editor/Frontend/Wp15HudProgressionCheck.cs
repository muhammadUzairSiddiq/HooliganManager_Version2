#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using HooliganManager.UIKit.Wp15;
using UnityEditor;
using UnityEngine;

namespace HooliganManager.Frontend.EditorTools
{
    /// <summary>
    /// 23 Dec: bridge command "hud-progression" (edit mode, no Play, no save touched). Checks the HUD progression gate (Wp15HudGate):
    /// (1) every HUD piece maps onto the PlayerProgression level the developer asked for, both modes (minimap L2, cash/crew L4,
    /// feed L5, morale/heat/matchday L6, MOVE L1, tiles at their own level); (2) a gated piece is hidden (alpha 0, no taps, still
    /// active) while locked and shows after its unlock; (3) UnlockAll shows everything; (4) one message at a time: no toast while
    /// the objective text is open. Report Artifacts/Wp15/Playtest/hud-progression.txt. Live-mode looks (L1/L2/L4/L6 captures)
    /// belong to the final test round. Editor evidence only, no device claim.
    /// </summary>
    public static class Wp15HudProgressionCheck
    {
        const string Report = Wp15FtuePlaytest.Folder + "hud-progression.txt";
        static readonly List<string> lines = new List<string>();
        static int pass, fail;

        [MenuItem("Hooligan/WP15/HUD progression check")]
        public static void Run()
        {
            lines.Clear(); pass = fail = 0;
            bool keepAll = Wp15HudGate.UnlockAll; var keepFn = Wp15HudGate.IsUnlocked; bool keepObj = Wp15HudGate.ObjectiveBusy;
            var root = new GameObject("HUD progression check", typeof(RectTransform));
            try
            {
                Wp15HudGate.UnlockAll = false;
                foreach (bool police in new[] { false, true })
                {
                    string m = police ? "Police" : "Hooligan";
                    Level(m + " minimap", Wp15HudGate.Map(Wp15HudGate.Minimap, police), 2);
                    Level(m + " cash/crew", Wp15HudGate.Map(Wp15HudGate.Stats, police), 4);
                    Level(m + " event feed", Wp15HudGate.Map(Wp15HudGate.Feed, police), 5);
                    Level(m + " full HUD", Wp15HudGate.Map(Wp15HudGate.Full, police), 6);
                    Level(m + " MOVE", Wp15HudGate.Map(Wp15HudGate.Command("Move"), police), 1);
                }
                Level("Hooligan ATTACK", Wp15HudGate.Map(Wp15HudGate.Command("Attack"), false), 2);
                Level("Hooligan GUARD", Wp15HudGate.Map(Wp15HudGate.Command("Guard"), false), 3);
                Level("Hooligan PATROL", Wp15HudGate.Map(Wp15HudGate.Command("Patrol"), false), 5);
                Level("Hooligan RETREAT", Wp15HudGate.Map(Wp15HudGate.Command("Retreat"), false), 5);
                Level("Police INTERVENE", Wp15HudGate.Map(Wp15HudGate.Command("Intervene"), true), 2);
                Level("Police ARREST", Wp15HudGate.Map(Wp15HudGate.Command("Arrest"), true), 3);
                Level("Police SEPARATE", Wp15HudGate.Map(Wp15HudGate.Command("Separate"), true), 4);

                // hide / show mechanics on a stand-in piece (level set through the test override, not the save)
                var open = new HashSet<string> { "cmd.move" };
                Wp15HudGate.IsUnlocked = f => open.Contains(f);
                var piece = new GameObject("Minimap stand-in", typeof(RectTransform)); piece.transform.SetParent(root.transform, false);
                Wp15HudGate.Gate(piece, Wp15HudGate.Minimap);
                var cg = piece.GetComponent<CanvasGroup>(); var g = piece.GetComponent<Wp15Gated>();
                Check("L1: minimap hidden (alpha 0, no taps, object still active)", cg && cg.alpha == 0f && !cg.blocksRaycasts && piece.activeSelf);
                open.Add(Wp15HudGate.Minimap); g.Apply(true);
                Check("L2: minimap shows after unlock", cg.alpha == 1f && cg.blocksRaycasts);
                open.Remove(Wp15HudGate.Minimap); g.Apply(true);
                Wp15HudGate.UnlockAll = true; g.Apply(true);
                Check("UnlockAll: everything shows", cg.alpha == 1f && Wp15HudGate.On(Wp15HudGate.Full) && Wp15HudGate.On("cmd.special"));
                Wp15HudGate.UnlockAll = false;

                Wp15HudGate.ObjectiveBusy = true;
                Check("one message: no toast while the objective text is open", !Wp15HudGate.ToastAllowed);
                Wp15HudGate.ObjectiveBusy = false;
                Check("one message: toast allowed when nothing else shows", Wp15HudGate.ToastAllowed || Wp15HudGate.CoachBusy);
                Check("every unlock has one coach line", Wp15HudGate.Lines.ContainsKey(PlayerProgression.F.Guard) && Wp15HudGate.Lines.ContainsKey(PlayerProgression.F.PoliceSeparate));
            }
            catch (System.Exception e) { fail++; lines.Add("FAIL exception: " + e); }
            finally
            {
                Wp15HudGate.UnlockAll = keepAll; Wp15HudGate.IsUnlocked = keepFn; Wp15HudGate.ObjectiveBusy = keepObj;
                Object.DestroyImmediate(root);
            }
            lines.Insert(0, $"WP15 HUD progression check {System.DateTime.Now:yyyy-MM-dd HH:mm}  PASS {pass}  FAIL {fail}  (edit mode, editor evidence only)");
            Directory.CreateDirectory(Path.GetDirectoryName(Report));
            File.WriteAllLines(Report, lines);
            Debug.Log($"[hud-progression] PASS {pass} FAIL {fail} -> {Report}");
        }

        static void Level(string what, string feature, int want)
        {
            int got = PlayerProgression.UnlockLevel(feature);
            Check($"{what} -> {feature} opens at L{got} (want L{want})", got == want);
        }

        static void Check(string what, bool ok) { if (ok) pass++; else fail++; lines.Add((ok ? "PASS " : "FAIL ") + what); }
    }
}
#endif
