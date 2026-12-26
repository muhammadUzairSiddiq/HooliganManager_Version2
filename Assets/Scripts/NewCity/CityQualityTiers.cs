using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace HooliganManager.NewCity
{
    public enum CityQualityTier { High = 0, Medium = 1 }

    /// <summary>
    /// 25 Dec: Unity 6000.7 takes the contact shade (SSAO) settings from the volumes and ignores those in the renderer asset. Without a volume it ran its default (GTAO),
    /// which draws the whole city a second time for normals (police view A1: 375 draws / 868k triangles, without it 250 / 574k). These are the settings the renderer asset
    /// always had: depth only, after the opaques. Used by the city framework (Police) and by the Hooligan host.
    /// </summary>
    public static class ContactShade
    {
        public static void Ensure(Transform parent, bool on)
        {
            var old = parent.Find("Contact shade volume"); Volume v;
            if (old) v = old.GetComponent<Volume>();
            else { var go = new GameObject("Contact shade volume"); go.transform.SetParent(parent, false); v = go.AddComponent<Volume>(); v.isGlobal = true; v.priority = 150f; }
            var p = v.profile;   // the volume owns this copy and destroys it with itself
            if (!p.TryGet<ScreenSpaceAmbientOcclusionVolumeOverride>(out var ao)) ao = p.Add<ScreenSpaceAmbientOcclusionVolumeOverride>(false);
            bool phone = Application.isMobilePlatform;
            // GLES cannot copy a multisampled depth (it would need the second drawing again); middle and weak phones save the pass
            if (phone && (SystemInfo.graphicsDeviceType == GraphicsDeviceType.OpenGLES3 || MobileQualityTier.Current != MobileQualityTier.Tier.High)) on = false;
            ao.mode = ScreenSpaceAmbientOcclusionMode.SSAO; ao.quality = ScreenSpaceAmbientOcclusionQuality.Custom; ao.depthSource = ScreenSpaceAmbientOcclusionDepthSource.Depth;
            ao.afterOpaque = true; ao.intensity = on ? 1.4f : 0f; ao.radius = .6f; ao.directLightingStrength = .3f; ao.falloffDistance = 220f; ao.downsample = phone;
            ao.sampleCount = ScreenSpaceAmbientOcclusionSampleCount.Medium; ao.normalQuality = ScreenSpaceAmbientOcclusionNormalQuality.Medium;
            ao.blurQuality = phone ? ScreenSpaceAmbientOcclusionBlurQuality.Medium : ScreenSpaceAmbientOcclusionBlurQuality.High;
            ao.SetAllOverridesTo(true);
        }
    }

    /// <summary>
    /// High / Medium tiers from the design's budget table (City_Layout_Design.md section 7).
    /// Each tier is its own URP asset under Assets/NewCity/Settings; the tier also sets LOD bias,
    /// the frame-rate target on phones and whether the sun casts a realtime shadow.
    /// The previous pipeline asset is restored when the persistent scene closes, so the old
    /// game's quality settings are never changed.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CityQualityTiers : MonoBehaviour
    {
        public const string PrefKey = "HM.NewCity.Tier";

        [SerializeField] UniversalRenderPipelineAsset highAsset;
        [SerializeField] UniversalRenderPipelineAsset mediumAsset;
        [SerializeField] CityLightingManager lighting;
        [SerializeField] bool applyOnAwake = true;

        public static CityQualityTiers Instance { get; private set; }
        public CityQualityTier Current { get; private set; }
        public bool Applied { get; private set; }
        public event Action<CityQualityTier> Changed;

        /// <summary>22 Dec: shadow distance follows the camera zoom (factor x camera distance), never above the tier asset's own value. Runtime copies of the URP assets carry it, so the asset files are never edited.</summary>
        public static float ShadowZoomFactor = 1.5f;
        public static bool ShadowFollowsZoom = true;
        public float ShadowDistanceNow { get; private set; }
        UniversalRenderPipelineAsset runtimeHigh, runtimeMedium, activeCopy;
        float tierShadowMax;

        RenderPipelineAsset previousPipeline;
        float previousLodBias;
        AnisotropicFiltering previousAniso;
        bool captured;

        static RenderPipelineAsset projectPipeline;
        /// <summary>The pipeline to go back to: never a runtime copy of another host. 26 Dec: such a copy was remembered, destroyed and then put back, and the next build failed on it.</summary>
        public static RenderPipelineAsset ProjectPipeline()
        {
            var now = QualitySettings.renderPipeline;
            if (now && !now.name.EndsWith("(runtime)")) projectPipeline = now;
            return projectPipeline;
        }

        public void Configure(UniversalRenderPipelineAsset high, UniversalRenderPipelineAsset medium, CityLightingManager lights)
        { highAsset = high; mediumAsset = medium; lighting = lights; }

        public UniversalRenderPipelineAsset AssetFor(CityQualityTier tier)
        {   // the runtime copy once made (so QualitySettings.renderPipeline == AssetFor(tier) holds), else the project asset
            var copy = tier == CityQualityTier.High ? runtimeHigh : runtimeMedium;
            return copy ? copy : tier == CityQualityTier.High ? highAsset : mediumAsset;
        }

        UniversalRenderPipelineAsset Copy(CityQualityTier tier)
        {
            var src = tier == CityQualityTier.High ? highAsset : mediumAsset;
            if (!src) return null;
            ref var slot = ref (tier == CityQualityTier.High ? ref runtimeHigh : ref runtimeMedium);
            if (!slot) { slot = Instantiate(src); slot.name = src.name + " (runtime)"; }
            return slot;
        }

        void Awake()
        {
            Instance = this;
            if (applyOnAwake) Apply(Saved());
        }

        /// <summary>Saved choice, else a device guess: 6 GB+ phones (design target) and desktops get High.</summary>
        public static CityQualityTier Saved()
        {
            int saved = PlayerPrefs.GetInt(PrefKey, -1);
            if (saved == 0 || saved == 1) return (CityQualityTier)saved;
            return Detect();
        }

        public static CityQualityTier Detect()
        {
            if (!Application.isMobilePlatform) return CityQualityTier.High;
            return SystemInfo.systemMemorySize >= 5000 && SystemInfo.graphicsShaderLevel >= 45 ? CityQualityTier.High : CityQualityTier.Medium;
        }

        public void Apply(CityQualityTier tier, bool remember = false)
        {
            var asset = Copy(tier);
            if (!asset) { Debug.LogWarning("[CityQualityTiers] Missing URP asset for " + tier, this); return; }
            if (!captured)
            {
                previousPipeline = ProjectPipeline();
                previousLodBias = QualitySettings.lodBias;
                previousAniso = QualitySettings.anisotropicFiltering;
                captured = true;
            }
            activeCopy = asset; tierShadowMax = (tier == CityQualityTier.High ? highAsset : mediumAsset).shadowDistance;
            QualitySettings.renderPipeline = asset;
            QualitySettings.lodBias = tier == CityQualityTier.High ? 1f : .7f;
            // WP9b clarity: anisotropic filtering on the oblique ground and facades (High forced, Medium per texture);
            // FXAA on Medium (no MSAA there), High relies on 4x MSAA from its URP asset.
            QualitySettings.anisotropicFiltering = tier == CityQualityTier.High ? AnisotropicFiltering.ForceEnable : AnisotropicFiltering.Enable;
            var cam = Camera.main;
            if (cam && cam.TryGetComponent<UniversalAdditionalCameraData>(out var data))
                data.antialiasing = tier == CityQualityTier.High ? AntialiasingMode.None : AntialiasingMode.FastApproximateAntialiasing;
            if (Application.isMobilePlatform) Application.targetFrameRate = tier == CityQualityTier.High ? 60 : 30;
            if (!lighting) lighting = CityLightingManager.Instance;
            if (lighting) lighting.SetTierFeatures(sunShadows: tier == CityQualityTier.High, useVignette: tier == CityQualityTier.High);
            ContactShade.Ensure(transform, tier == CityQualityTier.High);
            Current = tier; Applied = true;
            if (remember) PlayerPrefs.SetInt(PrefKey, (int)tier);
            Changed?.Invoke(tier);
        }

        void LateUpdate()
        {
            if (!Applied || !activeCopy) return;
            var rig = CityCameraRig.Instance;
            float want = ShadowFollowsZoom && rig ? Mathf.Clamp(rig.Distance * ShadowZoomFactor, 30f, tierShadowMax) : tierShadowMax;
            if (Mathf.Abs(want - ShadowDistanceNow) < 1f) return;   // no churn while the zoom eases
            ShadowDistanceNow = want; activeCopy.shadowDistance = want;
        }

        public void Toggle() => Apply(Current == CityQualityTier.High ? CityQualityTier.Medium : CityQualityTier.High, true);

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (captured)
            {
                var now = QualitySettings.renderPipeline;
                if (!now || now == runtimeHigh || now == runtimeMedium) QualitySettings.renderPipeline = previousPipeline;   // a newer host may already have set its own
                QualitySettings.anisotropicFiltering = previousAniso;
                QualitySettings.lodBias = previousLodBias;
            }
            if (runtimeHigh) Destroy(runtimeHigh);
            if (runtimeMedium) Destroy(runtimeMedium);
        }
    }
}
