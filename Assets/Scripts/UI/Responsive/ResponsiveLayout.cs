using UnityEngine;
using UnityEngine.UI;

namespace HooliganManager.UIKit
{
    /// <summary>Marks a RectTransform that ResponsiveLayout has already re-anchored (so it is never converted twice).</summary>
    public sealed class EdgeAnchored : MonoBehaviour { }

    /// <summary>
    /// Responsive helpers for screens authored in the LandscapeUI 1600 x 900 top-left coordinate system.
    /// <see cref="CreateFrame"/> builds Canvas > "SafeArea" > "Frame" (LandscapeViewport: safe-area aware, uniform scale, the frame
    /// grows on the spare axis). <see cref="AnchorChild"/> then converts an absolute-placed element into edge anchors:
    /// elements near an edge stick to that edge (a 21:9 phone shows them at the real screen edge), near-full-size elements
    /// stretch, and elements in the middle third stay centred (popups, dialogs). On exactly 16:9 the result is pixel-identical
    /// to the original placement.
    /// </summary>
    public static class ResponsiveLayout
    {
        public static readonly Vector2 Reference = new Vector2(1600, 900);
        public const string SafeAreaName = "SafeArea", FrameName = "Frame";

        /// <summary>Returns (creating if needed) the Frame under a full-stretch SafeArea below <paramref name="canvas"/>.</summary>
        public static RectTransform FindOrCreateFrame(Transform canvas)
        {
            var existing = canvas.Find(SafeAreaName + "/" + FrameName) as RectTransform;
            if (existing) return existing;
            var safe = LandscapeUI.Rect(SafeAreaName, canvas, 0, 0, 1600, 900);
            LandscapeUI.Stretch(safe);
            var frame = LandscapeUI.Rect(FrameName, safe, 0, 0, 1600, 900);
            var viewport = safe.gameObject.AddComponent<LandscapeViewport>();
            viewport.frame = frame;
            viewport.Fit();
            return frame;
        }

        /// <summary>A canvas-level background that bleeds edge to edge on every aspect ratio (outside the safe area).</summary>
        public static Image Backdrop(Transform canvas, Color color)
        {
            var bg = LandscapeUI.Image("Backdrop", canvas, 0, 0, 1600, 900, null, color);
            LandscapeUI.Stretch(bg.rectTransform);
            bg.transform.SetAsFirstSibling();
            return bg;
        }

        /// <summary>Re-anchor every top-left placed direct child of <paramref name="parent"/> (reference = authored size).</summary>
        public static void AnchorChildren(RectTransform parent, Vector2? reference = null, float? forceX = null)
        {
            if (!parent) return;
            var r = reference ?? Reference;
            for (int i = 0; i < parent.childCount; i++)
                if (parent.GetChild(i) is RectTransform child) AnchorChild(child, r, forceX);
        }

        /// <summary>
        /// Convert one element placed with LandscapeUI.Place (anchors/pivot top-left) to edge anchors. Elements already anchored
        /// differently, rotated or scaled are left alone. Safe to call twice.
        /// </summary>
        public static void AnchorChild(RectTransform rt, Vector2? reference = null, float? forceX = null)
        {
            if (!rt || rt.GetComponent<EdgeAnchored>()) return;
            var r = reference ?? Reference;
            var topLeft = new Vector2(0, 1);
            if (rt.anchorMin != topLeft || rt.anchorMax != topLeft || rt.pivot != topLeft) return;
            float x = rt.anchoredPosition.x, y = -rt.anchoredPosition.y, w = rt.sizeDelta.x, h = rt.sizeDelta.y;
            if (w <= 0 || h <= 0) return;

            // Decide per axis: stretch (near full size), edge A (0 / bottom), edge B (1 / top) or centre.
            float ax0, ax1, ay0, ay1;
            bool stretchX = w >= r.x * .94f, stretchY = h >= r.y * .94f;
            float cx = x + w / 2f, cy = y + h / 2f;
            float fx = stretchX ? -1f : forceX ?? (cx < r.x * .33f ? 0f : cx > r.x * .67f ? 1f : .5f);   // forceX: 0 left, .5 centre, 1 right
            float fy = stretchY ? -1f : cy < r.y * .33f ? 1f : cy > r.y * .67f ? 0f : .5f;   // y: 1 = top edge, 0 = bottom edge
            ax0 = stretchX ? 0f : fx; ax1 = stretchX ? 1f : fx;
            ay0 = stretchY ? 0f : fy; ay1 = stretchY ? 1f : fy;
            rt.anchorMin = new Vector2(ax0, ay0); rt.anchorMax = new Vector2(ax1, ay1);   // pivot stays top-left
            // Final values are always written explicitly, so the result does not depend on how the anchor setters adjust offsets.
            if (stretchX) { rt.offsetMin = new Vector2(x, rt.offsetMin.y); rt.offsetMax = new Vector2(-(r.x - (x + w)), rt.offsetMax.y); }
            else { rt.sizeDelta = new Vector2(w, rt.sizeDelta.y); rt.anchoredPosition = new Vector2(x - fx * r.x, rt.anchoredPosition.y); }
            if (stretchY) { rt.offsetMin = new Vector2(rt.offsetMin.x, r.y - (y + h)); rt.offsetMax = new Vector2(rt.offsetMax.x, -y); }
            else { rt.sizeDelta = new Vector2(rt.sizeDelta.x, h); rt.anchoredPosition = new Vector2(rt.anchoredPosition.x, (1f - fy) * r.y - y); }
            rt.gameObject.AddComponent<EdgeAnchored>();
        }

    }
}
