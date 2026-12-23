using UnityEngine;

namespace HooliganManager.NewCity
{
    /// <summary>
    /// 23 Dec seamless city: where each area sits in the shared world. Area scenes are BAKED at these offsets (static batching,
    /// the NavMesh and the serialized world vectors cannot be moved at runtime), so every area's CityPoints, ground rect and
    /// NavMesh are already in world space. A1 stays at the origin (Home code and tutorials use A1 coordinates).
    /// Plus-shaped layout: A2 east, A3 north, A4 south of A1; the ground rects touch exactly on their shared edge.
    /// </summary>
    public static class CityWorldLayout
    {
        /// <summary>World offset (XZ) of the area centre; NaN when the area is not part of the streamed city.</summary>
        public static Vector2 Offset(CityAreaId id)
        {
            switch (id)
            {
                case CityAreaId.A1_MarketStreet: return Vector2.zero;
                case CityAreaId.A2_StadiumQuarter: return new Vector2(250f, 0f);
                case CityAreaId.A3_CivicSquare: return new Vector2(0f, 190f);
                case CityAreaId.A4_RailwayStationYard: return new Vector2(0f, -180f);
                default: return new Vector2(float.NaN, float.NaN);
            }
        }

        public static bool Streamed(CityAreaId id) => !float.IsNaN(Offset(id).x);

        /// <summary>Ground rect in world XZ (x,y = min corner), from the catalogue sizes (they equal the baked groundRects).</summary>
        public static Rect Ground(CityAreaId id)
        {
            var s = CityAreaCatalog.Get(id).Size; var o = Offset(id);
            return new Rect(o.x - s.x * .5f, o.y - s.y * .5f, s.x, s.y);
        }

        public static Rect Grow(Rect r, float m) => new Rect(r.xMin - m, r.yMin - m, r.width + 2 * m, r.height + 2 * m);

        public static bool Contains(Rect r, Vector3 p) => p.x >= r.xMin && p.x <= r.xMax && p.z >= r.yMin && p.z <= r.yMax;

        /// <summary>True when the two ground rects share an edge (within 1 m).</summary>
        public static bool Touch(Rect a, Rect b, out Vector2 from, out Vector2 to, out Vector2 normalAtoB)
        {
            from = to = normalAtoB = default;
            const float eps = 1f;
            float zLo = Mathf.Max(a.yMin, b.yMin), zHi = Mathf.Min(a.yMax, b.yMax);
            float xLo = Mathf.Max(a.xMin, b.xMin), xHi = Mathf.Min(a.xMax, b.xMax);
            if (zHi - zLo > 2f && Mathf.Abs(a.xMax - b.xMin) < eps) { from = new Vector2(a.xMax, zLo); to = new Vector2(a.xMax, zHi); normalAtoB = Vector2.right; return true; }
            if (zHi - zLo > 2f && Mathf.Abs(b.xMax - a.xMin) < eps) { from = new Vector2(a.xMin, zLo); to = new Vector2(a.xMin, zHi); normalAtoB = Vector2.left; return true; }
            if (xHi - xLo > 2f && Mathf.Abs(a.yMax - b.yMin) < eps) { from = new Vector2(xLo, a.yMax); to = new Vector2(xHi, a.yMax); normalAtoB = Vector2.up; return true; }
            if (xHi - xLo > 2f && Mathf.Abs(b.yMax - a.yMin) < eps) { from = new Vector2(xLo, a.yMin); to = new Vector2(xHi, a.yMin); normalAtoB = Vector2.down; return true; }
            return false;
        }
    }

    /// <summary>Cheap "is this area near the camera" test used by crowd, traffic and unit throttles.</summary>
    public static class CityStreamView
    {
        /// <summary>True while a streamer runs (more than one area can be loaded, so far areas may sleep).</summary>
        public static bool Active;
        public static Vector3 Focus;

        public static bool InView(CityArea area, float margin = 90f)
        {
            if (!Active || !area) return true;
            // 23 Dec: the baked groundRect is world space only after stream-layout:apply; accept either it or the catalogue world rect so a not-yet-baked or local rect never puts the area to sleep
            if (CityWorldLayout.Contains(CityWorldLayout.Grow(area.GroundRect, margin), Focus)) return true;
            return CityWorldLayout.Streamed(area.Id) && CityWorldLayout.Contains(CityWorldLayout.Grow(CityWorldLayout.Ground(area.Id), margin), Focus);
        }

        /// <summary>Distance from the camera focus to a point on the ground plane.</summary>
        public static float FocusDistance(Vector3 p)
        {
            float dx = p.x - Focus.x, dz = p.z - Focus.z; return Mathf.Sqrt(dx * dx + dz * dz);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() { Active = false; Focus = default; }
    }
}
