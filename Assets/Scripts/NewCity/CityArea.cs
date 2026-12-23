using System.Collections.Generic;
using UnityEngine;

namespace HooliganManager.NewCity
{
    /// <summary>
    /// Root of one area scene. Holds the measured play bounds (XZ, metres, area-local origin),
    /// the camera start point and the lighting preset to use on arrival. The persistent
    /// scene's <see cref="AreaLoader"/> waits for this component before announcing the area ready.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CityArea : MonoBehaviour
    {
        [SerializeField] CityAreaId areaId;
        [Tooltip("Playable ground rectangle in world XZ (centre x, centre z, width, depth).")]
        [SerializeField] Rect groundRect = new Rect(-100, -100, 200, 200);
        [Tooltip("How far inside the ground edge the camera focus may go.")]
        [SerializeField] float cameraEdgeInset = 22f;
        [SerializeField] string cameraStartPointId = "";
        [SerializeField] CityLightingPresetId defaultPreset = CityLightingPresetId.MatchdayDusk;

        public static CityArea Current { get; private set; }
        public static event System.Action<CityArea> Enabled;

        public CityAreaId Id => areaId;
        public string Code => CityAreaCatalog.Get(areaId).Code;
        public string DisplayName => CityAreaCatalog.Get(areaId).DisplayName;
        public Rect GroundRect => groundRect;
        public CityLightingPresetId DefaultPreset => defaultPreset;
        [SerializeField] CityLightingPreset[] presets = new CityLightingPreset[0];
        /// <summary>Day + Matchday Dusk, so modes without the persistent scene (hooligan mode) can light the area.</summary>
        public CityLightingPreset[] Presets => presets;
        public void SetPresets(CityLightingPreset[] all) { presets = all; }
        [SerializeField] UnityEngine.Rendering.RenderPipelineAsset renderAsset;
        /// <summary>New-city High URP asset (MSAA 4x, shadows), so hooligan mode renders like the city framework.</summary>
        public UnityEngine.Rendering.RenderPipelineAsset RenderAsset => renderAsset;
        public void SetRenderAsset(UnityEngine.Rendering.RenderPipelineAsset asset) { renderAsset = asset; }

        /// <summary>19 Dec: depth of the cheap backdrop ring of rooftops built around every area (outside the NavMesh).</summary>
        public const float BackdropDepth = 44f;
        /// <summary>The whole camera frame stays inside this: the ground plus most of the backdrop ring.</summary>
        public Rect ViewRect => new Rect(groundRect.xMin - (BackdropDepth - 12f), groundRect.yMin - (BackdropDepth - 12f), groundRect.width + 2 * (BackdropDepth - 12f), groundRect.height + 2 * (BackdropDepth - 12f));

        /// <summary>Rect the camera focus is clamped to.</summary>
        public Rect CameraRect
        {
            get
            {
                float inset = Mathf.Min(cameraEdgeInset, Mathf.Min(groundRect.width, groundRect.height) * .45f);
                return new Rect(groundRect.xMin + inset, groundRect.yMin + inset, groundRect.width - inset * 2, groundRect.height - inset * 2);
            }
        }

        public Vector3 CameraStart
        {
            get
            {
                var p = CityPointRegistry.Get(cameraStartPointId);
                return p ? p.Position : new Vector3(groundRect.center.x, 0, groundRect.center.y);
            }
        }

        public void Configure(CityAreaId id, Rect ground, float inset, string startPointId, CityLightingPresetId preset)
        {
            areaId = id; groundRect = ground; cameraEdgeInset = inset; cameraStartPointId = startPointId; defaultPreset = preset;
        }

        /// <summary>Every CityPoint authored in this scene (including inactive ones).</summary>
        public List<CityPoint> Points() => new List<CityPoint>(GetComponentsInChildren<CityPoint>(true));

        // 22 Dec: people prefer pavements; roads cost 3x (also in ProjectSettings/NavMeshAreas). Vehicles path on the road mask only.
        void OnEnable()
        {
            UnityEngine.AI.NavMesh.SetAreaCost(3, 3f);
            // 22 Dec (developer: no 3D world text): shop-sign lettering is TextMesh; the boards stay, the letters go
            foreach (var t in GetComponentsInChildren<TextMesh>(true)) if (t.TryGetComponent<MeshRenderer>(out var mr)) mr.enabled = false;
            if (!CityStreamView.Active || !Current) { Current = this; Enabled?.Invoke(this); }   // streaming: the streamer decides which loaded area is current
        }
        void OnDisable() { if (Current == this) Current = null; }
        /// <summary>23 Dec seamless city: several areas can be enabled at once; the streamer marks the one under the camera.</summary>
        internal static void SetCurrent(CityArea a) { if (a && a != Current) { Current = a; Enabled?.Invoke(a); } }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Current = null; Enabled = null; }

#if UNITY_EDITOR
        void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.yellow;
            Gizmos.DrawWireCube(new Vector3(groundRect.center.x, 0, groundRect.center.y), new Vector3(groundRect.width, .1f, groundRect.height));
            var c = CameraRect; Gizmos.color = Color.cyan;
            Gizmos.DrawWireCube(new Vector3(c.center.x, 0, c.center.y), new Vector3(c.width, .1f, c.height));
        }
#endif
    }
}
