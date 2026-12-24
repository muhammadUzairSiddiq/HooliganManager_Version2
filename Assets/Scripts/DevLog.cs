#if DEVELOPMENT_BUILD || UNITY_EDITOR
// Development builds only (compiled out of release): rolling log file + share. Keeps this session and the previous one:
// persistentDataPath/hm-log.txt (current) and hm-log-prev.txt. Errors and exceptions carry their stack, other lines do not.
using System;
using System.IO;
using System.Text;
using UnityEngine;
#if UNITY_IOS && !UNITY_EDITOR
using System.Runtime.InteropServices;
#endif

namespace HooliganManager
{
    public static class DevLog
    {
        const long MaxBytes = 2 * 1024 * 1024;
        static readonly object gate = new object();
        static string path, prevPath; static long size; static bool started;
        public static string Path => path;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Start()
        {
            if (started) return; started = true;
            try
            {
                path = System.IO.Path.Combine(Application.persistentDataPath, "hm-log.txt");
                prevPath = System.IO.Path.Combine(Application.persistentDataPath, "hm-log-prev.txt");
                if (File.Exists(path)) { if (File.Exists(prevPath)) File.Delete(prevPath); File.Move(path, prevPath); }
                File.WriteAllText(path, "HOOLIGAN MANAGER dev log " + DateTime.Now.ToString("s") + "\nversion " + Application.version + "  unity " + Application.unityVersion
                    + "\n" + SystemInfo.deviceModel + " | " + SystemInfo.operatingSystem + " | RAM " + SystemInfo.systemMemorySize + " MB | GPU " + SystemInfo.graphicsDeviceName
                    + " | " + Screen.width + "x" + Screen.height + " @" + Screen.dpi + "dpi\n");
                Application.logMessageReceivedThreaded += OnLog;
            }
            catch (Exception e) { Debug.LogWarning("[DevLog] disabled: " + e.Message); }
        }

        // 25 Dec: this handler runs on any thread (scene loading thread too): Time.* may only be read on the main thread, so a Stopwatch is used
        static readonly System.Diagnostics.Stopwatch clock = System.Diagnostics.Stopwatch.StartNew();

        static void OnLog(string condition, string stack, LogType type)
        {
            if (path == null) return;
            bool bad = type == LogType.Error || type == LogType.Exception || type == LogType.Assert;
            var sb = new StringBuilder(); sb.Append(clock.Elapsed.TotalSeconds.ToString("F1")).Append(' ').Append(type.ToString()[0]).Append(' ').AppendLine(condition);
            if (bad && !string.IsNullOrEmpty(stack)) sb.AppendLine(stack);
            lock (gate)
            {
                if (size > MaxBytes && !bad) return;          // keep room for errors
                if (size > MaxBytes * 2) return;
                try { File.AppendAllText(path, sb.ToString()); size += sb.Length; } catch { }
            }
        }

        /// <summary>Last ~60 KB of this session plus the end of the previous one, as text (share intents cannot carry big payloads).</summary>
        public static string Tail(int maxChars = 60000)
        {
            var sb = new StringBuilder();
            try
            {
                lock (gate)
                {
                    string cur = File.Exists(path) ? File.ReadAllText(path) : "";
                    string prev = File.Exists(prevPath) ? File.ReadAllText(prevPath) : "";
                    int curKeep = Mathf.Min(cur.Length, maxChars * 2 / 3);
                    int prevKeep = Mathf.Min(prev.Length, maxChars - curKeep);
                    if (prevKeep > 0) sb.Append("=== PREVIOUS SESSION (tail) ===\n").Append(prev, prev.Length - prevKeep, prevKeep).Append("\n");
                    sb.Append("=== THIS SESSION ===\n");
                    if (cur.Length > curKeep) sb.Append(cur, 0, 600).Append("\n...\n");   // header with device info, then the tail
                    sb.Append(cur, cur.Length - curKeep, curKeep);
                }
            }
            catch (Exception e) { sb.Append("log read failed: " + e.Message); }
            return sb.ToString();
        }

#if UNITY_IOS && !UNITY_EDITOR
        [DllImport("__Internal")] static extern void _HM_ShareText(string text);
#endif

        /// <summary>Android share chooser / iOS share sheet; elsewhere copies to the clipboard.</summary>
        public static void Share()
        {
            string text = Tail();
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using (var activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
                {
                    activity.Call("runOnUiThread", new AndroidJavaRunnable(() =>
                    {
                        using (var intent = new AndroidJavaObject("android.content.Intent"))
                        {
                            intent.Call<AndroidJavaObject>("setAction", "android.intent.action.SEND");
                            intent.Call<AndroidJavaObject>("setType", "text/plain");
                            intent.Call<AndroidJavaObject>("putExtra", "android.intent.extra.SUBJECT", "Hooligan Manager dev log");
                            intent.Call<AndroidJavaObject>("putExtra", "android.intent.extra.TEXT", text);
                            using (var cls = new AndroidJavaClass("android.content.Intent"))
                            using (var chooser = cls.CallStatic<AndroidJavaObject>("createChooser", intent, "Share log"))
                                activity.Call("startActivity", chooser);
                        }
                    }));
                }
                return;
            }
            catch (Exception e) { Debug.LogWarning("[DevLog] share failed, copied instead: " + e.Message); }
#elif UNITY_IOS && !UNITY_EDITOR
            try { _HM_ShareText(text); return; }
            catch (Exception e) { Debug.LogWarning("[DevLog] share failed, copied instead: " + e.Message); }
#endif
            GUIUtility.systemCopyBuffer = text;
            Debug.Log("[DevLog] log copied to clipboard (" + text.Length + " chars)");
        }
    }
}
#endif
