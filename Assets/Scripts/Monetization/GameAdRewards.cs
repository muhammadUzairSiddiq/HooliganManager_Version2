using UnityEngine;

/// <summary>
/// HUD "OPTIONAL SUPPLY SUPPORT" row. Since the 22 Dec decision (AppLovin MAX) it uses the WP16 rewarded offer "ad_supplies" in
/// AdOfferService (per-day cap, cooldown, saved, SDK-completion grant only) instead of the old AdMob matchday grant. Core RTS commands and
/// recovery never ask for an ad; the player starts every ad here.
/// </summary>
public static class GameAdRewards
{
    const string OfferId = "ad_supplies";

    public static string Availability
    {
        get
        {
            var v = AdOfferService.View(OfferId);
            return v.CanWatch ? "OPTIONAL: +" + v.amount + " SUPPLIES (" + (v.capToday - v.usedToday) + " LEFT TODAY)" : v.Reason;
        }
    }

    public static bool CanClaim() => AdOfferService.View(OfferId).CanWatch;

    public static bool TryOfferSupplyGrant()
    {
        var v = AdOfferService.View(OfferId);
        if (!v.CanWatch)
        { GamePopup.Instance.Show("OPTIONAL SUPPLIES", v.Reason, new GamePopup.Option("CLOSE", LandscapeUI.PanelColor, null)); return false; }
        GamePopup.Instance.Show("OPTIONAL SUPPLIES",
            "Watch an optional reward ad for +" + v.amount + " supplies. You can also earn supplies in play. " + (v.capToday - v.usedToday) + " left today.\n\nThe reward is paid only when the ad completes.",
            new GamePopup.Option(Application.isEditor ? "WATCH (EDITOR TEST AD)" : "WATCH REWARD AD", LandscapeUI.Green, () =>
            {
                bool started = AdOfferService.Request(OfferId, granted =>
                {
                    if (granted) CityGameplay.Instance?.PostEvent("OPTIONAL SUPPLIES +" + v.amount + " - reward saved.");
                });
                if (!started) GamePopup.Instance.Show("AD NOT READY", AdOfferService.View(OfferId).Reason + "\nNo reward was awarded. You can keep playing.", new GamePopup.Option("CLOSE", LandscapeUI.PanelColor, null));
            }, true), new GamePopup.Option("SKIP", LandscapeUI.PanelColor, null));
        return true;
    }
}
