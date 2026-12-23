using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace HooliganManager.UIKit
{
    /// <summary>
    /// THE one result card of the game (Matchday / Away FULL TIME, TRIP LOST). One instance, one canvas, drawn above every
    /// in-game HUD layer (edge buttons 10500, world choices 10800, news feed 14100, expanded minimap 29400, outcome toast 28500)
    /// and below GamePopup (30000). While it is open:
    /// - a dimmer swallows every tap (UI taps never leak into world orders: UiWorldTapBlocker),
    /// - <see cref="AgentSelectionManager.BlocksWorldTap"/> is true, so the "TAP TO FIND" member edge buttons, world choice bars
    ///   and interact bubbles are hidden under it instead of overlapping it,
    /// - any other overlay (GamePopup sheet, world choice bar, outcome toast) is closed first: one overlay at a time.
    /// The card text is the same scorecard string the directors keep in LastScorecard (first line = heading, rest = body), so the
    /// event feed does NOT repeat it. Layout lives in the shared 1600x900 landscape frame (LandscapeViewport), so it fits
    /// 1672x941, 2400x1080, 2778x1284 and 2048x1536 (the frame grows on the spare axis; the card stays centred, 760 wide max).
    /// </summary>
    public sealed class ResultModal : MonoBehaviour
    {
        public const int SortingOrder = 29600;
        const float CardW = 760f, ButtonH = 64f, Pad = 36f;

        static ResultModal instance;
        GameObject root;
        Image dimmer, card;
        TextMeshProUGUI heading, body;
        RectTransform buttons;
        Action onDismiss;

        public static bool IsOpen => instance && instance.root && instance.root.activeSelf;
        /// <summary>Heading and body as one string (QA fixtures read it; empty when closed).</summary>
        public static string AllText => IsOpen ? instance.heading.text + "\n" + instance.body.text : "";
        public static string Heading => IsOpen ? instance.heading.text : "";

        public readonly struct Choice
        {
            public readonly string Label; public readonly UiKitTheme.ButtonRole Role; public readonly Action Action; public readonly string TutorialId;
            public Choice(string label, UiKitTheme.ButtonRole role, Action action, string tutorialId = null) { Label = label; Role = role; Action = action; TutorialId = tutorialId; }
        }

        /// <summary>Shows the card. <paramref name="text"/>: first line heading, remaining lines body.</summary>
        public static void Present(string text, params Choice[] choices) => Present(text, null, choices);

        public static void Present(string text, Action onDismiss, params Choice[] choices)
        {
            if (!instance)
            {
                var go = new GameObject("ResultModal");
                DontDestroyOnLoad(go);
                instance = go.AddComponent<ResultModal>();
                instance.Build();
            }
            instance.Show(text, onDismiss, choices);
        }

        /// <summary>Closes the card without running a choice (calendar moved on, scene change, another sheet took over).</summary>
        public static void Close() { if (instance) instance.Hide(true); }

        /// <summary>The visible button with this caption (QA fixtures click it).</summary>
        public static Button FindButton(string caption)
        {
            if (!IsOpen) return null;
            foreach (var b in instance.buttons.GetComponentsInChildren<Button>(false))
            {
                var t = b.GetComponentInChildren<TextMeshProUGUI>();
                if (t && t.text == caption) return b;
            }
            return null;
        }

        void OnDestroy() { if (instance == this) instance = null; }

        void Build()
        {
            var canvasGo = new GameObject("ResultModalCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasGo.transform.SetParent(transform, false);
            var c = canvasGo.GetComponent<Canvas>(); c.renderMode = RenderMode.ScreenSpaceOverlay; c.sortingOrder = SortingOrder;
            LandscapeUI.ConfigureLandscapeScaler(canvasGo.GetComponent<CanvasScaler>());
            var safe = LandscapeUI.Rect("SafeArea", canvasGo.transform, 0, 0, 1600, 900); LandscapeUI.Stretch(safe);
            var frame = LandscapeUI.Rect("Frame", safe, 0, 0, 1600, 900);
            var viewport = safe.gameObject.AddComponent<LandscapeViewport>(); viewport.frame = frame; viewport.Fit();

            // root and dimmer stretch over the whole (resolution-dependent) frame
            var rootRt = LandscapeUI.Rect("Modal", frame, 0, 0, 1600, 900); LandscapeUI.Stretch(rootRt); root = rootRt.gameObject;
            dimmer = LandscapeUI.Image("Dimmer", rootRt, 0, 0, 1600, 900, null, new Color(.02f, .04f, .07f, .72f));
            LandscapeUI.Stretch(dimmer.rectTransform); dimmer.raycastTarget = true;
            dimmer.gameObject.AddComponent<UiWorldTapBlocker>();

            // centred card (anchors at the frame centre so it holds on 4:3 tablets and 21:9 phones alike)
            var cardRt = new GameObject("Card", typeof(RectTransform), typeof(Image)).GetComponent<RectTransform>();
            cardRt.SetParent(rootRt, false);
            cardRt.anchorMin = cardRt.anchorMax = cardRt.pivot = new Vector2(.5f, .5f);
            cardRt.sizeDelta = new Vector2(CardW, 420f);
            card = cardRt.GetComponent<Image>(); card.raycastTarget = true;
            var theme = UiKitTheme.Current;
            card.color = new Color(.07f, .11f, .14f, .97f);
            UiKitSkin.Panel(card, true);                                    // kit accent panel; falls back to the flat colour without a theme asset
            var vlg = cardRt.gameObject.AddComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset((int)Pad, (int)Pad, (int)Pad, (int)Pad); vlg.spacing = 18f;
            vlg.childAlignment = TextAnchor.UpperCenter; vlg.childControlWidth = vlg.childControlHeight = true; vlg.childForceExpandWidth = true; vlg.childForceExpandHeight = false;
            var fit = cardRt.gameObject.AddComponent<ContentSizeFitter>(); fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            heading = NewText("Heading", cardRt, 44f, FontStyles.Bold, theme ? theme.amber : LandscapeUI.Gold);
            body = NewText("Body", cardRt, 28f, FontStyles.Normal, theme ? theme.text : LandscapeUI.White);
            body.lineSpacing = 8f;

            buttons = new GameObject("Buttons", typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(LayoutElement)).GetComponent<RectTransform>();
            buttons.SetParent(cardRt, false);
            var hl = buttons.GetComponent<HorizontalLayoutGroup>(); hl.spacing = 22f; hl.childAlignment = TextAnchor.MiddleCenter;
            hl.childControlWidth = hl.childControlHeight = true; hl.childForceExpandWidth = true; hl.childForceExpandHeight = true;
            buttons.GetComponent<LayoutElement>().preferredHeight = ButtonH + 40f;       // room for the kit button shadow
            root.SetActive(false);
        }

        static TextMeshProUGUI NewText(string name, Transform parent, float size, FontStyles style, Color color)
        {
            var t = new GameObject(name, typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
            t.transform.SetParent(parent, false);
            t.fontSize = size; t.fontStyle = style; t.color = color; t.alignment = TextAlignmentOptions.Center;
            t.textWrappingMode = TextWrappingModes.Normal; t.raycastTarget = false; t.richText = false;
            t.enableAutoSizing = true; t.fontSizeMax = size; t.fontSizeMin = size * .7f;
            return t;
        }

        void Show(string text, Action dismiss, Choice[] choices)
        {
            // one overlay at a time: sheets, world choice bars and the outcome toast give way to the result card
            CityUiSheets.CloseCurrent();
            WorldChoiceBar.DismissCurrent();
            GameplayOutcomePresentation.ResetForSceneChange();
            if (GamePopup.AnyOpen) GamePopup.Instance.Hide();

            text = (text ?? "").Trim();
            int nl = text.IndexOf('\n');
            heading.text = (nl < 0 ? text : text.Substring(0, nl)).ToUpperInvariant();
            body.text = nl < 0 ? "" : text.Substring(nl + 1).Trim().ToUpperInvariant();
            body.gameObject.SetActive(nl >= 0 && body.text.Length > 0);
            var theme = UiKitTheme.Current;
            bool bad = heading.text.Contains("LOST") || heading.text.Contains("WIPED");
            heading.color = bad ? (theme ? theme.red : LandscapeUI.Red) : (theme ? theme.amber : LandscapeUI.Gold);

            for (int i = buttons.childCount - 1; i >= 0; i--) Destroy(buttons.GetChild(i).gameObject);
            bool wp15 = HooliganManager.UIKit.Wp15.Wp15HudBridge.Enabled; var made = new System.Collections.Generic.List<Button>();   // 23 Dec: WP15 presents the card
            onDismiss = dismiss;
            if (choices == null || choices.Length == 0) choices = new[] { new Choice("CONTINUE", UiKitTheme.ButtonRole.Primary, null) };
            for (int i = 0; i < Mathf.Min(choices.Length, 3); i++)
            {
                var choice = choices[i];
                var button = LandscapeUI.Button("Choice" + i, buttons, choice.Label, 0, 0, 220, ButtonH, "dark");
                var le = button.gameObject.GetComponent<LayoutElement>() ?? button.gameObject.AddComponent<LayoutElement>();
                le.minHeight = ButtonH; le.preferredHeight = ButtonH; le.minWidth = 180f;
                UiKitSkin.Button(button, choice.Role);
                if (!wp15 && !string.IsNullOrEmpty(choice.TutorialId)) TutorialAnchor.Tag(button, choice.TutorialId);   // with WP15 the id sits on the WP15 button
                made.Add(button);
                var act = choice.Action;
                button.onClick.AddListener(() => { AgentSelectionManager.ConsumeUiPointer(); Hide(false); act?.Invoke(); });
            }
            GameAudio.Play("popup");
            root.SetActive(true);
            var group = root.GetComponent<CanvasGroup>(); if (!group) group = root.AddComponent<CanvasGroup>();
            group.alpha = wp15 ? 0f : 1f; group.blocksRaycasts = !wp15; group.interactable = !wp15;   // stays open for IsOpen / FindButton / QA, drawn by WP15
            if (wp15) HooliganManager.UIKit.Wp15.Wp15HudBridge.PresentResult(heading.text, body.text, bad, choices, i => { if (i >= 0 && i < made.Count && made[i]) made[i].onClick.Invoke(); });
            LayoutRebuilder.ForceRebuildLayoutImmediate(card.rectTransform);
        }

        void Hide(bool dismissed)
        {
            bool wasOpen = root && root.activeSelf;
            if (root) root.SetActive(false);
            if (wasOpen) HooliganManager.UIKit.Wp15.Wp15HudBridge.CloseResult();
            var callback = onDismiss; onDismiss = null;
            if (wasOpen && dismissed) callback?.Invoke();
        }
    }
}
