using System.Collections;
using System.IO;
using HooliganManager.NewCity.EditorTools;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace HooliganManager.Frontend.EditorTools
{
    /// <summary>25 Dec: bridge "motion-strip:auto" = enters Play from the persistent start scene, waits for the MainMenu and records the menu strip and the loading strip
    /// (Wp15MotionStrip, 5 frames each) into Artifacts/NewCity/Captures/Motion/. The victory strip comes from gp-shots:home (victory_1..5). Editor only.</summary>
    [InitializeOnLoad]
    public static class Wp15MotionAuto
    {
        static readonly NewCityPlayRunner runner;
        static Wp15MotionAuto() { runner = new NewCityPlayRunner("HM.MotionAuto", Run, Finish) { TimeoutSeconds = 240 }; }

        public static void Begin() { Directory.CreateDirectory("Artifacts/NewCity/Captures/Motion"); runner.Begin(); }

        static IEnumerator Run()
        {
            yield return NewCityPlayRunner.Until(() => SceneManager.GetActiveScene().name == "MainMenu", 60);
            yield return NewCityPlayRunner.Until(() => { foreach (var s in Object.FindObjectsByType<HooliganManager.UIKit.Wp15.Wp15Screen>(FindObjectsSortMode.None)) if (s.isActiveAndEnabled && !(s is HooliganManager.UIKit.Wp15.Wp15RtsHud) && !(s is HooliganManager.UIKit.Wp15.Wp15LoadingScreen)) return true; return false; }, 40);
            yield return 2f;
            Wp15MotionStrip.Begin("menu");
            yield return 6f;
            Wp15MotionStrip.Begin("loading");
            yield return 8f;
        }

        static void Finish(string error)
        {
            File.AppendAllText("Artifacts/NewCity/Captures/Motion/_motion_strip.txt", System.DateTime.Now.ToString("HH:mm:ss") + " auto " + (error ?? "ok") + "\n");
            Directory.CreateDirectory("Artifacts/NewCity");
            File.WriteAllText("Artifacts/NewCity/Captures/Motion/_auto.txt", "DONE " + (error ?? "ok"));
        }
    }
}
