// Mobile import audit/apply: Android importer overrides for assets reached from build scenes (+ Resources).
// Bridge commands: mobile-import:audit (report only) and mobile-import:apply (changes importers).
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace HooliganManager.NewCity
{
    public static class NewCityMobileImport
    {
        const string ReportPath = "Artifacts/NewCity/mobile-import-audit.txt";
        const string Android = "Android";

        public static bool Handles(string c) => c == "mobile-import:audit" || c == "mobile-import:apply";

        public static void Run(string command)
        {
            Execute(command == "mobile-import:apply");
        }

        // Runtime-read risk: crowd/pose meshes are read by the crowd dresser; leave them untouched.
        static bool RuntimeReadRisk(string p)
        {
            string l = p.ToLowerInvariant();
            return l.Contains("/crowd") || l.Contains("pose") || l.Contains("/readable/");
        }
        static bool IsUi(string p, TextureImporter ti)
        {
            string l = p.ToLowerInvariant();
            return ti.textureType == TextureImporterType.Sprite || ti.textureType == TextureImporterType.GUI
                || l.Contains("/ui/") || l.Contains("/frontend/") || (l.Contains("atlas") && !l.Contains("/newcity/")) || l.Contains("/sprites/");
        }
        static bool IsKeyArt(string p)
        {
            string l = p.ToLowerInvariant();
            return l.Contains("wp15") || l.Contains("keyart") || l.Contains("key_art");
        }
        static bool IsMusic(string p)
        {
            string l = p.ToLowerInvariant();
            return l.Contains("music") || l.Contains("theme") || l.Contains("ambien") || l.Contains("bgm");
        }
        static bool Is3DAudio(string p)
        {
            string l = p.ToLowerInvariant();
            return l.Contains("/3d") || l.Contains("spatial") || l.Contains("/world/");
        }

        static void SourceSize(TextureImporter ti, out int w, out int h)
        {
            w = h = 1024;
            var m = typeof(TextureImporter).GetMethod("GetWidthAndHeight", BindingFlags.NonPublic | BindingFlags.Instance);
            if (m == null) return;
            var args = new object[] { 0, 0 };
            try { m.Invoke(ti, args); w = (int)args[0]; h = (int)args[1]; } catch { }
        }

        static double Bpp(TextureImporterFormat f, bool uncompressed)
        {
            if (uncompressed) return 4.0;
            switch (f)
            {
                case TextureImporterFormat.ASTC_6x6: return 128.0 / 36;
                case TextureImporterFormat.ASTC_8x8: return 2.0;
                case TextureImporterFormat.ASTC_4x4: return 8.0;
                case TextureImporterFormat.ASTC_5x5: return 128.0 / 25;
                case TextureImporterFormat.ASTC_10x10: return 128.0 / 100;
                case TextureImporterFormat.ASTC_12x12: return 128.0 / 144;
                default: return 8.0; // ETC2 RGBA8 / unknown, in bits per pixel
            }
        }

        static HashSet<string> Collect()
        {
            var roots = new List<string>();
            foreach (var s in EditorBuildSettings.scenes) if (s.enabled && !string.IsNullOrEmpty(s.path)) roots.Add(s.path);
            foreach (var d in Directory.GetDirectories("Assets", "Resources", SearchOption.AllDirectories))
                foreach (var g in AssetDatabase.FindAssets("", new[] { d.Replace('\\', '/') })) roots.Add(AssetDatabase.GUIDToAssetPath(g));
            var set = new HashSet<string>();
            foreach (var p in AssetDatabase.GetDependencies(roots.ToArray(), true))
                if (p.StartsWith("Assets/")) set.Add(p);
            return set;
        }

        static void Execute(bool apply)
        {
            var assets = Collect();
            var sb = new StringBuilder();
            int texTotal = 0, texChange = 0, texSkippedReadable = 0, audTotal = 0, audChange = 0, mdlTotal = 0, mdlChange = 0, mdlSkipped = 0;
            double beforeBits = 0, afterBits = 0, audSaved = 0;
            var notes = new List<string>();
            var changed = new List<string>();

            AssetDatabase.StartAssetEditing();
            try
            {
                foreach (var path in assets.OrderBy(a => a))
                {
                    var imp = AssetImporter.GetAtPath(path);
                    if (imp is TextureImporter ti)
                    {
                        if (ti.textureType == TextureImporterType.Cursor || ti.textureShape == TextureImporterShape.TextureCube) continue;
                        texTotal++;
                        bool ui = IsUi(path, ti), key = IsKeyArt(path);
                        SourceSize(ti, out int sw, out int sh);
                        int src = Math.Max(sw, sh);
                        bool large = !ui && src >= 2048;
                        int maxSize = (ui || key) ? 2048 : 1024;
                        var fmt = large ? TextureImporterFormat.ASTC_8x8 : TextureImporterFormat.ASTC_6x6;
                        bool mips = !ui;
                        var cur = ti.GetPlatformTextureSettings(Android);
                        var curDef = ti.GetDefaultPlatformTextureSettings();
                        int curMax = cur.overridden ? cur.maxTextureSize : curDef.maxTextureSize;
                        var curFmt = cur.overridden ? cur.format : TextureImporterFormat.Automatic;
                        bool curUncompressed = curFmt == TextureImporterFormat.RGBA32 || curFmt == TextureImporterFormat.RGB24
                            || (!cur.overridden && ti.textureCompression == TextureImporterCompression.Uncompressed);
                        double bm = ti.mipmapEnabled ? 1.33 : 1.0, am = mips ? 1.33 : 1.0;
                        int bd = Math.Min(src, curMax), ad = Math.Min(src, maxSize);
                        double before = (double)Math.Min(sw, bd) * Math.Min(sh, bd) * Bpp(curFmt, curUncompressed) * bm;
                        double after = (double)Math.Min(sw, ad) * Math.Min(sh, ad) * Bpp(fmt, false) * am;
                        bool needs = !cur.overridden || cur.format != fmt || cur.maxTextureSize != maxSize
                            || ti.mipmapEnabled != mips || ti.isReadable;
                        if (ti.isReadable) { texSkippedReadable++; notes.Add("tex Read/Write was ON (verify no runtime GetPixels): " + path); }
                        if (needs)
                        {
                            texChange++;
                            beforeBits += before; afterBits += Math.Min(before, after);
                            changed.Add("T " + path);
                            if (apply)
                            {
                                cur.name = Android; cur.overridden = true; cur.maxTextureSize = maxSize;
                                cur.format = fmt; cur.textureCompression = TextureImporterCompression.Compressed;
                                cur.compressionQuality = 50;
                                ti.SetPlatformTextureSettings(cur);
                                ti.isReadable = false;
                                ti.mipmapEnabled = mips;
                                EditorUtility.SetDirty(ti);
                                ti.SaveAndReimport();
                            }
                        }
                    }
                    else if (imp is AudioImporter ai)
                    {
                        audTotal++;
                        long size = 0; try { size = new FileInfo(path).Length; } catch { }
                        bool music = IsMusic(path);
                        var s = ai.GetOverrideSampleSettings(Android);
                        var want = s;
                        want.compressionFormat = AudioCompressionFormat.Vorbis;
                        want.quality = music ? 0.5f : 0.6f;
                        want.sampleRateSetting = AudioSampleRateSetting.OptimizeSampleRate;
                        if (music && size > 1048576) want.loadType = AudioClipLoadType.Streaming;
                        else if (size <= 1048576) want.loadType = AudioClipLoadType.DecompressOnLoad;
                        else want.loadType = AudioClipLoadType.CompressedInMemory;
                        bool mono = Is3DAudio(path);
                        bool has = ai.ContainsSampleSettingsOverride(Android);
                        bool needs = !has || s.compressionFormat != want.compressionFormat || s.loadType != want.loadType
                            || (mono && !ai.forceToMono);
                        if (needs)
                        {
                            audChange++;
                            // rough: PCM/ADPCM source -> Vorbis ~ 10:1; streaming music keeps the compressed size either way
                            if (!has) audSaved += size * 0.1;
                            changed.Add("A " + path);
                            if (apply)
                            {
                                ai.SetOverrideSampleSettings(Android, want);
                                if (mono) ai.forceToMono = true;
                                EditorUtility.SetDirty(ai);
                                ai.SaveAndReimport();
                            }
                        }
                    }
                    else if (imp is ModelImporter mi)
                    {
                        mdlTotal++;
                        if (RuntimeReadRisk(path) || path.Contains("/Vehicles/")) { mdlSkipped++; notes.Add("model skipped (runtime-read risk): " + path); continue; }
                        bool needs = mi.isReadable || mi.meshCompression != ModelImporterMeshCompression.Medium
                            || mi.importCameras || mi.importLights;
                        if (needs)
                        {
                            mdlChange++;
                            changed.Add("M " + path);
                            if (apply)
                            {
                                mi.isReadable = false;
                                mi.meshCompression = ModelImporterMeshCompression.Medium;
                                mi.importCameras = false;
                                mi.importLights = false;
                                EditorUtility.SetDirty(mi);
                                mi.SaveAndReimport();
                            }
                        }
                    }
                }
            }
            finally { AssetDatabase.StopAssetEditing(); }
            if (apply) AssetDatabase.SaveAssets();

            double texSavedMb = Math.Max(0, beforeBits - afterBits) / 8 / 1048576;
            double audSavedMb = audSaved / 1048576;
            sb.AppendLine("Mobile import " + (apply ? "APPLY" : "AUDIT") + "  " + DateTime.Now.ToString("s"));
            sb.AppendLine("Assets reached from build scenes + Resources: " + assets.Count);
            sb.AppendLine("Textures: " + texTotal + " scanned, " + texChange + " to change (" + texSkippedReadable + " had Read/Write ON)");
            sb.AppendLine("Audio:    " + audTotal + " scanned, " + audChange + " to change");
            sb.AppendLine("Models:   " + mdlTotal + " scanned, " + mdlChange + " to change, " + mdlSkipped + " skipped (crowd/pose runtime-read risk)");
            sb.AppendLine(string.Format("Estimated size saved (GPU texture + audio, before APK zip, rough): textures ~{0:F0} MB, audio ~{1:F0} MB, total ~{2:F0} MB",
                texSavedMb, audSavedMb, texSavedMb + audSavedMb));
            sb.AppendLine("Estimates assume default Android = ETC2 RGBA8 when no override exists; real size comes from a build report.");
            sb.AppendLine();
            sb.AppendLine("NOTES"); foreach (var n in notes) sb.AppendLine("  " + n);
            sb.AppendLine(); sb.AppendLine(apply ? "CHANGED" : "WOULD CHANGE"); foreach (var c in changed) sb.AppendLine("  " + c);
            Directory.CreateDirectory(Path.GetDirectoryName(ReportPath));
            File.WriteAllText(ReportPath, sb.ToString());
        }
    }
}
