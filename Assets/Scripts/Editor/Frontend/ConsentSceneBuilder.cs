#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HooliganManager.Frontend;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace HooliganManager.Frontend.EditorTools
{
    /// <summary>
    /// Builds Assets/Scenes/Gdpr.unity and Assets/Scenes/Splash.unity, creates Assets/Resources/Monetization/MonetizationConfig.asset
    /// (placeholders) and puts the flow first in the build order: Gdpr, Splash, Login, MainMenu, then the rest.
    /// Menu: Hooligan/Front-end/Build GDPR + Splash + MonetizationConfig. Call <see cref="BuildAll"/> from other builders.
    /// Idempotent. Never touches saves.
    /// </summary>
    public static class ConsentSceneBuilder
    {
        const string GdprPath = "Assets/Scenes/Gdpr.unity", SplashPath = "Assets/Scenes/Splash.unity";
        const string ConfigFolder = "Assets/Resources/Monetization", ConfigPath = ConfigFolder + "/MonetizationConfig.asset";

        [MenuItem("Hooligan/Front-end/Build GDPR + Splash + MonetizationConfig")]
        public static void BuildAll()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) { Debug.LogError("[Consent] Stop Play mode first."); return; }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EnsureConfig();
            BuildGdpr();
            BuildSplash();
            SetBuildOrder();
            AssetDatabase.SaveAssets();
            Debug.Log("[Consent] GDPR + Splash scenes built, MonetizationConfig ensured, build order set.");
        }

        public static void EnsureConfig()
        {
            if (AssetDatabase.LoadAssetAtPath<MonetizationConfig>(ConfigPath)) return;
            Directory.CreateDirectory(ConfigFolder);
            AssetDatabase.CreateAsset(ScriptableObject.CreateInstance<MonetizationConfig>(), ConfigPath);
        }

        static GameObject NewCanvas(out Canvas canvas)
        {
            var cam = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener)).GetComponent<Camera>();
            cam.tag = "MainCamera"; cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = LandscapeUI.Ink; cam.orthographic = true;
            var go = new GameObject("Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvas = go.GetComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            LandscapeUI.ConfigureLandscapeScaler(go.GetComponent<CanvasScaler>());
            var es = new GameObject("EventSystem", typeof(EventSystem));
            var input = System.Type.GetType("UnityEngine.InputSystem.UI.InputSystemUIInputModule, Unity.InputSystem");
            es.AddComponent(input ?? typeof(StandaloneInputModule));
            var bg = LandscapeUI.Image("Background", go.transform, 0, 0, 1600, 900, null, LandscapeUI.Ink);
            LandscapeUI.Stretch(bg.rectTransform);
            HooliganManager.UIKit.UiKitSkin.Vignette(go.transform, .8f);   // WP14 step 4: kit vignette on the Gdpr + Splash backdrop
            return go;
        }

        static void BuildGdpr()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            NewCanvas(out _);
            new GameObject("GdprScreenController").AddComponent<GdprScreenController>().nextScene = "Splash";
            Directory.CreateDirectory("Assets/Scenes");
            EditorSceneManager.SaveScene(scene, GdprPath);
        }

        static void BuildSplash()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            NewCanvas(out _);
            var host = new GameObject("SplashController").AddComponent<SplashController>();
            host.nextScene = "Login"; host.gdprScene = "Gdpr";   // logo is built at runtime when logoGroup is empty
            EditorSceneManager.SaveScene(scene, SplashPath);
        }

        static void SetBuildOrder()
        {
            string login = "Assets/Scenes/Login.unity", menu = "Assets/Scenes/MainMenu.unity";
            var first = new List<string> { GdprPath, SplashPath, login, menu };
            var list = first.Where(File.Exists).Select(p => new EditorBuildSettingsScene(p, true)).ToList();
            foreach (var s in EditorBuildSettings.scenes) if (!first.Contains(s.path)) list.Add(s);
            EditorBuildSettings.scenes = list.ToArray();
        }
    }
}
#endif
