using UnityEngine;
using UnityEngine.AI;

namespace HooliganManager.NewCity
{
    /// <summary>
    /// 23 Dec (developer: the police car sometimes flies). Keeps a driven vehicle on the road: each frame the host stands on the
    /// NavMesh road height (never more than 0.3 m above it), is level (no pitch/roll), and the visible "... model" child rests on
    /// that surface whatever the zoom display scale or an area offset did to it. Add it to any vehicle host with a model child.
    /// </summary>
    public sealed class VehicleGrounding : MonoBehaviour
    {
        public const float MaxAbove = .3f;
        Transform model; Renderer[] renderers; float nextSearch;

        /// <summary>Largest height of the lowest model point above the road surface under the host (playtest assert, target below 0.5).</summary>
        public float Clearance { get; private set; }

        /// <summary>
        /// Playtest assert helper: the highest vehicle (grounded patrol/recovery cars and every "Traffic ..." car) above the NavMesh/ground
        /// under it. Pass when <paramref name="worst"/> is at most 0.5 m. Call from wp10-a1 / wp9-matchday and fail the run on false.
        /// </summary>
        public static bool Audit(out float worst, out string who)
        {
            float w = 0f; string wn = null; int n = 0;
            void Check(Transform t)
            {
                var rs = t.GetComponentsInChildren<Renderer>(); if (rs.Length == 0) return;
                float low = float.MaxValue; foreach (var r in rs) if (r.enabled && !(r is ParticleSystemRenderer) && !(r is LineRenderer)) low = Mathf.Min(low, r.bounds.min.y);
                if (low == float.MaxValue) return;
                float ground = NavMesh.SamplePosition(t.position, out var h, 3f, NavMesh.AllAreas) ? h.position.y : 0f; n++;
                if (low - ground > w) { w = low - ground; wn = t.name; }
            }
            foreach (var g in FindObjectsByType<VehicleGrounding>(FindObjectsSortMode.None)) Check(g.transform);
            foreach (var c in FindObjectsByType<CityTraffic>(FindObjectsSortMode.None)) foreach (Transform t in c.transform) if (t.name.StartsWith("Traffic ")) Check(t);
            worst = w; who = wn; Debug.Log($"[VehicleAudit] {n} vehicles, highest {w:0.00} m above the ground ({wn})");
            return worst <= .5f;
        }

        void LateUpdate()
        {
            var p = transform.position;
            if (NavMesh.SamplePosition(p, out var road, 3f, NavMesh.AllAreas) && Mathf.Abs(p.y - road.position.y) > .01f) { p.y = road.position.y; transform.position = p; }
            var e = transform.eulerAngles;
            if (Mathf.Abs(Mathf.DeltaAngle(e.x, 0)) > .5f || Mathf.Abs(Mathf.DeltaAngle(e.z, 0)) > .5f) transform.rotation = Quaternion.Euler(0, e.y, 0);
            if (!model)
            {
                if (Time.unscaledTime < nextSearch) return; nextSearch = Time.unscaledTime + 1f;
                foreach (Transform c in transform) if (c.name.EndsWith(" model") || c.name.EndsWith("model")) { model = c; renderers = c.GetComponentsInChildren<Renderer>(); break; }
                if (!model) return;
            }
            float low = float.MaxValue;
            foreach (var r in renderers) if (r && r.enabled && !(r is ParticleSystemRenderer) && !(r is LineRenderer) && !(r is TrailRenderer)) low = Mathf.Min(low, r.bounds.min.y);
            if (low == float.MaxValue) return;
            float dy = transform.position.y + .05f - low;
            if (Mathf.Abs(dy) > .02f) model.position += Vector3.up * dy;
            Clearance = Mathf.Max(0f, low + dy - transform.position.y);
        }
    }
}
