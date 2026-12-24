using HooliganManager.Frontend;
using TMPro;
using UnityEngine;

namespace HooliganManager.UIKit.Wp15
{
    /// <summary>Screen 01: Login. Current menu art, crest, Play as guest (PlayFab guest login), terms line.</summary>
    public sealed class Wp15LoginScreen : Wp15Screen
    {
        public System.Action<bool> LoggedIn;   // integration: load MainMenu on success

        /// <summary>Shows the login screen from anywhere (e.g. after Log out in the profile page): opens a fresh screen above the menu; success loads the main menu.</summary>
        public static Wp15LoginScreen Open()
        {
            var s = Create<Wp15LoginScreen>("WP15 Login", 400); s.Show(); return s;   // above the menu screens
        }
        Wp15Button guest, emailBtn, createBtn; TextMeshProUGUI status; RectTransform logo;

        protected override void OnShown()
        {   // 24 Dec motion pass: the crest lands harder than a normal pop (0.4 -> 1.12 -> 1) with a short wobble
            if (!logo) return;
            Wp15Motion.Pop(logo, .02f, .4f, .46f);
            Wp15Motion.Wobble(logo, 4f, .5f, .3f);
        }

        protected override void Build()
        {
            Wp15CoverImage.Create(Back, Resources.Load<Texture2D>(Wp15CoverImage.MenuBackgroundPath));
            Wp15Ui.Fade(Back, true, 300, .8f); Wp15Ui.Fade(Back, false, 520, .95f);
            var crest = Wp15Ui.Image("Logo", Safe, Wp15Anchor.Top, 0, 120, 300, 330, Wp15Atlas.Crest("logo"), Color.white);
            // 23 Dec: dark radial scrim behind the title + tagline so they read over the busy key art
            var scrim = Wp15Ui.Image("TitleScrim", Safe, Wp15Anchor.Top, 0, 400, 2000, 330, Wp15Atlas.Get("glow"), new Color(T.ink0.r, T.ink0.g, T.ink0.b, .82f)); scrim.raycastTarget = false;
            var title = Wp15Ui.Text(Safe, "Hooligan Manager", Wp15Anchor.Top, 0, 470, 1400, 110, T.d1, T.text, true, TextAlignmentOptions.Center);
            var tag = Wp15Ui.Text(Safe, "Run the firm. Own the city.", Wp15Anchor.Top, 0, 580, 1200, 50, T.h3, T.text, false, TextAlignmentOptions.Center);
            Wp15Style.Title(title);   // 24 Dec theme: same gold title preset as the menus
            foreach (var t in Wp15Style.Enabled ? new[] { tag } : new[] { title, tag })
            {   // soft drop shadow (TMP underlay; one material instance per label)
                var m = t.fontMaterial; m.EnableKeyword("UNDERLAY_ON");
                m.SetColor("_UnderlayColor", new Color(0, 0, 0, .85f)); m.SetFloat("_UnderlayOffsetX", .6f); m.SetFloat("_UnderlayOffsetY", -.6f); m.SetFloat("_UnderlaySoftness", .45f);
            }
            guest = Wp15Ui.Button(Safe, "Play as guest", "play", Wp15Accent.Firm, Wp15ButtonSize.Large, Wp15Anchor.Bottom, 0, 400, 700);
            guest.Clicked += Login; guest.gameObject.AddComponent<Wp15Breathe>().amount = .025f;
            // 25 Dec: the account options (Floodlit Night steel buttons); the guest button stays the primary one
            emailBtn = Wp15Ui.Button(Safe, "Sign in with email", null, Wp15Accent.Steel, Wp15ButtonSize.Medium, Wp15Anchor.Bottom, 0, 285, 620);
            createBtn = Wp15Ui.Button(Safe, "Create account", null, Wp15Accent.Steel, Wp15ButtonSize.Medium, Wp15Anchor.Bottom, 0, 170, 620);
            emailBtn.Clicked += () => OpenForm(Mode.SignIn); createBtn.Clicked += () => OpenForm(Mode.Register);
            status = Wp15Ui.Text(Safe, "", Wp15Anchor.Bottom, 0, 112, 1400, 44, 26, T.textMuted, false, TextAlignmentOptions.Center);
            var legal = Wp15Ui.Text(Safe, "By playing you accept the Terms of Service and Privacy Policy", Wp15Anchor.Bottom, 0, 48, 1400, 40, 24, T.textMuted, false, TextAlignmentOptions.Center);
            var settings = Wp15Ui.IconButton(Safe, "gear", "Settings", Wp15Anchor.TopRight, 48, 28);
            settings.Clicked += Route(Wp15Router.Settings);
            // 24 Dec motion pass: logo punch-in with a big overshoot + light sweep, then title, tagline and the buttons rise one by one
            Wp15Motion.LogoShine(crest, 3.2f, .55f);
            Enter(crest, Wp15Enter.Pop, .02f); Enter(title, Wp15Enter.SlideUp, .14f); Enter(tag, Wp15Enter.Fade, .22f);
            Enter(guest, Wp15Enter.SlideUp, .3f); Enter(emailBtn, Wp15Enter.SlideUp, .34f); Enter(createBtn, Wp15Enter.SlideUp, .38f); Enter(status, Wp15Enter.SlideUp, .4f); Enter(legal, Wp15Enter.SlideUp, .44f); Enter(settings, Wp15Enter.Pop, .3f);
            logo = crest.rectTransform;
            if (PlayFabConfig.EffectiveTitleId.Length == 0) UiText.Set(status, "Online accounts are not set up yet: play as guest.");
            BuildForm();
        }

