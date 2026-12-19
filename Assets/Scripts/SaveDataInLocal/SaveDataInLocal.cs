using System;
using System.IO;
using UnityEngine;

// PlayerPrefs is the campaign authority. The legacy binary is retained but never silently restored.
public static class SaveDataInLocal
{
    public const string SaveKey = "HM.Campaign.v2";
    const string BackupKey = "HM.Campaign.v2.backup";
#if UNITY_EDITOR
    public static string EditorSaveOverride;
#endif
    [Serializable] class Envelope { public int version = 2; public PlayerData player; }
    public static void DataSave(PlayerData player)
    {
        if (player == null) return;
        if(PoliceCityMode.Active){PoliceCampaignStore.Save(player);return;}
        string json = JsonUtility.ToJson(new Envelope { player = player });
#if UNITY_EDITOR
        if (!string.IsNullOrEmpty(EditorSaveOverride))
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(EditorSaveOverride)));
            // isolated test save only: another process can hold the file briefly (Win32 IO 1224), so retry instead of throwing
            for (int attempt = 0; ; attempt++)
            {
                try { File.WriteAllText(EditorSaveOverride, json); return; }
                catch (IOException) when (attempt < 6) { System.Threading.Thread.Sleep(40); }
            }
        }
#endif
        var previous = PlayerPrefs.GetString(SaveKey, "");
        // Periodic saves (every 8-15 s in several systems) often carry no change: skip the identical
        // rewrite, and skip re-parsing the whole previous save when it is the one this session wrote.
        if (previous == json) { lastWrittenJson = json; return; }
        if (previous == lastWrittenJson || Decode(previous) != null) PlayerPrefs.SetString(BackupKey, previous);
        PlayerPrefs.SetString(SaveKey, json); PlayerPrefs.Save();
        lastWrittenJson = json;
    }
    static string lastWrittenJson;
    public static PlayerData DataLoad()
    {
#if UNITY_EDITOR
        if (!string.IsNullOrEmpty(EditorSaveOverride))
            return File.Exists(EditorSaveOverride) ? Decode(File.ReadAllText(EditorSaveOverride)) : null;
#endif
        return Decode(PlayerPrefs.GetString(SaveKey, "")) ?? Decode(PlayerPrefs.GetString(BackupKey, ""));
    }
    public static bool HasSavedCampaign()
    {
#if UNITY_EDITOR
        if (!string.IsNullOrEmpty(EditorSaveOverride))
            return File.Exists(EditorSaveOverride) && Decode(File.ReadAllText(EditorSaveOverride)) != null;
#endif
        return Decode(PlayerPrefs.GetString(SaveKey, "")) != null
            || Decode(PlayerPrefs.GetString(BackupKey, "")) != null;
    }
    static PlayerData Decode(string json)
    {
        if (string.IsNullOrEmpty(json)) return null;
        try
        {
            var save = JsonUtility.FromJson<Envelope>(json);
            return save != null && save.version == 2 && save.player?.RecruitedAgents != null ? save.player : null;
        }
        catch (ArgumentException) { return null; }
    }
}
