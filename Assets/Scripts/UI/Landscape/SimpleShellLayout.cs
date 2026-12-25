using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// Runtime title, mode select, and away-only dashboard.
/// The saved scenes still contain the older town shell; this replaces what the player sees.
/// </summary>
public static class SimpleShellLayout
{
    static GameObject modePanel;
    static Button awayMode;
    static TextMeshProUGUI awayRequirement;
    static bool openWhenReady;

    public static void ReturnToModes()
    {openWhenReady=true;HooliganManager.UIKit.Wp15.Wp15Bootstrap.PendingPage="play";GameManager.instance?.OnReturnToMainMenu();}
    public static void RefreshModes()
    {
        if(!modePanel||!awayMode)return;
        bool unlocked=CampaignMissions.HomeCleared(GameManager.Data);
        awayMode.interactable=unlocked;
        awayMode.GetComponentInChildren<TextMeshProUGUI>().text=unlocked?"AWAY · RIVAL DISTRICTS":"AWAY · LOCKED";
        var progress=CampaignMissions.Progress(GameManager.Data,1);
        if(awayRequirement)awayRequirement.text=unlocked?"Choose travellers and Home reserves.":!GameManager.HasSaveData()?"Start in Home Territory to unlock Away.":$"Defend headquarters to unlock · {progress.complete}/{progress.total} goals";
    }

    public static void Apply(LandscapeFrontEnd shell)
    {
        if (!shell) return;
        if (shell.mainMenu) BuildTitle(shell);
        else BuildAway(shell);
    }

    /// <summary>Opens the mode list over the existing menu. Returns false if that list is not ready.</summary>
    public static bool ShowModes()
    {
        if (!modePanel) return false;
        RefreshModes();
        modePanel.SetActive(true);
        var role=modePanel.transform.Find("RoleChoices");if(role)role.gameObject.SetActive(true);
        var firm=modePanel.transform.Find("HooliganChoices");if(firm)firm.gameObject.SetActive(false);
        var policeRole=modePanel.transform.Find("PoliceChoices");if(policeRole)policeRole.gameObject.SetActive(false);
        modePanel.transform.SetAsLastSibling();
        return true;
    }

