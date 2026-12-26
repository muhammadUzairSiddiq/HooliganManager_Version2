using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace HooliganManager
{
    /// <summary>
    /// 23 Dec (perf-lane): the mobile render budget per tier, in ONE place. MobileQualityTier.Apply calls Apply(tier, urp).
    /// Low: no shadows from point/spot lights, only the nearest 4 realtime lamp lights stay on, 24 fully meshed people, 60 % of the traffic cars, 2 skin weights.
    /// Realtime lights that are baked (bakingOutput: Baked) are never touched. Device builds only (the editor keeps the assets untouched).
    /// </summary>
    public static class MobileRenderBudget
    {
        public struct Budget { public int crowdMeshPeople, nearestLights, perObjectLights; public float trafficScale; public bool lightShadows; public SkinWeights skin; }

        public static Budget For(MobileQualityTier.Tier t)
        {
            switch (t)
            {
                case MobileQualityTier.Tier.Low: return new Budget { crowdMeshPeople = 24, nearestLights = 4, perObjectLights = 2, trafficScale = .6f, lightShadows = false, skin = SkinWeights.TwoBones };
                case MobileQualityTier.Tier.High: return new Budget { crowdMeshPeople = 48, nearestLights = 16, perObjectLights = 4, trafficScale = 1f, lightShadows = true, skin = SkinWeights.FourBones };
                default: return new Budget { crowdMeshPeople = 36, nearestLights = 8, perObjectLights = 3, trafficScale = .8f, lightShadows = false, skin = SkinWeights.TwoBones };
            }
        }

        public static Budget Current { get; private set; } = For(MobileQualityTier.Tier.Mid);

        public static void Apply(MobileQualityTier.Tier t, UniversalRenderPipelineAsset urp)
        {
            var b = Current = For(t);
            QualitySettings.skinWeights = b.skin;   // GPU skinning is on in Player Settings (gpuSkinning: 1); Low skins with 2 bones, the WP6b meshes are authored for 2
            NewCity.CityCrowd.MeshPeopleCap = b.crowdMeshPeople;
            NewCity.CityTraffic.CarScale = b.trafficScale;
            if (urp != null)
            {
                MobileQualityTier.SetUrpField(urp, "m_AdditionalLightsPerObjectLimit", b.perObjectLights);
                MobileQualityTier.SetUrpField(urp, "m_AdditionalLightShadowsSupported", b.lightShadows);
            }
            if (Application.isPlaying && !Application.isEditor) LightLimiter.Ensure();
        }

        /// <summary>Keeps only the nearest N realtime point/spot lights (to the camera) enabled and removes their shadows when the tier says so. Rescans every 3 s, re-ranks every 0.5 s.</summary>
        sealed class LightLimiter : MonoBehaviour
        {
            static LightLimiter instance;
            readonly List<Light> lights = new List<Light>(); readonly HashSet<Light> offByUs = new HashSet<Light>();
            float nextScan, nextRank;

            public static void Ensure()
            {
                if (instance) return;
                var go = new GameObject("MobileLightLimiter"); DontDestroyOnLoad(go); instance = go.AddComponent<LightLimiter>();
            }

            /// <summary>Light.lightmapBakeType exists only in the editor; bakingOutput is the player-safe source.</summary>
            static bool IsBaked(Light l) { var o = l.bakingOutput; return o.isBaked && o.lightmapBakeType == LightmapBakeType.Baked; }

            void Update()
            {
                if (Time.unscaledTime < nextRank) return; nextRank = Time.unscaledTime + .5f;
                var b = Current; var cam = Camera.main; if (!cam) return;
                if (Time.unscaledTime >= nextScan)
                {
                    nextScan = Time.unscaledTime + 3f; lights.Clear();
                    foreach (var l in FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                        if (l.type != LightType.Directional && !IsBaked(l)) lights.Add(l);
                }
                var p = NewCity.CityStreamView.Active ? NewCity.CityStreamView.Focus : cam.transform.position;
                lights.RemoveAll(l => !l);
                lights.Sort((x, y) => (x.transform.position - p).sqrMagnitude.CompareTo((y.transform.position - p).sqrMagnitude));
                for (int i = 0; i < lights.Count; i++)
                {
                    var l = lights[i];
                    if (!b.lightShadows && l.shadows != LightShadows.None) l.shadows = LightShadows.None;
                    bool keep = i < b.nearestLights;
                    if (keep) { if (offByUs.Remove(l)) l.enabled = true; }
                    else if (l.enabled) { l.enabled = false; offByUs.Add(l); }
                }
            }
        }
    }
}
