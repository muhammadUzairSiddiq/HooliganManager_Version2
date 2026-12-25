using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Central scene-navigation manager.
/// GameData handles all save/load; GameManager handles screen flow.
/// </summary>
public class GameManager : MonoBehaviour
{
    private static readonly bool PlayablePoliceEnabled = false; // Milestone 3 feature gate.

    // ── Animation constants ───────────────────────────────────────────────
    public const float SLIDE_ANIMATION_MULTIPLIER  = 5;
    public const float BUTTON_ANIMATION_MULTIPLIER  = 10;

    // ── Scene constants ───────────────────────────────────────────────────
    public const string SCENE_MAIN_MENU      = "MainMenu";
    public const string SCENE_DASHBOARD      = "DashboardScene";
    public const string SCENE_GAME           = "Gameplay";
    public const string SCENE_BATTLE         = "Gameplay";

    // ── Singleton ─────────────────────────────────────────────────────────
    public static GameManager instance;

    void Awake()
    {
        if (instance != null) { Destroy(gameObject); return; }
        instance = this;
        DontDestroyOnLoad(gameObject);
        ForceLandscapeOrientation();
    }

    /// <summary>Lock the game to the requested left-landscape mobile orientation.</summary>
    public static void ForceLandscapeOrientation()
    {
        Screen.autorotateToLandscapeLeft = true;
        Screen.autorotateToLandscapeRight = false;
        Screen.autorotateToPortrait = false;
        Screen.autorotateToPortraitUpsideDown = false;
        Screen.orientation = ScreenOrientation.LandscapeLeft;
    }

    // ── Convenience accessors ─────────────────────────────────────────────
    public static PlayerData Data => GameData.instance?.PlayerData;
    public static void Save()     => GameData.instance?.SaveData();

    // ── Battle context (set before loading BattleScene) ───────────────────
    public static BattleManager.BattleMode PendingBattleMode;
    public static int    PendingEnemyCount;
    public static int    PendingEnemyStrength;
    public static int    PendingBattleReward;
    public static string PendingEnemyFirmName;

    // ── Rival-fight chained after a Police Raid ────────────────────────────
    // Set by PlanAwayTripController when heat is max.
    // BattleManager reads these after a PoliceRaid VICTORY to auto-chain.
    public static bool   PendingRivalAfterRaid     = false;
    public static int    PendingRivalCount         = 0;
    public static int    PendingRivalStrength      = 0;
    public static int    PendingRivalReward        = 0;
    public static string PendingRivalFirmName      = "";

    // ── Scene flow ────────────────────────────────────────────────────────

    public void OnContinue()
    {
        ContinueIntoGameplay();
    }

    /// <summary>
    /// Continue button — resume the last home, away, or police session.
    /// Does nothing when no campaign has been saved yet.
    /// </summary>
    public void ContinueIntoGameplay()
    {
        if (!HasSaveData()) return;
        if (!RequireLivingCrewOrPrompt()) return;

        var d = Data;
        string mode = d?.LastSessionMode;
        if (string.IsNullOrEmpty(mode))
        {
            if (string.Equals(d?.PlayerFaction, "Police", System.StringComparison.OrdinalIgnoreCase)) mode = "Police";
            else if (d != null && d.BattleSessionActive && !d.BattleStartHomeMode) mode = "Away";
            else if (d != null && d.BattleSessionActive && d.BattleStartHomeMode) mode = "Home";
            else mode = CampaignMissions.HomeCleared(d) ? "AwayPlan" : "Home";   // 24 Dec: home list not cleared -> Home, never the locked Away popup
        }

        switch (mode)
        {
            case "Home":
                ReloadHomeTerritory("CONTINUE", "Back on your streets.");
                break;
            case "Away":
                ResumeAwayCity();
                break;
            case "Police":
                StartNewPoliceGame();
                break;
            default:
                TryOpenAwayTrip(null);
                break;
        }
    }

