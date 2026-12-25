#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HooliganManager.UIKit.Wp15;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.UI;

namespace HooliganManager.NewCity.EditorTools
{
    /// <summary>
    /// 25 Dec: bridge command <c>journey:crew|return|home|away|won</c>. Starts in the main menu with an isolated save and presses real buttons with the
    /// real pointer, by the word that is written on them. crew = recruit, recovery, power-ups, upgrades, ads. return = menu, Home, back to the menu,
    /// recruit (the developer's dead button). home = the last Home goal, then "Away unlocked" while staying Home. away = Away card, trip page, trip 1
    /// and its lesson. Report Artifacts/NewCity/journey-NAME.txt, shots Captures/Journey. Editor evidence only.
    /// </summary>
    [InitializeOnLoad]
    public static class NewCityJourneyBot
    {
        const string Key = "HM.JourneyBot", PartKey = "HM.JourneyBot.Part", Save = "Artifacts/NewCity/journey-save.json", Qa = "HM_QA_JRN_", Shots = "Artifacts/NewCity/Captures/Journey/";
        static readonly NewCityPlayRunner runner;
        static readonly List<string> log = new List<string>(), errors = new List<string>();
        static int bad, good; static float t0; static InputSettings.EditorInputBehaviorInPlayMode keep;
        static string Part => SessionState.GetString(PartKey, "crew");

        static NewCityJourneyBot()
        {
            runner = new NewCityPlayRunner(Key, Run, Finish) { TimeoutSeconds = 240, StartScenePath = "Assets/Scenes/MainMenu.unity" };
            if (SessionState.GetBool(Key, false)) SaveDataInLocal.EditorSaveOverride = Path.GetFullPath(Save);
        }
        public static bool Handles(string c) => c.StartsWith("journey:");
        public static void Begin(string c)
        {
            string part = c.Substring(8); SessionState.SetString(PartKey, part);
            foreach (var p in new[] { Save, Save + ".police.json", Save + ".police.json.bak" }) if (File.Exists(p)) File.Delete(p);
            Directory.CreateDirectory(Shots); foreach (var f in Directory.GetFiles(Shots, part + "_*.png")) File.Delete(f);
            SaveDataInLocal.EditorSaveOverride = Path.GetFullPath(Save);
            var d = new PlayerData { Money = 9000, Fans = 8, PlayerName = "QA", AcceptedPrivacyPolicy = true };
            RecoveryProgression.Begin(d);
            for (int i = 0; i < (part == "home" ? 6 : 5); i++) d.RecruitedAgents.Add(new AgentData("Lad " + (i + 1), i));
            d.HomeBuildings = new List<HomeBuildingState> { new HomeBuildingState { site = 0, level = 1, complete = true }, new HomeBuildingState { site = 1, level = 1, complete = true }, new HomeBuildingState { site = 2, level = 1, complete = true } };
            PlayerProgression.Ensure(d); d.ProgHooligan = 8;
            if (part == "crew") { d.RecruitedAgents[0].CurrentHp = 0; d.RecruitedAgents[1].CurrentHp = d.RecruitedAgents[1].MaxHp * .3f; d.RecruitedAgents[2].Stamina = 20; }
            if (part == "shop") { d.Money = 4200; CampaignMissions.Ensure(d); d.CompletedCampaignMissions.Add(1); d.CurrentLevel = 2; d.HomeDefenceCompleted = true; for (int i = 0; i < 3; i++) d.RecruitedAgents.Add(new AgentData("Lad " + (i + 6), i + 5)); }
            if (part == "home")
            {   // everything but the last goal
                d.ProgHooligan = 7; d.CityCapturedZones ??= new List<string>(); d.CityCapturedZones.Add("M1:BARBER CORNER"); d.CityCapturedZones.Add("M1:CHURCH STREET");
                CampaignMissions.Ensure(d); d.CampaignActionKeys.Add("M1:matchday:1"); for (int i = 0; i < 3; i++) d.CampaignActionKeys.Add("M1:repel:" + i);
            }
            if (part == "away" || part == "won") { CampaignMissions.Ensure(d); d.CompletedCampaignMissions.Add(1); d.CurrentLevel = 2; d.HomeDefenceCompleted = true; }
            SaveDataInLocal.DataSave(d);
            runner.Begin();
        }

