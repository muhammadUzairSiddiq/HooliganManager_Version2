using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>City-first presentation: one purpose, tap-to-move, explained orders.</summary>
public sealed class ModernCityHud : MonoBehaviour
{
    public static ModernCityHud Instance {get;private set;}
    public static bool InspectWorld {get;private set;}
    public bool OrdersOpen=>orders&&orders.activeSelf;
    public bool SheetOpen=>sheet&&sheet.activeSelf;
    public string CurrentInstruction=>goal?goal.text:"";
    static bool AwayReady(PlayerData data) => CityGameplay.HomeMode&&CampaignMissions.HomeCleared(data)&&
        !CampaignMissions.Completed(data,CampaignMissions.MissionCount);
    static bool ShowMatchday(PlayerData data)
    {
        var stadium=StadiumMatchdayActivity.Instance;
        return CityGameplay.HomeMode&&stadium&&!stadium.AutomaticMatchdaysEnabled&&stadium.HasStarted&&
            !(stadium.IsAftermath&&data.MatchdayIncidentResolved&&data.LastAwayStockMission>1&&data.MatchdayTravelCredit==0);
    }
    RectTransform frame,body;
    GameObject orders,sheet,selectionCard,matchdayStrip;
    TextMeshProUGUI goal,phase,resources,title,matchdayHeadline;
    Button go;
    ReferenceM2Presentation presentation;
    float feedbackUntil;
    string orderFeedback;
    CityMissionHUD legacy;
    float next;
    readonly List<AgentController>[] savedGroups={new List<AgentController>(),new List<AgentController>(),new List<AgentController>()};
    public void Initialize(RectTransform root,CityMissionHUD previous)
    {
        Instance=this;frame=root;legacy=previous;InspectWorld=true;
        if(!root.GetComponentInParent<LandscapeViewport>()&&!root.GetComponentInParent<HooliganManager.UIKit.SafeAreaFitter>())root.gameObject.AddComponent<HooliganManager.UIKit.SafeAreaFitter>();   // 23 Dec: Gameplay frames sit under LandscapeViewport (safe area); any other host gets the fitter
        foreach(var name in new[]{"CurrentObjective","Manage","LeftHudToggle","StatusStrip","CommandRail","ManagementDrawer"})
            if(root.Find(name))root.Find(name).gameObject.SetActive(false);
        var hud=root.Find("BattleHUD");
        if(hud)foreach(var name in new[]{"TopBar","Heading","Cash","CompactHeat","Pause","SquadRail","SquadTitle","MemberCount","PortraitScroll","ManageSquad","DragSelect","BoxSelect","Deselect","SquadFocusHint","SelectionStatus","Move","Attack","Guard","Patrol","Retreat","CameraSetup","RecenterCamera"})
            if(hud.Find(name))hud.Find(name).gameObject.SetActive(false);
        foreach(var name in new[]{"CameraSetup","RecenterCamera"})if(root.Find(name))root.Find(name).gameObject.SetActive(false);
        var top=Panel("CityTop",16,12,1568,68);
        title=Text(top,"Place",CityGameplay.HomeMode?"HOME TERRITORY":"AWAY OPERATION",18,8,420,28,25);
        Text(top,"Sub",GameManager.Data?.FirmName??"Build your firm",18,37,420,22,15,LandscapeUI.Muted);
        resources=Text(top,"Resources","",740,15,400,40,21);
        Button(top,"Base",CityGameplay.HomeMode?"HOME":"ARRIVAL",440,10,140,48,()=>{if(CityGameplay.HomeMode)OpenHome();else FocusHome();});
        Button(top,"Manage","MANAGE",590,10,140,48,OpenManagement);
        Button(top,"Pause","PAUSE",1400,10,150,48,()=>BattleUIController.instance?.pauseButton?.onClick.Invoke());
        EdgeAnchorTopBar(top);   // WP14 req 7: top bar stretches to the real screen edges (Home/Manage left, resources centre, Pause right)
        var objective=Panel("Journey",310,94,970,104);
        phase=Text(objective,"Stage","YOUR NEXT STEP",18,10,720,24,15,LandscapeUI.Gold);
        goal=Text(objective,"Goal","",18,37,740,52,21);
        go=Button(objective,"Next","SHOW ME",780,25,170,56,Guide);
        var live=Panel("LiveMatchday",310,206,688,54);
        matchdayStrip=live.gameObject;
        matchdayHeadline=Text(live,"Headline","",16,5,525,42,17,LandscapeUI.Gold);
        Button(live,"View","VIEW",549,4,126,46,()=>StadiumMatchdayControl.Instance?.FocusAndOpen());
        matchdayStrip.SetActive(false);
        selectionCard=Panel("SelectionCoach",ReferenceHudSkin.RailX,ReferenceHudSkin.SquadTop,
            ReferenceHudSkin.RailWidth,432).gameObject;
        var crewButton=Button(selectionCard.transform,"CrewAccess","CREW / FIND",178,6,146,42,OpenCrew);
        TutorialAnchor.Tag(crewButton,"firm.crew");
        TutorialAnchor.Tag(Button(selectionCard.transform,"DeselectAll","DESELECT",10,187,150,40,()=>AgentSelectionManager.instance?.DeselectAll()),"firm.deselectAll");
        TutorialAnchor.Tag(Button(selectionCard.transform,"Orders","ORDERS",174,187,150,40,ToggleOrders),"firm.orders");
        TutorialAnchor.Tag(Button(selectionCard.transform,"SelectAll","SELECT ALL",174,187,150,40,()=>AgentSelectionManager.instance?.SelectAll()),"firm.selectAll");
        TutorialAnchor.Tag(top.Find("Base").GetComponent<Button>(),"firm.home");
        BuildOrders();
        CrewTrackingSystem.Ensure();
        FirstSessionGuide.Ensure(this,root);
        presentation=ReferenceM2Presentation.Apply(root, QuickOrder);
        MatchdayCoach.Ensure(this,root);
        Refresh();
    }
    static void EdgeAnchorTopBar(RectTransform top)
    {
        var reference = new Vector2(1568, 68);
        foreach (var n in new[] { "Place", "Sub", "Base", "Manage" }) HooliganManager.UIKit.ResponsiveLayout.AnchorChild(top.Find(n) as RectTransform, reference, 0f);
        HooliganManager.UIKit.ResponsiveLayout.AnchorChild(top.Find("Resources") as RectTransform, reference, .5f);
        HooliganManager.UIKit.ResponsiveLayout.AnchorChild(top.Find("Pause") as RectTransform, reference, 1f);
        HooliganManager.UIKit.ResponsiveLayout.AnchorChild(top);
    }
    void OnDestroy(){if(Instance==this){Instance=null;InspectWorld=false;}}
    RectTransform Panel(string name,float x,float y,float w,float h)=>LandscapeUI.Panel(name,frame,x,y,w,h,true).rectTransform;
    static TextMeshProUGUI Text(Transform parent,string name,string value,float x,float y,float w,float h,int size,Color? color=null)
        =>LandscapeUI.Text(name,parent,value,x,y,w,h,size,color??LandscapeUI.White,true);
    static Button Button(Transform parent,string name,string caption,float x,float y,float w,float h,Action action)
    {var b=LandscapeUI.Button(name,parent,caption,x,y,w,h,"dark");b.onClick.AddListener(()=>{AgentSelectionManager.ConsumeUiPointer();action?.Invoke();});return b;}
    void Update(){HudModalFocus.Sync();StreetTurfDirector.Ensure();if(BattleManager.instance)HooliganManager.UIKit.Wp15.Wp15OrderPings.Tick(BattleManager.instance.PlayerAgents);if(Time.unscaledTime>=next){next=Time.unscaledTime+.2f;Refresh();}}
    void Refresh()
    {
        var d=GameManager.Data;if(d==null||!goal)return;
        ApplyTutorialVisibility();
        resources.text=$"£{d.Money:N0} · {d.CitySupplies} SUPPLY · HEAT {d.PoliceHeat}/10";
        var step=CampaignMissions.Steps(d).FirstOrDefault(s=>!s.Complete);
        phase.text=CityGameplay.HomeMode?"OBJECTIVES":CampaignMissions.Active(d).title;
        goal.text=!RecoveryProgression.OrientationComplete(d)?RecoveryProgression.OrientationHint(d):
            HomeTerritorySystem.Instance&&HomeTerritorySystem.Instance.IsBuilding?HomeTerritorySystem.Instance.Status:
            string.IsNullOrEmpty(step.id)?"Your district is secure. Plan your next operation.":step.title;
        bool matchday=ShowMatchday(d);
        var stadium=StadiumMatchdayActivity.Instance;
        bool liveMatch=CityGameplay.HomeMode&&stadium&&stadium.HasStarted&&stadium.StreetOperations&&
            stadium.StreetOperations.Automatic&&!GuidedCityTutorial.BlocksInput;
        matchdayStrip.SetActive(liveMatch);
        if(liveMatch&&!(MatchdayCoach.Instance&&MatchdayCoach.Instance.OwnsHeadline))matchdayHeadline.text="MATCHDAY · "+(stadium.IsAftermath||!MatchdayRaidDirector.AnyActive&&MatchdayBarrierLife.RivalsAtBarriers?stadium.StreetOperations.LiveHeadline:MatchdayDuties.Instruction()??stadium.StreetOperations.LiveHeadline);
        bool awayReady=!matchday&&AwayReady(d);
        bool extractionReady=!CityGameplay.HomeMode&&CampaignMissions.ReadyForExtraction(d);
        if(matchday&&MatchdayStrategySystem.Instance){phase.text="MATCHDAY · "+StadiumMatchdayActivity.Instance.CurrentPhase;goal.text=MatchdayStrategySystem.Instance.CurrentPurpose;}
        else if(awayReady)
        {
            phase.text="AWAY READY · "+CampaignMissions.Get(d.CurrentLevel).destination.ToUpperInvariant();
            goal.text=d.MatchdayTravelCredit>0?$"£{d.MatchdayTravelCredit} MATCHDAY TRAVEL CREDIT":
                d.LastAwayStockMission>1?$"{CampaignMissions.Get(d.LastAwayStockMission).destination.ToUpperInvariant()} SUPPLIES DELIVERED TO HOME":
                "CHOOSE TRAVELLERS AND HOME RESERVES";
        }
        else if(extractionReady)goal.text=AwayExtractionSystem.Instance&&AwayExtractionSystem.Instance.IsExtracting
            ?AwayExtractionSystem.Instance.Status:$"EXTRACT SURVIVORS · +{CampaignMissions.AwayStockDelivery} HOME SUPPLY";
        else if(CityGameplay.Instance&&CityGameplay.Instance.IsDefendingHome)goal.text=CityGameplay.Instance.HomeDefenceStatus;
        // A corner under threat outranks onboarding hints: it has a deadline.
        else if(TurfThreat(out var threat,out _))goal.text=threat;
        else if(FirstSessionGuide.TryLesson(d,out var lesson)){phase.text=lesson.title;goal.text=lesson.text;}
        go.GetComponentInChildren<TextMeshProUGUI>().text=MatchdayDuties.Showing&&MatchdayDuties.TryNextPoint(out _)?"SHOW ME":matchday?"SHOW STADIUM":awayReady?"PLAN AWAY":extractionReady?"EXTRACT":
            TurfThreat(out _,out _)?"SHOW ME":FirstSessionGuide.TryLesson(d,out var hintLesson)?hintLesson.button:"SHOW ME";
        goal.fontSize=FirstSessionGuide.TryLesson(d,out _)?18:21;
        presentation?.Refresh(d, goal.text, GetOrderInstruction());
    }

