#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using HooliganManager.UIKit.Wp15;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace HooliganManager.Frontend.EditorTools
{
    /// <summary>
    /// 23 Dec: the WP14 responsive maths (ResponsiveCheck.Measure: text/buttons inside the synthetic safe area, buttons not overlapping)
    /// applied to the WP15 screens built in an empty scene at 1672x941, 2400x1080, 2778x1284 and 2048x1536.
    /// Bridge "responsive-wp15", report Artifacts/NewCity/responsive-wp15.txt. Layout maths only; not a device or visual check.
    /// </summary>
    public static class ResponsiveCheckWp15
    {
        static readonly Vector2Int[] Sizes = { new Vector2Int(1672, 941), new Vector2Int(2400, 1080), new Vector2Int(2778, 1284), new Vector2Int(2048, 1536) };

        public static void Run()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) { Debug.LogError("[ResponsiveWp15] Stop Play mode first."); return; }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var measure = typeof(ResponsiveCheck).GetMethod("Measure", BindingFlags.NonPublic | BindingFlags.Static);
            var sb = new StringBuilder("WP15 RESPONSIVE CHECK " + DateTime.Now.ToString("yyyy-MM-dd HH:mm") + "\n"); int pass = 0, fail = 0, warn = 0;
            var screens = new List<(string name, Action build)>
            {
                ("MainMenu", () => Wp15Screen.Create<Wp15MainMenuScreen>("T MainMenu", 10).Show()),
                ("ModeSelect", () => Wp15Screen.Create<Wp15ModeSelectScreen>("T ModeSelect", 10).Show()),
                ("Login", () => Wp15Screen.Create<Wp15LoginScreen>("T Login", 10).Show()),
                ("Loading", () => Wp15LoadingScreen.Open(false, "A1", "Market Street")),
                ("Shop daily", () => Wp15ShopScreen.Open("daily")),
                ("Shop gems", () => Wp15ShopScreen.Open("gems")),
                ("HUD Hooligan", () => Wp15RtsHud.Create(Wp15HudMode.Hooligan)),
                ("HUD Police", () => Wp15RtsHud.Create(Wp15HudMode.Police)),
                ("Result victory", () => Wp15Result.Show(new Wp15ResultSpec { victory = true, mode = Wp15HudMode.Hooligan, title = "VICTORY", subtitle = "Market Street held", stats = new[] { ("Arrests", "4"), ("Time", "12:40") }, onContinue = () => { } })),
                ("Result defeat", () => Wp15Result.Show(new Wp15ResultSpec { victory = false, mode = Wp15HudMode.Police, title = "SHIFT FAILED", subtitle = "Order lost", stats = new[] { ("Arrests", "0") }, onContinue = () => { } })),
            };
            foreach (var (name, build) in screens)
            {
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                try { build(); }
                catch (Exception e) { warn++; sb.AppendLine($"WARN  {name}: could not build in edit mode ({e.GetType().Name}: {e.Message.Split('\n')[0]})"); continue; }
                foreach (var size in Sizes)
                {
                    float aspect = size.x / (float)size.y, ix = aspect > 1.9f ? size.x * .027f : 0f, iy = aspect > 1.9f ? size.y * .04f : size.y * .02f;
                    HooliganManager.UIKit.SafeAreaFitter.DebugScreen = size; HooliganManager.UIKit.SafeAreaFitter.DebugSafe = new Rect(ix, iy, size.x - 2 * ix, size.y - iy);
                    foreach (var fit in UnityEngine.Object.FindObjectsByType<HooliganManager.UIKit.SafeAreaFitter>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)) fit.Apply();
                    var findings = (List<string>)measure.Invoke(null, new object[] { size });
                    HooliganManager.UIKit.SafeAreaFitter.DebugScreen = null; HooliganManager.UIKit.SafeAreaFitter.DebugSafe = null;
                    string label = $"{name} @ {size.x}x{size.y}";
                    if (findings.Count == 0) { pass++; sb.AppendLine("PASS  " + label); }
                    else { fail++; sb.AppendLine("FAIL  " + label); foreach (var f in findings.Take(8)) sb.AppendLine("        " + f); }
                }
            }
            sb.AppendLine($"\nRESULT: {pass} pass / {fail} fail / {warn} not buildable in edit mode");
            Directory.CreateDirectory("Artifacts/NewCity"); File.WriteAllText("Artifacts/NewCity/responsive-wp15.txt", sb.ToString());
        }
    }
}
#endif
