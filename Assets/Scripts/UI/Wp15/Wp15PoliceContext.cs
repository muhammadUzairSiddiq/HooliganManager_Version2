using System;
using TMPro;
using UnityEngine;

namespace HooliganManager.UIKit.Wp15
{
    /// <summary>25 Dec: the choice at the bottom after a tap on a call, a person or a group in Police mode (Send / Arrest / Talk ...).
    /// New UI instead of the black strip whose title lay under its own buttons.</summary>
    public sealed class Wp15PoliceContext : MonoBehaviour
    {
        RectTransform safe; GameObject panel; TextMeshProUGUI title; readonly Wp15Button[] buttons = new Wp15Button[3]; readonly string[] shown = new string[3]; string key, read; Action<int> pick;

        public static Wp15PoliceContext Create(Transform parent, Action<int> pick)
        {
            var safe = Wp15Ui.CanvasRoot("WP15 Police context", parent, 240, out _);
            var c = safe.parent.gameObject.AddComponent<Wp15PoliceContext>(); c.safe = safe; c.pick = pick; return c;
        }

        /// <param name="labels">Up to three; an empty one has no button. The first is the main choice.</param>
        public void Show(bool on, string kind, string text, string[] labels)
        {
            if (!on) { if (panel) { Destroy(panel); panel = null; key = null; } return; }
            int n = 0; for (int i = 0; i < labels.Length; i++) if (!string.IsNullOrEmpty(labels[i])) n++;
            if (n == 0) { Show(false, null, null, null); return; }
            string want = kind + n;
            if (!panel || key != want)
            {
                if (panel) Destroy(panel);
                key = want; read = null; float w = n * 400 + (n - 1) * 20 + 80;
                var box = Wp15Ui.Panel("Context", safe, Wp15Anchor.Bottom, 0, 26, w, 236); panel = box.gameObject;
                title = Wp15Ui.Text(box.transform, "", Wp15Anchor.Top, 0, 20, w - 60, 56, 38, Color.white, true, TextAlignmentOptions.Center);
                title.enableAutoSizing = true; title.fontSizeMin = 24; title.fontSizeMax = 38; title.textWrappingMode = TextWrappingModes.NoWrap;
                for (int i = 0, x = 0; i < 3; i++)
                {
                    buttons[i] = null; shown[i] = null; if (i >= labels.Length || string.IsNullOrEmpty(labels[i])) continue;
                    int k = i; var b = Wp15Ui.Button(box.transform, labels[i], null, i == 0 ? Wp15Accent.Police : Wp15Accent.Steel, Wp15ButtonSize.Medium, Wp15Anchor.BottomLeft, 40 + x * 420, 30, 400);
                    b.name = "Btn_Context" + i; b.Clicked += () => pick?.Invoke(k); buttons[i] = b; shown[i] = labels[i]; x++;
                }
                Wp15Motion.Punch((RectTransform)panel.transform, 1.06f);
            }
            if (read != text) { read = text; title.text = text; }
            for (int i = 0; i < 3 && i < labels.Length; i++) if (buttons[i] && shown[i] != labels[i]) { shown[i] = labels[i]; buttons[i].SetLabel(labels[i]); }
        }
    }
}
