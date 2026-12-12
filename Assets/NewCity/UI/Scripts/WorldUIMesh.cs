using System.Collections.Generic;
using UnityEngine;

namespace HooliganManager.NewCity.UI
{
    /// <summary>Small mesh builder for world UI pieces: quads, 9-slices, ring bands and bevelled slabs.</summary>
    public sealed class WorldUIMesh
    {
        public readonly List<Vector3> V = new List<Vector3>();
        public readonly List<Vector2> UV = new List<Vector2>();
        public readonly List<Vector2> UV2 = new List<Vector2>();
        public readonly List<Color> C = new List<Color>();
        public readonly List<int> T = new List<int>();

        public float pulse, phase;   // applied to vertices added from now on

        public void Clear() { V.Clear(); UV.Clear(); UV2.Clear(); C.Clear(); T.Clear(); }

        void Add(Vector3 p, Vector2 uv, Color c)
        {
            V.Add(p); UV.Add(uv); C.Add(c); UV2.Add(new Vector2(phase, pulse));
        }

        /// <summary>Quad from four corners: bottom-left, bottom-right, top-right, top-left.</summary>
        public void Quad(Vector3 bl, Vector3 br, Vector3 tr, Vector3 tl, Rect uv, Color c)
        {
            int i = V.Count;
            Add(bl, new Vector2(uv.xMin, uv.yMin), c);
            Add(br, new Vector2(uv.xMax, uv.yMin), c);
            Add(tr, new Vector2(uv.xMax, uv.yMax), c);
            Add(tl, new Vector2(uv.xMin, uv.yMax), c);
            T.Add(i); T.Add(i + 2); T.Add(i + 1);
            T.Add(i); T.Add(i + 3); T.Add(i + 2);
        }

        /// <summary>Quad in the local XY plane (faces -Z, i.e. towards a camera looking down +Z).</summary>
        public void QuadXY(Rect r, float z, Rect uv, Color c) =>
            Quad(new Vector3(r.xMin, r.yMin, z), new Vector3(r.xMax, r.yMin, z), new Vector3(r.xMax, r.yMax, z), new Vector3(r.xMin, r.yMax, z), uv, c);

        /// <summary>Quad lying in the XZ plane at height y (seen from above).</summary>
        public void QuadXZ(Vector3 centre, Vector3 right, Vector3 forward, Rect uv, Color c) =>
            Quad(centre - right - forward, centre + right - forward, centre + right + forward, centre - right + forward, uv, c);

        /// <summary>9-slice in XY: mesh border sizes in local units, UV border as fractions of the element.</summary>
        public void NineSliceXY(Rect r, float z, Rect uv, Vector4 borderFrac, float borderUnits, Color c)
        {
            float[] xs = { r.xMin, r.xMin + borderUnits, r.xMax - borderUnits, r.xMax };
            float[] ys = { r.yMin, r.yMin + borderUnits, r.yMax - borderUnits, r.yMax };
            float[] us = { uv.xMin, uv.xMin + uv.width * borderFrac.x, uv.xMax - uv.width * borderFrac.z, uv.xMax };
            float[] vs = { uv.yMin, uv.yMin + uv.height * borderFrac.y, uv.yMax - uv.height * borderFrac.w, uv.yMax };
            for (int j = 0; j < 3; j++)
                for (int i = 0; i < 3; i++)
                    QuadXY(Rect.MinMaxRect(xs[i], ys[j], xs[i + 1], ys[j + 1]), z, Rect.MinMaxRect(us[i], vs[j], us[i + 1], vs[j + 1]), c);
        }

        /// <summary>
        /// Flat ring band on the XZ plane. The band texture runs across the width (V). segments = geometry pieces;
        /// gap = fraction of each piece left empty (dashes). colourOf(i) colours piece i.
        /// </summary>
        public void Ring(Vector3 centre, float radius, float width, int segments, Rect uv, float gap,
                         System.Func<int, Color> colourOf, int subdiv = 4)
        {
            for (int s = 0; s < segments; s++)
            {
                float a0 = (s + gap * 0.5f) / segments * Mathf.PI * 2f;
                float a1 = (s + 1 - gap * 0.5f) / segments * Mathf.PI * 2f;
                Arc(centre, radius, width, a0, a1, uv, colourOf(s), subdiv);
            }
        }

