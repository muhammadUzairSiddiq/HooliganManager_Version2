using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace HooliganManager.UIKit.Wp15
{
    /// <summary>One reward line in a popup: an atlas sprite name ("cur_cash", "icon_rep"...) and its amount text.</summary>
    public struct Wp15RewardItem
    {
        public string sprite, amount; public Color plate;
        public Wp15RewardItem(string sprite, string amount, Color plate = default) { this.sprite = sprite; this.amount = amount; this.plate = plate; }
        public static Wp15RewardItem Of(Currency c, int amount) => new Wp15RewardItem(c == Currency.Cash ? "cur_cash" : c == Currency.Gems ? "cur_gems" : c == Currency.Supplies ? "cur_supplies" : "cur_intel", "+" + amount.ToString("N0"));
    }

    public sealed class Wp15RewardSpec
    {
        public string ribbon = "Reward", headline, subline, heroSprite = "crest_firm";
        public Color headlineColor = default;
        public Wp15Accent accent = Wp15Accent.Reward;
        public Wp15RewardItem[] items;
        public string primary = "Claim", secondary;            // secondary = optional rewarded-ad button ("Double it")
        public string counterTag, counterNote;                  // ad popup: "4 / 5 left today", "Resets 14:22:10"
        public Action onPrimary, onSecondary;
    }

    /// <summary>
    /// WP15 popups on one overlay canvas (sorting 30500, survives scene loads). Only one popup at a time: opening a new one closes
    /// the old. The currency bar stays visible above the dim (WP15 rule). Entry: dim 150 ms, panel pop 0.8 → 1.04 → 1; exit 160 ms.
    /// </summary>
    public static partial class Wp15Popups
    {
        /// <summary>Set by part 2 (Wp15Popups.Settings.cs). Null = router falls back to the old settings panel.</summary>
        public static Action SettingsOpener;

        static RectTransform host; static Canvas hostCanvas; static GameObject current;
        static Wp15Theme T => Wp15Theme.Current;

        static RectTransform Host()
        {
            if (host) { if (hostCanvas) hostCanvas.enabled = true; return host; }   // 25 Dec: never an invisible popup
            host = Wp15Ui.CanvasRoot("WP15 Popups", null, 30500, out hostCanvas);   // 23 Dec: above the legacy HUD and world-label canvases (12000-30000), below transitions (31000+)
            if (Application.isPlaying) UnityEngine.Object.DontDestroyOnLoad(hostCanvas.gameObject);
            return host;
        }

        public static bool IsOpen => current;

        /// <summary>Opens an empty popup frame; returns the panel image (build content inside it).</summary>
        public static Image Frame(string name, float w, float h, float topOffset = 0f, bool currencyBar = false)   // 25 Dec: no bar unless asked (it doubled the screen's own bar)
        {
            CloseNow();
            var safe = Host();
            var root = Wp15Ui.Rect(name, hostCanvas.transform); Wp15Ui.Fill(root);
            current = root.gameObject;
            var dim = Wp15Ui.Dim(root);
            root.gameObject.AddComponent<Wp15PopupDuck>();   // 24 Dec: music ducks under popups
            Wp15Motion.FadeTo(Wp15Ui.Group(dim), 0f, 1f, .15f);
            if (Application.isPlaying && MobileLifecycle.InMatch && !Wp15Motion.Reduced)
            {   // 24 Dec motion pass 2: in a match the popup fades in over a blurred snapshot of the game (taken once)
                var blur = Wp15Backdrop.Create(root, new Color(.85f, .87f, .9f, 1f)); blur.transform.SetAsFirstSibling();
                Wp15Motion.FadeTo(Wp15Ui.Group(blur), 0f, 1f, .2f);
            }
            var inner = Wp15Ui.Rect("Safe", root); Wp15Ui.Fill(inner); inner.gameObject.AddComponent<SafeAreaFitter>();
            if (currencyBar && !Wp15CurrencyBar.AnyVisible) { var bar = Wp15CurrencyBar.Create(inner, Wp15Anchor.TopRight, 60, 64, true, true); }   // 25 Dec: compact (cash + gems) like every page; the 4-chip bar was cut at the right edge
            var panel = Wp15Ui.Panel("Panel", inner, Wp15Anchor.Center, 0, topOffset, w, h);
            Wp15Motion.Open(panel.rectTransform, Wp15Ui.Group(panel.rectTransform), .03f, .8f);   // 24 Dec motion pass: card 0.8 → 1 ease-out-back + fade
            Wp15Sfx.Pop();
            return panel;
        }

        public static void Close()
        {
            if (!current) return;
            var g = Wp15Ui.Group(current.GetComponent<RectTransform>());
            g.blocksRaycasts = false;
            Wp15Motion.FadeTo(g, 1f, 0f, .16f);
            var card = current.transform.Find("Safe/Panel") as RectTransform;   // 24 Dec motion pass: the card shrinks away as it fades
            if (card) Wp15Motion.ScaleTo(card, .86f, .16f, 0f, Wp15Motion.Ease.InCubic);
            var closer = current.GetComponent<Wp15DelayedDestroy>(); if (!closer) closer = current.AddComponent<Wp15DelayedDestroy>();   // 25 Dec: no ?? on Unity objects
            closer.At(Wp15Motion.Reduced ? 0f : .17f);
            current = null;
        }

        static void CloseNow() { if (current) UnityEngine.Object.Destroy(current); current = null; }

        static Wp15Button CloseButton(Image panel)
        {
            var b = Wp15Ui.IconButton(panel.transform, "close", "Close", Wp15Anchor.TopRight, -30, -30, 88, Wp15Accent.Rival);
            b.Clicked += Close; return b;
        }

        // ---------------- Reward / Ad reward ----------------

        /// <summary>Opens a full-screen popup layer (dim + safe area, no centred card) for screens like the match result.</summary>
        public static RectTransform FullScreen(string name, Color dimColor)
        {
            CloseNow();
            Host();
            var root = Wp15Ui.Rect(name, hostCanvas.transform); Wp15Ui.Fill(root);
            current = root.gameObject;
            var dim = Wp15Ui.Dim(root); dim.color = dimColor;
            root.gameObject.AddComponent<Wp15PopupDuck>();
            Wp15Motion.FadeTo(Wp15Ui.Group(root), 0f, 1f, .2f);
            var inner = Wp15Ui.Rect("Safe", root); Wp15Ui.Fill(inner); inner.gameObject.AddComponent<SafeAreaFitter>();
            Wp15Sfx.Pop();
            return inner;
        }

        /// <summary>Gold title plate (mockup 06 ribbon): bevelled gold bar, dark-gold lip, white display text.</summary>
        public static Image GoldPlate(Transform parent, string text, Wp15Anchor a, float x, float y, float w, float h, float size)
        {
            var plate = Wp15Ui.Image("Plate", parent, a, x, y, w, h, Wp15Atlas.Get("pill"), Wp15Theme.Hex(0xE8A73A));
            plate.type = Image.Type.Sliced;
            var lip = plate.gameObject.AddComponent<Shadow>(); lip.effectColor = Wp15Theme.Hex(0x7E4E0B); lip.effectDistance = new Vector2(0, -8);
            var drop = plate.gameObject.AddComponent<Shadow>(); drop.effectColor = new Color(0, 0, 0, .45f); drop.effectDistance = new Vector2(0, -20);
            var hi = Wp15Ui.Image("Hi", plate.transform, Wp15Atlas.Get("pill"), new Color(1f, .85f, .47f, .9f)); hi.type = Image.Type.Sliced;
            Wp15Ui.FillWidth(hi.rectTransform, 6, 6, 4, h * .5f);
            var t = Wp15Ui.Text(plate.transform, text, Wp15Anchor.Center, 0, 0, w - 40, h, size, Color.white, true, TextAlignmentOptions.Center);
            t.enableAutoSizing = true; t.fontSizeMin = size * .6f; t.textWrappingMode = TextWrappingModes.NoWrap;
            var ts = t.gameObject.AddComponent<Shadow>(); ts.effectColor = Wp15Theme.Hex(0x7E4E0B); ts.effectDistance = new Vector2(0, -4);
            return plate;
        }

        /// <summary>Reward tile (glass, gold edge): icon over an amount. highlight = gold fill + stronger edge (an unlock).</summary>
        public static RectTransform RewardTile(Transform parent, string sprite, string amount, float w, float h, bool highlight = false)
        {
            var tile = Wp15Ui.Image("Tile", parent, Wp15Glass.Row, highlight ? new Color(.95f, .71f, .27f, .3f) : new Color(1, 1, 1, .07f));
            tile.type = Image.Type.Sliced; Wp15Ui.Size(tile, w, h);
            var ring = Wp15Ui.Image("Edge", tile.transform, Wp15Glass.Ring, highlight ? Wp15Glass.Gold : new Color(.91f, .69f, .29f, .45f));
            ring.type = Image.Type.Sliced; ring.pixelsPerUnitMultiplier = highlight ? 1.8f : 3f; Wp15Ui.Fill(ring.rectTransform); ring.raycastTarget = false;
            float ic = Mathf.Min(h * .55f, 120f);
            Wp15Ui.Image("Icon", tile.transform, Wp15Anchor.Top, 0, h * .1f, ic, ic, Wp15Atlas.Get(sprite), Color.white).preserveAspect = true;
            var t = Wp15Ui.Text(tile.transform, amount, Wp15Anchor.Bottom, 0, h * .08f, w - 20, h * .3f, 45, T.text, true, TextAlignmentOptions.Center);
            t.enableAutoSizing = true; t.fontSizeMin = 24; t.textWrappingMode = TextWrappingModes.NoWrap;
            return tile.rectTransform;
        }

        /// <summary>Reward / level-up popup, 24 Dec approved mockup 06: gold-edged glass card, gold title plate, 3D hero over rays,
        /// display headline, body line, reward tiles, Collect (ghost) + Collect x2 (gold) when there is an ad option.</summary>
        public static void Reward(Wp15RewardSpec s)
        {
            var panel = Frame("RewardPopup", 1100, 1000, 40, true);   // the fly-to-pill target when the screen has no bar of its own
            var edge = Wp15Ui.Image("Edge", panel.transform, Wp15Glass.Ring, new Color(.95f, .71f, .27f, .75f)); edge.type = Image.Type.Sliced; edge.pixelsPerUnitMultiplier = 2f;
            Wp15Ui.Fill(edge.rectTransform); edge.raycastTarget = false;
            var rays = Wp15Ui.Image("Rays", panel.transform, Wp15Anchor.Top, 0, -320, 1000, 1000, Wp15Atlas.Get("rays"), new Color(1f, .84f, .47f, .2f));
            rays.transform.SetAsFirstSibling(); rays.raycastTarget = false; rays.gameObject.AddComponent<Wp15Spin>().degreesPerSecond = 8f;
            var warm = Wp15Ui.Image("Warm", panel.transform, Wp15Anchor.Top, 0, -60, 500, 500, Wp15Atlas.Get("glow"), new Color(1f, .78f, .35f, .45f));
            warm.transform.SetSiblingIndex(1); warm.raycastTarget = false;
            var plate = GoldPlate(panel.transform, s.ribbon, Wp15Anchor.Top, 0, -50, 700, 110, 60);
            var hero = Wp15Ui.Image("Hero", panel.transform, Wp15Anchor.Top, 0, 80, 250, 250, Wp15Atlas.Get(s.heroSprite), Color.white);
            hero.preserveAspect = true; { var sh = hero.gameObject.AddComponent<Shadow>(); sh.effectColor = new Color(0, 0, 0, .6f); sh.effectDistance = new Vector2(0, -24); }
            Wp15Motion.Pop(hero.rectTransform, .12f, .3f, .42f);
            Wp15Motion.Shake(panel.rectTransform, 10f, .2f, .36f);
            Wp15Motion.Burst(hero.rectTransform, T.reward, 18, .38f); Wp15Sfx.Sparkle(.38f);
            Wp15Motion.ScreenShake(panel.transform, 8f, .2f, .38f);
            Wp15Motion.Punch(plate.rectTransform, 1.12f);
            var head = Wp15Ui.Text(panel.transform, s.headline, Wp15Anchor.Top, 0, 340, 1000, 100, 90, s.headlineColor.a > 0 ? s.headlineColor : T.text, true, TextAlignmentOptions.Center);
            head.enableAutoSizing = true; head.fontSizeMin = 50;
            if (!string.IsNullOrEmpty(s.subline))
            {
                var sub = Wp15Ui.Text(panel.transform, s.subline, Wp15Anchor.Top, 0, 450, 960, 100, 35, Wp15Glass.Body, false, TextAlignmentOptions.Top);
                sub.enableAutoSizing = true; sub.fontSizeMin = 24;
            }
            float rowTop = 570;
            if (!string.IsNullOrEmpty(s.counterTag))
            {
                var tag = Wp15Ui.Text(panel.transform, s.counterTag, Wp15Anchor.Top, 0, rowTop, 900, 60, 45, Wp15Theme.Hex(0x7CF0AE), true, TextAlignmentOptions.Center);
                if (!string.IsNullOrEmpty(s.counterNote)) Wp15Ui.Text(panel.transform, s.counterNote, Wp15Anchor.Top, 0, rowTop + 64, 900, 44, 30, Wp15Glass.Muted, false, TextAlignmentOptions.Center);
                Wp15Motion.Punch(tag.rectTransform, 1.2f);
            }
            else if (s.items != null && s.items.Length > 0)
            {
                // 25 Dec: up to 4 items in one row; 5-8 wrap into two rows of 4 (the block is scaled to .62 so it ends above the buttons at
                // 820); more than 8 show 7 items and a "+N more" tile.
                int n = s.items.Length, shown = n > 8 ? 7 : n, perRow = n > 4 ? 4 : n;
                var block = Wp15Ui.Rect("Items", panel.transform, Wp15Anchor.Top, 0, rowTop, 960, n > 4 ? 400 : 190);
                if (n > 4) { block.pivot = new Vector2(.5f, 1f); block.localScale = new Vector3(.62f, .62f, 1f); }
                var rows = new RectTransform[n > 4 ? 2 : 1];
                for (int r = 0; r < rows.Length; r++) { rows[r] = Wp15Ui.Rect("Row" + r, block, Wp15Anchor.Top, 0, r * 210, 960, 190); Wp15Ui.Row(rows[r], 20, TextAnchor.MiddleCenter); }
                var pops = new RectTransform[shown + (n > shown ? 1 : 0)];
                for (int i = 0; i < shown; i++)
                {
                    var it = s.items[i]; var row = rows[Mathf.Min(i / perRow, rows.Length - 1)];
                    bool unlock = !it.sprite.StartsWith("cur_");   // a command / feature unlock reads as the highlighted tile
                    var tile = RewardTile(row, it.sprite, it.amount, 220, 190, unlock);
                    var amountText = tile.GetComponentInChildren<TextMeshProUGUI>();
                    Wp15Motion.TryCountUp(amountText, it.amount, .42f + i * .12f);
                    Wp15Juice.FlyReward(tile, it.sprite, 1.05f + i * .15f);
                    pops[i] = tile;
                }
                if (n > shown)
                {
                    var more = Wp15Ui.Image("More", rows[rows.Length - 1], Wp15Glass.Row, new Color(1, 1, 1, .07f)); more.type = Image.Type.Sliced; Wp15Ui.Size(more, 220, 190);
                    Wp15Ui.Text(more.transform, "+" + (n - shown) + "\nmore", Wp15Anchor.Center, 0, 0, 200, 170, 48, T.text, true, TextAlignmentOptions.Center);
                    pops[shown] = more.rectTransform;
                }
                Wp15Motion.StaggerPop(pops, .3f, .12f, .4f);
            }
            var buttons = Wp15Ui.Rect("Buttons", panel.transform); Wp15Ui.FillWidth(buttons, 80, 80, 1000 - 60 - 120, 120);
            { var hl = Wp15Ui.Row(buttons, 30, TextAnchor.MiddleCenter, true); hl.childControlWidth = true; hl.childForceExpandWidth = true; }
            bool hasAd = !string.IsNullOrEmpty(s.secondary);
            var ok = Wp15Ui.Button(buttons, s.primary, null, hasAd ? Wp15Accent.Steel : Wp15Accent.Reward, Wp15ButtonSize.Medium, Wp15Anchor.Center, 0, 0, 400);
            ok.Clicked += () => { Close(); s.onPrimary?.Invoke(); };
            if (!hasAd) ok.Primary();
            if (hasAd)
            {
                var ad = Wp15Ui.Button(buttons, s.secondary, "ad", Wp15Accent.Reward, Wp15ButtonSize.Medium, Wp15Anchor.Center, 0, 0, 540);
                ad.Clicked += () => { Close(); s.onSecondary?.Invoke(); };
                ad.Primary(); ad.gameObject.AddComponent<Wp15Breathe>();
                var le = ad.gameObject.AddComponent<LayoutElement>(); le.flexibleWidth = 1.4f;
                ok.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;
            }
        }

        /// <summary>After a rewarded ad: "+5 Gems", the daily counter, Watch another / Collect.</summary>
        public static void AdReward(Currency c, int amount, int left, int perDay, string resetText, Action onWatchAnother, Action onCollect)
        {
            Reward(new Wp15RewardSpec
            {
                ribbon = "Ad reward", headline = "+" + amount.ToString("N0") + " " + c, heroSprite = Wp15RewardItem.Of(c, amount).sprite,
                headlineColor = c == Currency.Gems ? new Color(.71f, .49f, 1f) : T.reward,
                subline = left > 0 ? "Thanks for watching. Next ad ready now." : "That was today's last ad.",
                counterTag = left + " / " + perDay + " left today", counterNote = "Resets " + resetText,
                primary = "Collect", onPrimary = onCollect,
                secondary = left > 0 ? "Watch another" : null, onSecondary = onWatchAnother,
            });
        }

        // ---------------- Confirm ----------------

        public static void Confirm(string question, string title, string detail, string iconId, Currency cost, int amount, string confirmLabel, Action onConfirm, Action onCancel = null)
        {
            bool priced = amount > 0;   // 25 Dec: plain confirms (exit, log out, delete, new game) have no cost row and no currency bar
            var panel = Frame("ConfirmPopup", 1000, 580, 0, priced);
            Wp15Motion.Pop(panel.rectTransform, 0f, .85f, .22f);
            Wp15Ui.Ribbon(panel.transform, question, Wp15Accent.Reward, Wp15Anchor.Top, 0, -38, 600, 80, 48);
            var portrait = Wp15Ui.Image("IconPlate", panel.transform, Wp15Anchor.TopLeft, 56, 96, 150, 150, Wp15Glass.Round ?? Wp15Atlas.Get("frame"), Wp15Glass.Round ? Color.white : T.firm);
            if (Wp15Glass.Round) portrait.type = Image.Type.Sliced;
            Wp15Ui.Image("Icon", portrait.transform, Wp15Anchor.Center, 0, 0, 110, 110, Wp15Atlas.Icon(iconId), Wp15Icons3D.Is(Wp15Atlas.Icon(iconId)) ? Color.white : T.text).preserveAspect = true;
            Wp15Ui.Text(panel.transform, title, Wp15Anchor.TopLeft, 236, 100, 700, 60, 50, T.text, true);
            Wp15Ui.Text(panel.transform, detail, Wp15Anchor.TopLeft, 236, 166, 700, (priced ? 84 : 200), 30, T.textMuted);
            if (priced)
            {
                bool afford = EconomyService.CanAfford(cost, amount);
            var chip = Wp15Ui.Image("Cost", panel.transform, Wp15Anchor.Top, 0, 290, 420, 72, Wp15Glass.Pill ?? Wp15Atlas.Get("pillFrame"), Wp15Glass.Pill ? Color.white : new Color(.1f, .14f, .2f, .95f)); chip.type = Image.Type.Sliced;   // 24 Dec theme: glass pill
            Wp15Ui.Image("Icon", chip.transform, Wp15Anchor.Left, -10, 0, 80, 80, Wp15Atlas.Currency(cost), Color.white);
            Wp15Ui.Text(chip.transform, amount.ToString("N0"), Wp15Anchor.Left, 84, 0, 140, 72, 36, afford ? T.text : T.rival, true);
            Wp15Ui.Text(chip.transform, "of " + (EconomyService.Ready ? EconomyService.Balance(cost) : 0).ToString("N0"), Wp15Anchor.Left, 220, 0, 190, 72, 26, T.textMuted);
            }
            var cancel = Wp15Ui.Button(panel.transform, "Cancel", null, Wp15Accent.Steel, Wp15ButtonSize.Medium, Wp15Anchor.Bottom, -192, 40, 360);
            cancel.Clicked += () => { Close(); onCancel?.Invoke(); };
            var ok = Wp15Ui.Button(panel.transform, confirmLabel ?? "Confirm", "check", Wp15Accent.Firm, Wp15ButtonSize.Medium, Wp15Anchor.Bottom, 192, 40, 360);
            ok.Clicked += () =>
            {
                if (!EconomyService.CanAfford(cost, amount)) { Wp15Motion.Shake(panel.rectTransform, 6f); Wp15Router.Request("shop:" + cost.ToString().ToLowerInvariant()); return; }
                Close(); onConfirm?.Invoke();
            };
        }
    }

    /// <summary>Destroys its GameObject after a delay (popup exit); unscaled time, no coroutine.</summary>
    public sealed class Wp15DelayedDestroy : MonoBehaviour
    {
        float at = float.MaxValue;
        public void At(float delay) { at = Time.unscaledTime + delay; }
        void Update() { if (Time.unscaledTime >= at) Destroy(gameObject); }
    }

    /// <summary>Slow constant spin (reward light rays). Stops under reduced motion.</summary>
    public sealed class Wp15Spin : MonoBehaviour
    {
        public float degreesPerSecond = 8f;
        void Update() { if (!Wp15Motion.Reduced) transform.Rotate(0f, 0f, -degreesPerSecond * Time.unscaledDeltaTime); }
    }

    /// <summary>Gentle 1 → 1.04 breathing (rewarded-ad buttons, PLAY). Stops under reduced motion.</summary>
    public sealed class Wp15Breathe : MonoBehaviour
    {
        public float amount = .04f, period = 1.6f;
        void Update()
        {
            if (Wp15Motion.Reduced) { transform.localScale = Vector3.one; return; }
            if (Wp15Motion.IsScaling(transform)) return;   // 24 Dec motion pass: never fight a press / pop / heartbeat on the same object
            float s = 1f + amount * (.5f + .5f * Mathf.Sin(Time.unscaledTime * (Mathf.PI * 2f / period)));
            transform.localScale = new Vector3(s, s, 1f);
        }
    }
}