        // ---------------------------------------------------------------- 25 Dec: email sign-in / register / forgot password (PlayFabAuthService)
        enum Mode { SignIn, Register, Forgot }
        Mode mode; RectTransform formRoot; TextMeshProUGUI formTitle, formMsg; TMP_InputField fEmail, fPass, fConfirm;
        Wp15Button formGo, formBack, formForgot, formSwitch; bool busy;

        TMP_InputField Field(Transform parent, string hint, bool secret)
        {
            var rt = Wp15Ui.Rect("Field_" + hint, parent, Wp15Anchor.Top, 0, 0, 800, 84);
            var bg = rt.gameObject.AddComponent<UnityEngine.UI.Image>(); bg.color = new Color(T.ink0.r, T.ink0.g, T.ink0.b, .92f); bg.raycastTarget = true;
            var hair = Wp15Glass.Hairline(rt, .5f); if (hair) Wp15Ui.FillWidth(hair.rectTransform, 0, 0, 82, 2);
            var area = new GameObject("Text Area", typeof(RectTransform), typeof(UnityEngine.UI.RectMask2D)); var art = (RectTransform)area.transform; art.SetParent(rt, false); Wp15Ui.Fill(art, 24, 6, 24, 6);
            var text = Wp15Ui.Text(art, "", Wp15Anchor.Center, 0, 0, 100, 40, 36, T.text, false, TextAlignmentOptions.MidlineLeft); Wp15Ui.Fill(text.rectTransform); text.enableAutoSizing = false; text.textWrappingMode = TextWrappingModes.NoWrap; text.overflowMode = TextOverflowModes.Overflow;
            var ph = Wp15Ui.Text(art, hint, Wp15Anchor.Center, 0, 0, 100, 40, 36, T.textMuted, false, TextAlignmentOptions.MidlineLeft); Wp15Ui.Fill(ph.rectTransform); ph.enableAutoSizing = false; ph.textWrappingMode = TextWrappingModes.NoWrap; ph.overflowMode = TextOverflowModes.Overflow;
            var input = rt.gameObject.AddComponent<TMP_InputField>();
            input.textViewport = art; input.textComponent = text; input.placeholder = ph; input.targetGraphic = bg; input.fontAsset = text.font; input.pointSize = 36;
            input.contentType = secret ? TMP_InputField.ContentType.Password : TMP_InputField.ContentType.EmailAddress;
            input.lineType = TMP_InputField.LineType.SingleLine; input.caretColor = T.reward; input.selectionColor = new Color(T.reward.r, T.reward.g, T.reward.b, .35f);
            return input;
        }

        void BuildForm()
        {   // a modal glass panel over the login screen (the dim blocks the buttons behind it); hidden until a button opens it
            formRoot = Wp15Ui.Rect("EmailForm", Safe); Wp15Ui.Fill(formRoot);
            var dim = Wp15Ui.Dim(formRoot, true); dim.color = new Color(.02f, .03f, .07f, .72f);
            var panel = Wp15Ui.Panel("FormPanel", formRoot, Wp15Anchor.Center, 0, 0, 1000, 820);
            var pr = panel.rectTransform;
            formTitle = Wp15Ui.Text(pr, "Sign in", Wp15Anchor.Top, 0, 36, 900, 90, 70, T.text, true, TextAlignmentOptions.Center); Wp15Style.Title(formTitle);
            fEmail = Field(pr, "Email", false); fPass = Field(pr, "Password", true); fConfirm = Field(pr, "Confirm password", true);
            formMsg = Wp15Ui.Text(pr, "", Wp15Anchor.Top, 0, 0, 860, 84, 28, T.textMuted, false, TextAlignmentOptions.Center);
            formGo = Wp15Ui.Button(pr, "Log in", null, Wp15Accent.Firm, Wp15ButtonSize.Medium, Wp15Anchor.Top, 0, 0, 560);
            formForgot = Wp15Ui.Button(pr, "Forgot password", null, Wp15Accent.Steel, Wp15ButtonSize.Small, Wp15Anchor.Top, 0, 0, 420);
            formSwitch = Wp15Ui.Button(pr, "Create account", null, Wp15Accent.Steel, Wp15ButtonSize.Small, Wp15Anchor.Top, 0, 0, 420);
            formBack = Wp15Ui.Button(pr, "Back", "back", Wp15Accent.Steel, Wp15ButtonSize.Small, Wp15Anchor.TopLeft, 30, 28, 220);
            formGo.Clicked += SubmitForm; formBack.Clicked += CloseForm;
            formForgot.Clicked += () => OpenForm(Mode.Forgot);
            formSwitch.Clicked += () => OpenForm(mode == Mode.Register ? Mode.SignIn : Mode.Register);
            formRoot.gameObject.SetActive(false);
        }

