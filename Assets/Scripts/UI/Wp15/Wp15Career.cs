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
                case "select": icon = "crew"; name = "SELECT"; return true;
                case "hq": icon = "flag"; name = "HQ"; return true;
                case "recruit": icon = "crew"; return true;
                case "matchday": icon = "trophy"; return true;
                case "awayday": icon = "van"; name = "AWAY DAY"; return true;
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
            level.text = done ? "MAX" : "LEVEL " + lv;
            for (int i = 0; i < seg.Length; i++)
                seg[i].color = i < lv - 1 ? Wp15Career.Accent(mode) : i == lv - 1 ? new Color(T.reward.r, T.reward.g, T.reward.b, .9f) : T.track;
            bool more = Wp15Career.NextUnlock(mode, out var name, out var icon);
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
    /// "LEVEL 3 COMPLETE": a full-width band with 3 stars and the next unlock's icon. 2.5 s or a tap closes it; then the unlock
    /// coach line (Wp15UnlockCoach) points at the new tile. One message at a time: it holds the coach and toasts while shown.
    /// </summary>
    public sealed class Wp15LevelBanner : MonoBehaviour
    {
        public const float Hold = 2.5f;
        static Wp15LevelBanner open;
        public static bool Showing => open;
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
            var hit = Wp15Ui.Dim(root, true); hit.color = new Color(0, 0, 0, .28f);
            hit.gameObject.AddComponent<Button>().onClick.AddListener(b.Close);   // tap anywhere closes
            var band = Wp15Ui.Image("Band", safe, Wp15Atlas.Get("panel"), T.ink1, false);
            band.type = Image.Type.Sliced;
            var brt = band.rectTransform; brt.anchorMin = new Vector2(0, .5f); brt.anchorMax = new Vector2(1, .5f); brt.sizeDelta = new Vector2(0, 300); brt.anchoredPosition = new Vector2(0, 60);
            var edge = Wp15Ui.Image("Edge", band.transform, Wp15Atlas.Get("fadeV"), new Color(acc.r, acc.g, acc.b, .45f));
            var ert = edge.rectTransform; ert.anchorMin = Vector2.zero; ert.anchorMax = Vector2.one; ert.offsetMin = ert.offsetMax = Vector2.zero;
            Wp15Premium.Stars(band.transform, Wp15Anchor.Top, 0, -54, 3, 3, 84);
            Wp15Ui.Text(band.transform, "LEVEL " + level + " COMPLETE", Wp15Anchor.Center, 0, -6, 1400, 110, T.d1, T.text, true, TextAlignmentOptions.Center);
            Wp15Career.UnlockAt(mode, level + 1, out var name, out var icon);
            var nextRow = Wp15Ui.Rect("Next", band.transform, Wp15Anchor.Bottom, 0, 30, 640, 64);
            Wp15Ui.Icon(nextRow, icon, Wp15Anchor.Left, 0, 0, 60, T.reward);
            Wp15Ui.Text(nextRow, "NEW: " + name, Wp15Anchor.Left, 76, 0, 560, 60, T.h3, T.reward, true);
            if (Application.isPlaying) { Wp15Motion.SlideIn(brt, new Vector2(-2400, 0), 0f, .32f); Wp15Fx.WinMoment(); }   // edit-mode shots: static frame
            return b;
        }

        public void Close()
        {
            if (closing) return; closing = true;
            if (open == this) open = null;   // the unlock coach line may start now
            if (group) { group.blocksRaycasts = false; }   // destroyed in Update on unscaled time: Destroy(obj, delay) would wait forever under timeScale 0
            fadeFrom = Time.unscaledTime;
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