    string GetOrderInstruction()
    {
        var selection = AgentSelectionManager.instance;
        if (!selection || !selection.SelectedAgents.Any(actor => actor && actor.IsAlive))
            return "Select a crew member to give orders.";
        if (Time.unscaledTime < feedbackUntil) return orderFeedback;
        var gestures=RtsGestureController.Instance;
        if (gestures)
        {
            switch (gestures.Mode)
            {
                case RtsGestureController.InputMode.GuardArea: return "Guard · Tap a post or drag over an area.";
                case RtsGestureController.InputMode.PatrolA: return "Patrol · Tap the first route point (A).";
                case RtsGestureController.InputMode.PatrolB: return "Patrol · Tap the second route point (B).";
                case RtsGestureController.InputMode.PatrolReady: return "Patrol · Confirm the route or cancel.";
                case RtsGestureController.InputMode.BoxSelect: return "Drag a box around the crew you want to select.";
            }
        }
        return selection.PendingCommand switch
        {
            AgentSelectionManager.TargetCommand.Attack => "Attack · Tap a rival group.",
            AgentSelectionManager.TargetCommand.Guard => "Guard · Tap a position to defend.",
            AgentSelectionManager.TargetCommand.Scout => "Scout · Tap a street to inspect.",
            _ => "Tap a street to move, or choose an order below."
        };
    }

