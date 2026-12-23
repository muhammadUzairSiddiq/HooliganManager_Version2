using UnityEngine;
using UnityEngine.SceneManagement;

namespace HooliganManager.UIKit.Wp15
{
    /// <summary>
    /// Runtime glue for WP15 (no scene rebuild needed): after every scene load it shows the WP15 Login / Main Menu on the
    /// right scenes, hides the legacy front-end canvases there, and routes Mode Select (mode:home / mode:away / mode:police).
    /// </summary>
    public static class Wp15Bootstrap
    {
        static bool wired;
        static bool Skip => System.Environment.GetCommandLineArgs().Length > 0 && System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-noWp15") >= 0;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Init()
        {
            if (Skip) return;
            if (!wired) { wired = true; Wp15Router.Requested += OnRoute; SceneManager.sceneLoaded += (s, m) => OnScene(s.name); }
            OnScene(SceneManager.GetActiveScene().name);
            var go = new GameObject("WP15 Bootstrap"); Object.DontDestroyOnLoad(go); go.AddComponent<Runner>();
        }

        /// <summary>Hooks the area loader to the WP15 loading screen (Variant A).</summary>
        sealed class Runner : MonoBehaviour
        {
            HooliganManager.NewCity.AreaLoader hooked; Wp15LoadingScreen screen; float t0;
            void Update()
            {
                var l = HooliganManager.NewCity.AreaLoader.Instance;
                if (l != hooked) { hooked = l; if (l) { l.AreaLoading += OnLoading; l.AreaShown += OnShown; } }
                if (screen) screen.SetProgress(Mathf.Min(.92f, (Time.unscaledTime - t0) / 2.5f));
            }
            void OnLoading(HooliganManager.NewCity.CityAreaId id)
            {
                string code = id.ToString().Split('_')[0]; string area = id.ToString().Contains("_") ? id.ToString().Substring(code.Length + 1) : id.ToString();
                screen = Wp15LoadingScreen.Open(HooliganManager.NewCity.Police.PoliceMode.Active, code, area); t0 = Time.unscaledTime;
            }
            void OnShown(HooliganManager.NewCity.CityArea a) { if (screen) { screen.SetProgress(1f); Wp15LoadingScreen.CloseIfOpen(); screen = null; } }
        }

        static void HideLegacyCanvases()
        {
            foreach (var c in Object.FindObjectsByType<Canvas>(FindObjectsInactive.Include))
                if (c.isRootCanvas && !c.GetComponentInParent<Wp15Screen>(true)) c.enabled = false;
        }

        static void OnScene(string scene)
        {
            if (scene == GameManager.SCENE_MAIN_MENU || scene == "MainMenu")
            {
                HideLegacyCanvases();
                Wp15Screen.Create<Wp15MainMenuScreen>("WP15 MainMenu", 10).Show();
            }
            else if (scene == "Login")
            {
                HideLegacyCanvases();
                Wp15Screen.Create<Wp15LoginScreen>("WP15 Login", 10).Show();
            }
        }

        static bool OnRoute(string action)
        {
            switch (action)
            {
                case "play": Wp15Screen.Create<Wp15ModeSelectScreen>("WP15 ModeSelect", 20).Show(); return true;
                case "mode:home":
                case "mode:away": return Pick(false);
                case "mode:police": return Pick(true);
            }
            return false;
        }

        static bool Pick(bool police)
        {
            var mm = Object.FindFirstObjectByType<MainMenuController>();
            if (!mm) return false;
            if (!mm.Wp15SaveExists(police)) { mm.Wp15Launch(police, true); return true; }
            string what = police ? "career" : "campaign";
            Wp15Popups.Confirm("Saved " + what, "Continue?", "Continue your " + what + ", or start a new one (replaces the save).", police ? "police" : "firm",
                Currency.Cash, 0, "Continue", () => mm.Wp15Launch(police, false),
                () => Wp15Popups.Confirm("New " + what + "?", "Start new", "This replaces your saved " + what + ".", police ? "police" : "firm", Currency.Cash, 0, "New game", () => mm.Wp15Launch(police, true)));
            return true;
        }
    }
}
