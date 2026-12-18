using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Builds or updates the Harbourne material library (Art_Kit_Spec.md "Materials" table) in
/// Assets/NewCity/Art/Materials with the HooliganCity/Lit shader. Safe to re-run: it only
/// writes the .mat files listed here and keeps their GUIDs.
/// UV convention for tiled sets: UV0 in metres (1 UV unit = 1 m); the material tiling holds
/// the real-world size of the texture. Atlas sets (Window_Glass, Livery_Police) use 0-1 UVs.
/// </summary>
public static class NewCityMaterialLibrary
{
    const string Shader = "HooliganCity/Lit";

    public sealed class Spec
    {
        public string Name, Set, Prefix;   // Prefix: texture file prefix when it differs from Set
        public float TileMetres = 1f;      // 0 = atlas / 0-1 UVs (tiling 1)
        public Color Base = Color.white;  // sRGB
        public float Metallic = 1f, Smoothness = 1f, NormalScale = 1f, Occlusion = 1f;
        public float VertexTint = 1f, VertexAO = 1f, EmissionVertexTint, Wet, AtlasCells;
        public string Emission;           // emission texture set (Window_Glass) or "white"
        public Color EmissionColor = Color.black; // linear HDR
        public bool NoMask, NoNormal;
    }

    // VertexTint 1 = multiply by vertex colour RGB (white = no change; meshes without colours read white).
    public static readonly Spec[] Specs =
    {
        new Spec { Name = "M_Brick_Red", Set = "Brick_Red", TileMetres = 2f },
        new Spec { Name = "M_Brick_Brown", Set = "Brick_Red", TileMetres = 2f, Base = new Color(0.66f, 0.52f, 0.46f) },
        new Spec { Name = "M_Brick_Painted", Set = "Brick_Painted", TileMetres = 2f },
        new Spec { Name = "M_Stone_Trim", Set = "Concrete", TileMetres = 1f, Base = new Color(0.96f, 0.90f, 0.80f), NormalScale = 0.6f },
        new Spec { Name = "M_Roof_Slate", Set = "Roof_Slate", TileMetres = 1.5f, Wet = 0.5f },
        new Spec { Name = "M_Roof_Flat", Set = "Roof_Flat", TileMetres = 2f, Base = new Color(0.8f, 0.8f, 0.8f), Wet = 1f },
        new Spec { Name = "M_Window_Glass", TileMetres = 0f, Base = new Color(0.10f, 0.12f, 0.14f), Metallic = 0f, Smoothness = 0.95f, VertexTint = 0f,
                   NoMask = true, NoNormal = true, Emission = "Window_Glass", AtlasCells = 4f, EmissionColor = new Color(0.70f, 0.56f, 0.385f) },   // 19 Dec: warm interiors (1, .8, .55) x 0.7 by day (WP4e hand-over)
        new Spec { Name = "M_Wood_Paint", Set = "Wood_Paint", TileMetres = 1f, Smoothness = 0.9f },
        new Spec { Name = "M_Metal_Dark", Set = "Metal_Dark", TileMetres = 1f, Base = new Color(0.2f, 0.2f, 0.21f) },
        new Spec { Name = "M_Metal_Galvanised", Set = "Metal_Galvanised", TileMetres = 1f, Base = new Color(0.9f, 0.92f, 0.94f), Metallic = 0.5f, Smoothness = 0.6f },
        new Spec { Name = "M_Concrete", Set = "Concrete", TileMetres = 2f, Base = new Color(0.75f, 0.75f, 0.74f), Wet = 1f },
        new Spec { Name = "M_Asphalt", Set = "Asphalt", TileMetres = 2f, Wet = 1f, VertexTint = 0f },
        new Spec { Name = "M_Pavement", Set = "Pavement", TileMetres = 1.8f, Wet = 1f },
        new Spec { Name = "M_Cobble", Set = "Cobble", TileMetres = 2f, Wet = 1f, VertexTint = 0f },
        new Spec { Name = "M_Grass", Set = "Grass", TileMetres = 2f, Wet = 0.3f },
        new Spec { Name = "M_Sand", Set = "Sand", TileMetres = 2f, Wet = 0.6f, VertexTint = 0f },
        new Spec { Name = "M_Fabric_Awning", Set = "Fabric_Awning", TileMetres = 0.5f },
        new Spec { Name = "M_Signage", Set = "Wood_Paint", TileMetres = 1f, NormalScale = 0.4f, Smoothness = 0.7f },
        new Spec { Name = "M_Livery_Police", Set = "Livery", Prefix = "Livery_Police", TileMetres = 0f, NoNormal = true, VertexTint = 0f },
        new Spec { Name = "M_Emissive_Lights", TileMetres = 0f, Metallic = 0f, Smoothness = 0.8f, NoMask = true, NoNormal = true,
                   EmissionVertexTint = 1f, Emission = "white", EmissionColor = new Color(4f, 4f, 4f) },
    };