    /// <summary>Away trips stay locked until every home-territory mission is finished.</summary>
    public void TryOpenAwayTrip(ClubRegistry registry)
    {
        if (HasSaveData() && !RequireLivingCrewOrPrompt()) return;
        if (!CampaignMissions.HomeCleared(Data))
        {
            var progress = CampaignMissions.Progress(Data, 1);
            string detail = Data == null
                ? "Start on your own streets and clear the home list."
                : $"Home territory is {progress.complete}/{progress.total}. Finish that list before the firm travels.";
            // 24 Dec: WP15 confirm instead of the old GamePopup (developer report)
            HooliganManager.UIKit.Wp15.Wp15Popups.Confirm("Home first", "Away is locked", detail, "lock", Currency.Cash, 0, "Play home",
                () => EnterHomeTerritoryOrStartNew(registry));
            return;
        }
        OpenAwayPlanner();
    }

    /// <summary>Explicit Away mode entry shares the earned Home unlock with every launch path.</summary>
    public bool EnterAwayMode()
    {
        if(!CampaignMissions.HomeCleared(Data)){TryOpenAwayTrip(null);return false;}
        if(!RequireLivingCrewOrPrompt())return false;
        if(Data.LastSessionMode=="Away"&&Data.BattleSessionActive)ResumeAwayCity();
        else OpenAwayPlanner();
        return true;
    }
    /// <summary>Away mode opens its traveller/destination preparation.</summary>
    public void OpenAwayPlanner()
    {
        if (!CampaignMissions.HomeCleared(Data))
        {
            TryOpenAwayTrip(null);
            return;
        }
        HooliganManager.UIKit.Wp15.Wp15AwayScreen.Open();   // 25 Dec: the new page, over the menu or over the city
    }

    /// <summary>
    /// New Game — auto-select the first club and start on the home streets.
    /// Away trips stay locked until that home list is finished.
    /// </summary>
    public void StartNewGameWithDefaultClub(ClubRegistry registry)
    {
        CreateDefaultCampaign(registry);
        var d = GameData.instance?.PlayerData;
        if (d != null && string.IsNullOrEmpty(d.LastSelectedDestination)) d.LastSelectedDestination = "East Docks";
        GameData.instance?.SaveData();
        CityGameplay.HomeMode = true;
        ReloadHomeTerritory("ENTERING HOME TERRITORY", "Your firm starts here. Take the streets.");
    }

    /// <summary>
    /// Home Territory button — always available. With a saved campaign it continues;
    /// without one it silently creates the default-club campaign and drops the player
    /// straight into their home district.
    /// </summary>
    public void EnterHomeTerritoryOrStartNew(ClubRegistry registry)
    {
        if (HasSaveData())
        {
            if (!RequireLivingCrewOrPrompt()) return;
            ReloadHomeTerritory("ENTERING HOME TERRITORY", "Your firm starts here. Take the streets.");
            return;
        }
        CreateDefaultCampaign(registry);
        var d = GameData.instance?.PlayerData;
        if (d != null && string.IsNullOrEmpty(d.LastSelectedDestination)) d.LastSelectedDestination = "East Docks";
        GameData.instance?.SaveData();
        CityGameplay.HomeMode = true;
        ReloadHomeTerritory("ENTERING HOME TERRITORY", "Your firm starts here. Take the streets.");
    }

    /// <summary>Creates and saves a fresh campaign using the first registered club.</summary>
    void CreateDefaultCampaign(ClubRegistry registry)
    {
        if (registry == null)
            registry = Resources.Load<ClubRegistry>("ClubRegistry");

        ClubRegistry.ClubEntry c = null;
        if (registry != null && registry.clubs != null && registry.clubs.Count > 0)
            c = registry.clubs[0];

        if (c == null)
        {
            // Hard fallback so New Game never dead-ends.
            GameData.instance.StartNewGame(
                "North City FC", "NCFC", "#D71920", "#FFFFFF",
                "North City Crew", "East Town FC",
                1, 40, 10, 0, 5, 5000);
        }
        else
        {
            GameData.instance.StartNewGame(
                c.clubName, c.clubShortName,
                c.primaryColor, c.secondaryColor,
                c.firmName, c.rivalClubName,
                c.fans, c.strength, c.reputation, c.policeHeat, c.ranking, c.money);
        }

        var d = GameData.instance.PlayerData;
        if (d != null) { d.CurrentLevel = 1; d.PoliceHeat = RecoveryProgression.StarterHeat; d.LastSessionMode = "Home"; CampaignMissions.Ensure(d); }
        GameData.instance.SaveData();
    }

