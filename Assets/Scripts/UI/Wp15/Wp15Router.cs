using System;
using UnityEngine;

namespace HooliganManager.UIKit.Wp15
{
    /// <summary>
    /// One place where every WP15 screen sends its actions ("play", "mode:home", "shop", "shop:gems", "settings", "back"...).
    /// The scene/flow owner subscribes to <see cref="Requested"/> and returns true when it handled an action. Unhandled actions fall
    /// back to the existing LandscapeFrontEnd.Navigate and to the WP15 popups/shop, so screens work before integration is finished.
    /// </summary>
    public static class Wp15Router
    {
        /// <summary>Return true to mark the action handled.</summary>
        public static Func<string, bool> Requested;
        /// <summary>Raised for every action after routing (analytics, tutorials).</summary>
        public static event Action<string> Routed;

        public const string Play = "play", Back = "back", Settings = "settings", Shop = "shop", Menu = "menu";

        public static void Request(string action)
        {
            if (string.IsNullOrEmpty(action)) return;
            bool handled = false;
            // 24 Dec mockups 09-11: the menu's Crew / Missions / Ranks open the new full-screen pages, never the old DashboardScene UI
            if (action == "squad" || action == "crew") { Wp15CrewScreen.Open(); Routed?.Invoke(action); return; }
            if (action == "missions") { Wp15MissionsScreen.Open(); Routed?.Invoke(action); return; }
            if (action == "rankings" || action == "ranks") { Wp15RanksScreen.Open(); Routed?.Invoke(action); return; }
            if (action == "profile" || action == "club") { Wp15ProfileScreen.Open(); Routed?.Invoke(action); return; }   // 25 Dec: profile chip
            if (action == "exit" || action == "quit") { Wp15Exit.Confirm(); Routed?.Invoke(action); return; }
            if (Requested != null)
                foreach (Func<string, bool> h in Requested.GetInvocationList()) { if (h(action)) { handled = true; break; } }
            if (!handled) handled = Fallback(action);
            if (!handled) Debug.Log("[WP15] unhandled UI action: " + action);
            Routed?.Invoke(action);
        }

        static bool Fallback(string action)
        {
            if (action == Settings && Wp15Popups.SettingsOpener != null) { Wp15Popups.SettingsOpener(); return true; }
            if (action == Shop || action.StartsWith("shop:")) { Wp15ShopScreen.Open(action.Length > 5 ? action.Substring(5) : null); return true; }
            var fe = UnityEngine.Object.FindAnyObjectByType<LandscapeFrontEnd>();
            if (fe) { fe.Navigate(action == Play ? "trips" : action); return true; }
            return false;
        }
    }
}
