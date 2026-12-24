using System.Collections.Generic;
using UnityEngine;

namespace HooliganManager.UIKit.Wp15
{
    /// <summary>
    /// 24 Dec UI kit: detailed 3D-rendered icons (Tools/Blender/ui_icons3d.py, Docs/Recovery/UI/UI_Style_Guide.md).
    /// Resources/Wp15/wp15_icons3d.png is a grid atlas; wp15_icons3d_index.txt lists "cols cell" then one sprite name per cell
    /// ("icon_gear", "cur_cash"...). Wp15Atlas.Get asks here first, so every screen and both HUDs pick the 3D set up without
    /// changes; anything not rendered falls back to the 2-tone style atlas. Sprites are made once and cached.
    /// </summary>
    public static class Wp15Icons3D
    {
        public const string TexturePath = "Wp15/wp15_icons3d", IndexPath = "Wp15/wp15_icons3d_index";
        static Texture2D texture; static bool tried; static int cols, cell;
        static readonly Dictionary<string, int> index = new Dictionary<string, int>();
        static readonly Dictionary<string, Sprite> cache = new Dictionary<string, Sprite>();

        static bool Load()
        {
            if (texture) return true;
            if (tried) return false; tried = true;
            var list = Resources.Load<TextAsset>(IndexPath); texture = Resources.Load<Texture2D>(TexturePath);
            if (!list || !texture) { texture = null; return false; }
            texture.hideFlags |= HideFlags.DontUnloadUnusedAsset;
            var lines = list.text.Replace("\r", "").Split('\n');
            var head = lines[0].Split(' ');
            if (head.Length < 2 || !int.TryParse(head[0], out cols) || !int.TryParse(head[1], out cell) || cols <= 0 || cell <= 0) { texture = null; return false; }
            index.Clear();
            for (int i = 1; i < lines.Length; i++) if (lines[i].Length > 0) index[lines[i]] = i - 1;
            return true;
        }

        public static bool Available => Load();

        /// <summary>Sprite for "icon_x" / "cur_x", or null when the 3D set has none.</summary>
        public static Sprite Get(string name)
        {
            if (string.IsNullOrEmpty(name) || !Load()) return null;
            if (cache.TryGetValue(name, out var s) && s) return s;
            if (!index.TryGetValue(name, out int i)) return null;
            float scale = texture.width / (float)(cols * cell);   // the importer may have downsized the atlas
            float c = cell * scale; int rows = Mathf.RoundToInt(texture.height / c);
            var r = new Rect((i % cols) * c, (rows - 1 - i / cols) * c, c, c);
            if (r.yMin < 0) return null;
            s = Sprite.Create(texture, r, new Vector2(.5f, .5f), 100f, 0, SpriteMeshType.FullRect);
            s.name = "wp15i3d_" + name; s.hideFlags |= HideFlags.DontUnloadUnusedAsset;
            cache[name] = s; return s;
        }

        static Sprite panel; static bool panelTried, missing;
        /// <summary>9-slice framed panel (dark leather fill, steel trim, rivets, inset inner shadow) from wp15_panel3d.png; null when missing.</summary>
        public static Sprite Panel
        {
            get
            {
                if (panel) return panel;   // 24 Dec: a runtime sprite dies with Play mode: with domain reload off the cached reference stays non-null-but-destroyed, which `??` hands to the Image (white panels). Rebuild it instead.
                panel = null; if (panelTried && missing) return null; panelTried = true;
                var t = Resources.Load<Texture2D>("Wp15/wp15_panel3d"); if (!t) { missing = true; return null; }
                t.hideFlags |= HideFlags.DontUnloadUnusedAsset; float b = 34f * t.width / 256f;
                panel = Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(.5f, .5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(b, b, b, b));
                panel.name = "wp15i3d_panel"; panel.hideFlags |= HideFlags.DontUnloadUnusedAsset; return panel;
            }
        }

        /// <summary>True for a sprite from the 3D set (full colour: tint white, never with a text colour).</summary>
        public static bool Is(Sprite s) => s && texture && s.texture == texture;
    }
}
