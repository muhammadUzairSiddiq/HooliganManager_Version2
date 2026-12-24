using System;
using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace HooliganManager.NewCity
{
    /// <summary>
    /// Loads exactly one area scene additively next to NewCity_Persistent (design section 2: only
    /// one area is loaded at a time). Fades to black, unloads the previous area, frees unused assets,
    /// loads the next, makes it the active scene, configures camera bounds and lighting, then fades in.
    /// Requests made while a load runs are queued (last request wins).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class AreaLoader : MonoBehaviour
    {
        [SerializeField] ScreenFader fader;
        [SerializeField] CityCameraRig cameraRig;
        [SerializeField] CityLightingManager lighting;
        [SerializeField] float fadeSeconds = .35f;

        public static AreaLoader Instance { get; private set; }
        public CityAreaId CurrentId { get; private set; }
        public CityArea CurrentArea { get; private set; }
        public bool IsLoading { get; private set; }
        public float LastLoadSeconds { get; private set; }
        public string LastError { get; private set; }
        public int LoadsCompleted { get; private set; }

        /// <summary>23 Dec seamless city: the camera crossed into another streamed area (no load happened).</summary>
        public event Action<CityArea> AreaChanged;
        internal void StreamSetCurrent(CityArea area)
        {
            if (!area || area == CurrentArea) return;
            CurrentArea = area; CurrentId = area.Id; AreaChanged?.Invoke(area);
        }

        /// <summary>Fade-out begins for this area.</summary>
        public event Action<CityAreaId> AreaLoading;
        /// <summary>The previous area scene finished unloading.</summary>
        public event Action<CityAreaId> AreaUnloaded;
        /// <summary>The area is loaded, active and configured; the screen is still black (spawn here).</summary>
        public event Action<CityArea> AreaReady;
        /// <summary>Fade-in finished; the player can see and control the area.</summary>
        public event Action<CityArea> AreaShown;

        CityAreaId queued;

        public void Configure(ScreenFader screenFader, CityCameraRig rig, CityLightingManager lights)
        { fader = screenFader; cameraRig = rig; lighting = lights; }

        void Awake() { Instance = this; }
        void OnDestroy() { if (Instance == this) Instance = null; }

        /// <summary>Number of area scenes loaded right now (must be 0 or 1).</summary>
        public static int LoadedAreaSceneCount()
        {
            int n = 0;
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                var s = SceneManager.GetSceneAt(i);
                if (s.isLoaded && CityAreaCatalog.IsAreaScene(s.name)) n++;
            }
            return n;
        }

        public void Load(CityAreaId id)
        {
            if (id == CityAreaId.None) return;
            if (IsLoading) { queued = id; return; }
            StartCoroutine(LoadRoutine(id));
        }

        IEnumerator LoadRoutine(CityAreaId id)
        {
            IsLoading = true; LastError = null;
            float started = Time.realtimeSinceStartup;
            var entry = CityAreaCatalog.Get(id);
            AreaLoading?.Invoke(id);
            if (cameraRig) cameraRig.InputEnabled = false;
            if (fader) yield return fader.Fade(1, fadeSeconds);

            // Unload every loaded area scene (normally just the previous one).
            var persistent = gameObject.scene;
            if (persistent.IsValid()) SceneManager.SetActiveScene(persistent);
            for (int i = SceneManager.sceneCount - 1; i >= 0; i--)
            {
                var s = SceneManager.GetSceneAt(i);
                if (!s.isLoaded || !(CityAreaCatalog.IsAreaScene(s.name) || CityAreaCatalog.IsCompanion(s.name))) continue;
                CityAreaCatalog.TryParse(s.name, out var previousId);
                var unload = SceneManager.UnloadSceneAsync(s);
                while (unload != null && !unload.isDone) yield return null;
                if (previousId != CityAreaId.None) AreaUnloaded?.Invoke(previousId);
            }
            CurrentArea = null; CurrentId = CityAreaId.None;
            yield return Resources.UnloadUnusedAssets();

            var load = StartSceneLoad(entry);
            if (load == null)
            {
                LastError = "Scene " + entry.ScenePath + " could not be loaded (not in Build Settings?)";
                Debug.LogError("[AreaLoader] " + LastError, this);
                IsLoading = false;
                if (fader) yield return fader.Fade(0, fadeSeconds);
                yield break;
            }
            while (!load.isDone) yield return null;
            var visualLoad = CityAreaCatalog.LoadVisual(entry);   // 23 Dec: companion scene (combined meshes, ring); the screen is black here
            while (visualLoad != null && !visualLoad.isDone) yield return null;

            var scene = SceneManager.GetSceneByName(entry.Scene);
            if (scene.IsValid()) SceneManager.SetActiveScene(scene);
            CityArea area = null;
            if (scene.IsValid())
                foreach (var root in scene.GetRootGameObjects())
                    if (area = root.GetComponentInChildren<CityArea>(true)) break;
            if (!area)
            {
                LastError = "Scene " + entry.Scene + " has no CityArea root";
                Debug.LogError("[AreaLoader] " + LastError, this);
            }
            CurrentArea = area; CurrentId = id;

            if (!lighting) lighting = CityLightingManager.Instance;
            if (lighting)
            {
                // RenderSettings belong to the active scene, so re-apply after the switch.
                if (lighting.Current) lighting.Apply(lighting.Current);
                else lighting.Apply(CityLightingManager.Preferred);   // WP9b: Day (ref look) by default, Dusk if the player chose it
            }
            if (cameraRig && area)
            {
                cameraRig.SetBounds(area.CameraRect);
                cameraRig.SetViewBounds(area.ViewRect);   // 19 Dec: the frame never shows past the ground + backdrop ring
                cameraRig.ResetZoom();
                cameraRig.FocusOn(area.CameraStart, true);
            }
            LoadsCompleted++;
            AreaReady?.Invoke(area);
            var streamer = CityAreaStreamer.Instance; if (streamer) streamer.Adopt();   // 23 Dec: the streamer takes over from here

            yield return HooliganManager.UIKit.Wp15.Wp15LoadingScreen.FinishBar();   // 24 Dec: the bar reaches 100 % before the player gets the area
            if (fader) yield return fader.Fade(0, fadeSeconds);
            if (cameraRig) cameraRig.InputEnabled = true;
            IsLoading = false;
            LastLoadSeconds = Time.realtimeSinceStartup - started;
            AreaShown?.Invoke(area);

            if (queued != CityAreaId.None)
            {
                var next = queued; queued = CityAreaId.None;
                if (next != id) Load(next);
            }
        }

        static AsyncOperation StartSceneLoad(CityAreaCatalog.Entry entry)
        {
            if (SceneUtility.GetBuildIndexByScenePath(entry.ScenePath) >= 0)
                return SceneManager.LoadSceneAsync(entry.ScenePath, LoadSceneMode.Additive);
#if UNITY_EDITOR
            // Area scenes are added to Build Settings when the new city ships (WP9/WP14);
            // until then the editor loads them by path.
            if (System.IO.File.Exists(entry.ScenePath))
                return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(entry.ScenePath, new LoadSceneParameters(LoadSceneMode.Additive));
#endif
            return null;
        }
    }
}
