#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>Creates clothing masks from the existing UVs. Geometry, skin textures and rigs stay unchanged.</summary>
public static class NewCharacterKitBuilder
{
    const int Size = 512;
    public static void Build()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Update character materials in Edit Mode.");
        var shader = Shader.Find("Hooligan/Faction Character");
        if (!shader) throw new InvalidOperationException("Faction character shader has not imported.");
        var roles = RoleCharacterModels.Current;
        var report = new List<string>();
        foreach (var entry in roles.gangs.entries.Concat(roles.civilians.entries).Concat(roles.police.entries))
        {
            var prefab = entry.optimizedModelPrefab;
            var lod = prefab.GetComponent<LODGroup>().GetLODs()[0];
            var masks = new Dictionary<Material, byte[]>();
            var lowerMasks = new Dictionary<Material, byte[]>();
            foreach (var skin in lod.renderers.Cast<SkinnedMeshRenderer>())
            {
                var mesh = skin.sharedMesh; var weights = mesh.boneWeights; var uv = mesh.uv;
                if (uv.Length != mesh.vertexCount || weights.Length != mesh.vertexCount) continue;
                var cloth = skin.bones.Select(b => IsClothingBone(b ? b.name : "")).ToArray();
                var legs = skin.bones.Select(b => IsLowerClothingBone(b ? b.name : "")).ToArray();
                var coverage = weights.Select(w => Weight(w.boneIndex0, w.weight0) + Weight(w.boneIndex1, w.weight1) + Weight(w.boneIndex2, w.weight2) + Weight(w.boneIndex3, w.weight3)).ToArray();
                float Weight(int bone, float value) => bone >= 0 && bone < cloth.Length && cloth[bone] ? value : 0;
                var lowerCoverage = weights.Select(w => Leg(w.boneIndex0, w.weight0) + Leg(w.boneIndex1, w.weight1) + Leg(w.boneIndex2, w.weight2) + Leg(w.boneIndex3, w.weight3)).ToArray();
                float Leg(int bone, float value) => bone >= 0 && bone < legs.Length && legs[bone] ? value : 0;
                for (int slot = 0; slot < mesh.subMeshCount; slot++)
                {
                    var material = skin.sharedMaterials[Mathf.Min(slot, skin.sharedMaterials.Length - 1)];
                    if (!masks.TryGetValue(material, out var pixels)) masks.Add(material, pixels = new byte[Size * Size]);
                    if (!lowerMasks.TryGetValue(material, out var lowerPixels)) lowerMasks.Add(material, lowerPixels = new byte[Size * Size]);
                    var source = ReadBase(material);
                    var triangles = mesh.GetTriangles(slot);
                    for (int i = 0; i < triangles.Length; i += 3)
                    {
                        int a = triangles[i], b = triangles[i + 1], c = triangles[i + 2];
                        if (Mathf.Max(lowerCoverage[a], Mathf.Max(lowerCoverage[b], lowerCoverage[c])) >= .35f)
                            Raster(uv[a], uv[b], uv[c], lowerCoverage[a], lowerCoverage[b], lowerCoverage[c], lowerPixels, source);
                        if (Mathf.Max(coverage[a], Mathf.Max(coverage[b], coverage[c])) < .35f) continue;
                        Raster(uv[a], uv[b], uv[c], coverage[a], coverage[b], coverage[c], pixels);
                    }
                }
            }
            foreach (var pair in masks)
            {
                int count = pair.Value.Count(v => v > 127);
                if (count < 8) continue;
                var material = pair.Key;
                string path = AssetDatabase.GetAssetPath(material);
                string maskPath = Path.ChangeExtension(path, null) + "_ClothingMask.png";
                var image = new Texture2D(Size, Size, TextureFormat.RGB24, false, true);
                var lowerKit = lowerMasks.TryGetValue(material, out var lowerValues) ? lowerValues : new byte[Size * Size];
                image.SetPixels32(pair.Value.Select((value, at) => new Color32(value, lowerKit[at], 0, 255)).ToArray()); image.Apply();
                File.WriteAllBytes(maskPath, image.EncodeToPNG()); UnityEngine.Object.DestroyImmediate(image);
                AssetDatabase.ImportAsset(maskPath);
                var importer = (TextureImporter)AssetImporter.GetAtPath(maskPath);
                importer.sRGBTexture = false; importer.mipmapEnabled = true; importer.textureCompression = TextureImporterCompression.Compressed;
                var android = importer.GetPlatformTextureSettings("Android");
                android.overridden = true; android.maxTextureSize = Size; android.format = TextureImporterFormat.ASTC_8x8;
                importer.SetPlatformTextureSettings(android); importer.SaveAndReimport();
                material.shader = shader;
                if (!material.name.StartsWith("FactionCloth", StringComparison.Ordinal)) material.name = "FactionCloth_" + material.name;
                material.SetTexture("_FactionMask", AssetDatabase.LoadAssetAtPath<Texture2D>(maskPath));
                material.SetColor("_BaseColor", Color.white); EditorUtility.SetDirty(material);
                report.Add(prefab.name + " / " + material.name + ": clothing mask " + count + " pixels, lower kit " + lowerKit.Count(v => v > 127) + " pixels. Skin and face excluded.");
            }
        }
        foreach (var copy in bases.Values) if (copy) UnityEngine.Object.DestroyImmediate(copy);
        bases.Clear();
        AssetDatabase.SaveAssets();
        report.Add("SUCCESS: role colours are applied using material properties and UV masks; no geometry or animation changes.");
        File.WriteAllLines("Artifacts/Recovery/new-character-materials.txt", report);
    }

    static bool IsClothingBone(string name)
    {
        name = name.ToLowerInvariant();
        return name.Contains("spine") || name.Contains("chest") || name.Contains("shoulder") || name.EndsWith("leftarm") || name.EndsWith("rightarm");
    }

    /// <summary>Hips, thighs and shins carry shorts/trousers; feet keep their shoes.</summary>
    static bool IsLowerClothingBone(string name)
    {
        name = name.ToLowerInvariant();
        return name.EndsWith("hips") || name.Contains("upleg") || name.EndsWith("leftleg") || name.EndsWith("rightleg");
    }

    /// <summary>Bare legs stay skin: warm, red-leaning texels are excluded from the lower kit.</summary>
    static bool IsSkin(Color c) => c.r > .3f && c.r >= c.g && c.g >= c.b && c.r - c.b > .12f && c.r - c.g < .3f;

    static readonly Dictionary<Material, Texture2D> bases = new Dictionary<Material, Texture2D>();
    static Texture2D ReadBase(Material material)
    {
        if (!material) return null;
        if (bases.TryGetValue(material, out var cached)) return cached;
        var texture = material.HasProperty("_BaseMap") ? material.GetTexture("_BaseMap") : material.mainTexture;
        Texture2D copy = null;
        if (texture)
        {
            var target = RenderTexture.GetTemporary(Size, Size, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            Graphics.Blit(texture, target);
            var previous = RenderTexture.active; RenderTexture.active = target;
            copy = new Texture2D(Size, Size, TextureFormat.RGBA32, false);
            copy.ReadPixels(new Rect(0, 0, Size, Size), 0, 0); copy.Apply();
            RenderTexture.active = previous; RenderTexture.ReleaseTemporary(target);
        }
        bases[material] = copy;
        return copy;
    }

    static void Raster(Vector2 a, Vector2 b, Vector2 c, float wa, float wb, float wc, byte[] pixels, Texture2D source = null)
    {
        a *= Size - 1; b *= Size - 1; c *= Size - 1;
        float denominator = (b.y - c.y) * (a.x - c.x) + (c.x - b.x) * (a.y - c.y);
        if (Mathf.Abs(denominator) < .0001f) return;
        int minX = Mathf.Clamp(Mathf.FloorToInt(Mathf.Min(a.x, Mathf.Min(b.x, c.x))), 0, Size - 1);
        int maxX = Mathf.Clamp(Mathf.CeilToInt(Mathf.Max(a.x, Mathf.Max(b.x, c.x))), 0, Size - 1);
        int minY = Mathf.Clamp(Mathf.FloorToInt(Mathf.Min(a.y, Mathf.Min(b.y, c.y))), 0, Size - 1);
        int maxY = Mathf.Clamp(Mathf.CeilToInt(Mathf.Max(a.y, Mathf.Max(b.y, c.y))), 0, Size - 1);
        for (int y = minY; y <= maxY; y++) for (int x = minX; x <= maxX; x++)
        {
            float first = ((b.y - c.y) * (x - c.x) + (c.x - b.x) * (y - c.y)) / denominator;
            float second = ((c.y - a.y) * (x - c.x) + (a.x - c.x) * (y - c.y)) / denominator;
            float third = 1 - first - second;
            if (first < -.001f || second < -.001f || third < -.001f) continue;
            if (source && IsSkin(source.GetPixel(x, y))) continue;
            byte value = (byte)Mathf.RoundToInt(Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.36f, .70f, first * wa + second * wb + third * wc)) * 255);
            int at = y * Size + x;
            if (value > pixels[at]) pixels[at] = value;
        }
    }
}
#endif