        static void Say(string s) { log.Add($"{Time.realtimeSinceStartup - t0,6:0.0}  {s}"); File.WriteAllLines($"Artifacts/NewCity/journey-{Part}.txt.live", log); }
        static void Check(bool ok, string s) { if (ok) good++; else bad++; Say((ok ? "PASS " : "FAIL ") + s); }
        static IEnumerator Shot(string n) { ScreenCapture.CaptureScreenshot($"{Shots}{Part}_{n}.png"); yield return .35f; }

        static readonly List<RaycastResult> hits = new List<RaycastResult>();
        static Transform Top(Vector2 p) { var es = EventSystem.current; if (!es) return null; hits.Clear(); es.RaycastAll(new PointerEventData(es) { position = p }, hits); return hits.Count > 0 ? hits[0].gameObject.transform : null; }
        static void MouseAt(Vector2 p, bool down) => InputSystem.QueueStateEvent(Mouse.current, new MouseState { position = p }.WithButton(MouseButton.Left, down));
        static string Plain(string s) => System.Text.RegularExpressions.Regex.Replace(s ?? "", "<.*?>", "").Trim();
        static Vector2 Mid(Component c) { var v = new Vector3[4]; ((RectTransform)c.transform).GetWorldCorners(v); var cv = c.GetComponentInParent<Canvas>().rootCanvas; var m = (v[0] + v[2]) * .5f; return cv.renderMode == RenderMode.ScreenSpaceOverlay ? (Vector2)m : RectTransformUtility.WorldToScreenPoint(cv.worldCamera, m); }
        static IEnumerable<Component> Pressables() => UnityEngine.Object.FindObjectsByType<Wp15Button>(FindObjectsSortMode.None).Cast<Component>()
            .Concat(UnityEngine.Object.FindObjectsByType<Button>(FindObjectsSortMode.None).Where(b => !b.GetComponent<Wp15Button>())).Where(c => c.gameObject.activeInHierarchy);
        static bool Is(Component c, string word) => c.name.Equals(word, StringComparison.OrdinalIgnoreCase) || c.GetComponentsInChildren<TMP_Text>().Any(t => Plain(t.text).StartsWith(word, StringComparison.OrdinalIgnoreCase));
        /// <summary>The first button with this word that a finger can really reach (nothing lies over it).</summary>
        static Component Reach(string word) => Pressables().FirstOrDefault(c => Is(c, word) && Top(Mid(c)) is Transform t && t.IsChildOf(c.transform));
        static bool Seen(string text) => UnityEngine.Object.FindObjectsByType<TMP_Text>(FindObjectsSortMode.None).Any(t => { var c = t.GetComponentInParent<Canvas>(); return c && c.rootCanvas.enabled && c.enabled && t.isActiveAndEnabled && Plain(t.text).IndexOf(text, StringComparison.OrdinalIgnoreCase) >= 0; });

