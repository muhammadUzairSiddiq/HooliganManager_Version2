using UnityEngine;

/// <summary>
/// While a centre sheet or popup is open, the side rails (objectives, selected squad, event feed, minimap)
/// step aside so nothing overlaps the panel the player is reading. They return as soon as it closes.
/// The minimap and feed live on their own higher-sorted canvases, so they are hidden by canvas rather than sorted.
/// </summary>
public static class HudModalFocus
{
    static RectTransform objectives, squad;
    static bool hidden;

    public static void Register(RectTransform objectivePanel, RectTransform squadPanel)
    {
        objectives = objectivePanel;
        squad = squadPanel;
        hidden = false;
    }

    public static bool CentreModalOpen
    {
        get
        {
            var hud = ModernCityHud.Instance;
            return hud && (hud.SheetOpen || hud.OrdersOpen) || GamePopup.AnyOpen || RecruitDialogBox.AnyOpen ||
                   RecruitPackagePanel.AnyOpen || GameFeedback.SettingsOpen;
        }
    }

    public static void Sync()
    {
        bool hide = CentreModalOpen && !LiveMiniMap.IsExpanded;
        if (hide == hidden && !hide) return;
        hidden = hide;
        Fade(objectives, hide);
        Fade(squad, hide);
        if (LiveMiniMap.Instance && LiveMiniMap.Instance.HudCanvas && LiveMiniMap.Instance.HudCanvas.enabled == hide)
            LiveMiniMap.Instance.HudCanvas.enabled = !hide;
        var feed = CityNewsFeed.Instance && CityNewsFeed.Instance.PanelBounds ? CityNewsFeed.Instance.PanelBounds.GetComponentInParent<Canvas>(true) : null;
        if (feed && feed.enabled == hide) feed.enabled = !hide;
    }

    static void Fade(RectTransform panel, bool hide)
    {
        if (!panel) return;
        var group = panel.GetComponent<CanvasGroup>();
        if (!group) group = panel.gameObject.AddComponent<CanvasGroup>();
        float alpha = hide ? 0f : 1f;
        if (Mathf.Approximately(group.alpha, alpha)) return;
        group.alpha = alpha;
        group.blocksRaycasts = !hide;
        group.interactable = !hide;
    }
}
