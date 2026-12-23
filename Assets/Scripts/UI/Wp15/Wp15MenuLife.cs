using UnityEngine;
using UnityEngine.UI;

namespace HooliganManager.UIKit.Wp15
{
    /// <summary>
    /// 24 Dec flair pass 2: the menus come alive without a 3D scene or new layout.
    /// - Slow camera drift over the menu art (Ken Burns on the cover RawImage uvRect: 7 % zoom, slow figure-eight pan).
    /// - Three floodlight beams from the top edge sweeping slowly (soft white, additive look by low alpha).
    /// - Drifting smoke puffs and flare sparks (green/gold for Hooligan, blue/white for Police) rising through the frame.
    /// - Posed WP6b character art (Resources/Wp15/Portraits leader / commander) with an idle breathe.
    /// 3 + 18 images built once, Update writes only uvRect / positions / colours (no allocation, no layout). Reduced motion = still frame.
    /// In edit mode (screenshot tools) everything is built in a fixed, good-looking pose so captures show it.
    /// </summary>
    public sealed class Wp15MenuLife : MonoBehaviour
    {
        const int Puffs = 18;
        RawImage cover; Rect baseUv, lastWritten; bool haveBase;
        RectTransform[] beam; Image[] beamImg; float[] beamBase;
        RectTransform[] puff; Image[] puffImg; Vector4[] puffState; Color[] puffColor;   // state: x0, speed, phase, size
        RectTransform area; bool police; float seed;

        static bool Moving => Application.isPlaying && !Wp15Motion.Reduced;

        /// <summary>Adds drift + beams + particles to a screen background (<paramref name="back"/> = the Wp15Screen Back layer).</summary>
        public static Wp15MenuLife Attach(RectTransform back, bool police, bool onTop = false)
        {
            if (!back) return null;
            var life = back.gameObject.GetComponent<Wp15MenuLife>(); if (life) return life;
            life = back.gameObject.AddComponent<Wp15MenuLife>(); life.police = police; life.area = back;
            var c = back.GetComponentInChildren<Wp15CoverImage>(true); life.cover = c ? c.image : null;
            life.Build(onTop ? back.childCount : c ? c.transform.GetSiblingIndex() + 1 : 0);
            return life;
        }

        /// <summary>Posed character art (leader / commander) with an idle breathe; pivot at the feet. Returns the image (null when missing).</summary>
        public static Image Character(Transform parent, string portrait, Wp15Anchor a, float x, float y, float size, bool mirror = false)
        {
            var tex = Resources.Load<Texture2D>("Wp15/Portraits/" + portrait); if (!tex) return null;
            var sp = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(.5f, 0f), 100f);
            var shadow = Wp15Ui.Image("CharShadow_" + portrait, parent, a, x, y - size * .02f, size * .8f, size * .12f, Wp15Atlas.Get("glow"), new Color(0, 0, 0, .55f));
            var img = Wp15Ui.Image("Char_" + portrait, parent, a, x, y, size, size, sp, Color.white);
            img.preserveAspect = true;
            if (mirror) img.rectTransform.localScale = new Vector3(-1, 1, 1);
            var rim = img.gameObject.AddComponent<Outline>(); rim.effectColor = new Color(1f, 1f, 1f, .12f); rim.effectDistance = new Vector2(2, 2);
            var dropShadow = img.gameObject.AddComponent<Shadow>(); dropShadow.effectColor = new Color(0, 0, 0, .5f); dropShadow.effectDistance = new Vector2(6, -6);
            var idle = img.gameObject.AddComponent<Wp15Idle>(); idle.mirror = mirror;
            shadow.transform.SetSiblingIndex(img.transform.GetSiblingIndex());
            return img;
        }