        static IEnumerator Tap(string word, float wait = 1.1f, float patience = 5f)
        {
            Component b = null; float end = Time.realtimeSinceStartup + patience;
            while (!(b = Reach(word)) && Time.realtimeSinceStartup < end) yield return .15f;
            if (!b)
            {
                var hidden = Pressables().FirstOrDefault(c => Is(c, word)); Check(false, $"no reachable button \"{word}\"" + (hidden ? " (covered by " + Top(Mid(hidden))?.name + ")" : "")); yield return Shot("miss_" + word.Replace(' ', '_').Replace(':', '_'));
                Say("   on screen: " + string.Join(" | ", Pressables().Select(c => c.name + "=" + string.Join("/", c.GetComponentsInChildren<TMP_Text>().Select(t => Plain(t.text)).Take(3))).Distinct().Take(40))); throw new Exception("stopped: button \"" + word + "\" missing");
            }
            Say("tap " + word); if (EventSystem.current) EventSystem.current.SetSelectedGameObject(null); yield return Press(Mid(b));
            var es = EventSystem.current; bool took = !b || es && es.currentSelectedGameObject && (es.currentSelectedGameObject.transform.IsChildOf(b.transform) || b.transform.IsChildOf(es.currentSelectedGameObject.transform));
            if (!took) Say($"   no reaction to the press: focus {Application.isFocused}, event systems {UnityEngine.Object.FindObjectsByType<EventSystem>(FindObjectsSortMode.None).Length}, module {(es ? es.currentInputModule?.ToString().Split('\n')[0] : "none")}, mouse {Mouse.current.position.ReadValue()} of {Mid(b)}, mice {InputSystem.devices.Count(x => x is Mouse)}, selected {(es && es.currentSelectedGameObject ? es.currentSelectedGameObject.name : "none")}");
            yield return wait;
        }
        /// <summary>Down and up in different frames, also when the editor stutters.</summary>
        static IEnumerator Press(Vector2 p) { MouseAt(p, false); yield return Frames(3); MouseAt(p, true); yield return Frames(4); MouseAt(p, false); yield return Frames(2); }
        static Func<bool> Frames(int n) { int at = Time.frameCount + n; return () => Time.frameCount >= at; }
        static PlayerData D => GameManager.Data;
        static IEnumerator Wait(Func<bool> f, float s) { yield return NewCityPlayRunner.Until(f, s); }
        static bool CityUp => BattleManager.instance && BattleManager.instance.BattleActive && AgentSelectionManager.instance && CityGameplay.Instance;

        static IEnumerator Run()
        {
            log.Clear(); errors.Clear(); bad = good = 0; t0 = Time.realtimeSinceStartup; keep = InputSystem.settings.editorInputBehaviorInPlayMode;
            InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView; if (Mouse.current == null) InputSystem.AddDevice<Mouse>();
            Application.logMessageReceived += OnLog; Wp15Ftue.QaPrefix = Qa; Wp15Ftue.ResetProgress("hlevel7"); Wp15Ftue.ResetProgress(Wp15HooliganLevels.AwayId);
            PlayerProgression.EditorRealGates = true; PlayerProgression.UnlockAll = false; GuidedCityTutorial.EditorExerciseTutorial = true;
            yield return Wait(() => UnityEngine.Object.FindFirstObjectByType<Wp15MainMenuScreen>(), 60); yield return 2.5f;
            // the daily reward may greet the player first
            for (int i = 0; i < 3 && Wp15Popups.IsOpen; i++) { var x = Reach("Collect") ?? Reach("Claim") ?? Reach("Close"); if (!x) break; yield return Tap(Is(x, "Collect") ? "Collect" : Is(x, "Claim") ? "Claim" : "Close"); }
            yield return Shot("menu");
            if (Part == "crew") yield return Crew();
            else if (Part == "shop") yield return DailyShop();
            else if (Part == "return") yield return Return();
            else if (Part == "home") yield return Home();
            else if (Part == "won") yield return Won();
            else yield return Away();
        }

        /// <summary>26 Dec: the developer could not claim the daily reward. A real press on the tile, the money, and no second claim.</summary>
        static IEnumerator DailyShop()
        {
            D.PremiumGems = 120; yield return Tap("IconBtn_Shop"); yield return 1f; yield return Shot("shop"); int cash = D.Money;
            yield return Tap("Btn_ClaimDaily"); Check(D.Money == cash + 100, $"the daily reward pays £100: {cash} -> {D.Money}"); Check(Wp15Popups.IsOpen, "the reward card is open"); yield return Shot("claimed");
            yield return Tap("Collect"); yield return Shot("after"); Check(!Reach("Btn_ClaimDaily"), "no second claim on the same day"); Check(Seen("Claimed") && Seen("Next reward in"), "day 1 reads Claimed, the next one shows its time");
            for (int i = 0; i < 4; i++) { string tab = new[] { "Offers", "Currency", "Items", "Daily" }[i]; yield return Tap(tab); if (i < 3) yield return Shot("tab" + i); }
            var back = Pressables().FirstOrDefault(c => c.name.IndexOf("back", StringComparison.OrdinalIgnoreCase) >= 0 && Reach(c.name)); if (back) yield return Tap(back.name); yield return Shot("menu2");
            yield return Tap("Play"); yield return Shot("modes");
        }

