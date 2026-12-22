using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HooliganManager.NewCity;
using HooliganManager.NewCity.EditorTools;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using PoliceMode = HooliganManager.NewCity.Police.PoliceMode;
using PoliceSave = HooliganManager.NewCity.Police.PoliceSave;

namespace HooliganManager.Frontend.EditorTools
{
    /// <summary>
    /// WP14 entry check (bridge command "frontend-entry"), Play from Gdpr.unity:
    /// 1) first launch shows GDPR, ACCEPT ALL stores consent, Splash -> Login -> MainMenu; a second launch skips GDPR.
    /// 2) menu Hooligan New + Continue and Police New + Continue each really enter the NEW city on A1 (no old-city scene),
    ///    the right mode controller is active and no live character uses a mesh outside Assets/NewCity/.
    /// 3) settings popup if one exists in MainMenu (skipped otherwise).
    /// Isolated campaign + police saves; the consent and NewCityHooligan PlayerPrefs are restored afterwards.
    /// Editor evidence only, no device claim.
    /// </summary>
    [InitializeOnLoad]
    public static class FrontendEntryCheck
    {
        public const string ReportPath = "Artifacts/NewCity/frontend-entry.txt";
        const string Key = "HM.FrontendEntryCheck";
        const string SavePath = "Artifacts/NewCity/frontend-entry-save.json", PolicePath = "Artifacts/NewCity/frontend-entry-police.json";
        static readonly string[] PrefKeys = { "HM.Consent.Choice", "HM.Consent.Ads", "HM.Consent.Analytics", "HM.Consent.Version", "NewCityHooligan" };
        static readonly string[] OldCityScenes = { "Map", "Map1", "Map2", "Map3", "DashboardScene" };
        static readonly NewCityPlayRunner runner;
        static readonly List<string> body = new List<string>();
        static int passed, failed;

        static FrontendEntryCheck()
        {
            runner = new NewCityPlayRunner(Key, Run, Finish) { StartScenePath = "Assets/Scenes/Gdpr.unity", TimeoutSeconds = 900 };
            if (SessionState.GetBool(Key, false)) Isolate();
        }

        static void Isolate()
        {
            SaveDataInLocal.EditorSaveOverride = Path.GetFullPath(SavePath);
            PoliceSave.OverridePath = Path.GetFullPath(PolicePath);
        }

        public static void Begin()
        {
            foreach (var p in new[] { SavePath, SavePath + ".police.json", PolicePath }) if (File.Exists(p)) File.Delete(p);
            // Back up the device prefs this check changes, then start from "first launch".
            foreach (var k in PrefKeys)
            {
                SessionState.SetBool(Key + ".has." + k, PlayerPrefs.HasKey(k));
                SessionState.SetInt(Key + ".val." + k, PlayerPrefs.GetInt(k, 0));
                PlayerPrefs.DeleteKey(k);
            }
            PlayerPrefs.Save();
            Isolate();
            File.WriteAllText(ReportPath, "RUNNING " + DateTime.Now.ToString("s"));
            runner.Begin();
        }

        static void Check(bool ok, string what, string detail = null)
        {
            if (ok) passed++; else failed++;
            body.Add((ok ? "PASS " : "FAIL ") + what + (string.IsNullOrEmpty(detail) ? "" : "  [" + detail + "]"));
        }
        static void Info(string text) => body.Add("     " + text);

        static void Finish(string error)
        {
            SaveDataInLocal.EditorSaveOverride = null; PoliceSave.OverridePath = null;
            foreach (var k in PrefKeys)
            {
                if (SessionState.GetBool(Key + ".has." + k, false)) PlayerPrefs.SetInt(k, SessionState.GetInt(Key + ".val." + k, 0));
                else PlayerPrefs.DeleteKey(k);
            }
            PlayerPrefs.Save();
            if (error != null) { failed++; body.Add("FAIL runner error: " + error); }
            var head = new List<string>
            {
                $"FRONTEND ENTRY {(failed == 0 ? "PASS" : "FAIL")}  ({passed} passed, {failed} failed)  {DateTime.Now:yyyy-MM-dd HH:mm:ss}",
                "Editor Play mode from Assets/Scenes/Gdpr.unity; isolated saves " + SavePath + " and " + PolicePath + "; consent prefs restored. Editor evidence only, no device claim.",
                ""
            };
            File.WriteAllLines(ReportPath, head.Concat(body));
        }

