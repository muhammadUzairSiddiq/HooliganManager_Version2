using System;
using UnityEngine;

namespace HooliganManager.Frontend
{
    public enum AuthState { SignedOut, Working, Guest, Account, Offline }

    /// <summary>
    /// Front-end login over PlayFab REST (PlayFabRest, no SDK package needed). Device/guest login (custom id), optional email sign-in.
    /// Without a title id in MonetizationConfig, with no network or on timeout it runs OFFLINE as a guest, so the game flow never blocks.
    /// After a successful login the campaign cloud copy is checked (CloudSaveService.PullOnLogin) and auto-sync starts.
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

        static int Timeout => Mathf.RoundToInt(PlayFabConfig.Load() != null ? PlayFabConfig.Load().timeoutSeconds : 8f);

        static bool Parse(string body, out PlayFabRest.LoginData data)
        {
            data = null;
            try { data = JsonUtility.FromJson<PlayFabRest.LoginResponse>(body)?.data; } catch (ArgumentException) { }
            return data != null && !string.IsNullOrEmpty(data.SessionTicket);
        }

        static void Established(AuthState state, PlayFabRest.LoginData data, Action<bool, string> done, string info)
        {
            resumeBlocked = state == AuthState.Account;
            PlayFabRest.SessionTicket = data.SessionTicket;
            Set(state, "", data.PlayFabId);
            CloudSaveService.StartAutoSync();
            CloudSaveService.PullOnLogin(() => done?.Invoke(true, info));
        }

        /// <summary>Guest login. done(true) also for the offline fallback, so callers simply continue.</summary>
        public static void LoginGuest(Action<bool, string> done = null)
        {
            string title = PlayFabConfig.EffectiveTitleId;
            if (title.Length == 0) { GoOffline("PlayFab not configured"); done?.Invoke(true, "offline"); return; }
            if (State == AuthState.Working) return;
            Set(AuthState.Working);
            string body = "{\"TitleId\":\"" + PlayFabRest.Esc(title) + "\",\"CustomId\":\"" + GuestId + "\",\"CreateAccount\":true}";
            PlayFabRest.Post(title, "LoginWithCustomID", body, Timeout, (ok, resp) =>
            {
                if (ok && Parse(resp, out var data)) Established(AuthState.Guest, data, done, "guest");
                else { GoOffline(ok ? "Unexpected login reply" : resp); done?.Invoke(true, "offline: " + Message); }
            });
        }

        /// <summary>Optional email sign-in. done(false, reason) leaves the player on the Login screen to retry or go guest.</summary>
        public static void LoginEmail(string email, string password, Action<bool, string> done)
        {
            if (string.IsNullOrWhiteSpace(email) || string.IsNullOrEmpty(password)) { done?.Invoke(false, "Enter email and password."); return; }
            string title = PlayFabConfig.EffectiveTitleId;
            if (title.Length == 0) { done?.Invoke(false, "Online sign-in is not available yet. Continue as guest."); return; }
            Set(AuthState.Working);
            string body = "{\"TitleId\":\"" + PlayFabRest.Esc(title) + "\",\"Email\":\"" + PlayFabRest.Esc(email.Trim()) + "\",\"Password\":\"" + PlayFabRest.Esc(password) + "\"}";
            PlayFabRest.Post(title, "LoginWithEmailAddress", body, Timeout, (ok, resp) =>
            {
                if (ok && Parse(resp, out var data)) { RememberEmail(email); Established(AuthState.Account, data, done, "account"); }
                else { Set(AuthState.SignedOut, ok ? "Unexpected login reply" : resp); done?.Invoke(false, Message); }
            });
        }