    public static bool PublishOrderFeedback(string message)
    {
        if (!Instance || PoliceCityMode.Active) return false;
        Instance.orderFeedback = message;
        Instance.feedbackUntil = Time.unscaledTime + 2.8f;
        Instance.presentation?.SetOrderInstruction(message);
        return true;
    }
    public void ApplyTutorialVisibility()
    {
        if(!frame)return;
        bool teaching=GuidedCityTutorial.BlocksInput;
        Visible("Journey",!teaching);
        if(teaching)matchdayStrip.SetActive(false);
        bool crewAllowed=GuidedCityTutorial.AllowsFeature("crew");
        Visible("SelectionCoach/CrewAccess",crewAllowed);
        Visible("SelectionCoach",crewAllowed||GuidedCityTutorial.AllowsFeature("orders")||GuidedCityTutorial.AllowsFeature("selection"));
        // The existing top buttons retain their real hitboxes during teaching.
        var top=frame.Find("CityTop");
        if(top)
        {
            var image=top.GetComponent<Image>();if(image)image.enabled=!teaching;
            var outline=top.GetComponent<Outline>();if(outline)outline.enabled=!teaching;
            Visible("CityTop/StatusFields",!teaching);
            Visible("CityTop/Base",GuidedCityTutorial.AllowsFeature("home"));
            Visible("CityTop/Manage",!teaching);
        }
        void Visible(string path,bool show){var t=frame.Find(path);if(t&&t.gameObject.activeSelf!=show)t.gameObject.SetActive(show);}
    }
    void BuildOrders()
    {
        var panel=Panel("ContextOrders",650,260,620,470);orders=panel.gameObject;
        Text(panel,"Title","ORDERS FOR SELECTED CREW",20,16,580,38,25);
        (int id, string label, Action issue)[] commands={
            (0,"MOVE · tap a street",()=>AgentSelectionManager.instance?.ArmMoveCommand()),
            (1,"ATTACK · choose a rival",()=>AgentSelectionManager.instance?.CommandSelectedAttack()),
            (2,"GUARD · tap a post or draw an area",()=>RtsGestureController.Instance?.BeginGuard()),
            (3,"PATROL · choose two route points",()=>RtsGestureController.Instance?.BeginPatrol()),
            (4,"REGROUP · bring this group back",()=>AgentSelectionManager.instance?.CommandSelectedRetreat()),
            (5,"SCOUT · tap a street to gain intel",()=>AgentSelectionManager.instance?.ArmScoutCommand()),
            (7,"STOP · cancel this group's current job",()=>AgentSelectionManager.instance?.CommandSelectedStop())};
        for(int i=0;i<commands.Length;i++)
        {
            var command=commands[i];
            TutorialAnchor.Tag(Button(panel,"Order"+command.id,command.label,20,66+i*48,580,42,
                ()=>{orders.SetActive(false);QuickOrder(command.issue);}),"firm.order"+command.id);
        }
        Button(panel,"Cancel","CANCEL TARGETING / CLOSE",20,418,580,42,()=>{orders.SetActive(false);RtsGestureController.Instance?.Cancel();AgentSelectionManager.instance?.ArmMoveCommand();});
        orders.SetActive(false);
    }
    public void ToggleOrders(){if(!orders)return;CloseSheet();orders.SetActive(!orders.activeSelf);Refresh();}
    void QuickOrder(Action issue)
    {
        RtsGestureController.Instance?.Cancel();
        issue();
        Refresh();
    }
    public void CloseSheet(){if(sheet){sheet.SetActive(false);Destroy(sheet);}sheet=null;}
    RectTransform Sheet(string heading)
    {
        orders.SetActive(false);CityUiSheets.Open(this,CloseSheet);CloseSheet();
        var panel=Panel("FocusedSheet",450,210,820,540);sheet=panel.gameObject;
        Text(panel,"Title",heading,22,16,610,38,27);
        Button(panel,"Close","CLOSE",660,14,138,46,CloseSheet);
        body=LandscapeUI.Scroll("Contents",panel,18,78,784,440).content;return body;
    }
    Button Row(string name,string detail,string action,Action clicked,bool enabled=true)
    {
        var row=LandscapeUI.Panel("Row",body,0,0,750,114,true);LandscapeUI.LayoutSize(row.gameObject,750,114);
        Text(row.transform,"Name",name,16,12,510,28,21);
        Text(row.transform,"Detail",detail,16,46,510,54,16,LandscapeUI.Muted);
        var button=Button(row.transform,"Action",action,545,28,188,58,clicked);button.interactable=enabled;return button;
    }
    public void OpenManagement()
    {
        Sheet("YOUR FIRM · CHOOSE A PURPOSE");
        Row("PAUSE GAME","Resume or change your session settings.","PAUSE",()=>{
            CloseSheet();
            BattleUIController.instance?.pauseButton?.onClick.Invoke();
        });
        if(CityGameplay.HomeMode)Row("HOME TERRITORY","Build permanent facilities, recruit, train and recover.","ENTER HOME",OpenHome);
        else Row("AWAY FIELD COMMAND","Face the rival firms, then regroup at ARRIVAL to return Home.","JOURNAL",()=>{CloseSheet();legacy.OpenJourney();});
        if(HomeTerritorySystem.Built(GameManager.Data,0)||!CityGameplay.HomeMode)
        {
            Row("PREPARE YOUR CREW","Optional supply runs, scouting and supporter activities.","OPERATIONS",()=>{CloseSheet();CityOperationsSystem.Instance?.OpenBoard();});
            if(CityGameplay.HomeMode)Row("STADIUM","Fans arrive and police manage the streets during Matchday.","SHOW STADIUM",()=>{CloseSheet();StadiumMatchdayControl.Instance?.Focus();});
        }
        Row("CAMPAIGN JOURNEY","See completed goals, current requirements and the next unlock.","JOURNAL",()=>{CloseSheet();legacy.OpenJourney();});
        if(CityGameplay.HomeMode&&CampaignMissions.HomeCleared(GameManager.Data))
            Row("AWAY TRIPS","Pick travellers and the reserves who stay at Home.","PLAN TRIP",()=>{CloseSheet();legacy.OpenTripPlanner();});
        else if(!CityGameplay.HomeMode)
            Row("EXTRACTION","Regroup surviving travellers at ARRIVAL once the rival objective is complete.","EXTRACT",()=>{CloseSheet();legacy.OpenTripPlanner();});
        Row("HOME · AWAY · POLICE","Defend headquarters to unlock Away.","GAME MODES",()=>{CloseSheet();SimpleShellLayout.ReturnToModes();});
        Row("CAMERA & MAP","Free pan and zoom. Recenter deliberately; other groups keep working.","CAMERA",()=>{CloseSheet();CityGameplay.Instance?.ToggleCameraSettings();});
        Row("SOUND, PACE & MOTION","Set separate music/effects volume, faster travel and decorative motion. Your campaign stays open.","SETTINGS",()=>{CloseSheet();GameFeedback.OpenSettings();});
        Row("HOW TO PLAY","Selection, groups, training and Matchday explained in one short guide.","HELP",OpenHelp);
        Row("OPTIONAL STORE","Optional purchases. Every core command, recovery and campaign goal remains playable without buying.","STORE",()=>{CloseSheet();GamePurchasesService.OpenShop();});
        if(GameAdsService.Instance.PrivacyOptionsRequired)Row("AD PRIVACY","Review your advertising consent choices.","PRIVACY",()=>GameAdsService.Instance.ShowPrivacyOptions());
        // Optional advertising placement is integrated by the ads module.
        Row("OPTIONAL SUPPLY SUPPORT",GameAdRewards.Availability,"WATCH AD",()=>{CloseSheet();GameAdRewards.TryOfferSupplyGrant();},GameAdRewards.CanClaim());
    }
    public void AddOptionalRow(string name,string detail,string action,Action clicked,bool enabled=true)=>Row(name,detail,action,clicked,enabled);
    public void OpenHome()
    {
        if(!CityGameplay.HomeMode){FocusHome();return;}
        FocusHome();Refresh();Sheet("HOME TERRITORY · BUILD YOUR BASE");var d=GameManager.Data;
        var city=CityGameplay.Instance;
        if(city&&city.IsDefendingHome)
            Row("DEFEND HEADQUARTERS",city.HomeDefenceStatus,"FOCUS HQ",()=>{CloseSheet();FocusHome();});
        else if(city&&CampaignMissions.HomeCleared(d)&&AwayReady(d))
            TutorialAnchor.Tag(Row("AWAY TRIPS","Pick travellers and the reserves who stay at Home.","PLAN TRIP",()=>{CloseSheet();legacy.OpenTripPlanner();}),"firm.away");
        else if(city&&CampaignMissions.ReadyForHomeDefence(d))
            Row("DEFEND HEADQUARTERS","Rivals will approach your base. Use Guard to hold positions and Retreat to protect injured crew.",
                "DEFEND",()=>{CloseSheet();city.BeginDefence();});
        for(int i=0;i<3;i++)
        {
            int site=i,level=HomeTerritorySystem.Level(d,i);
            string benefit=HomeTerritorySystem.Benefit(d,i);
            TutorialAnchor.Tag(Row(HomeTerritorySystem.Names[i]+$" · LEVEL {level}/3",benefit+(level>=3?"\nMAXIMUM LEVEL":$"\n£{HomeTerritorySystem.Cost(d,i)} + {HomeTerritorySystem.SuppliesCost(d,i)} supplies · {HomeTerritorySystem.WorkDuration(d,i):0}s crew work"),level>=3?"MAX LEVEL":level==0?"BUILD":"UPGRADE",()=>{if(HomeTerritorySystem.Instance&&HomeTerritorySystem.Instance.BeginBuild(site))CloseSheet();},level<3&&HomeTerritorySystem.Instance&&!HomeTerritorySystem.Instance.IsBuilding),"firm.build"+i);
        }
        // 24 Dec developer: the same Crew page as the menu. The tutorial step keeps its one-tap row (it points at this exact button).
        bool lesson=HooliganManager.UIKit.Wp15.Wp15Ftue.Running||GuidedCityTutorial.BlocksInput;
        if(!lesson&&HooliganManager.UIKit.Wp15.Wp15HudBridge.Enabled)
            Row($"RECRUIT · £{HomeTerritorySystem.RecruitCost(d)} PER LAD","Open your crew and add a new lad. He joins straight away; an upgraded HQ reduces the price.","OPEN CREW",()=>{CloseSheet();HooliganManager.UIKit.Wp15.Wp15CrewScreen.OpenInCity(HomeTerritorySystem.Instance?HomeTerritorySystem.Instance.Sites[0]:CityGameplay.Instance.Home);});
        if(HomeTerritorySystem.Built(d,0))
        {
            if(lesson||!HooliganManager.UIKit.Wp15.Wp15HudBridge.Enabled)TutorialAnchor.Tag(Row($"RECRUIT ONE MEMBER · £{HomeTerritorySystem.RecruitCost(d)}","Bring selected crew inside Home to meet one new member. They join immediately; upgraded HQ reduces the price.","RECRUIT ONE",()=>{HomeTerritorySystem.Instance?.RecruitOne();OpenHome();}),"firm.recruit");
            Row("CREW RECOVERY","Inspect injuries and help unavailable members recover.","SQUAD",()=>{CloseSheet();SquadBoard.Instance?.ShowWard();});
        }
    }
    public void OpenCrew()
    {
        Sheet("CREW · SELECT, FIND OR FOLLOW");
        presentation?.UpdatePortraitAssignments();
        foreach(var member in BattleManager.instance.PlayerAgents.Where(a=>a&&a.IsAlive))
        {
            var actor=member;
            var row=LandscapeUI.Panel("CrewRow",body,0,0,750,116,true);LandscapeUI.LayoutSize(row.gameObject,750,116);
            var face = LandscapeUI.Rect("CrewFace", row.transform, 10, 10, 92, 94).gameObject.AddComponent<RawImage>();
            presentation?.SetPortrait(face, actor.Data);
            if (HooliganManager.UIKit.Wp15.Wp15PortraitFrame.Use)
            {   // 24 Dec theme: rounded team frame, rendered portrait on the bottom edge, gold glow when selected
                face.enabled = false;
                var fr = HooliganManager.UIKit.Wp15.Wp15PortraitFrame.Build(face.rectTransform, GameManager.IsPolicePlayer ? HooliganManager.UIKit.Wp15.Wp15PortraitTeam.Police : HooliganManager.UIKit.Wp15.Wp15PortraitTeam.Crew);
                fr.Set(ReferenceM2Presentation.PortraitOf(actor), HooliganManager.UIKit.Wp15.Wp15Atlas.Icon(GameManager.IsPolicePlayer ? "helmet" : "crest"));
                fr.SetSelected(actor.IsSelected);
            }
            Text(row.transform,"Name",actor.Data.AgentName,114,9,398,28,21,CrewTrackingSystem.MemberColor(actor));
            Text(row.transform,"Journey",$"{actor.CurrentHp:0} HP · "+CrewTrackingSystem.Describe(actor),114,42,279,60,16,LandscapeUI.Muted);
            TutorialAnchor.Tag(Button(row.transform,"Action",actor.IsSelected?"DESELECT":"SELECT",550,9,180,42,()=>{
                var data=GameManager.Data;bool selectionLearned=data.LearnedSelection,splitLearned=data.LearnedSplitSelection;
                AgentSelectionManager.instance.ToggleSelect(actor);
                if(data.RecoveryGuidedStart&&(!selectionLearned&&data.LearnedSelection||!splitLearned&&data.LearnedSplitSelection))CloseSheet();else OpenCrew();}),"firm.member."+actor.Data.AgentId);
            Button(row.transform,"Focus","FOCUS",408,64,155,40,()=>{CloseSheet();CrewTrackingSystem.FocusMember(actor);});
            Button(row.transform,"Follow","FOLLOW",575,64,155,40,()=>{CloseSheet();CrewTrackingSystem.TrackMember(actor);});
        }
        Row("WORLD ROUTES",CrewTrackingSystem.ShowAllRoutes?"Every living member's remaining street route is shown. Individual focus never changes selection.":"Selected and pinned members show their remaining route. Edge names find people outside your view.",CrewTrackingSystem.ShowAllRoutes?"SELECTED ONLY":"SHOW ALL",()=>{CrewTrackingSystem.ShowAllRoutes=!CrewTrackingSystem.ShowAllRoutes;OpenCrew();});
        if(CrewTrackingSystem.TrackedMember)Row("PINNED · "+CrewTrackingSystem.TrackedMember.Data.AgentName,"Drag the camera to look elsewhere. The pin stays available; FOLLOW resumes its camera track.","UNPIN",()=>{CrewTrackingSystem.StopTracking();OpenCrew();});
        Row("SELECT THE WHOLE CREW","Tap selected members again to remove only them.","SELECT ALL",()=>{AgentSelectionManager.instance?.SelectAll();OpenCrew();});
        Row("CLEAR YOUR SELECTION","Members keep their orders when deselected.","DESELECT ALL",()=>{AgentSelectionManager.instance?.DeselectAll();OpenCrew();});
        Row("DRAG A GROUP","Draw a box around crew. Camera panning returns after selection.","BOX SELECT",()=>{CloseSheet();RtsGestureController.Instance?.BeginBoxSelection();});
        for(int i=0;i<3;i++)
        {
            int group=i;Row("GROUP "+(i+1),"Save the current selection or recall it without changing their orders.",savedGroups[i].Count==0?"SAVE GROUP":"RECALL",()=>{
                if(savedGroups[group].Count==0)savedGroups[group].AddRange(AgentSelectionManager.instance.SelectedAgents.Where(a=>a&&a.IsAlive));
                else{AgentSelectionManager.instance.DeselectAll();foreach(var a in savedGroups[group])if(a&&a.IsAlive)AgentSelectionManager.instance.Select(a);}
                CloseSheet();});
        }
    }
    public void Guide()
    {
        var d=GameManager.Data;
        if(MatchdayDuties.Showing&&MatchdayDuties.TryNextPoint(out var duty)){CameraPanTouchOnly.Instance?.TutorialFocus(duty);return;}
        if(d!=null&&ShowMatchday(d)){StadiumMatchdayControl.Instance?.FocusAndOpen();return;}
        if(AwayReady(d)){legacy.OpenTripPlanner();return;}
        if(!CityGameplay.HomeMode&&CampaignMissions.ReadyForExtraction(d)){AwayExtractionSystem.Instance?.RequestExtraction();return;}
        if(TurfThreat(out _,out var threatened)){CameraPanTouchOnly.Instance?.TutorialFocus(threatened);return;}
        if(FirstSessionGuide.TryLesson(d,out _)){FirstSessionGuide.Instance?.Guide();return;}
        if(!RecoveryProgression.OrientationComplete(d)){OpenCrew();return;}
        if(CityGameplay.HomeMode&&!HomeTerritorySystem.Built(d,0)){OpenHome();return;}
        var step=CampaignMissions.Steps(d).FirstOrDefault(s=>!s.Complete);
        if((step.id=="turf"||step.id=="hold")&&StreetTurfDirector.Instance&&StreetTurfDirector.Instance.TryNextTarget(out var corner)){CameraPanTouchOnly.Instance?.TutorialFocus(corner);return;}
        InspectWorld=true;legacy.GuideCurrentStep();
    }
    static bool TurfThreat(out string text,out Vector3 point)
    {
        text=null;point=default;
        return CityGameplay.HomeMode&&!GuidedCityTutorial.BlocksInput&&StreetTurfDirector.Instance&&StreetTurfDirector.Instance.TryAlert(out text,out point);
    }
    public void FocusHome()
    {
        var city=CityGameplay.Instance;if(!city)return;
        var offset=Camera.main&&CityGameplay.HomeMode?Vector3.ProjectOnPlane(Camera.main.transform.forward,Vector3.up).normalized*12f:Vector3.zero;
        CameraPanTouchOnly.Instance?.FocusOn(city.Home+offset);
    }
    public void OpenHelp()
    {
        Sheet("QUICK GUIDE · YOUR CITY, YOUR DECISIONS");
        Row("1 · SELECT, MOVE AND FIND","CREW / FIND selects names. FOCUS locates one; FOLLOW keeps that person in view. Coloured lines show actual remaining streets and edge names find offscreen crew. Drag ground to pan; pinch to zoom.","CREW / FIND",OpenCrew);
        Row("2 · GIVE A PURPOSE","ORDERS explains Guard (tap a post or draw an area), Patrol (two points), Attack (tap rival), and Regroup. Commands keep your selection; unselected groups keep working.","ORDERS",()=>{CloseSheet();ToggleOrders();});
        Row("3 · BUILD AND TRAIN","Use selected crew to build HQ and a training ground. Recruit at HQ. A supply yard or optional supply runs help pay for upgrades.","HOME",OpenHome);
        Row("4 · DEFEND HEADQUARTERS","After Matchday, open Home to defend headquarters. Keep a group nearby and regroup if a member needs help.","HOME",OpenHome);
        Row("5 · HOME TO AWAY","Matchday runs while you build Home. Guard the stadium approach to protect fans and earn more Away fare credit.","SHOW STADIUM",()=>{CloseSheet();StadiumMatchdayControl.Instance?.Focus();});
        Row("REPLAY GUIDED TUTORIAL","Paused, focused lessons. Skip any part. Existing buildings, cash and campaign progress stay saved.","REPLAY",()=>{CloseSheet();GuidedCityTutorial.Replay(false);});
    }
}


