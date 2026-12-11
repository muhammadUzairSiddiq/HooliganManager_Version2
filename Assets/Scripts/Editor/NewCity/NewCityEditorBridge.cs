#if UNITY_EDITOR
using System;
using System.IO;
using HooliganManager.NewCity;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace HooliganManager.NewCity.EditorTools
{
    /// <summary>
    /// New-city editor bridge (same pattern as LandscapeEditorBridge): write one command into
    /// .utmp/newcity-command.txt; the result goes to Artifacts/NewCity/editor-status.txt.
    /// Commands: build | build:A1..A4 | checks | camera-match | camera-match:&lt;distance&gt; |
    /// editor-state | open-persistent | refresh.
    /// </summary>
    [InitializeOnLoad]
    public static class NewCityEditorBridge
    {
        public const string CommandPath = ".utmp/newcity-command.txt";
        public const string StatusPath = "Artifacts/NewCity/editor-status.txt";

        static NewCityEditorBridge() { EditorApplication.update += Tick; }

        static void Tick()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating || !File.Exists(CommandPath)) return;
            string command;
            try
            {
                command = File.ReadAllText(CommandPath).Trim();
                File.Delete(CommandPath);
            }
            catch (IOException) { return; }   // still being written; read it on a later tick
            Directory.CreateDirectory("Artifacts/NewCity");
            try
            {
                if (command == "build") NewCityBuilder.BuildAll();
                else if (command.StartsWith("build:"))
                {
                    if (!CityAreaCatalog.TryParse(command.Substring(6), out var id)) throw new ArgumentException("Unknown area " + command);
                    NewCityBuilder.BuildAll(id);
                }
                else if (command == "checks") NewCityChecks.Begin();
                else if (command == "camera-match") NewCityCameraMatch.Begin(null);
                else if (command.StartsWith("camera-match:")) NewCityCameraMatch.Begin(command.Substring(13));
                else if (command == "open-persistent")
                {
                    if (EditorApplication.isPlaying) throw new InvalidOperationException("Stop Play mode first.");
                    if (SceneManager.GetActiveScene().isDirty) throw new InvalidOperationException("Active scene has unsaved changes.");
                    EditorSceneManager.OpenScene(NewCityBuilder.PersistentPath, OpenSceneMode.Single);
                }
                else if (command == "refresh") AssetDatabase.Refresh();
                else if (command == "editor-state")
                {
                    var s = SceneManager.GetActiveScene();
                    File.WriteAllText(StatusPath, $"{DateTime.Now:s} Playing={EditorApplication.isPlaying}; Scene={s.path}; Dirty={s.isDirty}; Areas loaded={AreaLoader.LoadedAreaSceneCount()}; " +
                        $"PlayStart={(UnityEditor.SceneManagement.EditorSceneManager.playModeStartScene ? AssetDatabase.GetAssetPath(UnityEditor.SceneManagement.EditorSceneManager.playModeStartScene) : "none")}; " +
                        $"InputInPlayMode={UnityEngine.InputSystem.InputSystem.settings.editorInputBehaviorInPlayMode}; Pipeline={(QualitySettings.renderPipeline ? QualitySettings.renderPipeline.name : "default")}");
                    return;
                }
                else throw new ArgumentException("Unknown new-city command: " + command);
                File.WriteAllText(StatusPath, DateTime.Now.ToString("s") + " OK " + command);
            }
            catch (Exception e)
            {
                File.WriteAllText(StatusPath, DateTime.Now.ToString("s") + " FAILED " + command + "\n" + e);
                Debug.LogException(e);
            }
        }
    }
}
#endif
