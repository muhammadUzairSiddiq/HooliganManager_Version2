using System.IO;
using HooliganManager.UIKit.Wp15;
using UnityEditor;
using UnityEngine;

namespace HooliganManager.Frontend.EditorTools
{
    /// <summary>
    /// 24 Dec motion pass: 5-frame strips of UI motion, captured in Play mode from the Game view (ScreenCapture, so overlay UI is in).
    /// Bridge: "motion-strip:menu" (run in Play on MainMenu: the visible Wp15 screen hides, shows again and is shot at
    /// 0.05 / 0.15 / 0.3 / 0.5 / 0.9 s) and "motion-strip:loading" (opens the Hooligan loading screen and shoots it every 0.45 s:
    /// Ken Burns, crossfade, bar sparks, crest flip, tip slide). Output: Artifacts/NewCity/Captures/Motion/{menu,loading}_N.png
    /// plus _motion_strip.txt. Editor only; changes no asset.
    /// </summary>
    public static class Wp15MotionStrip
    {
        static readonly float[] MenuAt = { .05f, .15f, .3f, .5f, .9f };
        static readonly float[] LoadingAt = { .3f, .75f, 1.2f, 1.65f, 2.1f };
        const string Dir = "Artifacts/NewCity/Captures/Motion";

        static double start; static float[] at; static int shot; static string kind; static Wp15Screen screen; static Wp15LoadingScreen loading;

        public static void Begin(string which)
        {
            Directory.CreateDirectory(Dir);
            if (which == "auto") { Wp15MotionAuto.Begin(); return; }
            if (!EditorApplication.isPlaying) { Log("FAIL not in Play mode (enter Play on MainMenu first)"); return; }
            kind = string.IsNullOrEmpty(which) ? "menu" : which.Trim().ToLowerInvariant();
            shot = 0; screen = null; loading = null;
            if (kind == "loading")
            {
                at = LoadingAt;
                loading = Wp15LoadingScreen.Open(false, "A1", "High Street");
                loading.SetProgress(.15f, true); loading.SetProgress(.9f);
            }
            else
            {
                kind = "menu"; at = MenuAt;
                foreach (var s in Object.FindObjectsByType<Wp15Screen>(FindObjectsSortMode.None))
                    if (s.isActiveAndEnabled && !(s is Wp15RtsHud) && !(s is Wp15LoadingScreen)) { screen = s; break; }
                if (!screen) { Log("FAIL no visible Wp15 screen"); return; }
                screen.gameObject.SetActive(false); screen.Show();
            }
            start = EditorApplication.timeSinceStartup;
            EditorApplication.update -= Tick; EditorApplication.update += Tick;
            Log("start " + kind + (screen ? " " + screen.GetType().Name : ""));
        }

        static void Tick()
        {
            if (!EditorApplication.isPlaying) { EditorApplication.update -= Tick; Log("FAIL Play mode ended"); return; }
            if (shot >= at.Length)
            {
                if (EditorApplication.timeSinceStartup - start > at[at.Length - 1] + .5f)
                {
                    EditorApplication.update -= Tick;
                    if (loading) loading.Close();
                    Log("done " + kind + " " + shot + " frames");
                }
                return;
            }
            if (EditorApplication.timeSinceStartup - start < at[shot]) return;
            string path = Dir + "/" + kind + "_" + (shot + 1) + ".png";
            ScreenCapture.CaptureScreenshot(path);
            Log("shot " + path + " t=" + at[shot].ToString("0.00"));
            shot++;
        }

        static void Log(string line)
        {
            Directory.CreateDirectory(Dir);
            File.AppendAllText(Dir + "/_motion_strip.txt", System.DateTime.Now.ToString("HH:mm:ss") + " " + line + "\n");
            Debug.Log("[MotionStrip] " + line);
        }
    }
}