    /// <summary>Milestone 3 hook. Current production build starts the firm campaign only.</summary>
    public void StartNewPoliceGame()=>PoliceCityMode.Launch();
    public static bool IsPolicePlayer=>PoliceCityMode.Active;

    public void OnClubConfirmed(string clubName, string clubShortName,
                                string primaryColor, string secondaryColor,
                                string firmName, string rivalClubName,
                                int fans, int strength, int reputation,
                                int policeHeat, int ranking, int money)
    {
        GameData.instance.StartNewGame(
            clubName, clubShortName, primaryColor, secondaryColor,
            firmName, rivalClubName,
            fans, strength, reputation, policeHeat, ranking, money);

        var d = GameData.instance.PlayerData;
        if (d != null) { d.CurrentLevel = 1; d.PoliceHeat = RecoveryProgression.StarterHeat; d.LastSessionMode = "Home"; CampaignMissions.Ensure(d); }
        GameData.instance.SaveData();

        ReloadHomeTerritory("YOUR HOME TERRITORY", "Learn direct crew control and build your firm.");
    }

    public void OnEndMatchDay() => GameData.instance.EndMatchDay();

    /// <summary>Main menu with one of its pages open: "crew", "recovery", "away", "rankings", "play".</summary>
    public void ReturnToMenuPage(string page) { HooliganManager.UIKit.Wp15.Wp15Bootstrap.PendingPage = page; OnReturnToMainMenu(); }
    public void OnReturnToMainMenu()
    {
        if(PoliceCityMode.Active){PoliceCityMode.ExitToMenu();return;}
        BattleManager.instance?.PersistBattleProgress();
        LoadScene(SCENE_MAIN_MENU);
    }

    // ── Battle entry points ───────────────────────────────────────────────

    /// <summary>
    /// Launch a Rival Fight battle.
    /// Called by PlanAwayTripController after StartTrip.
    /// </summary>
    public void StartRivalFight(int enemyCount, int enemyStrength, int reward, string enemyFirmName = "")
    {
        CityGameplay.HomeMode = false;
        if (Data != null)
        {
            Data.LastSessionMode = "Away";
            Data.ActiveAwayAgentIds = new System.Collections.Generic.List<string>(Data.SelectedAwayAgentIds??new System.Collections.Generic.List<string>());
            Data.AwayExtractionSeconds=0;
        }
        // New away session — refresh mode context so Try Again never reuses a stale HQ snapshot.
        GameData.instance?.RefreshBattleSessionContext(homeMode: false);

        PendingBattleMode     = BattleManager.BattleMode.RivalFight;
        PendingEnemyCount     = enemyCount;
        PendingEnemyStrength  = enemyStrength;
        PendingBattleReward   = reward;
        PendingEnemyFirmName  = enemyFirmName;

        string dest = Data?.LastSelectedDestination;
        string title = string.IsNullOrEmpty(dest) ? "AWAY TRIP" : "HEADING TO " + dest.ToUpper();
        string sub = string.IsNullOrEmpty(enemyFirmName) ? null : "Rival firm: " + enemyFirmName;
        LoadScene(SCENE_BATTLE, title, sub);
    }

    /// <summary>
    /// Triggered when PoliceHeat is at max (10) and the player tries to start an
    /// Away Trip.  Loads Gameplay just like a normal rival fight.
    /// BattleManager.Start() detects PendingBattleMode == PoliceRaid and activates
    /// PoliceRaidGameplayController instead of running the normal 3D battle.
    /// </summary>
    public void StartPoliceRaid()
    {
        CityGameplay.HomeMode=false;
        if (Data != null) Data.LastSessionMode = "Away";
        GameData.instance?.RefreshBattleSessionContext(homeMode: false);
        // Derive officer params from registry (falls back to hardcoded if manager missing)
        int heat = GameData.instance?.PlayerData?.PoliceHeat ?? 10;
        (int policeCount, int policeStrength) = PoliceManager.instance != null
            ? PoliceManager.instance.GetPoliceParams(heat)
            : (10, 28); // safe fallback

        // Stash battle context — BattleManager reads these after scene loads
        PendingBattleMode    = BattleManager.BattleMode.PoliceRaid;
        PendingEnemyCount    = policeCount;
        PendingEnemyStrength = policeStrength;
        PendingBattleReward  = 0;
        PendingEnemyFirmName = "POLICE";

        // Load Gameplay — BattleManager.Start() will detect PoliceRaid mode
        // and activate PoliceRaidGameplayController instead of spawning agents.
        LoadScene(SCENE_BATTLE, "POLICE RAID", "The filth are onto your firm.");
    }

