using UnityEngine;
using UnityEngine.UI;

namespace HooliganManager.UIKit
{
    /// <summary>One scaler rule for every canvas: 1920x1080 reference, match height (1). Wide phones and 4:3 iPads keep UI height constant.</summary>
    [ExecuteAlways, RequireComponent(typeof(CanvasScaler))]
    public sealed class CanvasScalerSetup : MonoBehaviour
    {
        public static readonly Vector2 Reference = new Vector2(1920, 1080);
        void OnEnable() => Apply(GetComponent<CanvasScaler>());
        public static void Apply(CanvasScaler s)
        {
            if (!s) return;
            s.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            s.referenceResolution = Reference;
            s.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            s.matchWidthOrHeight = 1f;
        }
    }
}
