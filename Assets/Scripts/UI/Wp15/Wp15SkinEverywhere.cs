using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace HooliganManager.UIKit.Wp15
{
    /// <summary>
    /// 25 Dec (developer: "how can the old UI still exist"): the old look can no longer reach the screen by being forgotten. Every screen-space canvas that
    /// is not built by the WP15 kit gets <see cref="Wp15HudSkin"/> the frame something is added to it, whichever system opened it.
    /// The rebuilt screens (own 2400x1080 scaler) are left alone.
    /// </summary>
    public sealed class Wp15SkinEverywhere : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot() { if (!Wp15SimpleHud.Enabled) return; var go = new GameObject("WP15 Skin everywhere"); DontDestroyOnLoad(go); go.AddComponent<Wp15SkinEverywhere>(); }

        float next; int seen = -1; readonly HashSet<Canvas> known = new HashSet<Canvas>();
        void LateUpdate()
        {
            if (Time.unscaledTime < next && seen == LandscapeUI.Version) return;
            next = Time.unscaledTime + 1f; seen = LandscapeUI.Version;
            known.RemoveWhere(c => !c);
            foreach (var c in FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (!c.isRootCanvas || c.renderMode == RenderMode.WorldSpace || !known.Add(c)) continue;
                if (Own(c) || c.GetComponent<Wp15HudSkin>()) continue;
                Wp15HudSkin.Attach(c.transform);
            }
        }
        public static bool Own(Canvas c)
        {
            if (!c) return true; if (c.name.StartsWith("WP15") || c.name.StartsWith("Wp15")) return true;
            var s = c.GetComponent<CanvasScaler>(); return s && s.referenceResolution == Wp15Theme.Reference;
        }
    }
}
