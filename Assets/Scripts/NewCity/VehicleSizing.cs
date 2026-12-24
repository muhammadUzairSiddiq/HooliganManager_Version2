using UnityEngine;

namespace HooliganManager.NewCity
{
    /// <summary>Vehicle classes with a real-world length range (metres, longest horizontal extent).</summary>
    public enum VehicleClass { Car, Van, PoliceCar, Bus, Truck, Unknown }

    /// <summary>
    /// 24 Dec developer: "vehicles vary wildly". One size rule per CLASS for every vehicle model (parked dressing in the editor
    /// builder, moving traffic, police cars/vans, the cab, the crew van): car 4.3-4.6 m (target 4.5), van 5.2-5.5 m (5.35),
    /// police car 4.8 m, bus 11-12 m (11.5), truck 8-10 m (9). A model inside its class range keeps its size; one outside is scaled
    /// uniformly about its pivot to the class target (factor limited to 0.4-2.6). The factor depends on the model only, so every instance
    /// of one model gets the same size. The class comes from the name (Bus, Truck, Van, PoliceCar, Taxi/Car); a model whose name says
    /// nothing is left alone unless it is short enough to be a car. Vehicles never grow with the zoom (NewCityHooligan.VehicleMax = 1).
    /// </summary>
    public static class VehicleSizing
    {
        public const float PoliceCarTarget = 4.8f, Tolerance = .03f;

        public static void Range(VehicleClass c, out float min, out float max, out float target)
        {
            switch (c)
            {
                case VehicleClass.Van: min = 5.2f; max = 5.5f; target = 5.35f; break;
                case VehicleClass.PoliceCar: min = PoliceCarTarget * (1f - Tolerance); max = PoliceCarTarget * (1f + Tolerance); target = PoliceCarTarget; break;
                case VehicleClass.Bus: min = 11f; max = 12f; target = 11.5f; break;
                case VehicleClass.Truck: min = 8f; max = 10f; target = 9f; break;
                default: min = 4.3f; max = 4.6f; target = 4.5f; break;   // Car (and the fallback)
            }
        }

        /// <summary>Class from the model/object name ("Traffic Bus_SingleDeck", "PoliceVan(Clone)", "Car_Saloon_Blue"). Unknown = no keyword.</summary>
        public static VehicleClass Classify(string name)
        {
            string n = (name ?? "").ToLowerInvariant();
            if (n.Contains("bus") && !n.Contains("bush") && !n.Contains("bus_stop") && !n.Contains("busstop")) return VehicleClass.Bus;
            if (n.Contains("truck") || n.Contains("cannon") || n.Contains("lorry")) return VehicleClass.Truck;
            if (n.Contains("policecar") || n.Contains("police car") || n.Contains("police_car")) return VehicleClass.PoliceCar;
            if (n.Contains("van")) return VehicleClass.Van;   // Van_Panel_*, PoliceVan, PoliceRiotVan, CREW VAN
            if (n.Contains("car") || n.Contains("taxi") || n.Contains("cab") || n.Contains("saloon") || n.Contains("hatch") || n.Contains("suv") || n.Contains("estate")) return VehicleClass.Car;
            return VehicleClass.Unknown;
        }

        /// <summary>Scale factor for a model of class <paramref name="c"/> whose longest horizontal extent is <paramref name="length"/> metres (1 = keep).</summary>
        public static float Factor(VehicleClass c, float length)
        {
            if (length < .5f) return 1f;
            if (c == VehicleClass.Unknown) c = length < 5f ? VehicleClass.Car : VehicleClass.Unknown;
            if (c == VehicleClass.Unknown) return 1f;
            Range(c, out float min, out float max, out float target);
            if (length >= min && length <= max) return 1f;
            return Mathf.Clamp(target / length, .4f, 2.6f);
        }

        /// <summary>Longest horizontal extent of all renderers under the object, measured with the object turned to yaw 0 (a yawed car must not read longer), then restored.</summary>
        public static float Length(GameObject go)
        {
            var rs = go.GetComponentsInChildren<Renderer>(); if (rs.Length == 0) return 0f;
            var t = go.transform; var rot = t.rotation; t.rotation = Quaternion.Euler(0f, 0f, 0f);
            var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
            t.rotation = rot;
            return Mathf.Max(b.size.x, b.size.z);
        }

        /// <summary>Scales the vehicle about its pivot to its class length; returns the factor applied (1 = unchanged). Classified by <paramref name="nameHint"/> or the object name.</summary>
        public static float Apply(GameObject go, string nameHint = null)
        {
            float f = Factor(Classify(string.IsNullOrEmpty(nameHint) ? go.name : nameHint), Length(go));
            if (Mathf.Abs(f - 1f) > .001f) go.transform.localScale *= f;
            return f;
        }
    }
}
