using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Splines;

namespace HooliganManager.NewCity
{
    /// <summary>What an authored gameplay point is for. Values are explicit so scenes stay stable.</summary>
    public enum CityPointType
    {
        HQ = 0, Corner = 1, Gate = 2, Pub = 3, Shop = 4, SpawnLane = 5, PoliceBay = 6, Extraction = 7,
        CrowdRoute = 8, Stable = 9, Custody = 10, Yard = 11, FanZone = 12, Turnstile = 13, BarrierLine = 14,
        Holding = 15, Platform = 16, LevelCrossing = 17, TaxiRank = 18, BusStop = 19, Landmark = 20,
        Arrival = 21, PoliceStation = 22, Briefing = 23, RaidTarget = 24, GuardPost = 25, AwayEnd = 26,
        Square = 27, CameraStart = 28,
    }

    /// <summary>
    /// A named gameplay point authored in an area scene (City_Layout_Design.md section 4:
    /// "gameplay points are authored, not found"). Systems look points up by id through
    /// <see cref="CityPointRegistry"/>; nothing searches the scene by object name.
    /// A point of type CrowdRoute carries a Unity Spline on the same GameObject.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CityPoint : MonoBehaviour
    {
        [SerializeField] string id = "A0.Point";
        [SerializeField] CityPointType type;
        [SerializeField] string displayName = "";
        [Tooltip("Gameplay radius in metres (hold zone, gate mouth, bay size).")]
        [SerializeField] float radius = 4f;
        [Tooltip("Optional footprint in metres for zones and barrier lines (x = length along local X).")]
        [SerializeField] Vector3 extent;
        [Tooltip("Ids of related points (route ends, a gate's turnstiles, an HQ's yards).")]
        [SerializeField] string[] links = new string[0];

        public string Id => id;
        public CityPointType Type => type;
        public string DisplayName => string.IsNullOrEmpty(displayName) ? id : displayName;
        public float Radius => radius;
        public Vector3 Extent => extent;
        public IReadOnlyList<string> Links => links;
        public Vector3 Position => transform.position;
        public CityArea Area => GetComponentInParent<CityArea>();
        public SplineContainer Spline => type == CityPointType.CrowdRoute ? GetComponent<SplineContainer>() : null;

        /// <summary>Used by editor builders; runtime code never renames points.</summary>
        public void Configure(string pointId, CityPointType pointType, string name, float zoneRadius, Vector3 zoneExtent, params string[] related)
        {
            id = pointId; type = pointType; displayName = name; radius = zoneRadius; extent = zoneExtent;
            links = related ?? new string[0];
        }

        /// <summary>World position along a crowd route, t in 0..1. Falls back to the point itself.</summary>
        public Vector3 RoutePosition(float t)
        {
            var spline = Spline;
            if (!spline || spline.Spline == null || spline.Spline.Count < 2) return transform.position;
            return (Vector3)spline.EvaluatePosition(Mathf.Clamp01(t));
        }

        void OnEnable() => CityPointRegistry.Register(this);
        void OnDisable() => CityPointRegistry.Unregister(this);

#if UNITY_EDITOR
        void OnDrawGizmos()
        {
            Gizmos.color = type == CityPointType.Corner ? new Color(1f, .3f, .2f) :
                type == CityPointType.SpawnLane ? new Color(1f, .8f, .1f) :
                type == CityPointType.PoliceBay || type == CityPointType.PoliceStation ? new Color(.2f, .5f, 1f) :
                new Color(.2f, 1f, .5f);
            Gizmos.DrawWireSphere(transform.position + Vector3.up * .1f, Mathf.Max(.5f, radius));
        }
#endif
    }

    /// <summary>Id lookup for every CityPoint in the loaded area. Static, so it works across additive scenes.</summary>
    public static class CityPointRegistry
    {
        static readonly Dictionary<string, CityPoint> points = new Dictionary<string, CityPoint>();
        static readonly List<string> duplicates = new List<string>();

        public static event System.Action<CityPoint> Registered;
        public static event System.Action<CityPoint> Unregistered;

        public static int Count => points.Count;
        public static IEnumerable<CityPoint> All => points.Values;
        /// <summary>Ids that were registered twice since the last clear (a scene authoring error).</summary>
        public static IReadOnlyList<string> Duplicates => duplicates;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { points.Clear(); duplicates.Clear(); Registered = null; Unregistered = null; }

        internal static void Register(CityPoint point)
        {
            if (!point || string.IsNullOrEmpty(point.Id)) return;
            if (points.TryGetValue(point.Id, out var existing) && existing && existing != point)
            {
                duplicates.Add(point.Id);
                Debug.LogWarning($"[CityPointRegistry] Duplicate id {point.Id} on {point.name}; keeping {existing.name}.", point);
                return;
            }
            points[point.Id] = point;
            Registered?.Invoke(point);
        }

        internal static void Unregister(CityPoint point)
        {
            if (!point || string.IsNullOrEmpty(point.Id)) return;
            if (points.TryGetValue(point.Id, out var existing) && existing == point)
            {
                points.Remove(point.Id);
                Unregistered?.Invoke(point);
            }
        }

        public static CityPoint Get(string id) => id != null && points.TryGetValue(id, out var p) ? p : null;
        public static bool TryGet(string id, out CityPoint point) { point = Get(id); return point; }

        public static List<CityPoint> OfType(CityPointType type)
        {
            var list = new List<CityPoint>();
            foreach (var p in points.Values) if (p && p.Type == type) list.Add(p);
            list.Sort((a, b) => string.CompareOrdinal(a.Id, b.Id));
            return list;
        }

        public static void ClearDuplicateLog() => duplicates.Clear();
    }
}
