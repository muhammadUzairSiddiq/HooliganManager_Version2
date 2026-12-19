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

        public void Apply()
        {
            if (!rt) rt = (RectTransform)transform;
            var sa = Screen.safeArea; applied = sa; size = new Vector2Int(Screen.width, Screen.height);
            if (Screen.width <= 0 || Screen.height <= 0) return;
            var min = sa.position; var max = sa.position + sa.size;
            min.x = left ? min.x / Screen.width : 0; max.x = right ? max.x / Screen.width : 1;
            min.y = bottom ? min.y / Screen.height : 0; max.y = top ? max.y / Screen.height : 1;
            rt.anchorMin = min; rt.anchorMax = max; rt.offsetMin = rt.offsetMax = Vector2.zero;
        }
    }
}