        static string Active => SceneManager.GetActiveScene().name;
        static bool Loaded(string name) { for (int i = 0; i < SceneManager.sceneCount; i++) { var s = SceneManager.GetSceneAt(i); if (s.name == name && s.isLoaded) return true; } return false; }
        static string LoadedList() => string.Join(",", Enumerable.Range(0, SceneManager.sceneCount).Select(i => SceneManager.GetSceneAt(i).name));
        static string A1 => CityAreaCatalog.Get(CityAreaId.A1_MarketStreet).Scene;

        static IEnumerator Run()
        {
            body.Clear(); passed = failed = 0;

            // ── 1. GDPR -> Splash -> Login ──
            Check(Active == "Gdpr" && !ConsentService.Answered, "first launch opens GDPR with no stored consent", Active);
            yield return NewCityPlayRunner.Until(() => FindButton("Accept"), 15);
            foreach (var size in Sizes) yield return CaptureScreen(size.x, size.y, "gdpr", false);   // WP14 step 4 review
            var accept = FindButton("Accept");
            Check(accept, "GDPR shows ACCEPT ALL");
            if (!accept) yield break;
            accept.onClick.Invoke();
            Check(ConsentService.Answered && ConsentService.Choice == ConsentChoice.Accepted && ConsentService.PersonalisedAds, "ACCEPT ALL stores consent (accepted, ads on)", ConsentService.Choice.ToString());
            yield return NewCityPlayRunner.Until(() => Active == "Splash", 15);
            Check(Active == "Splash", "GDPR leads to Splash", Active);
            yield return NewCityPlayRunner.Until(() => Active == "Login" || Active == "MainMenu", 30);
            Check(Active == "Login" || Active == "MainMenu", "Splash leads to Login", Active);
            yield return NewCityPlayRunner.Until(() => Active == "MainMenu", 30);
            Check(Active == "MainMenu", "Login (offline guest) leads to MainMenu", Active);

            // second launch: consent stored, GDPR scene forwards straight to Splash without the popup
            SceneManager.LoadScene("Gdpr");
            yield return NewCityPlayRunner.Until(() => Active == "Gdpr", 10);
            bool popupSeen = false;
            yield return NewCityPlayRunner.Until(() => { popupSeen |= FindButton("Accept"); return Active == "Splash" || Active == "Login"; }, 20);
            Check((Active == "Splash" || Active == "Login") && !popupSeen, "second launch skips the GDPR popup", Active + (popupSeen ? ", popup shown" : ""));
            yield return NewCityPlayRunner.Until(() => Active == "MainMenu", 40);
            Check(Active == "MainMenu", "second launch reaches MainMenu", Active);
            yield return 1f;

            // ── responsive look: MainMenu rendered at two device sizes (overlay canvases moved to a camera for the shot) ──
            foreach (var size in new[] { new Vector2Int(2400, 1080), new Vector2Int(2048, 1536) })
                yield return CaptureScreen(size.x, size.y, "mainmenu", false);
            yield return ScreenShots();

            // ── 3. settings popup (optional) ──
            var menu0 = UnityEngine.Object.FindFirstObjectByType<MainMenuController>(FindObjectsInactive.Include);
            if (menu0 && menu0.settingsBtn) menu0.settingsBtn.AfterClickAnimation.Invoke(); else HooliganManager.UIKit.SettingsPopup.Open();
            yield return .8f;
            var settings = UnityEngine.Object.FindFirstObjectByType<HooliganManager.UIKit.SettingsPopup>();
            Check(settings && settings.gameObject.activeInHierarchy, "MainMenu SETTINGS opens the settings popup", menu0 && menu0.settingsBtn ? "via menu button" : "via SettingsPopup.Open (no menu button)");
            if (settings)
            {
                float before = HooliganManager.UIKit.SettingsService.MusicVolume, target = before > .5f ? .25f : .75f;
                if (settings.musicSlider) settings.musicSlider.value = target;
                Check(Mathf.Abs(HooliganManager.UIKit.SettingsService.MusicVolume - target) < .01f, "settings music slider changes the stored volume", HooliganManager.UIKit.SettingsService.MusicVolume.ToString("0.00"));
                settings.closeButton?.onClick.Invoke(); yield return 1f;
                Check(!settings || !settings.gameObject.activeInHierarchy, "settings CLOSE closes the popup");
                var again = HooliganManager.UIKit.SettingsPopup.Open(); yield return .8f;
                Check(again && again.musicSlider && Mathf.Abs(again.musicSlider.value - target) < .01f, "settings value persists after reopening", again && again.musicSlider ? again.musicSlider.value.ToString("0.00") : "no slider");
                HooliganManager.UIKit.SettingsService.MusicVolume = before;   // restore the editor's setting
                if (again) { again.Close(); yield return 1f; }
            }

            // ── 2. menu entry into the new city ──
            yield return Enter("Hooligan", "New", false);
            yield return Enter("Hooligan", "Continue", false);
            yield return Enter("Police", "New", true);
            yield return Enter("Police", "Continue", true);
        }

