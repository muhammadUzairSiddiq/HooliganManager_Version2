using UnityEngine;

namespace HooliganManager.NewCity.UI
{
    /// <summary>
    /// Ground ring: selection ring under one unit, trouble zone (red, filled, pulsing), CityPoint area edge (dashed).
    /// Lies on the local XZ plane; place the object on the ground.
    /// </summary>
    public sealed class WorldUIRing : WorldUIElement
    {
        public enum Band { Glow, Solid }

        public WorldUITeam team = WorldUITeam.Police;
        public bool overrideColour;
        public Color colour = Color.white;
        [Min(0.05f)] public float radius = 0.55f;
        [Min(0.01f)] public float width = 0.16f;
        public Band band = Band.Glow;
        [Range(0, 0.9f)] public float dashGap;
        [Min(3)] public int segments = 24;
        [Range(0, 1)] public float fill;
        public bool pulse;
        public float height = 0.04f;

        public Color Colour => overrideColour ? colour : WorldUIStyle.Of(team);

        public void Set(WorldUITeam t, float r) { team = t; overrideColour = false; radius = r; Rebuild(); }

        protected override void Build(WorldUIMesh m)
        {
            var c = Colour;
            var centre = new Vector3(0, height, 0);
            m.pulse = pulse ? 1 : 0;
            if (fill > 0)
            {
                var f = c; f.a *= fill;
                float r = radius + width * 0.5f;
                m.QuadXZ(centre, Vector3.right * r, Vector3.forward * r, atlas.UV("fill_radial"), f);
            }
            int pieces = dashGap > 0 ? segments : 1;
            int subdiv = dashGap > 0 ? 2 : Mathf.Max(12, segments);
            m.Ring(centre, radius, width, pieces, atlas.UV(band == Band.Glow ? "band_glow" : "band_solid"), dashGap, _ => c, subdiv);
        }
    }
}