    [MenuItem("Hooligan/New City/Rebuild Material Library")]
    public static void Build()
    {
        var shader = UnityEngine.Shader.Find(Shader);
        if (shader == null) { Debug.LogError("[NewCity] Shader " + Shader + " not found."); return; }
        Directory.CreateDirectory(NewCityAssetPostprocessor.MaterialsRoot);

        foreach (var spec in Specs)
        {
            string path = NewCityAssetPostprocessor.MaterialsRoot + spec.Name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            bool created = material == null;
            if (created) material = new Material(shader) { name = spec.Name };
            material.shader = shader;
            Apply(material, spec);
            if (created) AssetDatabase.CreateAsset(material, path);
            EditorUtility.SetDirty(material);
        }
        AssetDatabase.SaveAssets();
        Debug.Log($"[NewCity] Material library built: {Specs.Length} materials in {NewCityAssetPostprocessor.MaterialsRoot}");
    }

    static Texture2D Tex(string set, string map, string prefix = null) =>
        set == null ? null : AssetDatabase.LoadAssetAtPath<Texture2D>($"{NewCityAssetPostprocessor.TexturesRoot}{set}/T_{prefix ?? set}_{map}.png");

    static void Apply(Material m, Spec s)
    {
        float tiling = s.TileMetres > 0f ? 1f / s.TileMetres : 1f;
        var albedo = Tex(s.Set, "BaseColor", s.Prefix);
        m.SetTexture("_BaseMap", albedo);
        m.SetTextureScale("_BaseMap", new Vector2(tiling, tiling));
        m.SetTextureOffset("_BaseMap", Vector2.zero);
        m.SetColor("_BaseColor", s.Base);

        var normal = s.NoNormal ? null : Tex(s.Set, "Normal", s.Prefix);
        m.SetTexture("_BumpMap", normal);
        m.SetFloat("_BumpScale", s.NormalScale);
        Keyword(m, "_NORMALMAP", "_UseNormalMap", normal != null);

        var mask = s.NoMask ? null : Tex(s.Set, "Mask", s.Prefix);
        m.SetTexture("_MaskMap", mask);
        Keyword(m, "_MASKMAP", "_UseMaskMap", mask != null);
        m.SetFloat("_Metallic", mask != null ? s.Metallic : Mathf.Min(s.Metallic, 1f));
        m.SetFloat("_Smoothness", s.Smoothness);
        m.SetFloat("_OcclusionStrength", s.Occlusion);

        bool emissive = s.Emission != null;
        m.SetTexture("_EmissionMap", emissive && s.Emission != "white" ? Tex(s.Emission, "Emission") : null);
        m.SetColor("_EmissionColor", emissive ? s.EmissionColor : Color.black);
        Keyword(m, "_EMISSION", "_UseEmission", emissive);
        m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.EmissiveIsBlack;

        m.SetFloat("_VertexTint", s.VertexTint);
        m.SetFloat("_VertexAO", s.VertexAO);
        m.SetFloat("_EmissionVertexTint", s.EmissionVertexTint);
        m.SetFloat("_WetResponse", s.Wet);
        m.SetFloat("_EmissionAtlasCells", s.AtlasCells);
        m.enableInstancing = true;
    }

    static void Keyword(Material m, string keyword, string toggle, bool on)
    {
        m.SetFloat(toggle, on ? 1f : 0f);
        if (on) m.EnableKeyword(keyword); else m.DisableKeyword(keyword);
    }
}
