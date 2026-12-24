using System.Collections.Generic;
using UnityEngine;

namespace HooliganManager.UIKit.Wp15
{
    /// <summary>
    /// 24 Dec flair pass: second WP15 texture, Resources/Wp15/wp15_style.png (1024², baked by
    /// Docs/Recovery/New_City/WP15_UI_Assets/style/bake_style.ps1). 2-tone FILLED icons with a thick dark outline, drop shadow and
    /// gloss (all commands incl. Police intervene/separate/support/block, top-bar stats, shop, currencies), the 3D button pieces
    /// (btnBase / btnBody / btnGloss), icon badge + gloss, ripple, burst ring, selection ring, big stars and light rays.
    /// Sprites are cut once and cached. Wp15Atlas.Get routes "icon_*" and "cur_*" here first, so every screen picks the new icons up.
    /// </summary>
    public static partial class Wp15StyleAtlas
    {
        public const string TexturePath = "Wp15/wp15_style";

        readonly struct E
        {
            public readonly string name; public readonly Rect rect; public readonly Vector4 border;
            public E(string n, int x, int y, int w, int h, int l, int b, int r, int t) { name = n; rect = new Rect(x, y, w, h); border = new Vector4(l, b, r, t); }
        }

        static Texture2D texture; static bool missing;
        static readonly Dictionary<string, Sprite> cache = new Dictionary<string, Sprite>(80);
        static Dictionary<string, int> index;

        public static Texture2D Texture
        {
            get
            {
                if (texture || missing) return texture;
                texture = Resources.Load<Texture2D>(TexturePath); missing = !texture;
                if (texture) texture.hideFlags |= HideFlags.DontUnloadUnusedAsset;
                return texture;
            }
        }

        public static bool Available => Texture;

        /// <summary>Sprite by name ("icon_move", "cur_gems", "btnBody", "badge2"...). Null when missing.</summary>
        public static Sprite Get(string name)
        {
            if (string.IsNullOrEmpty(name)) return null;
            if (cache.TryGetValue(name, out var s) && s) return s;
            if (index == null) { index = new Dictionary<string, int>(Table.Length); for (int i = 0; i < Table.Length; i++) index[Table[i].name] = i; }
            if (!index.TryGetValue(name, out int k) || !Texture) return null;
            var e = Table[k];
            s = Sprite.Create(Texture, e.rect, new Vector2(.5f, .5f), 100f, 0, SpriteMeshType.FullRect, e.border);
            s.name = "wp15s_" + name; s.hideFlags |= HideFlags.DontUnloadUnusedAsset;
            cache[name] = s;
            return s;
        }

        /// <summary>True when <paramref name="s"/> is a full-colour style icon (tint it white, never with a text colour).</summary>
        public static bool IsStyleSprite(Sprite s) => (s && texture && s.texture == texture) || Wp15Icons3D.Is(s);   // 3D icons are full colour too
    }
}