    static void BuildTitle(LandscapeFrontEnd shell)
    {
        var texture=Resources.Load<Texture2D>("M2Presentation/MainMenuBackground");
        var rootCanvas = shell.GetComponentInParent<Canvas>(); bool fullBleed = rootCanvas && rootCanvas.rootCanvas.transform.Find("MenuBackdrop");   // WP14: one full-bleed backdrop on the canvas replaces the framed artwork
        if(fullBleed){var framed=shell.transform.Find("ReferenceMenuArtwork");if(framed)framed.gameObject.SetActive(false);}
        if(texture&&!fullBleed&&!shell.transform.Find("ReferenceMenuArtwork"))
        {
            var art=LandscapeUI.Rect("ReferenceMenuArtwork",shell.transform,0,0,1600,900);
            LandscapeUI.Stretch(art);art.SetAsFirstSibling();
            var image=art.gameObject.AddComponent<RawImage>();image.texture=texture;image.raycastTarget=false;
        }
        var overlay = shell.transform.Find("SimpleTitle");
        if (overlay) overlay.gameObject.SetActive(false);
        foreach (var name in new[] { "Accent", "TitleArtwork", "Tagline", "NewGame", "Settings", "Credits", "Exit", "Version", "CityCaption", "CityCaptionBody" })
        {
            var child = shell.transform.Find(name);
            if (child) child.gameObject.SetActive(true);
        }
        var away = shell.transform.Find("LoadGame");
        if (away) away.gameObject.SetActive(false);
        var playLabel = shell.transform.Find("NewGame")?.GetComponentInChildren<TMPro.TextMeshProUGUI>(true);
        if (playLabel) playLabel.text = "PLAY · CHOOSE MODE";
        PrepareContinue(shell.transform);
        AlignMenuColumn(shell.transform);

        if (shell.transform.Find("ModeSelect")) return;
        var modes = LandscapeUI.Rect("ModeSelect", shell.transform, 0, 0, 1600, 900);
        modePanel = modes.gameObject;
        modePanel.SetActive(false);
        var dim = LandscapeUI.Image("Dim", modes, 0, 0, 1600, 900, null, new Color(0.02f, 0.04f, 0.06f, 0.92f));
        dim.raycastTarget = true;
        LandscapeUI.Text("ModeTitle", modes, "CHOOSE YOUR MODE", 200, 154, 1200, 60, 36, LandscapeUI.White, true, TextAlignmentOptions.Center);
        var homeBtn = LandscapeUI.Button("HomeTerritory", modes, "HOME · BUILD YOUR TERRITORY", 500, 260, 600, 78, "red");
        LandscapeUI.Text("HomeModeHint",modes,"Build and defend your permanent base.",500,344,600,30,19,LandscapeUI.Muted,false,TextAlignmentOptions.Center);
        awayMode = LandscapeUI.Button("AwayTrip", modes, "AWAY · LOCKED", 500, 394, 600, 78);
        awayRequirement=LandscapeUI.Text("AwayModeRequirement",modes,"",410,478,780,32,19,LandscapeUI.Muted,false,TextAlignmentOptions.Center);
        var police = LandscapeUI.Button("PlayPolice", modes, "POLICE · PATROL & PROTECT", 500, 528, 600, 78);
        LandscapeUI.Text("PoliceModeHint",modes,"Your separate Police career.",500,612,600,30,19,LandscapeUI.Muted,false,TextAlignmentOptions.Center);
        police.interactable = true;
        police.onClick.AddListener(()=>PoliceCityMode.Launch());
        var newFirm=LandscapeUI.Button("NewFirm",modes,"NEW HOME CAMPAIGN",500,702,290,58,"outline");
        newFirm.onClick.AddListener(()=>Object.FindFirstObjectByType<MainMenuController>()?.ConfirmNewFirm());
        var back = LandscapeUI.Button("BackToTitle", modes, "BACK", 810, 702, 290, 58, "outline");

        back.onClick.AddListener(() => modePanel.SetActive(false));
        awayMode.onClick.AddListener(() => GameManager.instance?.EnterAwayMode());
        homeBtn.onClick.AddListener(() => GameManager.instance?.EnterHomeTerritoryOrStartNew(shell.clubs));
        // Fill the whole safe viewport; keep the authored choice column centred
        // automatically on wide phones and taller tablets.
        foreach(Transform child in modes)
        {
            var rt=child as RectTransform;if(!rt||rt==dim.rectTransform)continue;
            var centre=new Vector2(rt.anchoredPosition.x+rt.sizeDelta.x*.5f,-rt.anchoredPosition.y);
            rt.anchorMin=rt.anchorMax=new Vector2(.5f,.5f);rt.pivot=new Vector2(.5f,1);
            rt.anchoredPosition=new Vector2(centre.x-800,450-centre.y);
        }
        LandscapeUI.Stretch(modes);LandscapeUI.Stretch(dim.rectTransform);
        RefreshModes();
        BuildRoleScreens(modes);
        if(openWhenReady){openWhenReady=false;ShowModes();}
    }

