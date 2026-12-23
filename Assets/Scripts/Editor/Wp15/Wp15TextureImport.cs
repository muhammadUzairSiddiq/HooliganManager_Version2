using UnityEditor;
using UnityEngine;

namespace HooliganManager.UIKit.Wp15.EditorTools
{
    /// <summary>
    /// Import rules for Assets/Resources/Wp15/: the UI atlas and the two key-art textures.
    /// One atlas texture (1024², all panels, buttons, icons, currencies, crests) keeps WP15 at 1 UI draw-call batch per canvas.
    /// No mipmaps, clamp, bilinear, sprite-free (sprites are cut at runtime by Wp15Atlas with 9-slice borders), alpha is transparency.
    /// Android ASTC 6x6 / iOS ASTC 6x6 for key art; ASTC 4x4 for the atlas so thin icon strokes stay crisp.
    /// </summary>
    public sealed class Wp15TextureImport : AssetPostprocessor
    {
        const string Folder = "Assets/Resources/Wp15/";

        void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(Folder)) return;
            var ti = (TextureImporter)assetImporter;
            bool atlas = assetPath.EndsWith("wp15_atlas.png") || assetPath.EndsWith("wp15_style.png");   // 24 Dec: style atlas, same rules
            ti.textureType = assetPath.StartsWith(Folder + "Portraits/") ? TextureImporterType.Sprite : TextureImporterType.Default;
            ti.npotScale = TextureImporterNPOTScale.None;
            ti.mipmapEnabled = false;
            ti.wrapMode = TextureWrapMode.Clamp;
            ti.filterMode = FilterMode.Bilinear;
            ti.alphaSource = TextureImporterAlphaSource.FromInput;
            ti.alphaIsTransparency = true;
            ti.sRGBTexture = true;
            ti.isReadable = false;
            ti.maxTextureSize = atlas ? 1024 : 2048;
            ti.textureCompression = TextureImporterCompression.CompressedHQ;
            Platform(ti, "Android", atlas ? TextureImporterFormat.ASTC_4x4 : TextureImporterFormat.ASTC_6x6, atlas ? 1024 : 2048);
            Platform(ti, "iPhone", atlas ? TextureImporterFormat.ASTC_4x4 : TextureImporterFormat.ASTC_6x6, atlas ? 1024 : 2048);
        }

        static void Platform(TextureImporter ti, string name, TextureImporterFormat fmt, int max)
        {
            var s = ti.GetPlatformTextureSettings(name);
            s.overridden = true; s.format = fmt; s.maxTextureSize = max; s.compressionQuality = 100;
            ti.SetPlatformTextureSettings(s);
        }
    }

    /// <summary>Creates Assets/Resources/Wp15/Wp15Theme.asset (tokens) so fonts and key art can be assigned in the inspector.</summary>
    public static class Wp15ThemeMenu
    {
        [MenuItem("Hooligan/WP15/Create Theme Asset")]
        public static void CreateTheme()
        {
            const string path = "Assets/Resources/Wp15/Wp15Theme.asset";
            var existing = AssetDatabase.LoadAssetAtPath<Wp15Theme>(path);
            if (existing) { Selection.activeObject = existing; return; }
            var t = ScriptableObject.CreateInstance<Wp15Theme>();
            t.keyArtFirm = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Resources/Wp15/wp15_keyart_firm.png");
            t.keyArtPolice = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Resources/Wp15/wp15_keyart_police.png");
            AssetDatabase.CreateAsset(t, path); AssetDatabase.SaveAssets(); Selection.activeObject = t;
        }
    }
}