    /// <summary>
    /// Called by PoliceRaidGameplayController after a Police Raid VICTORY.
    /// Launches the originally planned rival fight which was deferred by the raid.
    /// </summary>
    public void ChainRivalFightAfterRaid()
    {
        if (!PendingRivalAfterRaid)
        {
            Debug.LogWarning("[GameManager] ChainRivalFightAfterRaid called but PendingRivalAfterRaid is false.");
            ReturnToDashboard();
            return;
        }

        // Clear the flag so it doesn't fire again on subsequent battles
        PendingRivalAfterRaid = false;

        StartRivalFight(PendingRivalCount, PendingRivalStrength, PendingRivalReward, PendingRivalFirmName);
    }

    /// <summary>Return to main dashboard after a battle.</summary>
    public void ReturnToDashboard() => EnterHomeTerritory();

    public void EnterHomeTerritory()
    {
        BattleManager.instance?.PersistBattleProgress();
        if (!RequireLivingCrewOrPrompt()) return;
        ReloadHomeTerritory("RETURNING TO HQ", "Dust yourself off at headquarters.");
    }

    /// <summary>
    /// Reload the session the player just died in. Pass the live HomeMode at defeat —
    /// do not trust a stale BattleStartHomeMode from an earlier HQ visit.
    /// City ops / micro-management ledger is left intact on the save.
    /// </summary>
    public void RetryLastBattleSession(bool wasHome)
    {
        var d = Data;
        if (d != null)
        {
            d.BattleStartHomeMode = wasHome;
            if (d.BattleStartLevel <= 0) d.BattleStartLevel = Mathf.Clamp(d.CurrentLevel, 1, 5);
            GameData.instance?.SaveData();
        }

        if (wasHome)
        {
            ReloadHomeTerritory("REVIVE", "Restoring the last checkpoint at headquarters…");
            return;
        }

        CityGameplay.HomeMode = false;
        PendingBattleMode = BattleManager.BattleMode.RivalFight;
        if (PendingEnemyCount <= 0) PendingEnemyCount = 6;
        if (PendingEnemyStrength <= 0) PendingEnemyStrength = 30;
        string dest = d?.LastSelectedDestination;
        string sub = string.IsNullOrEmpty(PendingEnemyFirmName)
            ? (string.IsNullOrEmpty(dest) ? "Loading your last save…" : dest.ToUpperInvariant())
            : PendingEnemyFirmName;
        LoadScene(SCENE_BATTLE, "TRY AGAIN", sub);
    }

    public void OpenRecoveryHeadquarters()
    {
        GameData.instance?.SaveData();
        if (GamePopup.Instance != null && IsInInteractiveMenuScene())
        {
            PromptNoLivingCrew();
            return;
        }
        HooliganManager.UIKit.Wp15.Wp15Bootstrap.PendingPage = "recovery";
        LoadScene(SCENE_MAIN_MENU, "NO CREW", "Get your lads back on their feet.");
    }

