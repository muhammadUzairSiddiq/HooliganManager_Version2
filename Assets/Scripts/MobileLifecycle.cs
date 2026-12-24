using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace HooliganManager
{
    /// <summary>
    /// Mobile lifecycle in one place (created at startup, survives scene loads):
    ///  - Android back (Input System maps it to Escape): closes the top WP15 popup, else registered handlers, else in a match opens a pause panel
    ///    (Resume / Main menu, never a hard quit), on the main menu a quit confirm. Legacy battle/front-end scenes keep their own Escape handling.
    ///  - App pause / focus loss: autosave and pause the sim (resume panel); on return audio is restored and frame delta is clamped.
    ///  - Application.lowMemory: halves the crowd density tier and unloads unused assets.
    ///  - Screen.sleepTimeout: NeverSleep in a match, system setting in menus.
    ///  - iOS: never above 60 fps (ProMotion 120 Hz would only burn battery); offline start never blocks (PlayFab goes offline, retries later).
    /// </summary>
    public sealed class MobileLifecycle : MonoBehaviour
    {
        /// <summary>The one place scene names live for lifecycle logic.</summary>
        public static class Scenes
        {
            public const string MainMenu = "MainMenu";
            public static readonly string[] Menus = { "Gdpr", "Splash", "Login", MainMenu, "DashboardScene", "Shop" };
            public static readonly string[] MatchExact = { "Gameplay" };
            public static readonly string[] MatchPrefix = { "NewCity_" };
            public static bool IsMenu(string n) { return Array.IndexOf(Menus, n) >= 0; }
            public static bool IsMatch(string n) { if (Array.IndexOf(MatchExact, n) >= 0) return true; foreach (var p in MatchPrefix) if (n.StartsWith(p)) return true; return false; }
        }
        public static MobileLifecycle Instance { get; private set; }
        public static bool PausePanelOpen => Instance && Instance.panel;
        static readonly List<Func<bool>> backHandlers = new List<Func<bool>>();
        /// <summary>Popups and screens register here; the newest handler runs first and returns true when it consumed the back press.</summary>
        public static void PushBack(Func<bool> h) { if (h != null && !backHandlers.Contains(h)) backHandlers.Add(h); }
        public static void RemoveBack(Func<bool> h) { backHandlers.Remove(h); }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Boot()
        {
            if (Instance) return;
            var go = new GameObject("MobileLifecycle") { hideFlags = HideFlags.DontSave };
            DontDestroyOnLoad(go);
            Instance = go.AddComponent<MobileLifecycle>();
        }

        GameObject panel; float savedScale = 1f; bool savedValid; float nextNetCheck; bool wasOffline;

        void Awake()
        {
            Time.maximumDeltaTime = Mathf.Min(Time.maximumDeltaTime, 0.1f);       // a long background/hitch frame must not teleport the sim
            Time.maximumParticleDeltaTime = Mathf.Min(Time.maximumParticleDeltaTime, 0.1f);
            Application.lowMemory += OnLowMemory;
            SceneManager.sceneLoaded += (s, m) => { ApplySleep(); CheckFrameRate(); CloseOnSceneChange(m); MarkScene(s.name); StartCoroutine(ApplyUserSettingsLater()); };
            StartCoroutine(ApplyUserSettingsLater());
            MarkScene("(boot) " + SceneManager.GetActiveScene().name);
            ShaderWarmup.Begin(this);
            ApplySleep();
            if (Application.internetReachability == NetworkReachability.NotReachable) GoOffline();
        }
        void OnDestroy() { Application.lowMemory -= OnLowMemory; }

        // ── scene state ─────────────────────────────────────────────────────
        public static bool InMatch
        {
            get
            {
                for (int i = 0; i < SceneManager.sceneCount; i++)
                {
                    if (Scenes.IsMatch(SceneManager.GetSceneAt(i).name)) return true;
                }
                return false;
            }
        }
        void CloseOnSceneChange(LoadSceneMode mode) { if (mode == LoadSceneMode.Single && panel) { Destroy(panel); panel = null; } }

        // Saved graphics/battery/fps choices win over tier defaults and over scenes that set their own frame rate in Start.
        System.Collections.IEnumerator ApplyUserSettingsLater() { yield return null; yield return null; UserSettings.Reapply(); }

        void ApplySleep() { Screen.sleepTimeout = InMatch ? SleepTimeout.NeverSleep : SleepTimeout.SystemSetting; }

        void CheckFrameRate()
        {
            if (Application.platform != RuntimePlatform.IPhonePlayer) return;
            // ProMotion: Unity's default target on iOS can follow the 120 Hz panel. Hold 30 or 60 only.
            if (Application.targetFrameRate <= 0 || Application.targetFrameRate > 60) Application.targetFrameRate = 60;
            QualitySettings.vSyncCount = 0;
        }

        // ── back button ─────────────────────────────────────────────────────
        void Update()
        {
            var kb = Keyboard.current;
            if (kb != null && kb.escapeKey.wasPressedThisFrame) OnBack();
            if (Time.unscaledTime >= nextNetCheck) { nextNetCheck = Time.unscaledTime + 5f; PollNetwork(); }
            if (panel && !panel.activeSelf && !UIKit.Wp15.Wp15Popups.IsOpen) panel.SetActive(true);   // back from Settings opened by the pause panel
        }

        public enum BackAction { None, CloseQuitPanel, ResumePanel, ClosePopup, Handler, ShowPause, ShowQuit, LoadMainMenu }

        /// <summary>Pure decision table (no side effects) so back-check can assert it. Handlers (legacy battle HUD pause, front-end pages) come after popups.</summary>
        public static BackAction ResolveBack(string scene, bool inMatch, bool panelOpen, bool quitPanel, bool popupOpen, bool handlerWouldConsume, bool settingsOpen, bool frontEndPresent)
        {
            if (panelOpen) return quitPanel ? BackAction.CloseQuitPanel : BackAction.ResumePanel;
            if (popupOpen) return BackAction.ClosePopup;
            if (handlerWouldConsume) return BackAction.Handler;
            if (scene == Scenes.MainMenu) return settingsOpen ? BackAction.None : BackAction.ShowQuit;
            if (inMatch) return BackAction.ShowPause;
            if (Scenes.IsMenu(scene) && scene != "DashboardScene" && !frontEndPresent) return (scene == "Shop" || scene == "Login") ? BackAction.LoadMainMenu : BackAction.ShowQuit;
            return BackAction.None;
        }

        /// <summary>Same path as the hardware back key; used by back-check.</summary>
        public static void SimulateBack() { if (Instance) Instance.OnBack(); }

        void OnBack()
        {
            string scene = SceneManager.GetActiveScene().name;
            // handlers run only when no panel/popup is up; the first that returns true consumed the press
            if (!(panel && panel.activeSelf) && !UIKit.Wp15.Wp15Popups.IsOpen)
                for (int i = backHandlers.Count - 1; i >= 0; i--) { bool used; try { used = backHandlers[i](); } catch (Exception e) { Debug.LogException(e); used = false; } if (used) return; }
            switch (ResolveBack(scene, InMatch, panel && panel.activeSelf, panel && panel.name == "QuitConfirm", UIKit.Wp15.Wp15Popups.IsOpen, false, GameFeedback.SettingsOpen, FindFirstObjectByType<LandscapeFrontEnd>()))
            {
                case BackAction.CloseQuitPanel: ClosePanel(); break;
                case BackAction.ResumePanel: Resume(); break;
                case BackAction.ClosePopup: UIKit.Wp15.Wp15Popups.Close(); break;
                case BackAction.ShowPause: ShowPause(); break;
                case BackAction.ShowQuit: ShowQuitConfirm(); break;
                case BackAction.LoadMainMenu: GameManager.LoadScene(Scenes.MainMenu); break;
            }
        }

        // ── pause / focus ───────────────────────────────────────────────────
        void OnApplicationPause(bool paused) { if (paused) LeaveApp(); else ReturnToApp(); }
        void OnApplicationFocus(bool focus) { if (!focus && !Application.isEditor) LeaveApp(); else if (focus) ReturnToApp(); }

        float lastLeave = -10f;
        void LeaveApp()
        {
            if (Time.unscaledTime - lastLeave < 0.2f) return;
            lastLeave = Time.unscaledTime;
            // Hooligan campaign. Police career and the cloud push already save on pause (PoliceCityMode, CloudSaveService).
            try { GameManager.Save(); } catch (Exception e) { Debug.LogWarning("[MobileLifecycle] autosave: " + e.Message); }
            PlayerPrefs.Save();
            if (InMatch && !panel)
            {
                if (BattlePauseMenuController.instance) { if (!BattlePauseMenuController.instance.IsVisible) BattlePauseMenuController.instance.Show(); }
                else ShowPause();
            }
        }

        void ReturnToApp()
        {
            AudioListener.pause = false;
            AudioListener.volume = GameFeedback.MasterVolume;     // an OS audio interruption can leave the listener muted
            Time.maximumDeltaTime = Mathf.Min(Time.maximumDeltaTime, 0.1f);
            ApplySleep();
            PollNetwork();
        }

        // ── startup timeline + deferred init ─────────────────────────────────
        public static readonly List<string> Timeline = new List<string>();
        static readonly List<Action> afterMenu = new List<Action>();
        static bool menuFrameSeen; static int menuFrame = -1; static float deferStart;
        /// <summary>Runs `a` one frame after the first menu frame is drawn (any scene after Gdpr/Splash/Login), or after 30 s at the latest. Use for SDK init (MAX, ads, store).</summary>
        public static void AfterMenuFrame(Action a)
        {
            if (a == null) return;
            if (menuFrameSeen) { a(); return; }
            afterMenu.Add(a); if (deferStart <= 0f) deferStart = Time.realtimeSinceStartup;
        }
        void MarkScene(string name)
        {
            string line = name + " " + (Time.realtimeSinceStartup * 1000f).ToString("F0") + " ms";
            Timeline.Add(line);
            if (!menuFrameSeen && name != "Gdpr" && name != "Splash" && name != "Login" && !name.StartsWith("(boot)")) menuFrame = Time.frameCount + 1;
            try { System.IO.File.WriteAllText(System.IO.Path.Combine(Application.persistentDataPath, "startup-time.txt"), string.Join("\n", Timeline)); } catch { }
            Debug.Log("[Startup] " + line);
        }
        void LateUpdate()
        {
            bool due = menuFrame > 0 && Time.frameCount >= menuFrame || deferStart > 0f && Time.realtimeSinceStartup - deferStart > 30f;
            if (menuFrameSeen || !due) return;
            menuFrameSeen = true;
            Timeline.Add("deferred init start " + (Time.realtimeSinceStartup * 1000f).ToString("F0") + " ms");
            foreach (var a in afterMenu) { try { a(); } catch (Exception e) { Debug.LogException(e); } }
            afterMenu.Clear();
            Timeline.Add("deferred init done " + (Time.realtimeSinceStartup * 1000f).ToString("F0") + " ms");
            Debug.Log("[Startup] " + string.Join(" | ", Timeline));
        }

        // ── low memory ──────────────────────────────────────────────────────
        void OnLowMemory()
        {
            NewCity.CityCrowd.TierDensity = Mathf.Min(NewCity.CityCrowd.TierDensity, 0.5f);   // drop the crowd density tier
            Resources.UnloadUnusedAssets();
            Debug.LogWarning("[MobileLifecycle] low memory: crowd density halved, unused assets unloaded");
        }

        // ── network ─────────────────────────────────────────────────────────
        void GoOffline()
        {
            wasOffline = true;
            if (Frontend.PlayFabAuthService.State == Frontend.AuthState.SignedOut) Frontend.PlayFabAuthService.GoOffline("No network");
        }
        void PollNetwork()
        {
            bool off = Application.internetReachability == NetworkReachability.NotReachable;
            if (off && !wasOffline) GoOffline();
            else if (!off && wasOffline) { wasOffline = false; Frontend.PlayFabAuthService.TryResume(); }
        }

        // ── panels ──────────────────────────────────────────────────────────
        void ShowPause()
        {
            if (panel) return;
            savedScale = Time.timeScale > 0f ? Time.timeScale : 1f; savedValid = true; Time.timeScale = 0f;
            panel = BuildPanel("PausePanel", "PAUSED", "Resume", Resume, "Main menu", () => { GameManager.Save(); Resume(); GameManager.LoadScene(Scenes.MainMenu); });
            MakeButton(panel.transform, "Settings", Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"), new Vector2(0, -290), () => { panel.SetActive(false); UIKit.Wp15.Wp15Popups.SettingsOpener?.Invoke(); });
        }
        void Resume() { ClosePanel(); if (savedValid) { Time.timeScale = savedScale; savedValid = false; } }
        void ShowQuitConfirm() { if (!panel) panel = BuildPanel("QuitConfirm", "QUIT THE GAME?", "Stay", ClosePanel, "Quit", Application.Quit); }
        void ClosePanel() { if (panel) { Destroy(panel); panel = null; } }

        GameObject BuildPanel(string name, string title, string a, Action onA, string b, Action onB)
        {
            if (!FindFirstObjectByType<EventSystem>())
            {
                var es = new GameObject("EventSystem", typeof(EventSystem), typeof(UnityEngine.InputSystem.UI.InputSystemUIInputModule));
                es.transform.SetParent(transform, false);
            }
            var root = new GameObject(name, typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            root.transform.SetParent(transform, false);
            var cv = root.GetComponent<Canvas>(); cv.renderMode = RenderMode.ScreenSpaceOverlay; cv.sortingOrder = 9000;
            var sc = root.GetComponent<CanvasScaler>(); sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; sc.referenceResolution = new Vector2(1920, 1080); sc.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;   // 24 Dec: one 16:9 rule
            var dim = new GameObject("Dim", typeof(RectTransform), typeof(Image)); dim.transform.SetParent(root.transform, false);
            Stretch(dim.GetComponent<RectTransform>()); dim.GetComponent<Image>().color = new Color(0, 0, 0, 0.7f);
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            Label(root.transform, title, font, 84, new Vector2(0, 170), new Vector2(1200, 140));
            MakeButton(root.transform, a, font, new Vector2(-330, -40), onA);
            MakeButton(root.transform, b, font, new Vector2(330, -40), onB);
            return root;
        }
        static void Stretch(RectTransform r) { r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = r.offsetMax = Vector2.zero; }
        static void Label(Transform p, string text, Font f, int size, Vector2 pos, Vector2 sz)
        {
            var go = new GameObject("Title", typeof(RectTransform), typeof(Text)); go.transform.SetParent(p, false);
            var r = go.GetComponent<RectTransform>(); r.anchoredPosition = pos; r.sizeDelta = sz;
            var t = go.GetComponent<Text>(); t.text = text; t.font = f; t.fontSize = size; t.alignment = TextAnchor.MiddleCenter; t.color = Color.white; t.raycastTarget = false;
        }
        static void MakeButton(Transform p, string text, Font f, Vector2 pos, Action onClick)
        {
            var go = new GameObject(text, typeof(RectTransform), typeof(Image), typeof(Button)); go.transform.SetParent(p, false);
            var r = go.GetComponent<RectTransform>(); r.anchoredPosition = pos; r.sizeDelta = new Vector2(560, 200);   // far above 48 dp
            go.GetComponent<Image>().color = new Color(0.16f, 0.16f, 0.18f, 1f);
            go.GetComponent<Button>().onClick.AddListener(() => onClick());
            Label(go.transform, text.ToUpperInvariant(), f, 64, Vector2.zero, new Vector2(540, 180));
        }
    }
}
