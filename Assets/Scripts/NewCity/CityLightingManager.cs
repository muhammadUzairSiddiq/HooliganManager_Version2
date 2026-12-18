using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace HooliganManager.NewCity
{
    /// <summary>Applies a lighting preset to the persistent sun, RenderSettings and the global volume.</summary>
    [DisallowMultipleComponent]
    public sealed class CityLightingManager : MonoBehaviour
    {
        static readonly int DuskId = Shader.PropertyToID("_HM_CityDusk");
        static readonly int WetnessId = Shader.PropertyToID("_HC_Wetness");

        [SerializeField] Light sun;
        [SerializeField] Volume globalVolume;
        [SerializeField] Camera targetCamera;
        [SerializeField] CityLightingPreset[] presets = new CityLightingPreset[0];
        [SerializeField] CityLightingPresetId startPreset = CityLightingPresetId.MatchdayDusk;
        const string PrefKey = "HM.NewCity.LightingPreset.v3";   // v3 (19 Dec): the original Matchday Dusk evening is the default again; Day is the option
        /// <summary>WP9b (16 Dec, developer): Day matched to police_ref_1..6 is the main look in every area and mode; Dusk stays a player
        /// option (HUD toggle), remembered here. Scene-serialised start/area presets no longer decide it.</summary>
        public static CityLightingPresetId Preferred => (CityLightingPresetId)PlayerPrefs.GetInt(PrefKey, (int)CityLightingPresetId.MatchdayDusk);

        public static CityLightingManager Instance { get; private set; }
        public CityLightingPreset Current { get; private set; }
        public Light Sun => sun;
        public Volume GlobalVolume => globalVolume;
        public event Action<CityLightingPreset> Changed;

        bool realtimeShadows = true, vignette = true;
        VolumeProfile runtimeProfile;
        public bool VignetteActive => runtimeProfile && runtimeProfile.TryGet(out Vignette v) && v.active;

        public void Configure(Light sunLight, Volume volume, Camera cam, CityLightingPreset[] all)
        { sun = sunLight; globalVolume = volume; targetCamera = cam; presets = all; }

        void Awake() { Instance = this; }
        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (runtimeProfile) Destroy(runtimeProfile);
        }
        void Start() { if (!Current) Apply(Preferred); }

        public CityLightingPreset Find(CityLightingPresetId id)
        {
            foreach (var p in presets) if (p && p.id == id) return p;
            return null;
        }

        public bool Apply(CityLightingPresetId id)
        {
            var preset = Find(id);
            if (!preset) { Debug.LogWarning("[CityLighting] Missing preset " + id, this); return false; }
            Apply(preset);
            return true;
        }

        public void Toggle()
        {
            var next = Current && Current.id == CityLightingPresetId.Day ? CityLightingPresetId.MatchdayDusk : CityLightingPresetId.Day;
            PlayerPrefs.SetInt(PrefKey, (int)next);
            Apply(next);
        }

        /// <summary>Called by the quality tier: Medium drops the realtime sun shadow and the vignette.</summary>
        public void SetTierFeatures(bool sunShadows, bool useVignette)
        {
            realtimeShadows = sunShadows; vignette = useVignette;
            if (Current) Apply(Current);
        }

        public void Apply(CityLightingPreset preset)
        {
            if (!preset) return;
            Current = preset;
            if (sun)
            {
                sun.type = LightType.Directional;
                sun.transform.rotation = Quaternion.Euler(preset.sunPitchYaw.x, preset.sunPitchYaw.y, 0);
                sun.color = preset.sunColor;
                sun.intensity = preset.sunIntensity;
                sun.shadows = realtimeShadows ? LightShadows.Soft : LightShadows.None;
                sun.shadowStrength = preset.shadowStrength;
                RenderSettings.sun = sun;
            }
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = preset.skyColor;
            RenderSettings.ambientEquatorColor = preset.equatorColor;
            RenderSettings.ambientGroundColor = preset.groundColor;
            RenderSettings.fog = preset.fog;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = preset.fogColor;
            RenderSettings.fogStartDistance = preset.fogStart;
            RenderSettings.fogEndDistance = preset.fogEnd;
            if (targetCamera)
            {
                targetCamera.clearFlags = CameraClearFlags.SolidColor;
                targetCamera.backgroundColor = preset.background;
            }
            if (globalVolume && preset.volume)
            {
                // Work on a runtime deep copy so the tier switch never edits the profile asset.
                var old = runtimeProfile;
                globalVolume.sharedProfile = preset.volume;
                globalVolume.profile = null;
                runtimeProfile = globalVolume.profile;
                if (runtimeProfile.TryGet(out Vignette v)) v.active = vignette;
                if (old) Destroy(old);
            }
            Shader.SetGlobalFloat(DuskId, preset.duskBlend);
            Shader.SetGlobalFloat(WetnessId, preset.wetness);
            CityPresetSwitch.ApplyAll(preset);
            Changed?.Invoke(preset);
        }
    }
}
