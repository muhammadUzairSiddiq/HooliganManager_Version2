using System.Collections.Generic;
using UnityEngine;

namespace HooliganManager.UIKit.Wp15
{
    /// <summary>
    /// 24 Dec "Floodlit Night" theme (developer-approved mockups, Artifacts/UI/Mockups): dark navy glass 9-slices with a thin
    /// gold (Hooligan) or steel-blue (Police) hairline. PNGs in Resources/Wp15/wp15_glass_*.png are drawn at 2x and built at
    /// 200 ppu, so a 48 px slice shows as 24 units. Missing file = null and callers keep the older look.
    /// Sprites are rebuilt when Play mode destroyed them (no "??" on a Unity object: the dead reference is non-null).
    /// </summary>
    public static class Wp15Glass
    {
        public const float Ppu = 200f;
        static readonly Dictionary<string, Sprite> cache = new Dictionary<string, Sprite>();
        static readonly HashSet<string> missing = new HashSet<string>();

        /// <summary>Hooligan gold hairline; police steel.</summary>
        public static readonly Color Gold = Wp15Theme.Hex(0xF2B544), GoldLight = Wp15Theme.Hex(0xFFE08A), Steel = Wp15Theme.Hex(0x8FC0FF),
            Muted = Wp15Theme.Hex(0xA9B6C8), Body = Wp15Theme.Hex(0xC8D4E2), Ink = Wp15Theme.Hex(0x070B12);

        static Sprite Get(string name, float border)
        {
            if (cache.TryGetValue(name, out var s) && s) return s;
            if (missing.Contains(name)) return null;
            var t = Resources.Load<Texture2D>("Wp15/wp15_glass_" + name);
            if (!t) { missing.Add(name); return null; }
            t.hideFlags |= HideFlags.DontUnloadUnusedAsset;
            float b = border;   // importer never downsizes these (<= 192 px)
            s = Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(.5f, .5f), Ppu, 0, SpriteMeshType.FullRect, new Vector4(b, b, b, b));
            s.name = "wp15glass_" + name; s.hideFlags |= HideFlags.DontUnloadUnusedAsset;
            cache[name] = s; return s;
        }

        public static bool Available => Panel(false);

        /// <summary>Glass panel: gold hairline (Hooligan / frontend) or steel-blue (Police).</summary>
        public static Sprite Panel(bool police) => police ? Get("steel", 48) ?? Get("panel", 48) : Get("panel", 48);
        /// <summary>Round icon button / ghost button face: lit navy, gold line.</summary>
        public static Sprite Round => Get("round", 56);
        /// <summary>Command tile face: lit navy, steel line.</summary>
        public static Sprite Tile => Get("tile", 56);
        /// <summary>Currency / timer pill.</summary>
        public static Sprite Pill => Get("pill", 39);
        /// <summary>Soft row inside a panel (objectives, rewards, scorecard).</summary>
        public static Sprite Row => Get("row", 32);
        /// <summary>White rounded ring for selection glows (tint gold / blue).</summary>
        public static Sprite Ring => Get("ring", 56);

        /// <summary>Thin gold hairline (fades out at both ends) as a plain image; parent decides size.</summary>
        public static UnityEngine.UI.Image Hairline(Transform parent, float alpha = .6f)
        {
            var img = Wp15Ui.Image("Hairline", parent, null, new Color(Gold.r, Gold.g, Gold.b, alpha * .6f));
            img.raycastTarget = false; return img;
        }
    }
}
