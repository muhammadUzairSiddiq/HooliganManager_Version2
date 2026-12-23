using UnityEngine;

namespace HooliganManager.NewCity
{
    /// <summary>
    /// 23 Dec (developer: some old civilian cars are about half the police car). One rule for every civilian car model (parked
    /// dressing in the editor builder, moving traffic at runtime): a car shorter than <see cref="MinLength"/> is scaled up
    /// uniformly to <see cref="TargetLength"/> (a typical car, a little under the 5.2 m police car). Longer models (vans, buses)
    /// keep their size. The factor depends on the model only, so every instance of one model gets the same size.
    /// </summary>
    public static class VehicleSizing
    {
        public const float MinLength = 4.3f, TargetLength = 4.7f, MaxFactor = 2.4f;

        /// <summary>Scale factor for a car whose longest horizontal extent is <paramref name="length"/> metres.</summary>
        public static float Factor(float length)
        {
            if (length < .5f || length >= MinLength) return 1f;
            return Mathf.Min(MaxFactor, TargetLength / length);
        }

        /// <summary>Longest horizontal extent of all renderers under the object (world space).</summary>
        public static float Length(GameObject go)
        {
            var rs = go.GetComponentsInChildren<Renderer>(); if (rs.Length == 0) return 0f;
            var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
            return Mathf.Max(b.size.x, b.size.z);
        }

        /// <summary>Scales the car about its pivot to the realistic length; returns the factor applied.</summary>
        public static float Apply(GameObject go)
        {
            float f = Factor(Length(go));
            if (f > 1.001f) go.transform.localScale *= f;
            return f;
        }
    }
}
