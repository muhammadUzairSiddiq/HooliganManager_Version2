using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace HooliganManager.UIKit
{
    /// <summary>Dims the kit skin and the label while the button is not interactable (the root image is only a hit area).</summary>
    // Saved in scenes: this class must stay in a file with its own name, otherwise the scene stores no valid script reference and the device build crashes on load.
    public sealed class UiKitButtonState : MonoBehaviour
    {
        public Image skin; public TextMeshProUGUI label; public Color labelColor = Color.white;
        Selectable selectable; bool last = true, init;
        void Awake() => selectable = GetComponent<Selectable>();
        float lastHeight;
        public void Fit() { if (!skin) return; var rt = (RectTransform)transform; lastHeight = rt.rect.height; UiKitSkin.FitSkin(rt, skin); }
        void LateUpdate()
        {
            if (!selectable) return;
            if (skin && Mathf.Abs(((RectTransform)transform).rect.height - lastHeight) > .5f) Fit();
            bool on = selectable.IsInteractable();
            if (init && on == last) return;
            init = true; last = on;
            if (skin) skin.color = on ? Color.white : new Color(.55f, .58f, .62f, .75f);
            if (label) label.color = on ? labelColor : new Color(labelColor.r, labelColor.g, labelColor.b, .55f);
        }
    }
}
