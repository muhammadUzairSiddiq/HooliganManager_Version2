using UnityEngine;
using UnityEngine.SceneManagement;

namespace HooliganManager.NewCity
{
    /// <summary>
    /// WP13 T7: the player-facing way into Hooligan mode in the new city, with no edits to the title or mode-select
    /// scripts. When the build contains the marker asset Resources/NewCityHooliganEntry (a TextAsset) or the dev flag
    /// PlayerPrefs "NewCityHooligan" = 1, every normal load of the "Gameplay" scene that is NOT Police mode starts the
    /// new-city Hooligan mode (Home A1; an active Away trip starts at A4). Without the marker nothing changes: the old
    /// city runs as before. Saves and backend ids are untouched.
    /// </summary>
    public static class NewCityHooliganEntry
    {
        public static bool Enabled
        {
            get
            {
                try { if (PlayerPrefs.GetInt("NewCityHooligan", 0) == 1) return true; } catch { }
                return Resources.Load<TextAsset>("NewCityHooliganEntry") != null;
            }
        }

        /// <summary>24 Dec: Gameplay without the old-city roots (built by GameplayLiteBuilder). Same scene name, so every name check still holds.</summary>
        public const string LitePath = "Assets/NewCity/Scenes/Gameplay.unity";

        /// <summary>What to hand to LoadSceneAsync: the light copy when this load starts the new-city Hooligan mode (same rule as OnLoaded), else the name.</summary>
        public static string Resolve(string scene) =>
            scene == "Gameplay" && (NewCityHooligan.Active || !PoliceCityMode.Active && Enabled) && SceneUtility.GetBuildIndexByScenePath(LitePath) >= 0 ? LitePath : scene;

        /// <summary>The main-menu Hooligan choice: new-city Hooligan mode for this and later loads.</summary>
        public static void Request() { try { PlayerPrefs.SetInt("NewCityHooligan", 1); PlayerPrefs.Save(); } catch { } }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Hook()
        {
            SceneManager.sceneLoaded -= OnLoaded;
            SceneManager.sceneLoaded += OnLoaded;
        }

        static void OnLoaded(Scene scene, LoadSceneMode mode)
        {
            if (scene.name != "Gameplay" || mode != LoadSceneMode.Single) return;
            if (NewCityHooligan.Active) return;          // the editor/test path (Begin) already set it up
            if (PoliceCityMode.Active) return;           // Police mode keeps its own flow
            if (!Enabled) return;
            NewCityHooligan.BeginInScene(scene);
        }

#if UNITY_EDITOR
        const string MarkerPath = "Assets/Resources/NewCityHooliganEntry.txt";

        [UnityEditor.MenuItem("Hooligan/New City/Enable player entry (add marker)")]
        static void AddMarker()
        {
            if (!System.IO.Directory.Exists("Assets/Resources")) UnityEditor.AssetDatabase.CreateFolder("Assets", "Resources");
            System.IO.File.WriteAllText(MarkerPath, "1");
            UnityEditor.AssetDatabase.ImportAsset(MarkerPath);
        }

        [UnityEditor.MenuItem("Hooligan/New City/Disable player entry (remove marker)")]
        static void RemoveMarker() { UnityEditor.AssetDatabase.DeleteAsset(MarkerPath); }
#endif
    }
}
