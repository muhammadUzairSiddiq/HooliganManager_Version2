#if UNITY_EDITOR
// Bridge: back-check. Asserts MobileLifecycle's back-button decision table for MainMenu, a match and an open popup (edit mode, pure logic),
// that every build scene is classified, and, when run in Play mode, presses back once through the live path and checks the panel that opens.
// Report: Artifacts/NewCity/back-check.txt (first line PASS/FAIL).
using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;
using static HooliganManager.MobileLifecycle;

namespace HooliganManager.NewCity.EditorTools
{
    public static class NewCityBackCheck
    {
        public static bool Handles(string c) => c == "back-check";

        public static void Run(string command)
        {
            var sb = new StringBuilder(); int fail = 0;
            void Expect(string name, BackAction got, BackAction want) { bool ok = got == want; if (!ok) fail++; sb.AppendLine((ok ? "ok    " : "FAIL  ") + name + " -> " + got + (ok ? "" : " (wanted " + want + ")")); }
            // (scene, inMatch, panelOpen, quitPanel, popupOpen, handlerConsumes, settingsOpen, frontEnd)
            Expect("MainMenu, nothing open", ResolveBack("MainMenu", false, false, false, false, false, false, true), BackAction.ShowQuit);
            Expect("MainMenu, quit panel open", ResolveBack("MainMenu", false, true, true, false, false, false, true), BackAction.CloseQuitPanel);
            Expect("MainMenu, popup open", ResolveBack("MainMenu", false, false, false, true, false, false, true), BackAction.ClosePopup);
            Expect("MainMenu, settings open (front-end handler closes it)", ResolveBack("MainMenu", false, false, false, false, true, true, true), BackAction.Handler);
            Expect("NewCity match, nothing open", ResolveBack("NewCity_A2_StadiumQuarter", true, false, false, false, false, false, false), BackAction.ShowPause);
            Expect("NewCity match, pause panel open", ResolveBack("NewCity_A2_StadiumQuarter", true, true, false, false, false, false, false), BackAction.ResumePanel);
            Expect("NewCity match, popup open", ResolveBack("NewCity_A2_StadiumQuarter", true, false, false, true, false, false, false), BackAction.ClosePopup);
            Expect("legacy Gameplay, HUD pause handler owns it", ResolveBack("Gameplay", true, false, false, false, true, false, false), BackAction.Handler);
            Expect("legacy Gameplay, popup beats handler", ResolveBack("Gameplay", true, false, false, true, true, false, false), BackAction.ClosePopup);
            Expect("Shop -> main menu", ResolveBack("Shop", false, false, false, false, false, false, false), BackAction.LoadMainMenu);
            Expect("Splash -> quit confirm", ResolveBack("Splash", false, false, false, false, false, false, false), BackAction.ShowQuit);
            Expect("DashboardScene with front-end, nothing to close", ResolveBack("DashboardScene", false, false, false, false, false, false, true), BackAction.None);

            foreach (var s in EditorBuildSettings.scenes)
            {
                if (!s.enabled) continue;
                string n = Path.GetFileNameWithoutExtension(s.path);
                bool known = Scenes.IsMenu(n) || Scenes.IsMatch(n);
                sb.AppendLine((known ? "ok    " : "note  ") + "scene " + n + (Scenes.IsMatch(n) ? " = match" : Scenes.IsMenu(n) ? " = menu" : " = unclassified (treated as neither; back does nothing)"));
            }

            if (Application.isPlaying)
            {
                if (!Instance) { fail++; sb.AppendLine("FAIL  live: MobileLifecycle instance missing"); }
                else
                {
                    bool popup = HooliganManager.UIKit.Wp15.Wp15Popups.IsOpen;
                    float ts = Time.timeScale;
                    SimulateBack();
                    string scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;
                    sb.AppendLine("live: scene=" + scene + " inMatch=" + InMatch + " popupWasOpen=" + popup + " pausePanelOpen=" + PausePanelOpen + " timeScale " + ts + " -> " + Time.timeScale);
                    if (PausePanelOpen) { SimulateBack(); sb.AppendLine("live: second back " + (PausePanelOpen ? "FAIL panel still open" : "closed the panel, timeScale " + Time.timeScale)); if (PausePanelOpen) fail++; }
                }
            }
            else sb.AppendLine("note  live press skipped (not in Play mode): enter Play mode in a match and run back-check again for the live path");

            Directory.CreateDirectory("Artifacts/NewCity");
            File.WriteAllText("Artifacts/NewCity/back-check.txt", (fail == 0 ? "PASS " : "FAIL ") + DateTime.Now.ToString("s") + "  failures=" + fail + "\n" + sb);
        }
    }
}
#endif
