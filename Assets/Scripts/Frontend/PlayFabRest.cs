using System;
using System.Collections;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

namespace HooliganManager.Frontend
{
    /// <summary>
    /// Minimal PlayFab Client API over REST (UnityWebRequest). It needs no PlayFab SDK package, only a title id, so guest login and
    /// cloud save work as soon as the developer fills MonetizationConfig.playFabTitleId. Without a title id nothing here is called.
    /// </summary>
    public static class PlayFabRest
    {
        public static string SessionTicket { get; internal set; } = "";
        public static bool HasSession => !string.IsNullOrEmpty(SessionTicket);

        sealed class Runner : MonoBehaviour { }
        static Runner runner;
        static Runner Host
        {
            get
            {
                if (!runner) { var go = new GameObject("PlayFab REST"); UnityEngine.Object.DontDestroyOnLoad(go); runner = go.AddComponent<Runner>(); }
                return runner;
            }
        }

        public static string Esc(string s)
        {
            var sb = new StringBuilder(s.Length + 16);
            foreach (char c in s)
            {
                switch (c)
                {
                    case '"': sb.Append("\\\""); break;
                    case '\\': sb.Append("\\\\"); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\t': sb.Append("\\t"); break;
                    default: if (c < 0x20) sb.Append("\\u").Append(((int)c).ToString("x4")); else sb.Append(c); break;
                }
            }
            return sb.ToString();
        }

        /// <summary>POST https://TITLE.playfabapi.com/Client/path. done(ok, responseJson or error text).</summary>
        public static void Post(string titleId, string path, string json, int timeoutSeconds, Action<bool, string> done)
        {
            Host.StartCoroutine(Send(titleId, path, json, timeoutSeconds, done));
        }

        static IEnumerator Send(string titleId, string path, string json, int timeoutSeconds, Action<bool, string> done)
        {
            string url = "https://" + titleId.Trim() + ".playfabapi.com/Client/" + path;
            using (var req = new UnityWebRequest(url, "POST"))
            {
                req.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(json));
                req.downloadHandler = new DownloadHandlerBuffer();
                req.SetRequestHeader("Content-Type", "application/json");
                if (HasSession) req.SetRequestHeader("X-Authorization", SessionTicket);
                req.timeout = Mathf.Max(3, timeoutSeconds);
                yield return req.SendWebRequest();
                string body = req.downloadHandler != null ? req.downloadHandler.text : "";
                if (req.result == UnityWebRequest.Result.Success) done?.Invoke(true, body);
                else
                {
                    string msg = string.IsNullOrEmpty(body) ? req.error : ErrorText(body, req.error);
                    done?.Invoke(false, msg);
                }
            }
        }

        [Serializable] sealed class Err { public int code; public string error; public string errorMessage; }
        static string ErrorText(string body, string fallback)
        {
            try { var e = JsonUtility.FromJson<Err>(body); if (e != null && !string.IsNullOrEmpty(e.errorMessage)) return e.errorMessage; if (e != null && !string.IsNullOrEmpty(e.error)) return e.error; }
            catch (ArgumentException) { }
            return fallback;
        }

        // ── response shapes (JsonUtility maps fields by name) ──
        [Serializable] public sealed class LoginData { public string PlayFabId; public string SessionTicket; public bool NewlyCreated; }
        [Serializable] public sealed class LoginResponse { public int code; public LoginData data; }
        [Serializable] public sealed class DataEntry { public string Value; public string LastUpdated; }
        [Serializable] public sealed class UserDataMap { public DataEntry hm_save; public DataEntry hm_stamp; public DataEntry hm_police; public DataEntry hm_police_stamp; }
        [Serializable] public sealed class UserDataResult { public UserDataMap Data; }
        [Serializable] public sealed class UserDataResponse { public int code; public UserDataResult data; }
    }
}
