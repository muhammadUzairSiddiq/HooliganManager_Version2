using UnityEditor;
using UnityEngine;

namespace HooliganManager.NewCity.EditorTools
{
    /// <summary>24 Dec: import settings of the generated crew avatars and street albedos (LadLooks), so a re-render never needs hand work.</summary>
    sealed class LadLooksImport : AssetPostprocessor
    {
        void OnPreprocessTexture()
        {
            bool avatar = assetPath.StartsWith("Assets/Resources/LadAvatars/"), street = assetPath.StartsWith("Assets/Resources/LadLooks/");
            if (!avatar && !street) return;
            var t = (TextureImporter)assetImporter; t.maxTextureSize = 512; t.npotScale = TextureImporterNPOTScale.None; t.isReadable = false; t.textureCompression = TextureImporterCompression.CompressedHQ;
            if (avatar) { t.textureType = TextureImporterType.Sprite; t.spriteImportMode = SpriteImportMode.Single; t.alphaIsTransparency = true; t.mipmapEnabled = false; t.wrapMode = TextureWrapMode.Clamp; }
            else { t.textureType = TextureImporterType.Default; t.mipmapEnabled = true; t.alphaSource = TextureImporterAlphaSource.None; }
            foreach (var p in new[] { "Android", "iPhone" })
                t.SetPlatformTextureSettings(new TextureImporterPlatformSettings { name = p, overridden = true, maxTextureSize = 512, format = avatar ? TextureImporterFormat.ASTC_5x5 : TextureImporterFormat.ASTC_6x6 });
        }
    }
}
