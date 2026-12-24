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
            if (host) return host;
            host = Wp15Ui.CanvasRoot("WP15 Popups", null, 30500, out hostCanvas);   // 23 Dec: above the legacy HUD and world-label canvases (12000-30000), below transitions (31000+)
            if (Application.isPlaying) UnityEngine.Object.DontDestroyOnLoad(hostCanvas.gameObject);
            return host;
        }

        public static bool IsOpen => current;

        /// <summary>Opens an empty popup frame; returns the panel image (build content inside it).</summary>
        public static Image Frame(string name, float w, float h, float topOffset = 0f, bool currencyBar = true)
        {
            CloseNow();
            var safe = Host();
            var root = Wp15Ui.Rect(name, hostCanvas.transform); Wp15Ui.Fill(root);
            current = root.gameObject;
            var dim = Wp15Ui.Dim(root);
            root.gameObject.AddComponent<Wp15PopupDuck>();   // 24 Dec: music ducks under popups
            Wp15Motion.FadeTo(Wp15Ui.Group(dim), 0f, 1f, .15f);
            var inner = Wp15Ui.Rect("Safe", root); Wp15Ui.Fill(inner); inner.gameObject.AddComponent<SafeAreaFitter>();
            if (currencyBar) { var bar = Wp15CurrencyBar.Create(inner, Wp15Anchor.TopRight, 48, 28); }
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
            var closer = current.GetComponent<Wp15DelayedDestroy>() ?? current.AddComponent<Wp15DelayedDestroy>();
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

        public static void Reward(Wp15RewardSpec s)
        {
            var panel = Frame("RewardPopup", 1120, 720, 70);
            var rays = Wp15Ui.Image("Rays", panel.transform, Wp15Anchor.Top, 0, -380, 1100, 1100, Wp15Atlas.Get("rays"), new Color(T.reward.r, T.reward.g, T.reward.b, .28f));
            rays.transform.SetAsFirstSibling(); rays.gameObject.AddComponent<Wp15Spin>().degreesPerSecond = 8f;
            var hero = Wp15Ui.Image("Hero", panel.transform, Wp15Anchor.Top, 0, -150, 200, 220, Wp15Atlas.Get(s.heroSprite), Color.white);
            Wp15Motion.Pop(hero.rectTransform, .12f, .3f, .42f);
            Wp15Motion.Shake(panel.rectTransform, 10f, .2f, .36f);
            Wp15Motion.Burst(hero.rectTransform, T.reward, 18, .38f); Wp15Sfx.Sparkle(.38f);   // 24 Dec motion pass: sparkle on the burst
            Wp15Motion.ScreenShake(panel.transform, 8f, .2f, .38f);
            Wp15Ui.Ribbon(panel.transform, s.ribbon, s.accent, Wp15Anchor.Top, 0, 84, 760, 84, 52);
            var head = Wp15Ui.Text(panel.transform, s.headline, Wp15Anchor.Top, 0, 190, 1000, 80, s.items == null || s.items.Length == 0 ? 96 : 64, s.headlineColor.a > 0 ? s.headlineColor : T.text, true, TextAlignmentOptions.Center);
            if (!string.IsNullOrEmpty(s.subline)) Wp15Ui.Text(panel.transform, s.subline, Wp15Anchor.Top, 0, 276, 1000, 44, 30, T.textMuted, false, TextAlignmentOptions.Center);
            float rowTop = 350;
            if (!string.IsNullOrEmpty(s.counterTag))
            {
                var tag = Wp15Ui.Tag(panel.transform, s.counterTag, T.firm, T.textOnLight, Wp15Anchor.Top, -110, rowTop, 56, 32);
                if (!string.IsNullOrEmpty(s.counterNote)) Wp15Ui.Text(panel.transform, s.counterNote, Wp15Anchor.Top, 170, rowTop, 300, 56, 26, T.textMuted, true);
                Wp15Motion.Punch(tag.rectTransform, 1.2f);
            }
            else if (s.items != null && s.items.Length > 0)
            {
                var row = Wp15Ui.Rect("Items", panel.transform, Wp15Anchor.Top, 0, rowTop, 900, 220); Wp15Ui.Row(row, 28, TextAnchor.MiddleCenter);
                var pops = new RectTransform[s.items.Length];
                for (int i = 0; i < s.items.Length; i++)
                {
                    var card = Wp15Ui.Panel("Item" + i, row, Wp15Anchor.Center, 0, 0, 240, 220, null, null, false);
                    Wp15Ui.Size(card, 240, 220);
                    var it = s.items[i];
                    if (it.plate.a > 0) Wp15Ui.Image("Plate", card.transform, Wp15Anchor.Top, 0, 22, 110, 110, Wp15Atlas.Get("circle"), it.plate);
                    Wp15Ui.Image("Icon", card.transform, Wp15Anchor.Top, 0, it.plate.a > 0 ? 40 : 22, it.plate.a > 0 ? 74 : 110, it.plate.a > 0 ? 74 : 110, Wp15Atlas.Get(it.sprite), Color.white);
                    var amountText = Wp15Ui.Text(card.transform, it.amount, Wp15Anchor.Bottom, 0, 22, 220, 56, 44, T.text, true, TextAlignmentOptions.Center);
                    Wp15Motion.TryCountUp(amountText, it.amount, .42f + i * .12f);
                    Wp15Juice.FlyReward(card.rectTransform, it.sprite, 1.05f + i * .15f);   // 24 Dec flair: icons fly into the currency pill
                    pops[i] = card.rectTransform;
                }
                Wp15Motion.StaggerPop(pops, .3f, .12f, .4f);
            }
            var buttons = Wp15Ui.Rect("Buttons", panel.transform, Wp15Anchor.Bottom, 0, 40, 900, 96); Wp15Ui.Row(buttons, 24, TextAnchor.MiddleCenter);
            if (!string.IsNullOrEmpty(s.secondary))
            {
                var ad = Wp15Ui.Button(buttons, s.secondary, "ad", Wp15Accent.Firm, Wp15ButtonSize.Medium, Wp15Anchor.Center, 0, 0, 420);
                ad.Clicked += () => { Close(); s.onSecondary?.Invoke(); };
                ad.gameObject.AddComponent<Wp15Breathe>();
            }
            var ok = Wp15Ui.Button(buttons, s.primary, null, Wp15Accent.Reward, Wp15ButtonSize.Medium, Wp15Anchor.Center, 0, 0, 420);
            ok.Clicked += () => { Close(); s.onPrimary?.Invoke(); };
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
            var panel = Frame("ConfirmPopup", 1000, 580, 0);
            Wp15Motion.Pop(panel.rectTransform, 0f, .85f, .22f);
            Wp15Ui.Ribbon(panel.transform, question, Wp15Accent.Reward, Wp15Anchor.Top, 0, -38, 600, 80, 48);
            var portrait = Wp15Ui.Image("Portrait", panel.transform, Wp15Anchor.TopLeft, 56, 96, 150, 150, Wp15Atlas.Get("frame"), T.firm);
            Wp15Ui.Image("Icon", portrait.transform, Wp15Anchor.Center, 0, 0, 90, 90, Wp15Atlas.Icon(iconId), T.text);
            Wp15Ui.Text(panel.transform, title, Wp15Anchor.TopLeft, 236, 100, 700, 60, 50, T.text, true);
            Wp15Ui.Text(panel.transform, detail, Wp15Anchor.TopLeft, 236, 166, 700, 84, 30, T.textMuted);
            bool afford = EconomyService.CanAfford(cost, amount);
            var chip = Wp15Ui.Image("Cost", panel.transform, Wp15Anchor.Top, 0, 290, 420, 72, Wp15Atlas.Get("pillFrame"), new Color(.1f, .14f, .2f, .95f));
            Wp15Ui.Image("Icon", chip.transform, Wp15Anchor.Left, -10, 0, 80, 80, Wp15Atlas.Currency(cost), Color.white);
            Wp15Ui.Text(chip.transform, amount.ToString("N0"), Wp15Anchor.Left, 84, 0, 140, 72, 36, afford ? T.text : T.rival, true);
            Wp15Ui.Text(chip.transform, "of " + (EconomyService.Ready ? EconomyService.Balance(cost) : 0).ToString("N0"), Wp15Anchor.Left, 220, 0, 190, 72, 26, T.textMuted);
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
