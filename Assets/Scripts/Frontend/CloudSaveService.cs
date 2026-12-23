using System;
using System.Collections;
using UnityEngine;

namespace HooliganManager.Frontend
{
    /// <summary>
    /// Cloud copy of the two campaign saves in PlayFab UserData, over REST: the firm campaign (hm_save/hm_stamp) and the Police career
    /// (hm_police/hm_police_stamp). Rules (never lose progress): on login a cloud save is restored ONLY when this device has no such save yet
    /// (reinstall / new phone); if both exist the local one stays, <see cref="NewerFound"/> fires and the UI asks "Use cloud / Keep local"
    /// (UseCloud applies it on request). Uploads: at most every 90 s while a save changed, always on pause/quit and after a purchase.
    /// The saves already carry the purchase receipt markers, so restoring one can never re-grant a bought pack.
    /// Offline or without a title id everything is a no-op.
    /// </summary>
    public static class CloudSaveService
    {
        public enum Kind { Firm, Police }

        sealed class Slot
        {
            public string label, dataKey, stampKey, prefStamp, prefHash;
            public Func<bool> hasLocal; public Func<string> raw; public Func<string, bool> restore; public Action reload;
            public string cloudJson, cloudStamp; public bool newer;
        }

        static readonly Slot Firm = new Slot
        {
            label = "firm campaign", dataKey = "hm_save", stampKey = "hm_stamp", prefStamp = "HM.Cloud.Stamp", prefHash = "HM.Cloud.Hash",
            hasLocal = SaveDataInLocal.HasSavedCampaign, raw = SaveDataInLocal.RawJson, restore = SaveDataInLocal.RestoreRaw,
            reload = () => GameData.instance?.LoadData(),
        };
        static readonly Slot Police = new Slot
        {
            label = "Police career", dataKey = "hm_police", stampKey = "hm_police_stamp", prefStamp = "HM.Cloud.PoliceStamp", prefHash = "HM.Cloud.PoliceHash",
            hasLocal = () => PoliceCampaignStore.Exists, raw = PoliceCampaignStore.RawJson, restore = PoliceCampaignStore.RestoreRaw,
            reload = null,                                   // loaded from the store the next time a Police shift starts
        };
        static Slot Of(Kind k) => k == Kind.Firm ? Firm : Police;

        const int MaxSaveBytes = 140_000;                    // PlayFab: ~300 KB of UserData per player, shared by both saves
        public static string Status { get; private set; } = "Cloud save idle.";
        public static bool CloudNewer => Firm.newer || Police.newer;
        public static bool IsNewer(Kind k) => Of(k).newer;
        static float lastPushAt = -999f, lastPullTryAt = -999f; static bool pushing, pullDone, pulling;
        public static event Action<string> StatusChanged;
        /// <summary>A newer cloud copy of this save exists and the local one was kept: the UI asks Use cloud / Keep local.</summary>
        public static event Action<Kind> NewerFound;
        static void Say(string s) { Status = s; StatusChanged?.Invoke(s); }

        static bool Usable => PlayFabAuthService.Online && PlayFabRest.HasSession && PlayFabConfig.EffectiveTitleId.Length > 0;

        // ── pull (after login) ──
        public static void PullOnLogin(Action done)
        {
            if (!Usable || pulling) { done?.Invoke(); return; }
            pulling = true; pullDone = false; lastPullTryAt = Time.realtimeSinceStartup;
            Say("Checking cloud save...");
            PlayFabRest.Post(PlayFabConfig.EffectiveTitleId, "GetUserData", "{\"Keys\":[\"hm_save\",\"hm_stamp\",\"hm_police\",\"hm_police_stamp\"]}", 8, (ok, body) =>
            {
                try
                {
                    if (!ok) { Say("Cloud save unavailable (" + body + "). Playing with the local save; will retry."); return; }   // pullDone stays false: no upload until the cloud was read
                    var map = JsonUtility.FromJson<PlayFabRest.UserDataResponse>(body)?.data?.Data;
                    pullDone = true;                                  // the cloud state is known now, uploads may start
                    if (map == null) { Say("No cloud save yet."); return; }
                    string said = null;
                    said = Pull(Firm, map.hm_save, map.hm_stamp) ?? said;
                    said = Pull(Police, map.hm_police, map.hm_police_stamp) ?? said;
                    Say(said ?? "No cloud save yet.");
                    if (Firm.newer) NewerFound?.Invoke(Kind.Firm);
                    if (Police.newer) NewerFound?.Invoke(Kind.Police);
                }
                finally { pulling = false; done?.Invoke(); }
            });
        }

