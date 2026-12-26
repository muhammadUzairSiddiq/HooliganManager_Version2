#if UNITY_EDITOR
// Build readiness: bridge commands build-audit, build-audit:apply, build-android-dev, build-ios-xcode.
// Audit reports PlayerSettings against the mobile release checklist; apply fixes only the safe ones
// (never bundle id, keystore, defines). Dev builds go to Artifacts/Builds/. No secrets or store IDs are written anywhere.
using System;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace HooliganManager.NewCity.EditorTools
{
    public static class NewCityBuildAudit
    {
        const string Report = "Artifacts/NewCity/build-audit.txt";

        public static bool Handles(string c) => c == "build-audit" || c == "build-audit:apply" || c == "build-android-dev" || c == "build-ios-xcode" || c == "build:windows-dev" || c == "build-scenes";

        public static void Run(string command)
        {
            if (command == "build-scenes") AddAreaScenes();
            else if (command == "build-audit") Audit(false);
            else if (command == "build-audit:apply") Audit(true);
            else if (command == "build:windows-dev") BuildWindows();
            else Build(command == "build-android-dev");
        }

        /// <summary>26 Dec: area scenes the game streams that a player build would not contain (the editor loads them by path, a phone cannot).</summary>
        public static string[] MissingAreaScenes()
        {
            var have = new System.Collections.Generic.HashSet<string>(EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path));
            return CityAreaCatalog.All.Where(e => CityWorldLayout.Streamed(e.Id)).SelectMany(e => new[] { e.ScenePath, e.VisualPath }).Where(p => File.Exists(p) && !have.Contains(p)).ToArray();
        }

        static void AddAreaScenes()
        {
            var missing = MissingAreaScenes();
            var list = EditorBuildSettings.scenes.Where(s => !missing.Contains(s.path)).ToList();
            list.AddRange(missing.Select(p => new EditorBuildSettingsScene(p, true)));
            EditorBuildSettings.scenes = list.ToArray(); AssetDatabase.SaveAssets();
            Debug.Log("[BuildScenes] added " + missing.Length + ": " + string.Join(", ", missing));
        }

        static void Audit(bool apply)
        {
            var sb = new StringBuilder();
            int fail = 0, warn = 0, fixedCount = 0;
            void Row(string state, string what, string detail) { sb.AppendLine(state.PadRight(6) + what.PadRight(34) + detail); if (state == "FAIL") fail++; else if (state == "WARN") warn++; else if (state == "FIXED") fixedCount++; }
            var and = NamedBuildTarget.Android; var ios = NamedBuildTarget.iOS;

            // scripting backend
            foreach (var t in new[] { and, ios })
            {
                var sbk = PlayerSettings.GetScriptingBackend(t);
                if (sbk == ScriptingImplementation.IL2CPP) Row("OK", t.TargetName + " IL2CPP", "");
                else if (apply) { PlayerSettings.SetScriptingBackend(t, ScriptingImplementation.IL2CPP); Row("FIXED", t.TargetName + " IL2CPP", "was " + sbk); }
                else Row("FAIL", t.TargetName + " IL2CPP", "is " + sbk);
            }
            // ARM64
            var arch = PlayerSettings.Android.targetArchitectures;
            if (arch == AndroidArchitecture.ARM64) Row("OK", "Android ARM64 only", "");
            else if ((arch & AndroidArchitecture.ARM64) != 0) Row("WARN", "Android ARM64", "ARM64 plus " + arch + " (bigger APK; Play needs 64-bit)");
            else if (apply) { PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64; Row("FIXED", "Android ARM64", "was " + arch); }
            else Row("FAIL", "Android ARM64", "is " + arch);
            // SDK levels
            int min = (int)PlayerSettings.Android.minSdkVersion;
            if (min >= 24) Row("OK", "Android min SDK >= 24", "min=" + min); else if (apply) { PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel26; Row("FIXED", "Android min SDK", "was " + min); } else Row("FAIL", "Android min SDK >= 24", "min=" + min);
            if (PlayerSettings.Android.targetSdkVersion == AndroidSdkVersions.AndroidApiLevelAuto) Row("OK", "Android target SDK = latest (Auto)", "needs the newest installed SDK platform to be what Play requires");
            else if (apply) { PlayerSettings.Android.targetSdkVersion = AndroidSdkVersions.AndroidApiLevelAuto; Row("FIXED", "Android target SDK", "set Auto (highest installed)"); }
            else Row("WARN", "Android target SDK", "fixed to " + (int)PlayerSettings.Android.targetSdkVersion + "; Auto is safer");
            // iOS version
            float iosV = 0; float.TryParse((PlayerSettings.iOS.targetOSVersionString ?? "0").Split('.')[0], out iosV);
            if (iosV >= 15) Row("OK", "iOS minimum >= 15", PlayerSettings.iOS.targetOSVersionString);
            else if (apply) { PlayerSettings.iOS.targetOSVersionString = "15.0"; Row("FIXED", "iOS minimum", "set 15.0"); }
            else Row("FAIL", "iOS minimum >= 15", PlayerSettings.iOS.targetOSVersionString);
            // iOS graphics API: Metal only
            var iosApis = PlayerSettings.GetGraphicsAPIs(BuildTarget.iOS);
            bool metal = !PlayerSettings.GetUseDefaultGraphicsAPIs(BuildTarget.iOS) && iosApis.Length == 1 && iosApis[0] == UnityEngine.Rendering.GraphicsDeviceType.Metal;
            if (metal) Row("OK", "iOS graphics = Metal only", "");
            else if (apply) { PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.iOS, false); PlayerSettings.SetGraphicsAPIs(BuildTarget.iOS, new[] { UnityEngine.Rendering.GraphicsDeviceType.Metal }); Row("FIXED", "iOS graphics API", "Metal only"); }
            else Row("FAIL", "iOS graphics = Metal only", string.Join(",", iosApis) + (PlayerSettings.GetUseDefaultGraphicsAPIs(BuildTarget.iOS) ? " (defaults)" : ""));
            // Android output format: the dev command builds an APK, the release/Play build must be an AAB
            Row(EditorUserBuildSettings.buildAppBundle ? "OK" : "WARN", "Android AAB for store build", EditorUserBuildSettings.buildAppBundle ? "Build App Bundle is on (dev command still makes an APK)" : "Build App Bundle is off: tick it for the Play upload (APK is only for adb)");
            // usage strings: needed only when the code touches the API (an unused string is harmless but a missing one crashes on iOS)
            bool camUsed = CodeUses("WebCamTexture", "Application.RequestUserAuthorization(UserAuthorization.WebCam");
            bool micUsed = CodeUses("Microphone.Start", "Microphone.devices");
            bool attUsed = CodeUses("ATTrackingStatusManager", "RequestTrackingAuthorization");
            Row(camUsed || micUsed ? "WARN" : "OK", "Camera/microphone usage strings", (camUsed ? "camera API used; " : "camera API not used; ") + (micUsed ? "microphone API used; " : "microphone API not used; ") + "set the iOS usage descriptions only if one is used");
            Row("OK", "ATT usage string", attUsed ? "ATT API is called in Assets/Scripts: add NSUserTrackingUsageDescription before store upload" : "no ATT call in Assets/Scripts; AppLovin MAX adds its own consent flow, confirm with the client before a store build");
            // orientation
            bool land = PlayerSettings.defaultInterfaceOrientation == UIOrientation.AutoRotation
                && !PlayerSettings.allowedAutorotateToPortrait && !PlayerSettings.allowedAutorotateToPortraitUpsideDown
                && PlayerSettings.allowedAutorotateToLandscapeLeft && PlayerSettings.allowedAutorotateToLandscapeRight;
            if (land) Row("OK", "Landscape only (left+right)", "");
            else if (apply)
            {
                PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
                PlayerSettings.allowedAutorotateToPortrait = false; PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
                PlayerSettings.allowedAutorotateToLandscapeLeft = true; PlayerSettings.allowedAutorotateToLandscapeRight = true;
                Row("FIXED", "Landscape only", "AutoRotation with both landscapes");
            }
            else Row("FAIL", "Landscape only (left+right)", "orientation=" + PlayerSettings.defaultInterfaceOrientation + " L=" + PlayerSettings.allowedAutorotateToLandscapeLeft + " R=" + PlayerSettings.allowedAutorotateToLandscapeRight + " P=" + PlayerSettings.allowedAutorotateToPortrait);
            // ASTC
#pragma warning disable CS0618
            if (EditorUserBuildSettings.androidBuildSubtarget == MobileTextureSubtarget.ASTC) Row("OK", "Android texture build = ASTC", "");
            else if (apply) { EditorUserBuildSettings.androidBuildSubtarget = MobileTextureSubtarget.ASTC; Row("FIXED", "Android texture build", "was " + EditorUserBuildSettings.androidBuildSubtarget); }
            else Row("FAIL", "Android texture build = ASTC", "is " + EditorUserBuildSettings.androidBuildSubtarget);
#pragma warning restore CS0618
            // graphics APIs
            var apis = PlayerSettings.GetGraphicsAPIs(BuildTarget.Android);
            bool apiOk = !PlayerSettings.GetUseDefaultGraphicsAPIs(BuildTarget.Android) && apis.Length >= 2 && apis[0] == UnityEngine.Rendering.GraphicsDeviceType.Vulkan && apis[1] == UnityEngine.Rendering.GraphicsDeviceType.OpenGLES3;
            if (apiOk) Row("OK", "Android Vulkan then GLES3", "");
            else if (apply) { PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, false); PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[] { UnityEngine.Rendering.GraphicsDeviceType.Vulkan, UnityEngine.Rendering.GraphicsDeviceType.OpenGLES3 }); Row("FIXED", "Android graphics APIs", "Vulkan, GLES3 fallback"); }
            else Row("FAIL", "Android Vulkan then GLES3", string.Join(",", apis));
            // stripping
            foreach (var t in new[] { and, ios })
            {
                var lv = PlayerSettings.GetManagedStrippingLevel(t);
                if (lv == ManagedStrippingLevel.Low) Row("OK", t.TargetName + " stripping Low", "");
                else if (apply) { PlayerSettings.SetManagedStrippingLevel(t, ManagedStrippingLevel.Low); Row("FIXED", t.TargetName + " stripping", "was " + lv); }
                else Row("FAIL", t.TargetName + " stripping Low", "is " + lv);
            }
            // incremental GC
            if (PlayerSettings.gcIncremental) Row("OK", "Incremental GC", ""); else if (apply) { PlayerSettings.gcIncremental = true; Row("FIXED", "Incremental GC", "on"); } else Row("WARN", "Incremental GC", "off (frame hitches)");
            // icon + splash
            try
            {
                int icons = PlayerSettings.GetIcons(NamedBuildTarget.Unknown, IconKind.Any).Count(i => i != null);
                Row(icons > 0 ? "OK" : "FAIL", "Default icon present", icons + " icon texture(s); Android/iOS platform icon slots not enumerated");
            }
            catch (Exception e) { Row("WARN", "Default icon present", "could not read: " + e.Message); }
            Row(PlayerSettings.SplashScreen.show ? "OK" : "WARN", "Splash screen", "show=" + PlayerSettings.SplashScreen.show + " logos=" + PlayerSettings.SplashScreen.logos.Length + " (Unity logo hiding needs a Pro/Plus licence)");
            // identity (report only, never changed)
            foreach (var t in new[] { and, ios })
            {
                string id = PlayerSettings.GetApplicationIdentifier(t);
                bool ph = string.IsNullOrEmpty(id) || id.StartsWith("com.DefaultCompany") || id.Contains("placeholder") || id.Contains("example");
                Row("WARN", t.TargetName + " bundle id (not changed)", id + (ph ? "  PLACEHOLDER" : "  confirm with the client before store upload"));
            }
            Row(PlayerSettings.Android.useCustomKeystore ? "OK" : "WARN", "Android keystore (not changed)", PlayerSettings.Android.useCustomKeystore ? "custom keystore set; secrets not read" : "debug keystore: fine for dev builds, release needs the client's keystore");
            // defines + packages
            foreach (var t in new[] { and, ios })
            {
                string d = PlayerSettings.GetScriptingDefineSymbols(t);
                Row(d.Contains("APPLOVIN_MAX") ? "OK" : "WARN", t.TargetName + " define APPLOVIN_MAX", "defines: " + d);
            }
            string manifest = File.Exists("Packages/manifest.json") ? File.ReadAllText("Packages/manifest.json") : "";
            Row(manifest.Contains("com.unity.purchasing") ? "OK" : "WARN", "Unity IAP package", manifest.Contains("com.unity.purchasing") ? "in manifest (UNITY_PURCHASING is automatic)" : "not in Packages/manifest.json");
            bool playfab = Directory.Exists("Assets/PlayFabSDK") || Directory.GetFiles("Assets/Scripts/Frontend", "PlayFab*.cs").Length > 0;
            Row(playfab ? "OK" : "WARN", "PlayFab code present", "REST service in Assets/Scripts/Frontend; title id must stay a placeholder in the repo");
            // modules
            Row(BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Android, BuildTarget.Android) ? "OK" : "WARN", "Android build module installed", "");
            Row(BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.iOS, BuildTarget.iOS) ? "OK" : "WARN", "iOS build module installed", "Xcode project export only; signing/IPA needs a Mac");

            string head = (apply ? "BUILD AUDIT + APPLY " : "BUILD AUDIT ") + DateTime.Now.ToString("s") + "  FAIL=" + fail + " WARN=" + warn + " FIXED=" + fixedCount
                + (apply && fixedCount > 0 ? "  (ProjectSettings changed, not committed; QualitySettings.asset untouched)" : "") + "\n\n";
            if (apply) AssetDatabase.SaveAssets();
            Directory.CreateDirectory(Path.GetDirectoryName(Report));
            File.WriteAllText(Report, head + sb);
        }

        static bool CodeUses(params string[] needles)
        {
            try { foreach (var file in Directory.GetFiles("Assets/Scripts", "*.cs", SearchOption.AllDirectories)) { if (file.Contains("\\Editor\\") || file.Contains("/Editor/")) continue; string t = File.ReadAllText(file); foreach (var n in needles) if (t.Contains(n)) return true; } }
            catch { }
            return false;
        }

        // Windows dev build for the perf round: development build, profiler NOT autoconnected, same enabled scenes, output outside Assets.
        static void BuildWindows()
        {
            if (EditorApplication.isPlaying) throw new InvalidOperationException("Stop play mode before building.");
            const string log = "Artifacts/Builds/build-windows-dev.txt";
            const string path = "Artifacts/Builds/Windows/HooliganDev.exe";
            Directory.CreateDirectory("Artifacts/Builds/Windows");
            if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Standalone, BuildTarget.StandaloneWindows64)) { File.WriteAllText(log, "FAILED " + DateTime.Now.ToString("s") + " Windows build module is not installed"); return; }
            File.WriteAllText(log, "BUILDING " + DateTime.Now.ToString("s"));
            try
            {
                var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
                {
                    scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray(),
                    locationPathName = path, target = BuildTarget.StandaloneWindows64, targetGroup = BuildTargetGroup.Standalone,
                    options = BuildOptions.Development   // no AutoRunPlayer, no ConnectWithProfiler / WaitForPlayerConnection
                });
                var sum = report.summary;
                File.WriteAllText(log, sum.result + " " + DateTime.Now.ToString("s") + "  errors=" + sum.totalErrors + " warnings=" + sum.totalWarnings
                    + "  size=" + (sum.totalSize / 1048576) + "MB  time=" + (int)sum.totalTime.TotalSeconds + "s  output=" + sum.outputPath
                    + "\nRun: " + path + "  (3-finger tap or F10 opens the dev overlay; hm-log.txt is under %USERPROFILE%/AppData/LocalLow)");
            }
            catch (Exception e) { File.WriteAllText(log, "FAILED " + e.Message); }
        }

        static void Build(bool android)
        {
            if (EditorApplication.isPlaying) throw new InvalidOperationException("Stop play mode before building.");
            string name = android ? "build-android-dev" : "build-ios-xcode";
            string log = "Artifacts/Builds/" + name + ".txt";
            Directory.CreateDirectory("Artifacts/Builds");
            var group = android ? BuildTargetGroup.Android : BuildTargetGroup.iOS; var target = android ? BuildTarget.Android : BuildTarget.iOS;
            if (!BuildPipeline.IsBuildTargetSupported(group, target)) { File.WriteAllText(log, "FAILED " + DateTime.Now.ToString("s") + " build module for " + target + " is not installed (Unity Hub > Installs > Add modules)"); return; }
            string path = android ? "Artifacts/Builds/Android/HooliganDev.apk" : "Artifacts/Builds/iOSXcode";
            Directory.CreateDirectory(android ? "Artifacts/Builds/Android" : path);
            File.WriteAllText(log, "BUILDING " + DateTime.Now.ToString("s"));
            bool oldAab = EditorUserBuildSettings.buildAppBundle;
            try
            {
                if (android) EditorUserBuildSettings.buildAppBundle = false;
                var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
                {
                    scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray(),
                    locationPathName = path, target = target, targetGroup = group,
                    options = BuildOptions.Development
                });
                var sum = report.summary;
                File.WriteAllText(log, sum.result + " " + DateTime.Now.ToString("s") + "  errors=" + sum.totalErrors + " warnings=" + sum.totalWarnings
                    + "  size=" + (sum.totalSize / 1048576) + "MB  time=" + (int)sum.totalTime.TotalSeconds + "s  output=" + sum.outputPath
                    + (android ? "\nInstall: adb install -r " + path : "\nOpen the folder on a Mac in Xcode, set the team/signing, run on device."));
            }
            catch (Exception e) { File.WriteAllText(log, "FAILED " + e.Message); }
            finally { EditorUserBuildSettings.buildAppBundle = oldAab; }
        }
    }
}
#endif
