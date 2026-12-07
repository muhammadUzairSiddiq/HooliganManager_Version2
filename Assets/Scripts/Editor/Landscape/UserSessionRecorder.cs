#if UNITY_EDITOR
using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Hands-on review session: Play mode from the real MainMenu on a brand-new isolated save
/// (first-time player), recorded to MP4. Bridge: user-session:start[:name], user-session:stop,
/// user-session:caption:&lt;text&gt;, user-session:pause, user-session:resume.
/// The real campaign save and install marker are restored when Play mode ends.
/// </summary>
[InitializeOnLoad]
public static class UserSessionRecorder
{
    const string Key = "HM.UserSession";
    const string Save = "Artifacts/Recovery/UserSession/first-time-save.json";
    const string Status = "Artifacts/Recovery/UserSession/session-status.txt";

    static UserSessionRecorder()
    {
        if (SessionState.GetBool(Key, false)) SaveDataInLocal.EditorSaveOverride = Path.GetFullPath(Save);
        EditorApplication.playModeStateChanged += Changed;
    }

    public static void Start(string name)
    {
        if (EditorApplication.isPlaying) throw new InvalidOperationException("Stop Play mode before starting a user session.");
        Directory.CreateDirectory(Path.GetDirectoryName(Save));
        SessionState.SetString(Key + ".old", SaveDataInLocal.EditorSaveOverride ?? "");
        SessionState.SetInt(Key + ".marker", PlayerPrefs.GetInt(GameCacheBootstrap.InstallMarkerKey, -1));
        SessionState.SetString(Key + ".video", "Artifacts/Recovery/UserSession/" + (string.IsNullOrWhiteSpace(name) ? "first-time-user" : name) + ".mp4");
        PlayerPrefs.SetInt(GameCacheBootstrap.InstallMarkerKey, 1);
        SaveDataInLocal.EditorSaveOverride = Path.GetFullPath(Save);
        if (File.Exists(Save)) File.Delete(Save); // a true first launch: no campaign yet
        SessionState.SetBool(Key, true);
        var active = EditorSceneManager.GetActiveScene();
        if (active.path != "Assets/Scenes/MainMenu.unity")
        {
            if (active.isDirty) throw new InvalidOperationException("Active scene has unsaved changes; not switching to MainMenu.");
            EditorSceneManager.OpenScene("Assets/Scenes/MainMenu.unity");
        }
        LandscapeSceneBuilder.SetGameViewSize("1920x1080");
        File.WriteAllText(Status, "STARTING " + DateTime.UtcNow.ToString("O"));
        EditorApplication.isPlaying = true;
    }

    public static void Command(string command)
    {
        var rec = GameplayVideoRecorder.Active;
        if (command == "user-session:stop") { EditorApplication.isPlaying = false; return; }
        if (command.StartsWith("user-session:caption:")) { GameplayVideoRecorder.Caption = command.Substring(21).Trim(); return; }
        if (command == "user-session:caption-clear") { GameplayVideoRecorder.Caption = null; return; }
        if (command == "user-session:pause" && rec) rec.Paused = true;
        if (command == "user-session:resume" && rec) rec.Paused = false;
        WriteStatus("COMMAND " + command);
    }

    static void Changed(PlayModeStateChange state)
    {
        if (!SessionState.GetBool(Key, false)) return;
        if (state == PlayModeStateChange.EnteredPlayMode)
        {
            GameplayVideoRecorder.Begin(SessionState.GetString(Key + ".video", "Artifacts/Recovery/UserSession/first-time-user.mp4"));
            WriteStatus("RECORDING");
        }
        if (state == PlayModeStateChange.ExitingPlayMode && GameplayVideoRecorder.Active)
        {
            var rec = GameplayVideoRecorder.Active;
            string summary = $"STOPPED frames={rec.Frames} seconds={rec.Frames / 30f:0.0} video={rec.OutputPath}";
            rec.Finish();
            File.WriteAllText(Status, summary + " " + DateTime.UtcNow.ToString("O"));
        }
        if (state == PlayModeStateChange.EnteredEditMode)
        {
            SessionState.SetBool(Key, false);
            SaveDataInLocal.EditorSaveOverride = SessionState.GetString(Key + ".old", "");
            int marker = SessionState.GetInt(Key + ".marker", -1);
            if (marker < 0) PlayerPrefs.DeleteKey(GameCacheBootstrap.InstallMarkerKey); else PlayerPrefs.SetInt(GameCacheBootstrap.InstallMarkerKey, marker);
        }
    }

    static void WriteStatus(string line)
    {
        var rec = GameplayVideoRecorder.Active;
        File.WriteAllText(Status, line + (rec ? $" frames={rec.Frames} paused={rec.Paused}" : "") + " " + DateTime.UtcNow.ToString("O"));
    }
}
#endif
