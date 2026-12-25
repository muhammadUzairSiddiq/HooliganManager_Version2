using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace HooliganManager.Frontend
{
    /// <summary>
    /// Code-built consent popup (LandscapeUI style): ACCEPT ALL / MANAGE / DECLINE, with a manage view of two toggles.
    /// It makes its own overlay canvas, so the same popup serves the GDPR scene and the Settings "Privacy" button
    /// (ConsentService.Reopen). The choice is stored in ConsentService and passed on to AdsService.
    /// </summary>
    public sealed class GdprPopup : MonoBehaviour
    {
        static GdprPopup open;
        Action done;
        RectTransform main, manage;
        bool ads, analytics;
        TextMeshProUGUI adsLabel, analyticsLabel;

        public static void Show(Action onDone = null)
        {
            if (open) { open.done += onDone; return; }
            var canvasGo = new GameObject("GDPR Popup", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            var canvas = canvasGo.GetComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 900;
            LandscapeUI.ConfigureLandscapeScaler(canvasGo.GetComponent<CanvasScaler>());
            if (!EventSystem.current)
            {
                var es = new GameObject("EventSystem", typeof(EventSystem));
                var input = Type.GetType("UnityEngine.InputSystem.UI.InputSystemUIInputModule, Unity.InputSystem");
                es.AddComponent(input ?? typeof(StandaloneInputModule));
            }
            var popup = canvasGo.AddComponent<GdprPopup>();
            popup.done = onDone; open = popup; popup.Build();
        }

        void Build()
        {
            var root = HooliganManager.UIKit.ResponsiveLayout.FindOrCreateFrame(transform);   // WP14 req 7: SafeArea > Frame, centred
            var dim = LandscapeUI.Image("Dim", transform, 0, 0, 1600, 900, null, new Color(.02f, .04f, .06f, .96f)); dim.raycastTarget = true;
            LandscapeUI.Stretch(dim.rectTransform); dim.transform.SetAsFirstSibling();   // bleeds edge to edge
            var existing = ConsentService.Answered;
            ads = existing ? ConsentService.PersonalisedAds : true; analytics = existing ? ConsentService.Analytics : true;

            main = LandscapeUI.Rect("Main", root, 0, 0, 1600, 900);
            LandscapeUI.Panel("Card", main, 300, 150, 1000, 600, true);
            LandscapeUI.Text("Title", main, "YOUR PRIVACY", 300, 175, 1000, 64, 42, LandscapeUI.White, true, TextAlignmentOptions.Center);
            LandscapeUI.Text("Body", main, "We use your data to run the game and, with your consent, to show relevant ads and measure how the game performs. " +
                "Ads are optional rewards: you can decline and still play everything. You can change this any time in Settings > Privacy.",
                350, 250, 900, 220, 24, LandscapeUI.Muted);
            LandscapeUI.Button("Accept", main, "ACCEPT ALL", 360, 490, 880, 70, "green").onClick.AddListener(() => Finish(ConsentChoice.Accepted, true, true));
            LandscapeUI.Button("Manage", main, "MANAGE", 360, 576, 430, 60, "dark").onClick.AddListener(() => { main.gameObject.SetActive(false); manage.gameObject.SetActive(true); });
            LandscapeUI.Button("Decline", main, "DECLINE", 810, 576, 430, 60, "outline").onClick.AddListener(() => Finish(ConsentChoice.Declined, false, false));

            manage = LandscapeUI.Rect("Manage", root, 0, 0, 1600, 900);
            LandscapeUI.Panel("Card", manage, 300, 150, 1000, 600, true);
            LandscapeUI.Text("Title", manage, "MANAGE CHOICES", 300, 175, 1000, 64, 42, LandscapeUI.White, true, TextAlignmentOptions.Center);
            var adsButton = LandscapeUI.Button("Ads", manage, "", 360, 270, 880, 80, "dark");
            adsLabel = adsButton.GetComponentInChildren<TextMeshProUGUI>(); adsButton.onClick.AddListener(() => { ads = !ads; Refresh(); });
            var anButton = LandscapeUI.Button("Analytics", manage, "", 360, 370, 880, 80, "dark");
            analyticsLabel = anButton.GetComponentInChildren<TextMeshProUGUI>(); anButton.onClick.AddListener(() => { analytics = !analytics; Refresh(); });
            LandscapeUI.Button("Save", manage, "SAVE CHOICES", 360, 500, 430, 66, "green").onClick.AddListener(() => Finish(ConsentChoice.Custom, ads, analytics));
            LandscapeUI.Button("Back", manage, "BACK", 810, 500, 430, 66, "outline").onClick.AddListener(() => { manage.gameObject.SetActive(false); main.gameObject.SetActive(true); });
            foreach (var page in new[] { main, manage }) { HooliganManager.UIKit.ResponsiveLayout.AnchorChildren(page, null, .5f); HooliganManager.UIKit.ResponsiveLayout.AnchorChild(page); }
            manage.gameObject.SetActive(false);
            SkinKit();
            Intro();
            Refresh();
        }

        /// <summary>24 Dec motion pass: the dim fades in, the card drops in from above with a soft bounce, the buttons pop in one by one.</summary>
        void Intro()
        {
            if (transform.Find("Dim") is RectTransform dimRt) HooliganManager.UIKit.Wp15.Wp15Motion.FadeTo(HooliganManager.UIKit.Wp15.Wp15Ui.Group(dimRt), 0f, 1f, .2f);
            HooliganManager.UIKit.Wp15.Wp15Motion.SlideIn(main, new Vector2(0, 240), .05f, .42f);
            HooliganManager.UIKit.Wp15.Wp15Motion.FadeTo(HooliganManager.UIKit.Wp15.Wp15Ui.Group(main), 0f, 1f, .2f, .05f);
            int i = 0;
            foreach (var b in main.GetComponentsInChildren<Button>(true)) HooliganManager.UIKit.Wp15.Wp15Motion.Pop((RectTransform)b.transform, .3f + i++ * .06f, .7f, .3f);
            HooliganManager.UIKit.Wp15.Wp15Sfx.Whoosh();
        }

        /// <summary>WP14 step 4: kit panels, primary / secondary buttons, vignette. Names and click hooks are unchanged.</summary>
        void SkinKit()
        {
            var R = HooliganManager.UIKit.UiKitTheme.ButtonRole.Secondary; var P = HooliganManager.UIKit.UiKitTheme.ButtonRole.Primary;
            foreach (var page in new[] { main, manage })
            {
                if (!page) continue;
                if (page.Find("Card") is RectTransform card && card.GetComponent<Image>()) HooliganManager.UIKit.UiKitSkin.Panel(card.GetComponent<Image>(), true);
                foreach (var b in page.GetComponentsInChildren<Button>(true))
                {
                    bool primary = b.name == "Accept" || b.name == "Save";
                    HooliganManager.UIKit.UiKitSkin.Button(b, primary ? P : R);
                    if (!primary && HooliganManager.UIKit.Wp15.Wp15Glass.Round && b.targetGraphic is Image face) { face.sprite = HooliganManager.UIKit.Wp15.Wp15Glass.Round; face.type = Image.Type.Sliced; face.color = Color.white; }   // 24 Dec theme: secondary = glass
                    b.gameObject.AddComponent<HooliganManager.UIKit.UiPressWobble>();
                    if (b.name == "Accept") HooliganManager.UIKit.UiKitSkin.Shine(b);
                }
            }
            foreach (var page in new[] { main, manage })   // 24 Dec theme "Floodlit Night": the consent card is navy glass like the menus
                if (page && page.Find("Card") is RectTransform glassCard && glassCard.GetComponent<Image>() is Image ci && HooliganManager.UIKit.Wp15.Wp15Glass.Available)
                { ci.sprite = HooliganManager.UIKit.Wp15.Wp15Glass.Panel(false); ci.type = Image.Type.Sliced; ci.pixelsPerUnitMultiplier = 1.4f; ci.color = Color.white; var o = ci.GetComponent<Outline>(); if (o) o.enabled = false; }
            foreach (var t in GetComponentsInChildren<TextMeshProUGUI>(true))
            {   // 25 Dec: the first card a new player sees uses the same letters as every other screen
                bool head = (t.fontStyle & FontStyles.Bold) != 0 || t.GetComponentInParent<Button>(true); var f = head ? HooliganManager.UIKit.Wp15.Wp15Fonts.Display : HooliganManager.UIKit.Wp15.Wp15Fonts.Body;
                if (f) { t.font = f; if (head) t.fontStyle &= ~FontStyles.Bold; }
            }
            HooliganManager.UIKit.UiKitSkin.Vignette(transform, .85f);
        }

        void Refresh()
        {
            if (adsLabel) adsLabel.text = "PERSONALISED ADS:  " + (ads ? "ON" : "OFF");
            if (analyticsLabel) analyticsLabel.text = "ANALYTICS:  " + (analytics ? "ON" : "OFF");
        }

        void Finish(ConsentChoice choice, bool adsOn, bool analyticsOn)
        {
            ConsentService.Set(choice, adsOn, analyticsOn);
            var cb = done; done = null; open = null;
            // 24 Dec motion pass: the card shrinks and the popup fades (0.18 s) instead of vanishing
            var g = HooliganManager.UIKit.Wp15.Wp15Ui.Group(this); g.blocksRaycasts = false;
            HooliganManager.UIKit.Wp15.Wp15Motion.FadeTo(g, 1f, 0f, .18f);
            var page = main && main.gameObject.activeSelf ? main : manage;
            if (page) HooliganManager.UIKit.Wp15.Wp15Motion.ScaleTo(page, .9f, .18f, 0f, HooliganManager.UIKit.Wp15.Wp15Motion.Ease.InCubic);
            gameObject.AddComponent<HooliganManager.UIKit.Wp15.Wp15DelayedDestroy>().At(HooliganManager.UIKit.Wp15.Wp15Motion.Reduced ? 0f : .2f);
            cb?.Invoke();
        }
    }

    /// <summary>
    /// GDPR scene controller (first scene). Already answered: go straight to Splash. Otherwise show the popup, then Splash.
    /// Built by Editor/Frontend/ConsentSceneBuilder (a camera, a canvas and this component).
    /// </summary>
    public sealed class GdprScreenController : MonoBehaviour
    {
        public string nextScene = "Splash";

        void Start()
        {
            if (ConsentService.Answered) { Next(); return; }
            GdprPopup.Show(Next);
        }

        void Next()
        {
            if (Application.CanStreamedLevelBeLoaded(nextScene)) HooliganManager.UIKit.UiScreenTransition.Load(nextScene);
            else Debug.LogError("[GDPR] scene '" + nextScene + "' is not in Build Settings");
        }
    }
}
