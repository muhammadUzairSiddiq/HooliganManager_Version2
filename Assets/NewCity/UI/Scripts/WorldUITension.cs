using UnityEngine;

namespace HooliganManager.NewCity.UI
{
    /// <summary>
    /// Crowd heat / tension on the ground around a group: a segmented ring that lights up and shifts green, amber, red
    /// as tension rises, with a faint zone fill. From `alarmAt` the lit part pulses (trouble spot).
    /// </summary>
    public sealed class WorldUITension : WorldUIElement
    {
        [Range(0, 1)] public float tension = 0.4f;
        [Min(0.5f)] public float radius = 5f;
        [Min(0.05f)] public float width = 0.45f;
        [Range(4, 40)] public int segments = 16;
        [Range(0, 0.6f)] public float gap = 0.22f;
        [Range(0, 1)] public float alarmAt = 0.75f;
        [Range(0, 1)] public float maxFill = 0.55f;
        public float height = 0.05f;

        public void SetTension(float t)
        {
            t = Mathf.Clamp01(t);
            if (Mathf.Abs(t - tension) < 0.005f) return;
            tension = t;
            Rebuild();
        }

        protected override void Build(WorldUIMesh m)
        {
            var hot = WorldUIStyle.Heat(tension);
            var centre = new Vector3(0, height, 0);
            bool alarm = tension >= alarmAt;
            if (tension > 0.05f)
            {
                var f = hot; f.a = maxFill * Mathf.SmoothStep(0, 1, tension);
                m.pulse = alarm ? 1 : 0;
                float r = radius + width * 0.5f;
                m.QuadXZ(centre, Vector3.right * r, Vector3.forward * r, atlas.UV("fill_radial"), f);
            }
            int lit = Mathf.CeilToInt(tension * segments - 0.001f);
            var off = WorldUIStyle.MeterOff;
            var uv = atlas.UV("band_solid");
            // segments light clockwise from the top (as seen from the camera side, +Z = far side)
            for (int s = 0; s < segments; s++)
            {
                m.pulse = alarm && s < lit ? 1 : 0;
                m.phase = (float)s / segments;
                float a0 = Mathf.PI * 0.5f - (s + 1 - gap * 0.5f) / segments * Mathf.PI * 2f;
                float a1 = Mathf.PI * 0.5f - (s + gap * 0.5f) / segments * Mathf.PI * 2f;
                m.Arc(centre, radius, width, a0, a1, uv, s < lit ? hot : off, 3);
            }
            m.pulse = 0;
        }
    }
}
