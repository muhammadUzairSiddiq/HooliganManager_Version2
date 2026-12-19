using System.Collections.Generic;
using UnityEngine;

namespace HooliganManager.NewCity
{
    /// <summary>
    /// WP13 T12: player-build safe prefab lookup for the new-city Hooligan mode. A ScriptableObject kept at
    /// Resources/NewCityPrefabLibrary lists the WP6b characters ("char/Name"), WP12 world UI ("ui/Name") and kit models
    /// ("kit/Props/Name") by key. In the editor the library is rebuilt before every player build and from the menu
    /// "Hooligan/New City/Rebuild Prefab Library"; without the asset the editor falls back to the AssetDatabase.
    /// </summary>
    public class NewCityPrefabLibrary : ScriptableObject
    {
        [System.Serializable] public struct Entry { public string key; public GameObject prefab; }
        public List<Entry> entries = new List<Entry>();

        static Dictionary<string, GameObject> map;

        static void Load()
        {
            map = new Dictionary<string, GameObject>();
            var lib = Resources.Load<NewCityPrefabLibrary>("NewCityPrefabLibrary");
            if (lib) foreach (var e in lib.entries) if (!string.IsNullOrEmpty(e.key) && e.prefab) map[e.key] = e.prefab;
        }

        /// <summary>Prefab by library key. <paramref name="editorPath"/> is only used in the editor when the library lacks the key.</summary>
        public static GameObject Get(string key, string editorPath)
        {
            if (map == null || (map.Count == 0 && Application.isPlaying)) Load();
            if (map.TryGetValue(key, out var go) && go) return go;
#if UNITY_EDITOR
            return UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(editorPath);
#else
            return null;
#endif
        }

#if UNITY_EDITOR
        const string AssetPath = "Assets/Resources/NewCityPrefabLibrary.asset";

        [UnityEditor.MenuItem("Hooligan/New City/Rebuild Prefab Library")]
        public static void Rebuild()
        {
            if (!System.IO.Directory.Exists("Assets/Resources")) UnityEditor.AssetDatabase.CreateFolder("Assets", "Resources");
            var lib = UnityEditor.AssetDatabase.LoadAssetAtPath<NewCityPrefabLibrary>(AssetPath);
            if (!lib) { lib = CreateInstance<NewCityPrefabLibrary>(); UnityEditor.AssetDatabase.CreateAsset(lib, AssetPath); }
            lib.entries.Clear();
            Add(lib, "char/", "Assets/NewCity/Art/Prefabs/Characters", "*.prefab", false, IsNewCityCharacter);
            Add(lib, "ui/", "Assets/NewCity/UI/Prefabs/World", "*.prefab", false);
            Add(lib, "kit/", "Assets/NewCity/Art/Models", "*.fbx", true);
            UnityEditor.EditorUtility.SetDirty(lib);
            UnityEditor.AssetDatabase.SaveAssets();
            map = null;
            Debug.Log("[NewCityPrefabLibrary] " + lib.entries.Count + " entries");
        }

        /// <summary>19 Dec developer rule: only WP6b people in the new city; the horses are the animal exception (the dog has its own model). The old Fan_*, Police_Patrol*, Police_Riot, Police_Mounted and Steward prefabs are never listed.</summary>
        static bool IsNewCityCharacter(string name) => name.StartsWith("WP6b_") || name == "Police_Horse" || name == "Police_Horse_Mounted";

        static void Add(NewCityPrefabLibrary lib, string prefix, string folder, string pattern, bool keepSubfolders, System.Func<string, bool> keep = null)
        {
            if (!System.IO.Directory.Exists(folder)) return;
            foreach (var file in System.IO.Directory.GetFiles(folder, pattern, System.IO.SearchOption.AllDirectories))
            {
                string path = file.Replace('\\', '/');
                var go = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (!go) continue;
                string rel = path.Substring(folder.Length + 1);
                rel = rel.Substring(0, rel.LastIndexOf('.'));
                if (!keepSubfolders) rel = System.IO.Path.GetFileName(rel);
                if (keep != null && !keep(rel)) continue;
                lib.entries.Add(new Entry { key = prefix + rel, prefab = go });
            }
        }

        sealed class BuildHook : UnityEditor.Build.IPreprocessBuildWithReport
        {
            public int callbackOrder => 0;
            public void OnPreprocessBuild(UnityEditor.Build.Reporting.BuildReport report) { Rebuild(); }
        }
#endif
    }
}
