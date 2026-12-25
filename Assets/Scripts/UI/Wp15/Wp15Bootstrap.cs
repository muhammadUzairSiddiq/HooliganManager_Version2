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
            var go = new GameObject("WP15 Bootstrap"); Object.DontDestroyOnLoad(go); go.AddComponent<Runner>(); Wp15Sfx.Ensure();   // 24 Dec SFX: voice pool + fight-event sounds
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
            void OnShown(HooliganManager.NewCity.CityArea a)
            {
                if (hooked && hooked.IsLoading) return;   // 24 Dec: another handler already started the next area: the loader stays up
                bool first = screen; if (screen) { screen.SetProgress(1f); Wp15LoadingScreen.CloseIfOpen(); screen = null; }
                if (first && bannerPending) { bannerPending = false; bool p = HooliganManager.NewCity.Police.PoliceMode.Active; Wp15Fx.Banner(p ? "Shift start" : "Matchday " + Mathf.Max(1, GameManager.Data != null ? GameManager.Data.MatchDay : 1), p); }   // 24 Dec flair: banner slam at scene start
            }
        }

        static void HideLegacyCanvases()
        {
            foreach (var c in Object.FindObjectsByType<Canvas>(FindObjectsInactive.Include))
                // 25 Dec: only the canvases that came with this scene. The popup, toast and lesson canvases live across scenes: they were switched off here and
                // every popup after a match was open but invisible (Recruit "did nothing", and the lessons waited for it for ever).
                if (c.isRootCanvas && c.gameObject.scene == SceneManager.GetActiveScene() && !c.GetComponentInParent<Wp15Screen>(true)) c.enabled = false;
        }

        /// <summary>A page to open as soon as the main menu is up: "crew", "recovery", "away", "rankings", "play".</summary>
        public static string PendingPage;
        static void OpenPending()
        {
            var page = PendingPage; PendingPage = null; if (string.IsNullOrEmpty(page)) return;
            if (page == "away") { if (AwayTrips.Open(GameManager.Data)) Wp15AwayScreen.Open(); return; }
            if (page == "recovery") { Wp15CrewScreen.OpenTab(1); return; }
            Wp15Router.Request(page);
        }
        static bool bannerPending;   // 24 Dec flair: one scene-start banner per scene load

        static void OnScene(string scene)
        {
            bannerPending = true;
            if (scene == GameManager.SCENE_MAIN_MENU || scene == "MainMenu")
            {
                HideLegacyCanvases();
                Wp15Screen.Create<Wp15MainMenuScreen>("WP15 MainMenu", 10).Show(); OpenPending();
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
                case "mode:home": Wp15LoadingScreen.NextMode = "home"; return Pick(false);
                case "mode:away":
                    Wp15LoadingScreen.NextMode = "away";
                    if (!GameManager.HasSaveData() || !GameManager.instance) return Pick(false);
                    HooliganManager.NewCity.NewCityHooliganEntry.Request(); GameManager.instance.EnterAwayMode(); return true;   // 25 Dec: straight to the trips (no "replace your campaign?" question)
                case "mode:police": Wp15LoadingScreen.NextMode = "police"; return Pick(true);
            }
            return false;
        }

        static bool Pick(bool police)
        {
            var mm = Object.FindFirstObjectByType<MainMenuController>();
            if (!mm) return false;
            if (!mm.Wp15SaveExists(police)) { mm.Wp15Launch(police, true); return true; }
            mm.Wp15Launch(police, false); return true;   // 25 Dec: PLAY always carries on. A new game is its own small button on the card (Cancel used to lead to "start new")
        }
        /// <summary>The small "New game" button of a mode card.</summary>
        public static void NewGame(bool police)
        {
            var mm = Object.FindFirstObjectByType<MainMenuController>(); if (!mm) return; string what = police ? "career" : "campaign";
            Wp15Popups.Confirm("New " + what + "?", "Start again", "This replaces your saved " + what + ".", police ? "police" : "firm", Currency.Cash, 0, "New game", () => { Wp15LoadingScreen.NextMode = police ? "police" : "home"; mm.Wp15Launch(police, true); });
        }
        public static bool HasSave(bool police) { var mm = Object.FindFirstObjectByType<MainMenuController>(); return mm && mm.Wp15SaveExists(police); }
    }
}