/// <summary>Reference hierarchy over the live RTS backend. No baked HUD or map imagery.</summary>
public sealed class ReferenceM2Presentation : MonoBehaviour
{
    const int PanelWidth = ReferenceHudSkin.RailWidth;
    const int SquadWidth = ReferenceHudSkin.SquadWidth;
    const float CrewRowHeight = 62;
    const float CrewRowStep = 66;
    TextMeshProUGUI squadTitle, emptyCrew, instruction;
    Texture2D profileAtlas, newCityFaces;
    // 22 Dec (GLOBAL_HANDOFF 5.1): in the new city the squad panel shows the WP6b bodies (Resources/NewCityPortraits/CrewFaces), not the old M2 faces
    // 24 Dec developer: no characters in the UI. Each squad row shows the crew crest emblem (3D icon atlas) instead of a face.
    static Sprite Crest => HooliganManager.UIKit.Wp15.Wp15Icons3D.Get("icon_crest");
    Texture2D Faces => Crest ? Crest.texture : NewCityHooligan.Active && (newCityFaces || (newCityFaces = Resources.Load<Texture2D>("NewCityPortraits/CrewFaces"))) ? newCityFaces : profileAtlas;
    ReferenceStatusBar statusBar;
    RectTransform squadPanel, portraits, commandDock;
    ScrollRect crewScroll;
    Button deselect, orders;
    readonly List<CrewTile> tiles = new();
    readonly List<AgentController> selected = new();
    readonly Dictionary<AgentData, int> profileSlots = new();
    readonly ReferenceObjectiveTick[] ticks = new ReferenceObjectiveTick[4];
    HooliganManager.UIKit.Wp15.Wp15CompactRail compactRail;   // 23 Dec simple HUD: goals as icons, tap to read
    readonly TextMeshProUGUI[] taskTitles = new TextMeshProUGUI[4];
    readonly TextMeshProUGUI[] taskProgress = new TextMeshProUGUI[4];

    public static ReferenceM2Presentation Apply(RectTransform frame, Action<Action> order)
    {
        var presentation = frame.gameObject.AddComponent<ReferenceM2Presentation>();
        presentation.Build(frame, order);
        return presentation;
    }

    void Build(RectTransform frame, Action<Action> order)
    {
        profileAtlas = Resources.Load<Texture2D>("M2Presentation/CrewFaces");
        var top = (RectTransform)frame.Find("CityTop");
        statusBar = new ReferenceStatusBar(top); HooliganManager.UIKit.Wp15.Wp15Coach.TopBar = top;   // the tutorial card sits 16 px under it

        var objective = (RectTransform)frame.Find("Journey");
        LandscapeUI.Place(objective, ReferenceHudSkin.RailX, ReferenceHudSkin.ObjectiveTop, PanelWidth, ReferenceHudSkin.ObjectiveHeight);
        ReferenceHudSkin.RailFrame(objective.GetComponent<Image>());
        ReferenceHudSkin.Header(objective, ReferenceHudSkin.HeaderHeight);
        var stage = objective.Find("Stage").GetComponent<TextMeshProUGUI>();
        LandscapeUI.Place(stage.rectTransform, 12, 4, PanelWidth - 24, 31);
        stage.fontSizeMin = 17;
        stage.fontSizeMax = 23;
        stage.color = LandscapeUI.White;
        ReferenceHudSkin.Type(stage);
        objective.Find("Goal").gameObject.SetActive(false);
        for (int i = 0; i < taskTitles.Length; i++)
        {
            float y = 44 + i * 40;
            var slot = LandscapeUI.Rect("ObjectiveRow" + i, objective, 8, y, PanelWidth - 16, 38);
            var box = LandscapeUI.Rect("ObjectiveCheck" + i, slot, 5, 9, 20, 20);
            ticks[i] = box.gameObject.AddComponent<ReferenceObjectiveTick>();
            ticks[i].raycastTarget = false;
            taskTitles[i] = LandscapeUI.Text("ObjectiveTitle" + i, slot, "", 34, 0, PanelWidth - 54, 38, 20, LandscapeUI.White);
            taskTitles[i].fontSizeMin = 16;
            ReferenceHudSkin.Type(taskTitles[i]);
            taskProgress[i] = LandscapeUI.Text("ObjectiveProgress" + i, slot, "", PanelWidth - 70, 0, 52, 38, 18,
                LandscapeUI.White, true, TextAlignmentOptions.Right);
            ReferenceHudSkin.Type(taskProgress[i]);
        }
        PlaceButton(objective.Find("Next").GetComponent<Button>(), 8, 202, PanelWidth - 16, 33, 19);
        compactRail = HooliganManager.UIKit.Wp15.Wp15SimpleHud.Enabled ? HooliganManager.UIKit.Wp15.Wp15CompactRail.Attach(objective, ticks.Length, 44, 40, (RectTransform)objective.Find("Next"), ticks) : null;
        var matchday = (RectTransform)frame.Find("LiveMatchday");
        LandscapeUI.Place(matchday, PanelWidth + 26, 70, 690, 48);
        LandscapeUI.Place((RectTransform)matchday.Find("Headline"), 12, 4, 500, 40);
        PlaceButton(matchday.Find("View").GetComponent<Button>(), 545, 4, 135, 40, 20);

        var squad = squadPanel = (RectTransform)frame.Find("SelectionCoach");
        HudModalFocus.Register(objective, squad);
        squad.anchorMin = Vector2.zero;
        squad.anchorMax = Vector2.up;
        squad.offsetMin = new Vector2(ReferenceHudSkin.RailX, 14);
        squad.offsetMax = new Vector2(ReferenceHudSkin.RailX + SquadWidth, -ReferenceHudSkin.SquadTop);
        ReferenceHudSkin.RailFrame(squad.GetComponent<Image>());
        ReferenceHudSkin.Header(squad, 47);
        squadTitle = LandscapeUI.Text("Selection", squad, "SELECTED SQUAD", 11, 6, 222, 34, 19, LandscapeUI.White, true);
        ReferenceHudSkin.Type(squadTitle);
        LandscapeUI.FitBoxed(squadTitle, 15);
        emptyCrew = LandscapeUI.Text("NoCrew", squad, "Tap a member or open Crew / Find.", 12, 57, SquadWidth - 24, 80, 20, LandscapeUI.Muted, false, TextAlignmentOptions.Center);
        ReferenceHudSkin.Type(emptyCrew);
        crewScroll = LandscapeUI.Scroll("SelectedMembers", squad, 8, 49, SquadWidth - 16, 198, grid: true);
        var scroller = (RectTransform)crewScroll.transform;
        LandscapeUI.Stretch(scroller);
        scroller.offsetMin = new Vector2(8, 47);
        scroller.offsetMax = new Vector2(-8, -49);
        crewScroll.scrollSensitivity = 46;
        portraits = crewScroll.content;
        portraits.GetComponent<ContentSizeFitter>().enabled = false;
        var track = (RectTransform)crewScroll.verticalScrollbar.transform;
        track.anchorMin = Vector2.right;
        track.anchorMax = Vector2.one;
        track.offsetMin = new Vector2(-12, 3);
        track.offsetMax = new Vector2(-2, -3);
        crewScroll.onValueChanged.AddListener(_ => RebindVisibleRows());
        deselect = squad.Find("DeselectAll").GetComponent<Button>();
        orders = squad.Find("Orders").GetComponent<Button>();
        // Client spec: SELECT ALL beside DESELECT. The command bar already carries every order,
        // so the duplicate ORDERS sheet button is hidden (its sheet remains for legacy callers).
        var selectAll = squad.Find("SelectAll").GetComponent<Button>();
        PlaceButton(selectAll, 0, 0, 137, 36, 18);
        PlaceButton(deselect, 0, 0, 137, 36, 18);
        AnchorToBottom((RectTransform)selectAll.transform, Vector2.zero, new Vector2(8, 7));
        AnchorToBottom((RectTransform)deselect.transform, Vector2.zero, new Vector2(SquadWidth - 145, 7));
        orders.gameObject.SetActive(false);
        var crewButton=squad.Find("CrewAccess").GetComponent<Button>();
        PlaceButton(crewButton, SquadWidth - 67, 3, 59, 40, 16);
        var crewCaption = crewButton.GetComponentInChildren<TextMeshProUGUI>();
        crewCaption.text = "CREW";
        ReferenceHudSkin.Type(crewCaption);

        commandDock = LandscapeUI.Rect("ReferenceCommands", frame, 0, 0, 744, 113);
        AnchorToBottom(commandDock, new Vector2(.5f, 0), new Vector2(-37, 14));
        var instructionCard = LandscapeUI.Panel("OrderFeedback", commandDock, 0, 0, 744, 37, true);
        ReferenceHudSkin.Card(instructionCard);
        instruction = LandscapeUI.Text("OrderInstruction", instructionCard.transform, "", 10, 0, 724, 37, 21,
            LandscapeUI.White, true, TextAlignmentOptions.Center);
        instruction.fontSizeMin = 17;
        string[] labels = { "MOVE", "ATTACK", "GUARD", "PATROL", "RETREAT", "STOP" };
        Action[] actions =
        {
            () => AgentSelectionManager.instance?.ArmMoveCommand(),
            () => AgentSelectionManager.instance?.CommandSelectedAttack(),
            () =>
            {
                if (AgentSelectionManager.instance?.SelectedAgents.Count > 0) RtsGestureController.Instance?.BeginGuard();
                else ModernCityHud.PublishOrderFeedback("Select a crew member before choosing Guard.");
            },
            () =>
            {
                if (AgentSelectionManager.instance?.SelectedAgents.Count > 0) RtsGestureController.Instance?.BeginPatrol();
                else ModernCityHud.PublishOrderFeedback("Select a crew member before choosing Patrol.");
            },
            () => AgentSelectionManager.instance?.CommandSelectedRetreat(),
            () => AgentSelectionManager.instance?.CommandSelectedStop()
        };
        Color[] colors =
        {
            new Color32(43, 112, 56, 255), new Color32(148, 46, 39, 255),
            new Color32(146, 108, 38, 255), new Color32(44, 82, 141, 255),
            new Color32(95, 69, 129, 255), new Color32(55, 68, 76, 255)
        };
        for (int i = 0; i < labels.Length; i++)
        {
            int index = i;
            var button = LandscapeUI.Button("Command" + i, commandDock, labels[i], i * 125, 44, 119, 69);
            ReferenceHudSkin.Command(button, colors[i]);
            TutorialAnchor.Tag(button, "rts.cmd" + i);
            var label = button.transform.Find("Label").GetComponent<TextMeshProUGUI>();
            LandscapeUI.Place(label.rectTransform, 4, 39, 111, 26);
            label.fontSizeMin = 16;
            label.fontSizeMax = 21;
            var icon = LandscapeUI.Rect("OrderIcon", button.transform, 43.5f, 5, 32, 32)
                .gameObject.AddComponent<ReferenceCommandGlyph>();
            icon.Command = i;
            icon.raycastTarget = false;
            button.onClick.AddListener(() =>
            {
                AgentSelectionManager.ConsumeUiPointer();
                order(actions[index]);
            });
        }
        HooliganManager.UIKit.Wp15.Wp15HudBridge.AttachHooligan(this, commandDock);   // 23 Dec: WP15 command tiles replace this dock (same orders, same rts.cmd ids)
        HooliganManager.UIKit.Wp15.Wp15HudSkin.Attach(frame);   // 23 Dec HUD pass 2: Barlow + WP15 metal on the old top bar, squad, feed, minimap, rail
        {   // 23 Dec progression: level 1 shows only objective, crew, MOVE and the menu; the rest appears as it unlocks
            foreach (var n in new[] { "Cash", "Crew" }) HooliganManager.UIKit.Wp15.Wp15HudGate.Gate(frame, "CityTop/StatusFields/" + n, HooliganManager.UIKit.Wp15.Wp15HudGate.Stats);
            foreach (var n in new[] { "Reputation", "Morale", "PoliceHeat", "Matchday" }) HooliganManager.UIKit.Wp15.Wp15HudGate.Gate(frame, "CityTop/StatusFields/" + n, HooliganManager.UIKit.Wp15.Wp15HudGate.Full);
            HooliganManager.UIKit.Wp15.Wp15HudGate.Gate(frame, "LiveMatchday", HooliganManager.UIKit.Wp15.Wp15HudGate.Full, true);   // also steps aside for the coach card (same slot)
            HooliganManager.UIKit.Wp15.Wp15HudGate.Gate(frame, "Journey/Next", HooliganManager.UIKit.Wp15.Wp15HudGate.Full);
        }
    }