        /// <summary>Ring band piece from angle a0 to a1 (radians) on the XZ plane.</summary>
        public void Arc(Vector3 centre, float radius, float width, float a0, float a1, Rect uv, Color c, int subdiv)
        {
            float u = uv.center.x, ri = radius - width * 0.5f, ro = radius + width * 0.5f;
            var bandUV = Rect.MinMaxRect(u, uv.yMin, u, uv.yMax);
            for (int k = 0; k < subdiv; k++)
            {
                float b0 = Mathf.Lerp(a0, a1, (float)k / subdiv), b1 = Mathf.Lerp(a0, a1, (float)(k + 1) / subdiv);
                Vector3 d0 = new Vector3(Mathf.Cos(b0), 0, Mathf.Sin(b0)), d1 = new Vector3(Mathf.Cos(b1), 0, Mathf.Sin(b1));
                Quad(centre + d0 * ri, centre + d1 * ri, centre + d1 * ro, centre + d0 * ro, bandUV, c);
            }
        }

        /// <summary>Bevelled slab (3D button / panel): top face 9-sliced with `top`, sides and bevel shaded solid.</summary>
        public void Slab(Vector3 size, float bevel, Rect top, Vector4 borderFrac, float borderUnits, Vector2 solidUV, Color c)
        {
            float hx = size.x * 0.5f, hz = size.z * 0.5f, y0 = 0f, y1 = size.y;
            Color side = new Color(c.r * 0.55f, c.g * 0.55f, c.b * 0.55f, c.a);
            Color lip = new Color(c.r * 0.8f, c.g * 0.8f, c.b * 0.8f, c.a);
            var s = new Rect(solidUV, Vector2.zero);
            // top face (9-slice, lying in XZ, faces up): build in XY then map (x, y) -> (x, y1, y)
            int start = V.Count;
            NineSliceXY(new Rect(-hx + bevel, -hz + bevel, size.x - 2 * bevel, size.z - 2 * bevel), 0, top, borderFrac, borderUnits, c);
            for (int i = start; i < V.Count; i++) V[i] = new Vector3(V[i].x, y1, V[i].y);
            // bevel ring (top edge) and vertical sides
            Vector3[] outer = { new Vector3(-hx, 0, -hz), new Vector3(hx, 0, -hz), new Vector3(hx, 0, hz), new Vector3(-hx, 0, hz) };
            Vector3[] inner = { new Vector3(-hx + bevel, 0, -hz + bevel), new Vector3(hx - bevel, 0, -hz + bevel),
                                new Vector3(hx - bevel, 0, hz - bevel), new Vector3(-hx + bevel, 0, hz - bevel) };
            float yb = y1 - bevel * 0.6f;
            for (int e = 0; e < 4; e++)
            {
                int n = (e + 1) % 4;
                Quad(outer[e] + Vector3.up * yb, outer[n] + Vector3.up * yb, inner[n] + Vector3.up * y1, inner[e] + Vector3.up * y1, s, e == 0 ? lip : c);
                Quad(outer[e] + Vector3.up * y0, outer[n] + Vector3.up * y0, outer[n] + Vector3.up * yb, outer[e] + Vector3.up * yb, s, e == 0 ? side : side * 0.85f);
            }
        }

        public void ApplyTo(Mesh m)
        {
            m.Clear();
            m.SetVertices(V);
            m.SetUVs(0, UV);
            m.SetUVs(1, UV2);
            m.SetColors(C);
            m.SetTriangles(T, 0, true);
        }

        public static Mesh NewMesh(string name) => new Mesh { name = name, hideFlags = HideFlags.DontSave };
    }
}
