using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Import rules for the Harbourne (new city) art library.
/// Models under Assets/NewCity/Art/Models/: scale 1, lightmap UVs, FBX material slots remapped
/// by name to Assets/NewCity/Art/Materials/&lt;name&gt;.mat, LOD screen sizes 0.35/0.12/0.03.
/// Textures under Assets/NewCity/Art/Textures/: mipmaps, max 2048, ASTC 6x6 on Android/iOS,
/// normal / linear-data detection by suffix (_Normal, _Mask, _Emission stays sRGB).
/// Contract: Docs/Recovery/New_City/Art_Kit_Spec.md.
/// </summary>
sealed class NewCityAssetPostprocessor : AssetPostprocessor
{
    public const string ModelsRoot = "Assets/NewCity/Art/Models/";
    public const string TexturesRoot = "Assets/NewCity/Art/Textures/";
    public const string MaterialsRoot = "Assets/NewCity/Art/Materials/";

    static readonly float[] LodScreenSizes = { 0.35f, 0.12f, 0.03f };
    static readonly string[] GroundSets = { "/Asphalt/", "/Pavement/", "/Cobble/", "/Grass/", "/Sand/", "/Concrete/", "/Roof_Flat/" };
    static readonly Regex DuplicateSuffix = new Regex(@"(\.\d{3}|\s*\(Instance\))+$");

    public override uint GetVersion() => 1;

    string NormalizedPath => assetPath.Replace('\\', '/');

    void OnPreprocessModel()
    {
        if (!NormalizedPath.StartsWith(ModelsRoot)) return;
        var importer = (ModelImporter)assetImporter;
        importer.globalScale = 1f;
        importer.useFileScale = true;
        importer.bakeAxisConversion = true;
        importer.generateSecondaryUV = true;
        importer.importCameras = false;
        importer.importLights = false;
        importer.importVisibility = false;
        importer.importNormals = ModelImporterNormals.Import;
        importer.importTangents = ModelImporterTangents.CalculateMikk;
        importer.meshCompression = ModelImporterMeshCompression.Low;
        importer.optimizeMeshPolygons = true;
        importer.optimizeMeshVertices = true;
        importer.isReadable = NormalizedPath.Contains("/Vehicles/");   // 25 Dec: vans and traffic cars are merged while the game runs; unreadable parts merge into an empty mesh (invisible van)
        importer.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
        importer.materialLocation = ModelImporterMaterialLocation.InPrefab;
    }

    void OnPostprocessModel(GameObject root)
    {
        if (!NormalizedPath.StartsWith(ModelsRoot)) return;

        var cache = new Dictionary<string, Material>();
        foreach (var renderer in root.GetComponentsInChildren<Renderer>(true))
        {
            var materials = renderer.sharedMaterials;
            bool needsColours = false;
            for (int i = 0; i < materials.Length; i++)
            {
                if (materials[i] == null) continue;
                string slot = DuplicateSuffix.Replace(materials[i].name, string.Empty);
                var library = LoadLibraryMaterial(slot, cache);
                if (library == null) continue;
                materials[i] = library;
                if (library.HasProperty("_VertexTint") && library.GetFloat("_VertexTint") > 0f) needsColours = true;
            }
            renderer.sharedMaterials = materials;

            if (needsColours && MeshOf(renderer) is Mesh mesh && !mesh.HasVertexAttribute(VertexAttribute.Color))
                Debug.LogWarning($"[NewCity] {assetPath}: '{renderer.name}' uses a vertex-tinted material but has no colour attribute. Export a white colour attribute from Blender.");
        }

        foreach (var group in root.GetComponentsInChildren<LODGroup>(true))
        {
            var lods = group.GetLODs();
            for (int i = 0; i < lods.Length && i < LodScreenSizes.Length; i++)
                lods[i].screenRelativeTransitionHeight = LodScreenSizes[i];
            group.SetLODs(lods);
        }
    }

    Material LoadLibraryMaterial(string slot, Dictionary<string, Material> cache)
    {
        if (cache.TryGetValue(slot, out var cached)) return cached;
        string path = MaterialsRoot + slot + ".mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material != null)
            context.DependsOnArtifact(path);
        else
            Debug.LogWarning($"[NewCity] {assetPath}: material slot '{slot}' has no {path}. Use a name from Art_Kit_Spec.md, then reimport.");
        cache[slot] = material;
        return material;
    }

    static Mesh MeshOf(Renderer renderer)
    {
        if (renderer is SkinnedMeshRenderer skinned) return skinned.sharedMesh;
        var filter = renderer.GetComponent<MeshFilter>();
        return filter != null ? filter.sharedMesh : null;
    }

    void OnPreprocessTexture()
    {
        string path = NormalizedPath;
        if (!path.StartsWith(TexturesRoot)) return;
        var importer = (TextureImporter)assetImporter;
        string file = System.IO.Path.GetFileNameWithoutExtension(path);
        bool normal = file.EndsWith("_Normal");
        bool data = file.EndsWith("_Mask");

        importer.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
        importer.textureShape = TextureImporterShape.Texture2D;
        importer.sRGBTexture = !(normal || data);
        importer.alphaSource = data ? TextureImporterAlphaSource.FromInput : TextureImporterAlphaSource.None;
        importer.alphaIsTransparency = false;
        importer.mipmapEnabled = true;
        importer.streamingMipmaps = true;
        importer.wrapMode = TextureWrapMode.Repeat;
        importer.filterMode = FilterMode.Trilinear;
        importer.anisoLevel = System.Array.Exists(GroundSets, s => path.Contains(s)) ? 4 : 1;
        importer.maxTextureSize = 2048;
        importer.textureCompression = TextureImporterCompression.CompressedHQ;

        foreach (string platform in new[] { "Android", "iPhone" })
        {
            importer.SetPlatformTextureSettings(new TextureImporterPlatformSettings
            {
                name = platform,
                overridden = true,
                maxTextureSize = 2048,
                format = TextureImporterFormat.ASTC_6x6,
                textureCompression = TextureImporterCompression.CompressedHQ,
                compressionQuality = 50,
            });
        }
    }
}
