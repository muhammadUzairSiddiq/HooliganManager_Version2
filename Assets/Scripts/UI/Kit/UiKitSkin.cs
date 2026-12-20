using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace HooliganManager.UIKit
{
    /// <summary>
    /// Re-skins LandscapeUI controls with the generated kit sprites (UiKitTheme) without changing their names, hooks or layout:
    /// every Button keeps its Image, Label and onClick. No-ops when the theme asset does not exist, so builders can call it freely.
    /// </summary>
    public static class UiKitSkin
    {
        // sprite geometry of btn_*.png (512x160): shadow margins around the visible body
        const float BtnMarginX = 20f, BtnMarginTop = 12f, BtnMarginBottom = 32f, BtnBodyH = 116f;

        static void Kill(Object o) { if (!o) return; if (Application.isPlaying) Object.Destroy(o); else Object.DestroyImmediate(o); }

        /// <summary>Kit button: a "KitSkin" child draws the sprite slightly larger than the hit rect (so the shadow is visible); decorations go.</summary>
        public static void Button(Selectable b, UiKitTheme.ButtonRole role = UiKitTheme.ButtonRole.Secondary)
        {
            var theme = UiKitTheme.Current; if (!b || !theme) return;
            var sprite = theme.Button(role); if (!sprite) return;
            var root = (RectTransform)b.transform;
            var existing = root.Find("KitSkin"); if (existing) Kill(existing.gameObject);
            foreach (var n in new[] { "Shine", "SelectedGlow", "ResponseRim" }) { var t = root.Find(n); if (t) t.gameObject.SetActive(false); }
            var polish = b.GetComponent<LandscapeButtonPolish>(); if (polish) Kill(polish);
            var mask = b.GetComponent<RectMask2D>(); if (mask) Kill(mask);          // the shadow lives outside the rect
            var rootImage = b.targetGraphic as Image;
            if (rootImage) { rootImage.sprite = null; rootImage.color = new Color(1, 1, 1, 0); rootImage.raycastTarget = true; }   // hit area only

            float s = SkinScale(root);
            var go = new GameObject("KitSkin", typeof(RectTransform), typeof(Image));
            var rt = (RectTransform)go.transform; rt.SetParent(root, false); rt.SetAsFirstSibling();
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(-BtnMarginX * s, -BtnMarginBottom * s); rt.offsetMax = new Vector2(BtnMarginX * s, BtnMarginTop * s);
            var img = go.GetComponent<Image>(); img.sprite = sprite; img.type = Image.Type.Sliced; img.pixelsPerUnitMultiplier = 1f / s; img.raycastTarget = false;
            var label = root.GetComponentInChildren<TextMeshProUGUI>(true);
            if (label) label.color = role == UiKitTheme.ButtonRole.Primary ? theme.navy : theme.text;
            var state = b.GetComponent<UiKitButtonState>() ?? b.gameObject.AddComponent<UiKitButtonState>();
            state.skin = img; state.label = label; state.labelColor = label ? label.color : Color.white; state.Fit();
        }

        static float SkinScale(RectTransform root) => Mathf.Max(24f, root.rect.height > 1 ? root.rect.height : root.sizeDelta.y) / BtnBodyH;

        /// <summary>Re-fits the skin child to the button height (runtime layout can resize a button after the builder skinned it).</summary>
        public static void FitSkin(RectTransform root, Image img)
        {
            float s = SkinScale(root); var rt = img.rectTransform;
            rt.offsetMin = new Vector2(-BtnMarginX * s, -BtnMarginBottom * s); rt.offsetMax = new Vector2(BtnMarginX * s, BtnMarginTop * s);
            img.pixelsPerUnitMultiplier = 1f / s;
        }

        /// <summary>Big clickable card (mode select): the button root becomes a kit panel, its label moves to the bottom band, name and hooks stay.</summary>
        public static void CardButton(Selectable b, bool accent, float labelSize = 38f)
        {
            var theme = UiKitTheme.Current; if (!b || !theme) return;
            var root = (RectTransform)b.transform;
            foreach (var n in new[] { "Shine", "SelectedGlow", "ResponseRim" }) { var t = root.Find(n); if (t) t.gameObject.SetActive(false); }
            var polish = b.GetComponent<LandscapeButtonPolish>(); if (polish) Kill(polish);
            var mask = b.GetComponent<RectMask2D>(); if (mask) Kill(mask);
            var image = b.targetGraphic as Image; if (image) { image.raycastTarget = true; Panel(image, accent); }
            var label = root.GetComponentInChildren<TextMeshProUGUI>(true);
            if (label)
            {
                var lr = label.rectTransform; lr.anchorMin = new Vector2(0, 0); lr.anchorMax = new Vector2(1, 0); lr.pivot = new Vector2(.5f, 0);
                lr.offsetMin = new Vector2(24, 150); lr.offsetMax = new Vector2(-24, 220);
                label.fontSize = labelSize; label.fontSizeMax = labelSize; label.fontStyle = FontStyles.Bold; label.color = accent ? theme.amber : theme.text; label.alignment = TextAlignmentOptions.Center;
            }
        }

        /// <summary>Sliced kit panel (glass, or amber-rimmed accent) on an existing Image.</summary>
        public static void Panel(Image image, bool accent = false)
        {
            var theme = UiKitTheme.Current; if (!image || !theme) return;
            var sprite = accent ? theme.panelAccent : theme.panelGlass; if (!sprite) return;
            image.sprite = sprite; image.type = Image.Type.Sliced; image.color = Color.white;
            var o = image.GetComponent<Outline>(); if (o) Kill(o);
            var rt = image.rectTransform; float m = Mathf.Min(rt.rect.width > 1 ? rt.rect.width : rt.sizeDelta.x, rt.rect.height > 1 ? rt.rect.height : rt.sizeDelta.y);
            image.pixelsPerUnitMultiplier = m > 0 && m < 110f ? 110f / m : 1f;          // small panels: shrink the 48 px corners
        }

        public static void Badge(Image image)
        {
            var theme = UiKitTheme.Current; if (!image || !theme || !theme.badgePill) return;
            image.sprite = theme.badgePill; image.type = Image.Type.Sliced; image.color = Color.white;
            var rt = image.rectTransform; float h = rt.rect.height > 1 ? rt.rect.height : rt.sizeDelta.y;
            image.pixelsPerUnitMultiplier = h > 0 ? 64f / h : 1f;
        }

        /// <summary>Tab button: the selected tab is Primary, others Secondary.</summary>
        public static void Tab(Selectable b, bool selected) => Button(b, selected ? UiKitTheme.ButtonRole.Primary : UiKitTheme.ButtonRole.Secondary);

        /// <summary>Shine sweep clipped to the button body (a masked "ShineHost" child), instead of masking the whole button.</summary>
        public static void Shine(Component target)
        {
            if (!target) return;
            var root = (RectTransform)target.transform;
            if (root.Find("ShineHost")) return;
            if (!root.Find("KitSkin")) { if (!target.GetComponent<UiShineSweep>()) target.gameObject.AddComponent<UiShineSweep>(); return; }
            float s = Mathf.Max(24f, root.rect.height > 1 ? root.rect.height : root.sizeDelta.y) / BtnBodyH;
            var go = new GameObject("ShineHost", typeof(RectTransform)); var rt = (RectTransform)go.transform; rt.SetParent(root, false);
            rt.SetSiblingIndex(1);                               // above the skin, below the label
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(4f * s, 2f * s); rt.offsetMax = new Vector2(-4f * s, -2f * s);
            go.AddComponent<UiShineSweep>();
        }

        /// <summary>Edge-to-edge vignette overlay (non-interactive) under <paramref name="parent"/>.</summary>
        public static Image Vignette(Transform parent, float alpha = .9f)
        {
            var theme = UiKitTheme.Current; if (!parent || !theme || !theme.vignette) return null;
            var go = new GameObject("KitVignette", typeof(RectTransform), typeof(Image)); var rt = (RectTransform)go.transform; rt.SetParent(parent, false);
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;
            var img = go.GetComponent<Image>(); img.sprite = theme.vignette; img.color = new Color(1, 1, 1, alpha); img.raycastTarget = false;
            return img;
        }
    }

    /// <summary>Dims the kit skin and the label while the button is not interactable (the root image is only a hit area).</summary>
    public sealed class UiKitButtonState : MonoBehaviour
    {
        public Image skin; public TextMeshProUGUI label; public Color labelColor = Color.white;
        Selectable selectable; bool last = true, init;
        void Awake() => selectable = GetComponent<Selectable>();
        float lastHeight;
        public void Fit() { if (!skin) return; var rt = (RectTransform)transform; lastHeight = rt.rect.height; UiKitSkin.FitSkin(rt, skin); }
        void LateUpdate()
        {
            if (!selectable) return;
            if (skin && Mathf.Abs(((RectTransform)transform).rect.height - lastHeight) > .5f) Fit();
            bool on = selectable.IsInteractable();
            if (init && on == last) return;
            init = true; last = on;
            if (skin) skin.color = on ? Color.white : new Color(.55f, .58f, .62f, .75f);
            if (label) label.color = on ? labelColor : new Color(labelColor.r, labelColor.g, labelColor.b, .55f);
        }
    }
}
