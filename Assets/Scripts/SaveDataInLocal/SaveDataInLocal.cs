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
            // isolated test save only. Win32 IO 1224 = another process has the file memory-mapped, and a mapped file cannot be
            // truncated (File.WriteAllText truncates). So overwrite in place and pad any old tail with spaces (valid JSON whitespace).
            try { File.WriteAllText(EditorSaveOverride, json); return; }
            catch (IOException)
            {
                var bytes = System.Text.Encoding.UTF8.GetBytes(json);
                using (var fs = new FileStream(EditorSaveOverride, FileMode.OpenOrCreate, FileAccess.Write, FileShare.ReadWrite | FileShare.Delete))
                {
                    long old = fs.Length;
                    fs.Write(bytes, 0, bytes.Length);
                    if (old > bytes.Length) { var pad = new byte[old - bytes.Length]; for (int i = 0; i < pad.Length; i++) pad[i] = (byte)' '; fs.Write(pad, 0, pad.Length); }
                }
                return;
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
    /// <summary>The firm campaign save as stored (for the cloud copy). Empty when none.</summary>
    public static string RawJson()
    {
#if UNITY_EDITOR
        if (!string.IsNullOrEmpty(EditorSaveOverride)) return File.Exists(EditorSaveOverride) ? File.ReadAllText(EditorSaveOverride).TrimEnd() : "";
#endif
        return PlayerPrefs.GetString(SaveKey, "");
    }
    /// <summary>Install a campaign save from the cloud. Refused unless it decodes as a valid campaign; the previous save is kept as backup.</summary>
    public static bool RestoreRaw(string json)
    {
        if (Decode(json) == null) return false;
#if UNITY_EDITOR
        if (!string.IsNullOrEmpty(EditorSaveOverride)) { File.WriteAllText(EditorSaveOverride, json); return true; }
#endif
        var previous = PlayerPrefs.GetString(SaveKey, "");
        if (!string.IsNullOrEmpty(previous)) PlayerPrefs.SetString(BackupKey, previous);
        PlayerPrefs.SetString(SaveKey, json); PlayerPrefs.Save(); lastWrittenJson = json;
        return true;
    }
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
