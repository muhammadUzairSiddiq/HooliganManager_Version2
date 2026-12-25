using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace HooliganManager.UIKit.Wp15
{
    public enum Wp15ShopTab { Daily, Offers, Currency, Items }

    /// <summary>One sellable card. The view only reads these; the source owns all economy logic.</summary>
    public sealed class Wp15ShopCard
    {
        public string id, title, subtitle, sprite = "cur_gems", tag;   // tag = "Best value", "Most popular", "-50%"
        public string price;                    // "€4.99", "Free", "250"
        public Currency? priceCurrency;          // set for soft-currency prices (icon in the button)
        public bool owned, locked, adButton, highlight;
        public Wp15Accent accent = Wp15Accent.Firm;
    }

    /// <summary>
    /// Data + actions behind the WP15 shop. ui-crowd-lane's ShopController/catalogue implements this (or wraps it);
    /// <see cref="Wp15EconomyShopSource"/> (WP16) is the default binding. The view never grants or spends anything itself.
    /// </summary>
    public interface IWp15ShopSource
    {
        event Action Changed;
        // Daily tab
        int AdsLeftToday { get; }
        int AdsPerDay { get; }
        long AdCooldownSeconds { get; }           // 0 = an ad can be watched now
        string AdResetText { get; }               // "14:22:10"
        IReadOnlyList<Wp15ShopCard> AdRewards { get; }
        int LoginDayIndex { get; }                // 0..6, the next claimable day
        bool LoginReady { get; }
        string LoginWaitText { get; }
        IReadOnlyList<Wp15ShopCard> LoginDays { get; }
        // Other tabs
        IReadOnlyList<Wp15ShopCard> Cards(Wp15ShopTab tab);
        // Actions (the source shows rewards through Wp15Popups when done)
        void WatchAd(string cardId);
        void ClaimLogin();
        void Buy(string cardId);
        bool RestoreVisible { get; }
        void Restore();
    }

    /// <summary>The WP15 shop: header, currency bar, four tabs, card grid. Open with Wp15ShopScreen.Open("gems").</summary>
    public sealed class Wp15ShopScreen : Wp15Screen
    {
        public static IWp15ShopSource Source;     // set by integration; falls back to Wp15EconomyShopSource
        static Wp15ShopScreen instance;

        Wp15Button[] tabButtons; RectTransform content, page; Wp15ShopTab tab;
        TextMeshProUGUI adCounter, adNote, loginNote; float nextTick;

        public static Wp15ShopScreen Open(string currencyKey = null)
        {
            if (Source == null) Source = new Wp15EconomyShopSource();
            if (!instance)
            {
                instance = Create<Wp15ShopScreen>("WP15 Shop", 400);
                if (Application.isPlaying) DontDestroyOnLoad(instance.gameObject);
            }
            var t = string.IsNullOrEmpty(currencyKey) ? Wp15ShopTab.Daily
                  : currencyKey == "offers" ? Wp15ShopTab.Offers
                  : currencyKey == "items" ? Wp15ShopTab.Items
                  : currencyKey == "daily" ? Wp15ShopTab.Daily : Wp15ShopTab.Currency;
            instance.canvas.sortingOrder = MobileLifecycle.InMatch || BattleManager.instance || HooliganManager.NewCity.Police.PoliceMode.Active ? 30420 : 400;   // 25 Dec: in a match above the city HUD (minimap and squad list drew over the shop) and the Crew page, below the popups
            instance.Show(); instance.SelectTab(t, false);
            return instance;
        }

        protected override void Build()
        {   // 24 Dec approved "Floodlit Night" mockup 03 (units = px x 1.25): blurred dark city, glass tab rail, glass cards
            var cover = Wp15CoverImage.Create(Back, Resources.Load<Texture2D>(Wp15CoverImage.MenuBackgroundPath));
            cover.image.color = new Color(.36f, .38f, .42f, 1f);
            var dim = Wp15Ui.Dim(Back); dim.color = new Color(.02f, .03f, .06f, .62f);
            var back = Wp15Ui.IconButton(Safe, "back", "Back", Wp15Anchor.TopLeft, 60, 50, 110);
            back.Clicked += Hide;
            var title = Wp15Ui.Text(Safe, "Shop", Wp15Anchor.TopLeft, 200, 50, 500, 110, 80, T.text, true);
            Wp15CurrencyBar.Create(Safe, Wp15Anchor.TopRight, 60, 64, true, true);
            Enter(back, Wp15Enter.SlideRight, 0f); Enter(title, Wp15Enter.SlideRight, .04f);

            var rail = Wp15Ui.Panel("Tabs", Safe, Wp15Anchor.TopLeft, 60, 220, 370, 4 * 110 + 3 * 10 + 40);
            var tabs = Wp15Ui.Rect("List", rail.transform); Wp15Ui.Fill(tabs, 20, 20, 20, 20); Wp15Ui.Column(tabs, 10);
            string[] names = { "Daily", "Offers", "Currency", "Items" }; string[] icons = { "bell", "token", "plus", "medkit" };
            tabButtons = new Wp15Button[4];
            for (int i = 0; i < 4; i++)
            {
                var k = (Wp15ShopTab)i;
                tabButtons[i] = Wp15Ui.Button(tabs, names[i], icons[i], Wp15Accent.Steel, Wp15ButtonSize.Medium, Wp15Anchor.TopLeft, 0, 0, 330);
                Wp15Ui.Size(tabButtons[i], 330, 110);
                tabButtons[i].Clicked += () => SelectTab(k, true);
            }
            Enter(rail, Wp15Enter.SlideRight, .06f);
            if (Source != null && Source.RestoreVisible)
                Wp15Ui.Button(Safe, "Restore", null, Wp15Accent.Steel, Wp15ButtonSize.Small, Wp15Anchor.BottomLeft, 60, 50, 370).Clicked += () => Source.Restore();

            content = Wp15Ui.Rect("Content", Safe); Wp15Ui.Fill(content, 470, 50, 60, 220);
        }

        protected override void OnShown() { if (Source != null) { Source.Changed -= Rebuild; Source.Changed += Rebuild; } }
        void OnDestroy() { if (Source != null) Source.Changed -= Rebuild; if (instance == this) instance = null; }

        void Rebuild() { if (gameObject.activeInHierarchy) SelectTab(tab, false); }

        public void SelectTab(Wp15ShopTab t, bool animate)
        {
            tab = t;
            for (int i = 0; i < tabButtons.Length; i++) { tabButtons[i].SetAccent(i == (int)t ? Wp15Accent.Reward : Wp15Accent.Steel); }
            for (int i = content.childCount - 1; i >= 0; i--) Destroy(content.GetChild(i).gameObject);
            page = Wp15Ui.Rect("Page", content); Wp15Ui.Fill(page);
            adCounter = adNote = loginNote = null;
            if (Source == null) return;
            if (t == Wp15ShopTab.Daily) BuildDaily(); else BuildGrid(Source.Cards(t), t);
        }

        // ---------------- Daily free ----------------

        static readonly Color Green = Wp15Theme.Hex(0x7CF0AE);

        void BuildDaily()
        {
            // 7-day login strip (glass, 380 tall)
            var login = Wp15Ui.Panel("Login", page, Wp15Anchor.TopLeft, 0, 0, 1870, 380);
            Wp15Ui.FillWidth(login.rectTransform, 0, 0, 0, 380);   // stretch: safe-area width differs per device
            Wp15Ui.Text(login.transform, "7-day login", Wp15Anchor.TopLeft, 40, 26, 600, 56, 50, T.text, true);
            loginNote = Wp15Ui.Text(login.transform, "", Wp15Anchor.TopRight, 40, 34, 700, 44, 33, Wp15Glass.Muted, false, TextAlignmentOptions.MidlineRight);
            var days = Wp15Ui.Rect("Days", login.transform); Wp15Ui.Fill(days, 40, 40, 40, 110);
            { var hl = Wp15Ui.Row(days, 20, TextAnchor.MiddleLeft, true); hl.childControlHeight = true; hl.childForceExpandHeight = true; }
            var list = Source.LoginDays; var dpops = new RectTransform[list.Count];
            for (int i = 0; i < list.Count; i++) dpops[i] = Day(days, list[i], i);
            Wp15Motion.StaggerPop(dpops, .1f, .05f, .85f);

            // free rewards (ads): header line + big glass cards
            Wp15Ui.Text(page, "Free rewards", Wp15Anchor.TopLeft, 6, 410, 600, 56, 46, T.text, true);
            adNote = Wp15Ui.Text(page, "", Wp15Anchor.TopRight, 300, 418, 600, 44, 30, Wp15Glass.Muted, false, TextAlignmentOptions.MidlineRight);
            adCounter = Wp15Ui.Text(page, "", Wp15Anchor.TopRight, 6, 418, 280, 44, 30, Green, true, TextAlignmentOptions.MidlineRight);
            var row = Wp15Ui.Rect("Ads", page); Wp15Ui.Fill(row, 0, 0, 0, 480);
            { var hl = Wp15Ui.Row(row, 40, TextAnchor.UpperLeft, true); hl.childControlHeight = true; hl.childForceExpandHeight = true; hl.childControlWidth = true; hl.childForceExpandWidth = true; }
            var cards = Source.AdRewards; var pops = new RectTransform[cards.Count];
            for (int i = 0; i < cards.Count; i++) pops[i] = Card(row, cards[i]).transform as RectTransform;
            if (cards.Count == 0) Wp15Ui.Text(row, "No free rewards right now", Wp15Anchor.TopLeft, 0, 0, 900, 60, 33, Wp15Glass.Muted);
            Wp15Motion.StaggerPop(pops, .2f, .06f, .85f);
            Tick(true);
        }

        /// <summary>Login day tile: claimed = green glass (faded), today = gold glass + glow (tap to claim), later = plain glass, day 7 = gold edge.</summary>
        RectTransform Day(Transform parent, Wp15ShopCard d, int i)
        {
            bool today = i == Source.LoginDayIndex && !d.owned && Source.LoginReady, next = i == Source.LoginDayIndex && !today && !d.owned, big = i == 6;
            Color fill = d.owned ? new Color(.16f, .78f, .43f, .22f) : today ? new Color(.95f, .71f, .27f, .42f) : new Color(1, 1, 1, .08f);
            var tile = Wp15Ui.Image("Day" + i, parent, Wp15Glass.Row, fill); tile.type = Image.Type.Sliced;
            var rt = tile.rectTransform;
            if (today)
            {
                var glow = Wp15Ui.Image("Glow", rt, Wp15Atlas.Get("glow"), new Color(Wp15Glass.Gold.r, Wp15Glass.Gold.g, Wp15Glass.Gold.b, .45f));
                Wp15Ui.Fill(glow.rectTransform, -40, -40, -40, -40); glow.raycastTarget = false; glow.transform.SetAsFirstSibling();
                if (Application.isPlaying) { var gp = glow.gameObject.AddComponent<Wp15Pulse>(); gp.fade = glow; gp.fadeMin = .35f; gp.amount = .06f; }   // motion pass 2: Today pulses
            }
            if (today || big || d.owned)
            {
                var ring = Wp15Ui.Image("Ring", rt, Wp15Glass.Ring, d.owned ? new Color(.36f, .92f, .59f, .5f) : today ? Wp15Glass.Gold : new Color(.91f, .69f, .29f, .5f));
                ring.type = Image.Type.Sliced; ring.pixelsPerUnitMultiplier = today ? 1.6f : 3f; Wp15Ui.Fill(ring.rectTransform); ring.raycastTarget = false;
            }
            var eb = Wp15Ui.Text(rt, today ? "TODAY" : next ? "TOMORROW" : "DAY " + (i + 1), Wp15Anchor.Top, 0, 18, 220, 30, 23, d.owned ? Green : today || big ? Wp15Glass.Gold : Wp15Glass.Muted, false, TextAlignmentOptions.Center);
            eb.characterSpacing = 18; eb.fontStyle = FontStyles.Bold;
            Wp15Ui.Image("Icon", rt, Wp15Anchor.Center, 0, 4, 100, 100, Wp15Atlas.Get(d.sprite), Color.white).preserveAspect = true;
            // a combined reward ("+3 +£500"): main amount big, the extra on a small line under it
            string main = d.subtitle ?? "", extra = null; int cut = main.IndexOf(" +", 1, System.StringComparison.Ordinal);
            if (cut > 0) { extra = main.Substring(cut + 1).Trim(); main = main.Substring(0, cut).Trim(); }
            if (d.owned) { main = "Claimed"; extra = null; }
            var mt = Wp15Ui.Text(rt, main, Wp15Anchor.Bottom, 0, extra != null ? 38 : 16, 220, 44, 35, T.text, true, TextAlignmentOptions.Center);
            mt.textWrappingMode = TextWrappingModes.NoWrap;
            if (extra != null) { var ex = Wp15Ui.Text(rt, extra, Wp15Anchor.Bottom, 0, 10, 220, 30, 24, Wp15Glass.GoldLight, true, TextAlignmentOptions.Center); ex.textWrappingMode = TextWrappingModes.NoWrap; }
            if (d.owned) { var cg = tile.gameObject.AddComponent<CanvasGroup>(); cg.alpha = .7f; }
            if (today)
            {   // 25 Dec: the tile did not take touches at all, so the daily reward could never be claimed
                tile.raycastTarget = true; tile.name = "Btn_ClaimDaily"; mt.rectTransform.anchoredPosition += new Vector2(0, 48); if (extra != null) mt.rectTransform.anchoredPosition += new Vector2(0, 8);
                if (tile.transform.Find("Icon") is RectTransform ic) { ic.sizeDelta = new Vector2(74, 74); ic.anchoredPosition = new Vector2(0, 30); }
                var claim = Wp15Ui.Button(rt, "Claim", null, Wp15Accent.Firm, Wp15ButtonSize.Small, Wp15Anchor.Bottom, 0, 8, 176); { var cr = (RectTransform)claim.transform; cr.sizeDelta = new Vector2(176, 58); } claim.Clicked += () => Source.ClaimLogin();
                var b = tile.gameObject.AddComponent<Button>(); b.transition = Selectable.Transition.None;
                b.onClick.AddListener(() => Source.ClaimLogin());
                tile.gameObject.AddComponent<Wp15Breathe>().amount = .03f;
            }
            return rt;
        }

        protected override void Update()
        {
            base.Update();
            if (Time.unscaledTime >= nextTick) Tick(false);
        }

        /// <summary>Once per second: cooldown and reset texts. SetText with numbers avoids string garbage for the counter.</summary>
        void Tick(bool force)
        {
            nextTick = Time.unscaledTime + 1f;
            if (Source == null || (!force && !adNote)) return;
            if (adCounter) adCounter.SetText("{0} / {1} left today", Source.AdsLeftToday, Source.AdsPerDay);
            if (adNote)
            {
                long cd = Source.AdCooldownSeconds;
                UiText.Set(adNote, Source.AdsLeftToday <= 0 ? "Resets " + Source.AdResetText : cd > 0 ? "Next ad in " + DailyRewardService.Format(cd) : "");
            }
            if (loginNote) UiText.Set(loginNote, Source.LoginReady ? "Today's reward is ready" : Source.LoginWaitText);
        }

        // ---------------- Grid tabs ----------------

        void BuildGrid(IReadOnlyList<Wp15ShopCard> cards, Wp15ShopTab t)
        {
            if (cards == null || cards.Count == 0)
            {
                var empty = Wp15Ui.Panel("Empty", page, Wp15Anchor.Center, 0, 0, 1000, 360);
                Wp15Ui.Image("Icon", empty.transform, Wp15Anchor.Top, 0, 40, 140, 140, Wp15Atlas.Icon(t == Wp15ShopTab.Items ? "medkit" : "cart"), new Color(1, 1, 1, .6f)).preserveAspect = true;
                Wp15Ui.Text(empty.transform, t == Wp15ShopTab.Items ? "No outfits on sale right now" : "Nothing on sale right now", Wp15Anchor.Bottom, 0, 60, 900, 90, T.h3, T.text, true, TextAlignmentOptions.Center);
                Wp15Motion.Pop(empty.rectTransform, 0f, .85f);
                return;
            }
            // 25 Dec: the page is a scroll viewport (a 4x3+ grid of offers did not fit and the 3rd row was unreachable)
            var sr = Wp15Ui.ScrollList(page, out var list);
            var grid = list.gameObject.AddComponent<GridLayoutGroup>(); grid.padding = new RectOffset(0, 0, 0, 40);
            bool wide = t == Wp15ShopTab.Offers && cards.Count <= 2;
            grid.cellSize = wide ? new Vector2(910, 1000) : cards.Count <= 3 ? new Vector2(597, 650) : new Vector2(445, 520);
            grid.spacing = new Vector2(30, 30); grid.childAlignment = TextAnchor.UpperLeft;
            var pops = new RectTransform[cards.Count];
            for (int i = 0; i < cards.Count; i++) pops[i] = Card(list, cards[i]).transform as RectTransform;
            Wp15Ui.ScrollRefresh(sr, true);
            Wp15Motion.StaggerPop(pops, .04f, .06f, .85f);
        }

        /// <summary>Glass offer card (mockup 03): mode-colour glow, eyebrow, big 3D icon, display title, body line, one big button.
        /// Highlighted = gold edge + glow; a tag shows as a red corner band ("Best value").</summary>
        Image Card(Transform parent, Wp15ShopCard c)
        {
            var card = Wp15Ui.Panel("Card_" + c.id, parent, Wp15Anchor.TopLeft, 0, 0, 445, 520, null, null, false);
            var clip = Wp15Ui.Rect("Clip", card.transform); Wp15Ui.Fill(clip, 6, 6, 6, 6); clip.gameObject.AddComponent<RectMask2D>();
            Color glowCol = c.highlight ? Wp15Glass.Gold : c.adButton ? new Color(.31f, .86f, .47f) : c.sprite == "cur_gems" ? new Color(.24f, .78f, 1f) : Wp15Glass.Gold;
            var glow = Wp15Ui.Image("Glow", clip, Wp15Atlas.Get("glow"), new Color(glowCol.r, glowCol.g, glowCol.b, .3f));
            { var g = glow.rectTransform; g.anchorMin = new Vector2(.05f, .35f); g.anchorMax = new Vector2(.95f, 1f); g.offsetMin = g.offsetMax = Vector2.zero; } glow.raycastTarget = false;
            if (c.highlight)
            {
                var ring = Wp15Ui.Image("Edge", card.transform, Wp15Glass.Ring, Wp15Glass.Gold); ring.type = Image.Type.Sliced; ring.pixelsPerUnitMultiplier = 1.4f;
                Wp15Ui.Fill(ring.rectTransform); ring.raycastTarget = false;
                var outer = Wp15Ui.Image("OuterGlow", card.transform, Wp15Atlas.Get("glow"), new Color(Wp15Glass.Gold.r, Wp15Glass.Gold.g, Wp15Glass.Gold.b, .3f));
                Wp15Ui.Fill(outer.rectTransform, -50, -50, -50, -50); outer.raycastTarget = false; outer.transform.SetAsFirstSibling();
            }
            if (!string.IsNullOrEmpty(c.tag))
            {   // diagonal corner band, clipped by the card
                // 25 Dec: turned round its corner only a small red triangle stayed on the card and the words were cut; now its middle sits on the card
                var band = Wp15Ui.Image("Band", clip, Wp15Anchor.TopRight, 0, 0, 340, 44, null, Wp15Theme.Hex(0xD72633));
                band.rectTransform.pivot = new Vector2(.5f, .5f); band.rectTransform.anchoredPosition = new Vector2(-66, -66);
                band.rectTransform.localEulerAngles = new Vector3(0, 0, -45f);
                if (Application.isPlaying)
                {   // motion pass 2: a shine sweeps across the ribbon
                    var sh = Wp15Ui.Image("Shine", band.transform, null, new Color(1f, 1f, 1f, .45f)); sh.raycastTarget = false;
                    var sr = sh.rectTransform; sr.anchorMin = new Vector2(0, .5f); sr.anchorMax = new Vector2(0, .5f); sr.sizeDelta = new Vector2(36, 90); sr.localEulerAngles = new Vector3(0, 0, 25f);
                    band.gameObject.AddComponent<Mask>();   // RectMask2D cannot clip a turned rectangle
                    var shine = band.gameObject.AddComponent<Wp15Shine>(); shine.band = sr; shine.period = 3.2f; shine.delay = .8f;
                }
                var bt = Wp15Ui.Text(band.transform, System.Globalization.CultureInfo.InvariantCulture.TextInfo.ToTitleCase(c.tag.ToLowerInvariant()), Wp15Anchor.Center, 0, 0, 146, 44, 26, Color.white, true, TextAlignmentOptions.Center);
                bt.textWrappingMode = TextWrappingModes.NoWrap; bt.enableAutoSizing = true; bt.fontSizeMin = 15;
            }
            var eb = Wp15Ui.Text(card.transform, c.adButton ? "FREE REWARD" : c.owned ? "OWNED" : string.IsNullOrEmpty(c.tag) ? "OFFER" : "", Wp15Anchor.Top, 0, 34, 380, 30, 23, Wp15Glass.Gold, false, TextAlignmentOptions.Center);
            eb.characterSpacing = 18; eb.fontStyle = FontStyles.Bold;
            bool sub = !string.IsNullOrEmpty(c.subtitle);
            float btnBottom = 36, subBottom = btnBottom + T.buttonHeight + 22, titleBottom = subBottom + (sub ? 44 : 0), iconBottom = titleBottom + 78;
            if (sub) Wp15Ui.Text(card.transform, c.subtitle, Wp15Anchor.Bottom, 0, subBottom, 400, 40, 33, Wp15Glass.Body, false, TextAlignmentOptions.Center).enableAutoSizing = true;
            var tt = Wp15Ui.Text(card.transform, c.title, Wp15Anchor.Bottom, 0, titleBottom, 400, 74, 70, T.text, true, TextAlignmentOptions.Center);
            tt.enableAutoSizing = true; tt.fontSizeMin = 28; tt.textWrappingMode = TextWrappingModes.NoWrap;
            { var r = tt.rectTransform; float y = r.anchoredPosition.y; r.anchorMin = new Vector2(.05f, 0); r.anchorMax = new Vector2(.95f, 0); r.sizeDelta = new Vector2(0, 74); r.anchoredPosition = new Vector2(0, y); }   // five narrow cards: "+2 SUPPLIES" ran over the edge
            var iconBox = Wp15Ui.Rect("IconBox", card.transform); Wp15Ui.Fill(iconBox, 30, iconBottom, 30, 76);
            var icon = Wp15Ui.Image("Icon", iconBox, Wp15Atlas.Get(c.sprite), c.locked && !c.adButton ? new Color(1, 1, 1, .4f) : Color.white);
            Wp15Ui.Fill(icon.rectTransform); icon.preserveAspect = true;
            var drop = icon.gameObject.AddComponent<Shadow>(); drop.effectColor = new Color(0, 0, 0, .5f); drop.effectDistance = new Vector2(0, -20);
            Wp15Button btn;
            if (c.owned)
            {
                btn = Wp15Ui.Button(card.transform, "Owned", "check", Wp15Accent.Steel, Wp15ButtonSize.Medium, Wp15Anchor.Bottom, 0, btnBottom, 373); btn.Interactable = false;
            }
            else
            {
                btn = Wp15Ui.Button(card.transform, c.price, c.adButton ? "ad" : null, c.adButton ? Wp15Accent.Firm : Wp15Accent.Reward, Wp15ButtonSize.Medium, Wp15Anchor.Bottom, 0, btnBottom, 373); btn.Primary();
                if (c.priceCurrency.HasValue && btn.icon) { btn.icon.sprite = Wp15Atlas.Currency(c.priceCurrency.Value); btn.icon.color = Color.white; btn.icon.gameObject.SetActive(true); }
                btn.Interactable = !c.locked || c.adButton;   // a locked ad card stays tappable and answers with a toast instead of a dead button
                string id = c.id; bool ad = c.adButton;
                if (ad && Application.isPlaying) btn.gameObject.AddComponent<Wp15Breathe>().amount = .03f;   // motion pass 2: Watch buttons pulse lightly
                btn.Clicked += () => { if (ad) Source.WatchAd(id); else Source.Buy(id); };
            }
            { var br = (RectTransform)btn.transform; br.anchorMin = new Vector2(0, 0); br.anchorMax = new Vector2(1, 0); br.pivot = new Vector2(.5f, 0); br.offsetMin = new Vector2(36, btnBottom); br.offsetMax = new Vector2(-36, btnBottom + T.buttonHeight); }   // full card width
            return card;
        }
    }

}
