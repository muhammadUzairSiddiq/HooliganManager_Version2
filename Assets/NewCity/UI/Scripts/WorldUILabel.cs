using TMPro;
using UnityEngine;

namespace HooliganManager.NewCity.UI
{
    /// <summary>
    /// Group / area label as in the references: dark rounded plate, team-coloured rim and icon, white bold text,
    /// e.g. "Riot Squad A (12)", "Rival Supporters (72)", "East Gate". Optional heat meter (10 segments) above it.
    /// Faces the camera at a constant screen size. The pivot is the bottom centre of the plate.
    /// </summary>
    [RequireComponent(typeof(WorldUIFacing))]
    public sealed class WorldUILabel : WorldUIElement
    {
        public string title = "Riot Squad A";
        [Tooltip("Shown as \" (n)\" after the title; -1 hides it.")]
        public int count = 12;
        [Tooltip("Second, smaller line, e.g. \"(Patrol)\". Empty hides it.")]
        public string subtitle = "";
        public string icon = "icon_shield";
        public WorldUITeam team = WorldUITeam.Police;
        [Tooltip("Crowd heat 0..1 shown as 10 segments above the plate; -1 hides it.")]
        [Range(-1, 1)] public float meter = -1;
        public bool pulse;

        [Header("Text")]
        public TextMeshPro text;
        public TMP_FontAsset font;
        public Material textMaterial;
        public float fontSize = 4.4f;

        const float Pad = 0.26f, IconSize = 0.62f, IconGap = 0.16f, BorderUnits = 0.3f;

        // Last built values: Set/SetMeter are called every frame by crowd labels; the mesh and the TMP text are rebuilt only on a real change.
        bool builtValid; string builtTitle, builtSubtitle, builtIcon; int builtCount, builtLit; WorldUITeam builtTeam; float builtMeter; bool builtPulse;

        /// <summary>20 Dec developer rule: no floating 3D text in the game. In Play mode every world label keeps its
        /// data (systems still write titles and counts) but draws nothing and builds no text mesh. The screen HUD
        /// (objectives, event feed, squad panel, minimap) carries the information instead.</summary>
        public static bool HideInGame = true;
        bool Hidden => HideInGame && Application.isPlaying;

        void HideRenderers()
        {
            var mr = GetComponent<MeshRenderer>(); if (mr && mr.enabled) mr.enabled = false;
            if (text && text.enabled) text.enabled = false;
        }

        public void Set(string newTitle, int newCount = -1, WorldUITeam newTeam = WorldUITeam.Police, string newIcon = null)
        {
            title = newTitle; count = newCount; team = newTeam;
            if (newIcon != null) icon = newIcon;
            if (Hidden) { HideRenderers(); return; }
            if (builtValid && builtTitle == title && builtCount == count && builtSubtitle == subtitle && builtIcon == icon && builtTeam == team && builtPulse == pulse) return;
            Rebuild();
        }

        static int Lit(float v) => v >= 0 ? Mathf.CeilToInt(v * 10 - 0.001f) : 0;

        public void SetMeter(float value)
        {
            meter = value;
            if (Hidden) { HideRenderers(); return; }
            if (builtValid && (value >= 0) == (builtMeter >= 0) && Mathf.Abs(value - builtMeter) < 0.04f && Lit(value) == builtLit) return;
            Rebuild();
        }

        string Compose()
        {
            string s = count >= 0 ? $"{title} ({count})" : title;
            if (!string.IsNullOrEmpty(subtitle)) s += $"\n<size=80%><color=#C8D0D8>{subtitle}</color></size>";
            return s;
        }

        void EnsureText()
        {
            if (text) return;
            var go = new GameObject("Text");
            go.transform.SetParent(transform, false);
            text = go.AddComponent<TextMeshPro>();
        }

        protected override void Build(WorldUIMesh m)
        {
            if (Hidden) { HideRenderers(); return; }
            EnsureText();
            string s = Compose();
            if (font) text.font = font;
            if (textMaterial) text.fontSharedMaterial = textMaterial;
            if (text.text != s) text.text = s;
            text.fontSize = fontSize;
            text.fontStyle = FontStyles.Bold;
            text.characterSpacing = -1.5f;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.overflowMode = TextOverflowModes.Overflow;
            text.alignment = TextAlignmentOptions.MidlineLeft;
            text.color = Color.white;
            var pref = text.GetPreferredValues(s);
            var mr = text.GetComponent<MeshRenderer>();
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;

            bool hasIcon = !string.IsNullOrEmpty(icon);
            float h = Mathf.Max(1f, pref.y + 0.36f);
            float textX = hasIcon ? Pad + IconSize + IconGap : Pad + 0.08f;
            float w = textX + pref.x + Pad + 0.06f;
            float x0 = -w * 0.5f;
            var c = WorldUIStyle.Of(team);
            m.pulse = pulse ? 1 : 0;

            var plate = new Rect(x0, 0, w, h);
            m.NineSliceXY(plate, 0.002f, atlas.UV("plate_fill"), atlas.BorderFraction("plate_fill"), BorderUnits, WorldUIStyle.PlateFill);
            m.NineSliceXY(plate, 0f, atlas.UV("plate_border"), atlas.BorderFraction("plate_border"), BorderUnits, c);
            if (hasIcon)
                m.QuadXY(new Rect(x0 + Pad, h * 0.5f - IconSize * 0.5f, IconSize, IconSize), -0.004f, atlas.UV(icon), c);

            var rt = text.rectTransform;
            rt.pivot = new Vector2(0, 0.5f);
            rt.sizeDelta = new Vector2(pref.x + 0.1f, pref.y);
            rt.localPosition = new Vector3(x0 + textX, h * 0.5f, -0.02f);
            rt.localRotation = Quaternion.identity;
            rt.localScale = Vector3.one;

            if (meter >= 0)
            {
                const int n = 10;
                float sw = 0.2f, sh = 0.34f, gap = 0.07f, total = n * sw + (n - 1) * gap;
                int lit = Mathf.CeilToInt(meter * n - 0.001f);
                var hot = WorldUIStyle.Heat(meter);
                float y = h + 0.14f;
                m.QuadXY(new Rect(-total * 0.5f - 0.12f, y - 0.08f, total + 0.24f, sh + 0.16f), 0.002f, atlas.UV("plate_fill"), WorldUIStyle.PlateFill);
                for (int i = 0; i < n; i++)
                {
                    m.pulse = meter >= 0.75f && i < lit ? 1 : 0;
                    m.phase = i * 0.07f;
                    m.QuadXY(new Rect(-total * 0.5f + i * (sw + gap), y, sw, sh), 0f, atlas.UV("seg_bar"), i < lit ? hot : WorldUIStyle.MeterOff);
                }
            }
            builtValid = true; builtTitle = title; builtCount = count; builtSubtitle = subtitle; builtIcon = icon; builtTeam = team; builtPulse = pulse; builtMeter = meter;
            builtLit = Lit(meter);
        }
    }
}
