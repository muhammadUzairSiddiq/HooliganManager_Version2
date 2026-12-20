using System.Collections.Generic;
using UnityEngine;

namespace HooliganManager.UIKit
{
    /// <summary>
    /// Put on a full-screen modal overlay. While it is active every sibling under the same parent (the menu behind it, except other
    /// UiModalCover overlays) is faded out and stops blocking taps, so nothing shows through or overlaps the modal. Restores on disable.
    /// Works in edit mode too (the Responsive Check opens overlays by SetActive).
    /// </summary>
    [ExecuteAlways, DisallowMultipleComponent]
    public sealed class UiModalCover : MonoBehaviour
    {
        /// <summary>Sibling names that stay visible (backdrop art).</summary>
        public string[] keep = new string[0];
        struct Saved { public CanvasGroup group; public bool added; public float alpha; public bool blocks, interactable; }
        readonly List<Saved> saved = new List<Saved>();

        void OnEnable()
        {
            Restore();
            var parent = transform.parent; if (!parent) return;
            for (int i = 0; i < parent.childCount; i++)
            {
                var t = parent.GetChild(i);
                if (t == transform || t.GetComponent<UiModalCover>() || !t.gameObject.activeSelf || System.Array.IndexOf(keep, t.name) >= 0) continue;
                var g = t.GetComponent<CanvasGroup>(); bool added = false;
                if (!g) { g = t.gameObject.AddComponent<CanvasGroup>(); added = true; }
                saved.Add(new Saved { group = g, added = added, alpha = g.alpha, blocks = g.blocksRaycasts, interactable = g.interactable });
                g.alpha = 0f; g.blocksRaycasts = false; g.interactable = false;
            }
        }

        void OnDisable() => Restore();

        void Restore()
        {
            foreach (var s in saved)
            {
                if (!s.group) continue;
                if (s.added) { if (Application.isPlaying) Destroy(s.group); else DestroyImmediate(s.group); }
                else { s.group.alpha = s.alpha; s.group.blocksRaycasts = s.blocks; s.group.interactable = s.interactable; }
            }
            saved.Clear();
        }
    }
}
