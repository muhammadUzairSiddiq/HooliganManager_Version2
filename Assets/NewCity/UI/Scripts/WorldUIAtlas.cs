using System;
using System.Collections.Generic;
using UnityEngine;

namespace HooliganManager.NewCity.UI
{
    /// <summary>
    /// Rects of the WP12 world UI atlas (T_WorldUI_Atlas.png), generated from WorldUI_Atlas.json by the editor builder.
    /// Pixel rects are bottom-left based; UV() returns a half-texel-inset UV rect.
    /// </summary>
    [CreateAssetMenu(menuName = "Hooligan/New City/World UI Atlas")]
    public sealed class WorldUIAtlas : ScriptableObject
    {
        [Serializable]
        public struct Entry
        {
            public string name;
            public RectInt pixels;
            public Vector4 border;   // left, bottom, right, top in pixels (9-slice)
        }

        public Texture2D texture;
        public int size = 1024;
        public List<Entry> entries = new List<Entry>();

        Dictionary<string, Entry> map;

        public bool TryGet(string name, out Entry e)
        {
            if (map == null || map.Count != entries.Count)
            {
                map = new Dictionary<string, Entry>(entries.Count);
                foreach (var x in entries) map[x.name] = x;
            }
            return map.TryGetValue(name, out e);
        }

        public Entry Get(string name)
        {
            if (TryGet(name, out var e)) return e;
            Debug.LogWarning($"[WorldUI] atlas has no '{name}'");
            return entries.Count > 0 ? entries[0] : default;
        }

        public Rect UV(string name)
        {
            var p = Get(name).pixels;
            float s = size, h = 0.5f / size;
            return new Rect(p.x / s + h, p.y / s + h, p.width / s - 2 * h, p.height / s - 2 * h);
        }

        /// <summary>UV of a single texel in the middle of an element (solid fills, e.g. slab sides).</summary>
        public Vector2 CentreUV(string name)
        {
            var p = Get(name).pixels;
            return new Vector2((p.x + p.width * 0.5f) / size, (p.y + p.height * 0.5f) / size);
        }

        /// <summary>9-slice border as fractions of the element (left, bottom, right, top).</summary>
        public Vector4 BorderFraction(string name)
        {
            var e = Get(name);
            return new Vector4(e.border.x / e.pixels.width, e.border.y / e.pixels.height,
                               e.border.z / e.pixels.width, e.border.w / e.pixels.height);
        }

        public float Aspect(string name)
        {
            var p = Get(name).pixels;
            return (float)p.width / p.height;
        }
    }
}