    static void AnchorToBottom(RectTransform rect, Vector2 anchor, Vector2 position)
    {
        rect.anchorMin = rect.anchorMax = rect.pivot = anchor;
        rect.anchoredPosition = position;
    }

    static void PlaceButton(Button button, float x, float y, float width, float height, float size)
    {
        LandscapeUI.Place((RectTransform)button.transform, x, y, width, height);
        var text = button.transform.Find("Label").GetComponent<TextMeshProUGUI>();
        LandscapeUI.Place(text.rectTransform, 5, 1, width - 10, height - 2);
        text.fontSizeMin = size * .8f;
        text.fontSizeMax = size;
        ReferenceHudSkin.Type(text);
    }

    public void SetOrderInstruction(string message) => instruction.text = message;

    public void Refresh(PlayerData data, string currentObjective, string feedback)
    {
        statusBar.Refresh(data);
        RefreshObjectives(data, currentObjective);
        RefreshCrew();
        bool ordersVisible = (!GuidedCityTutorial.BlocksInput || GuidedCityTutorial.AllowsFeature("orders")) &&
            !ModernCityHud.Instance.SheetOpen && !ModernCityHud.Instance.OrdersOpen &&
            !GamePopup.AnyOpen && !GameFeedback.SettingsOpen;
        // 23 Dec: with WP15 on, the old dock stays off (it was re-enabled here every refresh = two command bars); the WP15 tiles follow the same rule
        if (HooliganManager.UIKit.Wp15.Wp15HudBridge.HooliganCommandsVisible(ordersVisible)) { if (commandDock.gameObject.activeSelf) commandDock.gameObject.SetActive(false); }
        else commandDock.gameObject.SetActive(ordersVisible);
        SetOrderInstruction(feedback);
    }

    void RefreshObjectives(PlayerData data, string currentObjective)
    {
        if (MatchdayDuties.Showing)
        {
            // Matchday replaces onboarding chores with the three live duties.
            var duties = MatchdayDuties.Current();
            for (int i = 0; i < ticks.Length; i++)
            {
                bool has = i < duties.Count;
                if (compactRail && !has) compactRail.SetRow(i, HooliganManager.UIKit.Wp15.Wp15GoalState.None);
                ticks[i].gameObject.SetActive(has);
                if (!has) { taskTitles[i].text = ""; taskProgress[i].text = ""; continue; }
                var duty = duties[i];
                ticks[i].SetComplete(duty.done);
                if (compactRail) compactRail.SetRow(i, duty.done ? HooliganManager.UIKit.Wp15.Wp15GoalState.Done : duty.open ? HooliganManager.UIKit.Wp15.Wp15GoalState.Current : HooliganManager.UIKit.Wp15.Wp15GoalState.Pending);
                taskTitles[i].text = duty.title;
                taskTitles[i].color = duty.open && !duty.done ? Color.white : LandscapeUI.Muted;
                taskProgress[i].text = duty.progress ?? "";
                taskTitles[i].rectTransform.sizeDelta = new Vector2(PanelWidth - (string.IsNullOrEmpty(duty.progress) ? 54 : 99), 38);
            }
            return;
        }
        var all = CampaignMissions.Steps(data).ToArray();
        int active = Array.FindIndex(all, step => !step.Complete);
        bool showInstruction = active < 0 || !string.Equals(all[active].title, currentObjective, StringComparison.Ordinal);
        int offset = active >= 0 ? Mathf.Max(0, active - 1) : Mathf.Max(0, all.Length - 2);
        for (int i = 0; i < ticks.Length; i++)
        {
            int index = offset + i - (showInstruction ? 1 : 0);
            bool custom = showInstruction && i == 0;
            bool hasStep = !custom && index >= 0 && index < all.Length;
            ticks[i].gameObject.SetActive(custom || hasStep);
            ticks[i].SetComplete(hasStep && all[index].Complete);
            taskTitles[i].text = custom ? currentObjective : hasStep ? CompactGoal(all[index]) : "";
            taskTitles[i].color = custom || (hasStep && index == active) ? Color.white : LandscapeUI.Muted;
            bool counter = hasStep && all[index].target > 1;
            taskProgress[i].text = counter ? $"{Mathf.Min(all[index].progress, all[index].target)}/{all[index].target}" : "";
            taskTitles[i].rectTransform.sizeDelta = new Vector2(PanelWidth - (counter ? 99 : 54), 38);
            if (compactRail) compactRail.SetRow(i, !(custom || hasStep) ? HooliganManager.UIKit.Wp15.Wp15GoalState.None : hasStep && all[index].Complete ? HooliganManager.UIKit.Wp15.Wp15GoalState.Done : custom || index == active ? HooliganManager.UIKit.Wp15.Wp15GoalState.Current : HooliganManager.UIKit.Wp15.Wp15GoalState.Pending,
                counter ? Mathf.Min(all[index].progress, all[index].target) : 0, counter ? all[index].target : 0);
        }
    }

    static string CompactGoal(CampaignMissions.Step step)
    {
        if (!CityGameplay.HomeMode) return step.title;
        return step.id switch
        {
            "orientation" => "Learn crew controls",
            "homebuild" => "Build headquarters",
            "turf" => "Take a street corner",
            "crew" => "Grow the firm to 6",
            "hold" => "Hold 2 corners",
            "repel" => "Repel 3 raids",
            "training" => "Train your crew",
            "matchday" => "Survive a Matchday",
            "defence" => "Defend headquarters",
            _ => step.title
        };
    }

