#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using HooliganManager.NewCity.Police;
using HooliganManager.UIKit.Wp15;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace HooliganManager.NewCity.EditorTools
{
    /// <summary>
    /// 25 Dec: bridge command <c>ui-crawl:home|matchday|away|police</c>. Presses every button that can be reached, opens every panel the code can open, takes a
    /// Game-view shot of each new screen (Captures/Ui_&lt;mode&gt;) and names every visible graphic that is not WP15 (old font, old art, flat box). Isolated save.
    /// Report Artifacts/NewCity/ui-crawl-&lt;mode&gt;.txt. Editor evidence only.
    /// </summary>
    [InitializeOnLoad]
    public static class NewCityUiCrawler
    {
        const string Key = "HM.UiCrawl", ModeKey = "HM.UiCrawl.Mode", Save = "Artifacts/NewCity/crawl-save.json", PSave = "Artifacts/NewCity/crawl-police-save.json";
        static readonly NewCityPlayRunner runner; static readonly List<string> log = new List<string>(), errors = new List<string>();
        static readonly HashSet<string> pressed = new HashSet<string>(), screens = new HashSet<string>(); static readonly Dictionary<string, string> old = new Dictionary<string, string>(); static int shots, oldScreens; static float t0;
        static string Mode => SessionState.GetString(ModeKey, "home");
        static string Dir => "Artifacts/NewCity/Captures/Ui_" + Mode + Part + "/"; static string Part => SessionState.GetString(ModeKey + ".Part", "");

        static NewCityUiCrawler()
        {
            runner = new NewCityPlayRunner(Key, Run, Finish) { TimeoutSeconds = 480 };
            if (SessionState.GetBool(Key, false)) { SaveDataInLocal.EditorSaveOverride = Path.GetFullPath(Save); if (Mode == "police") PoliceSave.OverridePath = Path.GetFullPath(PSave); }
        }
        public static bool Handles(string c) => c.StartsWith("ui-crawl:");
        public static void Begin(string c)
        {
            if (EditorApplication.isPlaying) throw new InvalidOperationException("Stop Play mode first."); { var a = c.Substring(9).Split(':'); SessionState.SetString(ModeKey, a[0]); SessionState.SetString(ModeKey + ".Part", a.Length > 1 ? "_" + a[1] : ""); } foreach (var p in new[] { Save, PSave }) if (File.Exists(p)) File.Delete(p);
            Directory.CreateDirectory(Dir); foreach (var f in Directory.GetFiles(Dir, "*.png")) File.Delete(f);
            SaveDataInLocal.EditorSaveOverride = Path.GetFullPath(Save);
            var d = new PlayerData { Money = 10000, Fans = 8, PlayerName = "QA", AcceptedPrivacyPolicy = true };
            for (int i = 0; i < 8; i++) d.RecruitedAgents.Add(new AgentData("Lad " + (i + 1), i));
            d.HomeBuildings = new List<HomeBuildingState> { new HomeBuildingState { site = 0, level = 1, complete = true }, new HomeBuildingState { site = 1, level = 2, complete = true } };
            if (Mode == "away") { d.CurrentLevel = 2; d.LastSelectedDestination = "North End"; d.SelectedAwayAgentIds = d.RecruitedAgents.Select(a => a.AgentId).ToList(); d.ActiveAwayAgentIds = new List<string>(d.SelectedAwayAgentIds); }
            SaveDataInLocal.DataSave(d);
            runner.Begin();
        }

        static void Say(string s) => log.Add($"{Time.realtimeSinceStartup - t0,6:0.0}  {s}");
        static string PathOf(Transform t, int n) { var l = new List<string>(); for (var p = t; p && l.Count < n; p = p.parent) l.Insert(0, p.name.Replace("(Clone)", "")); return string.Join("/", l); }
        static string Label(Component b) { var t = b.GetComponentInChildren<TMP_Text>(); if (t && !string.IsNullOrEmpty(t.text)) return t.text.Replace('\n', ' '); var l = b.GetComponentInChildren<Text>(); return l && l.text != null ? l.text.Replace('\n', ' ') : ""; }
        static string KeyOf(Selectable b) => Regex.Replace(PathOf(b.transform, 3) + "|" + Label(b), "[0-9.,£:]+", "#");
        static Rect ScreenRect(RectTransform rt) { var c = new Vector3[4]; rt.GetWorldCorners(c); return Rect.MinMaxRect(c[0].x, c[0].y, c[2].x, c[2].y); }
        static float Alpha(Graphic g) { float a = g.color.a * g.canvasRenderer.GetAlpha(); for (var p = g.transform; p; p = p.parent) { var cg = p.GetComponent<CanvasGroup>(); if (cg) { a *= cg.alpha; if (cg.ignoreParentGroups) break; } } return a; }
        static bool Seen(Graphic g)
        {
            if (!g || !g.isActiveAndEnabled || !g.canvas || !g.canvas.enabled || g.canvas.renderMode == RenderMode.WorldSpace || g.canvasRenderer.cull) return false;
            var r = ScreenRect(g.rectTransform); if (r.width < 6 || r.height < 6 || r.xMax < 4 || r.yMax < 4 || r.xMin > Screen.width - 4 || r.yMin > Screen.height - 4) return false;
            if (Alpha(g) < .08f) return false;
            var hits = Hits(new Vector2(Mathf.Clamp(r.center.x, 2, Screen.width - 2), Mathf.Clamp(r.center.y, 2, Screen.height - 2)));
            // covered by a full sheet that draws over it? (only things that take the pointer can say so)
            if (hits.Count > 0) { var top = hits[0].gameObject.GetComponentInParent<Canvas>(); if (top && top.rootCanvas != g.canvas.rootCanvas && top.rootCanvas.sortingOrder > g.canvas.rootCanvas.sortingOrder && hits[0].gameObject.name == "Dim") return false; }
            return true;
        }
        static List<RaycastResult> Hits(Vector2 at) { var l = new List<RaycastResult>(); if (EventSystem.current) EventSystem.current.RaycastAll(new PointerEventData(EventSystem.current) { position = at }, l); return l.Where(h => h.module is GraphicRaycaster).ToList(); }

        static string WhyOld(Graphic g)
        {
            if (g is TextMeshProUGUI t) return string.IsNullOrWhiteSpace(t.text) || t.font == Wp15Fonts.Display || t.font == Wp15Fonts.Body ? null : "font " + (t.font ? t.font.name : "none") + " \"" + (t.text.Length > 24 ? t.text.Substring(0, 24) : t.text).Replace('\n', ' ') + "\"";
            if (g is Text l) return string.IsNullOrWhiteSpace(l.text) || l.font && (l.font.name.StartsWith("Lilita") || l.font.name.StartsWith("Barlow")) ? null : "legacy font " + (l.font ? l.font.name : "none") + " \"" + l.text + "\"";
            if (g is Image i)
            {
                var r = ScreenRect(i.rectTransform);
                if (!i.sprite) return i.type != Image.Type.Filled && r.width > 90 && r.height > 36 && !(r.width > Screen.width * .9f && r.height > Screen.height * .8f) && Alpha(i) > .25f && i.name != "Dim" ? $"flat box {r.width:0}x{r.height:0}" : null;
                string p = AssetDatabase.GetAssetPath(i.sprite); string n = i.sprite.name + (i.sprite.texture ? "@" + i.sprite.texture.name : "");
                if (n.Contains("TacticalPanel") || n.StartsWith("UISprite") || n.StartsWith("Background@")) return "old art " + n;
                if (p.Contains("Updated UI") || p.Contains("UpdatedUI") || p.Contains("M2Presentation") || p.Contains("Landscape")) return "old art " + Path.GetFileName(p);
            }
            return null;
        }
        /// <summary>Root panels that are open now: one screen = one set of them.</summary>
        static string ScreenId()
        {
            var ids = new SortedSet<string>();
            foreach (var b in UnityEngine.Object.FindObjectsByType<Selectable>(FindObjectsSortMode.None)) if (b.isActiveAndEnabled && b.targetGraphic && Seen(b.targetGraphic)) ids.Add(Regex.Replace(PathOf(b.transform, 2), "[0-9]+", "#"));
            return string.Join(";", ids);
        }
        static IEnumerator Look(string how)
        {
            yield return .5f;
            string id = ScreenId(); bool isNew = screens.Add(id); var bad = new List<string>();
            foreach (var g in UnityEngine.Object.FindObjectsByType<Graphic>(FindObjectsSortMode.None))
            {
                string why = WhyOld(g); if (why == null || !Seen(g)) continue; string k = Regex.Replace(PathOf(g.transform, 5), "[0-9]+", "#");
                if (!old.ContainsKey(k)) { old[k] = why; bad.Add(k + "  " + why); }
            }
            if (!isNew && bad.Count == 0) yield break;
            shots++; if (bad.Count > 0) oldScreens++;
            string file = $"{shots:00}{(bad.Count > 0 ? "_OLD" : "")}_{Regex.Replace(how, "[^A-Za-z0-9]+", "-").Trim('-')}"; if (file.Length > 60) file = file.Substring(0, 60);
            ScreenCapture.CaptureScreenshot(Dir + file + ".png"); Say($"screen {file}: {bad.Count} old"); foreach (var b in bad.Take(14)) Say("     " + b); if (bad.Count > 14) Say($"     and {bad.Count - 14} more");
            yield return .15f;
        }
        static readonly string[] Leaves = { "& MENU", "ABORT", "ABANDON", "ENTER HOME", "EXIT", "QUIT", "LEAVE", "MAIN MENU", "TO MENU", "LOG OUT", "DELETE", "END MATCHDAY", "RETURN TO HQ", "NEW GAME", "START NEW", "RESTART", "PLAY AGAIN", "GO TO", "TRAVEL", "END SHIFT", "HEADQUARTERS" };
        static bool Left(string s) { s = s.ToUpperInvariant(); return Leaves.Any(s.Contains); }
        static Selectable NextButton()
        {
            Selectable best = null; int order = int.MinValue;
            foreach (var b in UnityEngine.Object.FindObjectsByType<Selectable>(FindObjectsSortMode.None))
            {
                if (!(b is Button) && !(b is Toggle) && b.GetType().Name != "ButtonUI" || !b.IsInteractable() || !b.isActiveAndEnabled || pressed.Contains(KeyOf(b))) continue;
                var c = b.GetComponentInParent<Canvas>(); if (!c || c.renderMode == RenderMode.WorldSpace || !(b.transform is RectTransform rt)) continue;
                var at = ScreenRect(rt).center; if (at.x < 0 || at.y < 0 || at.x > Screen.width || at.y > Screen.height) continue;
                var h = Hits(at); if (h.Count == 0 || !h[0].gameObject.transform.IsChildOf(b.transform)) continue;
                if (Left(Label(b) + " " + b.name)) { pressed.Add(KeyOf(b)); Say("not pressed (leaves the mode): " + PathOf(b.transform, 3) + " " + Label(b)); continue; }
                bool closes = Regex.IsMatch((b.name + " " + Label(b)).ToUpperInvariant(), "CLOSE|CANCEL|BACK|DONE|RESUME"); int o = c.rootCanvas.sortingOrder * 2 + (closes ? 0 : 1) + (closes ? -100000 : 0);
                if (o > order) { order = o; best = b; }
            }
            return best;
        }
        static void Click(Selectable b) { var e = new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Left, position = ScreenRect((RectTransform)b.transform).center }; ExecuteEvents.Execute(b.gameObject, e, ExecuteEvents.pointerDownHandler); ExecuteEvents.Execute(b.gameObject, e, ExecuteEvents.pointerUpHandler); ExecuteEvents.Execute(b.gameObject, e, ExecuteEvents.pointerClickHandler); }
        static void CloseAll()
        {
            if (GamePopup.AnyOpen) GamePopup.Instance.Hide(); Wp15Popups.Close(); foreach (var s in UnityEngine.Object.FindObjectsByType<Wp15Screen>(FindObjectsSortMode.None)) if (s && s.isActiveAndEnabled) s.Hide(); if (LiveMiniMap.IsExpanded) UnityEngine.Object.FindAnyObjectByType<LiveMiniMap>()?.SendMessage("Collapse", SendMessageOptions.DontRequireReceiver); if (GameFeedback.SettingsOpen) UnityEngine.Object.FindAnyObjectByType<AudioSettingsSheet>()?.Hide(); var pm = UnityEngine.Object.FindAnyObjectByType<BattlePauseMenuController>(FindObjectsInactive.Include); if (pm && pm.IsVisible) pm.Hide(); CityUiSheets.CloseCurrent(); HooliganManager.UIKit.ResultModal.Close(); WorldChoiceBar.DismissCurrent();
            var hud = ModernCityHud.Instance; if (hud) { if (hud.SheetOpen) hud.CloseSheet(); if (hud.OrdersOpen) hud.ToggleOrders(); }
            if (NpcConversationUI.Instance && NpcConversationUI.Instance.IsConversationOpen) NpcConversationUI.Instance.Close(); if (Time.timeScale == 0) Time.timeScale = 1;
        }
        static IEnumerator Crawl(string from, float seconds)
        {
            float end = Time.realtimeSinceStartup + seconds; int n = 0;
            while (Time.realtimeSinceStartup < end && n < 90)
            {
                var b = NextButton(); if (!b) break; n++; string k = KeyOf(b), name = Label(b).Length > 1 ? Label(b) : b.name; pressed.Add(k); Say("press " + PathOf(b.transform, 3) + " \"" + Label(b) + "\"");
                try { Click(b); } catch (Exception e) { errors.Add("press " + k + ": " + e.Message); }
                yield return Look(from + "_" + name);
            }
            CloseAll(); yield return .4f;
        }

        static IEnumerator Open(string name, Action open)
        {
            CloseAll(); yield return .35f; try { open(); } catch (Exception e) { errors.Add("open " + name + ": " + e.GetType().Name + " " + e.Message + " " + (e.StackTrace ?? "").Split('\n').FirstOrDefault()); yield break; }
            Say("== " + name); yield return Look(name); yield return Crawl(name, 7f);
        }

        static IEnumerator Run()
        {
            log.Clear(); errors.Clear(); pressed.Clear(); screens.Clear(); old.Clear(); shots = oldScreens = 0; t0 = Time.realtimeSinceStartup; Application.logMessageReceived += OnLog;
            if (Mode == "police")
            {
                PoliceSave.OverridePath = Path.GetFullPath(PSave); var career = PoliceCareer.NewCareer(); career.tutorialDone = true; PoliceSave.Save(career); PoliceMode.Run(CityAreaId.A1_MarketStreet);
                yield return NewCityPlayRunner.Until(() => PoliceMode.Op && PoliceMode.Hud && PoliceMode.Op.Teams.Count > 0, 180); yield return 4f;
                yield return Look("briefing"); yield return Crawl("briefing", 60f); if (PoliceMode.Op) PoliceMode.Op.Deploy(); yield return 2f; if (PoliceMode.Op) PoliceMode.Op.SelectTeam(PoliceMode.Op.Teams[0]);
                yield return Look("team"); yield return Crawl("team", 200f); yield break;
            }
            CityGameplay.HomeMode = Mode != "away"; NewCityHooligan.Begin(Mode == "matchday" ? CityAreaId.A2_StadiumQuarter : Mode == "away" ? CityAreaId.A4_RailwayStationYard : CityAreaId.A1_MarketStreet);
            yield return NewCityPlayRunner.Until(() => BattleManager.instance && BattleManager.instance.BattleActive && AgentSelectionManager.instance && CityGameplay.Instance, 200); yield return 5f;
            // parts (about a minute each): hud = press everything on the HUD, places = every place card, panels = every panel; no part = all
            if (Part == "" || Part == "_hud") { yield return Look("start"); yield return Crawl("hud", 60f); if (Part != "") yield break; }
            var g = CityGameplay.Instance; var hud = ModernCityHud.Instance;
            if (Part == "" || Part == "_places") for (int i = 0; i < g.Locations.Length && i < g.LocationNames.Length; i++) { int at = i; yield return Open("place " + g.LocationNames[i], () => g.OpenLocation(at)); }
            if (Part == "_places") yield break;
            yield return Open("intel", g.ShowIntelReport); yield return Open("destinations", g.ToggleDestinations);
            yield return Open("ward", () => UnityEngine.Object.FindAnyObjectByType<SquadBoard>()?.ShowWard()); yield return Open("squad", () => UnityEngine.Object.FindAnyObjectByType<SquadBoard>()?.ShowSquad());
            yield return Open("operations", () => CityOperationsSystem.Instance?.OpenBoard()); yield return Open("development", () => UnityEngine.Object.FindAnyObjectByType<CityDevelopmentSystem>()?.OpenBoard());
            yield return Open("businesses", () => UnityEngine.Object.FindAnyObjectByType<CityBusinessSystem>()?.OpenLedger()); yield return Open("matchday board", () => MatchdayStrategySystem.Instance?.OpenBoard());
            yield return Open("actions", () => UnityEngine.Object.FindAnyObjectByType<CityActionSystem>()?.OpenActions()); yield return Open("van", () => UnityEngine.Object.FindAnyObjectByType<CrewVanSystem>()?.OpenDestinations());
            yield return Open("overview", () => UnityEngine.Object.FindAnyObjectByType<CityStrategyOverview>(FindObjectsInactive.Include)?.Toggle());
            yield return Open("journal", () => UnityEngine.Object.FindAnyObjectByType<CityMissionHUD>()?.OpenJourney()); yield return Open("trip", () => UnityEngine.Object.FindAnyObjectByType<CityMissionHUD>()?.OpenTripPlanner());
            if (hud) { yield return Open("management", hud.OpenManagement); yield return Open("home", hud.OpenHome); yield return Open("crew", hud.OpenCrew); yield return Open("help", hud.OpenHelp); yield return Open("orders", hud.ToggleOrders); }
            yield return Open("support packages", SquadCare.ShowPackages); yield return Open("shop", GamePurchasesService.OpenShop); yield return Open("recruit panel", () => g.OpenRecruitment(g.Locations[0], "HEADQUARTERS"));
            yield return Open("talk", () => { var npc = UnityEngine.Object.FindObjectsByType<SocialNpc>(FindObjectsSortMode.None).FirstOrDefault(); if (npc) UnityEngine.Object.FindAnyObjectByType<CityActionSystem>()?.OpenPedestrianActions(npc); });
            yield return Open("map", () => LiveMiniMap.Instance?.OpenTacticalMap()); yield return Open("settings", GameFeedback.OpenSettings); yield return Open("pause", () => UnityEngine.Object.FindAnyObjectByType<BattlePauseMenuController>(FindObjectsInactive.Include)?.Show());
            yield return Open("long popup", () => GamePopup.Instance.Show("SELECT YOUR FIRM", "Pick the firm you want to manage.", null, Enumerable.Range(1, 14).Select(i => new GamePopup.Option("FIRM " + i, i % 2 == 0 ? LandscapeUI.Green : LandscapeUI.PanelColor, null)).ToArray()));
        }

        static void OnLog(string m, string trace, LogType type) { if ((type == LogType.Error || type == LogType.Exception) && errors.Count < 40) errors.Add(type + ": " + m.Split('\n')[0] + " @ " + (trace ?? "").Split('\n').FirstOrDefault(x => x.Contains("Assets/Scripts"))); }
        static void Finish(string error)
        {
            Application.logMessageReceived -= OnLog; Time.timeScale = 1f; SaveDataInLocal.EditorSaveOverride = null; PoliceSave.OverridePath = null;
            var o = new List<string> { $"UI CRAWL {Mode}{Part}: buttons {pressed.Count}, screens {screens.Count}, shots {shots}, screens with old UI {oldScreens}, old graphics {old.Count}, errors {errors.Count}, runner {(error ?? "ok")}  {DateTime.Now:s}", "Editor Play mode, isolated save." };
            o.AddRange(errors); o.Add("OLD GRAPHICS:"); o.AddRange(old.OrderBy(x => x.Key).Select(x => "  " + x.Key + "  " + x.Value)); o.Add("LOG:"); o.AddRange(log);
            File.WriteAllLines("Artifacts/NewCity/ui-crawl-" + Mode + Part + ".txt", o);
        }
    }
}
#endif
