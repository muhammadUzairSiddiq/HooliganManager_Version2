using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace HooliganManager.NewCity.EditorTools
{
    /// <summary>
    /// 25 Dec developer: "minimap realistic, real buildings, a bit darker". Bridge "minimap-bake": the real city (all 8 areas, their Visual scenes at
    /// world position) rendered once from the minimap's own direction (pitch 60, yaw 45, orthographic), area by area so memory stays low, then
    /// composited far to near. Writes a raw PNG plus the world-to-picture numbers to Artifacts/NewCity/Minimap. No scene or asset is saved.
    /// </summary>
    static class NewCityMinimapBake
    {
        public const string Folder = "Artifacts/NewCity/Minimap/";
        const int Width = 4096; const float Margin = 12f, Tall = 45f;
        static readonly Quaternion View = Quaternion.Euler(60, 45, 0);

        public static string Run()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return "minimap-bake: stop Play mode first";
            for (int i = 0; i < SceneManager.sceneCount; i++) if (SceneManager.GetSceneAt(i).isDirty) return "minimap-bake: unsaved scene open, nothing done";
            Directory.CreateDirectory(Folder); var log = new List<string>(); var t0 = EditorApplication.timeSinceStartup;
            var setup = EditorSceneManager.GetSceneManagerSetup(); var pipe = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            float oldShadow = pipe.shadowDistance, oldBias = QualitySettings.lodBias; int oldRes = pipe.mainLightShadowmapResolution;
            Vector3 right = View * Vector3.right, up = View * Vector3.up, fwd = View * Vector3.forward;
            try
            {
                pipe.shadowDistance = 1100; pipe.mainLightShadowmapResolution = 8192; QualitySettings.lodBias = 100;
                var paths = Directory.GetFiles("Assets/NewCity/Scenes", "NewCity_A*.unity").Select(p => p.Replace('\\', '/')).Where(p => !p.Contains("_Visual")).OrderBy(p => p).ToArray();
                // pass 1: where every area lies in the picture plane
                var rects = new Rect[paths.Length]; float x0 = 1e9f, x1 = -1e9f, y0 = 1e9f, y1 = -1e9f;
                for (int i = 0; i < paths.Length; i++)
                {
                    EditorSceneManager.OpenScene(paths[i], OpenSceneMode.Single); rects[i] = UnityEngine.Object.FindFirstObjectByType<CityArea>().GroundRect; 
                    foreach (var c in Corners(rects[i])) for (int h = 0; h < 2; h++) { var p = c + Vector3.up * (h * Tall); float x = Vector3.Dot(p, right), y = Vector3.Dot(p, up); x0 = Mathf.Min(x0, x); x1 = Mathf.Max(x1, x); y0 = Mathf.Min(y0, y); y1 = Mathf.Max(y1, y); }
                }
                x0 -= Margin; x1 += Margin; y0 -= Margin; y1 += Margin;
                int W = Width, H = Mathf.CeilToInt(W * (y1 - y0) / (x1 - x0) / 4f) * 4; var pic = new Color32[W * H];
                var order = Enumerable.Range(0, paths.Length).OrderByDescending(i => Vector3.Dot(new Vector3(rects[i].center.x, 0, rects[i].center.y), fwd)).ToArray();
                foreach (int i in order)
                {
                    EditorSceneManager.OpenScene(paths[i], OpenSceneMode.Single);
                    string visual = paths[i].Replace(".unity", "_Visual.unity"); if (File.Exists(visual)) EditorSceneManager.OpenScene(visual, OpenSceneMode.Additive);
                    foreach (var l in UnityEngine.Object.FindObjectsByType<Light>(FindObjectsSortMode.None)) l.enabled = false;
                    foreach (var tr in UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsSortMode.None)) if (tr && tr.name.StartsWith("Backdrop ring")) tr.gameObject.SetActive(false);   // filler rows outside the playable city
                    RenderSettings.fog = false; RenderSettings.ambientMode = AmbientMode.Flat; RenderSettings.ambientLight = new Color(.42f, .46f, .56f);
                    var sun = new GameObject("Bake sun").AddComponent<Light>(); sun.type = LightType.Directional; sun.intensity = 1.5f; sun.color = new Color(1, .95f, .86f); sun.shadows = LightShadows.Soft; sun.shadowStrength = .85f; sun.transform.rotation = Quaternion.Euler(48, 100, 0);
                    var cam = new GameObject("Bake camera").AddComponent<Camera>(); cam.enabled = false; cam.orthographic = true; cam.orthographicSize = (y1 - y0) / 2; cam.aspect = (float)W / H; cam.nearClipPlane = 1; cam.farClipPlane = 1400; cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0, 0, 0, 0); cam.useOcclusionCulling = false; cam.allowMSAA = true;
                    cam.transform.rotation = View; cam.transform.position = right * ((x0 + x1) / 2) + up * ((y0 + y1) / 2) - fwd * 600;
                    var data = cam.gameObject.AddComponent<UniversalAdditionalCameraData>(); data.renderShadows = true; data.renderPostProcessing = false;
                    var rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4 }; cam.targetTexture = rt; cam.Render();
                    var old = RenderTexture.active; RenderTexture.active = rt; var t = new Texture2D(W, H, TextureFormat.RGBA32, false); t.ReadPixels(new Rect(0, 0, W, H), 0, 0); RenderTexture.active = old; var px = t.GetPixels32();
                    int hit = 0; for (int k = 0; k < px.Length; k++) if (px[k].a > 8 && Inside(rects[i], x0 + (k % W + .5f) / W * (x1 - x0), y0 + (k / W + .5f) / H * (y1 - y0), paths[i].Contains("_A6_") ? 42 : 16)) { hit++; float a = px[k].a / 255f; var o = pic[k]; pic[k] = new Color32((byte)Mathf.Lerp(o.r, px[k].r, a), (byte)Mathf.Lerp(o.g, px[k].g, a), (byte)Mathf.Lerp(o.b, px[k].b, a), 255); }
                    log.Add($"{Path.GetFileNameWithoutExtension(paths[i])} ground {rects[i]} pixels {hit} renderers {UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None).Length}");
                    cam.targetTexture = null; rt.Release(); UnityEngine.Object.DestroyImmediate(rt); UnityEngine.Object.DestroyImmediate(t);
                }
                var png = new Texture2D(W, H, TextureFormat.RGBA32, false); png.SetPixels32(pic); File.WriteAllBytes(Folder + "city_raw.png", png.EncodeToPNG()); UnityEngine.Object.DestroyImmediate(png);
                log.Insert(0, string.Format(System.Globalization.CultureInfo.InvariantCulture, "PLANE {0} {1} {2} {3} SIZE {4} {5}", x0, x1, y0, y1, W, H));
            }
            finally
            {
                pipe.shadowDistance = oldShadow; pipe.mainLightShadowmapResolution = oldRes; QualitySettings.lodBias = oldBias; EditorUtility.ClearDirty(pipe);
                if (setup.Length > 0) EditorSceneManager.RestoreSceneManagerSetup(setup);
            }
            log.Add($"took {EditorApplication.timeSinceStartup - t0:0} s"); File.WriteAllLines(Folder + "bake.txt", log);
            return "minimap-bake " + log.Last();
        }

        /// <summary>Does the view ray of this picture point pass over the area's own ground (up to roof height)? Everything else is filler outside the playable city.</summary>
        static bool Inside(Rect r, float x, float y, float roof)
        {
            var o = Right * x + Up * y; for (int s = 0; s < 5; s++) { float t = (roof * s / 4 - o.y) / Fwd.y; float wx = o.x + Fwd.x * t, wz = o.z + Fwd.z * t; if (wx >= r.xMin && wx <= r.xMax && wz >= r.yMin && wz <= r.yMax) return true; }
            return false;
        }
        static readonly Vector3 Right = View * Vector3.right, Up = View * Vector3.up, Fwd = View * Vector3.forward;

        static IEnumerable<Vector3> Corners(Rect r) { yield return new Vector3(r.xMin, 0, r.yMin); yield return new Vector3(r.xMax, 0, r.yMin); yield return new Vector3(r.xMin, 0, r.yMax); yield return new Vector3(r.xMax, 0, r.yMax); }
    }
}

