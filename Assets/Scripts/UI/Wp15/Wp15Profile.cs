using System;
using System.Collections.Generic;
using System.Text;
using HooliganManager.Frontend;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace HooliganManager.UIKit.Wp15
{
    // =====================================================================================================================
    /// <summary>
    /// 25 Dec profile: the player's avatar is the firm crest (developer rule: no character faces in menus).
    /// 10 shapes x 10 team colours (primary body, secondary sash) with a gold rim and the firm's initials on top.
    /// Each combination is drawn once into a 128 px texture (2x2 supersampled) and cached; nothing runs per frame.
    /// </summary>
    public static class Wp15Crest
    {
        public static readonly string[] ShapeNames = { "Shield", "Round", "Heater", "Hexagon", "Diamond", "Badge", "Banner", "Oval", "Octagon", "Rosette" };
        public static readonly Color[] Colours =
        {
            Wp15Theme.Hex(0x148240), Wp15Theme.Hex(0xC8202B), Wp15Theme.Hex(0x1E5ADC), Wp15Theme.Hex(0xF2B544), Wp15Theme.Hex(0xF2F4F7),
            Wp15Theme.Hex(0x161B24), Wp15Theme.Hex(0x6EC6FF), Wp15Theme.Hex(0x7A1730), Wp15Theme.Hex(0xF07A1A), Wp15Theme.Hex(0x6A3FB5),
        };
        public static readonly string[] ColourNames = { "Green", "Red", "Blue", "Gold", "White", "Black", "Sky", "Claret", "Orange", "Purple" };
        public static int ShapeCount => ShapeNames.Length;

        static readonly Dictionary<int, Sprite> cache = new Dictionary<int, Sprite>();
        static readonly Color Rim = Wp15Theme.Hex(0xE2A93B);

        public static Sprite For(PlayerData d) => d == null ? Get(0, 0, 4) : Get(d.CrestShape, d.CrestPrimary, d.CrestSecondary);

        public static Sprite Get(int shape, int primary, int secondary)
        {
            shape = Mathf.Clamp(shape, 0, ShapeCount - 1); primary = Mathf.Clamp(primary, 0, Colours.Length - 1); secondary = Mathf.Clamp(secondary, 0, Colours.Length - 1);
            int key = shape * 10000 + primary * 100 + secondary;
            if (cache.TryGetValue(key, out var s) && s) return s;
            if (cache.Count >= 48) Evict();
            return cache[key] = Draw(shape, Colours[primary], Colours[secondary]);
        }

        /// <summary>Picker tiles use one fixed colour pair, so they never churn the cache.</summary>
        public const int TilePrimary = 6, TileSecondary = 4;

        /// <summary>
        /// 25 Dec: free old combinations, but never a sprite that can be on screen: the picker tiles and the saved crest (chip, crew, ranks,
        /// preview). The old cap destroyed everything, including the preview just assigned, so taps looked like they did nothing.
        /// </summary>
        static void Evict()
        {
            var d = GameManager.Data; int mine = d == null ? -1 : Mathf.Clamp(d.CrestShape, 0, ShapeCount - 1) * 10000 + Mathf.Clamp(d.CrestPrimary, 0, Colours.Length - 1) * 100 + Mathf.Clamp(d.CrestSecondary, 0, Colours.Length - 1);
            var drop = new List<int>();
            foreach (var kv in cache) if (kv.Key != mine && kv.Key % 10000 != TilePrimary * 100 + TileSecondary) drop.Add(kv.Key);
            foreach (var k in drop) { var v = cache[k]; if (v) { UnityEngine.Object.Destroy(v.texture); UnityEngine.Object.Destroy(v); } cache.Remove(k); }
        }

        static Sprite Draw(int shape, Color body, Color sash)
        {
            const int n = 128; var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float r = 0, g = 0, b = 0, a = 0;
                    for (int sy = 0; sy < 2; sy++)
                        for (int sx = 0; sx < 2; sx++)
                        {
                            float u = ((x + .25f + sx * .5f) / n) * 2f - 1f, v = ((y + .25f + sy * .5f) / n) * 2f - 1f;
                            if (!Inside(shape, u, v)) continue;
                            Color c;
                            if (!Inside(shape, u / .86f, v / .86f)) c = Rim * (1f + .12f * v);                            // gold rim
                            else if (!Inside(shape, u / .8f, v / .8f)) c = Color.Lerp(body, Color.black, .35f);                // thin dark inner line
                            else if (Mathf.Abs(u + v) * .7071f < .2f) c = sash * (1f + .08f * v);                              // diagonal sash
                            else c = body * (1f + .1f * v);                                                                    // body, lit from above
                            r += c.r; g += c.g; b += c.b; a += 1f;
                        }
                    if (a <= 0f) { px[y * n + x] = new Color32(0, 0, 0, 0); continue; }
                    px[y * n + x] = new Color(r / a, g / a, b / a, a / 4f);
                }
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { name = "Crest " + ShapeNames[shape], wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.DontSave };
            tex.SetPixels32(px); tex.Apply(false, true);
            var sp = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(.5f, .5f), 100f); sp.hideFlags = HideFlags.DontSave;
            return sp;
        }

        /// <summary>Shape silhouettes in [-1, 1] (v up).</summary>
        static bool Inside(int shape, float u, float v)
        {
            float au = Mathf.Abs(u), av = Mathf.Abs(v);
            switch (shape)
            {
                case 0: return v <= .86f && au <= .82f && (v >= -.15f || (u * u) / (.82f * .82f) + ((v + .15f) / .85f) * ((v + .15f) / .85f) <= 1f);
                case 1: return u * u + v * v <= .81f;
                case 2: return v <= .86f && v >= -1f && au <= .84f * Mathf.Pow(Mathf.Clamp01((v + 1f) / 1.86f), .55f);
                case 3: return av <= .92f * .866f && au * .866f + av * .5f <= .92f * .866f;
                case 4: return au + av <= .95f;
                case 5: { float dx = Mathf.Max(au - .54f, 0f), dy = Mathf.Max(av - .54f, 0f); return au <= .82f && av <= .82f && dx * dx + dy * dy <= .28f * .28f; }
                case 6: return au <= .76f && v <= .9f && v >= -.5f - .45f * (au / .76f);
                case 7: return (u * u) / (.72f * .72f) + (v * v) / (.94f * .94f) <= 1f;
                case 8: return au <= .86f && av <= .86f && au + av <= 1.2f;
                default: { float rr = Mathf.Sqrt(u * u + v * v), th = Mathf.Atan2(v, u); return rr <= .8f + .09f * Mathf.Cos(10f * th); }
            }
        }

        public static string Initials(string firm)
        {
            if (string.IsNullOrWhiteSpace(firm)) return "HM";
            var sb = new StringBuilder(2);
            foreach (var word in firm.Split(new[] { ' ', '-', '.', '&' }, StringSplitOptions.RemoveEmptyEntries))
            {
                char c = word[0]; if (char.IsLetterOrDigit(c)) sb.Append(char.ToUpperInvariant(c));
                if (sb.Length == 2) break;
            }
            return sb.Length > 0 ? sb.ToString() : "HM";
        }

        /// <summary>A crest image with the initials on top (ink on light colours, white on dark).</summary>
        public static Image Create(Transform parent, Wp15Anchor a, float x, float y, float size, PlayerData d)
        {
            var img = Wp15Ui.Image("Crest", parent, a, x, y, size, size, For(d), Color.white); img.preserveAspect = true; img.raycastTarget = false;
            var sh = img.gameObject.AddComponent<Shadow>(); sh.effectColor = new Color(0, 0, 0, .45f); sh.effectDistance = new Vector2(0, -size * .04f);
            var t = Wp15Ui.Text(img.transform, "", Wp15Anchor.Center, 0, size * .02f, size * .8f, size * .5f, size * .3f, Color.white, true, TextAlignmentOptions.Center);
            t.name = "Initials"; t.textWrappingMode = TextWrappingModes.NoWrap; t.raycastTarget = false;
            Refresh(img, d);
            return img;
        }

        public static void Refresh(Image img, PlayerData d)
        {
            if (!img) return;
            img.sprite = For(d);
            var t = img.transform.Find("Initials") ? img.transform.Find("Initials").GetComponent<TextMeshProUGUI>() : null;
            if (!t) return;
            t.text = Initials(d != null ? d.FirmName : null);
            int p = d != null ? Mathf.Clamp(d.CrestPrimary, 0, Colours.Length - 1) : 0;
            t.color = p == 3 || p == 4 || p == 6 ? Wp15Theme.Hex(0x1B2230) : Color.white;
        }
    }

    // =====================================================================================================================
    /// <summary>
    /// 25 Dec: account actions for the Profile page over the existing PlayFabAuthService (not edited here).
    /// - Email: PlayerPrefs "hm_auth_email" (written here after a successful link; the Login screen may write it on email sign-in).
    /// - Remote deletion: <see cref="DeleteRemote"/> is set by the auth lane when a server-side delete exists; until then
    ///   Delete account wipes this device and signs out, and says honestly that online data needs the privacy contact.
    /// </summary>
    public static class Wp15Account
    {
        public const string EmailKey = PlayFabAuthService.EmailPref;   // written by PlayFabAuthService on email sign-in / register / link
        public static Action<Action<bool, string>> DeleteRemote;

        public static string Email => PlayerPrefs.GetString(EmailKey, "");
        public static bool IsGuest => PlayFabAuthService.State != AuthState.Account;

        public static string Status => PlayFabAuthService.State switch
        {
            AuthState.Account => "Email account",
            AuthState.Guest => "Guest · online",
            AuthState.Offline => "Guest · this device only",
            AuthState.Working => "Signing in…",
            _ => "Not signed in",
        };

        public static string Masked(string email)
        {
            if (string.IsNullOrEmpty(email) || !email.Contains("@")) return "";
            int at = email.IndexOf('@'); string name = email.Substring(0, at), domain = email.Substring(at + 1);
            int dot = domain.LastIndexOf('.'); string host = dot > 0 ? domain.Substring(0, dot) : domain, tld = dot > 0 ? domain.Substring(dot) : "";
            string M(string s) => s.Length <= 1 ? s + "***" : s[0] + new string('*', Mathf.Clamp(s.Length - 1, 3, 6));
            return M(name) + "@" + M(host) + tld;
        }

        public static void LogOut()
        {
            GameManager.Save();
            PlayFabAuthService.SignOut();   // also clears the email pref
            CloseMenus();
            Wp15LoginScreen.Open();         // qa-lane entry point: success reloads the main menu
        }

        public static void DeleteAccount()
        {
            void Local(string note)
            {
                PlayFabAuthService.SignOut();
                PlayerPrefs.DeleteAll(); PlayerPrefs.Save();             // campaign, police career, settings, guest id, consent: all of it
                if (GameData.instance) GameData.instance.LoadData();       // fresh in-memory data so nothing old is saved back
                Wp15Toast.Show(note);
                Go(Application.CanStreamedLevelBeLoaded("Gdpr") ? "Gdpr" : "Login");
            }
            if (DeleteRemote != null && PlayFabAuthService.Online)
                DeleteRemote((ok, msg) => Local(ok ? "Account deleted" : "Removed from this device. Online deletion failed: " + msg));
            else Local(PlayFabAuthService.Online ? "Removed from this device. For online data use the privacy policy contact." : "Account removed from this device");
        }

        static void CloseMenus()
        {
            // 25 Dec: destroy (not hide) the persistent pages and close any popup, so the next login starts from fresh pages with no
            // half-hidden state (after a delete + login, Profile's Log out / Delete did nothing).
            if (Wp15Popups.IsOpen) Wp15Popups.Close();
            foreach (var s in UnityEngine.Object.FindObjectsByType<Wp15FirmPage>(FindObjectsInactive.Include, FindObjectsSortMode.None)) if (s) UnityEngine.Object.Destroy(s.gameObject);
        }

        static void Go(string scene)
        {
            CloseMenus();
            if (Application.CanStreamedLevelBeLoaded(scene)) SceneManager.LoadScene(scene);
            else Wp15LoginScreen.Open();
        }

        public static void LinkEmail(string email, string username, string password, Action<bool, string> done)
        {
            PlayFabAuthService.LinkEmail(email, username, password, done);
        }
    }

    // =====================================================================================================================
    /// <summary>25 Dec: Exit / quit with a confirm. Android + Windows (and the editor); hidden on iOS, where quit buttons are rejected.</summary>
    public static class Wp15Exit
    {
        public static bool Allowed => Application.platform != RuntimePlatform.IPhonePlayer;

        public static void Confirm()
        {
            if (!Allowed) return;
            Wp15Popups.Confirm("Exit game?", "Leave Hooligan Manager", "Your progress is saved on this device.", "close", Currency.Cash, 0, "Exit", () =>
            {
                GameManager.Save(); PlayerPrefs.Save();
#if UNITY_EDITOR
                UnityEditor.EditorApplication.isPlaying = false;
#else
                Application.Quit();
#endif
            });
        }
    }

    /// <summary>
    /// 25 Dec: Android back on the main menu. Closes the top popup, then the top full-screen page; on the bare menu it opens the
    /// Exit confirm (Android / Windows only). Reads the key once per frame (new Input System), no allocation.
    /// </summary>
    public sealed class Wp15BackKey : MonoBehaviour
    {
        void Update()
        {
            var k = Keyboard.current; if (k == null || !k.escapeKey.wasPressedThisFrame) return;
            if (Wp15Popups.IsOpen) { Wp15Popups.Close(); return; }
            var mine = GetComponent<Canvas>(); int baseOrder = mine ? mine.sortingOrder : 0;
            Wp15Screen top = null; int best = baseOrder;
            foreach (var s in FindObjectsByType<Wp15Screen>(FindObjectsSortMode.None))
            {
                if (!s || s.gameObject == gameObject || !s.gameObject.activeInHierarchy) continue;
                var c = s.GetComponent<Canvas>(); int o = c ? c.sortingOrder : 0;
                if (o > best) { best = o; top = s; }
            }
            if (top && !(top is Wp15LoginScreen)) { top.Hide(); return; }   // the login screen after Log out is not dismissable
            Wp15Exit.Confirm();
        }
    }

    // =====================================================================================================================
    /// <summary>
    /// 25 Dec: Profile page (main-menu profile chip). Left: crest avatar picker (shape, primary, secondary) with a live preview and
    /// the firm name. Right: career stats and the account (status, masked email, link email, log out, delete account, privacy policy).
    /// </summary>
    public sealed class Wp15ProfileScreen : Wp15FirmPage
    {
        static Wp15ProfileScreen instance;
        protected override string Title => "Profile";
        Image preview; TextMeshProUGUI nameMsg; TMP_InputField nameField; Image[] shapeTiles, primTiles, secTiles;
        bool quiet;   // crest taps rebuild without replaying the entry motion

        public static Wp15ProfileScreen Open()
        {
            if (!instance) { instance = Create<Wp15ProfileScreen>("WP15 Profile", 450); if (Application.isPlaying) DontDestroyOnLoad(instance.gameObject); }
            instance.Show(); return instance;
        }
        void OnDestroy() { if (instance == this) instance = null; }

        protected override void Build() => Header();

        const float RightW = 720f, Gap = 40f;

        protected override void Rebuild()
        {
            NewContent(0, 0, 0, 0);
            var d = Data;
            if (d != null && string.IsNullOrEmpty(d.JoinedUtc)) { d.JoinedUtc = DateTime.UtcNow.ToString("yyyy-MM-dd"); GameManager.Save(); }

            // ---- left: crest + firm name
            var left = Wp15Ui.Panel("Crest", content, Wp15Anchor.TopLeft, 60, 220, 1000, 1040);
            { var r = left.rectTransform; r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = new Vector2(60, 50); r.offsetMax = new Vector2(-(60 + RightW + Gap), -220); }
            preview = Wp15Crest.Create(left.transform, Wp15Anchor.TopLeft, 40, 40, 290, d);
            if (Application.isPlaying) preview.gameObject.AddComponent<Wp15Float>().pixels = 6f;
            Eyebrow(left.transform, "FIRM NAME", 370, 56);
            nameField = Field(left.transform, d != null ? d.FirmName : "", 370, 100, 520);
            nameField.characterLimit = 20; nameField.onEndEdit.AddListener(SaveName);
            nameMsg = Wp15Ui.Text(left.transform, "Tap to rename (3-20 letters). Shown on the menu, crew and ranks.", Wp15Anchor.TopLeft, 370, 200, 560, 80, 26, Wp15Glass.Muted);
            nameMsg.textWrappingMode = TextWrappingModes.Normal;

            Eyebrow(left.transform, "SHAPE", 40, 380);
            var shapes = Row(left.transform, 420, 82);
            var tiles = new List<RectTransform>();
            shapeTiles = new Image[Wp15Crest.ShapeCount]; primTiles = new Image[Wp15Crest.Colours.Length]; secTiles = new Image[Wp15Crest.Colours.Length];
            for (int i = 0; i < Wp15Crest.ShapeCount; i++)
            {
                int k = i;
                var t = shapeTiles[i] = Tile(shapes, Wp15Crest.Get(i, Wp15Crest.TilePrimary, Wp15Crest.TileSecondary), 82, Wp15Crest.ShapeNames[i]);
                t.GetComponent<Button>().onClick.AddListener(() => Pick(dd => dd.CrestShape = k));
                tiles.Add(t.rectTransform);
            }
            Eyebrow(left.transform, "PRIMARY COLOUR", 40, 560);
            var prim = Row(left.transform, 600, 70);
            for (int i = 0; i < Wp15Crest.Colours.Length; i++) { int k = i; var t = primTiles[i] = Swatch(prim, i); t.GetComponent<Button>().onClick.AddListener(() => Pick(dd => dd.CrestPrimary = k)); tiles.Add(t.rectTransform); }
            Eyebrow(left.transform, "SECONDARY COLOUR", 40, 720);
            var sec = Row(left.transform, 760, 70);
            for (int i = 0; i < Wp15Crest.Colours.Length; i++) { int k = i; var t = secTiles[i] = Swatch(sec, i); t.GetComponent<Button>().onClick.AddListener(() => Pick(dd => dd.CrestSecondary = k)); tiles.Add(t.rectTransform); }
            Mark(d);
            if (!quiet) { Wp15Motion.In(left, new Vector2(-260, 0), .06f); Wp15Motion.Rise(tiles.ToArray(), .15f, .02f); }

            // ---- right: career + account
            var right = Wp15Ui.Panel("Account", content, Wp15Anchor.TopRight, 60, 220, RightW, 1040);
            { var r = right.rectTransform; r.anchorMin = new Vector2(1, 0); r.anchorMax = new Vector2(1, 1); r.offsetMin = new Vector2(-(60 + RightW), 50); r.offsetMax = new Vector2(-60, -220); }
            Eyebrow(right.transform, "CAREER", 40, 34);
            var pm = PlayerProgression.Mode.Hooligan; int max = PlayerProgression.MissionLevels(pm);
            int lv = d == null ? 1 : Mathf.Clamp(PlayerProgression.Level(pm), 1, max);
            Stat(right.transform, 78, "Level", $"{lv} / {max}");
            Wp15Ui.Meter(right.transform, Wp15Anchor.TopLeft, 40, 150, RightW - 80, 14, lv / (float)max, Wp15Glass.Gold).Animate(lv / (float)max, .8f, .3f);
            Stat(right.transform, 180, "Total stars", d == null ? "0" : PlayerProgression.TotalStars().ToString());
            Stat(right.transform, 250, "Wins", d == null ? "0" : d.Wins.ToString("N0"));
            Stat(right.transform, 320, "Reputation", d == null ? "0" : d.Reputation.ToString("N0"));
            Stat(right.transform, 390, "Joined", d == null || string.IsNullOrEmpty(d.JoinedUtc) ? "Today" : Joined(d.JoinedUtc));
            Line(right.transform, 40, 40, 470);

            Eyebrow(right.transform, "ACCOUNT", 40, 494);
            string mail = Wp15Account.Masked(Wp15Account.Email);
            Stat(right.transform, 536, "Status", Wp15Account.Status);
            if (!string.IsNullOrEmpty(mail)) Stat(right.transform, 600, "Email", mail);
            float by = string.IsNullOrEmpty(mail) ? 620 : 680;
            var buttons = new List<RectTransform>();
            if (Wp15Account.IsGuest)
            {
                var link = Wp15Ui.Button(right.transform, "Link email account", "user", Wp15Accent.Firm, Wp15ButtonSize.Medium, Wp15Anchor.TopLeft, 40, by, RightW - 80);
                link.Clicked += () => LinkPopup(Rebuild); buttons.Add((RectTransform)link.transform); by += 120;
            }
            var logout = Wp15Ui.Button(right.transform, "Log out", null, Wp15Accent.Steel, Wp15ButtonSize.Medium, Wp15Anchor.TopLeft, 40, by, (RightW - 100) / 2f);
            logout.Clicked += () => AskLogOut(); buttons.Add((RectTransform)logout.transform);
            var del = Wp15Ui.Button(right.transform, "Delete account", null, Wp15Accent.Steel, Wp15ButtonSize.Medium, Wp15Anchor.TopLeft, 60 + (RightW - 100) / 2f, by, (RightW - 100) / 2f);
            if (del.label) del.label.color = Wp15Theme.Hex(0xFF9BA1);
            del.Clicked += () => AskDelete(); buttons.Add((RectTransform)del.transform); by += 120;
            if (!string.IsNullOrEmpty(Wp15Popups.PrivacyPolicyUrl))
            {
                var pp = Wp15Ui.Button(right.transform, "Privacy policy", "lock", Wp15Accent.Steel, Wp15ButtonSize.Small, Wp15Anchor.TopLeft, 40, by, RightW - 80);
                pp.Clicked += () => Application.OpenURL(Wp15Popups.PrivacyPolicyUrl); buttons.Add((RectTransform)pp.transform);
            }
            if (!quiet) { Wp15Motion.In(right, new Vector2(260, 0), .1f); Wp15Motion.Rise(buttons.ToArray(), .3f, .05f); }
        }

        static string Joined(string iso) => DateTime.TryParse(iso, out var t) ? t.ToString("d MMM yyyy") : iso;

        // ------------------------------------------------------------------ crest picking

        void Pick(Action<PlayerData> set)
        {
            var d = Data; if (d == null) { Wp15Toast.Show("Start a career first"); return; }
            set(d); GameManager.Save();
            // 25 Dec: update in place (the full rebuild per tap destroyed the page under the finger and churned the crest cache)
            Wp15Crest.Refresh(preview, d); if (preview) Wp15Motion.Punch(preview.rectTransform, 1.08f);
            Mark(d);
            RefreshMenu();
            foreach (var page in FindObjectsByType<Wp15FirmPage>(FindObjectsSortMode.None)) if (page != this && page.gameObject.activeInHierarchy) page.SendMessage("Rebuild", SendMessageOptions.DontRequireReceiver);
        }

        static void RefreshMenu() { var mm = FindFirstObjectByType<Wp15MainMenuScreen>(); if (mm) mm.Refresh(); }

        // ------------------------------------------------------------------ firm name

        static readonly string[] Banned = { "fuck", "shit", "cunt", "nigg", "fag", "bitch", "whore", "slut", "rape", "nazi", "hitler", "paki", "dick", "cock", "pussy", "wank", "twat", "bastard", "retard", "kkk", "spic", "kike", "chink" };

        public static string ValidateName(string raw, out string clean)
        {
            clean = (raw ?? "").Trim();
            while (clean.Contains("  ")) clean = clean.Replace("  ", " ");
            if (clean.Length < 3) return "At least 3 characters.";
            if (clean.Length > 20) return "At most 20 characters.";
            foreach (char c in clean) if (!(char.IsLetterOrDigit(c) || c == ' ' || c == '-' || c == '.' || c == '&' || c == '\'')) return "Letters, numbers, spaces and - . & ' only.";
            var sb = new StringBuilder(clean.Length);
            foreach (char ch in clean.ToLowerInvariant())
            {
                char c = ch switch { '0' => 'o', '1' => 'i', '3' => 'e', '4' => 'a', '5' => 's', '7' => 't', '@' => 'a', '$' => 's', _ => ch };
                if (char.IsLetter(c)) sb.Append(c);
            }
            string flat = sb.ToString();
            foreach (var w in Banned) if (flat.Contains(w)) return "Pick another name.";
            return null;
        }

        void SaveName(string value)
        {
            var d = Data; if (d == null) return;
            string err = ValidateName(value, out var clean);
            if (err != null) { nameMsg.text = err; nameMsg.color = Wp15Theme.Hex(0xFF9BA1); Wp15Motion.Shake(nameField.GetComponent<RectTransform>(), 8f); return; }
            if (clean == d.FirmName) return;
            d.FirmName = clean; GameManager.Save();
            nameMsg.text = "Saved."; nameMsg.color = Wp15Theme.Hex(0x7CF0AE);
            Wp15Crest.Refresh(preview, d); RefreshMenu();
        }

        // ------------------------------------------------------------------ account

        /// <summary>Log out with a confirm (also used by Settings > Account). <paramref name="back"/> runs on cancel.</summary>
        public static void AskLogOut(Action back = null)
        {
            bool guest = Wp15Account.IsGuest;
            string detail = guest
                ? "You are a guest: your progress is only on this device. Link an email first to keep it on another phone."
                : "You can sign back in with your email.";
            Wp15Popups.Confirm("Log out?", "Log out", detail, "user", Currency.Cash, 0, "Log out", Wp15Account.LogOut, back);
        }

        public static void AskDelete(Action back = null)
        {
            Wp15Popups.Confirm("Delete account?", "Delete account", "This removes your firm, police career, progress and settings. It cannot be undone.", "close", Currency.Cash, 0, "Continue",
                () => Wp15Popups.Confirm("Are you sure?", "Delete everything", "Last step: your account and all progress will be deleted now.", "close", Currency.Cash, 0, "Delete", Wp15Account.DeleteAccount, back), back);
        }

        /// <summary>Link email for a guest (Profile and Settings > Account). <paramref name="after"/> runs when the popup closes (cancel or linked).</summary>
        public static void LinkPopup(Action after = null)
        {
            var panel = Wp15Popups.Frame("LinkEmail", 1000, 760, 0, false);
            Wp15Ui.Ribbon(panel.transform, "Link email", Wp15Accent.Reward, Wp15Anchor.Top, 0, -38, 600, 80, 48);
            Wp15Ui.Text(panel.transform, "Keeps your progress if you change phone.", Wp15Anchor.Top, 0, 70, 900, 50, 30, Wp15Glass.Body, false, TextAlignmentOptions.Center);
            var email = Field(panel.transform, "", 100, 140, 800, "Email", TMP_InputField.ContentType.EmailAddress);
            var user = Field(panel.transform, "", 100, 250, 800, "Username (3-20 letters or numbers)", TMP_InputField.ContentType.Alphanumeric);
            var pass = Field(panel.transform, "", 100, 360, 800, "Password (6+ characters)", TMP_InputField.ContentType.Password);
            var msg = Wp15Ui.Text(panel.transform, "", Wp15Anchor.Top, 0, 460, 880, 44, 28, Wp15Theme.Hex(0xFF9BA1), false, TextAlignmentOptions.Center);
            var cancel = Wp15Ui.Button(panel.transform, "Cancel", null, Wp15Accent.Steel, Wp15ButtonSize.Medium, Wp15Anchor.BottomLeft, 60, 50, 360);
            cancel.Clicked += () => { Wp15Popups.Close(); after?.Invoke(); };
            var go = Wp15Ui.Button(panel.transform, "Link", null, Wp15Accent.Firm, Wp15ButtonSize.Medium, Wp15Anchor.BottomRight, 60, 50, 480);
            go.Primary(); bool busy = false;
            go.Clicked += () =>
            {
                if (busy) return;
                string e = email.text.Trim(), u = user.text.Trim(), p = pass.text;
                if (e.Length < 5 || !e.Contains("@") || !e.Contains(".")) { msg.text = "Enter a valid email."; return; }
                if (u.Length < 3 || u.Length > 20) { msg.text = "Username: 3-20 letters or numbers."; return; }
                if (p.Length < 6) { msg.text = "Password: at least 6 characters."; return; }
                busy = true; msg.color = Wp15Glass.Body; msg.text = "Linking…";
                Wp15Account.LinkEmail(e, u, p, (ok, m) =>
                {
                    busy = false;
                    if (!ok) { msg.color = Wp15Theme.Hex(0xFF9BA1); msg.text = string.IsNullOrEmpty(m) ? "Could not link. Try again." : m; return; }
                    Wp15Popups.Close(); Wp15Toast.Show("Email linked: progress is safe"); after?.Invoke();
                });
            };
        }

        // ------------------------------------------------------------------ small builders

        static void Eyebrow(Transform p, string text, float x, float y)
        {
            var t = Wp15Ui.Text(p, text, Wp15Anchor.TopLeft, x, y, 600, 34, 24, Wp15Glass.Gold); t.characterSpacing = 12; t.fontStyle = FontStyles.Bold;
        }

        static void Stat(Transform p, float y, string label, string value)
        {
            Wp15Ui.Text(p, label, Wp15Anchor.TopLeft, 40, y, 300, 56, 34, Wp15Glass.Body);
            var v = Wp15Ui.Text(p, value, Wp15Anchor.TopRight, 40, y, 380, 56, 38, Color.white, true, TextAlignmentOptions.MidlineRight);
            v.enableAutoSizing = true; v.fontSizeMin = 24; v.textWrappingMode = TextWrappingModes.NoWrap;
        }

        static RectTransform Row(Transform p, float y, float h)
        {
            var r = Wp15Ui.Rect("Row", p); Wp15Ui.FillWidth(r, 40, 40, y, h);
            var hl = Wp15Ui.Row(r, 10, TextAnchor.MiddleLeft, false); hl.childControlWidth = false; hl.childControlHeight = false;
            return r;
        }

        static Image Tile(Transform row, Sprite crest, float size, string name)
        {
            var bg = Wp15Ui.Image("Shape_" + name, row, Wp15Glass.Panel(false), Color.white, true); bg.type = Image.Type.Sliced; Wp15Ui.Size(bg, size, size);
            var o = bg.gameObject.AddComponent<Outline>(); o.effectColor = Wp15Glass.Gold; o.effectDistance = new Vector2(3, -3);
            var i = Wp15Ui.Image("Crest", bg.transform, crest, Color.white); Wp15Ui.Fill(i.rectTransform, 8, 8, 8, 8); i.preserveAspect = true; i.raycastTarget = false;
            var b = bg.gameObject.AddComponent<Button>(); b.transition = Selectable.Transition.None; b.targetGraphic = bg;
            return bg;
        }

        static Image Swatch(Transform row, int colour)
        {
            var ring = Wp15Ui.Image("Colour_" + Wp15Crest.ColourNames[colour], row, Wp15Atlas.Get("circle"), Color.white, true); Wp15Ui.Size(ring, 70, 70);
            var dot = Wp15Ui.Image("Dot", ring.transform, Wp15Atlas.Get("circle"), Wp15Crest.Colours[colour]); dot.raycastTarget = false;
            var b = ring.gameObject.AddComponent<Button>(); b.transition = Selectable.Transition.None; b.targetGraphic = ring;
            return ring;
        }

        /// <summary>25 Dec: selection shown in place (gold tile + outline, gold ring + bigger inset); no rebuild per tap.</summary>
        void Mark(PlayerData d)
        {
            int s = d != null ? d.CrestShape : -1, p = d != null ? d.CrestPrimary : -1, q = d != null ? d.CrestSecondary : -1;
            if (shapeTiles != null) for (int i = 0; i < shapeTiles.Length; i++)
            {
                var t = shapeTiles[i]; if (!t) continue; bool on = i == s;
                t.color = on ? new Color(1f, .82f, .45f, 1f) : new Color(1, 1, 1, .7f);
                var o = t.GetComponent<Outline>(); if (o) o.enabled = on;
            }
            MarkRing(primTiles, p); MarkRing(secTiles, q);
        }

        static void MarkRing(Image[] rings, int sel)
        {
            if (rings == null) return;
            for (int i = 0; i < rings.Length; i++)
            {
                var r = rings[i]; if (!r) continue; bool on = i == sel;
                r.color = on ? Wp15Glass.Gold : new Color(1, 1, 1, .25f);
                var dot = r.transform.Find("Dot") as RectTransform; float inset = on ? 9 : 5; if (dot) Wp15Ui.Fill(dot, inset, inset, inset, inset);
                r.rectTransform.localScale = on ? new Vector3(1.08f, 1.08f, 1f) : Vector3.one;
            }
        }

        TMP_InputField Field(Transform parent, string value, float x, float y, float w) => Field(parent, value, x, y, w, "Firm name", TMP_InputField.ContentType.Standard);

        /// <summary>Same field look as the Login screen: dark ink plate, hairline, gold caret.</summary>
        static TMP_InputField Field(Transform parent, string value, float x, float y, float w, string hint, TMP_InputField.ContentType type)
        {
            var T = Wp15Theme.Current;
            var rt = Wp15Ui.Rect("Field_" + hint, parent, Wp15Anchor.TopLeft, x, y, w, 84);
            // 25 Dec: a visible field (light glass plate + gold edge) instead of the near-invisible ink plate
            var bg = rt.gameObject.AddComponent<Image>(); bg.sprite = Wp15Glass.Panel(false); bg.type = Image.Type.Sliced; bg.color = new Color(.55f, .66f, .9f, .5f); bg.raycastTarget = true;
            { var edge = rt.gameObject.AddComponent<Outline>(); edge.effectColor = new Color(Wp15Glass.Gold.r, Wp15Glass.Gold.g, Wp15Glass.Gold.b, .7f); edge.effectDistance = new Vector2(2, -2); }
            var hair = Wp15Glass.Hairline(rt, .5f); if (hair) Wp15Ui.FillWidth(hair.rectTransform, 0, 0, 82, 2);
            var area = new GameObject("Text Area", typeof(RectTransform), typeof(RectMask2D)); var art = (RectTransform)area.transform; art.SetParent(rt, false); Wp15Ui.Fill(art, 24, 6, 24, 6);
            var text = Wp15Ui.Text(art, "", Wp15Anchor.Center, 0, 0, 100, 40, 36, T.text, false, TextAlignmentOptions.MidlineLeft); Wp15Ui.Fill(text.rectTransform); text.enableAutoSizing = false; text.textWrappingMode = TextWrappingModes.NoWrap;
            var ph = Wp15Ui.Text(art, hint, Wp15Anchor.Center, 0, 0, 100, 40, 36, T.textMuted, false, TextAlignmentOptions.MidlineLeft); Wp15Ui.Fill(ph.rectTransform); ph.enableAutoSizing = false; ph.textWrappingMode = TextWrappingModes.NoWrap;
            var input = rt.gameObject.AddComponent<TMP_InputField>();
            input.textViewport = art; input.textComponent = text; input.placeholder = ph; input.targetGraphic = bg; input.fontAsset = text.font; input.pointSize = 36;
            input.contentType = type; input.lineType = TMP_InputField.LineType.SingleLine;
            input.caretColor = T.reward; input.selectionColor = new Color(T.reward.r, T.reward.g, T.reward.b, .35f);
            input.text = value ?? "";
            return input;
        }
    }
}
