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
        /// <summary>24 Dec button kit: heavy rounded display face for headings and buttons (Lilita One, SIL OFL, Google Fonts). Put
        /// LilitaOne-Regular.ttf in Assets/Fonts/LilitaOne/Resources/; until then Barlow Condensed Bold is used.</summary>
        public const string PreferredDisplayFile = "LilitaOne-Regular";
        static TMP_FontAsset display, body; static bool tried, missing; static Material displayFx;

        public static TMP_FontAsset Display { get { Load(); return display; } }
        /// <summary>True when the display face is Lilita One (mixed case, no tracking); false for the Barlow Condensed fallback.</summary>
        public static bool DisplayIsLilita { get { Load(); return display && display.name.StartsWith(PreferredDisplayFile); } }
        public static TMP_FontAsset Body { get { Load(); return body; } }

        static void Load()
        {
            // 23 Dec: re-make when Resources.UnloadUnusedAssets (scene loads, shot tools) destroyed the runtime assets;
            // that is why later screens fell back to LiberationSans while the first one showed Barlow
            if (tried && (display || missing)) return; tried = true; displayFx = null;
            display = Make(PreferredDisplayFile) ?? Make(DisplayFile); body = Make(BodyFile) ?? display; missing = !display;
        }

        /// <summary>Shared title material: thin dark outline + soft drop shadow (one instance for every title, no per-label material).</summary>
        public static Material DisplayFx
        {
            get
            {
                Load(); if (!display) return null;
                if (displayFx) return displayFx;
                displayFx = new Material(display.material) { name = "Wp15 Display FX" };
                displayFx.EnableKeyword("OUTLINE_ON"); displayFx.SetFloat("_OutlineWidth", .14f); displayFx.SetColor("_OutlineColor", new Color(.03f, .05f, .08f, .9f));
                displayFx.EnableKeyword("UNDERLAY_ON"); displayFx.SetColor("_UnderlayColor", new Color(0, 0, 0, .7f));
                displayFx.SetFloat("_UnderlayOffsetX", .35f); displayFx.SetFloat("_UnderlayOffsetY", -.55f); displayFx.SetFloat("_UnderlaySoftness", .35f); displayFx.SetFloat("_UnderlayDilate", .1f);
                Keep(displayFx); return displayFx;
            }
        }

        static void Keep(Object o) { if (o) o.hideFlags |= HideFlags.DontUnloadUnusedAsset; }

        static TMP_FontAsset Make(string file)
        {
            var font = Resources.Load<Font>(file);
            if (!font) return null;
            var asset = TMP_FontAsset.CreateFontAsset(font, 90, 9, UnityEngine.TextCore.LowLevel.GlyphRenderMode.SDFAA, 1024, 1024, AtlasPopulationMode.Dynamic);
            if (!asset) return null;
            asset.name = file + " SDF (runtime)";
            Keep(font); Keep(asset); Keep(asset.material); if (asset.atlasTextures != null) foreach (var tx in asset.atlasTextures) Keep(tx);
            var fallback = TMP_Settings.defaultFontAsset;
            if (fallback && fallback != asset) { if (asset.fallbackFontAssetTable == null) asset.fallbackFontAssetTable = new System.Collections.Generic.List<TMP_FontAsset>(); asset.fallbackFontAssetTable.Add(fallback); }
            return asset;
        }
    }
}