        static IEnumerator CaptureScreen(int w, int h, string label, bool world)
        {
            var canvases = UnityEngine.Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None).Where(c => c.isRootCanvas && c.renderMode == RenderMode.ScreenSpaceOverlay && c.gameObject.activeInHierarchy && c.GetComponentsInChildren<UnityEngine.UI.Graphic>().Length > 0).ToList();
            int mask = 0; foreach (var c in canvases) foreach (var t in c.GetComponentsInChildren<Transform>()) mask |= 1 << t.gameObject.layer;
            var rt = new RenderTexture(w, h, 24);
            var cam = new GameObject("ResponsiveShotCam").AddComponent<Camera>();
            cam.targetTexture = rt; cam.clearFlags = world ? CameraClearFlags.Depth : CameraClearFlags.SolidColor; cam.backgroundColor = Color.black; cam.orthographic = true; cam.cullingMask = mask; cam.nearClipPlane = .01f;
            var main = world ? Camera.main : null;
            if (main) { var keep = main.targetTexture; main.targetTexture = rt; main.Render(); main.targetTexture = keep; }   // world first, HUD on top
            var saved = canvases.Select(c => (c, c.sortingOrder)).ToList();
            foreach (var c in canvases) { c.renderMode = RenderMode.ScreenSpaceCamera; c.worldCamera = cam; c.planeDistance = 1f; }
            yield return null; yield return null;
            Canvas.ForceUpdateCanvases();
            cam.Render();
            var prev = RenderTexture.active; RenderTexture.active = rt;
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false); tex.ReadPixels(new Rect(0, 0, w, h), 0, 0); tex.Apply();
            float lit = 0; var px = tex.GetPixels32(); for (int i = 0; i < px.Length; i += 997) lit += px[i].r + px[i].g + px[i].b; lit /= (px.Length / 997f) * 3f;
            Check(lit > 4f, $"capture {label} {w}x{h} is not blank", $"mean {lit:0.0}/255, {canvases.Count} canvases, mask 0x{mask:X}");
            RenderTexture.active = prev;
            string path = $"Artifacts/NewCity/Captures/WP14_{label}_{w}x{h}.png";
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            var small = Scale(tex, w / 3, h / 3);
            File.WriteAllBytes(path, small.EncodeToPNG());
            foreach (var (c, order) in saved) { if (!c) continue; c.renderMode = RenderMode.ScreenSpaceOverlay; c.sortingOrder = order; }
            UnityEngine.Object.Destroy(cam.gameObject); rt.Release(); UnityEngine.Object.Destroy(tex); UnityEngine.Object.Destroy(small);
            Info($"capture {path} ({canvases.Count} canvases, saved at 1/3 size)");
            yield return null;
        }

        static Texture2D Scale(Texture2D src, int w, int h)
        {
            var rt = RenderTexture.GetTemporary(w, h); Graphics.Blit(src, rt);
            var prev = RenderTexture.active; RenderTexture.active = rt;
            var t = new Texture2D(w, h, TextureFormat.RGB24, false); t.ReadPixels(new Rect(0, 0, w, h), 0, 0); t.Apply();
            RenderTexture.active = prev; RenderTexture.ReleaseTemporary(rt); return t;
        }

        static UnityEngine.UI.Button FindButton(string name) =>
            UnityEngine.Object.FindObjectsByType<UnityEngine.UI.Button>(FindObjectsSortMode.None).FirstOrDefault(b => b.name == name && b.isActiveAndEnabled);

        static readonly Vector2Int[] Sizes = { new Vector2Int(2400, 1080), new Vector2Int(2048, 1536) };

        /// <summary>WP14 step 4 review shots from MainMenu: the mode-select cards, the Shop, and the loading cover. Returns to MainMenu.</summary>
        static IEnumerator ScreenShots()
        {
            var menu = UnityEngine.Object.FindFirstObjectByType<MainMenuController>(FindObjectsInactive.Include);
            if (menu && menu.newGameBtn && menu.modeSelectPanel)
            {
                menu.newGameBtn.AfterClickAnimation.Invoke();
                yield return NewCityPlayRunner.Until(() => menu.modeSelectPanel.activeInHierarchy, 5);
                yield return .6f;
                Check(menu.modeSelectPanel.activeInHierarchy, "mode-select cards open from PLAY");
                foreach (var size in Sizes) yield return CaptureScreen(size.x, size.y, "modeselect", false);
                menu.modeBackBtn?.onClick.Invoke();
                yield return .4f;
            }
            else Check(false, "mode-select cards reachable", menu ? "panel or PLAY missing" : "no MainMenuController");

            HooliganManager.UIKit.UiScreenTransition.Load("Shop");
            yield return NewCityPlayRunner.Until(() => Active == "Shop" && !HooliganManager.UIKit.UiScreenTransition.Busy, 30);
            yield return 1f;
            Check(Active == "Shop", "Shop opens through the screen transition", Active);
            if (Active == "Shop") foreach (var size in Sizes) yield return CaptureScreen(size.x, size.y, "shop", false);

            // loading cover: the transition's own LoadingScreen, forced visible for the shot, then hidden again
            var tr = HooliganManager.UIKit.UiScreenTransition.Instance;
            var flags = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
            var group = tr ? tr.GetType().GetField("group", flags)?.GetValue(tr) as CanvasGroup : null;
            var loading = tr ? tr.GetType().GetField("loading", flags)?.GetValue(tr) as HooliganManager.UIKit.LoadingScreen : null;
            Check(group && loading, "loading screen present on the transition");
            if (group && loading)
            {
                float a = group.alpha; group.alpha = 1f; loading.Show(); loading.SetProgress(.62f);
                yield return .5f;
                foreach (var size in Sizes) yield return CaptureScreen(size.x, size.y, "loading", false);
                loading.Hide(); group.alpha = a;
            }
            yield return BackToMenu();
        }

        static IEnumerator BackToMenu()
        {
            if (Active == "MainMenu") yield break;
            SceneManager.LoadScene("MainMenu");
            yield return NewCityPlayRunner.Until(() => Active == "MainMenu" && UnityEngine.Object.FindFirstObjectByType<MainMenuController>(), 60);
            yield return 1.5f;
        }

        static IEnumerator Enter(string mode, string pick, bool police)
        {
            string tag = mode + " " + pick;
            yield return BackToMenu();
            var menu = UnityEngine.Object.FindFirstObjectByType<MainMenuController>(FindObjectsInactive.Include);
            if (!menu || !menu.choicePanel) { Check(false, tag + ": menu ready", Active); yield break; }
            menu.newGameBtn?.AfterClickAnimation.Invoke();
            (police ? menu.policeModeBtn : menu.hooliganModeBtn).onClick.Invoke();
            yield return .3f;
            var btn = pick == "New" ? menu.choiceNewBtn : menu.choiceContinueBtn;
            Check(btn && btn.interactable, tag + ": button available", btn ? (btn.interactable ? "interactable" : "disabled") : "missing");
            if (!btn || !btn.interactable) yield break;
            btn.onClick.Invoke();
            yield return .5f;
            // a "replace your save?" popup on New: take the destructive option (isolated saves only)
            var replace = UnityEngine.Object.FindObjectsByType<UnityEngine.UI.Button>(FindObjectsSortMode.None)
                .FirstOrDefault(b => b.isActiveAndEnabled && (b.GetComponentInChildren<TMPro.TextMeshProUGUI>()?.text ?? "").StartsWith("START NEW"));
            if (replace) { Info(tag + ": confirmed the overwrite popup"); replace.onClick.Invoke(); }

            if (police)
            {
                yield return NewCityPlayRunner.Until(() => PoliceMode.Active && PoliceMode.Op && Loaded(A1), 180);
                Check(PoliceMode.Active && PoliceMode.Op, tag + ": new-city Police mode active with an operation", PoliceMode.LastError);
                Check(Loaded(CityAreaCatalog.PersistentScene) && Loaded(A1), tag + ": NewCity_Persistent + A1 loaded", LoadedList());
                Check(!PoliceCityMode.Active, tag + ": old PoliceCityMode not active");
                Check(File.Exists(PoliceSave.FilePath), tag + ": career save exists (New writes it at start)");
            }
            else
            {
                yield return NewCityPlayRunner.Until(() => NewCityHooligan.Active && NewCityHooligan.Ready && Loaded(A1), 180);
                Check(NewCityHooligan.Active && NewCityHooligan.Ready, tag + ": new-city Hooligan mode active and ready", NewCityHooligan.Stage + (NewCityHooligan.LastError != null ? " / " + NewCityHooligan.LastError : ""));
                Check(Loaded(A1), tag + ": A1 Market Street loaded", LoadedList());
                Check(!PoliceMode.Active, tag + ": Police mode off");
                yield return 3f;
                if (!GameManager.HasSaveData()) { GameManager.Save(); Info(tag + ": campaign saved by the check"); }
            }
            Check(!OldCityScenes.Any(Loaded), tag + ": no old-city scene loaded", LoadedList());
            yield return 2f;
            var old = UnityEngine.Object.FindObjectsByType<SkinnedMeshRenderer>(FindObjectsSortMode.None)
                .Where(r => r.sharedMesh && r.gameObject.activeInHierarchy)
                .Select(r => (r, path: AssetDatabase.GetAssetPath(r.sharedMesh)))
                .Where(x => !string.IsNullOrEmpty(x.path) && !x.path.StartsWith("Assets/NewCity/"))
                .ToList();
            int total = UnityEngine.Object.FindObjectsByType<SkinnedMeshRenderer>(FindObjectsSortMode.None).Length;
            Check(old.Count == 0, tag + ": no live character mesh outside Assets/NewCity/ (runtime old-character scan)",
                old.Count == 0 ? total + " skinned renderers" : string.Join("; ", old.Take(3).Select(x => x.r.name + " <- " + x.path)) + (old.Count > 3 ? " (+" + (old.Count - 3) + ")" : ""));
            yield return 8f;   // 22 Dec: let directors, crowd and HUD spawn, then scan world UI + every character source
            var scan = NewCityWorldScan.Scan();
            File.AppendAllLines(NewCityWorldScan.Report, new[] { $"{DateTime.Now:s} frontend-entry {tag}: world UI {scan.ui}, old characters {scan.chars}" }.Concat(scan.lines));
            Check(scan.ui == 0, tag + ": no 3D world-space UI (TMP 3D, TextMesh, world canvas, sprite pins, lines; rings/arrow allowed)", scan.ui + " found, see world-scan.txt");
            Check(scan.chars == 0, tag + ": no old character (animator avatar, skinned mesh, crowd library, squad face atlas)", scan.chars + " found, see world-scan.txt");
            if (pick == "New")   // responsive look at the in-game HUD (world + overlay HUD)
                foreach (var size in new[] { new Vector2Int(2400, 1080), new Vector2Int(2048, 1536) })
                    yield return CaptureScreen(size.x, size.y, "hud-" + mode.ToLowerInvariant(), true);
        }
    }
}
