using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace HooliganManager.UIKit.Wp15
{
    public enum Wp15PortraitTeam { Crew, Rival, Police }

    /// <summary>
    /// 24 Dec theme "Floodlit Night", gameplay only (menus stay character-free): the frame around a unit portrait in the HUD
    /// (squad rows, crew sheet, selected-unit card, police team rows).
    /// - A rounded square, masked, filled with a navy-to-team gradient: green crew, red rivals, steel-blue police.
    /// - The portrait (256 px head-and-shoulders with a transparent background, from CharacterPortraitRegistry) sits on the bottom
    ///   edge, so the shoulders are cut by the frame.
    /// - A soft inner shadow at the bottom and a 1 px gold hairline.
    /// - Selected = gold glow behind and a brighter rim.
    /// Builds inside an existing slot rect, so the layout of the caller is unchanged. Generated sprites are cached (no per-frame allocation).
    /// </summary>
    public sealed class Wp15PortraitFrame : MonoBehaviour
    {
        static readonly Color Navy = new Color(.035f, .075f, .14f, 1f);
        static readonly Color Gold = new Color(.95f, .71f, .27f, 1f);
        static Sprite rounded, rimSprite, shade; static readonly Dictionary<Wp15PortraitTeam, Texture2D> grads = new Dictionary<Wp15PortraitTeam, Texture2D>();

        Image glow, rim, art, fallback; RawImage grad; RectTransform slot; bool selected = true; float artHeight; Wp15PortraitTeam team; bool built;

        /// <summary>The frame is used when the glass theme is in (otherwise callers keep their old portrait).</summary>
        public static bool Use => Wp15Glass.Available;

        /// <summary>Builds the frame inside <paramref name="slotRect"/> (idempotent) and returns it.</summary>
        public static Wp15PortraitFrame Build(RectTransform slotRect, Wp15PortraitTeam team)
        {
            var f = slotRect.GetComponent<Wp15PortraitFrame>(); if (!f) f = slotRect.gameObject.AddComponent<Wp15PortraitFrame>();
            if (!f.built) f.Make(slotRect, team); else f.SetTeam(team);
            return f;
        }

        void Make(RectTransform s, Wp15PortraitTeam t)
        {
            built = true; slot = s; team = t;
            float w = Mathf.Max(8f, s.rect.width), h = Mathf.Max(8f, s.rect.height), m = Mathf.Min(w, h);
            float ppu = Mathf.Clamp(12f / (.18f * m), .25f, 4f);   // corner radius about 18 % of the short side

            glow = Img("SelectGlow", s, Wp15Atlas.Get("glow"), new Color(Gold.r, Gold.g, Gold.b, .85f));
            Wp15Ui.Fill(glow.rectTransform, -m * .32f, -m * .32f, -m * .32f, -m * .32f);

            var mask = Img("Mask", s, Rounded, Color.white); mask.type = Image.Type.Sliced; mask.pixelsPerUnitMultiplier = ppu;
            Wp15Ui.Fill(mask.rectTransform); mask.gameObject.AddComponent<Mask>().showMaskGraphic = false;

            grad = new GameObject("Gradient", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
            grad.transform.SetParent(mask.transform, false); grad.raycastTarget = false; Wp15Ui.Fill(grad.rectTransform);

            fallback = Img("Emblem", mask.transform, null, Color.white); fallback.preserveAspect = true;
            Wp15Ui.Fill(fallback.rectTransform, m * .16f, m * .16f, m * .16f, m * .16f); fallback.enabled = false;

            art = Img("Portrait", mask.transform, null, Color.white); art.preserveAspect = true;
            var ar = art.rectTransform; ar.anchorMin = ar.anchorMax = ar.pivot = new Vector2(.5f, 0f);
            artHeight = h; ar.sizeDelta = new Vector2(h, h); ar.anchoredPosition = Vector2.zero; art.enabled = false;

            var sh = Img("InnerShadow", mask.transform, Shade, new Color(0f, 0f, 0f, .55f));
            var sr = sh.rectTransform; sr.anchorMin = Vector2.zero; sr.anchorMax = new Vector2(1f, .34f); sr.offsetMin = sr.offsetMax = Vector2.zero;

            rim = Img("Hairline", s, RimSprite, Gold); rim.type = Image.Type.Sliced; rim.pixelsPerUnitMultiplier = ppu; Wp15Ui.Fill(rim.rectTransform);

            SetTeam(t); SetSelected(false);
        }

        static Image Img(string name, Transform parent, Sprite sp, Color c)
        {
            var i = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            i.transform.SetParent(parent, false); i.sprite = sp; i.color = c; i.raycastTarget = false; return i;
        }

        /// <summary>Shows <paramref name="portrait"/>; with none, the <paramref name="emblem"/> (crest / helmet) sits centred on the gradient.</summary>
        public void Set(Sprite portrait, Sprite emblem = null)
        {
            if (!built) return;
            if (art.sprite != portrait) art.sprite = portrait;
            // full height always, so the whole head is inside; a wider picture loses only its shoulders at the sides
            if (portrait) art.rectTransform.sizeDelta = new Vector2(artHeight * portrait.rect.width / portrait.rect.height, artHeight);
            art.enabled = portrait;
            fallback.sprite = emblem; fallback.enabled = !portrait && emblem;
        }

        public bool HasPortrait => built && art.enabled;

        public void SetSelected(bool on)
        {
            if (!built || on == selected) return;
            selected = on;
            glow.enabled = on;
            rim.color = on ? new Color(1f, .88f, .54f, 1f) : new Color(Gold.r, Gold.g, Gold.b, .75f);
            // HUD juice: a newly selected portrait pops and its gold ring pulses while selected
            if (Application.isPlaying)
            {
                var pulse = glow.GetComponent<Wp15Pulse>(); if (!pulse && on) { pulse = glow.gameObject.AddComponent<Wp15Pulse>(); pulse.fade = glow; pulse.fadeMin = .45f; pulse.amount = .04f; pulse.speed = 3f; }
                if (pulse) pulse.enabled = on;
                if (on) Wp15Motion.Pop((RectTransform)transform, 0f, .85f, .22f);
            }
        }

        public void SetTeam(Wp15PortraitTeam t)
        {
            team = t; if (grad) grad.texture = Gradient(t);
        }

        // ---- generated sprites (cached) ------------------------------------------------------------------------------

        static Texture2D Gradient(Wp15PortraitTeam t)
        {
            if (grads.TryGetValue(t, out var tex) && tex) return tex;
            var th = Wp15Theme.Current;
            Color c = t == Wp15PortraitTeam.Rival ? th.rival : t == Wp15PortraitTeam.Police ? new Color(.30f, .48f, .70f) : th.firm;
            c = Color.Lerp(Navy, c, .78f);
            tex = new Texture2D(1, 64, TextureFormat.RGBA32, false) { name = "Portrait gradient " + t, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var px = new Color[64];
            for (int y = 0; y < 64; y++) { float k = y / 63f; px[y] = Color.Lerp(c, Navy, Mathf.SmoothStep(0f, 1f, k * 1.15f)); }   // bottom = team colour, top = navy
            tex.SetPixels(px); tex.Apply(false, true); grads[t] = tex; return tex;
        }

        static Sprite Rounded => rounded ? rounded : rounded = RoundedRect("Portrait mask", false);
        static Sprite RimSprite => rimSprite ? rimSprite : rimSprite = RoundedRect("Portrait hairline", true);

        static Sprite RoundedRect(string name, bool lineOnly)
        {
            const int size = 64; const float radius = 12f, line = 1.6f;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { name = name, wrapMode = TextureWrapMode.Clamp };
            var px = new Color[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dx = Mathf.Max(Mathf.Abs(x + .5f - size / 2f) - (size / 2f - radius), 0f);
                    float dy = Mathf.Max(Mathf.Abs(y + .5f - size / 2f) - (size / 2f - radius), 0f);
                    float d = Mathf.Sqrt(dx * dx + dy * dy) - radius;   // < 0 inside the rounded shape
                    // straight edges: distance to the nearest side
                    float edge = Mathf.Min(Mathf.Min(x + .5f, size - x - .5f), Mathf.Min(y + .5f, size - y - .5f));
                    float inside = dx > 0f && dy > 0f ? -d : edge;
                    float a = lineOnly ? Mathf.Clamp01(inside + .5f) * Mathf.Clamp01(line - inside + .5f) : Mathf.Clamp01(inside + .5f);
                    px[y * size + x] = new Color(1f, 1f, 1f, a);
                }
            tex.SetPixels(px); tex.Apply(false, true);
            return Sprite.Create(tex, new Rect(0, 0, size, size), Vector2.one * .5f, 100f, 0, SpriteMeshType.FullRect, Vector4.one * 16f);
        }

        static Sprite Shade
        {
            get
            {
                if (shade) return shade;
                var tex = new Texture2D(1, 32, TextureFormat.RGBA32, false) { name = "Portrait inner shadow", wrapMode = TextureWrapMode.Clamp };
                var px = new Color[32];
                for (int y = 0; y < 32; y++) { float k = 1f - y / 31f; px[y] = new Color(1f, 1f, 1f, k * k); }   // dark at the bottom edge
                tex.SetPixels(px); tex.Apply(false, true);
                return shade = Sprite.Create(tex, new Rect(0, 0, 1, 32), new Vector2(.5f, .5f), 100f);
            }
        }
    }
}
