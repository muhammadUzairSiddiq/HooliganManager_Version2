using HooliganManager.Frontend;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace HooliganManager.UIKit.Wp15
{
    /// <summary>Full-bleed RawImage of a Resources texture, cropped to cover any aspect (no stretching).</summary>
    public sealed class Wp15CoverImage : MonoBehaviour
    {
        /// <summary>The game's current main menu art (as SimpleShellLayout loads it).</summary>
        public const string MenuBackgroundPath = "M2Presentation/MainMenuBackground";
        public RawImage image; Vector2 lastSize;
        public static Wp15CoverImage Create(Transform parent, Texture tex, string name = "Background")
        {
            var rt = Wp15Ui.Rect(name, parent); Wp15Ui.Fill(rt);
            var c = rt.gameObject.AddComponent<Wp15CoverImage>();
            c.image = rt.gameObject.AddComponent<RawImage>(); c.image.texture = tex; c.image.raycastTarget = false;
            c.image.color = tex ? Color.white : Wp15Theme.Current.ink1;
            c.Fit(); return c;
        }
        void OnRectTransformDimensionsChange() => Fit();
        public void Fit()
        {
            if (!image || !image.texture) return;
            var size = ((RectTransform)transform).rect.size; if (size == lastSize || size.x <= 0 || size.y <= 0) return; lastSize = size;
            float texAspect = (float)image.texture.width / image.texture.height, rectAspect = size.x / size.y;
            image.uvRect = rectAspect > texAspect
                ? new Rect(0, (1 - texAspect / rectAspect) * .5f, 1, texAspect / rectAspect)
                : new Rect((1 - rectAspect / texAspect) * .5f, 0, rectAspect / texAspect, 1);
        }
    }

    /// <summary>
    /// Screen 02: Main Menu on the CURRENT background (Resources/M2Presentation/MainMenuBackground, as SimpleShellLayout loads it).
    /// Firm card top-left, currency bar + settings top-right, nav tiles on the left, news bottom-left, next matchday + PLAY bottom-right.
    /// </summary>
    public sealed class Wp15MainMenuScreen : Wp15Screen
    {
        TextMeshProUGUI firm, club, rank, matchday, opponent, payout; Wp15Meter rep, heat; Wp15Button play;
        Wp15Button shopTile;
        static PlayerData fresh;   // new-save defaults for the no-career card

        protected override void Build()
        {
            Wp15CoverImage.Create(Back, Resources.Load<Texture2D>(Wp15CoverImage.MenuBackgroundPath));
            Wp15MenuLife.Attach(Back, false);   // 24 Dec flair: drift, floodlight beams, smoke + flares (under the fades)
            Wp15Ui.Fade(Back, true, 280, .75f); Wp15Ui.Fade(Back, false, 420, .85f);

            // Firm card
            var card = Wp15Ui.Panel("FirmCard", Safe, Wp15Anchor.TopLeft, 48, 28, 720, 200);
            Wp15Ui.Image("Crest", card.transform, Wp15Anchor.Left, 22, 0, 140, 156, Wp15Atlas.Crest("firm"), Color.white);
            firm = Wp15Ui.Text(card.transform, "", Wp15Anchor.TopLeft, 186, 20, 500, 56, T.h2, T.text, true);
            club = Wp15Ui.Text(card.transform, "", Wp15Anchor.TopLeft, 186, 74, 500, 36, 26, T.textMuted);
            Wp15Ui.Icon(card.transform, "rep", Wp15Anchor.TopLeft, 186, 124, 34, T.reward);
            rep = Wp15Ui.Meter(card.transform, Wp15Anchor.TopLeft, 230, 134, 200, 16, 0, T.reward);
            Wp15Ui.Icon(card.transform, "heat", Wp15Anchor.TopLeft, 452, 124, 34, T.rival);
            heat = Wp15Ui.Meter(card.transform, Wp15Anchor.TopLeft, 496, 134, 180, 16, 0, T.rival);
            rank = Wp15Ui.Text(card.transform, "", Wp15Anchor.TopRight, 22, 18, 160, 40, 28, T.reward, true, TextAlignmentOptions.MidlineRight);
            var cardBtn = card.gameObject.AddComponent<Button>(); cardBtn.transition = Selectable.Transition.None; cardBtn.onClick.AddListener(() => Go("club"));
            // 24 Dec: career per mode (level, progress through the levels, next unlock), under the firm card and right of the nav
            var hc = Wp15CareerStrip.Create(Safe, PlayerProgression.Mode.Hooligan, Wp15Anchor.TopLeft, 300, 248, 720, 76, "Hooligan career");
            var pc = Wp15CareerStrip.Create(Safe, PlayerProgression.Mode.Police, Wp15Anchor.TopLeft, 300, 336, 720, 76, "Police career");
            Enter((RectTransform)hc.transform, Wp15Enter.SlideRight, .06f); Enter((RectTransform)pc.transform, Wp15Enter.SlideRight, .1f);
            Enter(card, Wp15Enter.SlideRight, 0f);

            var bar = Wp15CurrencyBar.Create(Safe, Wp15Anchor.TopRight, 160, 28);
            var gear = Wp15Ui.IconButton(Safe, "gear", "Settings", Wp15Anchor.TopRight, 48, 28);
            gear.Clicked += Route(Wp15Router.Settings);
            Enter(bar, Wp15Enter.SlideLeft, .05f); Enter(gear, Wp15Enter.Pop, .1f);

            // Nav tiles
            var nav = Wp15Ui.Rect("Nav", Safe, Wp15Anchor.Left, 48, 40, 200, 660); Wp15Ui.Column(nav, 24);
            NavTile(nav, "crew", "Crew", "squad", T.firm);
            NavTile(nav, "flag", "Objectives", "missions", T.police);
            NavTile(nav, "cart", "Shop", "shop", T.reward);
            NavTile(nav, "trophy", "Ranks", "rankings", T.steelHi);
            Enter(nav, Wp15Enter.SlideRight, .08f);
            Wp15MenuLife.Character(Safe, "leader", Wp15Anchor.BottomRight, 700, 36, 430);   // 24 Dec flair: posed firm leader between the news strip and the matchday card

            // News strip
            var news = Wp15Ui.Panel("News", Safe, Wp15Anchor.BottomLeft, 300, 40, 900, 150, null, null, false);
            Wp15Ui.Tag(news.transform, "News", T.rival, Color.white, Wp15Anchor.TopLeft, 24, 20, 40, 24);
            Wp15Ui.Text(news.transform, "Rival firm spotted near the docks. Police patrols doubled for matchday.", Wp15Anchor.TopLeft, 24, 70, 850, 64, 28, T.text);
            payout = Wp15Ui.Text(news.transform, "", Wp15Anchor.TopRight, 24, 20, 420, 40, 24, T.firm, true, TextAlignmentOptions.MidlineRight);
            Enter(news, Wp15Enter.SlideUp, .18f);

            // Next matchday + PLAY
            var next = Wp15Ui.Panel("NextMatch", Safe, Wp15Anchor.BottomRight, 48, 196, 620, 190, "Next matchday", T.rival);
            matchday = Wp15Ui.Text(next.transform, "", Wp15Anchor.TopLeft, 46, 76, 540, 50, T.h3, T.text, true);
            opponent = Wp15Ui.Text(next.transform, "", Wp15Anchor.TopLeft, 46, 126, 540, 40, 26, T.textMuted);
            play = Wp15Ui.Button(Safe, "Play", "play", Wp15Accent.Firm, Wp15ButtonSize.Large, Wp15Anchor.BottomRight, 48, 48, 620);
            bool newPlayer = NewPlayer();
            play.Primary(); play.Clicked += Route(newPlayer ? "mode:home" : Wp15Router.Play); play.gameObject.AddComponent<Wp15Breathe>().amount = .025f;
            if (newPlayer)
            {   // 24 Dec first launch: START goes straight into Hooligan level 1 (no mode select, no popups); Police is one tap away
                play.SetLabel("START"); play.GetComponent<Wp15Breathe>().amount = .06f;
                var police = Wp15Ui.Button(Safe, "Play Police instead", "van", Wp15Accent.Police, Wp15ButtonSize.Medium, Wp15Anchor.BottomRight, 48, 196, 620);
                police.Clicked += Route("mode:police"); Enter(police, Wp15Enter.Pop, .36f);
                next.gameObject.SetActive(false);   // the matchday card waits until the first career exists
            }
            Enter(next, Wp15Enter.SlideLeft, .2f); Enter(play, Wp15Enter.Pop, .3f);
        }

        /// <summary>24 Dec: brand-new player = no Hooligan and no Police save yet. Returning players keep the normal menu.</summary>
        static bool NewPlayer()
        {
            var mm = UnityEngine.Object.FindFirstObjectByType<MainMenuController>();
            return mm && !mm.Wp15SaveExists(false) && !mm.Wp15SaveExists(true);
        }

        void NavTile(Transform parent, string icon, string label, string action, Color c)
        {
            var b = Wp15Ui.CommandTile(parent, icon, label, c, 144); Wp15Ui.Size(b, 200, 144);
            if (action == "shop") shopTile = b;
            b.Clicked += Route(action);
        }

        protected override void OnShown() => Refresh();

        /// <summary>Reads the save; call again after returning from another screen.</summary>
        public void Refresh()
        {
            var d = GameManager.Data;
            // 23 Dec: before a career exists the card shows the new-save defaults (club, first fixture), never blanks
            var p = d ?? (fresh ??= new PlayerData());
            UiText.Set(firm, d != null && !string.IsNullOrEmpty(d.FirmName) ? d.FirmName : "Start your firm");
            UiText.Set(club, string.IsNullOrEmpty(p.ClubName) ? "North City FC" : p.ClubName);
            rep.Set(Mathf.Clamp01(Mathf.Max(d != null ? 0f : .08f, p.Reputation / 100f))); heat.Set(Mathf.Clamp01(p.PoliceHeat / 5f));
            if (d != null && d.Ranking > 0) rank.SetText("#{0}", d.Ranking); else UiText.Set(rank, "New");
            matchday.SetText("Matchday {0}", Mathf.Max(1, p.MatchDay));
            UiText.Set(opponent, "vs " + (string.IsNullOrEmpty(p.RivalClubName) ? "East Town FC" : p.RivalClubName));
            var s = DailyRewardService.Status(out _, out _);
            if (shopTile)
            {   // 23 Dec premium: red badge = free things waiting in the shop (login claim + ads ready now)
                int n = s == DailyStatus.Ready ? 1 : 0;
                foreach (var v in AdOfferService.Views()) if (v.CanWatch) n++;
                shopTile.SetBadge(n);
            }
            UiText.Set(payout, s == DailyStatus.Ready ? "Daily reward ready" : "");
        }
    }

    /// <summary>Screen 03: Mode selection. Three cards: Home turf, Away day, Police. Routes "mode:home" / "mode:away" / "mode:police".</summary>
    public sealed class Wp15ModeSelectScreen : Wp15Screen
    {
        protected override void Build()
        {
            Wp15CoverImage.Create(Back, Resources.Load<Texture2D>(Wp15CoverImage.MenuBackgroundPath));
            var dim = Wp15Ui.Dim(Back, false); dim.color = new Color(T.dim.r, T.dim.g, T.dim.b, .82f);
            Wp15MenuLife.Attach(Back, false, true);   // 24 Dec flair: life above the dim so it reads
            var back = Wp15Ui.IconButton(Safe, "back", "Back", Wp15Anchor.TopLeft, 48, 28); back.Clicked += Route(Wp15Router.Menu);
            var title = Wp15Ui.Text(Safe, "Choose your side", Wp15Anchor.TopLeft, 160, 28, 900, 88, T.h1, T.text, true);
            Wp15CurrencyBar.Create(Safe, Wp15Anchor.TopRight, 48, 28);
            Enter(back, Wp15Enter.SlideRight, 0); Enter(title, Wp15Enter.SlideRight, .04f);

            var row = Wp15Ui.Rect("Cards", Safe); Wp15Ui.Fill(row, 120, 120, 120, 170);
            { var hl = Wp15Ui.Row(row, 48, TextAnchor.MiddleCenter, true); hl.childControlHeight = true; hl.childForceExpandHeight = true; }   // 23 Dec: cards fill the row height (they collapsed to their tiny preferred height)
            Card(row, "Home turf", "Defend your streets", "firm", Wp15Accent.Firm, "mode:home", .1f);
            Card(row, "Away day", "Take the fight to them", "rival", Wp15Accent.Rival, "mode:away", .17f);
            Card(row, "Police", "Keep the city calm", "police", Wp15Accent.Police, "mode:police", .24f);
        }

        void Card(Transform parent, string name, string line, string crest, Wp15Accent accent, string action, float delay)
        {
            var card = Wp15Ui.Panel("Mode_" + crest, parent, Wp15Anchor.Center, 0, 0, 600, 760, null, null, true);
            var top = Wp15Ui.Image("Band", card.transform, Wp15Atlas.Get("fadeV"), new Color(T.Accent(accent).r, T.Accent(accent).g, T.Accent(accent).b, .35f));
            Wp15Ui.FillWidth(top.rectTransform, 2, 2, 2, 360);
            Wp15MenuLife.Character(card.transform, crest == "police" ? "commander" : "leader", Wp15Anchor.Top, 150, 64, 300, crest == "rival");   // 24 Dec flair: posed character behind the crest
            Wp15Ui.Image("Crest", card.transform, Wp15Anchor.Top, 0, 70, 240, 266, Wp15Atlas.Crest(crest), Color.white);
            Wp15Ui.Text(card.transform, name, Wp15Anchor.Top, 0, 380, 540, 70, T.h1, T.text, true, TextAlignmentOptions.Center);
            Wp15Ui.Text(card.transform, line, Wp15Anchor.Top, 0, 456, 540, 44, 28, T.textMuted, false, TextAlignmentOptions.Center);
            Wp15CareerStrip.Create(card.transform, crest == "police" ? PlayerProgression.Mode.Police : PlayerProgression.Mode.Hooligan, Wp15Anchor.Top, 0, 520, 540, 76);   // 24 Dec: career level + next unlock per mode
            var b = Wp15Ui.Button(card.transform, "Select", "play", accent, Wp15ButtonSize.Medium, Wp15Anchor.Bottom, 0, 40, 480); b.Primary();
            b.Clicked += Route(action);
            var hit = card.gameObject.AddComponent<Button>(); hit.transition = Selectable.Transition.None;
            hit.onClick.AddListener(() => { Wp15Motion.Punch(card.rectTransform, 1.04f); Go(action); });
            Enter(card, Wp15Enter.SlideUp, delay);
        }
    }
}
