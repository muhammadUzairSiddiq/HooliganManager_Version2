using HooliganManager.Frontend;
using TMPro;
using UnityEngine;

namespace HooliganManager.UIKit.Wp15
{
    /// <summary>Screen 01: Login. Current menu art, crest, Play as guest (PlayFab guest login), terms line.</summary>
    public sealed class Wp15LoginScreen : Wp15Screen
    {
        public System.Action<bool> LoggedIn;   // integration: load MainMenu on success
        Wp15Button guest; TextMeshProUGUI status; RectTransform logo;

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
            guest = Wp15Ui.Button(Safe, "Play as guest", "play", Wp15Accent.Firm, Wp15ButtonSize.Large, Wp15Anchor.Bottom, 0, 190, 700);
            guest.Clicked += Login; guest.gameObject.AddComponent<Wp15Breathe>().amount = .025f;
            status = Wp15Ui.Text(Safe, "", Wp15Anchor.Bottom, 0, 130, 1200, 44, 26, T.textMuted, false, TextAlignmentOptions.Center);
            var legal = Wp15Ui.Text(Safe, "By playing you accept the Terms of Service and Privacy Policy", Wp15Anchor.Bottom, 0, 48, 1400, 40, 24, T.textMuted, false, TextAlignmentOptions.Center);
            var settings = Wp15Ui.IconButton(Safe, "gear", "Settings", Wp15Anchor.TopRight, 48, 28);
            settings.Clicked += Route(Wp15Router.Settings);
            // 24 Dec motion pass: logo punch-in with a big overshoot + light sweep, then title, tagline and the buttons rise one by one
            Wp15Motion.LogoShine(crest, 3.2f, .55f);
            Enter(crest, Wp15Enter.Pop, .02f); Enter(title, Wp15Enter.SlideUp, .14f); Enter(tag, Wp15Enter.Fade, .22f);
            Enter(guest, Wp15Enter.SlideUp, .3f); Enter(status, Wp15Enter.SlideUp, .35f); Enter(legal, Wp15Enter.SlideUp, .4f); Enter(settings, Wp15Enter.Pop, .3f);
            logo = crest.rectTransform;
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