    void RefreshCrew()
    {
        selected.Clear();
        var selection = AgentSelectionManager.instance;
        if (selection)
            foreach (var member in selection.SelectedAgents)
                if (member && member.IsAlive) selected.Add(member);

        squadTitle.text = $"SELECTED SQUAD ({selected.Count})";
        emptyCrew.gameObject.SetActive(selected.Count == 0);
        deselect.interactable = orders.interactable = selected.Count > 0;

        float newsBottom = ReferenceHudSkin.NewsTop +
            (CityNewsFeed.Instance && !CityNewsFeed.Instance.ExpandedInRail ? ReferenceHudSkin.HeaderHeight : ReferenceHudSkin.NewsHeight);
        var top = new Vector2(ReferenceHudSkin.RailX + SquadWidth, -newsBottom - ReferenceHudSkin.RailGap);
        if (squadPanel.offsetMax != top) squadPanel.offsetMax = top;

        UpdatePortraitAssignments();

        portraits.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, selected.Count * CrewRowStep);
        float maxScroll = Mathf.Max(0, portraits.rect.height - crewScroll.viewport.rect.height);
        if (portraits.anchoredPosition.y > maxScroll)
            portraits.anchoredPosition = new Vector2(0, maxScroll);
        RebindVisibleRows();
    }

    void RebindVisibleRows()
    {
        if (!crewScroll || !portraits) return;
        int first = Mathf.Clamp(Mathf.FloorToInt(portraits.anchoredPosition.y / CrewRowStep), 0, selected.Count);
        int needed = Mathf.Min(selected.Count - first, Mathf.CeilToInt(crewScroll.viewport.rect.height / CrewRowStep) + 1);
        while (tiles.Count < needed) tiles.Add(new CrewTile(portraits, tiles.Count));
        for (int i = 0; i < tiles.Count; i++)
        {
            var tile = tiles[i];
            tile.Rect.gameObject.SetActive(i < needed);
            if (i >= needed) continue;
            int index = first + i;
            var actor = selected[index];
            tile.Rect.anchoredPosition = new Vector2(1, -index * CrewRowStep);
            tile.Bind(actor, Faces, FaceCrop(actor.Data));
        }
    }

    /// <summary>24 Dec: the unit's rendered head-and-shoulders portrait (CharacterPortraitRegistry; police registry for a police player), or null.</summary>
    public static Sprite PortraitOf(AgentController member)
    {
        if (!member) return null;
        var own = UnitPortraits.For(member); if (own) return own;   // 24 Dec: the portrait of the body this unit really wears
        var reg = BattleManager.instance ? BattleManager.instance.portraitRegistry : null;
        Sprite s = reg ? reg.GetPortrait(member.modelPrefab) ?? (member.Data != null ? reg.GetPortraitByIndex(member.Data.PortraitIndex) : null) : null;
        if (!s && GameManager.IsPolicePlayer) { var pr = PoliceManager.instance ? PoliceManager.instance.policeRegistry : null; var ot = pr ? pr.officerTypes : null; if (ot) s = ot.GetPortrait(member.modelPrefab) ?? (member.Data != null ? ot.GetPortraitByIndex(member.Data.PortraitIndex) : null); }
        return s;
    }
    static HooliganManager.UIKit.Wp15.Wp15PortraitTeam PortraitTeam => GameManager.IsPolicePlayer ? HooliganManager.UIKit.Wp15.Wp15PortraitTeam.Police : HooliganManager.UIKit.Wp15.Wp15PortraitTeam.Crew;

    Rect FaceCrop(AgentData member)
    {
        var crest = Crest;
        if (crest) { var r = crest.textureRect; float w = crest.texture.width, h = crest.texture.height; return new Rect(r.x / w, r.y / h, r.width / w, r.height / h); }
        if (Faces == newCityFaces && newCityFaces && member != null)
        {
            int cell = NewCityHooligan.PortraitSlot(member.AgentName);
            if (cell >= 0) return new Rect(cell % 4 * .25f + .002f, (3 - cell / 4) * .25f + .002f, .246f, .246f);
        }
        int face = profileSlots.TryGetValue(member, out int slot) ? slot : 0;
        return new Rect(face % 4 * .25f + .004f, (3 - face / 4) * .25f + .025f, .242f, .219f);
    }

    public void SetPortrait(RawImage image, AgentData member)
    {
        image.texture = Faces;
        image.uvRect = FaceCrop(member);
        image.raycastTarget = false;
        image.enabled = image.texture;
    }

    public void UpdatePortraitAssignments()
    {
        var roster = GameManager.Data.RecruitedAgents;
        profileSlots.Clear();
        ushort used = 0;
        foreach (var member in roster)
        {
            if (member == null || string.IsNullOrWhiteSpace(member.AgentName)) continue;
            int slot = member.AgentName.Trim().ToUpperInvariant() switch
            { "BRICK" => 0, "DEX" => 1, "ASH" => 2, "SNAKE" => 3, _ => -1 };
            if (slot < 0 || (used & (1 << slot)) != 0) continue;
            used |= (ushort)(1 << slot);
            profileSlots[member] = slot;
        }
        int next = 4;
        foreach (var member in roster)
        {
            if (member == null || profileSlots.ContainsKey(member)) continue;
            if (used != ushort.MaxValue)
            {
                while ((used & (1 << next)) != 0) next = (next + 1) % 16;
                used |= (ushort)(1 << next);
            }
            profileSlots[member] = next;
            next = (next + 1) % 16;
        }
    }

    sealed class CrewTile
    {
        public RectTransform Rect { get; }
        const float MeterWidth = SquadWidth - 111;
        readonly Image portrait, health, stamina;
        readonly RawImage profile;
        readonly TextMeshProUGUI initial, name, hp, energy;
        readonly HooliganManager.UIKit.Wp15.Wp15Rings rings;
        float barW = MeterWidth - 10, barH = 4; Image state; int shownState = -1;   // 23 Dec HUD pass 2: state icon (idle/moving/fighting/retreating)
        readonly HooliganManager.UIKit.Wp15.Wp15PortraitFrame frame;   // 24 Dec theme: rounded team frame around the unit portrait (gameplay only)
        AgentController actor;

        public CrewTile(RectTransform parent, int index)
        {
            var image = LandscapeUI.Panel("SelectedMember" + index, parent, 1, 0, SquadWidth - 32, CrewRowHeight, true);
            image.color = new Color32(6, 19, 28, 255);
            image.GetComponent<Outline>().effectColor = new Color(.33f, .42f, .49f, .66f);
            Rect = image.rectTransform;
            var button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            LandscapeUI.Colors(button);
            button.onClick.AddListener(() =>
            {
                AgentSelectionManager.ConsumeUiPointer();
                if (actor) CrewTrackingSystem.FocusMember(actor);
            });
            portrait = LandscapeUI.Image("MemberPortrait", Rect, 4, 3, 64, 56, null, Color.white, true);
            profile = LandscapeUI.Rect("MemberProfile", Rect, 4, 3, 64, 56).gameObject.AddComponent<RawImage>();
            profile.raycastTarget = false;
            initial = LandscapeUI.Text("Initial", Rect, "", 4, 3, 64, 56, 28, LandscapeUI.Muted, true,
                TextAlignmentOptions.Center);
            if (HooliganManager.UIKit.Wp15.Wp15PortraitFrame.Use)
                frame = HooliganManager.UIKit.Wp15.Wp15PortraitFrame.Build(LandscapeUI.Rect("PortraitFrame", Rect, 5, 4, 56, 54), PortraitTeam);
            name = LandscapeUI.Text("MemberName", Rect, "", 77, 1, MeterWidth, 19, 19, Color.white, true);
            ReferenceHudSkin.Type(name);
            LandscapeUI.FitBoxed(name, 16);
            hp = LandscapeUI.Text("HealthStatus", Rect, "", 77, 19, MeterWidth, 14, 14, LandscapeUI.White);
            ReferenceHudSkin.Type(hp);
            energy = LandscapeUI.Text("StaminaStatus", Rect, "", 77, 39, MeterWidth, 14, 14, LandscapeUI.White);
            ReferenceHudSkin.Type(energy);
            health = Meter("Health", 33, new Color(.36f,.88f,.23f));
            stamina = Meter("Stamina", 54, new Color(.95f,.75f,.21f));
            if (HooliganManager.UIKit.Wp15.Wp15SimpleHud.Enabled)
            {   // 23 Dec HUD pass 2: name, two mini bars (HP green, STA amber) and a state icon; no text lines
                hp.gameObject.SetActive(false); energy.gameObject.SetActive(false);
                barW = MeterWidth - 52; barH = 7;
                int k = 0;
                foreach (var fill in new[] { health, stamina })
                {
                    var track = (RectTransform)fill.transform.parent;
                    track.sizeDelta = new Vector2(barW, barH); track.anchoredPosition = new Vector2(track.anchoredPosition.x, -(30 + k++ * 13));
                    track.GetComponent<Image>().color = new Color(0, 0, 0, .55f);
                    fill.rectTransform.sizeDelta = new Vector2(barW, barH);
                }
                state = LandscapeUI.Image("StateIcon", Rect, SquadWidth - 32 - 42, 14, 34, 34, HooliganManager.UIKit.Wp15.Wp15Atlas.Icon("guard"), Color.white, false);
                state.preserveAspect = true;
                name.rectTransform.anchoredPosition += new Vector2(0, 4);
            }
        }

        Image Meter(string label, float y, Color color)
        {
            var track = LandscapeUI.Image(label, Rect, 77, y, MeterWidth - 10, 4, null, new Color(.18f, .23f, .25f));
            return LandscapeUI.Image(label + "Fill", track.transform, 0, 0, MeterWidth - 10, 4, null, color);
        }

        public void Bind(AgentController member, Texture2D profileImage, Rect profileCrop)
        {
            if (actor != member)
            {
                actor = member;
                var registry = BattleManager.instance.portraitRegistry;
                portrait.sprite = registry ? registry.GetPortrait(member.modelPrefab) ??
                    registry.GetPortraitByIndex(member.Data.PortraitIndex) : null;
                profile.texture = profileImage;
                profile.uvRect = profileCrop;
                profile.enabled = profileImage;
                portrait.enabled = !profileImage && portrait.sprite;
                name.text = member.Data.AgentName;
                initial.text = string.IsNullOrWhiteSpace(name.text) ? "?" : name.text.Substring(0, 1).ToUpperInvariant();
                initial.enabled = !profileImage && !portrait.sprite;
                if (frame)
                {
                    var face = PortraitOf(member); if (!face) face = portrait.sprite;   // his own avatar first, the old registry picture only as a fallback
                    frame.Set(face, HooliganManager.UIKit.Wp15.Wp15Atlas.Icon(GameManager.IsPolicePlayer ? "helmet" : "crest"));
                    portrait.enabled = profile.enabled = initial.enabled = false;
                }
            }
            float staminaRatio = Mathf.Clamp01(member.Data.Stamina / Mathf.Max(1, member.Data.MaxStamina));
            hp.SetText("Health   {0:0}/{1:0}", member.CurrentHp, member.Data.MaxHp);
            energy.SetText("Stamina   {0:0}%", 100 * staminaRatio);
            health.rectTransform.sizeDelta = new Vector2(barW * Mathf.Clamp01(member.CurrentHp / Mathf.Max(1, member.Data.MaxHp)), barH);
            stamina.rectTransform.sizeDelta = new Vector2(barW * staminaRatio, barH);
            if (state && (int)member.CurrentState != shownState)
            {
                shownState = (int)member.CurrentState;
                var s = member.CurrentState;
                state.sprite = HooliganManager.UIKit.Wp15.Wp15Atlas.Icon(s == AgentController.State.MovingToPoint ? "move" : s == AgentController.State.AutoAttacking ? "attack" : s == AgentController.State.Retreating ? "retreat" : s == AgentController.State.Dead ? "medkit" : "guard");
                state.color = s == AgentController.State.AutoAttacking ? HooliganManager.UIKit.Wp15.Wp15SimpleHud.Bad : s == AgentController.State.MovingToPoint ? HooliganManager.UIKit.Wp15.Wp15SimpleHud.Good : s == AgentController.State.Retreating ? HooliganManager.UIKit.Wp15.Wp15SimpleHud.Warn : HooliganManager.UIKit.Wp15.Wp15SimpleHud.Dim;
            }
            if (rings) rings.Set(member.CurrentHp / Mathf.Max(1f, member.Data.MaxHp), staminaRatio);
            if (frame) frame.SetSelected(CrewTrackingSystem.TrackedMember == member);
        }
    }
}