    void ResumeAwayCity()
    {
        if (!RequireLivingCrewOrPrompt()) return;
        var d = Data;
        // Legacy saves can adopt their saved selection once. A current trip
        // resumes its travellers; Home reserves are never silently substituted.
        if(d.ActiveAwayAgentIds==null)
        {
            GameData.instance?.SyncAwaySelectionWithRoster();
            d.ActiveAwayAgentIds=new System.Collections.Generic.List<string>(d.SelectedAwayAgentIds);
        }
        if(CampaignMissions.LivingTravellers(d)==0)
        {
            ReloadHomeTerritory("RETURNING TO HQ","The travelling crew was lost. Home reserves can rebuild the operation.");return;
        }
        CityGameplay.HomeMode = false;
        if (d != null) d.LastSessionMode = "Away";
        PendingBattleMode = BattleManager.BattleMode.RivalFight;
        if (PendingEnemyCount <= 0) PendingEnemyCount = 6;
        if (PendingEnemyStrength <= 0) PendingEnemyStrength = 30;
        string dest = string.IsNullOrEmpty(d?.LastSelectedDestination) ? "East Docks" : d.LastSelectedDestination;
        if (d != null) d.LastSelectedDestination = dest;
        GameData.instance?.SaveData();
        string sub = string.IsNullOrEmpty(PendingEnemyFirmName) ? dest.ToUpperInvariant() : PendingEnemyFirmName;
        LoadScene(SCENE_BATTLE, "CONTINUE", sub);
    }

    static void RememberSession(string mode)
    {
        if (Data == null || Data.LastSessionMode == mode) return;
        Data.LastSessionMode = mode;
        GameData.instance?.SaveData();
    }

    void ReloadHomeTerritory(string title, string subtitle)
    {
        CityGameplay.HomeMode = true;
        if (Data != null) Data.LastSessionMode = "Home";
        GameData.instance?.RefreshBattleSessionContext(homeMode: true);
        PendingBattleMode = BattleManager.BattleMode.RivalFight;
        PendingEnemyCount = 6;
        PendingEnemyStrength = 20;
        PendingBattleReward = 0;
        PendingEnemyFirmName = "Rival Visitors";
        LoadScene(SCENE_GAME, title, subtitle);
    }

    // ── Utility ───────────────────────────────────────────────────────────
    /// <summary>One line under CONTINUE: where the last session left off.</summary>
    public static string LastSaveCaption()
    {
        if (!HasSaveData()) return "NO CAMPAIGN SAVED";
        var d = Data;
        string where = d.LastSessionMode switch
        {
            "Home" => "HOME TERRITORY",
            "Away" => string.IsNullOrEmpty(d.LastSelectedDestination) ? "AWAY CITY" : d.LastSelectedDestination.ToUpperInvariant(),
            "AwayPlan" => "AWAY TRIP PLANNER",
            "Police" => "POLICE COMMAND",
            _ => "SAVED CAMPAIGN"
        };
        string firm = string.IsNullOrEmpty(d.FirmName) ? "YOUR FIRM" : d.FirmName.ToUpperInvariant();
        return where + "    ·    MATCHDAY " + d.MatchDay.ToString("00") + "    ·    " + firm;
    }

    public static bool HasSaveData()
    {
        return SaveDataInLocal.HasSavedCampaign()
               && GameData.instance != null
               && GameData.instance.PlayerData != null
               && GameData.instance.PlayerData.MatchDay > 0;
    }

    public static bool HasLivingCrew(PlayerData data)
    {
        if (data?.RecruitedAgents == null) return false;
        foreach (var agent in data.RecruitedAgents)
            if (agent != null && agent.IsAlive) return true;
        return false;
    }

    public static int LivingCrewCount(PlayerData data)
    {
        if (data?.RecruitedAgents == null) return 0;
        int count = 0;
        foreach (var agent in data.RecruitedAgents)
            if (agent != null && agent.IsAlive) count++;
        return count;
    }

    /// <summary>
    /// Blocks Continue / Home / Away resume when nobody is alive.
    /// Shows a popup with RECRUIT → same headquarters recruitment plans.
    /// </summary>
    public bool RequireLivingCrewOrPrompt()
    {
        if (HasLivingCrew(Data)) return true;
        PromptNoLivingCrew();
        return false;
    }

    public void PromptNoLivingCrew()
    {
        GamePopup.Instance.Show(
            "NO CREW",
            "The crew was lost. Rebuild three members at HQ without an advert. Cash falls by up to £500 and morale by 10; your campaign and businesses remain saved.",
            new GamePopup.Option("REBUILD AT HQ",LandscapeUI.Green,RebuildAtHeadquarters),
            new GamePopup.Option("RECRUIT", LandscapeUI.Green, OpenRecruitmentPlans),
            new GamePopup.Option("BACK", LandscapeUI.PanelColor, null));
    }