        static IEnumerator Recruit(string when)
        {
            int n = D.RecruitedAgents.Count; yield return Tap("Crew"); Check(Wp15CrewScreen.IsUp, "crew page opens " + when);
            yield return Tap("Recruit"); Check(Wp15Popups.IsOpen && Pressables().Any(c => c.GetComponentInParent<Canvas>().rootCanvas.name.Contains("Popup") && Reach(c.name)), "recruit question is visible and can be pressed " + when); yield return Shot("recruit");
            var yes = Pressables().Where(c => c.GetComponentInParent<Canvas>().rootCanvas.name.Contains("Popup")).ToList(); Say("   popup buttons: " + string.Join(" | ", yes.Select(c => c.name)));
            yield return Tap(yes.Any(c => c.name == "Btn_Confirm") ? "Btn_Confirm" : "Recruit"); Check(D.RecruitedAgents.Count == n + 1, $"recruit adds a lad {when}: {n} -> {D.RecruitedAgents.Count}");
        }

        static IEnumerator Crew()
        {
            yield return Recruit("in the menu"); yield return Shot("crew");
            yield return Tap("Recovery"); yield return Shot("recovery");
            int hurt = D.RecruitedAgents.Count(a => a.NeedsCare); int cash = D.Money; yield return Tap("Heal £"); Check(D.RecruitedAgents.Count(a => a.NeedsCare) == hurt - 1 && D.Money < cash, "heal one lad costs cash");
            hurt = D.RecruitedAgents.Count(a => a.NeedsCare); yield return Tap("Free", .3f); yield return Wait(() => D.RecruitedAgents.Count(a => a.NeedsCare) < hurt, 12); Check(D.RecruitedAgents.Count(a => a.NeedsCare) == hurt - 1, "field medic ad heals one lad"); yield return 1f;
            yield return Tap("Power-ups"); yield return Tap("£"); Check(Enumerable.Range(0, CrewBoosts.Count).Any(i => CrewBoosts.Left(i) > 500), "a power-up bought with cash runs"); yield return Shot("boosts");
            yield return Tap("Upgrades"); int sum = Ranks(); yield return Tap("£"); Check(Ranks() == sum + 1, "an upgrade raises a rank"); yield return Shot("upgrades");
            yield return NewCityPlayRunner.Until(() => AdOfferService.View("ad_training").CanWatch, 70); yield return Tap("Free training", .3f); yield return Wait(() => D.FreeTraining > 0, 12); Check(D.FreeTraining == 1, "training ad gives one free upgrade"); yield return 1f;
            sum = Ranks(); cash = D.Money; yield return Tap("Btn_Free"); Check(Ranks() == sum + 1 && D.Money == cash && D.FreeTraining == 0, "the free upgrade costs nothing");
        }
        static int Ranks() => D.RecruitedAgents.Sum(a => a.HealthRank + a.PowerRank + a.SpeedRank + a.StaminaRank + a.IntelRank);

        static IEnumerator Return()
        {
            yield return Tap("Play"); yield return Shot("modes"); Check(Seen("Finish Home first"), "Away card asks to finish Home first");
            yield return Tap("Home", .5f); yield return Wait(() => CityUp, 60); if (!CityUp) { yield return Shot("nocity"); throw new Exception("the city did not open"); } yield return 6f; Check(CityUp && CityGameplay.HomeMode, "Home opens"); yield return Shot("city");
            Check(Wp15Ftue.Current && Wp15Ftue.Current.Free, "an unfinished Home shows the next goal: " + (Wp15Ftue.Current ? Wp15Ftue.Current.CurrentStep?.Goal : "none"));
            GameManager.instance.OnReturnToMainMenu(); yield return Wait(() => UnityEngine.Object.FindFirstObjectByType<Wp15MainMenuScreen>(), 60); yield return 3f;
            yield return Recruit("after a match"); yield return Shot("crew_after");
        }

