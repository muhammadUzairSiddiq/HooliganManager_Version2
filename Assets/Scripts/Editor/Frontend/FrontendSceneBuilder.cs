#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using HooliganManager.Frontend;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace HooliganManager.Frontend.EditorTools
{
    /// <summary>
    /// Builds Assets/Scenes/Login.unity, wires the Hooligan/Police mode-select and New/Continue panels into
    /// Assets/Scenes/MainMenu.unity (existing uGUI "Landscape" style: LandscapeUI), creates an EMPTY PlayFabConfig
    /// and sets the build order Login, MainMenu, then the rest. Menu: Hooligan > Front-end > Build.
    /// Idempotent: re-running replaces its own objects only. Never touches saves or backend ids.
    /// </summary>
    public static class FrontendSceneBuilder
    {
        const string LoginPath = "Assets/Scenes/Login.unity", MenuPath = "Assets/Scenes/MainMenu.unity";
        const string ConfigPath = "Assets/Resources/PlayFabConfig.asset";

        [MenuItem("Hooligan/Front-end/Build Login + wire Main Menu + build order")]
        public static void BuildAll()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) { Debug.LogError("[Frontend] Stop Play mode first."); return; }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EnsureConfig();
            BuildLogin();
            WireMainMenu();
            SetBuildOrder();
            AssetDatabase.SaveAssets();
            Debug.Log("[Frontend] Login scene built, MainMenu wired, build order set.");
        }

        static void EnsureConfig()
        {
            if (AssetDatabase.LoadAssetAtPath<PlayFabConfig>(ConfigPath)) return;
            Directory.CreateDirectory("Assets/Resources");
            AssetDatabase.CreateAsset(ScriptableObject.CreateInstance<PlayFabConfig>(), ConfigPath);   // titleId left empty on purpose
        }

        // ── Login scene ────────────────────────────────────────────────────
        static void BuildLogin()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var cam = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener)).GetComponent<Camera>();
            cam.tag = "MainCamera"; cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = LandscapeUI.Ink; cam.orthographic = true;
            var canvasGo = new GameObject("Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            var canvas = canvasGo.GetComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            LandscapeUI.ConfigureLandscapeScaler(canvasGo.GetComponent<CanvasScaler>());
            AddEventSystem();

            HooliganManager.UIKit.ResponsiveLayout.Backdrop(canvasGo.transform, LandscapeUI.Ink);   // WP14 req 7: bleeds edge to edge
            var root = HooliganManager.UIKit.ResponsiveLayout.FindOrCreateFrame(canvasGo.transform);   // SafeArea > Frame, centred on every aspect
            var art = Resources.Load<Texture2D>("M2Presentation/MainMenuBackground");
            if (art) { var artRect = LandscapeUI.Rect("Artwork", canvasGo.transform, 0, 0, 1600, 900); LandscapeUI.Stretch(artRect); artRect.SetSiblingIndex(1); var raw = artRect.gameObject.AddComponent<RawImage>(); raw.texture = art; raw.raycastTarget = false; raw.color = new Color(1, 1, 1, .55f); }
            LandscapeUI.Panel("Card", root, 500, 190, 600, 520, true);
            LandscapeUI.Text("Title", root, "HOOLIGAN MANAGER", 500, 215, 600, 70, 44, LandscapeUI.White, true, TextAlignmentOptions.Center);
            var status = LandscapeUI.Text("Status", root, "SIGNING IN…", 520, 300, 560, 44, 24, LandscapeUI.Gold, true, TextAlignmentOptions.Center);
            var guest = LandscapeUI.Button("Guest", root, "PLAY AS GUEST", 600, 370, 400, 70, "green");
            var emailPanel = LandscapeUI.Rect("EmailPanel", root, 540, 460, 520, 150);
            var email = Input(emailPanel, "Email", "email address", 0, 0, 520, 52, false);
            var pass = Input(emailPanel, "Password", "password", 0, 62, 520, 52, true);
            var emailBtn = LandscapeUI.Button("EmailSignIn", root, "SIGN IN WITH EMAIL", 600, 580, 400, 56, "dark");
            var skip = LandscapeUI.Button("Skip", root, "CONTINUE OFFLINE", 640, 650, 320, 44, "outline");
            var note = LandscapeUI.Text("Note", root, "Guest play keeps your saves on this device.", 520, 700, 560, 30, 18, LandscapeUI.Muted, false, TextAlignmentOptions.Center);

            HooliganManager.UIKit.ResponsiveLayout.AnchorChildren(root, null, .5f);   // everything on the Login card stays centred
            var host = new GameObject("LoginController").AddComponent<LoginController>();
            host.nextScene = "MainMenu"; host.statusText = status; host.guestButton = guest; host.emailButton = emailBtn; host.skipButton = skip;
            host.emailPanel = emailPanel.gameObject; host.emailField = email; host.passwordField = pass;
            AddMotion(root, guest);
            EditorSceneManager.SaveScene(scene, LoginPath);
        }

        /// <summary>WP14 motion: press wobble on every button under root; shine sweep on the key buttons.</summary>
        public static void AddMotion(Transform root, params Component[] shine)
        {
            if (root)
                foreach (var b in root.GetComponentsInChildren<Button>(true))
                    if (!b.GetComponent<HooliganManager.UIKit.UiPressWobble>()) b.gameObject.AddComponent<HooliganManager.UIKit.UiPressWobble>();
            foreach (var c in shine)
                if (c && !c.GetComponent<HooliganManager.UIKit.UiShineSweep>()) c.gameObject.AddComponent<HooliganManager.UIKit.UiShineSweep>();
        }

        static TMP_InputField Input(Transform parent, string name, string placeholder, float x, float y, float w, float h, bool password)
        {
            var back = LandscapeUI.Image(name, parent, x, y, w, h, null, new Color(.035f, .065f, .075f, .95f)); back.raycastTarget = true;
            var area = LandscapeUI.Rect("Text Area", back.transform, 12, 4, w - 24, h - 8); area.gameObject.AddComponent<RectMask2D>();
            var ph = LandscapeUI.Text("Placeholder", area, placeholder, 0, 0, w - 24, h - 8, 22, LandscapeUI.Muted);
            var text = LandscapeUI.Text("Text", area, "", 0, 0, w - 24, h - 8, 22, LandscapeUI.White);
            var field = back.gameObject.AddComponent<TMP_InputField>();
            field.textViewport = area; field.textComponent = text; field.placeholder = ph; field.targetGraphic = back;
            field.contentType = password ? TMP_InputField.ContentType.Password : TMP_InputField.ContentType.EmailAddress;
            return field;
        }

        static void AddEventSystem()
        {
            var es = new GameObject("EventSystem", typeof(EventSystem));
            var inputModule = System.Type.GetType("UnityEngine.InputSystem.UI.InputSystemUIInputModule, Unity.InputSystem");
            es.AddComponent(inputModule ?? typeof(StandaloneInputModule));
        }

        /// <summary>Bottom of the lowest status tile (LandscapeFrontEnd money/fans/reputation/day), in 1600x900 top-left frame units; 80 if not found.</summary>
        static float TilesBottom(LandscapeFrontEnd shell, Transform frame)
        {
            float bottom = 0; var fr = frame as RectTransform; if (!shell || !fr) return 80f;
            var corners = new Vector3[4];
            foreach (var t in new[] { shell.money, shell.fans, shell.reputation, shell.day })
            {
                if (!t) continue;
                var tile = (t.transform.parent as RectTransform) ?? t.rectTransform;
                tile.GetWorldCorners(corners);
                foreach (var wc in corners) { var l = fr.InverseTransformPoint(wc); bottom = Mathf.Max(bottom, fr.rect.yMax - l.y); }
            }
            return bottom > 0 && bottom < 220f ? bottom : 80f;   // a parent that is the whole screen is not a tile
        }

        // ── MainMenu wiring ────────────────────────────────────────────────
        static void WireMainMenu()
        {
            var scene = EditorSceneManager.OpenScene(MenuPath, OpenSceneMode.Single);
            var menu = Object.FindFirstObjectByType<MainMenuController>(FindObjectsInactive.Include);
            if (!menu) { Debug.LogError("[Frontend] MainMenuController not found in " + MenuPath); return; }
            var shell = Object.FindFirstObjectByType<LandscapeFrontEnd>(FindObjectsInactive.Include);
            Transform parent = shell ? shell.transform : menu.transform;
            foreach (var old in new[] { "FrontendModeSelect", "FrontendChoice", "FrontendAccount", "FrontendShop" })
            { var t = parent.Find(old); if (t) Object.DestroyImmediate(t.gameObject); }

            // top-right slot: the status tiles (cash, fans, reputation, MD) own the top strip; SHOP and the account line stack BELOW them
            // with a fixed 20 px gap measured from the real tile rects, so they never crowd the tiles at any aspect ratio
            float tilesBottom = TilesBottom(shell, parent);
            float shopY = Mathf.Max(96f, tilesBottom + 20f), accountY = shopY + 56f + 10f;
            menu.accountLabel = LandscapeUI.Text("FrontendAccount", parent, "", 1100, accountY, 470, 32, 18, LandscapeUI.Muted, true, TextAlignmentOptions.Right);
            HooliganManager.UIKit.ResponsiveLayout.AnchorChild(menu.accountLabel.rectTransform);

            // shop entry (top-right, under the account line)
            menu.shopBtn = LandscapeUI.Button("FrontendShop", parent, "SHOP", 1370, shopY, 200, 56, "green");
            HooliganManager.UIKit.ResponsiveLayout.AnchorChild((RectTransform)menu.shopBtn.transform);

            // mode select
            var modes = LandscapeUI.Rect("FrontendModeSelect", parent, 0, 0, 1600, 900);
            LandscapeUI.Image("Dim", modes, 0, 0, 1600, 900, null, new Color(.02f, .04f, .06f, .94f)).raycastTarget = true;
            LandscapeUI.Text("Heading", modes, "CHOOSE YOUR SIDE", 250, 128, 1100, 70, 40, LandscapeUI.White, true, TextAlignmentOptions.Center);
            menu.hooliganModeBtn = LandscapeUI.Button("Hooligan", modes, "HOOLIGAN MODE", 230, 320, 540, 220, "green");
            menu.policeModeBtn = LandscapeUI.Button("Police", modes, "POLICE MODE", 830, 320, 540, 220, "outline");
            LandscapeUI.Text("HooliganHint", modes, "Build your firm. Recruit. Defend Home. Lead Away trips.", 230, 554, 540, 70, 21, LandscapeUI.Muted, false, TextAlignmentOptions.Center);
            LandscapeUI.Text("PoliceHint", modes, "Keep law and order. Run the station, send officers, arrest the ringleaders.", 830, 554, 540, 70, 21, LandscapeUI.Muted, false, TextAlignmentOptions.Center);
            menu.modeBackBtn = LandscapeUI.Button("Back", modes, "BACK", 650, 720, 300, 58);
            HooliganManager.UIKit.ResponsiveLayout.AnchorChildren(modes, null, .5f); HooliganManager.UIKit.ResponsiveLayout.AnchorChild(modes);   // overlay: stretches, content centred
            menu.modeSelectPanel = modes.gameObject;

            // new / continue
            var choice = LandscapeUI.Rect("FrontendChoice", parent, 0, 0, 1600, 900);
            LandscapeUI.Image("Dim", choice, 0, 0, 1600, 900, null, new Color(.02f, .04f, .06f, .94f)).raycastTarget = true;
            menu.choiceHeading = LandscapeUI.Text("Heading", choice, "MODE", 250, 128, 1100, 70, 40, LandscapeUI.White, true, TextAlignmentOptions.Center);
            menu.choiceContinueBtn = LandscapeUI.Button("Continue", choice, "CONTINUE", 230, 320, 540, 220, "green");
            menu.choiceNewBtn = LandscapeUI.Button("New", choice, "NEW GAME", 830, 320, 540, 220, "outline");
            menu.choiceNote = LandscapeUI.Text("Note", choice, "", 230, 554, 1140, 60, 21, LandscapeUI.Muted, false, TextAlignmentOptions.Center);
            menu.choiceBackBtn = LandscapeUI.Button("Back", choice, "CHOOSE SIDE", 650, 720, 300, 58);
            HooliganManager.UIKit.ResponsiveLayout.AnchorChildren(choice, null, .5f); HooliganManager.UIKit.ResponsiveLayout.AnchorChild(choice);
            menu.choicePanel = choice.gameObject;
            modes.gameObject.SetActive(false); choice.gameObject.SetActive(false);
            AddMotion(modes, menu.hooliganModeBtn, menu.policeModeBtn);
            AddMotion(choice, menu.choiceContinueBtn, menu.choiceNewBtn);
            AddMotion(menu.shopBtn ? menu.shopBtn.transform : null, menu.shopBtn, menu.newGameBtn);   // SHOP + the main PLAY button shine

            EditorUtility.SetDirty(menu);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        // ── Build order: Login, MainMenu, then the rest (existing enabled flags kept) ──
        static void SetBuildOrder()
        {
            var list = new List<EditorBuildSettingsScene> { new EditorBuildSettingsScene(LoginPath, true), new EditorBuildSettingsScene(MenuPath, true) };
            foreach (var s in EditorBuildSettings.scenes)
                if (s.path != LoginPath && s.path != MenuPath) list.Add(s);
            // WP14 step 1: the new city must be in a device build (NewCity_Persistent for Police, A1-A4 loaded additively).
            var cityScenes = new List<string> { "Assets/NewCity/Scenes/NewCity_Persistent.unity" };
            foreach (var entry in HooliganManager.NewCity.CityAreaCatalog.All) cityScenes.Add(entry.ScenePath);   // only existing files are added (A1-A4)
            foreach (var path in cityScenes)
                if (File.Exists(path) && !list.Exists(s => s.path == path)) list.Add(new EditorBuildSettingsScene(path, true));
            EditorBuildSettings.scenes = list.ToArray();
        }
    }
}
#endif