sealed class ReferenceStatusBar
{
    static readonly Color Ink = new Color32(3, 16, 25, 255);
    static readonly Color Rule = new Color32(33, 50, 62, 255);
    static readonly Color Amber = new Color32(255, 183, 49, 255);
    readonly TextMeshProUGUI cash, income, crew, reputation, morale, heat, matchday;
    readonly Image heatFill;
    int lastCash = int.MinValue, lastRep = int.MinValue, lastHeat = int.MinValue; float cashCountUntil, repCountUntil;   // HUD juice: count + bump

    public ReferenceStatusBar(RectTransform top)
    {
        LandscapeUI.Place(top, 12, 8, 1576, 67);
        top.anchorMax = Vector2.one;
        top.sizeDelta = new Vector2(-24, 67);
        top.GetComponent<Image>().color = Ink;
        top.GetComponent<Outline>().effectColor = new Color32(111, 131, 142, 255);
        foreach (var name in new[] { "Place", "Sub", "Resources", "Pause" })
            top.Find(name).gameObject.SetActive(false);

        var brand = top.Find("Base").GetComponent<Button>();
        StyleButton(brand, 0, .194f);
        ReferenceHudSkin.StatusIcon(brand.transform, 0, 10, 11, 46);
        Label(brand.transform, "GameTitle", "HOOLIGAN MANAGER", 61, 0, 234, 67, 23, Color.white, true);

        var status = LandscapeUI.Rect("StatusFields", top, 0, 0, 0, 0);
        LandscapeUI.Stretch(status);
        status.SetAsFirstSibling();
        var funds = Cell(status, "Cash", .194f, .326f, 1);
        cash = Label(funds, "Balance", "", 54, 6, 140, 30, 23, Color.white, true);
        income = Label(funds, "Income", "", 54, 34, 140, 25, 17, LandscapeUI.Green, true);
        crew = Field(status, "Crew", .326f, .422f, 2, Color.white, 94);
        reputation = Field(status, "Reputation", .422f, .546f, 3, Color.white, 128);
        morale = Field(status, "Morale", .546f, .652f, 4, Amber, 108);

        var police = Cell(status, "PoliceHeat", .652f, .800f, 5);
        Label(police, "Title", "Police Heat", 51, 4, 109, 29, 20, Color.white, true);
        heat = Label(police, "Value", "", 168, 4, 53, 29, 19, Color.white, true);
        heat.alignment = TextAlignmentOptions.Right;
        var track = LandscapeUI.Image("HeatTrack", police, 52, 41, 162, 11, null, new Color32(36, 51, 64, 255));
        heatFill = LandscapeUI.Image("HeatFill", track.transform, 0, 0, 0, 11, null, Amber);
        for (int i = 1; i < 5; i++)
            LandscapeUI.Image("MeterDivision" + i, track.transform, i * 32.4f - 1, 0, 2, 11, null, Ink);

        var fixture = Cell(status, "Matchday", .800f, .94f, 6);
        Label(fixture, "Title", "Matchday", 51, 4, 140, 29, 20, Color.white, true);
        matchday = Label(fixture, "Value", "", 51, 31, 160, 28, 18, Amber, true);

        var menu = top.Find("Manage").GetComponent<Button>();
        StyleButton(menu, .94f, 1);
        var menuIcon = ReferenceHudSkin.StatusIcon(menu.transform, 7, 0, 0, 46).rectTransform;
        menuIcon.anchorMin = menuIcon.anchorMax = menuIcon.pivot = Vector2.one * .5f;
        menuIcon.anchoredPosition = Vector2.zero;
    }

    static RectTransform Cell(RectTransform parent, string name, float from, float to, int icon)
    {
        var cell = LandscapeUI.Rect(name, parent, 0, 0, 0, 0);
        StretchCell(cell, from, to);
        LandscapeUI.Image("Separator", cell, 0, 8, 1.5f, 51, null, Rule);
        ReferenceHudSkin.StatusIcon(cell, icon, 8, 12, 43);
        return cell;
    }

    static TextMeshProUGUI Field(RectTransform parent, string name, float from, float to, int icon, Color valueColor, float width)
    {
        var cell = Cell(parent, name, from, to, icon);
        Label(cell, "Title", name, 51, 4, width, 29, 20, Color.white, true);
        return Label(cell, "Value", "", 51, 31, width, 28, 19, valueColor, true);
    }

    static TextMeshProUGUI Label(Transform parent, string name, string value, float x,float y,float w,float h,float size,Color color,bool bold)
    {
        var label = LandscapeUI.Text(name, parent, value, x, y, w, h, size, color, bold);
        label.fontSizeMin = size * .8f;
        ReferenceHudSkin.Type(label);
        LandscapeUI.FitBoxed(label, size * .8f);
        return label;
    }

    static void StyleButton(Button button, float from, float to)
    {
        StretchCell((RectTransform)button.transform, from, to);
        ((Image)button.targetGraphic).color = Color.clear;
        button.transform.Find("Label").gameObject.SetActive(false);
    }

    static void StretchCell(RectTransform cell, float from, float to)
    {
        cell.anchorMin = new Vector2(from, 0);
        cell.anchorMax = new Vector2(to, 1);
        cell.offsetMin = cell.offsetMax = Vector2.zero;
    }

    public void Refresh(PlayerData data)
    {
        // HUD juice: money / rep count to the new value and bump (no text writes while the count runs)
        int money = data.Money, rep = data.Reputation; float now = Time.unscaledTime;
        if (lastCash != int.MinValue && money != lastCash && !HooliganManager.UIKit.Wp15.Wp15Motion.Reduced)
        {
            HooliganManager.UIKit.Wp15.Wp15Motion.CountUp(cash, lastCash, money, .6f, 0f, "£{0:0}");
            HooliganManager.UIKit.Wp15.Wp15Motion.Punch(cash.rectTransform, money > lastCash ? 1.2f : 1.1f, .22f); cashCountUntil = now + .65f;
        }
        lastCash = money;
        if (now >= cashCountUntil) cash.text = $"£{money:N0}";
        // RTS economy readout: protection money per minute from held corners, else the supply stock.
        int perMinute = StreetTurfDirector.Instance ? StreetTurfDirector.Instance.IncomePerMinute : 0;
        income.text = perMinute > 0 ? $"+£{perMinute}/min · {data.CitySupplies:N0} sup" : $"{data.CitySupplies:N0} supplies";
        var battle = BattleManager.instance;
        crew.text = battle ? $"{battle.PlayerAgents.Count(member => member && member.IsAlive)} / {battle.maxPlayerAgents}" : "—";
        if (lastRep != int.MinValue && rep != lastRep && !HooliganManager.UIKit.Wp15.Wp15Motion.Reduced)
        {
            HooliganManager.UIKit.Wp15.Wp15Motion.CountUp(reputation, lastRep, rep, .6f, 0f, "{0:0}");
            HooliganManager.UIKit.Wp15.Wp15Motion.Punch(reputation.rectTransform, 1.2f, .22f); repCountUntil = now + .65f;
        }
        lastRep = rep;
        if (now >= repCountUntil) reputation.text = rep.ToString("N0");
        morale.text = $"{Mathf.Clamp(data.FanMorale, 0, 100)}%";
        heat.text = $"{data.PoliceHeat} / 10";
        heatFill.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, Mathf.Clamp01(data.PoliceHeat / 10f) * 162);
        heatFill.color = data.PoliceHeat >= 7 ? new Color32(230, 72, 49, 255) : Amber;
        if (lastHeat != data.PoliceHeat)
        {   // HUD juice: heat bumps when it rises; at 7 / 10 (70 %) and above the red bar pulses
            if (lastHeat != int.MinValue && data.PoliceHeat > lastHeat) HooliganManager.UIKit.Wp15.Wp15Motion.Punch(heat.rectTransform, 1.2f, .22f);
            lastHeat = data.PoliceHeat;
            var pulse = heatFill.GetComponent<HooliganManager.UIKit.Wp15.Wp15Pulse>();
            if (!pulse && data.PoliceHeat >= 7) { pulse = heatFill.gameObject.AddComponent<HooliganManager.UIKit.Wp15.Wp15Pulse>(); pulse.amount = .1f; pulse.speed = 5f; }
            if (pulse) pulse.enabled = data.PoliceHeat >= 7;
        }
        var stadium = StadiumMatchdayActivity.Instance;
        if (stadium && stadium.HasStarted)
            matchday.text = stadium.IsAftermath ? "AFTERMATH" : "TODAY";
        else if (stadium && CityGameplay.HomeMode && stadium.WaitingForHeadquarters)
            matchday.text = "AFTER HQ";
        else if (stadium && CityGameplay.HomeMode && stadium.SecondsUntilAutomaticMatchday >= 0)
        {
            int seconds = Mathf.CeilToInt(stadium.SecondsUntilAutomaticMatchday);
            matchday.text = $"IN {seconds / 60}:{seconds % 60:00}";
        }
        else
            matchday.text = $"DAY {Mathf.Max(1, data.MatchDay)}";
    }
}

public static class ReferenceHudSkin
{
    public const int RailX = 14;
    public const int RailWidth = 265;
    public const int SquadWidth = 308;
    public const int RailGap = 5;
    public const int ObjectiveTop = 84;
    public const int ObjectiveHeight = 244;
    public const int HeaderHeight = 38;
    public const int NewsTop = ObjectiveTop + ObjectiveHeight + RailGap;
    public const int NewsHeight = 243;
    public const int SquadTop = NewsTop + NewsHeight + RailGap;
    static Sprite round, railFrame;
    static Texture2D cardArt, commandArt, statusIcons;
    static TMP_FontAsset hudFont;

