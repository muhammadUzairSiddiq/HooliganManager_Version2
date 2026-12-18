using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace HooliganManager.NewCity
{
    public enum CityLightingPresetId { Day = 0, MatchdayDusk = 1 }

    /// <summary>
    /// One switchable lighting profile (City_Layout_Design.md section 7): sun, ambient, fog and a
    /// post-processing volume profile. Baked lightmap sets per preset arrive with the dressed areas.
    /// </summary>
    [CreateAssetMenu(menuName = "Hooligan/New City/Lighting Preset", fileName = "LightingPreset")]
    public sealed class CityLightingPreset : ScriptableObject
    {
        public CityLightingPresetId id;
        [Header("Sun")]
        public Vector2 sunPitchYaw = new Vector2(42, 215);
        public Color sunColor = new Color(1f, .93f, .82f);
        public float sunIntensity = 1.6f;
        [Range(0, 1)] public float shadowStrength = .75f;
        [Header("Ambient (trilight)")]
        public Color skyColor = new Color(.62f, .7f, .82f);
        public Color equatorColor = new Color(.6f, .58f, .54f);
        public Color groundColor = new Color(.32f, .3f, .28f);
        [Header("Fog (linear)")]
        public bool fog = true;
        public Color fogColor = new Color(.74f, .78f, .84f);
        public float fogStart = 120, fogEnd = 420;
        [Header("Camera background and post")]
        public Color background = new Color(.66f, .74f, .84f);
        public VolumeProfile volume;
        [Tooltip("0 = day, 1 = dusk. Shader global _HM_CityDusk for lamp/window emission materials.")]
        [Range(0, 1)] public float duskBlend;
        [Header("Dressed areas (WP3 HC_Lit materials)")]
        [Tooltip("Shader global _HC_Wetness: wet asphalt and pavement (Matchday Dusk about 0.7).")]
        [Range(0, 1)] public float wetness;
        [Tooltip("Window glass emission multiplier (M_Window_Glass is warm (1, .8, .55) x 0.7 by day).")]
        public float windowGlow = .35f;
    }
}