        void Build(int index)
        {
            seed = Random.value * 10f;
            var glow = Wp15Atlas.Get("glow"); var shine = Wp15Atlas.Get("shine");
            // floodlight beams: pivot at the top, long soft bands
            beam = new RectTransform[3]; beamImg = new Image[3]; beamBase = new float[] { -24f, 8f, 30f };
            float[] bx = { .12f, .55f, .88f };
            for (int i = 0; i < 3; i++)
            {
                var img = Wp15Ui.Image("Beam" + i, area, shine, new Color(1f, .97f, .88f, .09f));
                img.preserveAspect = false; img.type = Image.Type.Simple;
                var rt = img.rectTransform; rt.anchorMin = rt.anchorMax = new Vector2(bx[i], 1f); rt.pivot = new Vector2(.5f, 1f);
                rt.sizeDelta = new Vector2(260f, 1500f); rt.anchoredPosition = new Vector2(0, 60f); rt.localRotation = Quaternion.Euler(0, 0, beamBase[i]);
                rt.SetSiblingIndex(index + i);
                beam[i] = rt; beamImg[i] = img;
            }
            // smoke + flares
            puff = new RectTransform[Puffs]; puffImg = new Image[Puffs]; puffState = new Vector4[Puffs]; puffColor = new Color[Puffs];
            Color a = police ? new Color(.35f, .6f, 1f) : new Color(.2f, .95f, .45f), b = police ? new Color(.9f, .95f, 1f) : new Color(1f, .78f, .25f);
            for (int i = 0; i < Puffs; i++)
            {
                bool smoke = i < 7;
                var img = Wp15Ui.Image(smoke ? "Smoke" : "Flare", area, glow, Color.clear);
                img.preserveAspect = false; img.type = Image.Type.Simple;
                var rt = img.rectTransform; rt.anchorMin = rt.anchorMax = Vector2.zero; rt.pivot = new Vector2(.5f, .5f);
                rt.SetSiblingIndex(index + 3 + i);
                float size = smoke ? Random.Range(260f, 520f) : Random.Range(12f, 26f);
                puffState[i] = new Vector4(Random.value, smoke ? Random.Range(.012f, .025f) : Random.Range(.05f, .11f), Random.value, size);
                puffColor[i] = smoke ? new Color(.75f, .8f, .88f, Random.Range(.05f, .09f)) : (i % 3 == 0 ? Color.Lerp(b, Color.white, .3f) : i % 2 == 0 ? a : b);
                if (!smoke) puffColor[i].a = Random.Range(.55f, .9f);
                puff[i] = rt; puffImg[i] = img;
            }
            Pose(Application.isPlaying ? Time.unscaledTime : 3.7f);
        }

        void Update() { if (Moving) Pose(Time.unscaledTime); }

        void Pose(float t)
        {
            var size = area.rect.size; if (size.x <= 0f) size = new Vector2(2400f, 1080f);
            // Ken Burns drift on the cover
            if (cover)
            {
                if (!haveBase || cover.uvRect != lastWritten) { baseUv = cover.uvRect; haveBase = true; }
                const float zoom = .93f;
                float w = baseUv.width * zoom, h = baseUv.height * zoom, fx = .5f + .5f * Mathf.Sin(t * .07f + seed), fy = .5f + .5f * Mathf.Sin(t * .11f + seed * 1.7f);
                var uv = new Rect(baseUv.x + (baseUv.width - w) * fx, baseUv.y + (baseUv.height - h) * fy, w, h);
                cover.uvRect = uv; lastWritten = uv;
            }
            for (int i = 0; i < beam.Length; i++)
            {
                beam[i].localRotation = Quaternion.Euler(0, 0, beamBase[i] + 9f * Mathf.Sin(t * (.21f + i * .05f) + i * 2.1f));
                var c = beamImg[i].color; c.a = .07f + .035f * (.5f + .5f * Mathf.Sin(t * .6f + i)); beamImg[i].color = c;
            }
            for (int i = 0; i < Puffs; i++)
            {
                var s = puffState[i];
                float k = Mathf.Repeat(s.z + t * s.y, 1f);   // 0 → 1 rise
                float x = (s.x + .04f * Mathf.Sin(t * .5f + i)) * size.x, y = Mathf.Lerp(-.1f, 1.05f, k) * size.y;
                puff[i].anchoredPosition = new Vector2(x, y);
                float sz = s.w * (i < 7 ? Mathf.Lerp(.7f, 1.3f, k) : 1f);
                puff[i].sizeDelta = new Vector2(sz, sz);
                var c = puffColor[i]; c.a *= Mathf.Clamp01(k * 6f) * Mathf.Clamp01((1f - k) * 4f); puffImg[i].color = c;
            }
        }
    }

    /// <summary>Idle breathe for posed character art: tiny vertical squash and sway (pivot at the feet).</summary>
    public sealed class Wp15Idle : MonoBehaviour
    {
        public bool mirror; float phase;
        void OnEnable() => phase = Random.value * 6f;
        void Update()
        {
            if (Wp15Motion.Reduced) return;
            float t = Time.unscaledTime + phase;
            float sy = 1f + .012f * Mathf.Sin(t * 2.1f), sx = 1f - .006f * Mathf.Sin(t * 2.1f);
            transform.localScale = new Vector3(mirror ? -sx : sx, sy, 1f);
            transform.localRotation = Quaternion.Euler(0, 0, .8f * Mathf.Sin(t * .9f));
        }
    }
}