        /// <summary>25 Dec: new account with email + password (PlayFab RegisterPlayFabUser). done(true) = signed in as an account; done(false, reason) = stay on the Login screen.</summary>
        public static void RegisterEmail(string email, string password, Action<bool, string> done)
        {
            if (string.IsNullOrWhiteSpace(email) || !email.Contains("@")) { done?.Invoke(false, "Enter a valid email."); return; }
            if (string.IsNullOrEmpty(password) || password.Length < 6) { done?.Invoke(false, "The password needs at least 6 characters."); return; }
            string title = PlayFabConfig.EffectiveTitleId;
            if (title.Length == 0) { done?.Invoke(false, "Online accounts are not set up yet. Play as guest."); return; }
            Set(AuthState.Working);
            string body = "{\"TitleId\":\"" + PlayFabRest.Esc(title) + "\",\"Email\":\"" + PlayFabRest.Esc(email.Trim()) + "\",\"Password\":\"" + PlayFabRest.Esc(password) + "\",\"RequireBothUsernameAndEmail\":false}";
            PlayFabRest.Post(title, "RegisterPlayFabUser", body, Timeout, (ok, resp) =>
            {
                if (ok && Parse(resp, out var data)) { RememberEmail(email); Established(AuthState.Account, data, done, "account"); }
                else { Set(AuthState.SignedOut, ok ? "Unexpected reply" : resp); done?.Invoke(false, Message); }
            });
        }

        /// <summary>25 Dec: sends the PlayFab password-reset email (SendAccountRecoveryEmail; the email template is set in the PlayFab dashboard).</summary>
        public static void ForgotPassword(string email, Action<bool, string> done)
        {
            if (string.IsNullOrWhiteSpace(email) || !email.Contains("@")) { done?.Invoke(false, "Enter the email of your account."); return; }
            string title = PlayFabConfig.EffectiveTitleId;
            if (title.Length == 0) { done?.Invoke(false, "Online accounts are not set up yet. Play as guest."); return; }
            string body = "{\"TitleId\":\"" + PlayFabRest.Esc(title) + "\",\"Email\":\"" + PlayFabRest.Esc(email.Trim()) + "\"}";
            PlayFabRest.Post(title, "SendAccountRecoveryEmail", body, Timeout, (ok, resp) => done?.Invoke(ok, ok ? "Reset email sent. Check your inbox." : resp));
        }

        /// <summary>Attach email + password to the current guest account (later, from settings): the cloud save then survives a reinstall.</summary>
        public static void LinkEmail(string email, string username, string password, Action<bool, string> done)
        {
            string title = PlayFabConfig.EffectiveTitleId;
            if (State != AuthState.Guest || title.Length == 0 || !PlayFabRest.HasSession) { done?.Invoke(false, "Sign in online first."); return; }
            string body = "{\"Username\":\"" + PlayFabRest.Esc(username.Trim()) + "\",\"Email\":\"" + PlayFabRest.Esc(email.Trim()) + "\",\"Password\":\"" + PlayFabRest.Esc(password) + "\"}";
            PlayFabRest.Post(title, "AddUsernamePassword", body, Timeout, (ok, resp) =>
            {
                if (ok) { RememberEmail(email); Set(AuthState.Account, "", PlayFabId); done?.Invoke(true, "linked"); } else done?.Invoke(false, resp);
            });
        }

        public static void GoOffline(string why = "") { PlayFabRest.SessionTicket = ""; Set(AuthState.Offline, why, ""); CloudSaveService.StartAutoSync(); }

        static bool resumeBlocked; static float lastResumeAt = -999f;
        /// <summary>Offline since login failed, timed out or was skipped: quietly try the guest login again (at most every 2 minutes) so the saves sync later. Never after an email account or an explicit sign-out.</summary>
        public static void TryResume()
        {
            if (State != AuthState.Offline || resumeBlocked || PlayFabConfig.EffectiveTitleId.Length == 0) return;
            if (Time.realtimeSinceStartup - lastResumeAt < 120f) return;
            lastResumeAt = Time.realtimeSinceStartup;
            LoginGuest(null);
        }

        public const string EmailPref = "hm_auth_email";
        static void RememberEmail(string email) { PlayerPrefs.SetString(EmailPref, (email ?? "").Trim()); PlayerPrefs.Save(); }
        public static void SignOut() { PlayerPrefs.DeleteKey(EmailPref); resumeBlocked = true; PlayFabId = ""; PlayFabRest.SessionTicket = ""; Set(AuthState.SignedOut); }
    }
}
