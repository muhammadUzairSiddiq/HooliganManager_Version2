using System;
using UnityEngine;
using UnityEngine.UI;

namespace HooliganManager.NewCity
{
    /// <summary>
    /// Placeholder HUD hook for the new city. The real landscape HUD attaches here later
    /// (<see cref="Root"/>, <see cref="AreaChanged"/>); for now it shows the loaded area's name and a
    /// small development panel (travel A1-A4, Day/Dusk, High/Medium) for Play-mode review.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class NewCityHud : MonoBehaviour
    {
        [SerializeField] AreaLoader loader;
        [SerializeField] CityLightingManager lighting;
        [SerializeField] CityQualityTiers tiers;
        [SerializeField] Text areaLabel;
        [SerializeField] RectTransform root;
        [SerializeField] bool devPanel = true;
        GameObject devStrip;

        public static NewCityHud Instance { get; private set; }
        /// <summary>The HUD canvas content root other HUD code parents itself to.</summary>
        public RectTransform Root => root;
        /// <summary>Raised when an area is shown (after the fade-in).</summary>
        public event Action<CityArea> AreaChanged;

        Text presetButtonText, tierButtonText;

        public void Configure(AreaLoader areaLoader, CityLightingManager lights, CityQualityTiers quality, Text label, RectTransform contentRoot)
        { loader = areaLoader; lighting = lights; tiers = quality; areaLabel = label; root = contentRoot; }

        void Awake()
        {
            Instance = this;
            // 23 Dec: notch / rounded corners in landscape: the content root (full-stretch child of the HUD canvas) fits Screen.safeArea
            if (root && !root.GetComponentInParent<HooliganManager.UIKit.SafeAreaFitter>()) root.gameObject.AddComponent<HooliganManager.UIKit.SafeAreaFitter>();
            if (root) HooliganManager.UIKit.Wp15.Wp15HudSkin.Attach(root);   // Barlow on the area label and dev strip, like the gameplay HUD
            if (devPanel && root) BuildDevPanel();
        }

        void OnEnable()
        {
            if (!loader) loader = AreaLoader.Instance;
            if (loader) { loader.AreaLoading += OnLoading; loader.AreaShown += OnShown; }
            if (lighting) lighting.Changed += OnPreset;
            if (tiers) tiers.Changed += OnTier;
        }

        void OnDisable()
        {
            if (loader) { loader.AreaLoading -= OnLoading; loader.AreaShown -= OnShown; }
            if (lighting) lighting.Changed -= OnPreset;
            if (tiers) tiers.Changed -= OnTier;
        }

        void OnDestroy() { if (Instance == this) Instance = null; }

        void LateUpdate()
        {   // the Police top bar already carries the place name and clock: hide this title there so the two never overlap
            if (areaLabel) { bool want = !Police.PoliceMode.Active && !HooliganManager.UIKit.Wp15.Wp15Ftue.Running; if (areaLabel.gameObject.activeSelf != want) areaLabel.gameObject.SetActive(want); }
            // 23 Dec: the dev strip (DAY/DUSK, HIGH, POLICE) sat on the Police minimap top; the Police HUD owns that corner
            if (devStrip) { bool want = !Police.PoliceMode.Active && !HooliganManager.UIKit.Wp15.Wp15Ftue.Running; if (devStrip.activeSelf != want) devStrip.SetActive(want); }
        }

        void OnLoading(CityAreaId id)
        {
            if (areaLabel) areaLabel.text = "TRAVELLING TO " + CityAreaCatalog.Get(id).DisplayName.ToUpperInvariant();
        }

        void OnShown(CityArea area)
        {
            if (areaLabel && area) areaLabel.text = area.Code + "  " + area.DisplayName.ToUpperInvariant();
            AreaChanged?.Invoke(area);
        }

        void OnPreset(CityLightingPreset p) { if (presetButtonText && p) presetButtonText.text = p.id == CityLightingPresetId.Day ? "DAY" : "DUSK"; }
        void OnTier(CityQualityTier t) { if (tierButtonText) tierButtonText.text = t == CityQualityTier.High ? "HIGH" : "MEDIUM"; }

        void BuildDevPanel()
        {
            var panel = new GameObject("Dev Panel", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            devStrip = panel;
            var rt = (RectTransform)panel.transform;
            rt.SetParent(root, false);
            // bottom-right, above the Police minimap: the top-right row sat under the Police top bar (DISPATCH / SAVE & MENU)
            rt.anchorMin = rt.anchorMax = new Vector2(1, 0); rt.pivot = new Vector2(1, 0);
            rt.anchoredPosition = new Vector2(-16, 262); rt.sizeDelta = new Vector2(560, 44);
            var layout = panel.GetComponent<HorizontalLayoutGroup>();
            layout.spacing = 6; layout.childForceExpandWidth = true; layout.childForceExpandHeight = true;
            // 23 Dec seamless city: with the streamer there are no area buttons, the camera carries the player from area to area
            if (!CityAreaStreamer.Instance)
            foreach (var id in new[] { CityAreaId.A1_MarketStreet, CityAreaId.A2_StadiumQuarter, CityAreaId.A3_CivicSquare, CityAreaId.A4_RailwayStationYard })
            {
                var area = id;
                Button(rt, CityAreaCatalog.Get(id).Code, () => { if (loader) loader.Load(area); });
            }
            presetButtonText = Button(rt, "DAY", () => { if (lighting) lighting.Toggle(); });
            tierButtonText = Button(rt, "HIGH", () => { if (tiers) tiers.Toggle(); });
            if (Debug.isDebugBuild || Application.isEditor)
            {   // WP10 dev entry (flagged like WP9): Police mode on the current area; the old Police card keeps its path
                rt.sizeDelta = new Vector2(660, 44);
                Button(rt, "POLICE", () =>
                {
                    var area = loader && loader.CurrentArea ? loader.CurrentArea.Id : CityAreaId.A3_CivicSquare;
                    if (Police.PoliceMode.Active) Police.PoliceMode.End(); else Police.PoliceMode.Run(area);
                });
            }
            if (!(Debug.isDebugBuild || Application.isEditor)) panel.SetActive(false);   // dev row exists only in development builds and the editor
        }

        static Text Button(RectTransform parent, string label, UnityEngine.Events.UnityAction onClick)
        {
            var go = new GameObject("Button " + label, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            go.GetComponent<Image>().color = new Color(0, 0, 0, .62f);
            go.GetComponent<Button>().onClick.AddListener(onClick);
            var textGo = new GameObject("Label", typeof(RectTransform), typeof(Text));
            var trt = (RectTransform)textGo.transform; trt.SetParent(go.transform, false);
            trt.anchorMin = Vector2.zero; trt.anchorMax = Vector2.one; trt.offsetMin = trt.offsetMax = Vector2.zero;
            var text = textGo.GetComponent<Text>();
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.fontSize = 18; text.fontStyle = FontStyle.Bold; text.alignment = TextAnchor.MiddleCenter; text.color = Color.white;
            text.text = label;
            return text;
        }
    }
}
