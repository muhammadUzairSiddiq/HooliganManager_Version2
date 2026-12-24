using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace HooliganManager.NewCity.EditorTools
{
    /// <summary>
    /// 24 Dec: builds the light Gameplay scene of the new city = a copy of Assets/Scenes/Gameplay.unity without the old-city roots, which
    /// were loaded (about 52,000 objects) and switched off again at every match start. The original stays untouched for the old city.
    /// Never edit the copy by hand: edit Gameplay.unity, then run bridge "gameplay-lite:build" (or the menu item). A stale copy warns on
    /// Play and stops a player build.
    /// </summary>
    [InitializeOnLoad]
    public sealed class GameplayLiteBuilder : IPreprocessBuildWithReport
    {
        const string Source = "Assets/Scenes/Gameplay.unity", Lite = NewCityHooliganEntry.LitePath;
        public int callbackOrder => 0;

        static GameplayLiteBuilder()
        {
            EditorApplication.playModeStateChanged += s => { if (s == PlayModeStateChange.ExitingEditMode && Stale()) Debug.LogWarning("[GameplayLite] " + StaleText); };
        }
        const string StaleText = "Gameplay.unity changed after its new-city copy was built. Run Hooligan > New City > Build light Gameplay scene.";
        public void OnPreprocessBuild(BuildReport report) { if (Stale()) throw new BuildFailedException(StaleText); }

        static string Hash() { using (var md5 = MD5.Create()) using (var f = File.OpenRead(Source)) return BitConverter.ToString(md5.ComputeHash(f)).Replace("-", ""); }
        static bool Stale() { var i = File.Exists(Lite) ? AssetImporter.GetAtPath(Lite) : null; return i && i.userData != Hash(); }

        [MenuItem("Hooligan/New City/Build light Gameplay scene")]
        public static void Build()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Stop Play mode first.");
            for (int i = 0; i < UnityEngine.SceneManagement.SceneManager.sceneCount; i++)
                if (UnityEngine.SceneManagement.SceneManager.GetSceneAt(i).path is var p && (p == Source || p == Lite)) throw new InvalidOperationException("Close " + p + " first.");
            if (File.Exists(Lite)) File.Copy(Source, Lite, true); else if (!AssetDatabase.CopyAsset(Source, Lite)) throw new IOException("Copy failed: " + Lite);   // an existing copy keeps its guid
            AssetDatabase.ImportAsset(Lite, ImportAssetOptions.ForceSynchronousImport);
            var scene = EditorSceneManager.OpenScene(Lite, OpenSceneMode.Additive); int removed = 0;
            try
            {
                foreach (var root in scene.GetRootGameObjects().Where(g => NewCityHooligan.OldCityRoots.Contains(g.name)))
                { removed += root.GetComponentsInChildren<Transform>(true).Length; UnityEngine.Object.DestroyImmediate(root); }
                if (!EditorSceneManager.SaveScene(scene)) throw new IOException("Save failed: " + Lite);
            }
            finally { EditorSceneManager.CloseScene(scene, true); }
            var importer = AssetImporter.GetAtPath(Lite); importer.userData = Hash(); importer.SaveAndReimport();
            var list = EditorBuildSettings.scenes.ToList();   // after the original: a load by the name "Gameplay" still finds the original
            if (!list.Exists(s => s.path == Lite)) { list.Add(new EditorBuildSettingsScene(Lite, true)); EditorBuildSettings.scenes = list.ToArray(); }
            AssetDatabase.SaveAssets();   // write the build list to disk now
            Debug.Log($"[GameplayLite] {removed} old-city objects left out, {new FileInfo(Lite).Length / 1024} KB (original {new FileInfo(Source).Length / 1024} KB)");
        }
    }
}
