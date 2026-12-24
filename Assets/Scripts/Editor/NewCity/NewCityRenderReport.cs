#if UNITY_EDITOR
using System.Linq;
using System.Text;
using HooliganManager.NewCity;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace HooliganManager.NewCity.EditorTools
{
    /// <summary>25 Dec (perf-lane). Bridge render-report (Play mode, after the scene is up): writes Artifacts/NewCity/render-report.txt with everything that decides
    /// how flat or contrasty the frame is: active URP asset (shadow distance, cascades, soft shadows), city tier, lighting preset, the sun (shadows, strength, intensity),
    /// ambient, fog, camera post-processing flags and every active Volume with Tonemapping / ColorAdjustments / WhiteBalance / Bloom / Exposure values.</summary>
    public static class NewCityRenderReport
    {
        public static bool Handles(string c) => c == "render-report";

        public static void Run()
        {
            var sb = new StringBuilder("render-report " + System.DateTime.Now.ToString("HH:mm:ss") + " playing=" + Application.isPlaying + "\n");
            var rp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            sb.AppendLine($"QualitySettings level {QualitySettings.GetQualityLevel()} '{QualitySettings.names[QualitySettings.GetQualityLevel()]}', renderPipeline {(QualitySettings.renderPipeline ? QualitySettings.renderPipeline.name : "null")}, shadowDistance(QS) {QualitySettings.shadowDistance}, MSAA {QualitySettings.antiAliasing}");
            if (rp) sb.AppendLine($"URP asset {rp.name}: shadowDistance {rp.shadowDistance}, cascades {rp.shadowCascadeCount}, mainLightShadows {rp.supportsMainLightShadows}, soft {rp.supportsSoftShadows}, depthBias {rp.shadowDepthBias}, normalBias {rp.shadowNormalBias}, shadowRes {rp.mainLightShadowmapResolution}, renderScale {rp.renderScale}, hdr {rp.supportsHDR}, msaa {rp.msaaSampleCount}");
            sb.AppendLine($"MobileQualityTier.Current {MobileQualityTier.Current}; CityQualityTiers {(CityQualityTiers.Instance ? CityQualityTiers.Instance.Current.ToString() + " (shadow distance now " + CityQualityTiers.Instance.ShadowDistanceNow + ")" : "none")}; CityLightingManager {(CityLightingManager.Instance ? (CityLightingManager.Instance.Current ? CityLightingManager.Instance.Current.name : "no preset") : "none")}");
            foreach (var l in Object.FindObjectsByType<Light>(FindObjectsInactive.Exclude).Where(l => l.type == LightType.Directional))
                sb.AppendLine($"Sun '{l.name}': intensity {l.intensity}, color {l.color}, shadows {l.shadows}, strength {l.shadowStrength}, bias {l.shadowBias}/{l.shadowNormalBias}, rot {l.transform.eulerAngles}, RenderSettings.sun {(RenderSettings.sun == l)}");
            sb.AppendLine($"Ambient mode {RenderSettings.ambientMode}, sky {RenderSettings.ambientSkyColor}, equator {RenderSettings.ambientEquatorColor}, ground {RenderSettings.ambientGroundColor}, intensity {RenderSettings.ambientIntensity}; fog {RenderSettings.fog} {RenderSettings.fogColor} {RenderSettings.fogStartDistance}-{RenderSettings.fogEndDistance}");
            foreach (var cam in Camera.allCameras)
            {
                var d = cam.GetUniversalAdditionalCameraData();
                sb.AppendLine($"Camera '{cam.name}': postProcessing {d.renderPostProcessing}, HDR {cam.allowHDR}, MSAA {cam.allowMSAA}, AA {d.antialiasing}, stopNaN {d.stopNaN}, renderShadows {d.renderShadows}, volumeMask {d.volumeLayerMask.value}, clear {cam.clearFlags}");
            }
            foreach (var v in Object.FindObjectsByType<Volume>(FindObjectsInactive.Exclude))
            {
                var prof = v.profile ? v.profile : v.sharedProfile;
                sb.AppendLine($"Volume '{v.name}': global {v.isGlobal}, weight {v.weight}, priority {v.priority}, profile {(prof ? prof.name : "null")}");
                if (!prof) continue;
                foreach (var c in prof.components)
                {
                    if (!c || !c.active) continue;
                    string extra = "";
                    if (c is UnityEngine.Rendering.Universal.Tonemapping t) extra = $"mode {t.mode.value}";
                    else if (c is UnityEngine.Rendering.Universal.ColorAdjustments ca) extra = $"postExposure {ca.postExposure.value}, contrast {ca.contrast.value}, saturation {ca.saturation.value}, filter {ca.colorFilter.value}";
                    else if (c is UnityEngine.Rendering.Universal.WhiteBalance wb) extra = $"temperature {wb.temperature.value}, tint {wb.tint.value}";
                    else if (c is UnityEngine.Rendering.Universal.Bloom b) extra = $"intensity {b.intensity.value}, threshold {b.threshold.value}";
                    else if (c is UnityEngine.Rendering.Universal.ExposureVolume ex) extra = $"mode {ex.mode.value}, fixed {ex.fixedExposure.value}";
                    sb.AppendLine($"    {c.GetType().Name} active {c.active} {extra}");
                }
            }
            System.IO.Directory.CreateDirectory("Artifacts/NewCity");
            System.IO.File.WriteAllText("Artifacts/NewCity/render-report.txt", sb.ToString());
            Debug.Log(sb.ToString());
        }
    }
}
#endif
