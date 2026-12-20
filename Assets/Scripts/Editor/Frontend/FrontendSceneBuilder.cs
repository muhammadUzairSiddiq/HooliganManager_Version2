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
            HooliganManager.UIKit.UiKitSkin.Panel(LandscapeUI.Panel("Card", root, 500, 190, 600, 520, true), true);
            HooliganManager.UIKit.UiKitSkin.Vignette(canvasGo.transform, .85f);
            LandscapeUI.Text("Title", root, "HOOLIGAN MANAGER", 500, 215, 600, 70, 44, LandscapeUI.White, true, TextAlignmentOptions.Center);
            var status = LandscapeUI.Text("Status", root, "SIGNING IN…", 520, 300, 560, 44, 24, LandscapeUI.Gold, true, TextAlignmentOptions.Center);
            var guest = LandscapeUI.Button("Guest", root, "PLAY AS GUEST", 600, 370, 400, 70, "green");
            var emailPanel = LandscapeUI.Rect("EmailPanel", root, 540, 460, 520, 150);
            var email = Input(emailPanel, "Email", "email address", 0, 0, 520, 52, false);
            var pass = Input(emailPanel, "Password", "password", 0, 62, 520, 52, true);
            var emailBtn = LandscapeUI.Button("EmailSignIn", root, "SIGN IN WITH EMAIL", 600, 580, 400, 56, "dark");
            var skip = LandscapeUI.Button("Skip", root, "CONTINUE OFFLINE", 640, 650, 320, 44, "outline");
            var note = LandscapeUI.Text("Note", root, "Guest play keeps your saves on this device.", 520, 700, 560, 30, 18, LandscapeUI.Muted, false, TextAlignmentOptions.Center);
            var P = HooliganManager.UIKit.UiKitTheme.ButtonRole.Primary;
            HooliganManager.UIKit.UiKitSkin.Button(guest, P); HooliganManager.UIKit.UiKitSkin.Button(emailBtn); HooliganManager.UIKit.UiKitSkin.Button(skip);
            foreach (var f in new[] { email, pass }) { var g = f.GetComponent<Image>(); if (g) { g.sprite = HooliganManager.UIKit.UiKitTheme.Current ? HooliganManager.UIKit.UiKitTheme.Current.panelGlass : null; if (g.sprite) { g.type = Image.Type.Sliced; g.pixelsPerUnitMultiplier = 2f; g.color = Color.white; } } }

            HooliganManager.UIKit.ResponsiveLayout.AnchorChildren(root, null, .5f);   // everything on the Login card stays centred
            var host = new GameObject("LoginController").AddComponent<LoginController>();
            host.nextScene = "MainMenu"; host.statusText = status; host.guestButton = guest; host.emailButton = emailBtn; host.skipButton = skip;
            host.emailPanel = emailPanel.gameObject; host.emailField = email; host.passwordField = pass;
            AddMotion(root, guest); HooliganManager.UIKit.UiKitSkin.Shine(guest);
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

        // ── MainMenu wiring (WP14 step 4: redesigned screen) ────────────────
        static readonly Color Amber = new Color32(232, 186, 90, 255);

        static void WireMainMenu()
        {
            var scene = EditorSceneManager.OpenScene(MenuPath, OpenSceneMode.Single);
            var menu = Object.FindFirstObjectByType<MainMenuController>(FindObjectsInactive.Include);
            if (!menu) { Debug.LogError("[Frontend] MainMenuController not found in " + MenuPath); return; }
            var shell = Object.FindFirstObjectByType<LandscapeFrontEnd>(FindObjectsInactive.Include);
            Transform parent = shell ? shell.transform : menu.transform;
            foreach (var old in new[] { "FrontendModeSelect", "FrontendChoice", "FrontendAccount", "FrontendShop", "FrontendTopBar", "FrontendTopSettings", "FrontendRemoveAds", "FrontendWallet" })
            { var t = parent.Find(old); if (t) Object.DestroyImmediate(t.gameObject); }
            var R = HooliganManager.UIKit.ResponsiveLayout.Reference;
            var canvasT = (shell ? shell.GetComponentInParent<Canvas>().rootCanvas.transform : parent);
            foreach (var old in new[] { "FrontendModeSelect", "FrontendChoice" }) { var t = canvasT.Find(old); if (t) Object.DestroyImmediate(t.gameObject); }
            FullBleedBackdrop(shell);
            HideOldTiles(parent);
            var Primary = HooliganManager.UIKit.UiKitTheme.ButtonRole.Primary;


            // dark-glass top bar: account (left), currency bar (centre), SETTINGS (right)
            var bar = LandscapeUI.Panel("FrontendTopBar", parent, 16, 10, 1568, 74);
            HooliganManager.UIKit.UiKitSkin.Panel(bar);
            HooliganManager.UIKit.ResponsiveLayout.AnchorChild(bar.rectTransform);
            menu.accountLabel = LandscapeUI.Text("FrontendAccount", parent, "", 40, 30, 340, 34, 19, LandscapeUI.Muted, true, TextAlignmentOptions.Left);
            HooliganManager.UIKit.ResponsiveLayout.AnchorChild(menu.accountLabel.rectTransform, R, 0f);
            var wallet = LandscapeUI.Rect("FrontendWallet", parent, 392, 24, 740, 46); wallet.gameObject.AddComponent<HooliganManager.UIKit.CurrencyBar>();
            HooliganManager.UIKit.ResponsiveLayout.AnchorChild(wallet, R, .5f);
            menu.topSettingsBtn = LandscapeUI.Button("FrontendTopSettings", parent, "SETTINGS", 1396, 22, 172, 50, "dark");
            HooliganManager.UIKit.UiKitSkin.Button(menu.topSettingsBtn);
            HooliganManager.UIKit.ResponsiveLayout.AnchorChild((RectTransform)menu.topSettingsBtn.transform, R, 1f);

            // SHOP + REMOVE ADS: secondary buttons with shine, right column under the top bar (fixed gap, edge anchored)
            menu.shopBtn = LandscapeUI.Button("FrontendShop", parent, "SHOP", 1340, 104, 230, 60, "dark");
            menu.removeAdsBtn = LandscapeUI.Button("FrontendRemoveAds", parent, "REMOVE ADS", 1340, 182, 230, 60, "dark");
            foreach (var b in new[] { menu.shopBtn, menu.removeAdsBtn })
            {
                HooliganManager.UIKit.UiKitSkin.Button(b); HooliganManager.UIKit.UiKitSkin.Shine(b);
                HooliganManager.UIKit.ResponsiveLayout.AnchorChild((RectTransform)b.transform, R, 1f);
            }

            // existing scene buttons: PLAY is the big primary button with a shine, the rest are kit secondary buttons
            if (menu.newGameBtn) { HooliganManager.UIKit.UiKitSkin.Button(menu.newGameBtn, Primary); HooliganManager.UIKit.UiKitSkin.Shine(menu.newGameBtn); }
            foreach (var s in new Selectable[] { menu.continueBtn, menu.settingsBtn, menu.exitBtn })
                if (s) HooliganManager.UIKit.UiKitSkin.Button(s);

            // ── mode select: two large cards (HOOLIGAN / POLICE) ──
            var modes = Overlay(canvasT, "FrontendModeSelect", out var mf);   // canvas-level: dim covers the whole screen, content sits in a safe Frame
            HooliganManager.UIKit.UiKitSkin.Vignette(modes, .8f);
            var heading = LandscapeUI.Text("Heading", mf, "CHOOSE YOUR SIDE", 250, 70, 1100, 70, 44, Amber, true, TextAlignmentOptions.Center);
            var cards = CenteredRect("Cards", mf, 170, 160, 1260, 560);
            menu.hooliganModeBtn = Card(cards, "Hooligan", "HOOLIGAN MODE", "Build your firm. Recruit. Defend Home. Lead Away trips.", 0, true, new Rect(0f, 0f, .5f, .62f));
            menu.policeModeBtn = Card(cards, "Police", "POLICE MODE", "Keep law and order. Run the station, send officers, arrest the ringleaders.", 680, false, new Rect(.5f, .38f, .5f, .62f));
            menu.modeBackBtn = LandscapeUI.Button("Back", mf, "< BACK", 40, 28, 190, 56, "dark");
            HooliganManager.UIKit.UiKitSkin.Button(menu.modeBackBtn);
            HooliganManager.UIKit.ResponsiveLayout.AnchorChild((RectTransform)menu.modeBackBtn.transform, null, 0f);   // top-left safe corner, clear of every caption
            Popup(modes, cards);
            HooliganManager.UIKit.ResponsiveLayout.AnchorChildren(mf, null, .5f);   // heading centred; the cards are already centre-anchored
            menu.modeSelectPanel = modes.gameObject;
            AddCover(modes);

            // ── new / continue: two big kit buttons on a popup ──
            var choice = Overlay(canvasT, "FrontendChoice", out var cf);
            HooliganManager.UIKit.UiKitSkin.Vignette(choice, .8f);
            menu.choiceHeading = LandscapeUI.Text("Heading", cf, "MODE", 250, 110, 1100, 70, 44, Amber, true, TextAlignmentOptions.Center);
            var pair = CenteredRect("Cards", cf, 230, 270, 1140, 260);
            menu.choiceContinueBtn = LandscapeUI.Button("Continue", pair, "CONTINUE", 0, 0, 540, 230, "dark");
            menu.choiceNewBtn = LandscapeUI.Button("New", pair, "NEW GAME", 600, 0, 540, 230, "dark");
            HooliganManager.UIKit.UiKitSkin.Button(menu.choiceContinueBtn, Primary); HooliganManager.UIKit.UiKitSkin.Button(menu.choiceNewBtn);
            foreach (var b in new[] { menu.choiceContinueBtn, menu.choiceNewBtn }) { var l = b.GetComponentInChildren<TextMeshProUGUI>(); if (l) { l.fontSizeMax = 44; l.fontSize = 44; } }
            menu.choiceNote = LandscapeUI.Text("Note", cf, "", 230, 580, 1140, 60, 22, LandscapeUI.Muted, false, TextAlignmentOptions.Center);
            menu.choiceBackBtn = LandscapeUI.Button("Back", cf, "< CHOOSE SIDE", 40, 28, 260, 56, "dark");
            HooliganManager.UIKit.UiKitSkin.Button(menu.choiceBackBtn);
            HooliganManager.UIKit.ResponsiveLayout.AnchorChild((RectTransform)menu.choiceBackBtn.transform, null, 0f);
            Popup(choice, pair);
            HooliganManager.UIKit.ResponsiveLayout.AnchorChildren(cf, null, .5f);
            menu.choicePanel = choice.gameObject;
            AddCover(choice);
            modes.gameObject.SetActive(false); choice.gameObject.SetActive(false);
            AddMotion(modes); AddMotion(choice, menu.choiceContinueBtn, menu.choiceNewBtn);
            AddMotion(parent.Find("FrontendTopBar") ? menu.topSettingsBtn.transform : null);   // wobble on the top-bar buttons (shop / remove ads get theirs below)
            AddMotion(menu.shopBtn ? menu.shopBtn.transform : null); AddMotion(menu.removeAdsBtn ? menu.removeAdsBtn.transform : null);
            if (menu.newGameBtn) AddMotion(menu.newGameBtn.transform);

            EditorUtility.SetDirty(menu);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        /// <summary>One full-bleed menu background on the canvas (same art, envelope-fitted, vignette on top); the framed shell artwork and its shade go away.</summary>
        static void FullBleedBackdrop(LandscapeFrontEnd shell)
        {
            var canvas = shell ? shell.GetComponentInParent<Canvas>() : null; if (!canvas) return; canvas = canvas.rootCanvas;
            foreach (var n in new[] { "MenuBackdrop", "MenuBackdropVignette" }) { var o = canvas.transform.Find(n); if (o) Object.DestroyImmediate(o.gameObject); }
            var old = canvas.transform.Find("Backdrop"); var oldImage = old ? old.GetComponent<Image>() : null; if (oldImage) oldImage.enabled = false;   // the seaside sprite
            var art = Resources.Load<Texture2D>("M2Presentation/MainMenuBackground");
            var rt = LandscapeUI.Rect("MenuBackdrop", canvas.transform, 0, 0, 1600, 900); LandscapeUI.Stretch(rt);
            var raw = rt.gameObject.AddComponent<RawImage>(); raw.raycastTarget = false; if (art) raw.texture = art; else raw.color = LandscapeUI.Ink;
            if (art) { var fit = rt.gameObject.AddComponent<AspectRatioFitter>(); fit.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent; fit.aspectRatio = (float)art.width / art.height; }
            rt.SetSiblingIndex(old ? old.GetSiblingIndex() + 1 : 0);
            var vignette = HooliganManager.UIKit.UiKitSkin.Vignette(canvas.transform, .9f); if (vignette) { vignette.name = "MenuBackdropVignette"; vignette.transform.SetSiblingIndex(rt.GetSiblingIndex() + 1); }
            var framed = shell.transform.Find("ReferenceMenuArtwork"); if (framed) Object.DestroyImmediate(framed.gameObject);
            foreach (var n in new[] { "MenuShade", "Edition" }) { var o = shell.transform.Find(n); if (o) o.gameObject.SetActive(false); }   // framed shade and the faint edition line under the account
        }

        /// <summary>Hides every old status tile (cash, fans, reputation, matchday) and the leftover MD ghost; the kit currency bar replaces them.</summary>
        static void HideOldTiles(Transform shell)
        {
            var names = new HashSet<string> { "Resource", "CASH", "MEMBERS", "REPUTATION", "MATCHDAY", "CASHIcon", "MEMBERSIcon", "REPUTATIONIcon", "MATCHDAYIcon", "CASHValue", "MEMBERSValue", "REPUTATIONValue", "MATCHDAYValue" };
            foreach (var t in shell.GetComponentsInChildren<Transform>(true))
            {
                if (t == shell || !names.Contains(t.name)) continue;
                bool mine = false; for (var p = t; p && p != shell; p = p.parent) if (p.name.StartsWith("Frontend")) { mine = true; break; }
                if (!mine) t.gameObject.SetActive(false);
            }
        }

        /// <summary>A rect authored top-left like LandscapeUI, but with a centre pivot so a popup can scale around its middle.</summary>
        static RectTransform CenteredRect(string name, Transform parent, float x, float y, float w, float h)
        {
            var rt = LandscapeUI.Rect(name, parent, x, y, w, h);   // authored top-left in the 1600x900 frame; stored centre-anchored so it stays centred on any frame size
            rt.anchorMin = rt.anchorMax = new Vector2(.5f, .5f); rt.pivot = new Vector2(.5f, .5f);
            rt.sizeDelta = new Vector2(w, h); rt.anchoredPosition = new Vector2(x + w / 2f - 800f, 450f - (y + h / 2f));
            rt.gameObject.AddComponent<HooliganManager.UIKit.EdgeAnchored>();
            return rt;
        }

        /// <summary>Full-screen modal root on the canvas: opaque dim edge to edge + a safe Frame for the content.</summary>
        static RectTransform Overlay(Transform canvas, string name, out RectTransform frame)
        {
            var root = LandscapeUI.Rect(name, canvas, 0, 0, 1600, 900); LandscapeUI.Stretch(root);
            var dim = LandscapeUI.Image("Dim", root, 0, 0, 1600, 900, null, new Color(.02f, .04f, .06f, .93f)); dim.raycastTarget = true; LandscapeUI.Stretch(dim.rectTransform);
            frame = HooliganManager.UIKit.ResponsiveLayout.FindOrCreateFrame(root);
            return root;
        }

        static void AddCover(RectTransform overlay)
        {
            var cover = overlay.gameObject.AddComponent<HooliganManager.UIKit.UiModalCover>();
            cover.keep = new[] { "Backdrop", "MenuBackdrop", "MenuBackdropVignette" };   // the art stays visible behind the dim
        }

        /// <summary>Scale-in with overshoot + fade when the overlay opens (the controller only calls SetActive).</summary>
        static void Popup(RectTransform overlay, RectTransform content)
        {
            var anim = overlay.gameObject.AddComponent<HooliganManager.UIKit.UiPopupAnimator>(); anim.content = content; anim.startScale = .86f; anim.openSeconds = .36f;
        }

        /// <summary>Mode card: kit panel as the button (name and hooks kept), art crop of the menu artwork, title + description.</summary>
        static Button Card(RectTransform cards, string name, string title, string description, float x, bool accent, Rect uv)
        {
            var b = LandscapeUI.Button(name, cards, title, x, 0, 580, 560, "dark");
            HooliganManager.UIKit.UiKitSkin.CardButton(b, accent, 40f);
            var art = Resources.Load<Texture2D>("M2Presentation/MainMenuBackground");
            var holder = LandscapeUI.Rect("ArtPanel", b.transform, 24, 24, 532, 330); holder.SetAsFirstSibling(); holder.gameObject.AddComponent<RectMask2D>();
            var raw = LandscapeUI.Rect("Art", holder, 0, 0, 532, 330).gameObject.AddComponent<RawImage>(); raw.raycastTarget = false;
            if (art) { raw.texture = art; raw.uvRect = uv; } else raw.color = new Color(.1f, .16f, .22f, 1f);
            var shade = LandscapeUI.Image("Shade", holder, 0, 0, 532, 330, null, accent ? new Color(.03f, .12f, .05f, .30f) : new Color(.02f, .06f, .16f, .38f)); shade.raycastTarget = false;
            LandscapeUI.Text(name + "Hint", b.transform, description, 30, 436, 520, 80, 22, LandscapeUI.Muted, false, TextAlignmentOptions.Center);
            return b;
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
