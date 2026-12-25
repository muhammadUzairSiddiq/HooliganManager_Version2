using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace HooliganManager.UIKit.Wp15
{
    /// <summary>
    /// 25 Dec (developer: "replace the old world-space / 2D UI with the new UI in every mode"): the one decision card. It replaces the row of old
    /// buttons that floated over a person (FIGHT / PAY / MOVE ON / X, patrol confirm, police stop, matchday choices): a WP15 glass card that always
    /// sits in the same place above the command tiles, with an icon on every button. WorldChoiceBar owns the logic, this is only the view.
    /// </summary>
    public sealed class Wp15ChoiceCard : MonoBehaviour
    {
        static RectTransform safe;
        public RectTransform Root { get; private set; }
        public readonly List<Button> Buttons = new List<Button>();
        public Button CloseButton { get; private set; }

        static RectTransform Safe()
        {
            if (safe) return safe;
            safe = Wp15Ui.CanvasRoot("WP15 Choice", null, WorldButtonLayer.ChoiceOrder, out _); return safe;
        }

        /// <summary>Icon by what the button does (labels come from many systems, so the first known word decides).</summary>
        internal static string IconFor(string label)
        {
            string s = label.ToUpperInvariant();
            (string word, string icon)[] map = { ("CANCEL", "close"), ("FIGHT", "attack"), ("ATTACK", "attack"), ("RUSH", "attack"), ("PAY", "token"), ("TRUCE", "settle"), ("SETTLE", "settle"), ("FINE", "token"), ("BUY", "cart"),
                ("START PATROL", "check"), ("PATROL", "patrol"), ("GUARD", "guard"), ("HOLD", "guard"), ("PROTECT", "guard"), ("RETREAT", "retreat"), ("RUN", "run"), ("MOVE ON", "move"), ("MOVE", "move"), ("LEAVE", "back"), ("SCOUT", "scout"), ("MORE", "plus"),
                ("ARREST", "arrest"), ("TALK", "crew"), ("RECRUIT", "crew"), ("RECOVERY", "medkit"), ("TRAIN", "rep"), ("DEFEND", "guard"), ("BACK", "back"), ("STAY", "flag"), ("RETURN", "flag"), ("SEND", "move"), ("COMPLY", "check"), ("CONTINUE", "play"), ("OPEN", "play"), ("ACCEPT", "check"), ("WAIT", "clock"), ("CLOSE", "close") };
            foreach (var (word, icon) in map) if (s.Contains(word)) return Wp15Atlas.Icon(icon) ? icon : null;
            return null;
        }
        internal static Wp15Accent AccentFor(Color c)
        {
            float max = Mathf.Max(c.r, Mathf.Max(c.g, c.b)), min = Mathf.Min(c.r, Mathf.Min(c.g, c.b));
            if (max < .36f || max - min < .12f) return Wp15Accent.Steel;
            if (c.r >= max && c.g > c.r * .55f) return Wp15Accent.Reward;
            return c.r >= max ? Wp15Accent.Rival : c.g >= max ? Wp15Accent.Firm : Wp15Accent.Police;
        }

        public static Wp15ChoiceCard Build(string title, bool wide, Sprite face, (string label, Color color, Action action)[] options, bool close)
        {
            int n = options == null ? 0 : Mathf.Min(options.Length, 4);
            var widths = new float[n]; float row = 0f;
            for (int i = 0; i < n; i++) { widths[i] = Mathf.Clamp(150f + options[i].label.Length * 19f, 250f, 430f); row += widths[i] + (i > 0 ? 18f : 0f); }
            if (!wide && title.Length < 30 && title.IndexOf('<') < 0 && title.IndexOf('\n') < 0) title = title.ToUpperInvariant();   // a name on a card always reads the same way
            title = System.Text.RegularExpressions.Regex.Replace(title, @" #\d+", "");   // "EAST END CREW #1": the number is only the game's own
            int lines = Mathf.Max(1, title.Split('\n').Length + title.Length / (wide ? 62 : 46));
            float titleH = wide ? Mathf.Clamp(lines * 42f, 60f, 230f) : Mathf.Clamp(lines * 40f, 64f, 124f);
            float w = Mathf.Clamp(Mathf.Max(row + 64f, wide ? 980f : 760f), 760f, 1840f), h = titleH + 96f + 62f;
            var panel = Wp15Ui.Panel("ChoiceCard", Safe(), Wp15Anchor.Bottom, 0, Mathf.Max(214f, Wp15RtsHud.CommandsTop + 22f), w, h, null, null, true);
            var card = panel.gameObject.AddComponent<Wp15ChoiceCard>(); card.Root = panel.rectTransform;
            float left = 32f;
            if (face)
            {
                var f = Wp15Ui.Image("Face", panel.transform, Wp15Anchor.TopLeft, 24, 16 + (titleH - 72f) * .5f, 72, 72, face, Color.white); f.preserveAspect = true; f.raycastTarget = false; left = 112f;
            }
            var t = Wp15Ui.Text(panel.transform, title, Wp15Anchor.TopLeft, left, 14, w - left - (close ? 108f : 32f), titleH, wide ? 32 : 36, Color.white, !wide, TextAlignmentOptions.MidlineLeft);
            t.name = "ChoiceTitle"; t.textWrappingMode = TextWrappingModes.Normal; t.enableAutoSizing = true; t.fontSizeMin = 24; t.fontSizeMax = wide ? 32 : 36; t.raycastTarget = false;
            float x = (w - row) * .5f;
            for (int i = 0; i < n; i++)
            {
                var b = Wp15Ui.Button(panel.transform, options[i].label, IconFor(options[i].label), AccentFor(options[i].color), Wp15ButtonSize.Medium, Wp15Anchor.TopLeft, x, 14 + titleH + 18, widths[i]);
                b.name = "Choice" + i; x += widths[i] + 18f;
                if (b.label) { b.label.enableAutoSizing = true; b.label.fontSizeMin = 24; b.label.fontSizeMax = 38; b.label.textWrappingMode = TextWrappingModes.NoWrap; }
                card.Buttons.Add(b.button);
            }
            if (close) { var c = Wp15Ui.IconButton(panel.transform, "close", "ChoiceClose", Wp15Anchor.TopRight, 16, 12, 72); c.name = "ChoiceClose"; card.CloseButton = c.button; }
            Wp15Motion.SlideIn(card.Root, new Vector2(0, -90), 0f, .22f);
            return card;
        }

        /// <summary>The card's area in the 1600x900 frame the world pins use, so pins step aside.</summary>
        public Rect CoverRect()
        {
            var f = WorldButtonLayer.Frame(); if (!f) return default;
            var c = new Vector3[4]; Root.GetWorldCorners(c);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(f, c[0], null, out var a); RectTransformUtility.ScreenPointToLocalPointInRectangle(f, c[2], null, out var b);
            return new Rect(a.x - f.rect.xMin, f.rect.yMax - b.y, b.x - a.x, b.y - a.y);
        }

        /// <summary>The small tappable marker over a place: dark WP15 pill with an icon (was a plain old button).</summary>
        public static void SkinPin(Button button, string icon)
        {
            if (!button) return;
            var bg = button.targetGraphic as Image;
            if (bg)
            {   // own plate as a child: the HUD skin passes repaint the button image itself
                bg.sprite = null; bg.color = new Color(0, 0, 0, 0); button.GetComponent<LandscapeButtonPolish>()?.SetBaseColor(bg.color); foreach (var o in bg.GetComponents<Shadow>()) o.enabled = false;
                if (!button.transform.Find("PinPlate")) { var plate = Wp15SimpleHud.Img("PinPlate", button.transform, 0, 0, 10, 10, Wp15Atlas.Get("panel"), Wp15SimpleHud.Ink); plate.type = Image.Type.Sliced; plate.raycastTarget = false; var rt = plate.rectTransform; rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero; rt.SetAsFirstSibling(); }
            }
            var label = button.GetComponentInChildren<TextMeshProUGUI>(true); var spr = Wp15Atlas.Icon(icon);
            if (!label) return;
            label.color = Color.white; label.enableAutoSizing = true; label.fontSizeMin = 12; label.fontSizeMax = 19; label.alignment = TextAlignmentOptions.Center; label.textWrappingMode = TextWrappingModes.NoWrap;
            if (!spr) return;
            var ic = Wp15SimpleHud.Img("PinIcon", button.transform, 10, 9, 30, 30, spr, Color.white); ic.raycastTarget = false; ic.preserveAspect = true;
            label.margin = new Vector4(36, 0, 6, 0);
        }
    }
}
