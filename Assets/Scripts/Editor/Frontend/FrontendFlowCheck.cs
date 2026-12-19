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

namespace HooliganManager.Frontend.EditorTools
{
    /// <summary>
    /// WP14 front-end flow check (bridge command "frontend-flow"): Play from Login, offline guest sign-in to MainMenu,
    /// Hooligan and Police mode select open the New/Continue panel, SHOP loads Shop.unity, its back button returns to
    /// MainMenu. Never presses New or Continue, so no campaign starts. Isolated save (Artifacts/NewCity/frontend-save.json,
    /// absent on purpose: Continue must be disabled). Editor evidence only, no device claim.
    /// </summary>
    [InitializeOnLoad]
    public static class FrontendFlowCheck
    {
        public const string ReportPath = "Artifacts/NewCity/frontend-flow.txt";
        const string Key = "HM.FrontendFlowCheck", SavePath = "Artifacts/NewCity/frontend-save.json";
        static readonly NewCityPlayRunner runner;
        static readonly List<string> body = new List<string>();
        static int passed, failed;

        static FrontendFlowCheck()
        {
            runner = new NewCityPlayRunner(Key, Run, Finish) { StartScenePath = "Assets/Scenes/Login.unity", TimeoutSeconds = 240 };
            if (SessionState.GetBool(Key, false)) SaveDataInLocal.EditorSaveOverride = Path.GetFullPath(SavePath);
        }

        public static void Begin()
        {
            foreach (var p in new[] { SavePath, SavePath + ".police.json" }) if (File.Exists(p)) File.Delete(p);
            SaveDataInLocal.EditorSaveOverride = Path.GetFullPath(SavePath);
            File.WriteAllText(ReportPath, "RUNNING " + DateTime.Now.ToString("s"));
            runner.Begin();
        }

        static void Check(bool ok, string what, string detail = null)
        {
            if (ok) passed++; else failed++;
            body.Add((ok ? "PASS " : "FAIL ") + what + (string.IsNullOrEmpty(detail) ? "" : "  [" + detail + "]"));
        }

        static void Finish(string error)
        {
            SaveDataInLocal.EditorSaveOverride = null;
            if (error != null) { failed++; body.Add("FAIL runner error: " + error); }
            var head = new List<string>
            {
                $"FRONTEND FLOW {(failed == 0 ? "PASS" : "FAIL")}  ({passed} passed, {failed} failed)  {DateTime.Now:yyyy-MM-dd HH:mm:ss}",
                "Editor Play mode from Assets/Scenes/Login.unity, isolated save " + SavePath + " (absent). Editor evidence only, no device claim.",
                ""
            };
            File.WriteAllLines(ReportPath, head.Concat(body));
        }

        static string Active => SceneManager.GetActiveScene().name;

        static IEnumerator Run()
        {
            body.Clear(); passed = failed = 0;
            Check(Active == "Login", "Play starts on Login", Active);
            yield return NewCityPlayRunner.Until(() => Active == "MainMenu", 30);
            Check(Active == "MainMenu", "offline guest sign-in leads to MainMenu", Active);
            yield return 1.5f;

            var menu = UnityEngine.Object.FindFirstObjectByType<MainMenuController>(FindObjectsInactive.Include);
            Check(menu, "MainMenuController present");
            if (!menu) yield break;
            Check(menu.modeSelectPanel && menu.choicePanel && menu.hooliganModeBtn && menu.policeModeBtn && menu.shopBtn, "front-end panels and SHOP button wired by the builder");
            Check(menu.accountLabel && !string.IsNullOrEmpty(menu.accountLabel.text), "account line shows the sign-in state", menu.accountLabel ? menu.accountLabel.text : "none");
            if (!menu.modeSelectPanel || !menu.choicePanel) yield break;

            menu.newGameBtn?.AfterClickAnimation.Invoke();
            yield return 0.5f;
            Check(menu.modeSelectPanel.activeInHierarchy, "PLAY opens CHOOSE YOUR SIDE");

            menu.hooliganModeBtn.onClick.Invoke();
            yield return 0.3f;
            Check(menu.choicePanel.activeInHierarchy && menu.choiceHeading && menu.choiceHeading.text == "HOOLIGAN MODE", "Hooligan opens its New/Continue panel", menu.choiceHeading ? menu.choiceHeading.text : "");
            Check(menu.choiceContinueBtn && !menu.choiceContinueBtn.interactable, "Hooligan Continue disabled without a save");
            menu.choiceBackBtn.onClick.Invoke();
            yield return 0.3f;
            Check(menu.modeSelectPanel.activeInHierarchy && !menu.choicePanel.activeInHierarchy, "CHOOSE SIDE returns to mode select");

            menu.policeModeBtn.onClick.Invoke();
            yield return 0.3f;
            Check(menu.choicePanel.activeInHierarchy && menu.choiceHeading.text == "POLICE MODE", "Police opens its New/Continue panel", menu.choiceHeading.text);
            Check(!menu.choiceContinueBtn.interactable, "Police Continue disabled without a career save");
            menu.choiceBackBtn.onClick.Invoke();
            menu.modeBackBtn.onClick.Invoke();
            yield return 0.3f;
            Check(!menu.modeSelectPanel.activeInHierarchy, "BACK closes mode select");

            menu.shopBtn.onClick.Invoke();
            yield return NewCityPlayRunner.Until(() => Active == "Shop", 20);
            Check(Active == "Shop", "SHOP loads the Shop scene", Active);
            yield return 1f;
            var shop = UnityEngine.Object.FindFirstObjectByType<ShopController>(FindObjectsInactive.Include);
            Check(shop, "ShopController present in Shop");
            var back = UnityEngine.Object.FindFirstObjectByType<ShopBackButton>(FindObjectsInactive.Include);
            Check(back, "Shop back button present");
            if (back) back.GetComponent<UnityEngine.UI.Button>()?.onClick.Invoke();
            yield return NewCityPlayRunner.Until(() => Active == "MainMenu", 20);
            Check(Active == "MainMenu", "Shop back returns to MainMenu", Active);

            var purchases = UnityEngine.Object.FindObjectsByType<GamePurchasesService>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            Check(purchases.Length == 0, "legacy GamePurchasesService not created by the menu/shop flow", purchases.Length.ToString());
            Check(!File.Exists(SavePath), "no campaign save written by the flow");
        }
    }
}
