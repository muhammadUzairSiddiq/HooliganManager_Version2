using TMPro;
using UnityEngine;

namespace HooliganManager.UIKit.Wp15
{
    /// <summary>Which accent a screen or control uses. One accent per mode (WP15 "Floodlight Steel").</summary>
    public enum Wp15Accent { Firm, Rival, Police, Reward, Steel }

    /// <summary>
    /// WP15 "Floodlight Steel" design tokens (Docs/Recovery/New_City/WP15_UI_Theme_Mockups.md). Optional asset at
    /// Resources/Wp15/Wp15Theme; without it a default instance with the approved values is used, so screens never depend on an asset.
    /// All sizes are mockup pixels on the 2400x1080 reference canvas (CanvasScaler Expand, see <see cref="Wp15Ui.ConfigureScaler"/>).
    /// </summary>
    [CreateAssetMenu(menuName = "Hooligan/WP15 UI Theme", fileName = "Wp15Theme")]
    public sealed class Wp15Theme : ScriptableObject
    {
        public const string ResourcePath = "Wp15/Wp15Theme";
        public static readonly Vector2 Reference = new Vector2(2400, 1350);   // 24 Dec developer: Android landscape 16:9 is the design reference (= 1920x1080 at 1.25 units per px, the WP15 unit grid kept)

        [Header("Surfaces")]
        public Color ink0 = Hex(0x070C12), ink1 = Hex(0x0D1520), panel = Hex(0x182536), steel = Hex(0x2C3E54), steelLine = Hex(0x22344A), steelHi = Hex(0x34506E), track = Hex(0x0A1018);
        [Header("Text")]
        public Color text = Hex(0xEEF2F6), textMuted = Hex(0xA9B7C6), textOnLight = Hex(0x04160C), textOnGold = Hex(0x2A1A00);
        [Header("Mode accents (light / dark)")]
        public Color firm = Hex(0x2FD27A), firmDark = Hex(0x17924F);
        public Color rival = Hex(0xFF4D57), rivalDark = Hex(0xB3222C);
        public Color police = Hex(0x3D8BFF), policeDark = Hex(0x1F57C2);
        public Color reward = Hex(0xFFC23D), rewardDark = Hex(0xC98A12);
        public Color steelButton = Hex(0x2E4360), steelButtonDark = Hex(0x1A2738);
        [Header("Command tile colours")]
        public Color cmdMove = Hex(0x1DB462), cmdAttack = Hex(0xD93A43), cmdGuard = Hex(0xC98A12), cmdPatrol = Hex(0x2F6FD8), cmdRegroup = Hex(0x8A4FE0), cmdRetreat = Hex(0x4A5D74), cmdSpecial = Hex(0xFF8A1F);
        [Header("Overlay")]
        public Color dim = new Color(4 / 255f, 8 / 255f, 12 / 255f, .74f);
        [Header("Fonts (Barlow Condensed / Barlow, OFL). Empty = TMP default font")]
        public TMP_FontAsset display;
        public TMP_FontAsset body;
        [Header("Type scale (mockup px)")]
        public float d1 = 96, h1 = 64, h2 = 46, h3 = 36, bodySize = 30, label = 26, number = 36;
        [Header("Controls (mockup px)")]
        public float buttonHeight = 96, buttonSmall = 72, buttonLarge = 124, iconButton = 88, chipHeight = 72, commandTile = 144, panelHeader = 62;
        [Header("Key art")]
        public Texture2D keyArtFirm, keyArtPolice;

        static Wp15Theme current;
        public static Wp15Theme Current
        {
            get
            {
                if (current) return current;
                current = Resources.Load<Wp15Theme>(ResourcePath);
                if (!current) { current = CreateInstance<Wp15Theme>(); current.hideFlags = HideFlags.DontSave; }
                return current;
            }
        }

        public Color Accent(Wp15Accent a) => a == Wp15Accent.Firm ? firm : a == Wp15Accent.Rival ? rival : a == Wp15Accent.Police ? police : a == Wp15Accent.Reward ? reward : steelButton;
        public Color AccentDark(Wp15Accent a) => a == Wp15Accent.Firm ? firmDark : a == Wp15Accent.Rival ? rivalDark : a == Wp15Accent.Police ? policeDark : a == Wp15Accent.Reward ? rewardDark : steelButtonDark;
        /// <summary>Text/icon colour on a filled accent: dark on green and gold, white on red, blue and steel.</summary>
        public Color OnAccent(Wp15Accent a) => a == Wp15Accent.Firm ? textOnLight : a == Wp15Accent.Reward ? textOnGold : Color.white;

        public Texture2D KeyArt(bool police)
        {
            var t = police ? keyArtPolice : keyArtFirm;
            return t ? t : Resources.Load<Texture2D>(police ? "Wp15/wp15_keyart_police" : "Wp15/wp15_keyart_firm");
        }

        public static Color Hex(int rgb) => new Color(((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f, 1f);
    }
}