    static void BuildRoleScreens(RectTransform modes)
    {
        var firm=LandscapeUI.Rect("HooliganChoices",modes,0,0,1600,900);
        foreach(var name in new[]{"HomeTerritory","HomeModeHint","AwayTrip","AwayModeRequirement","NewFirm","BackToTitle"})
        {var child=modes.Find(name);if(child)child.SetParent(firm,false);}
        foreach(var name in new[]{"PlayPolice","PoliceModeHint","ModeTitle"}){var child=modes.Find(name);if(child)child.gameObject.SetActive(false);}
        LandscapeUI.Text("Heading",firm,"HOOLIGAN MODE",250,128,1100,70,40,LandscapeUI.White,true,TextAlignmentOptions.Center);
        var home=firm.Find("HomeTerritory") as RectTransform;if(home)LandscapeUI.Place(home,230,320,540,220);
        var away=firm.Find("AwayTrip") as RectTransform;if(away)LandscapeUI.Place(away,830,320,540,220);
        var hint=firm.Find("HomeModeHint") as RectTransform;if(hint)LandscapeUI.Place(hint,230,554,540,60);
        var requirement=firm.Find("AwayModeRequirement") as RectTransform;if(requirement)LandscapeUI.Place(requirement,830,554,540,60);
        var roles=LandscapeUI.Rect("RoleChoices",modes,0,0,1600,900);
        LandscapeUI.Text("Heading",roles,"CHOOSE YOUR SIDE",250,128,1100,70,40,LandscapeUI.White,true,TextAlignmentOptions.Center);
        var hooligan=LandscapeUI.Button("Hooligan",roles,"HOOLIGAN MODE",230,320,540,220,"green");
        hooligan.onClick.AddListener(()=>{roles.gameObject.SetActive(false);firm.gameObject.SetActive(true);RefreshModes();});
        // M3: Police is a separate career with its own save (never touches the firm).
        var policeChoices=LandscapeUI.Rect("PoliceChoices",modes,0,0,1600,900);
        LandscapeUI.Text("Heading",policeChoices,"POLICE MODE",250,128,1100,70,40,LandscapeUI.White,true,TextAlignmentOptions.Center);
        var policeContinue=LandscapeUI.Button("ContinueCareer",policeChoices,"CONTINUE CAREER",230,320,540,220,"green");
        policeContinue.onClick.AddListener(()=>PoliceCityMode.Launch());
        var policeNew=LandscapeUI.Button("NewCareer",policeChoices,"NEW CAREER",830,320,540,220);
        var newLabel=policeNew.GetComponentInChildren<TMPro.TextMeshProUGUI>();bool armed=false;
        policeNew.onClick.AddListener(()=>{
            // A saved career needs a second tap to replace it; the firm save is never touched.
            if(PoliceCampaignStore.Exists&&!armed){armed=true;if(newLabel)newLabel.text="TAP AGAIN TO REPLACE YOUR CAREER";return;}
            PoliceCityMode.Launch(true);});
        LandscapeUI.Text("ContinueHint",policeChoices,"Resume your shift, officers and station.",230,554,540,60,21,LandscapeUI.Muted,false,TextAlignmentOptions.Center);
        LandscapeUI.Text("NewHint",policeChoices,"Start shift 1 with three officers.",830,554,540,60,21,LandscapeUI.Muted,false,TextAlignmentOptions.Center);
        LandscapeUI.Button("BackToRoles",policeChoices,"CHOOSE SIDE",650,640,300,48).onClick.AddListener(()=>{policeChoices.gameObject.SetActive(false);roles.gameObject.SetActive(true);});
        policeChoices.gameObject.SetActive(false);
        var police=LandscapeUI.Button("Police",roles,"POLICE MODE",830,320,540,220,"outline");
        police.onClick.AddListener(()=>{
            if(!PoliceCampaignStore.Exists){PoliceCityMode.Launch(true);return;}
            armed=false;if(newLabel)newLabel.text="NEW CAREER";
            roles.gameObject.SetActive(false);policeChoices.gameObject.SetActive(true);});
        LandscapeUI.Text("Description",roles,"Build your firm. Recruit. Defend Home. Lead Away trips.",230,554,540,70,21,LandscapeUI.Muted);
        LandscapeUI.Text("PoliceDescription",roles,"Keep law and order. Run the station, send officers, arrest the ringleaders.",830,554,540,70,21,LandscapeUI.Muted);
        LandscapeUI.Button("Back",roles,"BACK",650,720,300,58).onClick.AddListener(()=>modePanel.SetActive(false));
        LandscapeUI.Button("BackToRoles",firm,"CHOOSE SIDE",650,640,300,48).onClick.AddListener(()=>{firm.gameObject.SetActive(false);roles.gameObject.SetActive(true);});
        firm.gameObject.SetActive(false);
    }

