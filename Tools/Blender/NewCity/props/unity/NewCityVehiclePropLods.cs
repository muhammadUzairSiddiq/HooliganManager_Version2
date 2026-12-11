using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

/// <summary>
/// WP5 vehicles and props (Assets/NewCity/Art/Models/Vehicles/ and Props/).
/// Each FBX has &lt;Name&gt;_LOD0/1(/2) children plus named children shared by LOD0 and LOD1:
/// Door_*, Light_*, Cannon_*, Turnstile_Rotor. Unity's automatic LOD group leaves those shared
/// children outside every LOD (always drawn, doubled over LOD2, never culled). This puts them in
/// LOD0 and LOD1 and leaves them out of LOD2, where the export already merges them, closed.
/// Runs after NewCityAssetPostprocessor, so these screen sizes win for these two folders.
/// Contract: Docs/Recovery/New_City/WP5_Vehicles_Props.md.
/// </summary>
sealed class NewCityVehiclePropLods : AssetPostprocessor
{
    const string VehiclesRoot = "Assets/NewCity/Art/Models/Vehicles/";
    const string PropsRoot = "Assets/NewCity/Art/Models/Props/";

    // Spec sizes for vehicles. Police vehicles keep LOD1 (live doors and lights) down to 0.05,
    // so the police code can open doors and flash lights at the 60 m game camera.
    static readonly float[] VehicleSizes = { 0.35f, 0.12f, 0.03f };
    static readonly float[] PoliceVehicleSizes = { 0.35f, 0.05f, 0.015f };
    // Props have LOD0 and LOD1, then cull. 0.015 keeps a 0.75 m cone visible at 60 m.
    static readonly float[] PropSizes = { 0.12f, 0.015f };

    static readonly Regex LodName = new Regex(@"_LOD(\d)$");

    public override uint GetVersion() => 1;
    public override int GetPostprocessOrder() => 100;

    void OnPostprocessModel(GameObject root)
    {
        string path = assetPath.Replace('\\', '/');
        bool vehicle = path.StartsWith(VehiclesRoot);
        if (!vehicle && !path.StartsWith(PropsRoot)) return;

        Transform holder = FindLodHolder(root.transform);
        if (holder == null) return;

        var levels = new[] { new List<Renderer>(), new List<Renderer>(), new List<Renderer>() };
        var shared = new List<Renderer>();
        int count = 0;
        foreach (Transform child in holder)
        {
            var renderers = child.GetComponentsInChildren<Renderer>(true);
            var match = LodName.Match(child.name);
            if (!match.Success)
            {
                shared.AddRange(renderers);
                continue;
            }
            int index = match.Groups[1].Value[0] - '0';
            if (index >= levels.Length) continue;
            levels[index].AddRange(renderers);
            count = Mathf.Max(count, index + 1);
        }
        if (count == 0) return;

        float[] sizes = !vehicle ? PropSizes
            : System.IO.Path.GetFileName(path).StartsWith("Police") ? PoliceVehicleSizes : VehicleSizes;
        var lods = new List<LOD>();
        for (int i = 0; i < count && i < sizes.Length; i++)
        {
            var list = new List<Renderer>(levels[i]);
            if (i < 2) list.AddRange(shared);
            lods.Add(new LOD(sizes[i], list.ToArray()));
        }

        var group = holder.GetComponent<LODGroup>();
        if (group == null) group = holder.gameObject.AddComponent<LODGroup>();
        group.fadeMode = LODFadeMode.None;
        group.SetLODs(lods.ToArray());
        group.RecalculateBounds();
    }

    static Transform FindLodHolder(Transform t)
    {
        foreach (Transform child in t)
            if (LodName.IsMatch(child.name)) return t;
        foreach (Transform child in t)
        {
            var found = FindLodHolder(child);
            if (found != null) return found;
        }
        return null;
    }
}