    public static void Type(TextMeshProUGUI text)
    {
        if (!hudFont) hudFont = Resources.Load<TMP_FontAsset>("Fonts & Materials/LiberationSans SDF");
        if (hudFont) text.font = hudFont;
    }

    public static RawImage StatusIcon(Transform parent, int index, float x, float y, float size)
    {
        if (!statusIcons) statusIcons = Resources.Load<Texture2D>("M2Presentation/ReferenceStatusIcons");
        var icon = LandscapeUI.Rect("Icon", parent, x, y, size, size).gameObject.AddComponent<RawImage>();
        icon.texture = statusIcons;
        SetStatusIcon(icon, index);
        icon.raycastTarget = false;
        icon.enabled = statusIcons;
        return icon;
    }

    public static void SetStatusIcon(RawImage icon, int index)
        => icon.uvRect = new Rect(index / 11f, 0, 1 / 11f, 1);

    // 24 Dec theme "Floodlit Night": the HUD cards, rail and headers use the menus' navy glass (steel glass on Police), layout unchanged.
    static Sprite GlassPanel => HooliganManager.UIKit.Wp15.Wp15Glass.Panel(HooliganManager.NewCity.Police.PoliceMode.Active);
    static bool UseGlass(Image image)
    {
        var glass = GlassPanel; if (!glass) return false;
        image.sprite = glass; image.type = Image.Type.Sliced; image.pixelsPerUnitMultiplier = 2f; image.color = Color.white;
        var outline = image.GetComponent<Outline>(); if (outline) outline.enabled = false;
        return true;
    }

    public static void RailFrame(Image image)
    {
        if (UseGlass(image)) return;
        if (!railFrame)
        {
            var texture = Resources.Load<Texture2D>("M2Presentation/ReferenceRailFrame");
            if (texture) railFrame = Sprite.Create(texture, new Rect(0,0,texture.width,texture.height),
                Vector2.one * .5f, 100, 0, SpriteMeshType.FullRect, Vector4.one * 7);
        }
        image.sprite = railFrame;
        image.type = railFrame ? Image.Type.Sliced : Image.Type.Simple;
        image.pixelsPerUnitMultiplier = .67f;
        image.color = railFrame ? Color.white : new Color32(6,19,32,255);
        var outline = image.GetComponent<Outline>();
        if (outline) outline.enabled = false;
    }
    static Sprite Rounded
    {
        get
        {
            if (round) return round;
            const int size = 40;
            const float radius = 8f;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            texture.name = "HUD rounded mask";
            texture.wrapMode = TextureWrapMode.Clamp;
            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = Mathf.Max(Mathf.Abs(x + .5f - size / 2f) - (size / 2f - radius), 0);
                float dy = Mathf.Max(Mathf.Abs(y + .5f - size / 2f) - (size / 2f - radius), 0);
                pixels[y * size + x] = new Color(1, 1, 1, Mathf.Clamp01(radius + .5f - Mathf.Sqrt(dx * dx + dy * dy)));
            }
            texture.SetPixels(pixels);
            texture.Apply(false, true);
            round = Sprite.Create(texture, new Rect(0, 0, size, size), Vector2.one * .5f, 100,
                0, SpriteMeshType.FullRect, Vector4.one * 10);
            return round;
        }
    }

    public static void Card(Image image)
    {
        if (UseGlass(image)) return;
        cardArt ??= Resources.Load<Texture2D>("M2Presentation/HudCardSurface");
        Skin(image, cardArt, Color.white, new Color(.035f, .065f, .09f, .99f), new Color(.60f, .70f, .73f, .94f));
    }

    public static void Header(RectTransform card, float height)
    {
        if (GlassPanel)
        {   // glass: a faint header wash and a gold hairline under it
            var wash = LandscapeUI.Image("HeaderSurface", card, 2, 2, card.rect.width - 4, height - 2, null, new Color(1, 1, 1, .04f));
            wash.transform.SetAsFirstSibling(); wash.raycastTarget = false;
            var gold = HooliganManager.UIKit.Wp15.Wp15Glass.Gold;
            var line = LandscapeUI.Image("HeaderRule", card, 10, height, card.rect.width - 20, 1.5f, null, new Color(gold.r, gold.g, gold.b, .4f));
            line.transform.SetSiblingIndex(1); line.raycastTarget = false;
            return;
        }
        var header = LandscapeUI.Image("HeaderSurface", card, 2, 2, card.rect.width - 4, height - 2,
            null, new Color32(12,24,36,255));
        header.transform.SetAsFirstSibling();
        var rule = LandscapeUI.Image("HeaderRule", card, 2, height, card.rect.width - 4, 1.5f,
            null, new Color32(84,102,113,255));
        rule.transform.SetSiblingIndex(1);
    }

    public static void Command(Button button, Color color)
    {
        if (GlassPanel && button.targetGraphic is Image face)
        {   // the kit button family (role colour kept: green / blue / red / gold, neutral = glass)
            face.color = color; HooliganManager.UIKit.Wp15.Wp15HudSkin.KitButton(face, ((RectTransform)face.transform).rect.height);
            var p = button.GetComponent<LandscapeButtonPolish>(); if (p) p.enabled = false;
            return;
        }
        commandArt ??= Resources.Load<Texture2D>("M2Presentation/CommandSurface");
        var surface = Skin((Image)button.targetGraphic, commandArt, color, color, new Color(.70f, .75f, .72f, .72f));
        if (surface) button.targetGraphic = surface;
        var polish = button.GetComponent<LandscapeButtonPolish>();
        if (polish) polish.enabled = false;
    }

    static RawImage Skin(Image image, Texture2D material, Color tint, Color fallback, Color edge)
    {
        image.sprite = Rounded;
        image.type = Image.Type.Sliced;
        image.color = material ? Color.white : fallback;
        var outline = image.GetComponent<Outline>();
        if (!outline) outline = image.gameObject.AddComponent<Outline>();
        outline.effectColor = edge;
        outline.effectDistance = new Vector2(1, -1);
        if (!material) return null;
        var mask = image.gameObject.AddComponent<Mask>();
        mask.showMaskGraphic = false;
        var surface = LandscapeUI.Rect("Surface", image.transform, 0, 0, 0, 0).gameObject.AddComponent<RawImage>();
        LandscapeUI.Stretch(surface.rectTransform);
        surface.texture = material;
        surface.color = tint;
        surface.raycastTarget = false;
        // Cover the hidden mask with a visible edge that responds to the same corners.
        var rim = LandscapeUI.Image("Rim", image.transform, 0, 0, 0, 0, Rounded, edge);
        LandscapeUI.Stretch(rim.rectTransform);
        rim.type = Image.Type.Sliced;
        rim.fillCenter = false;
        rim.pixelsPerUnitMultiplier = 5;
        rim.transform.SetAsFirstSibling();
        surface.transform.SetAsFirstSibling();
        return surface;
    }
}


[RequireComponent(typeof(CanvasRenderer))]
public sealed class ReferenceObjectiveTick:MaskableGraphic
{
    bool complete;
    public void SetComplete(bool value){if(complete==value)return;complete=value;SetVerticesDirty();}
    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        var rect=rectTransform.rect;
        var color=complete?new Color(.38f, .94f, .50f):LandscapeUI.Muted;
        var min=rect.min+Vector2.one*1.4f;
        var max=rect.max-Vector2.one*1.4f;
        var upperLeft=new Vector2(min.x,max.y);
        var lowerRight=new Vector2(max.x,min.y);
        Stroke(vh,min,upperLeft,color,1.8f);
        Stroke(vh,upperLeft,max,color,1.8f);
        Stroke(vh,max,lowerRight,color,1.8f);
        Stroke(vh,lowerRight,min,color,1.8f);
        if(complete)
        {
            var corner=rect.min+new Vector2(7,5);
            Stroke(vh,rect.min+new Vector2(4,8),corner,color,2.6f);
            Stroke(vh,corner,rect.min+new Vector2(14,14),color,2.6f);
        }
    }
    public static void Stroke(VertexHelper vh,Vector2 a,Vector2 b,Color c,float width)
    {var n=new Vector2(-(b-a).y,(b-a).x).normalized*width*.5f;int i=vh.currentVertCount;vh.AddVert(a+n,c,Vector2.zero);vh.AddVert(b+n,c,Vector2.zero);vh.AddVert(b-n,c,Vector2.zero);vh.AddVert(a-n,c,Vector2.zero);vh.AddTriangle(i,i+1,i+2);vh.AddTriangle(i,i+2,i+3);}
}

[RequireComponent(typeof(CanvasRenderer))]
public sealed class ReferenceCommandGlyph:MaskableGraphic
{
    public int Command;
    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();var o=rectTransform.rect.min;var c=new Color(.87f,.91f,.74f);
        void L(float ax,float ay,float bx,float by)=>ReferenceObjectiveTick.Stroke(vh,o+new Vector2(ax,ay),o+new Vector2(bx,by),c,2.6f);
        if(Command==0)
        {
            L(16,3,7,15); L(7,15,6,22); L(6,22,10,28); L(10,28,16,30);
            L(16,30,22,28); L(22,28,26,22); L(26,22,25,15); L(25,15,16,3);
            L(13,21,16,24); L(16,24,19,21); L(19,21,16,18); L(16,18,13,21);
        }
        else if(Command==1){L(4,4,28,28);L(4,28,28,4);L(4,11,11,4);L(21,4,28,11);}
        else if(Command==2){L(5,28,27,28);L(5,28,7,11);L(27,28,25,11);L(7,11,16,3);L(25,11,16,3);}
        else if(Command==3){L(4,8,4,25);L(4,25,12,25);L(12,25,12,8);L(20,8,20,25);L(20,25,28,25);L(28,25,28,8);L(12,17,20,17);L(4,8,12,8);L(20,8,28,8);}
        else if(Command==5){L(6,6,26,6);L(26,6,26,26);L(26,26,6,26);L(6,26,6,6);}
        else if(Command==6){L(5,10,27,10);L(27,10,27,25);L(27,25,5,25);L(5,25,5,10);L(10,10,8,4);L(8,4,15,10);} // TALK: speech bubble (police story)
        else{L(5,18,27,18);L(27,18,27,6);L(5,18,14,27);L(5,18,14,9);}
    }
}
