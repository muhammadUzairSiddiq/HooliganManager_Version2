using UnityEngine;
#if UNITY_IOS && !UNITY_EDITOR
using System.Runtime.InteropServices;
#endif

namespace HooliganManager
{
    /// <summary>
    /// One-call haptics for UI/gameplay juice: Haptics.Light(), Haptics.Medium(), Haptics.Heavy().
    /// Android: VibrationEffect (predefined click/tick on API 29+, one-shot amplitude before that). iOS: UIImpactFeedbackGenerator through
    /// Assets/Plugins/iOS/HMHaptics.mm. Editor/other platforms: no-op. Never throws, throttled (40 ms), user switch Haptics.Enabled (PlayerPrefs HM.Haptics, default on).
    /// </summary>
    public static class Haptics
    {
        const string Key = "HM.Haptics";
        static int enabledCache = -1;
        static float last = -10f;

        public static bool Enabled
        {
            get { if (enabledCache < 0) enabledCache = PlayerPrefs.GetInt(Key, 1); return enabledCache == 1; }
            set { enabledCache = value ? 1 : 0; PlayerPrefs.SetInt(Key, enabledCache); }
        }

        public static void Light() => Play(0);
        public static void Medium() => Play(1);
        public static void Heavy() => Play(2);

        static void Play(int level)
        {
            if (!Enabled || !Application.isMobilePlatform) return;
            float now = Time.unscaledTime;
            if (now - last < 0.04f) return;
            last = now;
            try { Native(level); } catch (System.Exception e) { Debug.LogWarning("[Haptics] " + e.Message); }
        }

#if UNITY_IOS && !UNITY_EDITOR
        [DllImport("__Internal")] static extern void _HM_Haptic(int style);
        static void Native(int level) { _HM_Haptic(level); }
#elif UNITY_ANDROID && !UNITY_EDITOR
        static AndroidJavaObject vibrator;
        static int sdk = -1;
        // Referencing Handheld.Vibrate makes Unity add the VIBRATE permission to the manifest; this branch never runs.
        static readonly bool never = false;

        static void Native(int level)
        {
            if (never) Handheld.Vibrate();
            if (vibrator == null)
            {
                using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using (var activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
                    vibrator = activity.Call<AndroidJavaObject>("getSystemService", "vibrator");
                using (var v = new AndroidJavaClass("android.os.Build$VERSION")) sdk = v.GetStatic<int>("SDK_INT");
            }
            if (vibrator == null || !vibrator.Call<bool>("hasVibrator")) return;
            using (var fx = new AndroidJavaClass("android.os.VibrationEffect"))
            {
                AndroidJavaObject e;
                if (sdk >= 29)
                {
                    int id = level == 0 ? 2 : (level == 1 ? 0 : 5);   // EFFECT_TICK, EFFECT_CLICK, EFFECT_HEAVY_CLICK
                    e = fx.CallStatic<AndroidJavaObject>("createPredefined", id);
                }
                else
                {
                    long ms = level == 0 ? 12 : (level == 1 ? 22 : 38);
                    int amp = level == 0 ? 60 : (level == 1 ? 130 : 230);
                    e = fx.CallStatic<AndroidJavaObject>("createOneShot", ms, amp);
                }
                vibrator.Call("vibrate", e);
                e.Dispose();
            }
        }
#else
        static void Native(int level) { }
#endif
    }
}
