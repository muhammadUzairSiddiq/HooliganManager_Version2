using UnityEngine;
using UnityEngine.UI;
using TMPro;
using HooliganManager.Frontend;
using HooliganManager.NewCity;

/// <summary>
/// Main Menu — Continue jumps straight into gameplay; New Game starts with the
/// default club and enters home gameplay (team change lives on the dashboard).
/// </summary>
public class MainMenuController : MonoBehaviour
{
    [Header("Buttons")]
    public ButtonUI newGameBtn;
    public ButtonUI continueBtn;
    public ButtonUI settingsBtn;
    public ButtonUI exitBtn;

    [Header("Version Label (optional)")]
    public TextMeshProUGUI versionLabel;

    [Header("Other Panel")]
    [Tooltip("Legacy club selection panel — no longer opened from New Game.")]
    public RectTransform SelectClubPanel;

    [Header("Front-end flow (optional; built by FrontendSceneBuilder, else the legacy mode list is used)")]
    public GameObject modeSelectPanel;      // Hooligan / Police
    public GameObject choicePanel;          // New / Continue for the chosen mode
    public Button hooliganModeBtn, policeModeBtn, modeBackBtn, choiceNewBtn, choiceContinueBtn, choiceBackBtn, shopBtn,
        topSettingsBtn, removeAdsBtn;           // WP14 step 4: top-bar Settings (opens SettingsPopup) and REMOVE ADS (IAP)
    public TextMeshProUGUI choiceHeading, choiceNote, accountLabel;

    [Header("Club Data")]
    public ClubRegistry clubRegistry;

    void Awake()
    {
        // Explicit MainMenu hook: first-install wipe (also runs via BeforeSceneLoad).
    }

    void Start()
    {
        if (versionLabel != null)
            versionLabel.text = "v"+Application.version+" · RTS RECOVERY";

        ApplyContinueState();

        SetButtonLabel(newGameBtn ? newGameBtn.gameObject : null, "PLAY · CHOOSE MODE");
        var headquarters = GameObject.Find("LoadGame");
        if (headquarters) headquarters.SetActive(false);

        // Hide the old in-menu club selection — team change is on the dashboard now.
        if (SelectClubPanel != null)
            SelectClubPanel.gameObject.SetActive(false);

        WireFrontendFlow();
        newGameBtn?.AfterClickAnimation.AddListener(OnNewGame);
        continueBtn?.AfterClickAnimation.AddListener(OnContinue);
        settingsBtn?.AfterClickAnimation.AddListener(OnSettings);
        exitBtn?.AfterClickAnimation.AddListener(OnExit);
        shopBtn?.onClick.AddListener(() => HooliganManager.UIKit.UiScreenTransition.Load("Shop"));
    }

    void OnEnable() => ApplyContinueState();

    /// <summary>CONTINUE stays visible and only accepts a tap once a campaign exists.</summary>
    void ApplyContinueState()
    {
        if (continueBtn != null)
        {
            continueBtn.gameObject.SetActive(true);
            continueBtn.interactable = GameManager.HasSaveData();
        }
        SetButtonLabel(continueBtn ? continueBtn.gameObject : null, "CONTINUE");
        var note = transform.Find("ContinueSaveNote")?.GetComponent<TextMeshProUGUI>();
        if (note) note.text = "LAST SAVE    " + GameManager.LastSaveCaption();
    }

    void OnNewGame()
    {
        if (modeSelectPanel) { ShowPanel(modeSelectPanel); return; }          // front-end flow: Hooligan / Police
        if (!SimpleShellLayout.ShowModes()) ConfirmNewFirm();
    }

    public void ConfirmNewFirm()
    {
        if (GameManager.HasSaveData())
        {
            GamePopup.Instance.Show(
                "START NEW GAME?",
                "This will overwrite your saved campaign, including cash, members, recovered injuries, territory and police heat.",
                new GamePopup.Option("KEEP CURRENT SAVE", new Color(.15f, .18f, .22f), null),
                new GamePopup.Option("START NEW GAME", new Color(.70f, .08f, .08f), StartNewGameNow));
            return;
        }

        StartNewGameNow();
    }

    void StartNewGameNow()
    {
        NewCityHooliganEntry.Request();   // new city Hooligan mode on A1 (an Away trip would resume on A4)
        GameManager.instance?.StartNewGameWithDefaultClub(clubRegistry);
    }


    // ── Front-end flow: Login → Main Menu → Mode select → New / Continue → game ─────────────────────
    enum Mode { Hooligan, Police }
    Mode pendingMode;

    void WireFrontendFlow()
    {
        if (accountLabel) { accountLabel.text = PlayFabAuthService.Caption; PlayFabAuthService.Changed += OnAuthChanged; }
        topSettingsBtn?.onClick.AddListener(() => HooliganManager.UIKit.SettingsPopup.Open());
        if (removeAdsBtn)
        {
            var ads = IapService.Instance; IapProduct pack = null;
            if (ads != null) foreach (var p in ads.Catalog.products) if (p != null && p.removeAds) { pack = p; break; }
            if (pack != null && ads.Owned(pack)) removeAdsBtn.gameObject.SetActive(false);        // already owned
            else removeAdsBtn.onClick.AddListener(() => { if (pack != null && ads.CanBuy(pack)) ads.Buy(pack.id); else if (Application.CanStreamedLevelBeLoaded("Shop")) HooliganManager.UIKit.UiScreenTransition.Load("Shop"); });
        }
        if (!modeSelectPanel) return;
        modeSelectPanel.SetActive(false);
        if (choicePanel) choicePanel.SetActive(false);
        hooliganModeBtn?.onClick.AddListener(() => PickMode(Mode.Hooligan));
        policeModeBtn?.onClick.AddListener(() => PickMode(Mode.Police));
        modeBackBtn?.onClick.AddListener(() => modeSelectPanel.SetActive(false));
        choiceNewBtn?.onClick.AddListener(ChoiceNew);
        choiceContinueBtn?.onClick.AddListener(ChoiceContinue);
        choiceBackBtn?.onClick.AddListener(() => ShowPanel(modeSelectPanel));
    }

