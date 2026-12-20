#if UNITY_EDITOR
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Builds Assets/Scenes/Shop.unity (uGUI, 1600x900 landscape scaler) with a ShopController and a back button to MainMenu,
/// creates the default DailyRewards / IapCatalog assets under Resources/Shop, and adds the scene to the build settings.
/// Menu: Hooligan/Frontend/Build Shop Scene. Never touches saves.
/// </summary>
public static class ShopSceneBuilder
{
    const string ScenePath = "Assets/Scenes/Shop.unity";
    const string ResFolder = "Assets/Resources/Shop";

    [MenuItem("Hooligan/Frontend/Build Shop Scene")]
    public static void Build()
    {
        EnsureAssets();
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        var cam = new GameObject("Camera", typeof(Camera), typeof(AudioListener));
        var camera = cam.GetComponent<Camera>();
        camera.clearFlags = CameraClearFlags.SolidColor; camera.backgroundColor = LandscapeUI.Ink; camera.orthographic = true;

        var canvasGo = new GameObject("ShopCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        var canvas = canvasGo.GetComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        LandscapeUI.ConfigureLandscapeScaler(canvasGo.GetComponent<CanvasScaler>());

        var bg = LandscapeUI.Image("Background", canvasGo.transform, 0, 0, 1600, 900, null, LandscapeUI.Ink);
        LandscapeUI.Stretch(bg.rectTransform);

        canvasGo.AddComponent<ShopController>();

        // Back button sits last so it stays on top of the controller's runtime-built UI.
        var frame = HooliganManager.UIKit.ResponsiveLayout.FindOrCreateFrame(canvasGo.transform);   // WP14 req 7: SafeArea > Frame
        var back = LandscapeUI.Button("BackButton", frame, "< BACK", 70, 40, 100, 56, "dark");
        HooliganManager.UIKit.ResponsiveLayout.AnchorChild((RectTransform)back.transform, null, 0f);   // top-left corner on every aspect
        back.gameObject.AddComponent<ShopBackButton>().scene = "MainMenu";
        HooliganManager.UIKit.UiKitSkin.Button(back);   // WP14 step 4: kit secondary button, same name and hook
        back.gameObject.AddComponent<HooliganManager.UIKit.UiPressWobble>();
        back.transform.SetAsLastSibling();

        var es = new GameObject("EventSystem", typeof(EventSystem), typeof(UnityEngine.InputSystem.UI.InputSystemUIInputModule));

        Directory.CreateDirectory("Assets/Scenes");
        EditorSceneManager.SaveScene(scene, ScenePath);
        AddToBuildSettings();
        AssetDatabase.SaveAssets(); AssetDatabase.Refresh();
        Debug.Log("[ShopSceneBuilder] Built " + ScenePath);
    }

    static void EnsureAssets()
    {
        Directory.CreateDirectory(ResFolder);
        if (!AssetDatabase.LoadAssetAtPath<DailyRewardTable>(ResFolder + "/DailyRewards.asset"))
            AssetDatabase.CreateAsset(ScriptableObject.CreateInstance<DailyRewardTable>(), ResFolder + "/DailyRewards.asset");
        if (!AssetDatabase.LoadAssetAtPath<IapCatalog>(ResFolder + "/IapCatalog.asset"))
            AssetDatabase.CreateAsset(ScriptableObject.CreateInstance<IapCatalog>(), ResFolder + "/IapCatalog.asset");
    }

    static void AddToBuildSettings()
    {
        var scenes = EditorBuildSettings.scenes.ToList();
        if (scenes.Any(s => s.path == ScenePath)) return;
        scenes.Add(new EditorBuildSettingsScene(ScenePath, true));
        EditorBuildSettings.scenes = scenes.ToArray();
    }
}
#endif
