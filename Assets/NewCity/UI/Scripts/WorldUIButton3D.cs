using TMPro;
using UnityEngine;
using UnityEngine.Events;

namespace HooliganManager.NewCity.UI
{
    /// <summary>
    /// 3D command tile (MOVE, CONTAIN, SECURE, ARREST, DISPERSE, RETREAT ...) as a bevelled slab with icon and label on
    /// top, coloured like the reference action bar. Use it in a world-space command wheel or a 3D HUD; call Press()
    /// from your raycast/tap code (a BoxCollider is kept in sync). Panel mode (no command) makes a dark info board.
    /// </summary>
    [RequireComponent(typeof(BoxCollider))]
    public sealed class WorldUIButton3D : WorldUIElement
    {
        public WorldUICommand command = WorldUICommand.Move;
        [Tooltip("Empty = the command name in capitals.")]
        public string label = "";
        public Vector3 size = new Vector3(2.2f, 0.32f, 1.9f);
        public bool panel;
        [Tooltip("Panel mode: body text under the title.")]
        [TextArea] public string body = "";
        public bool selected;

        [Header("Text")]
        public TextMeshPro text;
        public TMP_FontAsset font;
        public Material textMaterial;
        public float fontSize = 5f;

        public UnityEvent onPressed = new UnityEvent();

        float pressT;

        public void Press()
        {
            pressT = 0.18f;
            onPressed.Invoke();
        }

        protected override void Update()
        {
            base.Update();
            if (pressT > 0)
            {
                pressT -= Time.deltaTime;
                float k = 1f - 0.35f * Mathf.Sin(Mathf.Clamp01(pressT / 0.18f) * Mathf.PI);
                transform.localScale = new Vector3(1, k, 1);
            }
        }

        protected override void Build(WorldUIMesh m)
        {
            var colour = panel ? new Color(0.09f, 0.12f, 0.16f) : WorldUIStyle.CommandColour(command);
            if (selected && !panel) colour = Color.Lerp(colour, Color.white, 0.18f);
            string topEl = panel ? "panel" : "tile";
            m.Slab(size, 0.08f, atlas.UV(topEl), atlas.BorderFraction(topEl), 0.35f, atlas.CentreUV("plate_fill"), colour);
            float y = size.y + 0.004f;
            if (!panel)
            {
                float s = size.z * 0.42f;
                var c = new Vector3(0, y, size.z * 0.14f);
                m.QuadXZ(c, Vector3.right * s * 0.5f, Vector3.forward * s * 0.5f, atlas.UV(WorldUIStyle.CommandIcon(command)), Color.white);
            }
            if (selected && !panel)
            {
                var g = WorldUIStyle.Police;
                // green outline glow like the selected MOVE tile in the references
                m.NineSliceXY(new Rect(-size.x * 0.5f - 0.06f, -size.z * 0.5f - 0.06f, size.x + 0.12f, size.z + 0.12f), 0,
                              atlas.UV("plate_border"), atlas.BorderFraction("plate_border"), 0.3f, g);
                for (int i = m.V.Count - 36; i < m.V.Count; i++) m.V[i] = new Vector3(m.V[i].x, y + 0.002f, m.V[i].y);
            }
            var box = GetComponent<BoxCollider>();
            box.center = new Vector3(0, size.y * 0.5f, 0);
            box.size = size;
            BuildText(y);
        }

        void BuildText(float y)
        {
            if (!text)
            {
                var go = new GameObject("Text");
                go.transform.SetParent(transform, false);
                text = go.AddComponent<TextMeshPro>();
            }
            if (font) text.font = font;
            if (textMaterial) text.fontSharedMaterial = textMaterial;
            string title = string.IsNullOrEmpty(label) ? command.ToString().ToUpperInvariant() : label;
            text.text = panel && !string.IsNullOrEmpty(body) ? $"<b>{title}</b>\n<size=70%>{body}</size>" : title;
            text.fontSize = fontSize;
            text.fontStyle = panel ? FontStyles.Normal : FontStyles.Bold;
            text.textWrappingMode = panel ? TextWrappingModes.Normal : TextWrappingModes.NoWrap;
            text.overflowMode = TextOverflowModes.Overflow;
            text.alignment = panel ? TextAlignmentOptions.TopLeft : TextAlignmentOptions.Center;
            text.color = Color.white;
            var rt = text.rectTransform;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = panel ? new Vector2(size.x - 0.5f, size.z - 0.4f) : new Vector2(size.x, size.z * 0.3f);
            rt.localRotation = Quaternion.Euler(90, 0, 0);
            rt.localPosition = panel ? new Vector3(0, y + 0.006f, 0) : new Vector3(0, y + 0.006f, -size.z * 0.3f);
            var mr = text.GetComponent<MeshRenderer>();
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
    }
}
