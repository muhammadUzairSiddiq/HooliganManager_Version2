using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace HooliganManager.UIKit.Wp15
{
    /// <summary>
    /// 23 Dec premium pass (developer: "buttons, text and fonts are quite basic"). Shared finishing touches used by the WP15 kit:
    /// a slow shine sweep on primary CTAs, a red count badge, metal corner brackets on panels, a radial icon plate,
    /// a price ribbon with a fold shadow, star rating and a confetti shower. Sprites come from wp15_atlas (bake/premium.html).
    /// Everything is built once; Update loops touch only transforms and colours (no allocation). Reduced motion = no sweep, no confetti.
    /// </summary>
    public static class Wp15Premium
    {
        static Wp15Theme T => Wp15Theme.Current;

        /// <summary>Diagonal light band that crosses the button every few seconds (clipped to the button).</summary>
        public static Wp15Shine Shine(RectTransform target, float period = 3.4f, float delay = .6f)
        {
            if (!target) return null;
            var clip = Wp15Ui.Rect("ShineClip", target); Wp15Ui.Fill(clip, 4, 10, 4, 4);
            clip.gameObject.AddComponent<RectMask2D>();
            var band = Wp15Ui.Image("Shine", clip, Wp15Atlas.Get("shine"), new Color(1, 1, 1, .5f));
            var rt = band.rectTransform; rt.anchorMin = new Vector2(0, 0); rt.anchorMax = new Vector2(0, 1); rt.pivot = new Vector2(.5f, .5f);
            rt.sizeDelta = new Vector2(70, 40); rt.localRotation = Quaternion.Euler(0, 0, -18f);
            var s = clip.gameObject.AddComponent<Wp15Shine>(); s.band = rt; s.period = period; s.delay = delay;
            return s;
        }

        /// <summary>Red notification disc with a count, top-right of a button or tile. Hidden at 0.</summary>
        public static Wp15Badge Badge(RectTransform target, float size = 46f)
        {
            var root = Wp15Ui.Rect("Badge", target, Wp15Anchor.TopRight, -size * .32f, -size * .32f, size, size);
            var img = Wp15Ui.Image("Disc", root, Wp15Atlas.Get("badge"), Color.white); Wp15Ui.Fill(img.rectTransform);
            var t = Wp15Ui.Text(root, "", Wp15Anchor.Center, 0, 1, size, size, size * .52f, Color.white, true, TextAlignmentOptions.Center);
            t.characterSpacing = 0; t.enableAutoSizing = false; t.fontSharedMaterial = t.font ? t.font.material : t.fontSharedMaterial;
            var b = root.gameObject.AddComponent<Wp15Badge>(); b.label = t; b.Set(0);
            return b;
        }

        /// <summary>Four metal L-brackets in the panel corners (in front of the hatch, behind content added later).</summary>
        public static void Brackets(RectTransform panel, Color c, float size = 26f, float inset = 7f)
        {
            var sp = Wp15Atlas.Get("bracket"); if (!sp) return;
            for (int i = 0; i < 4; i++)
            {
                bool right = i == 1 || i == 2, bottom = i >= 2;
                var img = Wp15Ui.Image("Bracket" + i, panel, sp, c); var rt = img.rectTransform;
                rt.anchorMin = rt.anchorMax = new Vector2(right ? 1 : 0, bottom ? 0 : 1); rt.pivot = new Vector2(.5f, .5f);
                rt.sizeDelta = new Vector2(size, size);
                rt.anchoredPosition = new Vector2(right ? -inset - size * .5f : inset + size * .5f, bottom ? inset + size * .5f : -inset - size * .5f);
                rt.localRotation = Quaternion.Euler(0, 0, i * -90f);
            }
        }

        /// <summary>Section header accent: short bar + small-caps label + hairline divider below. Returns the label.</summary>
        public static TextMeshProUGUI Section(Transform parent, string title, Color accent, float x, float y, float w)
        {
            var root = Wp15Ui.Rect("Section_" + title, parent, Wp15Anchor.TopLeft, x, y, w, 44);
            Wp15Ui.Image("Accent", root, Wp15Anchor.Left, 0, 0, 6, 26, null, accent);
            var t = Wp15Ui.Text(root, title, Wp15Anchor.Left, 18, 0, w - 18, 40, 26, T.textMuted, true);
            t.fontStyle = FontStyles.SmallCaps; t.characterSpacing = 6f;
            var line = Wp15Ui.Image("Divider", root, null, new Color(T.steelLine.r, T.steelLine.g, T.steelLine.b, .6f));
            Wp15Ui.FillWidth(line.rectTransform, 0, 0, 42, 2);
            return t;
        }

        /// <summary>Soft radial glow plate behind a card icon, tinted by rarity/accent.</summary>
        public static Image Plate(Transform parent, Wp15Anchor a, float x, float y, float size, Color accent)
        {
            var img = Wp15Ui.Image("Plate", parent, a, x, y, size, size, Wp15Atlas.Get("plateRadial"), new Color(accent.r, accent.g, accent.b, .55f));
            return img;
        }

        /// <summary>Ribbon (accent strip with a dark fold under each end) carrying a price or a title.</summary>
        public static TextMeshProUGUI Ribbon(Transform parent, string text, Color accent, Wp15Anchor a, float x, float y, float w, float h, float fontSize)
        {
            var root = Wp15Ui.Rect("Ribbon", parent, a, x, y, w, h);
            var fold = Wp15Atlas.Get("fold");
            for (int i = 0; i < 2; i++)
            {
                var f = Wp15Ui.Image("Fold" + i, root, fold, new Color(0, 0, 0, .55f)); var rt = f.rectTransform;
                rt.anchorMin = rt.anchorMax = new Vector2(i, 0); rt.pivot = new Vector2(i, 1); rt.sizeDelta = new Vector2(h * .35f, h * .35f);
                rt.anchoredPosition = new Vector2(i == 0 ? h * .35f : -h * .35f, 0); rt.localScale = new Vector3(i == 0 ? -1 : 1, 1, 1);
            }
            var band = Wp15Ui.Image("Band", root, Wp15Atlas.Get("button"), accent); band.type = Image.Type.Sliced; band.pixelsPerUnitMultiplier = 104f / h;
            Wp15Ui.Fill(band.rectTransform);
            band.gameObject.AddComponent<Shadow>().effectDistance = new Vector2(0, -4);
            var t = Wp15Ui.Text(root, text, Wp15Anchor.Center, 0, 2, w - 24, h, fontSize, accent.grayscale > .6f ? T.textOnLight : Color.white, true, TextAlignmentOptions.Center);
            return t;
        }

        /// <summary>Row of stars (filled = gold, empty = steel), each pops in after the previous.</summary>
        public static RectTransform Stars(Transform parent, Wp15Anchor a, float x, float y, int filled, int total = 3, float size = 92f)
        {
            var row = Wp15Ui.Rect("Stars", parent, a, x, y, total * size + (total - 1) * 14, size + 20);
            if (Wp15Style.Enabled) return SlamStars(row, filled, total, size);
            var sp = Wp15Atlas.Get("starFill");
            for (int i = 0; i < total; i++)
            {
                bool on = i < filled; float s = i == total / 2 && total % 2 == 1 ? size * 1.18f : size;
                var img = Wp15Ui.Image("Star" + i, row, Wp15Anchor.Left, i * (size + 14) + (size - s) * .5f, 0, s, s, sp, on ? T.reward : new Color(.3f, .35f, .42f, 1));
                if (on) { img.gameObject.AddComponent<Shadow>().effectDistance = new Vector2(0, -4); Wp15Motion.Pop(img.rectTransform, .25f + i * .18f); }
            }
            return row;
        }

        /// <summary>
        /// 24 Dec flair: big outlined stars slam in one by one (2.3x → 1 with ease-out-back, a small UI shake and a spark burst per star),
        /// rotating gold light rays behind the row. Empty slots are dark stars. Edit mode / reduced motion = final state.
        /// </summary>
        static RectTransform SlamStars(RectTransform row, int filled, int total, float size)
        {
            float big = size * 1.25f;
            var rays = Wp15Ui.Image("Rays", row, Wp15Anchor.Center, 0, 0, big * 5.2f, big * 5.2f, Wp15StyleAtlas.Get("rays2"), new Color(T.reward.r, T.reward.g, T.reward.b, filled > 0 ? .32f : 0f));
            rays.gameObject.AddComponent<Wp15Spin>().degreesPerSecond = 14f;
            var panel = row.parent as RectTransform;
            if (panel && panel.parent) { rays.transform.SetParent(panel.parent, true); rays.transform.SetSiblingIndex(panel.GetSiblingIndex()); }   // behind the panel: rays only show around it
            for (int i = 0; i < total; i++)
            {
                bool on = i < filled; float s = i == total / 2 && total % 2 == 1 ? big * 1.2f : big;
                float cx = (i - (total - 1) * .5f) * (size + 14);
                float lift = i == total / 2 && total % 2 == 1 ? 12f : 0f;
                var slot = Wp15Ui.Image("Slot" + i, row, Wp15Anchor.Center, cx, -lift, s, s, Wp15StyleAtlas.Get("starEmpty"), Color.white);
                if (!on) continue;
                var star = Wp15Ui.Image("Star" + i, row, Wp15Anchor.Center, cx, -lift, s, s, Wp15StyleAtlas.Get("starBig"), Color.white);
                float d = .35f + i * .32f;
                if (!Application.isPlaying || Wp15Motion.Reduced) continue;
                var g = Wp15Ui.Group(star); Wp15Motion.FadeTo(g, 0f, 1f, .06f, d);
                star.rectTransform.localScale = Vector3.one * 2.3f;
                Wp15Motion.ScaleTo(star.rectTransform, 1f, .3f, d, Wp15Motion.Ease.OutBack);
                Wp15Motion.Burst(star.rectTransform, T.reward, 10, d + .22f, 170f);
                if (panel) Wp15Motion.Shake(panel, 7f + i * 3f, .16f, d + .2f);
            }
            return row;
        }

        /// <summary>Confetti shower over the screen (pooled pieces, 2.2 s). Skipped under reduced motion.</summary>
        public static void Confetti(Transform screen, int count = 60) => Wp15Confetti.Play(screen, count);
    }

    /// <summary>Moves the shine band across once per period. Stops while the button is disabled.</summary>
    public sealed class Wp15Shine : MonoBehaviour
    {
        public RectTransform band; public float period = 3.4f, delay = .6f, sweep = .7f;
        float t0; RectTransform rt; Selectable sel;

        void OnEnable() { t0 = Time.unscaledTime + delay; rt = (RectTransform)transform; sel = GetComponentInParent<Selectable>(); }

        void Update()
        {
            if (!band) return;
            bool off = Wp15Motion.Reduced || (sel && !sel.IsInteractable());
            float k = (Time.unscaledTime - t0) % period / sweep;
            if (off || Time.unscaledTime < t0 || k > 1f) { if (band.gameObject.activeSelf) band.gameObject.SetActive(false); return; }
            if (!band.gameObject.activeSelf) band.gameObject.SetActive(true);
            float w = rt.rect.width + 160f;
            band.anchoredPosition = new Vector2(-80f + w * (k * k * (3f - 2f * k)), 0);
        }
    }

    /// <summary>Count badge; Set(n) shows/hides and pops on increase.</summary>
    public sealed class Wp15Badge : MonoBehaviour
    {
        public TextMeshProUGUI label; int shown = -1;

        public void Set(int n)
        {
            if (n == shown) return;
            bool grew = n > shown && shown >= 0, first = shown <= 0 && n > 0; shown = n;
            gameObject.SetActive(n > 0);
            if (n <= 0) return;
            if (label) { if (n > 9) label.SetText("9+"); else label.SetText("{0}", n); }
            if (grew) Wp15Motion.Punch((RectTransform)transform, 1.3f, .25f);
            else if (first && Application.isPlaying) Wp15Motion.Pop((RectTransform)transform, .45f, .2f);   // motion pass 2: badges bounce in
        }
    }

    /// <summary>Pooled confetti pieces on an overlay canvas: fall with sway and spin, then hide. No allocation after the first play.</summary>
    public sealed class Wp15Confetti : MonoBehaviour
    {
        const int Max = 80;
        static Wp15Confetti inst;
        readonly RectTransform[] p = new RectTransform[Max]; readonly Vector4[] v = new Vector4[Max]; // x vel, y vel, spin, sway phase
        int live; float until; RectTransform root;

        public static void Play(Transform screen, int count)
        {
            if (Wp15Motion.Reduced) return;
            if (!inst)
            {
                var go = new GameObject("Wp15Confetti", typeof(RectTransform), typeof(Canvas));
                var cv = go.GetComponent<Canvas>(); cv.renderMode = RenderMode.ScreenSpaceOverlay; cv.sortingOrder = 31990;
                DontDestroyOnLoad(go); inst = go.AddComponent<Wp15Confetti>(); inst.root = (RectTransform)go.transform;
                var sp = Wp15Atlas.Get("confetti"); var th = Wp15Theme.Current;
                Color[] cols = { th.reward, th.firm, th.rival, th.police, Color.white };
                for (int i = 0; i < Max; i++)
                {
                    var img = Wp15Ui.Image("C" + i, go.transform, sp, cols[i % cols.Length]); img.raycastTarget = false;
                    inst.p[i] = img.rectTransform; inst.p[i].sizeDelta = new Vector2(22, 11); img.gameObject.SetActive(false);
                }
            }
            inst.Begin(Mathf.Min(count, Max));
        }

        void Begin(int n)
        {
            live = n; until = Time.unscaledTime + 2.4f;
            var size = root.rect.size; if (size.x < 1) size = new Vector2(Screen.width, Screen.height);
            for (int i = 0; i < Max; i++)
            {
                var r = p[i]; bool on = i < n; r.gameObject.SetActive(on); if (!on) continue;
                r.anchorMin = r.anchorMax = new Vector2(.5f, 1f);
                r.anchoredPosition = new Vector2(Random.Range(-.5f, .5f) * size.x, Random.Range(0f, 160f));
                v[i] = new Vector4(Random.Range(-60f, 60f), Random.Range(-520f, -300f) * size.y / 1080f, Random.Range(-540f, 540f), Random.Range(0f, 6.28f));
            }
            enabled = true;
        }

        void Update()
        {
            if (live == 0) { enabled = false; return; }
            float dt = Time.unscaledDeltaTime, now = Time.unscaledTime;
            bool done = now > until;
            for (int i = 0; i < live; i++)
            {
                var r = p[i]; if (done) { r.gameObject.SetActive(false); continue; }
                var q = v[i]; q.w += dt * 3f; v[i] = q;
                r.anchoredPosition += new Vector2((q.x + Mathf.Sin(q.w) * 80f) * dt, q.y * dt);
                r.localRotation = Quaternion.Euler(0, Mathf.Sin(q.w * 1.3f) * 70f, r.localEulerAngles.z + q.z * dt);
            }
            if (done) live = 0;
        }
    }
}
