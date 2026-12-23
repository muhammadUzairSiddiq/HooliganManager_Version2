using UnityEngine;

/// <summary>Density-independent touch sizes. Screen.dpi on phones/tablets; 160 dpi = 1 dp = 1 px (Android convention).</summary>
public static class TouchDp
{
    /// <summary>Pixels per dp, clamped so a wrong or zero Screen.dpi (editor, some devices) cannot break touch.</summary>
    public static float PixelsPerDp
    {
        get
        {
            float dpi = Screen.dpi;
            if (dpi <= 1f) dpi = Mathf.Max(160f, Screen.height / 6.5f * 1.05f); // unknown: assume ~6.5 inch tall-ish phone density
            return Mathf.Clamp(dpi / 160f, 1f, 4.5f);
        }
    }
    public static float Px(float dp) => dp * PixelsPerDp;
    public const float TapSlopDp = 10f;       // a finger that moves less than this is still a tap
    public const float MinTargetDp = 48f;     // minimum tap target size
}
