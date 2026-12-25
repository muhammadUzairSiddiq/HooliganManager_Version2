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
    /// 24 Dec approved "Floodlit Night" layout (Artifacts/UI/Mockups/01_Main.png; units = mockup px x 1.25):
    /// top-left profile chip (crew crest emblem, level badge, crew, level bar); top-right cash + gems pills and the gear; left a column of
    /// 4 round glass buttons (Crew, Missions, Shop, Ranks); right a Next Match strip, a crew card (big crew crest, crew name, lads, strength,
    /// next unlock) beside "Today's objectives" (this matchday's FirmMissions, progress, Claim), and the big PLAY that opens Mode Select.
    /// News is one toast per session, no ticker.
    /// </summary>
    public sealed class Wp15MainMenuScreen : Wp15Screen
    {
        static bool toastShown;

        TextMeshProUGUI firm, levelBadge, levelLine, matchday, crewName, crewLads, crewStr, crewNext, objDay;
        Wp15Meter xp; Wp15Button play; Image nextCard; Image chipCrest, crewCrest; Wp15Button shopTile, missionsTile; RectTransform objRows;
        bool newPlayer;

        static readonly Color Eyebrow = Wp15Glass.Gold, GreenEyebrow = Wp15Theme.Hex(0x7CF0AE);

        /// <summary>24 Dec developer: no characters in the UI. 3D emblem from the icon atlas ("crest", "coach", "helmet"...).</summary>
        public static Sprite Emblem(string id) => Wp15Atlas.Icon(id);

        protected override void Build()
        {
            Wp15CoverImage.Create(Back, Resources.Load<Texture2D>(Wp15CoverImage.MenuBackgroundPath));
            Wp15MenuLife.Attach(Back, false);
            Wp15Ui.Fade(Back, true, 300, .7f); Wp15Ui.Fade(Back, false, 560, .9f);
            newPlayer = NewPlayer();

            // ---- top-left: profile chip (560x120 px)
            var card = Wp15Ui.Panel("Profile", Safe, Wp15Anchor.TopLeft, 60, 50, 700, 150);
            var frame = Wp15Ui.Image("PortraitFrame", card.transform, Wp15Anchor.Left, 10, 0, 130, 130, Wp15Glass.Round, Color.white);
            chipCrest = Wp15Crest.Create(frame.transform, Wp15Anchor.Center, 0, 0, 104, GameManager.Data);   // 25 Dec: the firm crest is the avatar (no faces in menus)
            var badge = Wp15Ui.Image("LevelBadge", frame.transform, Wp15Anchor.BottomRight, -10, -10, 60, 60, Wp15Atlas.Get("circle"), Wp15Glass.Gold);
            levelBadge = Wp15Ui.Text(badge.transform, "1", Wp15Anchor.Center, 0, 0, 56, 56, 33, Wp15Theme.Hex(0x3A2205), true, TextAlignmentOptions.Center);
            levelBadge.fontSharedMaterial = levelBadge.font ? levelBadge.font.material : levelBadge.fontSharedMaterial;
            firm = Wp15Ui.Text(card.transform, "", Wp15Anchor.TopLeft, 166, 22, 510, 60, 45, T.text, true);
            xp = Wp15Ui.Meter(card.transform, Wp15Anchor.TopLeft, 166, 100, 300, 15, 0, Wp15Glass.Gold);
            levelLine = Wp15Ui.Text(card.transform, "", Wp15Anchor.TopLeft, 482, 86, 200, 44, 30, Wp15Glass.GoldLight);
            var cardBtn = card.gameObject.AddComponent<Button>(); cardBtn.transition = Selectable.Transition.None; cardBtn.onClick.AddListener(() => Go("profile"));   // 25 Dec: profile page
            Enter(card, Wp15Enter.SlideRight, 0f);

            // ---- top-right: cash + gems, settings gear
            // 24 Dec: gear and pills share one centre line (y 64 + 36 = 100) with a 28-unit gap; the gear is 88 so it sits inside the safe edge
            var bar = Wp15CurrencyBar.Create(Safe, Wp15Anchor.TopRight, 60 + 88 + 28, 64, true, true);
            var gear = Wp15Ui.IconButton(Safe, "gear", "Settings", Wp15Anchor.TopRight, 60, 56, 88);
            gear.Clicked += Route(Wp15Router.Settings);
            Enter(bar, Wp15Enter.SlideLeft, .05f); Enter(gear, Wp15Enter.Pop, .1f);

            // ---- left: 4 round glass buttons (112 px) with labels
            var nav = Wp15Ui.Rect("Nav", Safe, Wp15Anchor.TopLeft, 60, 270, 170, 4 * 192 + 3 * 30); Wp15Ui.Column(nav, 30);
            Nav(nav, "crew", "Crew", "squad");
            missionsTile = Nav(nav, "flag", "Missions", "missions");
            shopTile = Nav(nav, "cart", "Shop", "shop");
            Nav(nav, "trophy", "Ranks", "rankings");
            Enter(nav, Wp15Enter.SlideRight, .08f);

            // ---- 25 Dec: Exit (Android / Windows; Apple rejects quit buttons, so none on iOS). Android back opens the same confirm.
            if (Wp15Exit.Allowed)
            {
                var exit = Wp15Ui.IconButton(Safe, "close", "Exit game", Wp15Anchor.BottomLeft, 75, 44, 96, Wp15Accent.Steel);
                exit.Clicked += Wp15Exit.Confirm;
                Wp15Ui.Text(Safe, "Exit", Wp15Anchor.BottomLeft, 186, 68, 200, 48, 32, T.textMuted, true);
                Enter(exit, Wp15Enter.SlideRight, .14f);
            }
            if (Application.isPlaying && !GetComponent<Wp15BackKey>()) gameObject.AddComponent<Wp15BackKey>();

            // ---- right block (888 px wide): next match strip, crew card + today's objectives, PLAY
            const float blockW = 1110f, right = 60f;
            nextCard = Wp15Ui.Panel("NextMatch", Safe, Wp15Anchor.TopRight, right, 500, blockW, 120, null, null, false);
            Wp15Ui.Image("Clock", nextCard.transform, Wp15Anchor.Left, 10, 0, 100, 100, Wp15Atlas.Icon("clock"), Color.white).preserveAspect = true;
            EyebrowText(nextCard.transform, "Next match", Wp15Anchor.TopLeft, 130, 20, 400, Eyebrow);
            matchday = Wp15Ui.Text(nextCard.transform, "", Wp15Anchor.TopLeft, 130, 52, blockW - 160, 56, 40, T.text, true);
            if (newPlayer) nextCard.gameObject.SetActive(false);   // waits until the first career exists
            Enter(nextCard, Wp15Enter.SlideLeft, .1f);

            BuildCrewCard(right + 680 + 30, 650);
            BuildObjectives(right, 650, 680, 450);

            play = Wp15Ui.Button(Safe, "Play", "play", Wp15Accent.Firm, Wp15ButtonSize.Large, Wp15Anchor.BottomRight, right, 60, blockW);
            play.Primary(); play.Clicked += OnPlay; play.gameObject.AddComponent<Wp15Breathe>().amount = newPlayer ? .06f : .025f;
            play.gameObject.AddComponent<Wp15Heartbeat>();   // hero PLAY punches + wobbles every 3 s (shine from Primary)
            Enter(play, Wp15Enter.Pop, .3f);
        }

        static TextMeshProUGUI EyebrowText(Transform parent, string text, Wp15Anchor a, float x, float y, float w, Color c)
        {   // small tracked caps label (Barlow, 18 px)
            var t = Wp15Ui.Text(parent, text.ToUpperInvariant(), a, x, y, w, 30, 23, c);
            t.characterSpacing = 18; t.fontStyle = FontStyles.Bold; t.enableAutoSizing = false; return t;
        }

        void BuildCrewCard(float x, float y)
        {
            const float w = 400, h = 450;
            var c = Wp15Ui.Panel("Crew", Safe, Wp15Anchor.TopRight, x, y, w, h);
            var glow = Wp15Ui.Image("Glow", c.transform, Wp15Anchor.Top, 0, 10, 360, 300, Wp15Atlas.Get("glow"), new Color(.16f, .78f, .43f, .3f));
            var face = crewCrest = Wp15Crest.Create(c.transform, Wp15Anchor.Top, 0, 14, 230, GameManager.Data);
            { var sh = face.gameObject.AddComponent<Shadow>(); sh.effectColor = new Color(0, 0, 0, .55f); sh.effectDistance = new Vector2(0, -14); }
            face.gameObject.AddComponent<Wp15Breathe>().amount = .02f;
            EyebrowText(c.transform, "Your crew", Wp15Anchor.Top, 0, 246, w - 40, GreenEyebrow).alignment = TextAlignmentOptions.Center;
            crewName = Wp15Ui.Text(c.transform, "", Wp15Anchor.Top, 0, 280, w - 40, 52, 42, T.text, true, TextAlignmentOptions.Center);
            var stats = Wp15Ui.Rect("Stats", c.transform, Wp15Anchor.Top, 0, 340, w - 40, 50); Wp15Ui.Row(stats, 16, TextAnchor.MiddleCenter);
            crewLads = Stat(stats, "crew"); crewStr = Stat(stats, "attack");
            crewNext = Wp15Ui.Text(c.transform, "", Wp15Anchor.Bottom, 0, 24, w - 40, 40, 28, Wp15Glass.GoldLight, false, TextAlignmentOptions.Center);
            var hit = c.gameObject.AddComponent<Button>(); hit.transition = Selectable.Transition.None; hit.onClick.AddListener(() => Go("squad"));
            glow.raycastTarget = false;
            Enter(c, Wp15Enter.SlideUp, .16f);
        }

        TextMeshProUGUI Stat(RectTransform row, string icon)
        {
            var cell = Wp15Ui.Rect("Stat_" + icon, row); Wp15Ui.Size(cell, 160, 50);
            Wp15Ui.Image("Icon", cell, Wp15Anchor.Left, 0, 0, 50, 50, Wp15Atlas.Icon(icon), Color.white).preserveAspect = true;
            return Wp15Ui.Text(cell, "", Wp15Anchor.Left, 56, 0, 104, 50, 30, Wp15Glass.Body);
        }

        void BuildObjectives(float x, float y, float w, float h)
        {
            var p = Wp15Ui.Panel("Objectives", Safe, Wp15Anchor.TopRight, x, y, w, h);
            Wp15Ui.Text(p.transform, "Today's objectives", Wp15Anchor.TopLeft, 30, 22, 440, 52, 42, T.text, true);
            objDay = Wp15Ui.Text(p.transform, "", Wp15Anchor.TopRight, 30, 30, 200, 40, 28, Wp15Glass.Muted, false, TextAlignmentOptions.MidlineRight);
            objRows = Wp15Ui.Rect("Rows", p.transform); Wp15Ui.Fill(objRows, 24, 24, 24, 90);
            Wp15Ui.Column(objRows, 15);
            Enter(p, Wp15Enter.SlideUp, .2f);
        }

        static string IconFor(string id) =>
            id.EndsWith("crew") ? "crew" : id.EndsWith("morale") ? "flag" : id.EndsWith("funds") ? "cur_cash" : id.EndsWith("training") ? "attack" : "run";

        void FillObjectives(PlayerData d)
        {
            for (int i = objRows.childCount - 1; i >= 0; i--) Destroy(objRows.GetChild(i).gameObject);
            var list = d != null ? FirmMissions.Get(d, 1) : new FirmMissions.Mission[0];
            float rowW = 680 - 48; int shown = 0;
            var risers = new System.Collections.Generic.List<RectTransform>();   // the old rows are only destroyed at frame end
            foreach (var m in list)
            {
                if (shown == 3) break;
                bool claimed = FirmMissions.Claimed(d, m.id), ready = !claimed && m.progress >= m.target;
                if (claimed && list.Length - shown > 3) continue;   // prefer open objectives when there are more than three
                shown++;
                var row = Wp15Ui.Image("Obj_" + m.id, objRows, ready ? Wp15Glass.Panel(false) : Wp15Glass.Row, Color.white);
                risers.Add(row.rectTransform);
                row.type = Image.Type.Sliced; Wp15Ui.Size(row, rowW, 100);
                string ic = IconFor(m.id);
                Wp15Ui.Image("Icon", row.transform, Wp15Anchor.Left, 4, 0, 90, 90, ic.StartsWith("cur_") ? Wp15Atlas.Get(ic) : Wp15Atlas.Icon(ic), Color.white).preserveAspect = true;
                string title = System.Globalization.CultureInfo.InvariantCulture.TextInfo.ToTitleCase((m.title ?? "").ToLowerInvariant());
                Wp15Ui.Text(row.transform, title, Wp15Anchor.TopLeft, 110, 14, rowW - 290, 40, 30, claimed ? Wp15Glass.Muted : T.text);
                { var mm = Wp15Ui.Meter(row.transform, Wp15Anchor.TopLeft, 110, 66, rowW - 290, 12, m.target > 0 ? Mathf.Clamp01(m.progress / (float)m.target) : 1f, claimed ? Wp15Theme.Hex(0x22B862) : Wp15Glass.Gold); mm.Animate(mm.value, .7f, .15f + shown * .05f); }   // motion pass 2: bars fill
                if (ready)
                {
                    var b = Wp15Ui.Button(row.transform, "Claim", null, Wp15Accent.Reward, Wp15ButtonSize.Small, Wp15Anchor.Right, 14, 0, 150);
                    string id = m.id; int reward = m.reward;
                    b.Clicked += () =>
                    {
                        if (!FirmMissions.Claim(GameManager.Data, id)) return;
                        GameManager.Save(); Wp15Toast.Show($"+{reward:N0} cash");
                        Wp15Juice.FlyReward((RectTransform)b.transform, "cur_cash");   // coins fly to the cash pill, which bumps
                        Wp15Motion.Burst((RectTransform)b.transform, Wp15Glass.Gold, 12, 0f, 140f);
                        Refresh();
                    };
                    b.Primary();
                    if (Application.isPlaying) { var hb = b.gameObject.AddComponent<Wp15Heartbeat>(); hb.period = 2.4f; hb.punch = 1.06f; hb.degrees = 5f; }   // ready: wobbles
                }
                else
                {
                    string right = claimed ? "Done" : m.target >= 1000 ? $"{m.progress / 1000f:0.#}k / {m.target / 1000f:0.#}k" : $"{Mathf.Min(m.progress, m.target)} / {m.target}";
                    var t = Wp15Ui.Text(row.transform, right, Wp15Anchor.Right, 14, 0, 150, 60, 33, claimed ? Wp15Theme.Hex(0x7CF0AE) : Wp15Glass.Body, true, TextAlignmentOptions.Center);
                }
            }
            if (shown == 0) Wp15Ui.Text(objRows, "Start a career to get objectives", Wp15Anchor.TopLeft, 0, 0, rowW, 60, 30, Wp15Glass.Muted);
            Wp15Motion.Rise(risers.ToArray(), .15f, .05f);
        }

        /// <summary>24 Dec: brand-new player = no Hooligan and no Police save yet. Returning players keep the normal menu.</summary>
        static bool NewPlayer()
        {
            var mm = UnityEngine.Object.FindFirstObjectByType<MainMenuController>();
            return mm && !mm.Wp15SaveExists(false) && !mm.Wp15SaveExists(true);
        }

        Wp15Button Nav(RectTransform parent, string icon, string label, string action)
        {
            var slot = Wp15Ui.Rect("Nav_" + label, parent); Wp15Ui.Size(slot, 170, 192);
            var b = Wp15Ui.IconButton(slot, icon, label, Wp15Anchor.Top, 0, 0, 140, Wp15Accent.Steel);
            Wp15Ui.Text(slot, label, Wp15Anchor.Top, 0, 148, 190, 44, 35, T.text, true, TextAlignmentOptions.Center);
            b.Clicked += Route(action);
            return b;
        }

        /// <summary>PLAY opens Mode Select (Home / Away / Police), approved as is (mockup 02).</summary>
        void OnPlay() => Go(Wp15Router.Play);

        protected override void OnShown() => Refresh();

        /// <summary>Reads the save; call again after returning from another screen.</summary>
        public void Refresh()
        {
            var d = GameManager.Data;
            var p = d ?? (fresh ??= new PlayerData());
            string crew = d != null && !string.IsNullOrEmpty(d.FirmName) ? d.FirmName : "Start your firm";
            UiText.Set(firm, crew); UiText.Set(crewName, crew);
            Wp15Crest.Refresh(chipCrest, d); Wp15Crest.Refresh(crewCrest, d);
            // 24 Dec: no career yet (no save loaded, a new player, or an empty firm) = Level 1 with an empty bar. PlayerProgression.Level
            // returns "all done" without a save so that nothing is ever locked by accident; that must not show as L7 here.
            int ladsNow = d?.RecruitedAgents?.Count ?? 0;
            bool noCareer = d == null || newPlayer || (ladsNow == 0 && string.IsNullOrEmpty(d.FirmName));
            int max = PlayerProgression.LevelCount(PlayerProgression.Mode.Hooligan);
            int lv = noCareer ? 1 : PlayerProgression.Level(PlayerProgression.Mode.Hooligan);
            int shownLv = Mathf.Min(lv, max);
            levelBadge.SetText("{0}", shownLv);
            UiText.Set(levelLine, $"Level {shownLv} / {max}");
            { float xv = noCareer ? 0f : Mathf.Clamp01((lv - 1) / (float)max + .04f); if (Mathf.Abs(xv - xp.value) > .001f) xp.Animate(xv, .8f, .35f); }   // motion pass 2: fills when it changes
            UiText.Set(matchday, $"Matchday {Mathf.Max(1, p.MatchDay)}  <color=#A9B6C8>vs</color>  {(string.IsNullOrEmpty(p.RivalClubName) ? "East Town FC" : p.RivalClubName)}");

            int lads = d?.RecruitedAgents?.Count ?? 0; float str = 0;
            if (d?.RecruitedAgents != null) foreach (var a in d.RecruitedAgents) if (a != null) str += a.Strength;
            UiText.Set(crewLads, lads == 1 ? "1 lad" : $"{lads} lads");
            UiText.Set(crewStr, $"Str {Mathf.RoundToInt(str)}");
            bool more = Wp15Career.NextUnlock(PlayerProgression.Mode.Hooligan, out var next, out _);
            UiText.Set(crewNext, noCareer ? "Press Play to start your firm" : more ? $"Next unlock: {next} · Lv {Mathf.Min(lv + 1, max)}" : "Every feature unlocked");
            UiText.Set(objDay, $"Matchday {Mathf.Max(1, p.MatchDay)}");
            FillObjectives(d);
            play.SetLabel(newPlayer ? "Start" : "Play");

            var s = DailyRewardService.Status(out _, out _);
            if (shopTile)
            {   // red badge = free things waiting in the shop (login claim + ads ready now)
                int n = s == DailyStatus.Ready ? 1 : 0;
                foreach (var v in AdOfferService.Views()) if (v.CanWatch && !v.forCrew) n++;
                shopTile.SetBadge(n);
            }
            if (missionsTile && d != null)
            {   // missions badge = claimable objectives this matchday
                int n = 0; foreach (var m in FirmMissions.Get(d, 1)) if (!FirmMissions.Claimed(d, m.id) && m.progress >= m.target) n++;
                missionsTile.SetBadge(n);
            }
            if (!toastShown && !newPlayer && Application.isPlaying)
            {   // the old news ticker, now one line that slides in once per session
                toastShown = true;
                Wp15Toast.Show(s == DailyStatus.Ready ? "Daily reward ready in the Shop" : "Rival firm spotted near the docks");
            }
        }

        static PlayerData fresh;   // new-save defaults for the no-career card
    }

    /// <summary>
    /// Screen 03: Mode selection, 24 Dec approved mockup 02 (units = px x 1.25): three tall illustrated cards over the blurred city,
    /// each with key art tinted in its mode colour, a big 3D emblem (crew crest / coach + lock / police helmet), eyebrow, title, line,
    /// career level + next unlock and one big button. Away is locked until PlayerProgression.F.AwayDay. Routes "mode:home" / "mode:away" / "mode:police".
    /// </summary>
    public sealed class Wp15ModeSelectScreen : Wp15Screen
    {
        protected override void Build()
        {
            var cover = Wp15CoverImage.Create(Back, Resources.Load<Texture2D>(Wp15CoverImage.MenuBackgroundPath));
            cover.image.color = new Color(.5f, .52f, .56f, 1f);   // darkened city behind the cards
            var dim = Wp15Ui.Dim(Back); dim.color = new Color(.02f, .03f, .06f, .55f);
            Wp15MenuLife.Attach(Back, false, true);
            var back = Wp15Ui.IconButton(Safe, "back", "Back", Wp15Anchor.TopLeft, 60, 50, 110); back.Clicked += Route(Wp15Router.Menu);
            var eyebrow = Wp15Ui.Text(Safe, "SEASON 1", Wp15Anchor.TopLeft, 200, 54, 400, 30, 23, Wp15Glass.Gold); eyebrow.characterSpacing = 18; eyebrow.fontStyle = FontStyles.Bold;
            var title = Wp15Ui.Text(Safe, "Choose your side", Wp15Anchor.TopLeft, 200, 84, 1000, 90, 80, T.text, true);
            Wp15CurrencyBar.Create(Safe, Wp15Anchor.TopRight, 60, 64, true, true);
            Enter(back, Wp15Enter.SlideRight, 0); Enter(title, Wp15Enter.SlideRight, .04f); Enter(eyebrow, Wp15Enter.SlideRight, .04f);

            const float w = 700, h = 1000, gap = 50, x0 = 100, top = 260;
            Card(0, x0, top, w, h, "home");
            Card(1, x0 + w + gap, top, w, h, "away");
            Card(2, x0 + 2 * (w + gap), top, w, h, "police");
        }

        static bool AwayLocked => !AwayTrips.Open(GameManager.Data);   // 25 Dec: opens with the finished Home chapter, nothing else

        void Card(int i, float x, float y, float w, float h, string mode)
        {
            bool police = mode == "police", away = mode == "away", locked = away && AwayLocked;
            Color accent = police ? Wp15Theme.Hex(0x1E5ADC) : away ? Wp15Theme.Hex(0x96141E) : Wp15Theme.Hex(0x148240);
            Color eyebrowCol = police ? Wp15Theme.Hex(0x9CC6FF) : away ? Wp15Theme.Hex(0xFF9BA1) : Wp15Theme.Hex(0x7CF0AE);
            Color lineCol = police ? Wp15Theme.Hex(0xE2ECFA) : away ? Wp15Theme.Hex(0xF6E2E3) : Wp15Theme.Hex(0xE2F6EA);
            string action = "mode:" + mode;

            var slot = Wp15Ui.Rect("Mode_" + mode, Safe, Wp15Anchor.TopLeft, x, y, w, h);
            // selection glow + border (outside the mask): Home is the default pick, gold; Police blue; Away faint gold
            if (!away && !police)
            {
                var glow = Wp15Ui.Image("Glow", slot, Wp15Atlas.Get("glow"), new Color(Wp15Glass.Gold.r, Wp15Glass.Gold.g, Wp15Glass.Gold.b, .35f));
                Wp15Ui.Fill(glow.rectTransform, -60, -60, -60, -60); glow.raycastTarget = false;
                if (Application.isPlaying) { var gp = glow.gameObject.AddComponent<Wp15Pulse>(); gp.fade = glow; gp.amount = .02f; gp.fadeMin = .55f; gp.speed = 1.8f; }   // the selected card breathes a gold glow
            }
            // masked art: glass panel shape clips key art, mode tint and the bottom fade
            var shape = Wp15Ui.Image("Card", slot, Wp15Glass.Panel(false), Color.white, true); shape.type = Image.Type.Sliced; Wp15Ui.Fill(shape.rectTransform);
            shape.gameObject.AddComponent<Mask>().showMaskGraphic = true;
            var art = Wp15CoverImage.Create(shape.transform, Resources.Load<Texture2D>(Wp15CoverImage.MenuBackgroundPath), "Art");
            if (away) art.image.color = new Color(.62f, .5f, .5f, 1f);
            var tint = Wp15Ui.Image("Tint", shape.transform, null, new Color(accent.r, accent.g, accent.b, .38f)); Wp15Ui.Fill(tint.rectTransform);
            var fade = Wp15Ui.Fade(shape.transform, false, h * .66f, .97f);
            fade.color = new Color(.02f, .03f, .05f, .97f);

            // 24 Dec developer: a big 3D emblem per mode (no characters): Home = crew crest, Away = coach (+ lock), Police = helmet
            {
                var em = Wp15Ui.Image("Emblem", shape.transform, Wp15Anchor.Top, 0, 60, 380, 380, Wp15MainMenuScreen.Emblem(police ? "helmet" : away ? "coach" : "crest"), locked ? new Color(.55f, .5f, .5f, 1f) : Color.white);
                em.preserveAspect = true;
                var sh = em.gameObject.AddComponent<Shadow>(); sh.effectColor = new Color(0, 0, 0, .6f); sh.effectDistance = new Vector2(0, -20);
                if (!locked) { em.gameObject.AddComponent<Wp15Breathe>().amount = .025f; if (Application.isPlaying) em.gameObject.AddComponent<Wp15Float>(); }   // motion pass 2: emblems float
                if (locked) Wp15Ui.Image("Lock", shape.transform, Wp15Anchor.Top, 150, 300, 170, 170, Wp15Atlas.Icon("lock"), Color.white).preserveAspect = true;
            }

            // text block
            var eb = Wp15Ui.Text(shape.transform, police ? "POLICE · SHIFT COMMAND" : away ? "HOOLIGAN · AWAY DAY" : "HOOLIGAN · HOME TURF", Wp15Anchor.TopLeft, 50, 500, w - 100, 30, 23, eyebrowCol);
            eb.characterSpacing = 18; eb.fontStyle = FontStyles.Bold; eb.enableAutoSizing = false;
            Wp15Ui.Text(shape.transform, police ? "Police" : away ? "Away" : "Home", Wp15Anchor.TopLeft, 50, 540, w - 100, 90, 80, T.text, true);
            Wp15Ui.Text(shape.transform, police ? "Command the officers, split the firms, keep the city calm."
                : away ? "Travel to the rival ground, survive the ambush, get home."
                : "Build your firm, hold your streets and win the matchday.", Wp15Anchor.TopLeft, 50, 640, w - 100, 96, 35, lineCol);

            if (!locked)
            {   // career level + next unlock
                var pm = police ? PlayerProgression.Mode.Police : PlayerProgression.Mode.Hooligan;
                var dd = GameManager.Data;   // 24 Dec: no save loaded = Level 1, empty bar (Level() reports "all done" without a save)
                bool noCareer = dd == null || (police ? false : (dd.RecruitedAgents?.Count ?? 0) == 0 && string.IsNullOrEmpty(dd.FirmName));
                int max = away ? AwayTrips.Count : PlayerProgression.LevelCount(pm), lv = noCareer ? 1 : Mathf.Min(away ? AwayTrips.Level(dd) : PlayerProgression.Level(pm), max);   // 25 Dec: Away counts its own five trips, from level 1
                string goals = null; float fill = lv / (float)max;
                if (!police && !away && !noCareer && PlayerProgression.Level(pm) > 6 && !CampaignMissions.HomeCleared(dd)) { var p = CampaignMissions.Progress(dd, 1); goals = $"Goals {p.complete} of {p.total}"; fill = p.complete / (float)Mathf.Max(1, p.total); }
                Wp15Ui.Text(shape.transform, $"Lv {lv}", Wp15Anchor.TopLeft, 50, 752, 110, 44, 35, Wp15Glass.GoldLight, true);
                Wp15Ui.Meter(shape.transform, Wp15Anchor.TopLeft, 160, 768, w - 470, 14, noCareer ? 0f : Mathf.Clamp01(fill), police ? Wp15Theme.Hex(0x4F9BFF) : Wp15Glass.Gold);
                bool more = Wp15Career.NextUnlock(pm, out var next, out _);
                if (away) { var trip = AwayTrips.Current(dd); more = trip != null; next = trip?.name; }
                Wp15Ui.Text(shape.transform, noCareer ? "New career" : goals != null ? goals : more && next.Length > 3 && next == next.ToUpperInvariant() ? "Next: " + next[0] + next.Substring(1).ToLowerInvariant() : more ? "Next: " + next : away ? "All grounds won" : "All unlocked", Wp15Anchor.TopRight, 50, 752, 250, 44, 30, Wp15Glass.Body, false, TextAlignmentOptions.MidlineRight);
            }

            // button
            Wp15Button b;
            if (locked)
            {
                b = Wp15Ui.Button(shape.transform, "Finish Home first", null, Wp15Accent.Steel, Wp15ButtonSize.Large, Wp15Anchor.Bottom, 0, 50, w - 100);
                if (b.label) b.label.color = Wp15Theme.Hex(0xFFD0D3);
                b.Clicked += () => Locked(slot);
            }
            else
            {
                b = Wp15Ui.Button(shape.transform, "Play", null, police ? Wp15Accent.Police : Wp15Accent.Firm, Wp15ButtonSize.Large, Wp15Anchor.Bottom, 0, 50, w - 100);
                b.Primary(); b.Clicked += Route(action);
                if (!away && Wp15Bootstrap.HasSave(police)) { var fresh = Wp15Ui.Button(shape.transform, "New game", null, Wp15Accent.Steel, Wp15ButtonSize.Small, Wp15Anchor.TopRight, 28, 28, 210); fresh.Clicked += () => Wp15Bootstrap.NewGame(police); }
            }

            // border on top of the art (outside the mask)
            var ring = Wp15Ui.Image("Border", slot, Wp15Glass.Ring, police ? new Color(.56f, .75f, 1f, .6f) : away ? new Color(Wp15Glass.Gold.r, Wp15Glass.Gold.g, Wp15Glass.Gold.b, .4f) : Wp15Glass.Gold);
            ring.type = Image.Type.Sliced; ring.pixelsPerUnitMultiplier = away || police ? 2.4f : 1.4f; Wp15Ui.Fill(ring.rectTransform); ring.raycastTarget = false;
            if (!ring.sprite) ring.enabled = false;

            var hit = shape.gameObject.AddComponent<Button>(); hit.transition = Selectable.Transition.None;
            hit.onClick.AddListener(() =>
            {
                if (locked) { Locked(slot); return; }
                Lift(slot); Go(action);   // motion pass 2: the picked card lifts with a gold glow
            });
            Enter(slot, Wp15Enter.SlideUp, .08f + i * .07f);
        }

        /// <summary>Motion pass 2: the picked mode card lifts (scale punch, no position change, so the entry slide keeps its home) and flares a gold glow that removes itself.</summary>
        static void Lift(RectTransform slot)
        {
            Wp15Motion.Punch(slot, 1.06f, .3f);
            if (!Application.isPlaying || Wp15Motion.Reduced) return;
            var g = Wp15Ui.Image("LiftGlow", slot, Wp15Atlas.Get("glow"), new Color(Wp15Glass.Gold.r, Wp15Glass.Gold.g, Wp15Glass.Gold.b, .6f)); g.raycastTarget = false;
            Wp15Ui.Fill(g.rectTransform, -70, -70, -70, -70); g.transform.SetAsFirstSibling();
            var cg = Wp15Ui.Group(g); Wp15Motion.FadeTo(cg, 0f, 1f, .15f); Wp15Motion.FadeTo(cg, 1f, 0f, .35f, .45f);
            g.gameObject.AddComponent<Wp15DelayedDestroy>().At(.85f);
        }

        static void Locked(RectTransform card)
        {
            Wp15Motion.Shake(card, 8f); Wp15Sfx.Error();
            var d = GameManager.Data; if (d == null) { Wp15Toast.Show("Play Home first. Away opens when the town is yours"); return; }
            var p = CampaignMissions.Progress(d, 1); Wp15Toast.Show($"Finish Home first: {p.complete} of {p.total} goals done");
        }
    }
}
