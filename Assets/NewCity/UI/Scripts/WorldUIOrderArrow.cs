using UnityEngine;

namespace HooliganManager.NewCity.UI
{
    /// <summary>
    /// The one order arrow from the references: green glowing chevrons on the ground from a squad to its target,
    /// scrolling towards the target, ending at a target marker (child `endMarker`, e.g. ring + pin).
    /// Positions are world space; the mesh is rebuilt in this object's local space.
    /// </summary>
    public sealed class WorldUIOrderArrow : WorldUIElement
    {
        public Transform from, to;
        public Vector3 fromPoint, toPoint = new Vector3(0, 0, 10);
        public WorldUITeam team = WorldUITeam.Police;
        [Min(0.3f)] public float spacing = 1.5f;
        [Min(0.1f)] public float chevronLength = 0.9f, chevronWidth = 1.1f;
        public float scrollSpeed = 1.6f;
        [Tooltip("Gap left before the target so the chevrons stop at the end marker.")]
        public float stopShort = 1.1f;
        public Transform endMarker;
        public float height = 0.06f;

        float scroll;

        public void SetPath(Vector3 a, Vector3 b) { from = null; to = null; fromPoint = a; toPoint = b; Rebuild(); }

        protected override void Update()
        {
            if (Application.isPlaying) scroll = (scroll + Time.deltaTime * scrollSpeed) % spacing;
            base.Update();
            if (Application.isPlaying) Rebuild();
        }

        protected override void Build(WorldUIMesh m)
        {
            Vector3 a = from ? from.position : fromPoint, b = to ? to.position : toPoint;
            if (endMarker) endMarker.position = b;
            var flat = b - a; flat.y = 0;
            float len = flat.magnitude - stopShort;
            if (len < 0.2f) return;
            var dir = flat.normalized;
            var right = Vector3.Cross(Vector3.up, dir);
            var c = WorldUIStyle.Of(team);
            var uv = atlas.UV("chevron");
            for (float d = scroll + 0.6f; d < len; d += spacing)
            {
                float fade = Mathf.Clamp01(d / 1.5f) * Mathf.Clamp01((len - d) / 1.2f + 0.35f);
                var col = c; col.a *= fade;
                var p = a + dir * d; p.y = Mathf.Lerp(a.y, b.y, d / (len + stopShort)) + height;
                var lp = transform.InverseTransformPoint(p);
                var ld = transform.InverseTransformDirection(dir) * (chevronLength * 0.5f);
                var lr = transform.InverseTransformDirection(right) * (chevronWidth * 0.5f);
                m.QuadXZ(lp, ld, lr, uv, col);
            }
        }
    }
}
