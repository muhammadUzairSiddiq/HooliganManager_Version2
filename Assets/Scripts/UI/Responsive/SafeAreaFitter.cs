using UnityEngine;

namespace HooliganManager.UIKit
{
    /// <summary>
    /// Fits this RectTransform to Screen.safeArea (notches, rounded corners, home bar), in landscape. Put it on a full-stretch
    /// child "SafeArea" of the Canvas and parent the interactive UI under it; backgrounds stay on the Canvas so they bleed edge to edge.
    /// </summary>
    [ExecuteAlways, RequireComponent(typeof(RectTransform))]
    public sealed class SafeAreaFitter : MonoBehaviour
    {
        public bool left = true, right = true, top = true, bottom = true;
        Rect applied; Vector2Int size; RectTransform rt;

        void OnEnable() { rt = (RectTransform)transform; Apply(); }
        void Update() { if (Screen.safeArea != applied || size.x != Screen.width || size.y != Screen.height) Apply(); }

        /// <summary>Editor layout checks only: a synthetic safe area / screen size (null = the real Screen).</summary>
        public static Rect? DebugSafe; public static Vector2Int? DebugScreen;
        public void Apply()
        {
            if (!rt) rt = (RectTransform)transform;
            var sa = DebugSafe ?? Screen.safeArea; var scr = DebugScreen ?? new Vector2Int(Screen.width, Screen.height); applied = sa; size = scr;
            if (scr.x <= 0 || scr.y <= 0) return;
            var min = sa.position; var max = sa.position + sa.size;
            min.x = left ? min.x / scr.x : 0; max.x = right ? max.x / scr.x : 1;
            min.y = bottom ? min.y / scr.y : 0; max.y = top ? max.y / scr.y : 1;
            rt.anchorMin = min; rt.anchorMax = max; rt.offsetMin = rt.offsetMax = Vector2.zero;
        }
    }
}