        static IEnumerator Home()
        {
            yield return Tap("Play"); yield return Tap("Home", .5f); yield return Wait(() => CityUp, 60); if (!CityUp) { yield return Shot("nocity"); throw new Exception("the city did not open"); } yield return 6f;
            Check(Wp15Ftue.Current && Wp15Ftue.Current.CurrentStep?.Goal == "Defend the HQ", "last Home goal shown: " + (Wp15Ftue.Current ? Wp15Ftue.Current.CurrentStep?.Goal : "none")); yield return Shot("goal");
            CityGameplay.Instance.BeginDefence(); yield return 2f; yield return Shot("defence");
            yield return .1f; foreach (var e in UnityEngine.Object.FindObjectsByType<EnemyController>(FindObjectsSortMode.None).Where(e => e.IsAlive && e.defenceObjective != null)) e.TakeDamage(99999, (AgentController)null);
            yield return Wait(() => D.HomeDefenceCompleted, 15); Check(D.HomeDefenceCompleted, "HQ defended"); yield return Wait(() => Wp15LevelBanner.Showing, 15); yield return 2f; yield return Shot("complete");
            Check(Wp15LevelBanner.Showing, "Home complete banner"); Check(Seen("AWAY"), "the banner says Away is open"); yield return Tap("Btn_Continue", 2.5f);
            yield return Shot("after"); Check(CityUp && CityGameplay.HomeMode, "the player is still at Home"); Check(CampaignMissions.HomeCleared(D) && AwayTrips.Open(D) && AwayTrips.Level(D) == 1, "Away is open at its level 1");
        }

        /// <summary>Home first, back to the menu, trip 1 won, the card, NEXT TRIP, the page on trip 2, then Home again: every load must open the right ground.</summary>
        static IEnumerator Won()
        {
            yield return Tap("Play"); yield return Tap("Home", .5f); yield return Wait(() => CityUp, 60); yield return 3f; Check(NewCityHooligan.Area == CityAreaId.A1_MarketStreet, "Home opens the home streets: " + NewCityHooligan.Area);
            GameManager.instance.OnReturnToMainMenu(); yield return Wait(() => UnityEngine.Object.FindFirstObjectByType<Wp15MainMenuScreen>(), 60); yield return 3f;
            yield return Tap("Play"); yield return Tap("Away", 2f); yield return Tap("Start trip", 1f); yield return Wait(() => CityUp && NewCityHooligan.Ready, 60); yield return 3f;
            Check(NewCityHooligan.Area == CityAreaId.A4_RailwayStationYard, "a trip after Home opens the away ground: " + NewCityHooligan.Area);
            for (int i = 0; i < 4 && UnityEngine.Object.FindFirstObjectByType<Wp15StoryIntro>() is Wp15StoryIntro intro && intro; i++) { var nx = intro.GetComponentsInChildren<Wp15Button>().FirstOrDefault(x => x.name == "Btn_Next"); if (nx) yield return Tap(nx.name, 1.2f); else yield return 1f; }
            yield return Tap("Skip tutorial", 1.5f, 12f); D.ProgAway = 1;
            CampaignMissions.RecordTerritory(D, "QA CORNER"); CampaignMissions.RecordRival(D, "QA 1"); CampaignMissions.RecordRival(D, "QA 2"); CampaignMissions.RecordAction(D, "awaymatchday"); CampaignMissions.RecordAction(D, "extraction", "departed");
            CityGameplay.Instance.CheckCampaignCompletion(); yield return 1.5f; yield return Shot("card"); Check(Seen("Away level 1 complete"), "the card says Away level 1 complete"); Check(AwayTrips.Level(D) == 2, "Away is on level 2");
            yield return Tap("Next trip", 1f); yield return Wait(() => Wp15AwayScreen.IsUp, 60); yield return 2f; Check(Wp15AwayScreen.IsUp && Seen("North End"), "NEXT TRIP opens the trip page"); yield return Shot("next");
            yield return Tap("IconBtn_Back"); yield return Tap("Play"); yield return Shot("modes"); yield return Tap("Home", .5f); yield return Wait(() => CityUp && NewCityHooligan.Ready, 60); yield return 3f;
            Check(CityGameplay.HomeMode && NewCityHooligan.Area == CityAreaId.A1_MarketStreet, "Home after a trip opens the home streets: " + NewCityHooligan.Area); yield return Shot("home");
        }

