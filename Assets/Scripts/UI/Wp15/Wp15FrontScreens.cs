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
    /// Screen 02: Main Menu on the CURRENT background (Resources/M2Presentation/MainMenuBackground).
    /// 24 Dec menu pass (developer: "no proper buttons, useless clutter"), mobile-strategy conventions:
    /// top-left profile chip (crest, crew, level + XP bar) with a small next-match card under it; top-right cash + gems only and the
    /// gear; left a column of 4 round icon buttons with short labels and badges; leader on the left third; right three big mode cards
    /// (HOME / AWAY / POLICE, level or lock per PlayerProgression) over one hero PLAY button. News is one toast per session, no ticker.
    /// </summary>
    public sealed class Wp15MainMenuScreen : Wp15Screen
    {
        const string ModeKey = "wp15.menu.mode";
        static readonly string[] Modes = { "home", "away", "police" };
        static bool toastShown;

        TextMeshProUGUI firm, level, matchday; Wp15Meter xp; Wp15Button play; Image nextCard;
        Wp15Button shopTile;
        readonly Image[] cardRing = new Image[3], cardLock = new Image[3];
        readonly TextMeshProUGUI[] cardLine = new TextMeshProUGUI[3];
        readonly RectTransform[] cards = new RectTransform[3];
        int selected; bool newPlayer;

        protected override void Build()
        {
            Wp15CoverImage.Create(Back, Resources.Load<Texture2D>(Wp15CoverImage.MenuBackgroundPath));
            Wp15MenuLife.Attach(Back, false);
            Wp15Ui.Fade(Back, true, 280, .75f); Wp15Ui.Fade(Back, false, 420, .85f);
            newPlayer = NewPlayer();

            // ---- top-left: profile chip
            var card = Wp15Ui.Panel("Profile", Safe, Wp15Anchor.TopLeft, 48, 28, 620, 150);
            Wp15Ui.Image("Crest", card.transform, Wp15Anchor.Left, 14, 0, 112, 124, Wp15Atlas.Crest("firm"), Color.white);
            firm = Wp15Ui.Text(card.transform, "", Wp15Anchor.TopLeft, 142, 16, 450, 56, T.h2, T.text, true);
            firm.enableAutoSizing = true; firm.fontSizeMin = 36; firm.fontSizeMax = T.h2;
            level = Wp15Ui.Text(card.transform, "", Wp15Anchor.TopLeft, 142, 80, 130, 48, 36, T.reward, true);
            xp = Wp15Ui.Meter(card.transform, Wp15Anchor.TopLeft, 280, 96, 300, 18, 0, T.reward);
            var cardBtn = card.gameObject.AddComponent<Button>(); cardBtn.transition = Selectable.Transition.None; cardBtn.onClick.AddListener(() => Go("club"));
            Enter(card, Wp15Enter.SlideRight, 0f);

            // ---- small next-match card under the profile
            nextCard = Wp15Ui.Panel("NextMatch", Safe, Wp15Anchor.TopLeft, 48, 192, 620, 104, null, null, false);
            Wp15Ui.Text(nextCard.transform, "Next match", Wp15Anchor.TopLeft, 24, 10, 300, 40, 30, T.rival, true);
            matchday = Wp15Ui.Text(nextCard.transform, "", Wp15Anchor.TopLeft, 24, 50, 572, 44, 32, T.text);
            matchday.enableAutoSizing = true; matchday.fontSizeMin = 35; matchday.fontSizeMax = 36;
            if (newPlayer) nextCard.gameObject.SetActive(false);   // waits until the first career exists
            Enter(nextCard, Wp15Enter.SlideRight, .05f);

            // ---- top-right: cash + gems, settings gear
            var bar = Wp15CurrencyBar.Create(Safe, Wp15Anchor.TopRight, 160, 28, true, true);
            var gear = Wp15Ui.IconButton(Safe, "gear", "Settings", Wp15Anchor.TopRight, 48, 20, 88);
            gear.Clicked += Route(Wp15Router.Settings);
            Enter(bar, Wp15Enter.SlideLeft, .05f); Enter(gear, Wp15Enter.Pop, .1f);

            // ---- left: 4 round icon buttons with short labels
            var nav = Wp15Ui.Rect("Nav", Safe, Wp15Anchor.TopLeft, 48, 330, 170, 4 * 172); Wp15Ui.Column(nav, 12);
            Nav(nav, "crew", "Crew", "squad");
            Nav(nav, "flag", "Missions", "missions");
            Nav(nav, "cart", "Shop", "shop");
            Nav(nav, "trophy", "Ranks", "rankings");
            Enter(nav, Wp15Enter.SlideRight, .08f);

            // ---- leader on the left third, between the nav column and the mode cards
            Wp15MenuLife.Character(Safe, "leader", Wp15Anchor.BottomLeft, 250, 0, 520);

            // ---- right: three mode cards over the hero PLAY button
            const float blockW = 930f, cardW = 296f, cardH = 330f;
            play = Wp15Ui.Button(Safe, "Play", "play", Wp15Accent.Firm, Wp15ButtonSize.Large, Wp15Anchor.BottomRight, 48, 40, blockW);
            play.Primary(); play.Clicked += OnPlay; play.gameObject.AddComponent<Wp15Breathe>().amount = newPlayer ? .06f : .025f;
            play.gameObject.AddComponent<Wp15Heartbeat>();   // 24 Dec motion pass: hero PLAY punches + wobbles every 3 s (shine from Primary)
            var row = Wp15Ui.Rect("Modes", Safe, Wp15Anchor.BottomRight, 48, 40 + T.buttonLarge + 26, blockW, cardH);
            Wp15Ui.Row(row, (blockW - 3 * cardW) / 2f, TextAnchor.MiddleCenter);
            ModeCard(row, 0, "Home", "firm", Wp15Accent.Firm, cardW, cardH);
            ModeCard(row, 1, "Away", "rival", Wp15Accent.Rival, cardW, cardH);
            ModeCard(row, 2, "Police", "police", Wp15Accent.Police, cardW, cardH);
            Enter(row, Wp15Enter.SlideLeft, .16f); Enter(play, Wp15Enter.Pop, .3f);

            selected = newPlayer ? 0 : Mathf.Clamp(PlayerPrefs.GetInt(ModeKey, 0), 0, 2);
        }

        /// <summary>24 Dec: brand-new player = no Hooligan and no Police save yet. Returning players keep the normal menu.</summary>
        static bool NewPlayer()
        {
            var mm = UnityEngine.Object.FindFirstObjectByType<MainMenuController>();
            return mm && !mm.Wp15SaveExists(false) && !mm.Wp15SaveExists(true);
        }

        void Nav(RectTransform parent, string icon, string label, string action)
        {
            var slot = Wp15Ui.Rect("Nav_" + label, parent); Wp15Ui.Size(slot, 170, 160);
            var b = Wp15Ui.IconButton(slot, icon, label, Wp15Anchor.Top, 0, 0, 116, Wp15Accent.Police);
            Wp15Ui.Text(slot, label, Wp15Anchor.Top, 0, 118, 170, 42, 35, T.text, true, TextAlignmentOptions.Center);
            if (action == "shop") shopTile = b;
            b.Clicked += Route(action);
        }

        static bool Locked(int i) => i == 1 && !PlayerProgression.IsUnlocked(PlayerProgression.F.AwayDay);

        void ModeCard(RectTransform parent, int i, string name, string crest, Wp15Accent accent, float w, float h)
        {
            var c = Wp15Ui.Panel("Mode_" + crest, parent, Wp15Anchor.Center, 0, 0, w, h, null, null, true);
            Wp15Ui.Size(c, w, h); cards[i] = c.rectTransform;
            var ac = T.Accent(accent);
            var band = Wp15Ui.Image("Band", c.transform, Wp15Atlas.Get("fadeV"), new Color(ac.r, ac.g, ac.b, .45f));
            Wp15Ui.FillWidth(band.rectTransform, 2, 2, 2, 170);
            Wp15Ui.Image("Crest", c.transform, Wp15Anchor.Top, 0, 18, 140, 156, Wp15Atlas.Crest(crest), Color.white);
            var t = Wp15Ui.Text(c.transform, name, Wp15Anchor.Top, 0, 184, w - 24, 56, 44, T.text, true, TextAlignmentOptions.Center);
            Wp15Style.Title(t, accent == Wp15Accent.Police);
            cardLine[i] = Wp15Ui.Text(c.transform, "", Wp15Anchor.Top, 0, 246, w - 24, 44, 35, T.textMuted, false, TextAlignmentOptions.Center);
            cardRing[i] = Wp15Ui.Image("Ring", c.transform, Wp15Atlas.Get("frame"), ac); Wp15Ui.Fill(cardRing[i].rectTransform, -8, -8, -8, -8);
            cardRing[i].raycastTarget = false; cardRing[i].enabled = false; cardRing[i].transform.SetAsFirstSibling();   // 24 Dec: the ring is a solid slice sprite: behind the card it is a coloured outline, in front it was a flat box over the whole card (HOME card)
            cardLock[i] = Wp15Ui.Image("Lock", c.transform, Wp15Anchor.Top, 0, 40, 96, 96, Wp15Atlas.Icon("lock"), Color.white);
            cardLock[i].raycastTarget = false; cardLock[i].enabled = false;
            var hit = c.gameObject.AddComponent<Button>(); hit.transition = Selectable.Transition.None;
            int k = i; hit.onClick.AddListener(() => Pick(k, true));
        }

        void Pick(int i, bool tapped)
        {
            if (Locked(i))
            {
                Wp15Motion.Shake(cards[i], 8f); Wp15Sfx.Error();
                int at = PlayerProgression.UnlockLevel(PlayerProgression.F.AwayDay);
                Wp15Toast.Show(at > 0 ? $"Away days unlock at Hooligan level {at}" : "Away days unlock later in your career");
                return;
            }
            selected = i; PlayerPrefs.SetInt(ModeKey, i);
            for (int k = 0; k < 3; k++) if (cardRing[k]) cardRing[k].enabled = k == selected;
            if (tapped) { Wp15Motion.Punch(cards[i], 1.06f, .2f); Wp15Sfx.Play("tap", Wp15Sfx.Group.Ui, .7f); }
        }

        void OnPlay()
        {
            if (Locked(selected)) selected = 0;
            Go("mode:" + Modes[selected]);
        }

        protected override void OnShown() => Refresh();

        /// <summary>Reads the save; call again after returning from another screen.</summary>
        public void Refresh()
        {
            var d = GameManager.Data;
            var p = d ?? (fresh ??= new PlayerData());
            UiText.Set(firm, d != null && !string.IsNullOrEmpty(d.FirmName) ? d.FirmName : "Start your firm");
            int lv = PlayerProgression.Level(PlayerProgression.Mode.Hooligan), max = PlayerProgression.LevelCount(PlayerProgression.Mode.Hooligan);
            level.SetText("Lv {0}", Mathf.Min(lv, max));
            xp.Set(Mathf.Clamp01((lv - 1) / (float)max + .04f));
            UiText.Set(matchday, $"Matchday {Mathf.Max(1, p.MatchDay)}  vs {(string.IsNullOrEmpty(p.RivalClubName) ? "East Town FC" : p.RivalClubName)}");
            for (int i = 0; i < 3; i++)
            {
                bool locked = Locked(i);
                var mode = i == 2 ? PlayerProgression.Mode.Police : PlayerProgression.Mode.Hooligan;
                int ml = Mathf.Min(PlayerProgression.Level(mode), PlayerProgression.LevelCount(mode));
                if (locked) { int at = PlayerProgression.UnlockLevel(PlayerProgression.F.AwayDay); UiText.Set(cardLine[i], at > 0 ? $"Unlocks at Lv {at}" : "Locked"); }
                else UiText.Set(cardLine[i], i == 1 ? "Take it to them" : $"Level {ml}");
                if (cardLock[i]) cardLock[i].enabled = locked;
                var g = cards[i] ? cards[i].GetComponent<CanvasGroup>() ?? cards[i].gameObject.AddComponent<CanvasGroup>() : null;
                if (g) g.alpha = locked ? .6f : 1f;
            }
            if (Locked(selected)) selected = 0;
            Pick(selected, false);
            play.SetLabel(newPlayer ? "Start" : "Play");

            var s = DailyRewardService.Status(out _, out _);
            if (shopTile)
            {   // red badge = free things waiting in the shop (login claim + ads ready now)
                int n = s == DailyStatus.Ready ? 1 : 0;
                foreach (var v in AdOfferService.Views()) if (v.CanWatch) n++;
                shopTile.SetBadge(n);
            }
            if (!toastShown && !newPlayer && Application.isPlaying)
            {   // the old news ticker, now one line that slides in once per session
                toastShown = true;
                Wp15Toast.Show(s == DailyStatus.Ready ? "Daily reward ready in the Shop" : "Rival firm spotted near the docks");
            }
        }

        static PlayerData fresh;   // new-save defaults for the no-career card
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
