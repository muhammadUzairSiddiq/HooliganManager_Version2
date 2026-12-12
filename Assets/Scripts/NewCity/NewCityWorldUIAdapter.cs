using System.Text.RegularExpressions;
using HooliganManager.NewCity.UI;
using TMPro;
using UnityEngine;

/// <summary>WP9b: in the new city the old Hooligan world markers are drawn with the WP12 kit. Old systems keep
/// creating their TextMeshPro labels and zone rings (they read and write them), but under the new-city flag the label
/// is hidden and mirrored into a camera-facing WP12 label, and the ring is replaced by a WP12 dashed area edge.
/// The old city is untouched (nothing happens unless <see cref="NewCityHooligan.Active"/>).</summary>
public static class NewCityWorldUIAdapter
{
    /// <summary>Called by ZoneLabelUtil.Create.</summary>
    public static void MirrorLabel(TextMeshPro label)
    {
        if (!NewCityHooligan.Active || !label) return;
        var prefab = NewCityHooligan.WorldUI("UI_Label_Area");
        if (!prefab) return;
        var mirror = label.gameObject.AddComponent<NewCityLabelMirror>();
        mirror.Init(label, prefab);
    }

    /// <summary>Called by ZoneVolumeFactory.Create with the finished ring root.</summary>
    public static void ReplaceRing(GameObject root, Color tint, float radius)
    {
        if (!NewCityHooligan.Active || !root) return;
        var prefab = NewCityHooligan.WorldUI("UI_AreaEdge");
        if (!prefab) return;
        foreach (var r in root.GetComponentsInChildren<Renderer>(true)) r.enabled = false;
        var edge = Object.Instantiate(prefab, root.transform, false); edge.name = "WP12 area edge";
        edge.transform.localPosition = Vector3.up * .06f;
        var ring = edge.GetComponent<WorldUIRing>();
        if (ring) { ring.overrideColour = true; ring.colour = new Color(tint.r, tint.g, tint.b, 1f); ring.radius = Mathf.Max(1.2f, radius); ring.Rebuild(); }
    }

    static readonly Regex Tags = new Regex("<[^>]+>");

    /// <summary>Old label text ("TITLE\n<size=68%>detail</size>") as a WP12 title and subtitle.</summary>
    public static void Split(string text, out string title, out string subtitle)
    {
        var clean = Tags.Replace(text ?? "", "").Replace("▼", "").Trim();
        int cut = clean.IndexOf('\n');
        title = (cut >= 0 ? clean.Substring(0, cut) : clean).Trim();
        subtitle = cut >= 0 ? clean.Substring(cut + 1).Replace("\n", " · ").Trim() : "";
    }
}

/// <summary>Keeps a WP12 label in step with an old TextMeshPro label (text, active state) and hides the old one.</summary>
public sealed class NewCityLabelMirror : MonoBehaviour
{
    TextMeshPro source; WorldUILabel target; Renderer sourceRenderer; string lastText;
    const float HideBeyond = 110f;   // hidden at range; the WP9 task pins keep the next tasks visible

    public void Init(TextMeshPro label, GameObject prefab)
    {
        source = label; sourceRenderer = label.GetComponent<Renderer>();
        var go = Instantiate(prefab, transform, false); go.name = "WP12 label";
        target = go.GetComponent<WorldUILabel>();
        Sync();
    }

    void LateUpdate()
    {
        if (!source || !target) return;
        if (sourceRenderer && sourceRenderer.enabled) sourceRenderer.enabled = false;
        if (source.text != lastText) Sync();
        var cam = Camera.main;
        bool show = source.enabled && (!cam || Vector3.Distance(cam.transform.position, transform.position) < HideBeyond);
        if (target.gameObject.activeSelf != show) target.gameObject.SetActive(show);
    }

    void Sync()
    {
        lastText = source.text;
        NewCityWorldUIAdapter.Split(lastText, out var title, out var subtitle);
        var team = title.Contains("RIVAL") || subtitle.Contains("RIVAL") ? WorldUITeam.Rival : title.Contains("POLICE") ? WorldUITeam.Neutral : WorldUITeam.Home;
        target.subtitle = subtitle;
        target.Set(string.IsNullOrEmpty(title) ? " " : title, -1, team);
    }
}
