using TMPro;
using UnityEngine;

namespace HooliganManager.UIKit.Wp15
{
    /// <summary>
    /// Barlow / Barlow Condensed (SIL OFL 1.1) for the WP15 theme, built at runtime as dynamic TMP font assets
    /// (no editor Font Asset Creator step). TTFs live in Assets/Fonts/Barlow/Resources/ (OFL.txt beside them).
    /// Missing files = null: Wp15Ui then keeps the TMP default font, so nothing breaks before the fonts are added.
    /// Glyphs the Barlow files lack fall back to the TMP default font.
    /// </summary>
    public static class Wp15Fonts
    {
        public const string DisplayFile = "BarlowCondensed-Bold", BodyFile = "Barlow-Medium";
        static TMP_FontAsset display, body; static bool tried;

        public static TMP_FontAsset Display { get { Load(); return display; } }
        public static TMP_FontAsset Body { get { Load(); return body; } }

        static void Load()
        {
            if (tried) return; tried = true;
            display = Make(DisplayFile); body = Make(BodyFile) ?? display;
        }

        static TMP_FontAsset Make(string file)
        {
            var font = Resources.Load<Font>(file);
            if (!font) return null;
            var asset = TMP_FontAsset.CreateFontAsset(font, 90, 9, UnityEngine.TextCore.LowLevel.GlyphRenderMode.SDFAA, 1024, 1024, AtlasPopulationMode.Dynamic);
            if (!asset) return null;
            asset.name = file + " SDF (runtime)";
            var fallback = TMP_Settings.defaultFontAsset;
            if (fallback && fallback != asset) { if (asset.fallbackFontAssetTable == null) asset.fallbackFontAssetTable = new System.Collections.Generic.List<TMP_FontAsset>(); asset.fallbackFontAssetTable.Add(fallback); }
            return asset;
        }
    }
}
