#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using HooliganManager.UIKit.Wp15;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace HooliganManager.Frontend.EditorTools
{
    /// <summary>
    /// 23 Dec client screenshot set, edit-mode part (bridge "wp15-shots"): builds the WP15 front-end screens in an empty scene and renders
    /// every canvas through a camera into Artifacts/NewCity/Captures/Client_23Dec/NN_name.png at 2400x1080. Same scaler maths as
    /// ResponsiveCheck. Layout view only: entry animations are skipped (final state), no live data.
    /// </summary>
    public static class Wp15Shots
    {
        const string Dir = "Artifacts/NewCity/Captures/Client_23Dec/";
        static Vector2Int Size = new Vector2Int(2400, 1080);
        /// <summary>24 Dec: every shot also at 2048x1536 (iPad 4:3) into Client_23Dec/2048x1536/.</summary>
        static readonly Vector2Int[] Sizes = { new Vector2Int(2400, 1080), new Vector2Int(2048, 1536), new Vector2Int(1920, 1080) };   // 24 Dec: + 1920x1080 (layout audit)

        public static void Run()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) { Debug.LogError("[Wp15Shots] Stop Play mode first."); return; }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Directory.CreateDirectory(Dir);
            var log = new List<string>();
            var list = new List<(string name, Action build)>
            {
                ("04_main_menu", () => Wp15Screen.Create<Wp15MainMenuScreen>("S MainMenu", 10).Show()),
                ("05_mode_select", () => Wp15Screen.Create<Wp15ModeSelectScreen>("S ModeSelect", 10).Show()),
                ("04b_main_menu_career_H3_P2", () => { CareerLevels(log, 3, 2); Wp15Screen.Create<Wp15MainMenuScreen>("S MainMenu", 10).Show(); }),   // 24 Dec: career strips mid-career
                ("05b_mode_select_career_H3_P2", () => { CareerLevels(log, 3, 2); Wp15Screen.Create<Wp15ModeSelectScreen>("S ModeSelect", 10).Show(); }),
                ("15_level_complete_hooligan_L3", () => Wp15LevelBanner.Show(PlayerProgression.Mode.Hooligan, 3)),
                ("15b_level_complete_police_L2", () => Wp15LevelBanner.Show(PlayerProgression.Mode.Police, 2)),
                ("03_login", () => Wp15Screen.Create<Wp15LoginScreen>("S Login", 10).Show()),
                ("01_loading_home", () => Wp15LoadingScreen.Open(false, "A1", "Market Street")),
                ("01b_loading_police", () => Wp15LoadingScreen.Open(true, "A3", "Civic Square")),
                ("06_shop_daily", () => Wp15ShopScreen.Open("daily")),
                ("07_shop_gems", () => Wp15ShopScreen.Open("gems")),
                ("07b_shop_items", () => Wp15ShopScreen.Open("items")),
                ("08_settings", () => Wp15Router.Request("settings")),
                ("08b_settings_graphics", () => Wp15Popups.SettingsPro(1)),
                ("08c_settings_controls", () => Wp15Popups.SettingsPro(2)),
                ("08d_settings_account", () => Wp15Popups.SettingsPro(3)),
                ("08e_settings_privacy", () => Wp15Popups.SettingsPro(4)),
                ("08f_settings_about", () => Wp15Popups.SettingsPro(5)),
                ("12_result_matchday_victory", () => Wp15Result.Show(new Wp15ResultSpec { victory = true, mode = Wp15HudMode.Hooligan, title = "MATCHDAY WON", subtitle = "Stadium Quarter held", stats = new[] { ("Pushes held", "2"), ("Crew standing", "9/10"), ("Time", "12:40") }, onContinue = () => { } })),
                ("14_result_police_endshift", () => Wp15Result.Show(new Wp15ResultSpec { victory = true, mode = Wp15HudMode.Police, title = "SHIFT COMPLETE", subtitle = "Order kept", stats = new[] { ("Arrests", "4"), ("Injuries", "0") }, onContinue = () => { } })),
                ("02_gdpr", () => GdprPopup.Show()),   // 24 Dec: consent screen, crew / missions / ranks pages in the theme
                ("16_crew", () => Wp15CrewScreen.Open()),   // 24 Dec mockups 09-11: the new Floodlit pages (not the old DashboardScene UI)
                ("16b_crew_empty", () => { CrewEmpty(log); Wp15CrewScreen.Open(); }),
                ("17_missions", () => Wp15MissionsScreen.Open(0)),
                ("17b_missions_campaign", () => Wp15MissionsScreen.Open(1)),
                ("17c_missions_firm", () => Wp15MissionsScreen.Open(2)),
                ("18_ranks", () => Wp15RanksScreen.Open()),
                ("19_profile", () => Wp15ProfileScreen.Open()),   // 25 Dec profile page
                ("09_hud_hooligan_empty", () => Wp15RtsHud.Create(Wp15HudMode.Hooligan)),
                ("11_hud_police_empty", () => Wp15RtsHud.Create(Wp15HudMode.Police)),
            };
            foreach (var (name, build) in list)
            {
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                try { build(); Canvas.ForceUpdateCanvases(); foreach (var sz in Sizes) { Size = sz; Render(name, log); } Size = Sizes[0]; }
                catch (Exception e) { log.Add($"FAIL {name}: {e.GetType().Name}: {e.Message.Split('\n')[0]}"); }
            }
            CareerRestore();
            File.WriteAllLines(Dir + "_edit_mode_shots.txt", log);
        }

        /// <summary>The empty-crew state needs a save without lads; edit-mode shots usually have no save, which shows it anyway.</summary>
        static void CrewEmpty(List<string> log) { if (GameManager.Data != null && GameManager.Data.RecruitedAgents != null && GameManager.Data.RecruitedAgents.Count > 0) log.Add("NOTE 16b: the save has lads, so the shot shows the cards"); }

        // 24 Dec career shots: a mid-career state (no events, no save), restored after the run
        static bool careerSet, keepUnlockAll; static int keepH, keepP;
        static void CareerLevels(List<string> log, int hooligan, int police)
        {
            if (GameManager.Data == null) { log.Add("NOTE career shots: no PlayerData in edit mode, strips show MAX"); return; }
            if (!careerSet) { careerSet = true; keepUnlockAll = PlayerProgression.UnlockAll; keepH = PlayerProgression.Level(PlayerProgression.Mode.Hooligan); keepP = PlayerProgression.Level(PlayerProgression.Mode.Police); }
            PlayerProgression.UnlockAll = false;
            PlayerProgression.SetLevel(PlayerProgression.Mode.Hooligan, hooligan); PlayerProgression.SetLevel(PlayerProgression.Mode.Police, police);
        }
        static void CareerRestore()
        {
            if (!careerSet) return; careerSet = false;
            PlayerProgression.SetLevel(PlayerProgression.Mode.Hooligan, keepH); PlayerProgression.SetLevel(PlayerProgression.Mode.Police, keepP);
            PlayerProgression.UnlockAll = keepUnlockAll;
        }

        static void Render(string name, List<string> log)
        {
            var camGo = new GameObject("ShotCam", typeof(Camera)); var cam = camGo.GetComponent<Camera>();
            var rt = new RenderTexture(Size.x, Size.y, 24); cam.targetTexture = rt; cam.orthographic = true; cam.orthographicSize = Size.y / 2f;
            cam.nearClipPlane = .01f; cam.farClipPlane = 100f; cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(.08f, .09f, .11f);
            camGo.transform.position = new Vector3(0, 0, -10);
            float aspect = Size.x / (float)Size.y, ix = aspect > 1.9f ? Size.x * .027f : 0f, iy = aspect > 1.9f ? Size.y * .04f : Size.y * .02f;
            HooliganManager.UIKit.SafeAreaFitter.DebugScreen = Size; HooliganManager.UIKit.SafeAreaFitter.DebugSafe = new Rect(ix, iy, Size.x - 2 * ix, Size.y - iy);
            foreach (var canvas in UnityEngine.Object.FindObjectsByType<Canvas>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (!canvas.isRootCanvas) continue;
                var scaler = canvas.GetComponent<CanvasScaler>(); float factor = 1f;
                if (scaler && scaler.uiScaleMode == CanvasScaler.ScaleMode.ScaleWithScreenSize)
                {
                    float sx = Size.x / scaler.referenceResolution.x, sy = Size.y / scaler.referenceResolution.y;
                    factor = scaler.screenMatchMode == CanvasScaler.ScreenMatchMode.Expand ? Mathf.Min(sx, sy) : scaler.screenMatchMode == CanvasScaler.ScreenMatchMode.Shrink ? Mathf.Max(sx, sy)
                        : Mathf.Pow(2f, Mathf.Lerp(Mathf.Log(sx, 2f), Mathf.Log(sy, 2f), scaler.matchWidthOrHeight));
                }
                if (scaler) scaler.enabled = false;
                canvas.renderMode = RenderMode.ScreenSpaceCamera; canvas.worldCamera = cam; canvas.planeDistance = 1f; canvas.scaleFactor = factor;
            }
            foreach (var f in UnityEngine.Object.FindObjectsByType<HooliganManager.UIKit.SafeAreaFitter>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)) f.Apply();
            foreach (var g in UnityEngine.Object.FindObjectsByType<CanvasGroup>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)) if (g.alpha < 1f && g.alpha > 0f) g.alpha = 1f;
            Canvas.ForceUpdateCanvases(); cam.Render();
            var prev = RenderTexture.active; RenderTexture.active = rt;
            var tex = new Texture2D(Size.x, Size.y, TextureFormat.RGB24, false); tex.ReadPixels(new Rect(0, 0, Size.x, Size.y), 0, 0); tex.Apply();
            RenderTexture.active = prev;
            string dir = Size.x == 2400 ? Dir : Dir + Size.x + "x" + Size.y + "/"; Directory.CreateDirectory(dir);
            File.WriteAllBytes(dir + name + ".png", tex.EncodeToPNG());
            HooliganManager.UIKit.SafeAreaFitter.DebugScreen = null; HooliganManager.UIKit.SafeAreaFitter.DebugSafe = null;
            UnityEngine.Object.DestroyImmediate(tex); rt.Release(); UnityEngine.Object.DestroyImmediate(rt); UnityEngine.Object.DestroyImmediate(camGo);
            log.Add("OK " + name + " " + Size.x + "x" + Size.y);
        }
    }
}
#endif
