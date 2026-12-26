using UnityEngine;

namespace HooliganManager.UIKit
{
    /// <summary>Marks a RectTransform that ResponsiveLayout has already re-anchored (so it is never converted twice).</summary>
    // Saved in scenes: this class must stay in a file with its own name, otherwise the scene stores no valid script reference and the device build crashes on load.
    public sealed class EdgeAnchored : MonoBehaviour { }
}
