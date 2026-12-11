using System.Collections.Generic;
using UnityEngine;

namespace HooliganManager.NewCity
{
    /// <summary>
    /// Per-area response to the lighting preset in dressed areas: window glass glow (a runtime
    /// copy of the glass material, so the asset is never edited), objects shown only at Matchday
    /// Dusk (lamp light pools) and a baked reflection cubemap per preset.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CityPresetSwitch : MonoBehaviour
    {
        static readonly List<CityPresetSwitch> active = new List<CityPresetSwitch>();
        static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        [SerializeField] Material windowGlass;
        [SerializeField] GameObject[] duskOnly = new GameObject[0];
        [SerializeField] ReflectionProbe probe;
        [SerializeField] Texture dayReflection, duskReflection;

        Material runtimeGlass;
        Color glassBase = Color.white;
        public bool GlassSwapped => runtimeGlass;

        public void Configure(Material glass, GameObject[] onlyAtDusk, ReflectionProbe reflection, Texture day, Texture dusk)
        {
            windowGlass = glass; duskOnly = onlyAtDusk; probe = reflection; dayReflection = day; duskReflection = dusk;
        }

        void OnEnable()
        {
            active.Add(this);
            SwapGlass();
            var lighting = CityLightingManager.Instance;
            if (lighting && lighting.Current) Apply(lighting.Current);
        }

        void OnDisable()
        {
            active.Remove(this);
            if (runtimeGlass) Destroy(runtimeGlass);
        }

        public static void ApplyAll(CityLightingPreset preset)
        {
            foreach (var s in active) if (s) s.Apply(preset);
        }

        void SwapGlass()
        {
            if (!windowGlass || runtimeGlass || !Application.isPlaying) return;
            runtimeGlass = new Material(windowGlass) { name = windowGlass.name + " (runtime)" };
            if (windowGlass.HasProperty(EmissionColorId)) glassBase = windowGlass.GetColor(EmissionColorId) / Mathf.Max(.01f, .35f);
            foreach (var r in GetComponentsInChildren<Renderer>(true))
            {
                var mats = r.sharedMaterials;
                bool hit = false;
                for (int i = 0; i < mats.Length; i++)
                    if (mats[i] == windowGlass) { mats[i] = runtimeGlass; hit = true; }
                if (hit) r.sharedMaterials = mats;
            }
        }

        public void Apply(CityLightingPreset preset)
        {
            if (!preset) return;
            bool dusk = preset.id == CityLightingPresetId.MatchdayDusk;
            foreach (var go in duskOnly) if (go) go.SetActive(dusk);
            if (runtimeGlass && runtimeGlass.HasProperty(EmissionColorId))
                runtimeGlass.SetColor(EmissionColorId, glassBase * preset.windowGlow);
            if (probe)
            {
                var cube = dusk ? duskReflection : dayReflection;
                if (cube) probe.customBakedTexture = cube;
            }
        }
    }
}
