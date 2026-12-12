using UnityEngine;
using UnityEngine.Rendering;

namespace HooliganManager.NewCity.UI
{
    /// <summary>
    /// Base of every world UI piece: builds its own small mesh from the shared atlas and material, so all markers
    /// share one material (SRP batcher) and colour lives in vertex colours. Rebuilds on enable and when marked dirty.
    /// </summary>
    [ExecuteAlways]
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public abstract class WorldUIElement : MonoBehaviour
    {
        public WorldUIAtlas atlas;
        public Material material;

        protected readonly WorldUIMesh build = new WorldUIMesh();
        Mesh mesh;
        bool dirty = true;

        public void MarkDirty() => dirty = true;

        protected virtual void OnEnable()
        {
            var r = GetComponent<MeshRenderer>();
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            r.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
            if (material) r.sharedMaterial = material;
            Rebuild();
        }

        protected virtual void OnDisable()
        {
            if (mesh) { if (Application.isPlaying) Destroy(mesh); else DestroyImmediate(mesh); }
            mesh = null;
            dirty = true;
        }

        protected virtual void OnValidate() => dirty = true;

        protected virtual void Update()
        {
            if (dirty) Rebuild();
        }

        public void Rebuild()
        {
            dirty = false;
            if (!atlas) return;
            if (!mesh)
            {
                mesh = WorldUIMesh.NewMesh(GetType().Name);
                mesh.MarkDynamic();
                GetComponent<MeshFilter>().sharedMesh = mesh;
            }
            build.Clear();
            build.pulse = 0; build.phase = 0;
            Build(build);
            build.ApplyTo(mesh);
        }

        protected abstract void Build(WorldUIMesh m);
    }
}