    static void AlignMenuColumn(Transform root)
    {
        const float left = 52f;
        const float width = 460f;
        const float gap = 14f;
        const float playY = 460f;
        const float playH = 72f;
        const float rowH = 64f;
        float continueY = playY + playH + gap;
        const float noteH = 28f;
        float noteY = continueY + rowH + 4f;
        float rowY = noteY + noteH + gap;
        float half = (width - gap) * 0.5f;
        Place(root, "NewGame", left, playY, width, playH);
        Place(root, "Continue", left, continueY, width, rowH);
        WriteContinueNote(root, left, noteY, width, noteH);
        Place(root, "Settings", left, rowY, half, rowH);
        Place(root, "Credits", left + half + gap, rowY, half, rowH);
        Place(root, "Exit", left, rowY + rowH + gap, width, rowH);
    }

    static void PrepareContinue(Transform root)
    {
        var child = root.Find("Continue");
        if (!child) return;
        child.gameObject.SetActive(true);
        var label = child.GetComponentInChildren<TMPro.TextMeshProUGUI>(true);
        if (label) label.text = "CONTINUE";
        var button = child.GetComponent<Selectable>();
        if (button) button.interactable = GameManager.HasSaveData();
    }

    static void WriteContinueNote(Transform root, float x, float y, float w, float h)
    {
        var existing = root.Find("ContinueSaveNote");
        var note = existing ? existing.GetComponent<TextMeshProUGUI>() : null;
        if (!note)
            note = LandscapeUI.Text("ContinueSaveNote", root, "", x, y, w, h, 15, new Color(0.78f, 0.84f, 0.88f, 0.92f), false, TextAlignmentOptions.Left);
        else
            LandscapeUI.Place(note.rectTransform, x, y, w, h);
        note.text = "LAST SAVE    " + GameManager.LastSaveCaption();
        note.fontSize = 15f;
        note.enableAutoSizing = false;
        note.textWrappingMode = TextWrappingModes.NoWrap;
        note.overflowMode = TextOverflowModes.Ellipsis;
        note.alignment = TextAlignmentOptions.Left;
        note.raycastTarget = false;
    }

    static void Place(Transform root, string name, float x, float y, float w, float h)
    {
        var child = root.Find(name) as RectTransform;
        if (child) LandscapeUI.Place(child, x, y, w, h);
    }

    static void BuildAway(LandscapeFrontEnd shell)
    {
        if (shell.home) shell.home.SetActive(false);
        foreach (var page in new[] { shell.recruitment, shell.rankings, shell.club, shell.squad, shell.missions })
            if (page) page.SetActive(false);
        if (shell.trips) shell.trips.SetActive(true);
        shell.currentPage = "trips";
        if (shell.screenTitle) shell.screenTitle.text = "AWAY MODE";
        HideNamed(shell.transform, "Navigation");
        HideNamed(shell.transform, "EndMatchday");
        HideNamed(shell.transform, "Home");
        HideNamed(shell.transform, "MotivationTicker");
        if (shell.reputation) shell.reputation.gameObject.SetActive(false);
        if (shell.day) shell.day.gameObject.SetActive(false);
        HideNamed(shell.transform, "REPUTATION");
        HideNamed(shell.transform, "MATCHDAY");
        HideNamed(shell.transform, "REPUTATIONIcon");
        HideNamed(shell.transform, "MATCHDAYIcon");
        if (shell.trips)
        {
            var sidebar = shell.trips.transform.Find("Sidebar");
            if (sidebar) sidebar.gameObject.SetActive(false);
            foreach (Transform child in shell.trips.transform)
                if (child.name.StartsWith("Tab_") || child.name == "SideNote") child.gameObject.SetActive(false);
        }
        if (shell.transform.Find("AwayBack")) return;
        var back = LandscapeUI.Button("AwayBack", shell.transform, "MODES", 28, 20, 150, 54, "outline");
        back.onClick.AddListener(ReturnToModes);
    }

    static void HideNamed(Transform root, string name)
    {
        var matches = root.GetComponentsInChildren<Transform>(true);
        foreach (var t in matches)
            if (t.name == name) t.gameObject.SetActive(false);
    }

}
