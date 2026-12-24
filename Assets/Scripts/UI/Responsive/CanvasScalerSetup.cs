using UnityEngine;
using UnityEngine.UI;

namespace HooliganManager.UIKit
{
    /// <summary>
    /// One scaler rule for every canvas. Screens built with LandscapeUI are authored in 1600 x 900, so they use that reference
    /// (same 16:9 scale as 1920 x 1080 match-height) and keep UI height constant on wide phones; <c>expand</c> additionally
    /// fits the authored width on 4:3 iPads so nothing clips. Canvases without an authored size use the 1920 x 1080 default.
    /// </summary>
    [ExecuteAlways, RequireComponent(typeof(CanvasScaler))]
    public sealed class CanvasScalerSetup : MonoBehaviour
    {
        public static readonly Vector2 Reference = new Vector2(1920, 1080);
        void OnEnable() => Apply(GetComponent<CanvasScaler>());
        public static void Apply(CanvasScaler s) => Apply(s, Reference, true);   // 24 Dec responsive: Expand by default (match-height cropped the width on 4:3 iPads)

        /// <summary>24 Dec developer: every canvas has a 16:9 reference. The 16:9 frame a reference shows on a 16:9 screen with Expand
        /// (so a 2400x1080 layout keeps its 16:9 look as 2400x1350, a 4:3 one grows its width).</summary>
        public static Vector2 Frame169(Vector2 r)
        {
            if (r.x <= 0f || r.y <= 0f) return Reference;
            return new Vector2(Mathf.Round(Mathf.Max(r.x, r.y * 16f / 9f)), Mathf.Round(Mathf.Max(r.y, r.x * 9f / 16f)));
        }

        /// <param name="reference">Reference resolution of the screen's authored coordinates.</param>
        /// <param name="expand">true: Expand (never crops the authored frame, used by LandscapeUI); false: match height (1).</param>
        public static void Apply(CanvasScaler s, Vector2 reference, bool expand)
        {
            if (!s) return;
            s.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            s.referenceResolution = reference;
            if (expand) s.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            else { s.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight; s.matchWidthOrHeight = 1f; }
        }
    }
}
