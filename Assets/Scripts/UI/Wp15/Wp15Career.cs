using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace HooliganManager.UIKit.Wp15
{
    /// <summary>
    /// 24 Dec developer: "progress that grows over time must be visible". Reads PlayerProgression only (no copy of the table):
    /// the career strip (level, a segmented bar of the mode's levels, the next unlock) and the level-complete banner.
    /// </summary>
    public static class Wp15Career
    {
        static Wp15Theme T => Wp15Theme.Current;

        /// <summary>The headline unlock of the next level (HUD pieces skipped), its WP15 icon and display name. False when the career is complete.</summary>
        public static bool NextUnlock(PlayerProgression.Mode mode, out string name, out string icon)
        {
            name = mode == PlayerProgression.Mode.Police ? "FULL FORCE" : "FULL GAME"; icon = "trophy";
            int lv = PlayerProgression.Level(mode);
            if (PlayerProgression.UnlockAll || lv > PlayerProgression.LevelCount(mode)) return false;
            UnlockAt(mode, lv + 1, out name, out icon);
            return true;
        }

        /// <summary>Headline feature that opens at <paramref name="level"/> (HUD pieces skipped), with its icon and name.</summary>
        public static void UnlockAt(PlayerProgression.Mode mode, int level, out string name, out string icon)
        {
            name = mode == PlayerProgression.Mode.Police ? "FULL FORCE" : "FULL GAME"; icon = "trophy";
            if (mode == PlayerProgression.Mode.Hooligan && level > 12) name = "THE CITY IS YOURS";
            var list = PlayerProgression.FeaturesOf(mode, level);
            for (int i = 0; i < list.Count; i++)
                if (Describe(list[i], out name, out icon)) return;
            if (list.Count > 0) Describe(list[0], out name, out icon);
        }

        /// <summary>Display name + icon of a PlayerProgression feature id ("h.guard" -> GUARD / guard). False for HUD pieces.</summary>
        public static bool Describe(string feature, out string name, out string icon)
        {
            string k = feature != null && feature.Length > 2 && feature[1] == '.' ? feature.Substring(2) : feature ?? "";
            name = k.ToUpperInvariant(); icon = "lock";
            switch (k)
            {
                case "move": case "attack": case "guard": case "patrol": case "retreat": case "arrest": case "disperse": case "escort": icon = k; return true;
                case "scout": case "split": case "run": case "leader": icon = k; return true;
                case "settle": icon = k; name = "PAY"; return true;
                case "select": icon = "crew"; name = "SELECT"; return true;
                case "hq": icon = "flag"; name = "HQ"; return true;
                case "recruit": icon = "crew"; return true;
                case "matchday": icon = "trophy"; return true;
                case "awayday": icon = "coach"; name = "AWAY"; return true;
                case "intervene": icon = "backup"; return true;
                case "separate": icon = "contain"; return true;
                case "full": icon = "special"; name = "FULL FORCE"; return true;
                case "shopoffers": icon = "cart"; name = "FULL GAME"; return true;
                case "minimap": case "stats": case "feed": case "hudfull": icon = "flag"; name = k == "hudfull" ? "FULL HUD" : name; return false;
                default: return false;
            }
        }

        public static Color Accent(PlayerProgression.Mode mode) => mode == PlayerProgression.Mode.Police ? T.police : T.firm;
    }

    /// <summary>Compact career strip: [LEVEL 3] [segmented bar 1..7] [Next: (icon) GUARD]. Floodlight Steel panel, one line high.</summary>
    public sealed class Wp15CareerStrip : MonoBehaviour
    {
        static Wp15Theme T => Wp15Theme.Current;
        PlayerProgression.Mode mode;
        TextMeshProUGUI level, next; Image nextIcon; Image[] seg; int shown = -1;

        public static Wp15CareerStrip Create(Transform parent, PlayerProgression.Mode mode, Wp15Anchor a, float x, float y, float w, float h = 76, string label = null)
        {
            var panel = Wp15Ui.Panel("Career_" + mode, parent, a, x, y, w, h, null, null, false);
            var s = panel.gameObject.AddComponent<Wp15CareerStrip>(); s.mode = mode;
            Color acc = Wp15Career.Accent(mode);
            float pad = 18, badgeW = 150, nextW = Mathf.Min(260, w * .36f);
            var badge = Wp15Ui.Image("LevelBadge", panel.transform, Wp15Anchor.Left, pad, 0, badgeW, h - 20, Wp15Atlas.Get("pill"), acc);
            badge.type = Image.Type.Sliced;
            if (!string.IsNullOrEmpty(label)) Wp15Ui.Text(panel.transform, label, Wp15Anchor.TopLeft, pad + badgeW + 16, 6, w - badgeW - nextW - pad * 2 - 32, 26, 20, T.textMuted, false);
            s.level = Wp15Ui.Text(badge.transform, "", Wp15Anchor.Center, 0, 0, badgeW - 12, h - 24, 28, T.textOnLight, true, TextAlignmentOptions.Center);
            float barX = pad + badgeW + 16, barW = w - barX - nextW - pad - 12;
            var bar = Wp15Ui.Rect("Bar", panel.transform, Wp15Anchor.Left, barX, string.IsNullOrEmpty(label) ? 0 : 12, barW, 16);
            int n = Mathf.Max(1, PlayerProgression.LevelCount(mode)); s.seg = new Image[n];
            float gap = 6, sw = (barW - gap * (n - 1)) / n;
            for (int i = 0; i < n; i++) s.seg[i] = Wp15Ui.Image("Seg" + (i + 1), bar, Wp15Anchor.Left, i * (sw + gap), 0, sw, 16, Wp15Atlas.Get("pill"), T.track);
            s.nextIcon = Wp15Ui.Icon(panel.transform, "lock", Wp15Anchor.Right, nextW - 40, 0, 40, T.reward);
            s.next = Wp15Ui.Text(panel.transform, "", Wp15Anchor.Right, pad, 0, nextW - 66, h - 20, 24, T.text, true, TextAlignmentOptions.MidlineRight);
            s.next.enableAutoSizing = true; s.next.fontSizeMin = 16; s.next.fontSizeMax = 24;
            s.Refresh();
            return s;
        }

        void OnEnable() { PlayerProgression.OnLevelCompleted += OnLevel; Refresh(); }
        void OnDisable() { PlayerProgression.OnLevelCompleted -= OnLevel; }
        void OnLevel(PlayerProgression.Mode m, int lv) { if (m == mode) Refresh(); }

        public void Refresh()
        {
            if (seg == null) return;
            int count = PlayerProgression.LevelCount(mode), lv = PlayerProgression.UnlockAll ? count + 1 : PlayerProgression.Level(mode);
            bool done = lv > count;
            bool trip = mode == PlayerProgression.Mode.Hooligan && !CityGameplay.HomeMode && !PlayerProgression.UnlockAll;
            if (trip) { count = AwayTrips.Count; lv = AwayTrips.Level(GameManager.Data); done = lv > count; }   // 25 Dec: on a trip the chip counts the Away levels
            level.text = done ? "MAX" : trip ? "AWAY " + lv : "LEVEL " + lv;
            for (int i = 0; i < seg.Length; i++)
                if (seg[i].gameObject.activeSelf != i < count) seg[i].gameObject.SetActive(i < count);
            for (int i = 0; i < seg.Length; i++)
                seg[i].color = i < lv - 1 ? Wp15Career.Accent(mode) : i == lv - 1 ? new Color(T.reward.r, T.reward.g, T.reward.b, .9f) : T.track;
            bool more = Wp15Career.NextUnlock(mode, out var name, out var icon);
            if (trip) { var t2 = lv < count ? AwayTrips.All[lv] : null; more = t2 != null; name = more ? t2.name : "All grounds won"; icon = "coach"; }
            next.text = more ? "Next: " + name : name;
            nextIcon.sprite = Wp15Atlas.Icon(icon);
            if (shown >= 0 && shown != lv) Wp15Motion.Punch((RectTransform)transform, 1.05f);
            shown = lv;
        }

        void Update()
        {   // the current segment breathes (no allocation)
            if (seg == null || Wp15Motion.Reduced) return;
            int lv = PlayerProgression.UnlockAll ? 99 : PlayerProgression.Level(mode);
            if (lv < 1 || lv > seg.Length) return;
            float a = .55f + .45f * (.5f + .5f * Mathf.Sin(Time.unscaledTime * 3.2f));
            var c = T.reward; seg[lv - 1].color = new Color(c.r, c.g, c.b, a);
        }
    }

    /// <summary>
    /// "Level 3 complete": blurred game, centred glass card, trophy, 3 stars, the next unlock with its 3D icon, Continue (8 s safety close); then the unlock
    /// coach line (Wp15UnlockCoach) points at the new tile. One message at a time: it holds the coach and toasts while shown.
    /// </summary>
    public sealed class Wp15LevelBanner : MonoBehaviour
    {
        public const float Hold = 8f;   // 24 Dec: Continue closes it; 8 s is only a safety so the coach is never held forever
        static Wp15LevelBanner open;
        public static bool Showing => open;
        /// <summary>25 Dec: the banner is the only card after a guided level: closing it goes straight on (two cards lay on top of each other, "Continue" and "Next level").</summary>
        public static bool TakeOver(System.Action next)
        {
            if (!open || open.closing) return false;
            open.after = next; open.closeAt = float.MaxValue; return true;
        }
        System.Action after;
        float closeAt; CanvasGroup group; bool closing;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Hook() { PlayerProgression.OnLevelCompleted -= OnLevel; PlayerProgression.OnLevelCompleted += OnLevel; }
        static void OnLevel(PlayerProgression.Mode mode, int level) => Show(mode, level);

        public static Wp15LevelBanner Show(PlayerProgression.Mode mode, int level)
        {
            if (open) Destroy(open.gameObject);
            var T = Wp15Theme.Current; Color acc = Wp15Career.Accent(mode);
            var safe = Wp15Ui.CanvasRoot("WP15 Level banner", null, 30500, out _);
            var root = safe.parent; if (Application.isPlaying) DontDestroyOnLoad(root.gameObject);
            var b = root.gameObject.AddComponent<Wp15LevelBanner>(); open = b;
            b.group = Wp15Ui.Group(b); b.closeAt = Time.unscaledTime + Hold;
            // 24 Dec theme (manager review of the L3 capture): the Victory style instead of a full-width band. Blurred game behind, a
            // centred glass card, trophy over gold rays, 3 stars, "Level 3 complete" in large Lilita, the unlock card with its 3D icon and
            // Continue. A tap outside the card or Continue closes it.
            bool policeMode = mode == PlayerProgression.Mode.Police;
            Wp15Backdrop.Create(root, new Color(.62f, .66f, .74f, 1f));
            var hit = Wp15Ui.Dim(root, true); hit.color = new Color(.02f, .03f, .07f, .55f); hit.transform.SetSiblingIndex(1);
            hit.gameObject.AddComponent<Button>().onClick.AddListener(b.Close);   // tap outside closes
            var card = Wp15Ui.Panel("Card", safe, Wp15Anchor.Center, 0, 70, 1180, 840);
            var crt = card.rectTransform;
            var rays = Wp15Ui.Image("Rays", card.transform, Wp15Anchor.Top, 0, -520, 900, 900, Wp15Atlas.Get("rays"), new Color(1f, .84f, .47f, .3f));
            rays.raycastTarget = false; rays.transform.SetAsFirstSibling(); if (Application.isPlaying) rays.gameObject.AddComponent<Wp15Spin>().degreesPerSecond = 8f;
            var halo = Wp15Ui.Image("Halo", card.transform, Wp15Anchor.Top, 0, -380, 620, 620, Wp15Atlas.Get("glow"), new Color(1f, .78f, .35f, .5f));
            halo.raycastTarget = false; halo.transform.SetSiblingIndex(1);
            var trophy = Wp15Ui.Image("Trophy", card.transform, Wp15Anchor.Top, 0, -250, 360, 360, Wp15Atlas.Icon("trophy"), Color.white);
            trophy.preserveAspect = true; trophy.raycastTarget = false;
            { var sh = trophy.gameObject.AddComponent<Shadow>(); sh.effectColor = new Color(0, 0, 0, .55f); sh.effectDistance = new Vector2(0, -18); }
            Wp15Premium.Stars(card.transform, Wp15Anchor.Top, 0, 130, Mathf.Clamp(PlayerProgression.LastStars, 1, PlayerProgression.MaxStars), 3, 96);   // 25 Dec: the real rating of this run (LevelRating)
            var title = Wp15Ui.Text(card.transform, level == 7 && !policeMode ? "Home complete" : AwayTrips.Title(mode, level) + " complete", Wp15Anchor.Top, 0, 240, 1080, 140, 120, Color.white, true, TextAlignmentOptions.Center);
            title.enableAutoSizing = true; title.fontSizeMin = 70; title.textWrappingMode = TextWrappingModes.NoWrap; Wp15Style.Title(title, policeMode);
            { var why = Wp15Ui.Text(card.transform, LevelRating.Line(), Wp15Anchor.Top, 0, 384, 1100, 44, 30, Color.white, false, TextAlignmentOptions.Center); why.richText = true; why.enableAutoSizing = true; why.fontSizeMin = 16; why.textWrappingMode = TextWrappingModes.NoWrap; why.raycastTarget = false; }   // 25 Dec: a reason per star
            Wp15Career.UnlockAt(mode, level + 1, out var name, out var icon);
            if (!string.IsNullOrEmpty(name))
            {
                var unlock = Wp15Ui.Panel("Unlock", card.transform, Wp15Anchor.Top, 0, 452, 820, 170);
                var ug = Wp15Glass.Hairline(unlock.transform, .7f); Wp15Ui.FillWidth(ug.rectTransform, 30, 30, 0, 2);
                var ib = Wp15Ui.Image("IconGlow", unlock.transform, Wp15Anchor.Left, 10, 0, 180, 180, Wp15Atlas.Get("glow"), new Color(acc.r, acc.g, acc.b, .45f)); ib.raycastTarget = false;
                var ic = Wp15Ui.Image("Icon", unlock.transform, Wp15Anchor.Left, 30, 0, 140, 140, Wp15Atlas.Icon(icon), Color.white); ic.preserveAspect = true; ic.raycastTarget = false;
                var nw = Wp15Ui.Text(unlock.transform, level == 7 && !policeMode ? "UNLOCKED" : "NEW", Wp15Anchor.Left, 200, -32, 560, 44, 34, Wp15Glass.Gold, true); nw.characterSpacing = 10;
                var nm = Wp15Ui.Text(unlock.transform, name, Wp15Anchor.Left, 200, 26, 580, 80, 66, Color.white, true);
                nm.enableAutoSizing = true; nm.fontSizeMin = 40; nm.textWrappingMode = TextWrappingModes.NoWrap;
                Wp15Flip.In((RectTransform)unlock.transform, .45f);   // motion pass 2: the unlock card flips in
            }
            var go = Wp15Ui.Button(card.transform, "Continue", "play", policeMode ? Wp15Accent.Police : Wp15Accent.Firm, Wp15ButtonSize.Large, Wp15Anchor.Bottom, 0, 50, 560);
            go.Clicked += b.Close;
            if (Application.isPlaying)
            {   // edit-mode shots: static frame
                Wp15Motion.Open(crt, Wp15Ui.Group(crt), 0f, .85f);
                Wp15Result.TrophyDrop(trophy.rectTransform, .1f);   // motion pass 2: drops in with a bounce
                Wp15Motion.Punch(title.rectTransform, 1.12f); Wp15Fx.WinMoment();
            }
            return b;
        }

        public void Close()
        {
            if (closing) return; closing = true;
            if (open == this) open = null;   // the unlock coach line may start now
            if (group) { group.blocksRaycasts = false; }   // destroyed in Update on unscaled time: Destroy(obj, delay) would wait forever under timeScale 0
            fadeFrom = Time.unscaledTime; var go = after; after = null; go?.Invoke();
        }
        float fadeFrom = -1f;

        void Update()
        {
            if (!closing && Time.unscaledTime >= closeAt) Close();
            if (fadeFrom >= 0f)
            {
                if (group) group.alpha = Mathf.Clamp01(1f - (Time.unscaledTime - fadeFrom) / .2f);
                if (Time.unscaledTime - fadeFrom >= .2f) Destroy(gameObject);
            }
        }

        void OnDestroy() { if (open == this) open = null; }
    }
}