namespace HooliganManager.NewCity.EditorTools
{
    /// <summary>Import settings of the in-game city picture: full 4096, ASTC on phones, loaded once from Resources.</summary>
    sealed class NewCityMinimapImport : UnityEditor.AssetPostprocessor
    {
        void OnPreprocessTexture()
        {
            if (!assetPath.EndsWith("NewCityMap/CityMinimap.png")) return;
            var i = (UnityEditor.TextureImporter)assetImporter; i.textureType = UnityEditor.TextureImporterType.Default; i.sRGBTexture = true; i.alphaSource = UnityEditor.TextureImporterAlphaSource.None; i.mipmapEnabled = true; i.streamingMipmaps = false; i.isReadable = false;
            i.wrapMode = UnityEngine.TextureWrapMode.Clamp; i.filterMode = UnityEngine.FilterMode.Trilinear; i.maxTextureSize = 4096; i.textureCompression = UnityEditor.TextureImporterCompression.Compressed;
            foreach (var p in new[] { "Android", "iPhone" }) i.SetPlatformTextureSettings(new UnityEditor.TextureImporterPlatformSettings { name = p, overridden = true, maxTextureSize = 4096, format = UnityEditor.TextureImporterFormat.ASTC_6x6, compressionQuality = 50 });
        }
    }
}
