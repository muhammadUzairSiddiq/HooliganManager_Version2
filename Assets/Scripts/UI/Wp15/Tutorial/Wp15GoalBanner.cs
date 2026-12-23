using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace HooliganManager.UIKit.Wp15
{
    /// <summary>
    /// Top-centre goal banner of the FTUE: step number circle ("3/7"), goal title, one-line instruction and a dot per step.
    /// Lives inside the coach's safe area so it never sits under a notch. Drop-in on each new step, green stamp on success.
    /// </summary>
    public sealed class Wp15GoalBanner : MonoBehaviour
    {
        public const float Width = 900, Height = 112;
        RectTransform rt; Image frame, circle; TextMeshProUGUI number, title, sub; Image[] dots; Image stamp; int total;

        public static Wp15GoalBanner Create(RectTransform safe, int steps)
        {
            var T = Wp15Theme.Current;
            var rt = Wp15Ui.Rect("WP15 Goal banner", safe, Wp15Anchor.Top, 0, -24, Width, Height);
            var b = rt.gameObject.AddComponent<Wp15GoalBanner>(); b.rt = rt; b.total = Mathf.Clamp(steps, 1, 12);
            b.frame = Wp15Ui.Image("Frame", rt, Wp15Atlas.Get("pill"), T.ink1, false); Wp15Ui.Fill(b.frame.rectTransform);
            var ol = b.frame.gameObject.AddComponent<Outline>(); ol.effectDistance = new Vector2(3, -3); ol.effectColor = T.reward;
            b.circle = Wp15Ui.Image("Step", rt, Wp15Anchor.Left, 14, 0, 84, 84, Wp15Atlas.Get("circle"), T.reward);
            b.number = Wp15Ui.Text(b.circle.transform, "1/7", Wp15Anchor.Center, 0, 0, 84, 84, 34, T.textOnGold, true, TextAlignmentOptions.Center);
            b.title = Wp15Ui.Text(rt, "", Wp15Anchor.TopLeft, 116, -12, 470, 52, 44, T.text, true);
            b.sub = Wp15Ui.Text(rt, "", Wp15Anchor.TopLeft, 116, -62, 520, 36, 26, T.textMuted);
            var row = Wp15Ui.Rect("Dots", rt, Wp15Anchor.Right, -30, 0, 34 * b.total, 12); Wp15Ui.Row(row, 8, TextAnchor.MiddleRight);
            b.dots = new Image[b.total];
            for (int i = 0; i < b.total; i++) { b.dots[i] = Wp15Ui.Image("Dot" + i, row, Wp15Atlas.Get("pill"), T.steel); Wp15Ui.Size(b.dots[i], 26, 10); }
            b.stamp = Wp15Ui.Image("Done", b.circle.transform, Wp15Anchor.Center, 0, 0, 84, 84, Wp15Atlas.Get("circle"), T.firm);
            Wp15Ui.Icon(b.stamp.transform, "check", Wp15Anchor.Center, 0, 0, 48, T.textOnLight);
            b.stamp.gameObject.SetActive(false);
            return b;
        }

        /// <summary>Shows step <paramref name="step"/> (1-based). The accent follows the mode (firm green / police blue / reward gold).</summary>
        public void Set(int step, string goal, string instruction, Wp15Accent accent)
        {
            var T = Wp15Theme.Current; var a = T.Accent(accent);
            gameObject.SetActive(true); stamp.gameObject.SetActive(false);
            circle.color = a; number.color = T.OnAccent(accent); number.text = step + "/" + total;
            frame.GetComponent<Outline>().effectColor = a;
            title.text = goal ?? ""; sub.text = instruction ?? "";
            for (int i = 0; i < dots.Length; i++)
            {
                dots[i].color = i < step - 1 ? a : i == step - 1 ? T.text : T.steel;
                dots[i].rectTransform.sizeDelta = new Vector2(i == step - 1 ? 40 : 26, 10);
            }
            Wp15Motion.Kill(rt); rt.localScale = Vector3.one;
            Wp15Motion.Pop(rt, 0f, .8f);
            Wp15Motion.SlideIn(rt, new Vector2(0, 60));
        }

        /// <summary>Green check stamp on the circle: the real result happened.</summary>
        public void Complete()
        {
            stamp.gameObject.SetActive(true);
            Wp15Motion.Pop(stamp.rectTransform, 0f, 1.6f);
            Wp15Motion.Punch(rt, 1.06f);
        }

        public void Hide() => gameObject.SetActive(false);
    }
}
