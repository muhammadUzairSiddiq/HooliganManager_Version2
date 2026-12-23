#if UNITY_EDITOR
// Bridge: startup-time. Reads the startup timeline written by MobileLifecycle (in memory when playing, else persistentDataPath/startup-time.txt from
// the last play session) and reports Splash -> first menu frame and when the deferred SDK init started. How to use: open Splash, press Play,
// wait for the main menu, then run startup-time (Play mode or after stopping). Editor numbers are NOT device numbers; budget on device: menu <= 6 s from launch.
using System;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;

namespace HooliganManager.NewCity.EditorTools
{
    public static class NewCityStartupCheck
    {
        public static bool Handles(string c) => c == "startup-time";

        public static void Run(string command)
        {
            string[] lines;
            string src;
            if (Application.isPlaying) { lines = MobileLifecycle.Timeline.ToArray(); src = "live"; }
            else
            {
                string p = Path.Combine(Application.persistentDataPath, "startup-time.txt");
                lines = File.Exists(p) ? File.ReadAllLines(p) : new string[0]; src = p;
            }
            var sb = new StringBuilder();
            double Ms(string l) { var t = l.Split(' '); for (int i = t.Length - 1; i > 0; i--) if (t[i] == "ms") return double.Parse(t[i - 1]); return -1; }
            string firstMenu = lines.FirstOrDefault(l => !l.StartsWith("(boot)") && !l.StartsWith("Gdpr") && !l.StartsWith("Splash") && !l.StartsWith("Login") && !l.StartsWith("deferred"));
            string init = lines.FirstOrDefault(l => l.StartsWith("deferred init start"));
            string initDone = lines.FirstOrDefault(l => l.StartsWith("deferred init done"));
            string verdict = lines.Length == 0 ? "NO DATA (play from Splash first)" : firstMenu == null ? "INCOMPLETE (menu not reached)" : Ms(firstMenu) <= 6000 ? "PASS (informational in editor)" : "OVER 6 s budget";
            sb.AppendLine("STARTUP TIME " + DateTime.Now.ToString("s") + "  source=" + src + "  verdict=" + verdict);
            if (firstMenu != null) sb.AppendLine("first menu frame: " + firstMenu);
            if (init != null && firstMenu != null) sb.AppendLine("SDK init began " + (Ms(init) - Ms(firstMenu)).ToString("F0") + " ms after the menu scene loaded, took " + (initDone != null ? (Ms(initDone) - Ms(init)).ToString("F0") : "?") + " ms");
            sb.AppendLine(); foreach (var l in lines) sb.AppendLine("  " + l);
            Directory.CreateDirectory("Artifacts/NewCity");
            File.WriteAllText("Artifacts/NewCity/startup-time.txt", sb.ToString());
        }
    }
}
#endif