        static string Pull(Slot s, PlayFabRest.DataEntry save, PlayFabRest.DataEntry stamp)
        {
            s.newer = false;
            if (save == null || string.IsNullOrEmpty(save.Value)) return null;
            s.cloudJson = save.Value; s.cloudStamp = stamp?.Value ?? "0";
            if (!s.hasLocal())
            {
                if (!s.restore(s.cloudJson)) return "Cloud " + s.label + " could not be read. Playing with a fresh start.";
                Remember(s, s.cloudStamp, s.cloudJson); s.reload?.Invoke();
                return "Your " + s.label + " was restored from the cloud.";
            }
            long local = long.TryParse(PlayerPrefs.GetString(s.prefStamp, "0"), out var l) ? l : 0, cloud = long.TryParse(s.cloudStamp, out var c) ? c : 0;
            s.newer = cloud > local && Hash(s.cloudJson) != Hash(s.raw());
            return s.newer ? "A newer cloud " + s.label + " exists. Your local save was kept." : "Cloud " + s.label + " is in sync.";
        }

        /// <summary>Replaces the local save with the newer cloud copy (the caller asked the player first).</summary>
        public static bool UseCloud(Kind kind)
        {
            var s = Of(kind);
            if (!s.newer || string.IsNullOrEmpty(s.cloudJson) || !s.restore(s.cloudJson)) return false;
            Remember(s, s.cloudStamp ?? "0", s.cloudJson); s.newer = false; Say("Cloud " + s.label + " applied."); s.reload?.Invoke(); return true;
        }
        public static bool UseCloud() { bool any = false; if (Firm.newer) any |= UseCloud(Kind.Firm); if (Police.newer) any |= UseCloud(Kind.Police); return any; }

        /// <summary>The player chose to keep the local save: it becomes the cloud copy at the next upload.</summary>
        public static void KeepLocal(Kind kind) { var s = Of(kind); s.newer = false; PlayerPrefs.SetString(s.prefStamp, "0"); PlayerPrefs.DeleteKey(s.prefHash); PlayerPrefs.Save(); Push(true); }

        static void Remember(Slot s, string stamp, string json) { PlayerPrefs.SetString(s.prefStamp, stamp); PlayerPrefs.SetString(s.prefHash, Hash(json)); PlayerPrefs.Save(); }

        // ── push ──
        public static void Push(bool force, Action<bool> done = null)
        {
            if (!Usable || pushing || !pullDone) { done?.Invoke(false); return; }   // never upload before the cloud copy was read: it could overwrite a newer one
            if (!force && Time.realtimeSinceStartup - lastPushAt < 90f) { done?.Invoke(false); return; }
            string stamp = DateTimeOffset.UtcNow.ToUnixTimeSeconds().ToString();
            var sb = new System.Text.StringBuilder("{\"Data\":{");
            var sent = new System.Collections.Generic.List<(Slot, string)>(); int bytes = 0;
            foreach (var s in new[] { Firm, Police })
            {
                if (s.newer) continue;                                  // never overwrite a newer cloud copy the player has not decided on
                string json = s.raw();
                if (string.IsNullOrEmpty(json) || Hash(json) == PlayerPrefs.GetString(s.prefHash, "")) continue;
                bytes += json.Length;
                if (bytes > MaxSaveBytes) { Say("Save too large for the cloud copy."); continue; }
                if (sent.Count > 0) sb.Append(',');
                sb.Append("\"").Append(s.dataKey).Append("\":\"").Append(PlayFabRest.Esc(json)).Append("\",\"").Append(s.stampKey).Append("\":\"").Append(stamp).Append("\"");
                sent.Add((s, json));
            }
            if (sent.Count == 0) { done?.Invoke(true); return; }          // nothing changed
            sb.Append("},\"Permission\":\"Private\"}");
            pushing = true; lastPushAt = Time.realtimeSinceStartup;
            PlayFabRest.Post(PlayFabConfig.EffectiveTitleId, "UpdateUserData", sb.ToString(), 10, (ok, msg) =>
            {
                pushing = false;
                if (ok) { foreach (var (s, json) in sent) { Remember(s, stamp, json); s.newer = false; } Say("Cloud save updated."); }
                else Say("Cloud save failed (" + msg + "). Will retry.");
                done?.Invoke(ok);
            });
        }

        static string Hash(string s) { unchecked { int h = 17; foreach (char c in s ?? "") h = h * 31 + c; return h.ToString("x") + ":" + (s?.Length ?? 0); } }

        // ── automatic uploads ──
        sealed class Sync : MonoBehaviour
        {
            IEnumerator Start()
            {
                var wait = new WaitForSecondsRealtime(30f);
                while (true)
                {
                    yield return wait;
                    PlayFabAuthService.TryResume();                                                   // offline at login: sync later, silently
                    if (Usable && !pullDone && Time.realtimeSinceStartup - lastPullTryAt > 60f) PullOnLogin(null);   // the first cloud read failed: read again
                    Push(false);
                }
            }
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
