#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>Creates the tunable assets of the WP16 economy (balance table, daily reward table) with the current defaults.</summary>
public static class EconomyBalanceMenu
{
    [MenuItem("Hooligan Manager/Economy/Create Balance Table")]
    public static void CreateBalanceTable()
    {
        const string path = "Assets/Resources/Economy/EconomyBalance.asset";
        Directory.CreateDirectory("Assets/Resources/Economy");
        if (AssetDatabase.LoadAssetAtPath<EconomyBalanceTable>(path)) { Debug.Log("[Economy] " + path + " already exists."); return; }
        var table = ScriptableObject.CreateInstance<EconomyBalanceTable>();
        table.version = EconomyBalanceTable.CurrentVersion;
        AssetDatabase.CreateAsset(table, path); AssetDatabase.SaveAssets();
        EconomyBalanceTable.ResetCache();
        Debug.Log("[Economy] Created " + path);
    }

    /// <summary>Resets Resources/Shop/DailyRewards.asset to the WP16 7-day track (the old asset keeps working in memory without this).</summary>
    [MenuItem("Hooligan Manager/Economy/Reset Daily Rewards To WP16")]
    public static void ResetDaily()
    {
        const string path = "Assets/Resources/Shop/DailyRewards.asset";
        var table = AssetDatabase.LoadAssetAtPath<DailyRewardTable>(path);
        if (!table) { Debug.LogWarning("[Economy] no " + path); return; }
        table.days = DailyRewardTable.Defaults(); table.balanceVersion = DailyRewardTable.CurrentVersion;
        EditorUtility.SetDirty(table); AssetDatabase.SaveAssets();
        Debug.Log("[Economy] Daily rewards reset to the WP16 track.");
    }
}
#endif