    void OnDestroy() { if (accountLabel) PlayFabAuthService.Changed -= OnAuthChanged; }
    void OnAuthChanged(AuthState s) { if (accountLabel) accountLabel.text = PlayFabAuthService.Caption; }

    void ShowPanel(GameObject panel)
    {
        if (modeSelectPanel) modeSelectPanel.SetActive(panel == modeSelectPanel);
        if (choicePanel) choicePanel.SetActive(panel == choicePanel);
        panel.transform.SetAsLastSibling();
    }

    // WP14 step 1: Police New/Continue go to the NEW city (Police.PoliceMode on NewCity_Persistent, save police-nc.json), never the old PoliceCityMode.
    static bool PoliceSaveExists => System.IO.File.Exists(HooliganManager.NewCity.Police.PoliceSave.FilePath);
    static void LaunchNewCityPolice(bool fresh)
    {
        if (fresh)
        {   // New career: replace the save at once, so Continue is valid from the first minute
            try { System.IO.File.Delete(HooliganManager.NewCity.Police.PoliceSave.FilePath); } catch { }
            HooliganManager.NewCity.Police.PoliceSave.Save(HooliganManager.NewCity.Police.PoliceSave.Load());
        }
        HooliganManager.NewCity.Police.PoliceMode.Begin(HooliganManager.NewCity.Police.PoliceCampaign.StartArea());
    }
    // WP15 front-end entry points (Wp15Bootstrap)
    public bool Wp15SaveExists(bool police) => SaveExists(police ? Mode.Police : Mode.Hooligan);
    public void Wp15Launch(bool police, bool fresh)
    {
        if (police) { LaunchNewCityPolice(fresh); return; }
        if (fresh) { StartNewGameNow(); return; }
        NewCityHooliganEntry.Request();
        var gm = GameManager.instance; if (!gm) return;
        // 24 Dec: Continue honours the picked mode (Home from Mode Select / Crew free slot), not the last-session guess
        string want = HooliganManager.UIKit.Wp15.Wp15LoadingScreen.NextMode;
        if (want == "home") gm.EnterHomeTerritoryOrStartNew(null);
        else if (want == "away") gm.EnterAwayMode();
        else gm.ContinueIntoGameplay();
    }
    bool SaveExists(Mode mode) => mode == Mode.Police ? PoliceSaveExists : GameManager.HasSaveData();

    void PickMode(Mode mode)
    {
        pendingMode = mode;
        if (!choicePanel) { if (mode == Mode.Police) ChoiceContinueOrNew(); else ConfirmNewFirmHooligan(); return; }
        if (choiceHeading) choiceHeading.text = mode == Mode.Police ? "POLICE MODE" : "HOOLIGAN MODE";
        bool has = SaveExists(mode);
        if (choiceContinueBtn) choiceContinueBtn.interactable = has;      // Continue only when a save exists
        if (choiceNote) choiceNote.text = has
            ? (mode == Mode.Police ? "Resume your shift, officers and station." : "LAST SAVE    " + GameManager.LastSaveCaption())
            : "No saved " + (mode == Mode.Police ? "career" : "campaign") + " yet. Start a new one.";
        ShowPanel(choicePanel);
    }

    void ChoiceContinueOrNew() => LaunchNewCityPolice(!SaveExists(Mode.Police));
    void ConfirmNewFirmHooligan() => ConfirmNewFirm();

    void ChoiceNew()
    {
        if (pendingMode == Mode.Police)
        {
            if (!PoliceSaveExists) { LaunchNewCityPolice(true); return; }
            GamePopup.Instance.Show("START NEW CAREER?", "This replaces your saved police career. Your firm save is not touched.",
                new GamePopup.Option("KEEP CURRENT CAREER", new Color(.15f, .18f, .22f), null),
                new GamePopup.Option("START NEW CAREER", new Color(.70f, .08f, .08f), () => LaunchNewCityPolice(true)));
            return;
        }
        ConfirmNewFirm();   // existing overwrite confirmation; StartNewGameNow enters Home (A1 in the new city)
    }

    void ChoiceContinue()
    {
        if (!SaveExists(pendingMode)) return;
        if (pendingMode == Mode.Police) { LaunchNewCityPolice(false); return; }
        NewCityHooliganEntry.Request();
        GameManager.instance?.ContinueIntoGameplay();
    }
    void OnContinue()
    {
        if (!GameManager.HasSaveData()) return;
        NewCityHooliganEntry.Request();
        GameManager.instance?.ContinueIntoGameplay();
    }

    void OnSettings() { if (!HooliganManager.UIKit.SettingsPopup.Open()) FindFirstObjectByType<LandscapeFrontEnd>()?.Navigate("settings"); }   // WP14: settings popup prefab, old screen as fallback

    void OnExit()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    static void SetButtonLabel(GameObject root, string label)
    {
        if (!root) return;
        var text = root.GetComponentInChildren<TextMeshProUGUI>(true);
        if (text) text.text = label;
    }
}
