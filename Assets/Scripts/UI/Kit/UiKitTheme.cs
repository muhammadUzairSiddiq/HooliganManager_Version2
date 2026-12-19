using UnityEngine;

namespace HooliganManager.UIKit
{
    /// <summary>
    /// Maps UI roles to the generated kit sprites and brand colours. Generated at Assets/Resources/UiKitTheme.asset by
    /// Hooligan > Front-end > Generate UI Kit; redesigned screens read <see cref="Current"/> instead of hard-coding art.
    /// 9-slice sprites (panels, buttons, badge, bar) must be used with Image.Type.Sliced.
    /// </summary>
    [CreateAssetMenu(menuName = "Hooligan/UI Kit Theme", fileName = "UiKitTheme")]
    public sealed class UiKitTheme : ScriptableObject
    {
        [Header("9-slice")]
        public Sprite panelGlass, panelAccent, buttonPrimary, buttonSecondary, buttonDanger, badgePill, barFrame, barFill;
        [Header("Icons")]
        public Sprite iconCash, iconGems, iconSupplies, iconIntel;
        [Header("Overlay")]
        public Sprite vignette;
        [Header("Brand colours")]
        public Color navy = new Color32(9, 15, 20, 255);
        public Color navyPanel = new Color32(18, 27, 34, 255);
        public Color amber = new Color32(232, 186, 90, 255);
        public Color red = new Color32(197, 43, 49, 255);
        public Color green = new Color32(97, 193, 116, 255);
        public Color text = new Color32(238, 241, 234, 255);
        public Color textMuted = new Color32(155, 173, 181, 255);

        static UiKitTheme cached;
        public static UiKitTheme Current => cached ? cached : cached = Resources.Load<UiKitTheme>("UiKitTheme");

        public enum ButtonRole { Primary, Secondary, Danger }
        public Sprite Button(ButtonRole role) => role == ButtonRole.Primary ? buttonPrimary : role == ButtonRole.Danger ? buttonDanger : buttonSecondary;
        public Sprite Icon(string currency)
        {
            switch ((currency ?? "").ToLowerInvariant())
            {
                case "cash": case "money": return iconCash;
                case "gems": case "gem": return iconGems;
                case "supplies": return iconSupplies;
                case "intel": return iconIntel;
                default: return null;
            }
        }
    }
}
