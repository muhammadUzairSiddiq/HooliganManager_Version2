using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace HooliganManager.NewCity.Police
{
    /// <summary>
    /// 25 Dec developer: "the suspect sat inside a building and the view was blocked: every Police task belongs on open ground."
    /// One rule for every place the Police mode uses: on the NavMesh, clear of walls, and seen by the game camera (its yaw never turns),
    /// so no roof stands between the player and the incident. <see cref="Near"/> moves a place to the closest such point,
    /// <see cref="Run"/> gives a runner a straight stretch of open street.
    /// </summary>
    public static class PoliceOpenGround
    {
        static readonly List<NavIntegrity.Solid> solids = new List<NavIntegrity.Solid>();
        static readonly List<Bounds> roofed = new List<Bounds>();
        static readonly List<Vector3> centre = new List<Vector3>();
        static int scanKey; static float scannedAt = -99f;
        static readonly NavMeshPath path = new NavMeshPath();

        static void Scan()
        {
            var areas = Object.FindObjectsByType<CityArea>(FindObjectsSortMode.None); int key = 17;
            foreach (var a in areas) if (a.gameObject.activeInHierarchy) key ^= a.GetHashCode();   // order of the list does not matter
            if (key == scanKey && solids.Count > 0 && Time.unscaledTime - scannedAt < 60f && Time.unscaledTime >= scannedAt) return;
            scanKey = key; scannedAt = Time.unscaledTime; solids.Clear(); roofed.Clear(); centre.Clear();
            foreach (var a in areas)
            {
                if (!a.gameObject.activeInHierarchy) continue;
                foreach (var s in NavIntegrity.Solids(a.transform))
                {
                    var world = s.toLocal.inverse; if (world.MultiplyVector(new Vector3(0, s.local.size.y, 0)).magnitude < 2.5f) continue;   // kerbs, low walls and stalls hide nobody
                    float X(int c) => ((Vector3)s.toLocal.GetColumn(c)).magnitude;
                    var b = s.local; b.size += new Vector3(1.4f * X(0), 0, 1.4f * X(2)); b.max += new Vector3(0, 1.8f * X(1), 0);   // the drawn roof hangs over the walls
                    solids.Add(s); roofed.Add(b); centre.Add(world.MultiplyPoint3x4(s.local.center));
                }
            }
        }

        /// <summary>From the ground to the camera: the game camera keeps one yaw, so this only changes a little with the zoom.</summary>
        static Vector3 ToCamera => Quaternion.Euler(38f, CityCameraRig.Design.Yaw, 0) * Vector3.back;

        /// <summary>No building stands between the camera and somebody at this point.</summary>
        public static bool Seen(Vector3 p) { Scan(); return SeenNow(p); }
        static bool SeenNow(Vector3 p)
        {
            var from = p + Vector3.up * .9f; var to = from + ToCamera * 60f;
            for (int i = 0; i < solids.Count; i++)
            {
                var c = centre[i]; if ((c.x - p.x) * (c.x - p.x) + (c.z - p.z) * (c.z - p.z) > 6400f) continue;
                var a = solids[i].toLocal.MultiplyPoint3x4(from); var d = solids[i].toLocal.MultiplyPoint3x4(to) - a; float len = d.magnitude;
                if (len < .001f) continue; if (roofed[i].Contains(a)) return false;
                if (roofed[i].IntersectRay(new Ray(a, d / len), out float hit) && hit < len) return false;
            }
            return true;
        }

        /// <summary>Open ground: walkable at street level, at least <paramref name="room"/> metres from the next wall, and the camera sees the point and the ground around it.</summary>
        public static bool Open(Vector3 p, float room = 1.6f) { Scan(); return OpenNow(p, room); }
        static bool OpenNow(Vector3 p, float room)
        {
            if (!NavMesh.SamplePosition(p, out var h, 1f, NavMesh.AllAreas) || h.position.y > PoliceMode.StreetY + PoliceMode.MaxAboveStreet) return false;
            if (NavMesh.FindClosestEdge(h.position, out var edge, NavMesh.AllAreas) && edge.distance < room) return false;
            if (!SeenNow(h.position)) return false;
            for (int i = 0; i < 4; i++) if (!SeenNow(h.position + Quaternion.Euler(0, 45f + i * 90f, 0) * Vector3.forward * 2.5f)) return false;
            return true;
        }

        /// <summary>25 Dec: groups walk in from where the camera sees them: the first part of a way that runs behind a stand, a station or a house row is cut off
        /// (at least <paramref name="keep"/> metres of it stay).</summary>
        public static List<Vector3> SeenWay(IList<Vector3> way, float keep = 30f)
        {
            var fine = new List<Vector3>(); if (way == null || way.Count == 0) return fine;
            Scan(); fine.Add(way[0]);
            for (int i = 1; i < way.Count; i++)
            {
                int n = Mathf.Max(1, Mathf.CeilToInt(Vector3.Distance(way[i - 1], way[i]) / 4f));
                for (int k = 1; k <= n; k++) fine.Add(Vector3.Lerp(way[i - 1], way[i], k / (float)n));
            }
            int last = fine.Count - 1; float left = 0f; int limit = 0;
            for (int i = last; i > 0; i--) { left += Vector3.Distance(fine[i], fine[i - 1]); if (left >= keep) { limit = i - 1; break; } }
            int from = 0, run = 0; for (int i = 0; i <= limit; i++) { run = OpenNow(fine[i], .6f) ? run + 1 : 0; if (run >= 4) { from = i - 3; break; } if (i == limit) from = 0; }   // the first 12 m in a row that the camera sees
            if (from == 0 && !OpenNow(fine[0], .6f))
            {   // 26 Dec: nothing in view before the last metres (Station Road runs behind the stadium): start at the longest piece the camera does see
                int best = 0, at = 0, len = 0; for (int i = 0; i < last; i++) { len = SeenNow(fine[i]) ? len + 1 : 0; if (len > best) { best = len; at = i - len + 1; } }
                if (best >= 2) from = at;
            }
#if UNITY_EDITOR
            var seen = new System.Text.StringBuilder(); foreach (var q in fine) seen.Append(SeenNow(q) ? '+' : '.'); Debug.Log($"SeenWay from {way[0]:F0} to {way[way.Count - 1]:F0}: {seen}, starts at {from} {fine[from]:F0}");
#endif
            var cut = new List<Vector3>(); for (int i = from; i <= last; i++) if (i == from || i == last || (i - from) % 2 == 0) cut.Add(fine[i]);
            return cut;
        }

        /// <summary>The last place of a way the camera sees (an escort ends there, not in a lane behind the houses).</summary>
        public static Vector3 SeenEnd(IList<Vector3> way, Vector3 fallback)
        {
            Scan(); int run = 0;
            for (int i = way.Count - 1; i >= way.Count / 3; i--) { run = OpenNow(way[i], .6f) ? run + 1 : 0; if (run >= 2) return way[i + 1]; }
            return fallback;
        }

        /// <summary>The same for a group that walks straight to a place: its way on foot, seen from the camera.</summary>
        public static Vector3 SeenStart(Vector3 from, Vector3 to, float keep = 45f)
        {
            var path = new NavMeshPath();
            if (!NavMesh.CalculatePath(from, to, NavMesh.AllAreas, path) || path.corners.Length < 2) return from;
            return SeenWay(path.corners, keep)[0];
        }

        /// <summary>The closest open ground to a place (itself when it is open already). With <paramref name="reach"/> the way there on foot must exist.</summary>
        public static Vector3 Near(Vector3 p, Vector3? reach = null, float radius = 34f)
        {
            Scan(); if (solids.Count == 0) return p;
            Vector3? fallback = null;
            for (float room = 1.6f; room > .5f; room -= .8f)
                for (float r = 0f; r <= radius; r += 2f)
                {
                    int n = r < 1f ? 1 : Mathf.Clamp(Mathf.RoundToInt(r * 1.6f), 8, 28); float first = r * .37f;
                    for (int i = 0; i < n; i++)
                    {
                        float a = first + i * Mathf.PI * 2f / n; var c = p + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * r;
                        if (!OpenNow(c, room)) continue;
                        NavMesh.SamplePosition(c, out var h, 1f, NavMesh.AllAreas);
                        if (reach.HasValue && !Walkable(reach.Value, h.position)) { fallback ??= h.position; continue; }
                        return h.position;
                    }
                }
            return fallback ?? p;
        }

        /// <summary>The middle of the closest straight piece of open street with <paramref name="half"/> metres free on both sides (two groups facing each other and room for a line
        /// between them: no wall, no yard). Falls back to <see cref="Near"/>.</summary>
        public static Vector3 Stretch(Vector3 p, float half, out Vector3 dir, Vector3? reach = null, float radius = 46f)
        {
            Scan(); dir = Vector3.right;
            for (float room = 4f; room > 1.5f; room -= 1.2f)
                for (float r = 0f; r <= radius; r += 3f)
                {
                    int n = r < 1f ? 1 : Mathf.Clamp(Mathf.RoundToInt(r * 1.2f), 8, 28);
                    for (int i = 0; i < n; i++)
                    {
                        float a = r * .37f + i * Mathf.PI * 2f / n; var c = p + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * r;
                        if (!OpenNow(c, room)) continue;
                        NavMesh.SamplePosition(c, out var h, 1f, NavMesh.AllAreas);
                        foreach (var d in new[] { Vector3.right, Vector3.forward })
                        {
                            if (!OpenNow(h.position + d * half, 2f) || !OpenNow(h.position - d * half, 2f) || !OpenNow(h.position + d * half * .5f, 2f) || !OpenNow(h.position - d * half * .5f, 2f)) continue;
                            if (NavMesh.Raycast(h.position - d * half, h.position + d * half, out _, NavMesh.AllAreas) || reach.HasValue && !Walkable(reach.Value, h.position)) continue;
                            dir = d; return h.position;
                        }
                    }
                }
            return Near(p, reach);
        }

        static bool Walkable(Vector3 from, Vector3 to) =>
            NavMesh.SamplePosition(from, out var h, 6f, NavMesh.AllAreas) && NavMesh.CalculatePath(h.position, to, NavMesh.AllAreas, path) && path.status == NavMeshPathStatus.PathComplete;

        /// <summary>Where a runner goes: a straight, unobstructed stretch of open street, as close to <paramref name="away"/> as the street allows. He is in view all the way.</summary>
        public static Vector3 Run(Vector3 from, Vector3 away, float distance)
        {
            Scan(); away.y = 0; if (away.sqrMagnitude < .01f) away = Vector3.right; away.Normalize();
            if (!NavMesh.SamplePosition(from, out var start, 4f, NavMesh.AllAreas)) return from;
            Vector3 best = start.position; float score = float.MinValue;
            for (int i = 0; i < 24; i++)
            {
                var dir = Quaternion.Euler(0, i * 15f, 0) * away; float good = 0f;
                for (float d = 3f; d <= distance + .1f; d += 3f)
                {
                    var c = start.position + dir * d;
                    if (!NavMesh.SamplePosition(c, out var h, 1f, NavMesh.AllAreas) || h.position.y > PoliceMode.MaxAboveStreet || NavMesh.Raycast(start.position, h.position, out _, NavMesh.AllAreas) || !SeenNow(h.position)) break;
                    good = d;
                }
                float s = good + Vector3.Dot(dir, away) * distance * .35f; if (good < 6f || s <= score) continue;
                score = s; NavMesh.SamplePosition(start.position + dir * good, out var end, 1f, NavMesh.AllAreas); best = end.position;
            }
            return best;
        }
    }
}
