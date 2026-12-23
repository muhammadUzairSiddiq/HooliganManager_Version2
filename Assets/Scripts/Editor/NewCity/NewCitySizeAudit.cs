#if UNITY_EDITOR
// Bridge: size-audit (report) and size-audit:apply (safe importer fixes). Report: Artifacts/NewCity/size-audit.txt
// Scope = assets reached from enabled build scenes + everything under Resources (Resources always ships).
// Flags: textures over 2048 / uncompressed / Read-Write, meshes Read-Write, audio not Vorbis or wrong load type, animation compression off,
// large Resources assets nobody references (report only, never moved or deleted). Size numbers are estimates, not a build report.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace HooliganManager.NewCity.EditorTools
{
    public static class NewCitySizeAudit
    {
        const string Android = "Android";
        public static bool Handles(string c) => c == "size-audit" || c == "size-audit:apply";

        static bool Risk(string p) { string l = p.ToLowerInvariant(); return l.Contains("/crowd") || l.Contains("pose") || l.Contains("/readable/"); }
        static bool IsMusic(string p) { string l = p.ToLowerInvariant(); return l.Contains("music") || l.Contains("theme") || l.Contains("ambien") || l.Contains("bgm"); }
        static bool IsUi(string p, TextureImporter ti) { string l = p.ToLowerInvariant(); return ti.textureType == TextureImporterType.Sprite || ti.textureType == TextureImporterType.GUI || l.Contains("/ui/") || l.Contains("/frontend/") || l.Contains("atlas") || l.Contains("wp15"); }

        static void SourceSize(TextureImporter ti, out int w, out int h)
        {
            w = h = 1024;
            var m = typeof(TextureImporter).GetMethod("GetWidthAndHeight", BindingFlags.NonPublic | BindingFlags.Instance);
            if (m == null) return;
            var a = new object[] { 0, 0 };
            try { m.Invoke(ti, a); w = (int)a[0]; h = (int)a[1]; } catch { }
        }
        static double Bits(TextureImporterFormat f, bool unc)
        {
            if (unc) return 32;
            switch (f)
            {
                case TextureImporterFormat.ASTC_4x4: return 8; case TextureImporterFormat.ASTC_5x5: return 5.12; case TextureImporterFormat.ASTC_6x6: return 3.56;
                case TextureImporterFormat.ASTC_8x8: return 2; case TextureImporterFormat.ASTC_10x10: return 1.28; case TextureImporterFormat.ASTC_12x12: return 0.89;
                default: return 8; // ETC2 RGBA8 / automatic
            }
        }

        public static void Run(string command)
        {
            bool apply = command.EndsWith(":apply");
            var roots = new List<string>();
            foreach (var s in EditorBuildSettings.scenes) if (s.enabled && !string.IsNullOrEmpty(s.path)) roots.Add(s.path);
            var resAssets = new List<string>();
            foreach (var d in Directory.GetDirectories("Assets", "Resources", SearchOption.AllDirectories))
                foreach (var g in AssetDatabase.FindAssets("", new[] { d.Replace('\\', '/') }))
                { var p = AssetDatabase.GUIDToAssetPath(g); if (!AssetDatabase.IsValidFolder(p)) { resAssets.Add(p); roots.Add(p); } }
            var assets = new HashSet<string>(AssetDatabase.GetDependencies(roots.ToArray(), true).Where(p => p.StartsWith("Assets/")));

            int texBig = 0, texUnc = 0, texRw = 0, meshRw = 0, audBad = 0, animOff = 0, fixedN = 0;
            double totalMb = 0; double textureMb = 0, audioMb = 0, meshMb = 0, otherMb = 0;
            var sizes = new List<KeyValuePair<string, double>>(); var lines = new List<string>();
            AssetDatabase.StartAssetEditing();
            try
            {
                foreach (var path in assets.OrderBy(a => a))
                {
                    var imp = AssetImporter.GetAtPath(path); if (imp == null) continue;
                    long file = 0; try { file = new FileInfo(path).Length; } catch { }
                    double est = file;
                    if (imp is TextureImporter ti)
                    {
                        if (ti.textureShape == TextureImporterShape.TextureCube && ti.textureType == TextureImporterType.Default) { }
                        SourceSize(ti, out int sw, out int sh);
                        var cur = ti.GetPlatformTextureSettings(Android); var def = ti.GetDefaultPlatformTextureSettings();
                        int max = cur.overridden ? cur.maxTextureSize : def.maxTextureSize;
                        bool unc = cur.overridden ? (cur.format == TextureImporterFormat.RGBA32 || cur.format == TextureImporterFormat.RGB24 || cur.format == TextureImporterFormat.ARGB32)
                                                   : ti.textureCompression == TextureImporterCompression.Uncompressed;
                        int w = Math.Min(sw, max), h = Math.Min(sh, max);
                        est = w * (double)h * Bits(cur.overridden ? cur.format : TextureImporterFormat.Automatic, unc) / 8 * (ti.mipmapEnabled ? 1.33 : 1);
                        textureMb += est;
                        bool big = max > 2048 && Math.Max(sw, sh) > 2048, rw = ti.isReadable;
                        if (big) texBig++; if (unc) texUnc++; if (rw) texRw++;
                        if (big || unc || rw)
                        {
                            lines.Add("TEX " + path + (big ? " [>2048: max " + max + " src " + sw + "x" + sh + "]" : "") + (unc ? " [uncompressed]" : "") + (rw ? " [Read/Write]" : ""));
                            if (apply)
                            {
                                bool ch = false;
                                if (big || unc)
                                {
                                    cur.name = Android; cur.overridden = true; if (big) cur.maxTextureSize = 2048;
                                    if (unc && ti.textureType != TextureImporterType.SingleChannel) { cur.format = TextureImporterFormat.ASTC_6x6; cur.textureCompression = TextureImporterCompression.Compressed; }
                                    ti.SetPlatformTextureSettings(cur); ch = true;
                                }
                                if (rw && !Risk(path)) { ti.isReadable = false; ch = true; }
                                if (ch) { EditorUtility.SetDirty(ti); ti.SaveAndReimport(); fixedN++; }
                            }
                        }
                    }
                    else if (imp is AudioImporter ai)
                    {
                        var s = ai.GetOverrideSampleSettings(Android);
                        bool music = IsMusic(path), big = file > 1048576;
                        bool bad = music ? (big && s.loadType != AudioClipLoadType.Streaming) || s.compressionFormat != AudioCompressionFormat.Vorbis
                                         : (!big && s.loadType != AudioClipLoadType.DecompressOnLoad) || (s.compressionFormat != AudioCompressionFormat.Vorbis && s.compressionFormat != AudioCompressionFormat.ADPCM);
                        string ext = Path.GetExtension(path).ToLowerInvariant();
                        est = (ext == ".wav" || ext == ".aif" || ext == ".aiff") && s.compressionFormat != AudioCompressionFormat.PCM ? file * 0.15 : file;
                        audioMb += est;
                        if (bad)
                        {
                            audBad++; lines.Add("AUD " + path + " [" + (music ? "music" : "sfx") + " " + s.compressionFormat + "/" + s.loadType + " " + (file / 1024) + "KB]");
                            if (apply)
                            {
                                s.compressionFormat = AudioCompressionFormat.Vorbis; s.quality = 0.5f;
                                s.loadType = music ? (big ? AudioClipLoadType.Streaming : AudioClipLoadType.CompressedInMemory) : (big ? AudioClipLoadType.CompressedInMemory : AudioClipLoadType.DecompressOnLoad);
                                ai.SetOverrideSampleSettings(Android, s); EditorUtility.SetDirty(ai); ai.SaveAndReimport(); fixedN++;
                            }
                        }
                    }
                    else if (imp is ModelImporter mi)
                    {
                        est = file * 0.6; meshMb += est;
                        bool rw = mi.isReadable && !Risk(path);
                        bool anim = mi.importAnimation && mi.animationType != ModelImporterAnimationType.None && mi.animationCompression == ModelImporterAnimationCompression.Off;
                        if (mi.isReadable) { meshRw++; }
                        if (anim) animOff++;
                        if (mi.isReadable || anim)
                        {
                            lines.Add("MDL " + path + (mi.isReadable ? " [Read/Write" + (Risk(path) ? ", kept: runtime-read risk" : "") + "]" : "") + (anim ? " [anim compression off]" : ""));
                            if (apply && (rw || anim))
                            {
                                if (rw) mi.isReadable = false;
                                if (anim) mi.animationCompression = ModelImporterAnimationCompression.Optimal;
                                EditorUtility.SetDirty(mi); mi.SaveAndReimport(); fixedN++;
                            }
                        }
                    }
                    else otherMb += est;
                    totalMb += est;
                    sizes.Add(new KeyValuePair<string, double>(path, est));
                }
            }
            finally { AssetDatabase.StopAssetEditing(); }
            if (apply) AssetDatabase.SaveAssets();

            // Resources: large and unreferenced anywhere (no scene/asset dependency from outside Resources, name not in any script)
            var scripts = Directory.GetFiles("Assets", "*.cs", SearchOption.AllDirectories).Where(f => !f.Contains("Assets\\Scripts\\Editor")).Select(File.ReadAllText).ToArray();
            var outsideRoots = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToList();
            var outsideDeps = new HashSet<string>(AssetDatabase.GetDependencies(outsideRoots.ToArray(), true));
            var unused = new List<string>(); double unusedMb = 0;
            foreach (var p in resAssets)
            {
                long sz = 0; try { sz = new FileInfo(p).Length; } catch { }
                if (sz < 524288 || outsideDeps.Contains(p)) continue;
                string name = Path.GetFileNameWithoutExtension(p);
                if (scripts.Any(t => t.Contains("\"" + name + "\"") || t.Contains("/" + name + "\""))) continue;
                unused.Add(string.Format("{0}  {1:F1} MB", p, sz / 1048576.0)); unusedMb += sz;
            }

            var sb = new StringBuilder();
            double mb = 1048576.0;
            sb.AppendLine((apply ? "SIZE AUDIT + APPLY " : "SIZE AUDIT ") + DateTime.Now.ToString("s"));
            sb.AppendLine("Assets in build set (scenes + Resources): " + assets.Count);
            sb.AppendLine(string.Format("Textures >2048: {0}  uncompressed: {1}  Read/Write: {2}   Models Read/Write: {3}   Audio off-rule: {4}   Animation compression off: {5}   fixed assets: {6}", texBig, texUnc, texRw, meshRw, audBad, animOff, fixedN));
            sb.AppendLine(string.Format("Estimated content (post-import, rough): textures {0:F0} MB, audio {1:F0} MB, meshes/anims {2:F0} MB, other {3:F0} MB, total {4:F0} MB", textureMb / mb, audioMb / mb, meshMb / mb, otherMb / mb, totalMb / mb));
            sb.AppendLine(string.Format("Estimated APK ~ {0:F0} MB (content + ~40 MB IL2CPP engine/libs, before zip, ARM64 only); IPA ~ {1:F0} MB. Real numbers come only from a build report.", totalMb / mb + 40, totalMb / mb + 45));
            sb.AppendLine(string.Format("Unreferenced Resources assets over 0.5 MB (report only, review before moving out of Resources): {0}, {1:F0} MB", unused.Count, unusedMb / mb));
            sb.AppendLine(); sb.AppendLine("TOP 20 BIGGEST (estimated runtime size)");
            foreach (var kv in sizes.OrderByDescending(k => k.Value).Take(20)) sb.AppendLine(string.Format("  {0,7:F1} MB  {1}", kv.Value / mb, kv.Key));
            sb.AppendLine(); sb.AppendLine("UNREFERENCED RESOURCES"); foreach (var u in unused) sb.AppendLine("  " + u);
            sb.AppendLine(); sb.AppendLine(apply ? "FIXED / FLAGGED" : "FLAGGED"); foreach (var l in lines) sb.AppendLine("  " + l);
            Directory.CreateDirectory("Artifacts/NewCity");
            File.WriteAllText("Artifacts/NewCity/size-audit.txt", sb.ToString());
        }
    }
}
#endif