    public void RebuildAtHeadquarters()
    {
        var d=Data;
        if(d==null||HasLivingCrew(d))return;
        d.RecruitedAgents??=new System.Collections.Generic.List<AgentData>();
        int count=0;
        foreach(var member in d.RecruitedAgents)
        {
            if(member==null)continue;
            member.FullHeal();if(++count>=RecoveryProgression.StarterCrew)break;
        }
        while(count<RecoveryProgression.StarterCrew)
        {d.RecruitedAgents.Add(new AgentData("HQ Reserve "+(++count),count%4));}
        d.Money=Mathf.Max(0,d.Money-500);d.FanMorale=Mathf.Max(25,d.FanMorale-10);
        d.PoliceHeat=Mathf.Min(d.PoliceHeat,3);
        GameData.instance.ClearBattleSessionSnapshot();
        d.DeploymentSelectionCustomized=false;d.ActiveAwayAgentIds=null;
        GameData.instance.SyncFanCountWithAgents();GameData.instance.SaveData();
        ReloadHomeTerritory("REBUILDING AT HQ","Three members are ready. Recover your income and regroup.");
    }

    /// <summary>Opens the same GROW YOUR FOLLOWING / recruitment package options.</summary>
    public void OpenRecruitmentPlans()
    {
        var shell = FindFirstObjectByType<LandscapeFrontEnd>();
        if (shell != null && !shell.mainMenu && shell.recruitment != null)
        {
            shell.Navigate("recruitment");
            return;
        }

        // Main menu / gameplay: jump to HQ recruitment page (same four plans).
        if (IsInInteractiveMenuScene() || BattleManager.instance) { HooliganManager.UIKit.Wp15.Wp15CrewScreen.OpenTab(0); return; }
        HooliganManager.UIKit.Wp15.Wp15Bootstrap.PendingPage = "crew";
        LoadScene(SCENE_MAIN_MENU, "RECRUIT CREW", "Rebuild the firm.");
    }

    static bool IsInInteractiveMenuScene()
    {
        string scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;
        return scene == SCENE_MAIN_MENU || scene == SCENE_DASHBOARD;
    }

    /// <summary>All scene changes route through the faded loading transition.</summary>
    public static void LoadScene(string sceneName) => LoadScene(sceneName, null, null);

    /// <summary>Scene change with a themed loading title/subtitle.</summary>
    public static void LoadScene(string sceneName, string title, string subtitle)
    {
        if (sceneName == SCENE_DASHBOARD)
        {   // 25 Dec developer: the old town / away / rankings screens are gone. Whoever still asks for them lands on the matching new page.
            var page = "crew";
            if (PlayerPrefs.GetInt("OpenAwayPlannerOnLoad", 0) == 1) page = "away"; else if (PlayerPrefs.GetInt("OpenRankingsOnLoad", 0) == 1) page = "rankings";
            foreach (var key in new[] { "OpenAwayPlannerOnLoad", "OpenRankingsOnLoad", "OpenRecruitmentOnLoad" }) PlayerPrefs.DeleteKey(key);
            HooliganManager.UIKit.Wp15.Wp15Bootstrap.PendingPage = page; sceneName = SCENE_MAIN_MENU;
        }
        if (sceneName == SCENE_BATTLE && !PoliceCityMode.Active) NewCityHooligan.Retarget(SceneManager.GetActiveScene().name != SCENE_BATTLE);
        if (SceneTransitionManager.Instance != null)
            SceneTransitionManager.Instance.Transition(sceneName, title, subtitle);
        else
        {
            Time.timeScale = 1f;
            ModalPresentation.ResetForSceneChange();
            GameplayOutcomePresentation.ResetForSceneChange();
            GamePopup.ResetForSceneChange();
            SceneManager.LoadScene(HooliganManager.NewCity.NewCityHooliganEntry.Resolve(sceneName));
        }
    }

    void Update() { }
}
