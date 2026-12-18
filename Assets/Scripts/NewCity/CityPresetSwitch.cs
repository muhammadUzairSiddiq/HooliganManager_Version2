using System.Collections.Generic;
using UnityEngine;

namespace HooliganManager.NewCity
{
    /// <summary>
    /// Per-area response to the lighting preset in dressed areas.
    /// - Emissive materials (window glass, lamp heads and police light bars, floodlight heads) are
    ///   swapped for runtime copies, so the assets are never edited. Their emission is scaled per
    ///   preset, so lamps and blue lights bloom at Matchday Dusk.
    /// - Objects shown only at dusk (lamp light pools).
    /// - A baked reflection cubemap per preset.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CityPresetSwitch : MonoBehaviour
    {
        static readonly List<CityPresetSwitch> active = new List<CityPresetSwitch>();
        static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        [SerializeField] Material windowGlass;
        [Tooltip("Other emissive materials and their emission multiplier (x = Day, y = Matchday Dusk).")]
        [SerializeField] Material[] glow = new Material[0];
        [SerializeField] Vector2[] glowDayDusk = new Vector2[0];
        [SerializeField] GameObject[] duskOnly = new GameObject[0];
        [SerializeField] ReflectionProbe probe;
        [SerializeField] Texture dayReflection, duskReflection;

        readonly List<(Material copy, Color baseColor, int index)> copies = new List<(Material, Color, int)>();
        public bool GlassSwapped => copies.Count > 0 && copies[0].index < 0;

        public void Configure(Material glass, Material[] glowMaterials, Vector2[] glowMultipliers, GameObject[] onlyAtDusk,
            ReflectionProbe reflection, Texture day, Texture dusk)
        {
            windowGlass = glass; glow = glowMaterials; glowDayDusk = glowMultipliers; duskOnly = onlyAtDusk;
            probe = reflection; dayReflection = day; duskReflection = dusk;
        }

        void OnEnable()
        {
            active.Add(this);
            SwapMaterials();
            var lighting = CityLightingManager.Instance;
            if (lighting && lighting.Current) Apply(lighting.Current);
        }

        void OnDisable()
        {
            active.Remove(this);
            foreach (var c in copies) if (c.copy) Destroy(c.copy);
            copies.Clear();
        }

        public static void ApplyAll(CityLightingPreset preset)
        {
            foreach (var s in active) if (s) s.Apply(preset);
        }

        void SwapMaterials()
        {
            if (copies.Count > 0 || !Application.isPlaying) return;
            var map = new Dictionary<Material, Material>();
            void Add(Material source, int index, float authoredScale)
            {
                if (!source || map.ContainsKey(source) || !source.HasProperty(EmissionColorId)) return;
                var copy = new Material(source) { name = source.name + " (runtime)" };
                map[source] = copy;
                copies.Add((copy, source.GetColor(EmissionColorId) / Mathf.Max(.01f, authoredScale), index));
            }
            Add(windowGlass, -1, .7f);    // glass is authored at the Day glow: warm (1, .8, .55) x 0.7; dusk keeps its 2.6 multiplier
            for (int i = 0; i < glow.Length; i++) Add(glow[i], i, 1f);
            if (map.Count == 0) return;
            foreach (var r in GetComponentsInChildren<Renderer>(true))
            {
                var mats = r.sharedMaterials;
                bool hit = false;
                for (int i = 0; i < mats.Length; i++)
                    if (mats[i] && map.TryGetValue(mats[i], out var copy)) { mats[i] = copy; hit = true; }
                if (hit) r.sharedMaterials = mats;
            }
        }

        public void Apply(CityLightingPreset preset)
        {
            if (!preset) return;
            bool dusk = preset.id == CityLightingPresetId.MatchdayDusk;
            foreach (var go in duskOnly) if (go) go.SetActive(dusk);
            foreach (var c in copies)
            {
                float k = c.index < 0 ? preset.windowGlow
                    : c.index < glowDayDusk.Length ? (dusk ? glowDayDusk[c.index].y : glowDayDusk[c.index].x) : 1f;
                c.copy.SetColor(EmissionColorId, c.baseColor * k);
            }
            if (probe)
            {
                var cube = dusk ? duskReflection : dayReflection;
                if (cube) probe.customBakedTexture = cube;
            }
        }
    }
}
