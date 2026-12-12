using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace HooliganManager.NewCity
{
    /// <summary>
    /// Visual idle crowds for dressed areas (WP7). It reuses the project's baked supporter poses
    /// (Resources/FloreswaCrowd/Poses, built by NewCharacterCrowdBuilder from the role character
    /// models and animations) and the "Hooligan/Supplied Instanced Supporter" kit-tint shader.
    /// - People are drawn with GPU instancing in three phase cohorts per action, so neighbours do
    ///   not move in step.
    /// - There is no Animator, NavMeshAgent or collider per person: this is scenery, not gameplay.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CityCrowd : MonoBehaviour
    {
        public enum Kit { Home, Rival, Police }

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
        }

        [Tooltip("Pose library to draw (the dressing assigns a low-poly copy); empty = Resources/FloreswaCrowd/Poses.")]
        public CrowdPoseLibrary poseLibrary;
        public float displayScale = 1.5f;
        public Color home = new Color(.80f, .07f, .08f), rival = new Color(.10f, .24f, .78f), police = new Color(.86f, .95f, .10f);
        public List<Group> groups = new List<Group>();

        class Bucket { public Material mat; public CrowdPoseLibrary.Variant variant; public int phase; public bool still; public List<Matrix4x4> list = new List<Matrix4x4>(); public Matrix4x4[] batch; }
        readonly List<Bucket> buckets = new List<Bucket>();
        readonly Material[] mats = new Material[3];
        public int Population { get; private set; }
        public int VerticesPerPerson { get; private set; }
        public int TrianglesPerPerson { get; private set; }

        /// <summary>People inside the camera frustum (for budget reports).</summary>
        public int VisibleIn(Camera cam)
        {
            var planes = GeometryUtility.CalculateFrustumPlanes(cam); int n = 0;
            foreach (var b in buckets) foreach (var m in b.list)
                if (GeometryUtility.TestPlanesAABB(planes, new Bounds((Vector3)m.GetColumn(3) + Vector3.up, new Vector3(1, 2.6f, 1)))) n++;
            return n;
        }

        void OnEnable()
        {
            var library = poseLibrary ? poseLibrary : Resources.Load<CrowdPoseLibrary>("FloreswaCrowd/Poses");
            var shader = Shader.Find("Hooligan/Supplied Instanced Supporter");
            if (!library || library.variants == null || library.variants.Length == 0 || !shader || !SystemInfo.supportsInstancing) { enabled = false; return; }
            var colours = new[] { home, rival, police };
            for (int i = 0; i < 3; i++) { mats[i] = new Material(shader) { enableInstancing = true, name = "CityCrowd " + (Kit)i }; mats[i].SetColor("_BaseColor", colours[i]); }
            VerticesPerPerson = library.variants[0].poses[0].vertexCount;
            TrianglesPerPerson = (int)(library.variants[0].poses[0].GetIndexCount(0) / 3);
            var map = new Dictionary<(int, int, int), Bucket>();
            Population = 0;
            foreach (var g in groups)
            {
                var random = new System.Random(g.seed);
                foreach (var (pos, rot) in Spots(g, random))
                {
                    int action = g.actions[random.Next(g.actions.Length)] % library.variants.Length;
                    int phase = g.still ? 0 : random.Next(3);
                    var key = ((int)g.kit, action, g.still ? -1 : phase);
                    if (!map.TryGetValue(key, out var bucket))
                    {
                        bucket = new Bucket { mat = mats[(int)g.kit], variant = library.variants[action], phase = phase, still = g.still };
                        map.Add(key, bucket); buckets.Add(bucket);
                    }
                    bucket.list.Add(Matrix4x4.TRS(pos, rot, Vector3.one * displayScale));
                    Population++;
                }
            }
            foreach (var b in buckets) b.batch = new Matrix4x4[Mathf.Min(1023, b.list.Count)];
        }

        void OnDisable()
        {
            buckets.Clear();
            for (int i = 0; i < mats.Length; i++) if (mats[i]) { Destroy(mats[i]); mats[i] = null; }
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
            foreach (var b in buckets)
            {
                var poses = b.variant.poses;
                int pose = b.still ? 0 : (Mathf.FloorToInt(Time.time * poses.Length / Mathf.Max(.2f, b.variant.duration)) + b.phase * 5) % poses.Length;
                for (int start = 0; start < b.list.Count; start += b.batch.Length)
                {
                    int n = Mathf.Min(b.batch.Length, b.list.Count - start);
                    b.list.CopyTo(start, b.batch, 0, n);
                    Graphics.DrawMeshInstanced(poses[pose], 0, b.mat, b.batch, n, null, ShadowCastingMode.Off, false, gameObject.layer, null, LightProbeUsage.Off);
                }
            }
        }
    }
}
