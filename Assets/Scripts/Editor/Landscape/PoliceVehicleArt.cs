#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Owner request 05 Dec 2026: Matchday police vehicles must be a proper police car, not the small
/// transporter van. Publishes the city-style ithappy police car as a Resources prefab variant that
/// PolicePatrolVehicle.CreatePatrolModel prefers. Bridge command: police-car-variant.
/// </summary>
public static class PoliceVehicleArt
{
    const string Source = "Assets/ithappy/Megacity/Traffic/Prefabs/Cars/Police Car New.prefab";
    const string Target = "Assets/Resources/Vehicles/PoliceCar.prefab";

    [MenuItem("Hooligan/Recovery/Publish Matchday police car")]
    public static void Publish()
    {
        var source = AssetDatabase.LoadAssetAtPath<GameObject>(Source);
        if (!source) throw new FileNotFoundException(Source);
        Directory.CreateDirectory("Assets/Resources/Vehicles");
        var instance = (GameObject)PrefabUtility.InstantiatePrefab(source);
        try
        {
            instance.name = "PoliceCar";
            PrefabUtility.SaveAsPrefabAsset(instance, Target);
        }
        finally { Object.DestroyImmediate(instance); }
        AssetDatabase.SaveAssets();
        var saved = AssetDatabase.LoadAssetAtPath<GameObject>(Target);
        var renderers = saved.GetComponentsInChildren<Renderer>(true);
        var bounds = renderers.Length > 0 ? renderers[0].bounds : new Bounds();
        foreach (var r in renderers) bounds.Encapsulate(r.bounds);
        File.WriteAllText("Artifacts/Recovery/police-car-variant.txt",
            $"{Target} from {Source}: renderers={renderers.Length} bounds size={bounds.size} UTC {System.DateTime.UtcNow:o}");
    }
}
#endif
