#if UNITY_EDITOR
using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.Build.Reporting;

public static class RecoveryBuild
{
    public static void AndroidClient()
    {
        BuildAndroid("Hooligan-Client.apk", "client-android-build.txt");
    }
    public static void Android()
    {
        BuildAndroid("Hooligan-RTS-Recovery-Review.apk", "android-build.txt");
    }
    public static void AndroidTrackingPolish()
    {
        BuildAndroid("Hooligan-RTS-Tracking-Polish-Review.apk", "tracking-android-build.txt");
    }

    public static void AndroidCompact()
    {
        BuildAndroid("Hooligan-Core-Android.apk", "compact-android-build.txt", true);
    }

    static void BuildAndroid(string packageName, string reportName, bool detailed = false)
    {
        if(EditorApplication.isPlaying)throw new InvalidOperationException("Stop play mode before building.");
        Directory.CreateDirectory("Artifacts/Builds");
        Directory.CreateDirectory("Artifacts/Recovery");
        string output = "Artifacts/Builds/" + packageName;
        string reportFile = "Artifacts/Recovery/" + reportName;
        bool isolated=!string.IsNullOrEmpty(Environment.GetEnvironmentVariable(ReleaseBuildVersion.LedgerVariable));
        var original=(version:PlayerSettings.bundleVersion, code:PlayerSettings.Android.bundleVersionCode, ios:PlayerSettings.iOS.buildNumber);
        bool originalBundle = EditorUserBuildSettings.buildAppBundle;
        try
        {
            if (detailed)
            {
                EditorUserBuildSettings.buildAppBundle = false;
                File.WriteAllText(reportFile, $"Building {output}\nUTC: {DateTime.UtcNow:O}");
            }
            var report=BuildPipeline.BuildPlayer(new BuildPlayerOptions{
                scenes=EditorBuildSettings.scenes.Where(s=>s.enabled).Select(s=>s.path).ToArray(),
                locationPathName=output,
                target=BuildTarget.Android,options=BuildOptions.CompressWithLz4HC |
                    (detailed ? BuildOptions.DetailedBuildReport : BuildOptions.None)});
            File.WriteAllText(reportFile,$"Result: {report.summary.result}\nErrors: {report.summary.totalErrors}\nWarnings: {report.summary.totalWarnings}\nBuild pipeline bytes: {report.summary.totalSize}\nDuration: {report.summary.totalTime}\nUTC: {DateTime.UtcNow:O}\nVersion: {PlayerSettings.bundleVersion}\nAndroid version code: {PlayerSettings.Android.bundleVersionCode}\nPhysical device validation: not performed");
            if(report.summary.result!=BuildResult.Succeeded)throw new Exception("Recovery Android build failed; inspect the build report and log.");
            if (detailed) WriteSizeReport(report, output, reportFile);
        }
        finally
        {
            if (detailed) EditorUserBuildSettings.buildAppBundle = originalBundle;
            if(isolated)
            {
                PlayerSettings.bundleVersion=original.version;
                PlayerSettings.Android.bundleVersionCode=original.code;
                PlayerSettings.iOS.buildNumber=original.ios;
                AssetDatabase.SaveAssets();
            }
        }
    }

    static void WriteSizeReport(BuildReport report, string apkPath, string reportPath)
    {
        var text = new StringBuilder();
        long bytes = new FileInfo(apkPath).Length;
        text.AppendLine().AppendLine().AppendLine($"APK file: {apkPath}")
            .AppendLine($"APK on disk: {bytes:N0} bytes ({bytes / 1_000_000d:0.0} MB, {bytes / 1_048_576d:0.0} MiB)")
            .AppendLine($"150 MB goal: {(bytes <= 150_000_000 ? "met" : "above target")}");
        var prior = new FileInfo("Artifacts/Builds/Hooligan-Client.apk");
        if (prior.Exists)
        {
            long difference = prior.Length - bytes;
            text.AppendLine($"Previous client APK: {prior.Length:N0} bytes")
                .AppendLine($"Size saved: {difference:N0} bytes ({(double)difference / prior.Length:P1})");
        }
        text.AppendLine().AppendLine("Largest APK entries (compressed bytes)");
        using (var archive = ZipFile.OpenRead(apkPath))
            foreach (var entry in archive.Entries.OrderByDescending(entry => entry.CompressedLength).Take(12))
                text.AppendLine($"{entry.CompressedLength,14:N0}  {entry.FullName}");

        text.AppendLine().AppendLine("Largest Unity source asset groups (bytes before APK compression)");
        var packed = report.packedAssets.SelectMany(file => file.contents)
            .GroupBy(asset => string.IsNullOrEmpty(asset.sourceAssetPath) ? "<generated>" : asset.sourceAssetPath)
            .Select(group => (path: group.Key, bytes: group.Sum(asset => (decimal)asset.packedSize)))
            .OrderByDescending(asset => asset.bytes)
            .Take(32);
        foreach (var asset in packed) text.AppendLine($"{asset.bytes,14:N0}  {asset.path}");
        File.AppendAllText(reportPath, text.ToString());
    }
}
#endif
