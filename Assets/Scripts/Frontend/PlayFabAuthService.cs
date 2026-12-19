using System;
using UnityEngine;
#if PLAYFAB_SDK
using PlayFab;
using PlayFab.ClientModels;
#endif

namespace HooliganManager.Frontend
{
    public enum AuthState { SignedOut, Working, Guest, Account, Offline }

    /// <summary>
    /// Front-end login. Device/guest login (custom id), optional email sign-in. Without the PlayFab SDK
    /// (scripting define PLAYFAB_SDK off) or without a title id in PlayFabConfig it runs OFFLINE as a guest, so the
    /// game flow never blocks. Game saves stay local and are not touched by login.
    /// </summary>
    public static class PlayFabAuthService
    {
        const string GuestKey = "hm_guest_id";
        public static AuthState State { get; private set; } = AuthState.SignedOut;
        public static string PlayFabId { get; private set; } = "";
        public static string Message { get; private set; } = "";
        public static bool Online => State == AuthState.Guest || State == AuthState.Account;
        public static event Action<AuthState> Changed;

        public static string GuestId
        {
            get
            {
                var id = PlayerPrefs.GetString(GuestKey, "");
                if (string.IsNullOrEmpty(id)) { id = Guid.NewGuid().ToString("N"); PlayerPrefs.SetString(GuestKey, id); PlayerPrefs.Save(); }
                return id;
            }
        }

        public static string Caption => State switch
        {
            AuthState.Account => "SIGNED IN · " + Short(PlayFabId),
            AuthState.Guest => "GUEST · " + Short(PlayFabId),
            AuthState.Working => "SIGNING IN…",
            AuthState.Offline => "OFFLINE · GUEST",
            _ => "NOT SIGNED IN",
        };
        static string Short(string s) => string.IsNullOrEmpty(s) ? "" : s.Length > 8 ? s.Substring(0, 8) : s;

        static void Set(AuthState state, string message = "", string id = null)
        {
            State = state; Message = message ?? ""; if (id != null) PlayFabId = id;
            Changed?.Invoke(state);
        }

        /// <summary>Guest login. done(true) also for the offline fallback, so callers simply continue.</summary>
        public static void LoginGuest(Action<bool, string> done = null)
        {
            var config = PlayFabConfig.Load();
#if PLAYFAB_SDK
            if (config != null && config.Configured)
            {
                Set(AuthState.Working);
                PlayFabSettings.staticSettings.TitleId = config.titleId.Trim();
                PlayFabClientAPI.LoginWithCustomID(new LoginWithCustomIDRequest { CustomId = GuestId, CreateAccount = true },
                    r => { Set(AuthState.Guest, "", r.PlayFabId); done?.Invoke(true, "guest"); },
                    e => { Set(AuthState.Offline, e.ErrorMessage); done?.Invoke(true, "offline: " + e.ErrorMessage); });
                return;
            }
#endif
            GoOffline(config == null || !config.Configured ? "PlayFab not configured" : "PlayFab SDK not installed");
            done?.Invoke(true, "offline");
        }

        /// <summary>Optional email sign-in. done(false, reason) leaves the player on the Login screen to retry or go guest.</summary>
        public static void LoginEmail(string email, string password, Action<bool, string> done)
        {
            if (string.IsNullOrWhiteSpace(email) || string.IsNullOrEmpty(password)) { done?.Invoke(false, "Enter email and password."); return; }
            var config = PlayFabConfig.Load();
#if PLAYFAB_SDK
            if (config != null && config.Configured)
            {
                Set(AuthState.Working);
                PlayFabSettings.staticSettings.TitleId = config.titleId.Trim();
                PlayFabClientAPI.LoginWithEmailAddress(new LoginWithEmailAddressRequest { Email = email.Trim(), Password = password },
                    r => { Set(AuthState.Account, "", r.PlayFabId); done?.Invoke(true, "account"); },
                    e => { Set(AuthState.SignedOut, e.ErrorMessage); done?.Invoke(false, e.ErrorMessage); });
                return;
            }
#endif
            done?.Invoke(false, "Online sign-in is not available yet. Continue as guest.");
        }

        /// <summary>Attach email + password to the current guest account (later, from settings).</summary>
        public static void LinkEmail(string email, string username, string password, Action<bool, string> done)
        {
#if PLAYFAB_SDK
            if (State == AuthState.Guest)
            {
                PlayFabClientAPI.AddUsernamePassword(new AddUsernamePasswordRequest { Email = email.Trim(), Username = username.Trim(), Password = password },
                    r => { Set(AuthState.Account, "", PlayFabId); done?.Invoke(true, "linked"); },
                    e => done?.Invoke(false, e.ErrorMessage));
                return;
            }
#endif
            done?.Invoke(false, "Sign in online first.");
        }

        public static void GoOffline(string why = "")
        {
            Set(AuthState.Offline, why, "");
        }

        public static void SignOut() { PlayFabId = ""; Set(AuthState.SignedOut); }
    }
}