        static IEnumerator Away()
        {
            yield return Tap("Play"); yield return Shot("modes"); yield return Tap("Away", 2f); Check(Wp15AwayScreen.IsUp, "Away card opens the trip page"); yield return Shot("trips");
            yield return Tap("Trip_3"); yield return Shot("locked"); yield return Tap("Trip_1"); yield return Tap("Start trip", 1f);
            yield return Wait(() => CityUp, 60); if (!CityUp) { yield return Shot("nocity"); throw new Exception("the city did not open"); } yield return 3f; Check(CityUp && !CityGameplay.HomeMode && NewCityHooligan.Area == CityAreaId.A4_RailwayStationYard, "trip 1 opens Riverside"); yield return Shot("arrived");
            for (int i = 0; i < 4 && UnityEngine.Object.FindFirstObjectByType<Wp15StoryIntro>() is Wp15StoryIntro intro && intro; i++) { var nx = intro.GetComponentsInChildren<Wp15Button>().FirstOrDefault(x => x.name == "Btn_Next" || x.name == "Btn_Continue"); if (nx) yield return Tap(nx.name, 1.2f); else yield return 1f; }
            yield return Wait(() => Wp15Ftue.Current && Wp15Ftue.Current.Coach && Wp15Ftue.Current.Coach.HasTarget, 12); yield return 1.5f; Check(Wp15Ftue.Locked, "the Away lesson starts on step 1 and is locked"); yield return Shot("step1");
            for (int s = 0; s < 2; s++)
            {
                var f = Wp15Ftue.Current; if (!f) break; int at = f.StepIndex; Say("step " + (at + 1) + " " + f.CurrentStep?.Goal); yield return Wait(() => !Wp15Ftue.Current || Wp15Ftue.Current.Coach.HasTarget, 10); yield return 1f;
                if (Wp15Ftue.Current != f) break; yield return Press(f.Coach.TargetScreenRect.center);
                yield return Wait(() => !f || f.StepIndex > at, 25); Check(!f || f.StepIndex > at, "step " + (at + 1) + " done by the shown tap"); yield return 2f; yield return Shot("step" + (s + 2));
            }
            Check(!Wp15Ftue.Locked && Wp15Ftue.Current, "then free play with a goal: " + (Wp15Ftue.Current ? Wp15Ftue.Current.CurrentStep?.Goal : "none"));
        }

        static void OnLog(string m, string trace, LogType type) { if ((type == LogType.Error || type == LogType.Exception) && errors.Count < 20) errors.Add(type + ": " + m.Split('\n')[0] + " @ " + (trace ?? "").Split('\n').FirstOrDefault(x => x.Contains("Assets/"))); }
        static void Finish(string error)
        {
            Application.logMessageReceived -= OnLog; Time.timeScale = 1f; InputSystem.settings.editorInputBehaviorInPlayMode = keep; Wp15Ftue.QaPrefix = null;
            GuidedCityTutorial.EditorExerciseTutorial = false; PlayerProgression.EditorRealGates = false; PlayerProgression.UnlockAll = true; SaveDataInLocal.EditorSaveOverride = null;
            File.WriteAllLines($"Artifacts/NewCity/journey-{Part}.txt", new[] { $"JOURNEY {Part}: {good} passed, {bad} failed, errors {errors.Count}, runner {error ?? "ok"}  {DateTime.Now:s}", "Editor Play mode, isolated save, real pointer presses." }.Concat(errors).Concat(log));
        }
    }
}
#endif
