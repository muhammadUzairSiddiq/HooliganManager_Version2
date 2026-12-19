using System;
using System.Collections.Generic;
using UnityEngine;
using System.Linq;
using UnityEngine.Rendering;

namespace HooliganManager.NewCity
{
    /// <summary>
    /// Visual idle crowds for dressed areas (WP7). It reuses the project's baked supporter poses
    /// (Resources/FloreswaCrowd/Poses, built by NewCharacterCrowdBuilder from the role character
    /// models and animations) and the "Hooligan/Supplied Instanced Supporter" kit-tint shader.
    /// - People are drawn with GPU instancing in three phase cohorts per action, so neighbours do
    ///   not move in step.
    /// - Level of detail: only the nearest <see cref="maxMeshPeople"/> people inside the frustum and
    ///   within <see cref="meshDistance"/> are drawn as meshes. Everyone else in frame is a
    ///   camera-facing billboard from a baked impostor atlas (2 triangles per person). People
    ///   outside the frustum are not drawn.
    /// - There is no Animator, NavMeshAgent or collider per person: this is scenery, not gameplay.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CityCrowd : MonoBehaviour
    {
        public enum Kit { Home, Rival, Police, Steward, Mounted }

        [Serializable]
        public class Group
        {
            public string name;
            public Kit kit;
            [Tooltip("Area: opposite corners of the rectangle. Line: start and end of the line.")]
            public Vector3 a, b;
            public bool line;
            public int rows = 1;
            public int count;
            [Tooltip("Area: point people turn towards. Line: facing direction.")]
            public Vector3 face;
            [Tooltip("Pose library variants: 0 Cheering, 1 Clapping, 2 Taunt, 3 Taunt Gesture, 4 Rallying, 5 Fist Pump, 6 Hand Gesture, 7 Cheering 2, 8 Clapping, 9 Walking")]
            public int[] actions = { 0 };
            [Tooltip("Hold one pose instead of animating (police lines).")]
            public bool still;
            public int seed = 1;
            [Tooltip("Line groups only: people walk along the line (both ways, turning at the ends) instead of standing in it.")]
            public bool walk;
            [Tooltip("Walking speed in metres per second.")]
            public float speed = 1.3f;
            [Tooltip("Walkers spread across this width either side of the line (pavement).")]
            public float spread = .8f;
        }

        [Tooltip("Pose library to draw (the dressing assigns a low-poly copy); empty = Resources/FloreswaCrowd/Poses.")]
        public CrowdPoseLibrary poseLibrary;
        public float displayScale = 1.5f;
        /// <summary>Scale drawn this frame: follows the zoom-dependent character display scale in the new city.</summary>
        public float Scale { get; private set; } = 1.5f;
        public Color home = new Color(.80f, .07f, .08f), rival = new Color(.10f, .24f, .78f), police = new Color(.86f, .95f, .10f), steward = new Color(.95f, .45f, .08f);
        [Tooltip("Per-kit pose libraries (WP6 characters, index = Kit); empty entries fall back to poseLibrary.")]
        public CrowdPoseLibrary[] kitLibraries = new CrowdPoseLibrary[0];
        [Tooltip("Per-kit impostor materials baked from kitLibraries; a kit with its own library but no impostor is always drawn as meshes.")]
        public Material[] kitImpostors = new Material[0];
        public List<Group> groups = new List<Group>();

        [Header("Distant people as billboard impostors")]
        [Tooltip("Impostor material (Hooligan/NewCity Crowd Impostor) with the baked atlas; empty = meshes only.")]
        public Material impostorMaterial;
        [Tooltip("Most people drawn as meshes (the High-tier budget allows 120 animated characters on screen).")]
        public int maxMeshPeople = 48;   // WP8 part 5: triangle budget (48 x ~740 = 36k at the closest zoom)
        [Tooltip("People farther from the camera than this are always impostors (metres).")]
        public float meshDistance = 40f;
        [Tooltip("Camera that decides mesh or impostor; empty = Camera.main.")]
        public Camera viewCamera;

        class Bucket
        {
            public Material mat, impostor; public CrowdPoseLibrary.Variant variant; public int kit, action, phase; public bool still;
            public readonly List<Matrix4x4> list = new List<Matrix4x4>(), near = new List<Matrix4x4>(), far = new List<Matrix4x4>();
            public readonly MaterialPropertyBlock block = new MaterialPropertyBlock();
        }
        struct Candidate { public float distance; public int bucket, person; }
        /// <summary>A pavement walker: moves along its group's line, turning at the ends (matrix rewritten each frame).</summary>
        class Walker { public int bucket, person; public Vector3 a, dir, side; public float length, t, speed, lateral, sign; }
        readonly List<Walker> walkers = new List<Walker>();
        public int Walkers => walkers.Count;

        static readonly Comparison<Candidate> ByDistance = (x, y) => x.distance.CompareTo(y.distance);
        static readonly int CellId = Shader.PropertyToID("_Cell"), ColourId = Shader.PropertyToID("_BaseColor"), GridId = Shader.PropertyToID("_Grid");
        readonly List<Bucket> buckets = new List<Bucket>();
        readonly List<Candidate> candidates = new List<Candidate>();
        readonly Plane[] planes = new Plane[6];
        readonly Matrix4x4[] batch = new Matrix4x4[1023];
        readonly Vector4[] cellBatch = new Vector4[1023];
        readonly List<Matrix4x4>[] farMatrices = Enumerable.Range(0, 5).Select(_ => new List<Matrix4x4>()).ToArray();
        readonly List<Vector4>[] farCells = Enumerable.Range(0, 5).Select(_ => new List<Vector4>()).ToArray();
        MaterialPropertyBlock farBlock;
        const int Kits = 5;
        readonly Material[] mats = new Material[Kits], impostorMats = new Material[Kits];
        readonly CrowdPoseLibrary[] libraries = new CrowdPoseLibrary[Kits];
        Mesh quad;

        public int Population { get; private set; }
        public int VerticesPerPerson { get; private set; }
        public int TrianglesPerPerson { get; private set; }
        public bool HasImpostors => impostorMats.Any(m => m);

        /// <summary>People inside the camera frustum (for budget reports).</summary>
        public int VisibleIn(Camera cam) { Split(cam); return candidates.Count; }

        /// <summary>How a camera draws the crowd: people in frame as meshes and as impostors.</summary>
        public (int mesh, int impostor) DrawnIn(Camera cam) { int mesh = Split(cam); return (mesh, candidates.Count - mesh); }

        /// <summary>Collects the people inside the frustum, nearest first, into <see cref="candidates"/>;
        /// returns how many of them are drawn as meshes.</summary>
        int Split(Camera cam)
        {
            candidates.Clear();
            GeometryUtility.CalculateFrustumPlanes(cam, planes);
            var eye = cam.transform.position;
            Scale = NewCityHooligan.Active ? Mathf.Max(displayScale, NewCityHooligan.CharacterScale * NewCityHooligan.DisplayScale) : displayScale;   // WP9b option A
            var size = new Vector3(Scale, Scale * 2f, Scale);
            for (int b = 0; b < buckets.Count; b++)
            {
                var list = buckets[b].list;
                for (int i = 0; i < list.Count; i++)
                {
                    Vector3 p = list[i].GetColumn(3);
                    if (GeometryUtility.TestPlanesAABB(planes, new Bounds(p + Vector3.up * (Scale * .9f), size)))
                        candidates.Add(new Candidate { distance = (p - eye).sqrMagnitude, bucket = b, person = i });
                }
            }
            if (!HasImpostors) return candidates.Count;
            candidates.Sort(ByDistance);
            float limit = meshDistance * meshDistance; int mesh = 0;
            while (mesh < candidates.Count && mesh < maxMeshPeople && candidates[mesh].distance < limit) mesh++;
            return mesh;
        }

        void OnEnable()
        {
            var fallback = poseLibrary;   // 19 Dec: never the old Resources FloreswaCrowd poses in the new city; a kit with no WP6b library draws nobody
            var shader = Shader.Find("Hooligan/Supplied Instanced Supporter");
            if (!shader || !SystemInfo.supportsInstancing) { enabled = false; return; }
            var colours = new[] { home, rival, police, steward, police };
            bool anyImpostor = false;
            for (int i = 0; i < Kits; i++)
            {
                var own = i < kitLibraries.Length && kitLibraries[i] && kitLibraries[i].variants != null && kitLibraries[i].variants.Length > 0 ? kitLibraries[i] : null;
                libraries[i] = own ? own : fallback;
                mats[i] = new Material(shader) { enableInstancing = true, name = "CityCrowd " + (Kit)i }; mats[i].SetColor(ColourId, colours[i]);
                // an impostor atlas must come from the same library the meshes use
                var imp = own ? (i < kitImpostors.Length ? kitImpostors[i] : null) : impostorMaterial;
                if (imp) { impostorMats[i] = new Material(imp) { enableInstancing = true, name = "CityCrowd impostor " + (Kit)i }; impostorMats[i].SetColor(ColourId, colours[i]); anyImpostor = true; }
            }
            if (anyImpostor)
            {
                quad = new Mesh { name = "CityCrowd impostor quad" };
                quad.SetVertices(new[] { new Vector3(-.5f, -.5f), new Vector3(.5f, -.5f), new Vector3(.5f, .5f), new Vector3(-.5f, .5f) });
                quad.SetUVs(0, new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) });
                quad.SetTriangles(new[] { 0, 2, 1, 0, 3, 2 }, 0);
                quad.bounds = new Bounds(Vector3.zero, Vector3.one * 4f);
            }
            var first = libraries.FirstOrDefault(l => l && l.variants != null && l.variants.Length > 0);
            if (!first) { enabled = false; return; }
            VerticesPerPerson = first.variants[0].poses[0].vertexCount;
            TrianglesPerPerson = (int)(first.variants[0].poses[0].GetIndexCount(0) / 3);
            var map = new Dictionary<(int, int, int), Bucket>();
            Population = 0;
            foreach (var g in groups)
            {
                var library = libraries[(int)g.kit];
                if (!library || library.variants == null || library.variants.Length == 0) continue;
                var random = new System.Random(g.seed);
                if (g.walk && g.line)
                {
                    var dir = g.b - g.a; dir.y = 0; float length = dir.magnitude; if (length < 2f) continue; dir /= length;
                    var side = Vector3.Cross(Vector3.up, dir);
                    for (int i = 0; i < g.count; i++)
                    {
                        int action = g.actions[random.Next(g.actions.Length)] % library.variants.Length;
                        int phase = random.Next(3);
                        var key = ((int)g.kit, action, phase);
                        if (!map.TryGetValue(key, out var wb))
                        {
                            wb = new Bucket { kit = (int)g.kit, mat = mats[(int)g.kit], impostor = impostorMats[(int)g.kit], variant = library.variants[action], action = action, phase = phase };
                            map.Add(key, wb); buckets.Add(wb);
                        }
                        var w = new Walker { bucket = buckets.IndexOf(wb), person = wb.list.Count, a = g.a, dir = dir, side = side, length = length,
                            t = (float)random.NextDouble() * length, speed = g.speed * (.85f + (float)random.NextDouble() * .3f), sign = random.Next(2) == 0 ? 1f : -1f };
                        w.lateral = (w.sign > 0 ? 1f : -1f) * (.25f + (float)random.NextDouble() * g.spread);   // keep left: opposite flows pass
                        walkers.Add(w);
                        wb.list.Add(WalkerMatrix(w));
                        Population++;
                    }
                    continue;
                }
                foreach (var (pos, rot) in Spots(g, random))
                {
                    int action = g.actions[random.Next(g.actions.Length)] % library.variants.Length;
                    int phase = g.still ? 0 : random.Next(3);
                    var key = ((int)g.kit, action, g.still ? -1 : phase);
                    if (!map.TryGetValue(key, out var bucket))
                    {
                        bucket = new Bucket { kit = (int)g.kit, mat = mats[(int)g.kit], impostor = impostorMats[(int)g.kit], variant = library.variants[action], action = action, phase = phase, still = g.still };
                        map.Add(key, bucket); buckets.Add(bucket);
                    }
                    bucket.list.Add(Matrix4x4.TRS(pos, rot, Vector3.one * Scale));
                    Population++;
                }
            }
        }

        Matrix4x4 WalkerMatrix(Walker w)
        {
            var p = w.a + w.dir * w.t + w.side * w.lateral;
            return Matrix4x4.TRS(p, Quaternion.LookRotation(w.dir * w.sign, Vector3.up), Vector3.one * Scale);
        }

        void MoveWalkers()
        {
            float dt = Time.deltaTime;
            foreach (var w in walkers)
            {
                w.t += w.sign * w.speed * dt;
                if (w.t > w.length) { w.t = w.length; w.sign = -1f; w.lateral = -w.lateral; }
                else if (w.t < 0f) { w.t = 0f; w.sign = 1f; w.lateral = -w.lateral; }
                buckets[w.bucket].list[w.person] = WalkerMatrix(w);
            }
        }

        void OnDisable()
        {
            walkers.Clear();
            buckets.Clear();
            for (int i = 0; i < Kits; i++)
            {
                if (mats[i]) { Destroy(mats[i]); mats[i] = null; }
                if (impostorMats[i]) { Destroy(impostorMats[i]); impostorMats[i] = null; }
            }
            if (quad) { Destroy(quad); quad = null; }
        }

        IEnumerable<(Vector3, Quaternion)> Spots(Group g, System.Random random)
        {
            float Jitter(float s) => ((float)random.NextDouble() - .5f) * s;
            if (g.line)
            {
                var dir = g.b - g.a; float length = dir.magnitude; dir /= Mathf.Max(.01f, length);
                var back = -g.face.normalized;
                int perRow = Mathf.CeilToInt(g.count / (float)Mathf.Max(1, g.rows));
                var rot = Quaternion.LookRotation(g.face.normalized, Vector3.up);
                for (int i = 0; i < g.count; i++)
                {
                    int row = i / perRow, k = i % perRow;
                    float t = perRow > 1 ? k / (float)(perRow - 1) : .5f;
                    var p = g.a + dir * (t * length + (row % 2) * .45f) + back * (row * 1.1f);
                    yield return (p + new Vector3(Jitter(.15f), 0, Jitter(.15f)), rot * Quaternion.Euler(0, Jitter(8f), 0));
                }
                yield break;
            }
            float x0 = Mathf.Min(g.a.x, g.b.x), x1 = Mathf.Max(g.a.x, g.b.x), z0 = Mathf.Min(g.a.z, g.b.z), z1 = Mathf.Max(g.a.z, g.b.z);
            float spacing = Mathf.Max(.75f, Mathf.Sqrt((x1 - x0) * (z1 - z0) / Mathf.Max(1, g.count)));
            int cols = Mathf.Max(1, Mathf.FloorToInt((x1 - x0) / spacing)), rowsN = Mathf.Max(1, Mathf.FloorToInt((z1 - z0) / spacing));
            var cells = new List<int>(); for (int i = 0; i < cols * rowsN; i++) cells.Add(i);
            for (int i = cells.Count - 1; i > 0; i--) { int j = random.Next(i + 1); (cells[i], cells[j]) = (cells[j], cells[i]); }
            for (int n = 0; n < Mathf.Min(g.count, cells.Count); n++)
            {
                int c = cells[n] % cols, r = cells[n] / cols;
                var p = new Vector3(x0 + (c + .5f) * (x1 - x0) / cols + Jitter(spacing * .6f), g.a.y, z0 + (r + .5f) * (z1 - z0) / rowsN + Jitter(spacing * .6f));
                var to = g.face - p; to.y = 0;
                var rot = to.sqrMagnitude > .01f ? Quaternion.LookRotation(to.normalized) : Quaternion.Euler(0, (float)random.NextDouble() * 360f, 0);
                yield return (p, rot * Quaternion.Euler(0, Jitter(50f), 0));
            }
        }

        void Update()
        {
if (farBlock == null) farBlock = new MaterialPropertyBlock();
            var cam = viewCamera ? viewCamera : Camera.main;
            if (walkers.Count > 0) MoveWalkers();
            foreach (var b in buckets) { b.near.Clear(); b.far.Clear(); }
            if (cam)
            {
                int mesh = Split(cam);
                for (int i = 0; i < candidates.Count; i++)
                {
                    var c = candidates[i]; var b = buckets[c.bucket];
                    (i < mesh || !b.impostor ? b.near : b.far).Add(b.list[c.person]);   // kits without an impostor (mounted) stay meshes
                }
            }
            else foreach (var b in buckets) b.near.AddRange(b.list);

            for (int k = 0; k < Kits; k++) { farMatrices[k].Clear(); farCells[k].Clear(); }
            foreach (var b in buckets)
            {
                var poses = b.variant.poses;
                int pose = b.still ? 0 : (Mathf.FloorToInt(Time.time * poses.Length / Mathf.Max(.2f, b.variant.duration)) + b.phase * 5) % poses.Length;
                Draw(poses[pose], b.mat, b.near, null);
                if (b.far.Count == 0 || !b.impostor) continue;
                int frames = Mathf.Max(1, Mathf.RoundToInt(b.impostor.GetVector(GridId).w));
                var cell = new Vector4(b.action, pose * frames / poses.Length, 0, 0);
                farMatrices[b.kit].AddRange(b.far);
                for (int i = 0; i < b.far.Count; i++) farCells[b.kit].Add(cell);
            }
            // impostors: one instanced draw per kit (per-instance _Cell), not one per variant/phase bucket
            for (int k = 0; k < Kits; k++)
            {
                var list = farMatrices[k]; if (list.Count == 0 || !impostorMats[k]) continue;
                for (int start = 0; start < list.Count; start += batch.Length)
                {
                    int n = Mathf.Min(batch.Length, list.Count - start);
                    list.CopyTo(start, batch, 0, n); farCells[k].CopyTo(start, cellBatch, 0, n);
                    farBlock.SetVectorArray(CellId, cellBatch);
                    Graphics.DrawMeshInstanced(quad, 0, impostorMats[k], batch, n, farBlock, ShadowCastingMode.Off, false, gameObject.layer, null, LightProbeUsage.Off);
                }
            }
        }

        void Draw(Mesh mesh, Material mat, List<Matrix4x4> list, MaterialPropertyBlock block)
        {
            for (int start = 0; start < list.Count; start += batch.Length)
            {
                int n = Mathf.Min(batch.Length, list.Count - start);
                list.CopyTo(start, batch, 0, n);
                Graphics.DrawMeshInstanced(mesh, 0, mat, batch, n, block, ShadowCastingMode.Off, false, gameObject.layer, null, LightProbeUsage.Off);
            }
        }
    }
}
