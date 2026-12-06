#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// One police car throughout the game: removes the legacy VW transporter van instances from the build scenes
/// and points PoliceManager.policeCarPrefab (the fallback every police spawn path passes) at the shared city
/// police car prefab, so the VW model is no longer referenced by any build scene and does not ship in the APK.
/// The VW asset files themselves are left in the project. Report: Artifacts/Recovery/retire-legacy-police-van.txt.
/// </summary>
public static class RetireLegacyPoliceVan
{
    const string LegacyPrefab = "Assets/Models/police-car-belgian-vw-transporter/VW_transporter_Model.prefab";
    const string SharedPrefab = "Assets/Resources/Vehicles/PoliceCar.prefab";
    const string Report = "Artifacts/Recovery/retire-legacy-police-van.txt";

    public static void Run()
    {
        var lines = new List<string>();
        if (EditorApplication.isPlayingOrWillChangePlaymode) { File.WriteAllText(Report, "ERROR run from edit mode"); return; }
        var legacy = AssetDatabase.LoadAssetAtPath<GameObject>(LegacyPrefab);
        var shared = AssetDatabase.LoadAssetAtPath<GameObject>(SharedPrefab);
        if (!legacy || !shared) { File.WriteAllText(Report, $"ERROR legacy={(bool)legacy} shared={(bool)shared}"); return; }
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) { File.WriteAllText(Report, "ERROR open scene has unsaved changes"); return; }
        string returnTo = EditorSceneManager.GetActiveScene().path;
        foreach (var path in EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path))
        {
            var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
            int removed = 0, repointed = 0;
            var roots = new HashSet<GameObject>();
            foreach (var go in scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Transform>(true)).Select(t => t.gameObject))
            {
                if (!PrefabUtility.IsAnyPrefabInstanceRoot(go)) continue;
                if (PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(go) == LegacyPrefab) roots.Add(go);
            }
            foreach (var root in roots) { lines.Add($"{path}: removed {HierarchyPath(root.transform)} (active={root.activeSelf})"); Object.DestroyImmediate(root); removed++; }
            foreach (var manager in Object.FindObjectsByType<PoliceManager>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (manager.policeCarPrefab != legacy) continue;
                Undo.RecordObject(manager, "Shared police car");
                manager.policeCarPrefab = shared; EditorUtility.SetDirty(manager); repointed++;
                lines.Add($"{path}: {HierarchyPath(manager.transform)}.policeCarPrefab -> {SharedPrefab}");
            }
            if (removed + repointed > 0) { EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene); }
            lines.Add($"{path}: removed={removed} repointed={repointed}");
        }
        if (!string.IsNullOrEmpty(returnTo)) EditorSceneManager.OpenScene(returnTo, OpenSceneMode.Single);
        var stillReferenced = EditorBuildSettings.scenes.Where(s => s.enabled)
            .Where(s => AssetDatabase.GetDependencies(s.path, true).Contains(LegacyPrefab)).Select(s => s.path).ToList();
        lines.Add((stillReferenced.Count == 0 ? "PASS " : "FAIL ") + "No build scene depends on the VW van prefab" +
                  (stillReferenced.Count == 0 ? "" : ": " + string.Join(", ", stillReferenced)));
        lines.Add("UTC " + System.DateTime.UtcNow.ToString("O"));
        File.WriteAllLines(Report, lines);
    }

    static string HierarchyPath(Transform t) { var parts = new List<string>(); for (; t; t = t.parent) parts.Insert(0, t.name); return string.Join("/", parts); }
}
#endif
