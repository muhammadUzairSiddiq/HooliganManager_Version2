#if UNITY_EDITOR
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using HooliganManager.NewCity;
using HooliganManager.NewCity.EditorTools;

/// <summary>
/// 25 Dec: the Station Cafe in A4 never got a building: a bare 18 x 18 x 4 m block stood on the forecourt, and the player is sent there. Bridge "cafe-dress" puts two rows of
/// the city's own shop modules over the same footprint (so the NavMesh and the collider stay right), merges them like the rest of the area and saves only the A4 visual scene.
/// Safe to run again: the old group is replaced. Report + two pictures: Artifacts/NewCity/cafe-dress.txt, Captures/CafeDress_*.png.
/// </summary>
public static class NewCityStationCafe
{
    const string Scene = "Assets/NewCity/Scenes/NewCity_A4_RailwayStationYard_Visual.unity", Art = "Assets/NewCity/Art/Models/Buildings/", Group = "Station Cafe building";
    const float X1 = -58.06f, X2 = -39.94f, Front = -198.06f, Back = -179.94f;   // the footprint, 6 cm wider so no wall lies in the same plane as the block

    public static void Run()
    {
        var sb = new StringBuilder("CAFE DRESS " + System.DateTime.Now.ToString("s") + "\n");
        var open = Enumerable.Range(0, UnityEngine.SceneManagement.SceneManager.sceneCount).Select(UnityEngine.SceneManagement.SceneManager.GetSceneAt).FirstOrDefault(x => x.path == Scene);
        bool mine = !open.IsValid(); var scene = mine ? EditorSceneManager.OpenScene(Scene, OpenSceneMode.Additive) : open;
        var top = scene.GetRootGameObjects().First(g => g.name == "A4 Visual").transform;
        var old = top.Find(Group); if (old) Object.DestroyImmediate(old.gameObject);
        var root = new GameObject(Group); UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(root, scene); root.transform.SetParent(top, true);   // the area root sits at z -180: keep the group at the world origin, the shop positions are world positions
        float w = (X2 - X1) / 3f; string[] shop = { "Shop_TwinDoor_W6", "Shop_Classic_W6", "Shop_Pentice_W6" };
        for (int side = 0; side < 2; side++) for (int i = 0; i < 3; i++)
            foreach (var name in new[] { shop[(i + side) % 3], "Upper_1F_W6_Brick" })
            {
                var model = AssetDatabase.LoadAssetAtPath<GameObject>(Art + name + ".fbx"); if (!model) { sb.AppendLine("missing " + name); continue; }
                var go = (GameObject)PrefabUtility.InstantiatePrefab(model, root.transform);
                go.transform.SetPositionAndRotation(side == 0 ? new Vector3(X1 + i * w, 0, Front) : new Vector3(X2 - i * w, 0, Back), Quaternion.Euler(0, side == 0 ? 180 : 0, 0));   // kit models face the other way than their doc (NewCityDressing.Place)
                go.transform.localScale = Vector3.one; var b = Bounds(go); if (i == 0) sb.AppendLine($"{name} side {side}: {b.min:F1} .. {b.max:F1}");
                float deep = side == 0 ? b.max.z - Front : Back - b.min.z; go.transform.localScale = new Vector3(w / 6f, 1f, (Back - Front) * .5f / deep);
                foreach (var t in go.GetComponentsInChildren<Transform>(true)) GameObjectUtility.SetStaticEditorFlags(t.gameObject, StaticEditorFlags.ReflectionProbeStatic | StaticEditorFlags.BatchingStatic);
            }
        sb.AppendLine($"whole building {Bounds(root).min:F1} .. {Bounds(root).max:F1}");
        sb.AppendLine(NewCityCombine.Run(root, "NewCity_A4_StationCafe"));
        foreach (Transform t in root.transform.Cast<Transform>().ToArray()) if (!t.name.StartsWith("Combined static")) Object.DestroyImmediate(t.gameObject);
        sb.AppendLine($"after merge: {root.GetComponentsInChildren<MeshRenderer>(true).Length} renderers, bounds {Bounds(root).min:F1} .. {Bounds(root).max:F1}");
        Shot("front", new Vector3(-20, 24, -222)); Shot("back", new Vector3(-78, 24, -158));
        EditorSceneManager.MarkSceneDirty(scene); sb.AppendLine("saved " + EditorSceneManager.SaveScene(scene)); if (mine) EditorSceneManager.CloseScene(scene, true);
        File.WriteAllText("Artifacts/NewCity/cafe-dress.txt", sb.ToString());
    }
    static Bounds Bounds(GameObject g) { var r = g.GetComponentsInChildren<MeshRenderer>(true); if (r.Length == 0) return new Bounds(); var b = r[0].bounds; foreach (var x in r) b.Encapsulate(x.bounds); return b; }
    static void Shot(string name, Vector3 from)
    {
        var go = new GameObject("cafe shot") { hideFlags = HideFlags.HideAndDontSave }; var cam = go.AddComponent<Camera>(); go.transform.position = from; go.transform.LookAt(new Vector3(-49, 3, -189)); cam.fieldOfView = 45; cam.farClipPlane = 400;
        var rt = new RenderTexture(1280, 720, 24); cam.targetTexture = rt; cam.Render(); RenderTexture.active = rt; var t = new Texture2D(1280, 720, TextureFormat.RGB24, false); t.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0); t.Apply();
        File.WriteAllBytes($"Artifacts/NewCity/Captures/CafeDress_{name}.png", t.EncodeToPNG()); RenderTexture.active = null; cam.targetTexture = null; Object.DestroyImmediate(rt); Object.DestroyImmediate(t); Object.DestroyImmediate(go);
    }
}
#endif
