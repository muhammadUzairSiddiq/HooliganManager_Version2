using System;
using System.Collections;
using UnityEngine;

namespace HooliganManager.Frontend
{
    /// <summary>
    /// Cloud copy of the firm campaign save in PlayFab UserData (keys hm_save + hm_stamp), over REST.
    /// Rules (never lose progress): on login a cloud save is restored ONLY when this device has no campaign yet (reinstall / new phone);
    /// if both exist the local one stays and <see cref="CloudNewer"/> tells the UI a newer cloud copy exists (UseCloud() applies it on request).
    /// Uploads: at most every 90 s while the save changed, always on pause/quit and after a purchase. The save already carries the
    /// purchase receipt markers, so restoring it can never re-grant a bought pack. Offline or without a title id everything is a no-op.
    /// The Police career save (separate store) is not synced yet.
    /// </summary>
    public static class CloudSaveService
    {
        const string StampKey = "HM.Cloud.Stamp", HashKey = "HM.Cloud.Hash";
        const int MaxSaveBytes = 250_000;                    // PlayFab: ~300 KB of UserData per player
        public static string Status { get; private set; } = "Cloud save idle.";
        public static bool CloudNewer { get; private set; }
        static string cloudJson, cloudStamp;
        static float lastPushAt = -999f; static bool pushing;
        public static event Action<string> StatusChanged;
        static void Say(string s) { Status = s; StatusChanged?.Invoke(s); }

        static bool Usable => PlayFabAuthService.Online && PlayFabRest.HasSession && PlayFabConfig.EffectiveTitleId.Length > 0;

        // ── pull (after login) ──
        public static void PullOnLogin(Action done)
        {
            if (!Usable) { done?.Invoke(); return; }
            Say("Checking cloud save...");
            PlayFabRest.Post(PlayFabConfig.EffectiveTitleId, "GetUserData", "{\"Keys\":[\"hm_save\",\"hm_stamp\"]}", 8, (ok, body) =>
            {
                try
                {
                    if (!ok) { Say("Cloud save unavailable (" + body + "). Playing with the local save."); return; }
                    var r = JsonUtility.FromJson<PlayFabRest.UserDataResponse>(body);
                    var map = r?.data?.Data;
                    if (map?.hm_save == null || string.IsNullOrEmpty(map.hm_save.Value)) { Say("No cloud save yet."); return; }
                    cloudJson = map.hm_save.Value; cloudStamp = map.hm_stamp?.Value ?? "0";
                    if (!SaveDataInLocal.HasSavedCampaign())
                    {
                        if (SaveDataInLocal.RestoreRaw(cloudJson)) { PlayerPrefs.SetString(StampKey, cloudStamp); PlayerPrefs.SetString(HashKey, Hash(cloudJson)); PlayerPrefs.Save(); Say("Campaign restored from the cloud."); GameData.instance?.LoadData(); }
                        else Say("Cloud save could not be read. Playing with a fresh start.");
                        return;
                    }
                    long local = long.TryParse(PlayerPrefs.GetString(StampKey, "0"), out var l) ? l : 0, cloud = long.TryParse(cloudStamp, out var c) ? c : 0;
                    CloudNewer = cloud > local && Hash(cloudJson) != Hash(SaveDataInLocal.RawJson());
                    Say(CloudNewer ? "A newer cloud save exists. Your local save was kept." : "Cloud save is in sync.");
                }
                finally { done?.Invoke(); }
            });
        }

        /// <summary>Settings button: replace the local campaign with the newer cloud copy (the caller confirms with the player first).</summary>
        public static bool UseCloud()
        {
            if (!CloudNewer || string.IsNullOrEmpty(cloudJson) || !SaveDataInLocal.RestoreRaw(cloudJson)) return false;
            PlayerPrefs.SetString(StampKey, cloudStamp ?? "0"); PlayerPrefs.SetString(HashKey, Hash(cloudJson)); PlayerPrefs.Save();
            CloudNewer = false; Say("Cloud save applied."); GameData.instance?.LoadData(); return true;
        }

        // ── push ──
        public static void Push(bool force, Action<bool> done = null)
        {
            if (!Usable || pushing) { done?.Invoke(false); return; }
            if (!force && Time.realtimeSinceStartup - lastPushAt < 90f) { done?.Invoke(false); return; }
            string json = SaveDataInLocal.RawJson();
            if (string.IsNullOrEmpty(json)) { done?.Invoke(false); return; }
            if (json.Length > MaxSaveBytes) { Say("Save too large for the cloud copy."); done?.Invoke(false); return; }
            string hash = Hash(json);
            if (hash == PlayerPrefs.GetString(HashKey, "")) { done?.Invoke(true); return; }   // nothing changed
            pushing = true; lastPushAt = Time.realtimeSinceStartup;
            string stamp = DateTimeOffset.UtcNow.ToUnixTimeSeconds().ToString();
            string body = "{\"Data\":{\"hm_save\":\"" + PlayFabRest.Esc(json) + "\",\"hm_stamp\":\"" + stamp + "\"},\"Permission\":\"Private\"}";
            PlayFabRest.Post(PlayFabConfig.EffectiveTitleId, "UpdateUserData", body, 10, (ok, msg) =>
            {
                pushing = false;
                if (ok) { PlayerPrefs.SetString(StampKey, stamp); PlayerPrefs.SetString(HashKey, hash); PlayerPrefs.Save(); CloudNewer = false; Say("Cloud save updated."); }
                else Say("Cloud save failed (" + msg + "). Will retry.");
                done?.Invoke(ok);
            });
        }

        static string Hash(string s) { unchecked { int h = 17; foreach (char c in s ?? "") h = h * 31 + c; return h.ToString("x") + ":" + (s?.Length ?? 0); } }

        // ── automatic uploads ──
        sealed class Sync : MonoBehaviour
        {
            IEnumerator Start() { var wait = new WaitForSecondsRealtime(30f); while (true) { yield return wait; Push(false); } }
            void OnApplicationPause(bool paused) { if (paused) Push(true); }
            void OnApplicationQuit() { Push(true); }
        }
        static bool started;
        public static void StartAutoSync()
        {
            if (started) return; started = true;
            var go = new GameObject("Cloud Save Sync"); UnityEngine.Object.DontDestroyOnLoad(go); go.AddComponent<Sync>();
            IapService.Delivered += p => Push(true);
        }
    }
}
