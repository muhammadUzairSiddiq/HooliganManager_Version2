using UnityEngine;

namespace HooliganManager.UIKit
{
    /// <summary>Locks the app to landscape (both directions) at startup. No scene object needed.</summary>
    public static class LandscapeOnly
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Lock() => Apply();

        public static void Apply()
        {
            Screen.autorotateToPortrait = false;
            Screen.autorotateToPortraitUpsideDown = false;
            Screen.autorotateToLandscapeLeft = true;
            Screen.autorotateToLandscapeRight = true;
            Screen.orientation = ScreenOrientation.AutoRotation;   // restricted to the two landscape sides above
        }
    }
}
