using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace HooliganManager.NewCity
{
    /// <summary>
    /// WP9b strict navigation rule: nobody walks through a building, wall, fence or parked car. The solids are the
    /// greybox Buildings/Fences colliders plus the "Nav Blockers" boxes the builder fits to every kit building module,
    /// prop, stadium piece and parked car (colliders disabled after the bake, kept as volumes for these tests).
    /// </summary>
    public static class NavIntegrity
    {
        public struct Solid
        {
            public string name; public Matrix4x4 toLocal; public Bounds local;
            public bool Contains(Vector3 world, float inset)
            {
                var p = toLocal.MultiplyPoint3x4(world);
                var e = local.extents; var c = local.center;
                // inset is in metres; local space may be scaled, so convert per axis
                var s = new Vector3(toLocal.GetColumn(0).magnitude, toLocal.GetColumn(1).magnitude, toLocal.GetColumn(2).magnitude);
                return Mathf.Abs(p.x - c.x) < e.x - inset * s.x && Mathf.Abs(p.z - c.z) < e.z - inset * s.z
                    && p.y > c.y - e.y - .3f * s.y && p.y < c.y + e.y;
            }
        }

        public static readonly string[] SolidRoots = { "Buildings", "Fences", "Nav Blockers" };

        public static List<Solid> Solids(Transform areaRoot)
        {
            var list = new List<Solid>();
            if (!areaRoot) return list;
            foreach (var rootName in SolidRoots)
            {
                var root = areaRoot.Find(rootName); if (!root) continue;
                foreach (var col in root.GetComponentsInChildren<Collider>(true))
                {
                    if (!col.gameObject.activeInHierarchy) continue;
                    Bounds local; Matrix4x4 m;
                    if (col is BoxCollider box) { local = new Bounds(box.center, box.size); m = col.transform.worldToLocalMatrix; }
                    else { local = col.bounds; m = Matrix4x4.identity; if (!col.enabled) continue; }
                    if (local.size.x <= 0 || local.size.z <= 0) continue;
                    list.Add(new Solid { name = col.name, toLocal = m, local = local });
                }
            }
            return list;
        }

        const int RoadMask = 1 << 3;   // the area the builder bakes the carriageway with (cost 3)
        static NavMeshPath openPath;

        /// <summary>
        /// 25 Dec: the blocks have closed back yards with their own scrap of NavMesh. Whole firms were placed in them: nobody could reach
        /// them, and they ran on the spot against the wall. Returns the point itself when it can reach the nearest road, else the pavement
        /// beside that road. Cheap: from a yard the search ends inside the yard, from a street the road is a few metres away.
        /// </summary>
        public static Vector3 StreetSide(Vector3 point)
        {
            if (!NavMesh.SamplePosition(point, out var here, 10f, NavMesh.AllAreas)) return point;
            if ((here.mask & RoadMask) != 0 || !NavMesh.SamplePosition(here.position, out var road, 45f, RoadMask)) return here.position;
            openPath ??= new NavMeshPath();
            if (NavMesh.CalculatePath(here.position, road.position, NavMesh.AllAreas, openPath) && openPath.status == NavMeshPathStatus.PathComplete) return here.position;
            if (NavMesh.SamplePosition(road.position + (here.position - road.position).normalized * 2f, out var kerb, 2.5f, NavMesh.AllAreas & ~RoadMask)
                && NavMesh.CalculatePath(kerb.position, road.position, NavMesh.AllAreas, openPath) && openPath.status == NavMeshPathStatus.PathComplete) return kerb.position;
            return road.position;
        }

        /// <summary>(a) Samples each solid's footprint (inset) on a 1.5 m grid; returns how many points have NavMesh under them.</summary>
        public static int NavMeshInside(List<Solid> solids, out int samples, out string worst, float inset = .7f)
        {
            int bad = 0; samples = 0; worst = null;
            var worstCount = new Dictionary<string, int>();
            foreach (var s in solids)
            {
                var m = s.toLocal.inverse; var c = s.local.center; var e = s.local.extents;
                var sx = m.GetColumn(0).magnitude; var sz = m.GetColumn(2).magnitude;
                float wx = e.x * sx - inset, wz = e.z * sz - inset;
                if (wx <= 0 || wz <= 0) continue;
                int nx = Mathf.Clamp(Mathf.CeilToInt(wx * 2 / 1.5f), 1, 24), nz = Mathf.Clamp(Mathf.CeilToInt(wz * 2 / 1.5f), 1, 24);
                for (int i = 0; i <= nx; i++)
                    for (int k = 0; k <= nz; k++)
                    {
                        var lp = new Vector3(c.x + (-wx + 2 * wx * i / nx) / sx, c.y - e.y, c.z + (-wz + 2 * wz * k / nz) / sz);
                        var wp = m.MultiplyPoint3x4(lp); wp.y = Mathf.Max(wp.y, 0f) + .1f;
                        samples++;
                        if (NavMesh.SamplePosition(wp, out var hit, .25f, NavMesh.AllAreas) && s.Contains(hit.position, inset - .05f))
                        { bad++; worstCount.TryGetValue(s.name, out var n); worstCount[s.name] = n + 1; }
                    }
            }
            foreach (var kv in worstCount) worst = (worst == null ? "" : worst + ", ") + kv.Key + " x" + kv.Value;
            return bad;
        }

        /// <summary>Name of the first solid containing a point at agent height, or null (agents are inset by their radius).</summary>
        public static string Inside(List<Solid> solids, Vector3 p, float inset = .15f)
        {
            p.y += .2f;
            foreach (var s in solids) if (s.Contains(p, inset)) return s.name;
            return null;
        }
    }
}
