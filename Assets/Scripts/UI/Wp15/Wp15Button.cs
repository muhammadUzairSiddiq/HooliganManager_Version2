using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace HooliganManager.UIKit.Wp15
{
    /// <summary>
    /// WP15 button: chamfered accent body with a dark lip (normal / pressed / disabled), or an icon button, or a command tile.
    /// Press = squash + 5 px sink + pressed sprite; release springs back with overshoot (Wp15Motion). Disabled = greyed.
    /// Tiles and tabs support Select(): lift 10 px and a ring in their colour.
    /// </summary>
    [RequireComponent(typeof(RectTransform))]
    public sealed class Wp15Button : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        public Button button;
        public Image body, icon, ring;
        public TextMeshProUGUI label;
        public RectTransform content;
        Color bodyColor, labelColor, iconColor; bool lastInteractable = true, pressed, selected, kindTile;
        Sprite normalSprite, pressedSprite; Vector2 contentHome;

        public event Action Clicked;
        public bool Interactable { get => button && button.interactable; set { if (button) button.interactable = value; Refresh(); } }

        static Wp15Theme T => Wp15Theme.Current;

        void Hit()
        {
            button = gameObject.AddComponent<Button>();
            button.transition = Selectable.Transition.None; button.targetGraphic = body;
            var nav = button.navigation; nav.mode = Navigation.Mode.None; button.navigation = nav;
            button.onClick.AddListener(OnClick);
        }

        public void Build(string text, string iconId, Wp15Accent accent, float fontSize, float height)
        {
            var rt = (RectTransform)transform;
            normalSprite = Wp15Atlas.Get("button"); pressedSprite = Wp15Atlas.Get("buttonPressed");
            body = gameObject.AddComponent<Image>(); body.sprite = normalSprite; body.type = Image.Type.Sliced;
            body.pixelsPerUnitMultiplier = 104f / height;
            var drop = gameObject.AddComponent<Shadow>(); drop.effectColor = new Color(0, 0, 0, .45f); drop.effectDistance = new Vector2(0, -7);   // 23 Dec premium: outer drop shadow
            SetAccent(accent);
            content = Wp15Ui.Rect("Content", rt); Wp15Ui.Fill(content, 18, 8, 18, 0);
            Wp15Ui.Row(content, 14, TextAnchor.MiddleCenter);
            if (!string.IsNullOrEmpty(iconId))
            {
                icon = Wp15Ui.Image("Icon", content, IconSprite(iconId), iconColor);
                float s = height * .46f; Wp15Ui.Size(icon, s, s);
            }
            if (!string.IsNullOrEmpty(text))
            {
                label = Wp15Ui.Text(content, text, Wp15Anchor.Center, 0, 0, 10, height - 16, fontSize, labelColor, true, TextAlignmentOptions.Center);
                label.textWrappingMode = TextWrappingModes.NoWrap;
                float w = Mathf.Min(label.GetPreferredValues(text, 4000, height).x + 4, rt.sizeDelta.x - 40 - (icon ? height * .46f + 14 : 0));
                Wp15Ui.Size(label, Mathf.Max(20, w), height - 16);
            }
            contentHome = content.anchoredPosition;
            Hit();
        }

        public void BuildIcon(string iconId, Wp15Accent accent, float size)
        {
            body = gameObject.AddComponent<Image>(); body.sprite = Wp15Atlas.Get("plate"); body.type = Image.Type.Sliced;
            body.pixelsPerUnitMultiplier = 64f / Mathf.Max(32, size * .8f);
            bodyColor = accent == Wp15Accent.Steel ? T.steelHi : T.AccentDark(accent); body.color = bodyColor;
            content = Wp15Ui.Rect("Content", transform); Wp15Ui.Fill(content);
            icon = Wp15Ui.Image("Icon", content, IconSprite(iconId), T.text); Wp15Ui.Fill(icon.rectTransform, size * .24f, size * .24f, size * .24f, size * .24f);
            iconColor = T.text; contentHome = content.anchoredPosition;
            Hit();
        }

        public void BuildTile(string iconId, string text, Color color, float size)
        {
            kindTile = true;
            body = gameObject.AddComponent<Image>(); body.sprite = Wp15Atlas.Get("frame"); body.type = Image.Type.Sliced;
            bodyColor = T.steelHi; body.color = bodyColor;
            ring = Wp15Ui.Image("Ring", transform, Wp15Atlas.Get("frame"), color); Wp15Ui.Fill(ring.rectTransform, -7, -7, -7, -7); ring.transform.SetAsFirstSibling(); ring.enabled = false;
            content = Wp15Ui.Rect("Content", transform); Wp15Ui.Fill(content);
            var plate = Wp15Ui.IconPlate(content, iconId, color, Wp15Anchor.Top, 0, size * .1f, size * .47f);
            icon = plate.transform.GetChild(0).GetComponent<Image>(); iconColor = T.text;
            label = Wp15Ui.Text(content, text, Wp15Anchor.Bottom, 0, size * .08f, size - 8, size * .26f, 26, T.text, true, TextAlignmentOptions.Center);
            labelColor = T.text; contentHome = content.anchoredPosition;
            Hit();
        }

        static Sprite IconSprite(string id)
        {
            if (id == null) return null;
            if (id.StartsWith("cur_") || id.StartsWith("crest_")) return Wp15Atlas.Get(id);
            return Wp15Atlas.Icon(id);
        }

        public void SetAccent(Wp15Accent accent)
        {
            bodyColor = T.Accent(accent);
            // the greyscale sprite carries the light→dark gradient; tint toward the dark accent at the bottom by blending once here
            bodyColor = Color.Lerp(bodyColor, T.AccentDark(accent), .15f);
            labelColor = T.OnAccent(accent); iconColor = labelColor;
            if (body) body.color = bodyColor;
            if (label) label.color = labelColor;
            if (icon) icon.color = iconColor;
        }

        Wp15Badge badge; Wp15Shine shine;

        /// <summary>Primary CTA (PLAY, SELECT, WATCH, BUY): slow shine sweep. Safe to call twice.</summary>
        public Wp15Button Primary() { if (!shine) shine = Wp15Premium.Shine((RectTransform)transform); return this; }

        /// <summary>Red count badge top-right (0 hides it).</summary>
        public void SetBadge(int n) { if (!badge) { if (n <= 0) return; badge = Wp15Premium.Badge((RectTransform)transform); } badge.Set(n); }

        public void SetLabel(string text) { if (label) UiText.Set(label, text); }

        public void Select(bool on)
        {
            if (selected == on) return; selected = on;
            if (ring) ring.enabled = on;
            if (body && kindTile) body.color = on ? Color.white * .85f + T.steelHi * .15f : bodyColor;
            var rt = (RectTransform)transform;
            if (content) Wp15Motion.MoveTo(content, contentHome + new Vector2(0, on ? 10 : 0), .18f);
            if (on) Wp15Motion.Punch(rt, 1.06f, .2f);
        }

        void OnClick()
        {
            if (!Interactable) return;
            SettingsService.Vibrate();
            Clicked?.Invoke();
        }

        public void OnPointerDown(PointerEventData e)
        {
            if (!Interactable) { Wp15Motion.Shake((RectTransform)transform, 6f); return; }
            pressed = true;
            if (pressedSprite) body.sprite = pressedSprite;
            if (content) content.anchoredPosition = contentHome + new Vector2(0, selected ? 5 : -5);
            Wp15Motion.Press((RectTransform)transform, true);
        }

        public void OnPointerUp(PointerEventData e) => Release();
        public void OnPointerExit(PointerEventData e) { if (pressed) Release(); }

        void Release()
        {
            if (!pressed) return; pressed = false;
            if (normalSprite) body.sprite = normalSprite;
            if (content) content.anchoredPosition = contentHome + new Vector2(0, selected ? 10 : 0);
            Wp15Motion.Press((RectTransform)transform, false);
        }

        void LateUpdate()
        {
            if (!button) return;
            bool on = button.IsInteractable();
            if (on != lastInteractable) Refresh();
        }

        void Refresh()
        {
            if (!button) return;
            bool on = button.IsInteractable(); lastInteractable = on;
            var grey = new Color(.42f, .45f, .5f, 1f);
            if (body) body.color = on ? bodyColor : grey;
            if (label) label.color = on ? labelColor : new Color(.82f, .85f, .88f, .8f);
            if (icon) icon.color = on ? iconColor : new Color(.82f, .85f, .88f, .8f);
        }
    }
}
