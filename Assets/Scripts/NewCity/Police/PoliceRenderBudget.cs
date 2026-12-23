using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;

namespace HooliganManager.NewCity.Police
{
    /// <summary>
    /// 20 Dec, Police-mode draw-call budget (every live view under 250 draw calls on the High tier). Per frame, for the
    /// live cast of the operation:
    /// - real shadows only on the selected team and the <see cref="NearShadows"/> people nearest the camera; everyone
    ///   else in frame gets a blob shadow, all blobs in one instanced draw;
    /// - the <see cref="NearMesh"/> crowd people nearest the camera stay animated skinned meshes; calm, standing, free
    ///   crowd people beyond them are drawn from the WP6 baked crowd poses of their kit (the same models and shader the
    ///   ambient <see cref="CityCrowd"/> uses), a few instanced draws instead of one draw and one shadow each.
    /// Anyone the player can act on right now (rowdy or violent, fleeing, held, a ringleader, moving) stays a live mesh,
    /// and officers, horses and dogs always do. Only the rendering changes: agents, animators and picking keep running.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PoliceRenderBudget : MonoBehaviour
    {
        public int NearShadows = 6;   // 19 Dec: A3 was 253 dc at 10 (two shadow cascades per caster); the rest get blob shadows
        public int NearMesh = 16;
        [Tooltip("Blob shadow darkness (0-1).")]
        public float BlobAlpha = .42f;

        public int Shadowed { get; private set; }
        public int Blobs { get; private set; }
        public int Proxies { get; private set; }
        /// <summary>Why people in frame stayed live meshes this frame (playtest report).</summary>
        public string Reasons { get; private set; } = "";
        readonly int[] why = new int[7];
        static readonly string[] WhyNames = { "officer", "selected", "acting", "violent", "moving", "no kit", "near set" };

        PoliceOperation op;
        class Entry
        {
            public PoliceBody body; public CrowdPerson person; public Renderer[] renderers; public ShadowCastingMode[] shadow;
            public bool proxy; public int variant;
        }
        readonly Dictionary<PoliceBody, Entry> entries = new Dictionary<PoliceBody, Entry>();
        readonly List<(Entry e, float d)> visible = new List<(Entry, float)>();
        readonly Plane[] planes = new Plane[6];
        readonly List<Matrix4x4> blobs = new List<Matrix4x4>();
        readonly Matrix4x4[] batch = new Matrix4x4[1023];
        Mesh blobMesh; Material blobMat;
        CrowdPoseLibrary[] libs; Material[] kitMats;
        readonly Dictionary<Mesh, List<Matrix4x4>> proxyDraws = new Dictionary<Mesh, List<Matrix4x4>>();
        readonly Dictionary<Mesh, Material> proxyMat = new Dictionary<Mesh, Material>();
        const int ProxyVariants = 2;   // per kit: few distinct meshes = few instanced draws

        public static PoliceRenderBudget Attach(PoliceOperation operation)
        {
            var b = operation.GetComponent<PoliceRenderBudget>() ?? operation.gameObject.AddComponent<PoliceRenderBudget>();
            b.op = operation;
            return b;
        }

        void Start()
        {
            // blob: a soft dark disc on the ground (URP Unlit, transparent, instanced)
            blobMesh = new Mesh { name = "Police blob shadow" };
            blobMesh.SetVertices(new[] { new Vector3(-.5f, 0, -.5f), new Vector3(.5f, 0, -.5f), new Vector3(.5f, 0, .5f), new Vector3(-.5f, 0, .5f) });
            blobMesh.SetUVs(0, new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) });
            blobMesh.SetTriangles(new[] { 0, 2, 1, 0, 3, 2 }, 0);
            blobMesh.RecalculateBounds();
            var tex = new Texture2D(64, 64, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "Police blob" };
            var px = new Color32[64 * 64];
            for (int y = 0; y < 64; y++) for (int x = 0; x < 64; x++)
            {
                float d = new Vector2(x - 31.5f, y - 31.5f).magnitude / 31.5f;
                byte a = (byte)(255 * Mathf.Clamp01(1f - Mathf.SmoothStep(.35f, 1f, d)));
                px[y * 64 + x] = new Color32(0, 0, 0, a);
            }
            tex.SetPixels32(px); tex.Apply(false, true);
            var unlit = Shader.Find("Universal Render Pipeline/Unlit");
            if (unlit)
            {
                blobMat = new Material(unlit) { name = "Police blob shadow", enableInstancing = true, renderQueue = 2990 };
                blobMat.SetTexture("_BaseMap", tex); blobMat.SetColor("_BaseColor", new Color(0, 0, 0, BlobAlpha));
                blobMat.SetFloat("_Surface", 1); blobMat.SetFloat("_Blend", 0);
                blobMat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha); blobMat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                blobMat.SetFloat("_ZWrite", 0);
                blobMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                blobMat.SetOverrideTag("RenderType", "Transparent");
            }
            // crowd poses of the area dressing (WP6 kit libraries: 0 Home, 1 Rival)
            var crowd = FindObjectsByType<CityCrowd>(FindObjectsSortMode.None).FirstOrDefault(c => c.kitLibraries != null && c.kitLibraries.Length > 1);
            var shader = Shader.Find("Hooligan/Supplied Instanced Supporter");
            if (crowd && shader && SystemInfo.supportsInstancing)
            {
                libs = crowd.kitLibraries;
                kitMats = new Material[libs.Length];
                var colours = new[] { crowd.home, crowd.rival, crowd.police, crowd.steward, crowd.police };
                for (int i = 0; i < libs.Length && i < colours.Length; i++)
                    if (libs[i]) { kitMats[i] = new Material(shader) { enableInstancing = true, name = "Police proxy " + i }; kitMats[i].SetColor("_BaseColor", colours[i]); }
            }
        }

        void OnDestroy()
        {
            foreach (var e in entries.Values) Restore(e);
            if (blobMat) Destroy(blobMat);
            if (kitMats != null) foreach (var m in kitMats) if (m) Destroy(m);
        }

        static void Restore(Entry e)
        {
            if (e.renderers == null) return;
            for (int i = 0; i < e.renderers.Length; i++)
                if (e.renderers[i]) { e.renderers[i].forceRenderingOff = false; e.renderers[i].shadowCastingMode = e.shadow[i]; }
        }

        Entry Get(PoliceBody b)
        {
            if (entries.TryGetValue(b, out var e) && e.renderers != null) return e;
            var rs = b.Model ? b.Model.GetComponentsInChildren<Renderer>(true).Where(r => r is SkinnedMeshRenderer || r is MeshRenderer).ToArray() : new Renderer[0];
            e = new Entry { body = b, person = b.GetComponent<CrowdPerson>(), renderers = rs, shadow = rs.Select(r => r.shadowCastingMode).ToArray(), variant = Mathf.Abs(b.name.GetHashCode()) % ProxyVariants };
            entries[b] = e;
            return e;
        }

        int KitOf(CrowdPerson p)
        {
            if (!p || !p.Group) return -1;
            switch (p.Group.Side)
            {
                case GroupSide.Home: case GroupSide.Firm: return 0;
                case GroupSide.Away: case GroupSide.Counter: return 1;
                default: return -1;   // protesters have their own looks: no baked kit, they stay live meshes
            }
        }

        bool Pinned(Entry e, HashSet<PoliceBody> selected)
        {
            var p = e.person;
            if (!p) { why[0]++; return true; }                     // officers, horses, dogs
            if (selected.Contains(e.body)) { why[1]++; return true; }
            if (!p.Free || p.Ringleader || p.Spotted) { why[2]++; return true; }
            if (p.Mood == PersonMood.Violent) { why[3]++; return true; }   // red: ARREST target, keeps its live animation
            if (e.body.Agent && e.body.Agent.enabled && e.body.Agent.velocity.sqrMagnitude > .04f) { why[4]++; return true; }   // walking: no baked walk cycle
            if (KitOf(p) < 0 || libs == null || kitMats == null || KitOf(p) >= kitMats.Length || !kitMats[KitOf(p)] || libs[KitOf(p)].variants == null || libs[KitOf(p)].variants.Length == 0) { why[5]++; return true; }
            return false;
        }

        void LateUpdate()
        {
            if (!op) { op = GetComponent<PoliceOperation>(); if (!op) return; }
            var cam = CityCameraRig.Instance ? CityCameraRig.Instance.Camera : Camera.main;
            if (!cam) return;
            GeometryUtility.CalculateFrustumPlanes(cam, planes);
            var camPos = cam.transform.position;

            var selected = new HashSet<PoliceBody>();
            if (op.Selected) foreach (var o in op.Selected.Officers) if (o) selected.Add(o);

            visible.Clear();
            foreach (var b in PoliceBody.All)
            {
                if (!b || !b.isActiveAndEnabled) continue;
                var e = Get(b);
                var bounds = new Bounds(b.transform.position + Vector3.up, new Vector3(2.5f, 3f, 2.5f));
                if (!GeometryUtility.TestPlanesAABB(planes, bounds))
                {
                    if (e.proxy) SetProxy(e, false);
                    continue;
                }
                visible.Add((e, (b.transform.position - camPos).sqrMagnitude));
            }
            visible.Sort((x, y) => x.d.CompareTo(y.d));

            System.Array.Clear(why, 0, why.Length);
            blobs.Clear(); foreach (var l in proxyDraws.Values) l.Clear();
            int shadowed = 0, nearMesh = 0, proxies = 0;
            foreach (var (e, _) in visible)
            {
                bool pinned = Pinned(e, selected);
                bool proxy = !pinned && nearMesh >= NearMesh;
                if (!pinned && !proxy) why[6]++;
                if (!proxy && e.person) nearMesh++;
                if (proxy != e.proxy) SetProxy(e, proxy);
                bool shadow = !proxy && (selected.Contains(e.body) || shadowed < NearShadows);
                if (shadow) shadowed++;
                for (int i = 0; i < e.renderers.Length; i++)
                    if (e.renderers[i]) e.renderers[i].shadowCastingMode = shadow ? e.shadow[i] : ShadowCastingMode.Off;
                var m = e.body.Model ? e.body.Model : e.body.transform;
                float s = m.lossyScale.x;
                if (!shadow) blobs.Add(Matrix4x4.TRS(e.body.transform.position + Vector3.up * .03f, Quaternion.identity, new Vector3(.85f * s, 1, .85f * s)));
                if (proxy)
                {
                    proxies++;
                    int kit = KitOf(e.person);
                    var lib = libs[kit];
                    var v = lib.variants[e.variant % lib.variants.Length];
                    if (v.poses == null || v.poses.Length == 0) continue;
                    int pose = (Mathf.FloorToInt(Time.time * v.poses.Length / Mathf.Max(.2f, v.duration)) + e.variant * 5 + (e.body.StableId() & 7)) % v.poses.Length;
                    var mesh = v.poses[pose];
                    if (!proxyDraws.TryGetValue(mesh, out var list)) { list = new List<Matrix4x4>(); proxyDraws[mesh] = list; proxyMat[mesh] = kitMats[kit]; }
                    list.Add(Matrix4x4.TRS(m.position, m.rotation, Vector3.one * s));
                }
            }
            Shadowed = shadowed; Blobs = blobs.Count; Proxies = proxies;
            Reasons = (libs == null ? "no CityCrowd kit libraries; " : "") + string.Join(", ", WhyNames.Select((n, i) => n + " " + why[i]));

            if (blobMat) Draw(blobMesh, blobMat, blobs);
            foreach (var kv in proxyDraws) if (kv.Value.Count > 0) Draw(kv.Key, proxyMat[kv.Key], kv.Value);
        }

        void SetProxy(Entry e, bool on)
        {
            e.proxy = on;
            foreach (var r in e.renderers) if (r) r.forceRenderingOff = on;
        }

        void Draw(Mesh mesh, Material mat, List<Matrix4x4> list)
        {
            if (!mesh || !mat) return;   // 23 Dec: a mesh/material destroyed with a streamed-out area
            for (int start = 0; start < list.Count; start += batch.Length)
            {
                int n = Mathf.Min(batch.Length, list.Count - start);
                list.CopyTo(start, batch, 0, n);
                Graphics.DrawMeshInstanced(mesh, 0, mat, batch, n, null, ShadowCastingMode.Off, false, gameObject.layer, null, LightProbeUsage.Off);
            }
        }
    }
}
