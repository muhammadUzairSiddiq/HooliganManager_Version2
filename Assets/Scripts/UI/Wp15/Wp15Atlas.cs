using System.Collections.Generic;
using UnityEngine;

namespace HooliganManager.UIKit.Wp15
{
    /// <summary>
    /// The single WP15 UI texture (Resources/Wp15/wp15_atlas.png, 1024x1024: 9-slice shapes, 43 icons (van, cell added 23 Dec), 4 crests), sliced at runtime.
    /// Sprites are created once on first use and cached, so screens share one texture and one draw-call batch.
    /// Shape sprites are white or greyscale and tinted with Image.color; currency icons and crests are full colour.
    /// </summary>
    public static partial class Wp15Atlas
    {
        public const string TexturePath = "Wp15/wp15_atlas";
        const float PixelsPerUnit = 100f;

        readonly struct Entry
        {
            public readonly string name; public readonly Rect rect; public readonly Vector4 border;
            public Entry(string n, int x, int y, int w, int h, int l, int b, int r, int t) { name = n; rect = new Rect(x, y, w, h); border = new Vector4(l, b, r, t); }
        }

        static Texture2D texture;
        static readonly Dictionary<string, Sprite> cache = new Dictionary<string, Sprite>(80);
        static Dictionary<string, int> index;

        public static Texture2D Texture => texture ? texture : texture = Resources.Load<Texture2D>(TexturePath);

        /// <summary>Sprite by atlas name ("panel", "button", "icon_move", "cur_gems", "crest_police"...). Null when missing.</summary>
        public static Sprite Get(string name)
        {
            if (string.IsNullOrEmpty(name)) return null;
            if (cache.TryGetValue(name, out var s) && s) return s;
            if ((name.StartsWith("icon_") || name.StartsWith("cur_")) && Wp15Icons3D.Available)   // 24 Dec UI kit: detailed 3D-rendered icons first
            {
                s = Wp15Icons3D.Get(name);
                if (s) { cache[name] = s; return s; }
            }
            // 24 Dec flair pass: filled 2-tone icons and currencies come from wp15_style first (Wp15StyleAtlas); old line icons are the fallback
            if ((name.StartsWith("icon_") || name.StartsWith("cur_")) && Wp15StyleAtlas.Available)
            {
                s = Wp15StyleAtlas.Get(name);
                if (s) { cache[name] = s; return s; }
            }
            if (index == null) { index = new Dictionary<string, int>(Table.Length); for (int i = 0; i < Table.Length; i++) index[Table[i].name] = i; }
            if (!index.TryGetValue(name, out int k) || !Texture) return null;
            var e = Table[k];
            s = Sprite.Create(Texture, e.rect, new Vector2(.5f, .5f), PixelsPerUnit, 0, SpriteMeshType.FullRect, e.border);
            s.name = "wp15_" + name;
            cache[name] = s;
            return s;
        }

        public static bool Has(string name) { Get(name); return cache.ContainsKey(name); }
        public static Sprite Icon(string id)
        {
            var s = Get("icon_" + id); if (s) return s;
            // ids only the style atlas draws (Police intervene / separate / support / block, stop): old-atlas stand-ins
            switch (id) { case "intervene": return Get("icon_backup"); case "separate": return Get("icon_contain"); case "support": return Get("icon_regroup"); case "block": case "stop": return Get("icon_special"); }
            return null;
        }
        public static Sprite Currency(Currency c) => Get(c == global::Currency.Cash ? "cur_cash" : c == global::Currency.Gems ? "cur_gems" : c == global::Currency.Supplies ? "cur_supplies" : "cur_intel");
        public static Sprite Crest(string id) => Get("crest_" + id);
    }
}