        static void Place(RectTransform rt, float y) { rt.anchoredPosition = new Vector2(rt.anchoredPosition.x, -y); }

        void OpenForm(Mode m)
        {
            mode = m; formRoot.gameObject.SetActive(true); busy = false; formMsg.text = "";
            if (PlayFabConfig.EffectiveTitleId.Length == 0) UiText.Set(formMsg, "Online accounts are not set up yet. Play as guest to continue.");
            formTitle.text = m == Mode.SignIn ? "Sign in" : m == Mode.Register ? "Create account" : "Reset password";
            formGo.SetLabel(m == Mode.SignIn ? "Log in" : m == Mode.Register ? "Create account" : "Send reset email");
            bool pass = m != Mode.Forgot, conf = m == Mode.Register;
            fPass.gameObject.SetActive(pass); fConfirm.gameObject.SetActive(conf);
            formForgot.gameObject.SetActive(m == Mode.SignIn);
            formSwitch.gameObject.SetActive(m != Mode.Forgot); formSwitch.SetLabel(m == Mode.Register ? "I have an account" : "Create account");
            float y = 160; Place(fEmail.GetComponent<RectTransform>(), y); y += 100;
            if (pass) { Place(fPass.GetComponent<RectTransform>(), y); y += 100; }
            if (conf) { Place(fConfirm.GetComponent<RectTransform>(), y); y += 100; }
            Place(formMsg.rectTransform, y); y += 100;
            Place(formGo.GetComponent<RectTransform>(), y); y += 130;
            Place(formForgot.GetComponent<RectTransform>(), y); Place(formSwitch.GetComponent<RectTransform>(), m == Mode.SignIn ? y + 100 : y);
            fEmail.text = m == Mode.Forgot || fEmail.text.Length > 0 ? fEmail.text : ""; fPass.text = ""; fConfirm.text = "";
            Wp15Motion.Pop(formRoot.GetChild(1) as RectTransform, 0f, .92f, .22f);
        }

        void CloseForm() { if (busy) return; formRoot.gameObject.SetActive(false); }

        void SubmitForm()
        {
            if (busy) return;
            string email = fEmail.text.Trim(), pass = fPass.text;
            if (mode == Mode.Register && pass != fConfirm.text) { formMsg.color = T.rival; UiText.Set(formMsg, "The two passwords are different."); return; }
            busy = true; formGo.Interactable = false; formMsg.color = T.textMuted; UiText.Set(formMsg, "One moment…");
            System.Action<bool, string> done = (ok, msg) =>
            {
                if (!this) return;
                busy = false; formGo.Interactable = true;
                if (mode == Mode.Forgot) { formMsg.color = ok ? T.firm : T.rival; UiText.Set(formMsg, msg); return; }
                if (ok) { formRoot.gameObject.SetActive(false); UiText.Set(status, ""); if (LoggedIn != null) LoggedIn(true); else GameManager.LoadScene(GameManager.SCENE_MAIN_MENU); }
                else { formMsg.color = T.rival; UiText.Set(formMsg, string.IsNullOrEmpty(msg) ? "That did not work. Check the details and try again." : msg); }
            };
            if (mode == Mode.SignIn) PlayFabAuthService.LoginEmail(email, pass, done);
            else if (mode == Mode.Register) PlayFabAuthService.RegisterEmail(email, pass, done);
            else PlayFabAuthService.ForgotPassword(email, done);
        }

        void Login()
        {
            guest.Interactable = false; UiText.Set(status, "Signing in…");
            PlayFabAuthService.LoginGuest((ok, msg) =>
            {
                if (!this) return;
                guest.Interactable = true;
                UiText.Set(status, ok ? "" : (string.IsNullOrEmpty(msg) ? "Could not sign in. Playing offline is still possible." : msg));
                if (LoggedIn != null) LoggedIn(ok);
                else if (ok) GameManager.LoadScene(GameManager.SCENE_MAIN_MENU);
            });
        }
    }
}
