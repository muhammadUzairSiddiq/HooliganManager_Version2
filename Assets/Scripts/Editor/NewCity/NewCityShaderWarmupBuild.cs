#if UNITY_EDITOR
// Bridge: shader-warmup:build. Builds Assets/Resources/ShaderWarmup.shadervariants from the materials of the A1-A4 area scenes + persistent scene
// plus every UI / WP15 material, one variant per (shader, enabled keyword set) for the forward + shadow passes. Warm-up at runtime: ShaderWarmup.cs.
// Report: Artifacts/NewCity/shader-warmup.txt. Edit mode only; touches only that one asset.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace HooliganManager.NewCity.EditorTools
{
    public static class NewCityShaderWarmupBuild
    {
        public static bool Handles(string c) => c == "shader-warmup:build";
        const string AssetPath = "Assets/Resources/ShaderWarmup.shadervariants";

        public static void Run(string command)
        {
            var scenes = EditorBuildSettings.scenes.Where(s => s.enabled && Path.GetFileName(s.path).StartsWith("NewCity_")).Select(s => s.path).ToList();
            var mats = new HashSet<string>();
            foreach (var p in AssetDatabase.GetDependencies(scenes.ToArray(), true)) if (p.EndsWith(".mat")) mats.Add(p);
            foreach (var g in AssetDatabase.FindAssets("t:Material"))
            {
                var p = AssetDatabase.GUIDToAssetPath(g); string l = p.ToLowerInvariant();
                if (p.StartsWith("Assets/") && (l.Contains("/ui/") || l.Contains("wp15") || l.Contains("/frontend/") || l.Contains("/fx/") || l.Contains("particle"))) mats.Add(p);
            }
            Directory.CreateDirectory("Assets/Resources");
            var svc = AssetDatabase.LoadAssetAtPath<ShaderVariantCollection>(AssetPath);
            if (!svc) { svc = new ShaderVariantCollection(); AssetDatabase.CreateAsset(svc, AssetPath); } else svc.Clear();
            var seen = new HashSet<string>(); int added = 0, skipped = 0, shaders = 0; var shaderSet = new HashSet<Shader>();
            var passes = new[] { PassType.ScriptableRenderPipeline, PassType.ScriptableRenderPipelineDefaultUnlit, PassType.ShadowCaster };
            foreach (var path in mats.OrderBy(m => m))
            {
                var m = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (!m || !m.shader || m.shader.name.StartsWith("Hidden/")) { skipped++; continue; }
                var kw = m.shaderKeywords.OrderBy(k => k).ToArray();
                string key = m.shader.name + "|" + string.Join(" ", kw);
                if (!seen.Add(key)) continue;
                if (shaderSet.Add(m.shader)) shaders++;
                foreach (var pass in passes)
                {
                    bool ok = false;
                    try { ok = svc.Add(new ShaderVariantCollection.ShaderVariant(m.shader, pass, kw)); }
                    catch (ArgumentException) { try { ok = svc.Add(new ShaderVariantCollection.ShaderVariant(m.shader, pass)); } catch (ArgumentException) { } }
                    if (ok) added++;
                }
            }
            EditorUtility.SetDirty(svc); AssetDatabase.SaveAssets();
            var sb = new StringBuilder();
            sb.AppendLine("SHADER WARMUP BUILD " + DateTime.Now.ToString("s"));
            sb.AppendLine("scenes: " + string.Join(", ", scenes.Select(Path.GetFileNameWithoutExtension)));
            sb.AppendLine("materials considered: " + mats.Count + "  skipped: " + skipped + "  distinct shader+keyword sets: " + seen.Count + "  shaders: " + shaders);
            sb.AppendLine("variants in collection: " + svc.variantCount + " (added calls ok: " + added + ")  asset: " + AssetPath);
            sb.AppendLine("Variants chosen by authored material keywords. Runtime-only variants (fog/lightmap/shadow keywords picked per scene) are not covered; for the exact set, play A2 matchday and use Graphics Settings > Shader Preloading > Save to asset, then replace this file.");
            Directory.CreateDirectory("Artifacts/NewCity");
            File.WriteAllText("Artifacts/NewCity/shader-warmup.txt", sb.ToString());
        }
    }
}
#endif
