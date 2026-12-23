#if UNITY_EDITOR
// Bridge: touch-audit. Scans Selectables (buttons, toggles...) in the open scene(s) and active canvases and reports any whose
// on-screen size is under 48 dp at 2400x1080 (~420 dpi phone, 2.6 px/dp) and 2048x1536 (~264 dpi tablet, 1.65 px/dp).
// Report only: Artifacts/NewCity/touch-audit.txt. Run it in Play mode with the HUD showing (runtime-built HUDs do not exist in edit mode).
using System;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;
using UnityEngine.UI;

namespace HooliganManager.NewCity.EditorTools
{
    public static class NewCityTouchAudit
    {
        public static bool Handles(string c) => c == "touch-audit";

        static float CanvasScale(Canvas c, int w, int h)
        {
            var root = c.rootCanvas; var cs = root.GetComponent<CanvasScaler>();
            if (!cs || cs.uiScaleMode != CanvasScaler.ScaleMode.ScaleWithScreenSize) return 1f;
            var r = cs.referenceResolution;
            float m = cs.matchWidthOrHeight;
            return Mathf.Pow(2f, Mathf.Lerp(Mathf.Log(w / r.x, 2f), Mathf.Log(h / r.y, 2f), m));
        }

        public static void Run(string command)
        {
            var sb = new StringBuilder(); int bad = 0, total = 0;
            var sizes = new[] { new { w = 2400, h = 1080, ppd = 2.6f }, new { w = 2048, h = 1536, ppd = 1.65f } };
            var sel = UnityEngine.Object.FindObjectsByType<Selectable>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            foreach (var s in sel)
            {
                if (!s.interactable || !s.isActiveAndEnabled) continue;
                var rt = s.transform as RectTransform; var cv = s.GetComponentInParent<Canvas>(); if (!rt || !cv) continue;
                if (s is Scrollbar || s is ScrollRect) continue;
                total++;
                var size = rt.rect.size; // canvas units
                // raycastPadding of the target graphic enlarges the real hit area
                var g = s.targetGraphic; Vector4 pad = g ? g.raycastPadding : Vector4.zero;
                float wUnits = size.x + pad.x + pad.z, hUnits = size.y + pad.y + pad.w;
                var line = new StringBuilder();
                foreach (var d in sizes)
                {
                    float sc = CanvasScale(cv, d.w, d.h);
                    float wd = wUnits * Mathf.Abs(rt.lossyScale.x / Mathf.Max(1e-4f, cv.rootCanvas.transform.lossyScale.x)) * sc / d.ppd;
                    float hd = hUnits * Mathf.Abs(rt.lossyScale.y / Mathf.Max(1e-4f, cv.rootCanvas.transform.lossyScale.y)) * sc / d.ppd;
                    if (wd < TouchDp.MinTargetDp || hd < TouchDp.MinTargetDp) line.Append(string.Format("  {0}x{1}: {2:F0}x{3:F0} dp", d.w, d.h, wd, hd));
                }
                if (line.Length > 0) { bad++; sb.AppendLine(Path(s.transform) + line); }
            }
            string head = "TOUCH AUDIT " + DateTime.Now.ToString("s") + "  playing=" + Application.isPlaying + "  selectables=" + total + "  under 48dp=" + bad + "\n(dp = canvas size after CanvasScaler / px-per-dp; raycastPadding counted; fix by enlarging the rect or Graphic.raycastPadding)\n\n";
            Directory.CreateDirectory("Artifacts/NewCity");
            File.WriteAllText("Artifacts/NewCity/touch-audit.txt", head + sb);
        }

        static string Path(Transform t) { var p = t.name; while (t.parent) { t = t.parent; p = t.name + "/" + p; } return p; }
    }
}
#endif
