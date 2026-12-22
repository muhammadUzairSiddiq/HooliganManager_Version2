#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>Real mode entry, earned Away gate and raycastable stadium gameplay controls.</summary>
[InitializeOnLoad]
public static class ModeWorldMatchdayPlaytest
{
    const string Key="HM.ModeWorldMatchday";
    static bool EscortOnly=>SessionState.GetBool(Key+".escortOnly",false);
    static bool AutomaticOnly=>SessionState.GetBool(Key+".automaticOnly",false);
    static bool AwayOnly=>SessionState.GetBool(Key+".awayOnly",false);
    static string Save=>AwayOnly?"Artifacts/Recovery/away-matchday-save.json":AutomaticOnly?"Artifacts/Recovery/automatic-matchday-save.json":
        EscortOnly?"Artifacts/Recovery/matchday-escort-save.json":"Artifacts/Recovery/matchday-street-save.json";
    static string Report=>AwayOnly?"Artifacts/Recovery/away-matchday-playtest.txt":AutomaticOnly?"Artifacts/Recovery/automatic-matchday-playtest.txt":
        EscortOnly?"Artifacts/Recovery/matchday-escort-playtest.txt":"Artifacts/Recovery/matchday-street-playtest.txt";
    static readonly List<string> rows=new List<string>(),errors=new List<string>();
    static bool running,finished;static double deadline;
    static ModeWorldMatchdayPlaytest()
    {
        EditorApplication.playModeStateChanged+=Changed;EditorApplication.update+=Tick;
        if(SessionState.GetBool(Key,false))SaveDataInLocal.EditorSaveOverride=Path.GetFullPath(Save);
    }
    [MenuItem("Hooligan/Recovery/Run mode and world Matchday checks")]
    public static void Begin()=>Begin(false);
    public static void BeginEscort()=>Begin(true);
    public static void BeginAutomatic()=>Begin(false,true);
    public static void BeginAway()=>Begin(false,false,true);
    static void Begin(bool escortOnly,bool automaticOnly=false,bool awayOnly=false)
    {
        if(EditorApplication.isPlaying||SceneManager.GetActiveScene().isDirty)throw new InvalidOperationException("Start from a saved edit scene.");
        SessionState.SetBool(Key+".escortOnly",escortOnly);
        SessionState.SetBool(Key+".automaticOnly",automaticOnly);
        SessionState.SetBool(Key+".awayOnly",awayOnly);
        Directory.CreateDirectory("Artifacts/Recovery");
        SessionState.SetString(Key+".scene",SceneManager.GetActiveScene().path);SessionState.SetString(Key+".override",SaveDataInLocal.EditorSaveOverride??"");
        SessionState.SetInt(Key+".marker",PlayerPrefs.GetInt(GameCacheBootstrap.InstallMarkerKey,-1));PlayerPrefs.SetInt(GameCacheBootstrap.InstallMarkerKey,1);
        SessionState.SetInt(Key+".news",PlayerPrefs.GetInt(CityNewsFeed.ExpandedPreferenceKey,-1));
        SaveDataInLocal.EditorSaveOverride=Path.GetFullPath(Save);
        var data=new PlayerData{PlayerName="Mode/world QA",Money=7777,Fans=3,AcceptedPrivacyPolicy=true};RecoveryProgression.Begin(data);data.FirstSessionCoachHidden=true;
        if(awayOnly)
        {
            // A Home-cleared firm of five ordinary members (production health) going to Riverside.
            foreach(var name in new[]{"Brick","Dex","Ash","Kel","Robbo"})data.RecruitedAgents.Add(new AgentData(name,hp:100,speed:2.5f));
            data.CompletedCampaignMissions=new List<int>{1};data.CurrentLevel=2;
            data.SelectedAwayAgentIds=data.RecruitedAgents.Select(m=>m.AgentId).ToList();data.DeploymentSelectionCustomized=true;
        }
        else foreach(var name in new[]{"Brick","Dex","Ash"})data.RecruitedAgents.Add(new AgentData(name,hp:1000,speed:2.5f));
        SaveDataInLocal.DataSave(data);SessionState.SetBool(Key,true);File.WriteAllText(Report,"RUNNING "+DateTime.UtcNow.ToString("O"));
        EditorSceneManager.OpenScene("Assets/Scenes/MainMenu.unity");EditorApplication.isPlaying=true;
    }
    static void Changed(PlayModeStateChange state)
    {
        if(!SessionState.GetBool(Key,false))return;
        if(state==PlayModeStateChange.EnteredPlayMode){rows.Clear();errors.Clear();Application.logMessageReceived+=Log;running=finished=false;deadline=EditorApplication.timeSinceStartup+600;}
        if(state==PlayModeStateChange.EnteredEditMode)
        {
            Application.logMessageReceived-=Log;SessionState.SetBool(Key,false);SessionState.SetBool(Key+".escortOnly",false);
            SessionState.SetBool(Key+".automaticOnly",false);SessionState.SetBool(Key+".awayOnly",false);
            SaveDataInLocal.EditorSaveOverride=SessionState.GetString(Key+".override","");
            RestorePref(GameCacheBootstrap.InstallMarkerKey,".marker");RestorePref(CityNewsFeed.ExpandedPreferenceKey,".news");
            var scene=SessionState.GetString(Key+".scene","");if(!string.IsNullOrEmpty(scene)&&SceneManager.GetActiveScene().path!=scene)EditorSceneManager.OpenScene(scene);
        }
    }
    static void RestorePref(string pref,string key){int value=SessionState.GetInt(Key+key,-1);if(value<0)PlayerPrefs.DeleteKey(pref);else PlayerPrefs.SetInt(pref,value);}
    static void Log(string text,string stack,LogType type){if((type==LogType.Exception||type==LogType.Error||type==LogType.Assert)&&errors.Count<8)errors.Add(text);}
    static void Tick()
    {
        if(!SessionState.GetBool(Key,false)||!EditorApplication.isPlaying||finished)return;
        if(EditorApplication.timeSinceStartup>deadline){Finish("Watchdog expired.");return;}
        if(running||!UnityEngine.Object.FindAnyObjectByType<LandscapeFrontEnd>())return;running=true;
        var host=new GameObject("Isolated mode/world review");UnityEngine.Object.DontDestroyOnLoad(host);host.AddComponent<ModeWorldTestRunner>().StartCoroutine(Observe(Run()));
    }
    static IEnumerator Observe(IEnumerator test)
    {while(true){bool more;object next=null;try{more=test.MoveNext();if(more)next=test.Current;}catch(Exception e){Finish(e.ToString());yield break;}if(!more){Finish(null);yield break;}yield return next;}}
    static void Check(bool value,string label){rows.Add((value?"PASS ":"FAIL ")+label);RecoveryReport.WriteLines(Report,rows);}
    static void Finish(string error)
    {
        if(finished)return;finished=true;if(error!=null)rows.Add("FAIL "+error);
        Application.logMessageReceived-=Log;Check(errors.Count==0,"No runtime errors during mode/world checks: "+string.Join(" | ",errors));
        rows.Add($"RESULT {rows.Count(r=>r.StartsWith("PASS "))} passed, {rows.Count(r=>r.StartsWith("FAIL "))} failed");
        rows.Add(AutomaticOnly?
            "Isolated Editor campaign. The active clock is accelerated for two automatic fixtures. The guide is positioned near the guard post for a real walking order. No device certification.":
            "Isolated editor campaign. Readiness and prerequisite chapter steps are seeded only in disposable data. Native Unity UI, road queues, police contact, supporter gate flow, Away fare, extraction and mode isolation. Crew are positioned on the baked NavMesh for focused interactions. No natural chapter completion or device certification.");
        rows.Add("UTC "+DateTime.UtcNow.ToString("O"));RecoveryReport.WriteLines(Report,rows);
        Time.timeScale=1;if(PoliceCityMode.Active)PoliceCityMode.ExitToMenu();EditorApplication.isPlaying=false;
    }
    static IEnumerator Until(Func<bool> done,float seconds=100){float end=Time.realtimeSinceStartup+seconds;while(!done()&&Time.realtimeSinceStartup<end)yield return null;}
    static Button Mode(string name)
    {
        // M2 mode screen: CHOOSE YOUR SIDE -> HOOLIGAN MODE -> Home/Away cards. Tap the real Hooligan card first.
        var shell=UnityEngine.Object.FindAnyObjectByType<LandscapeFrontEnd>();var modes=shell?shell.transform.Find("ModeSelect"):null;if(!modes)return null;
        var roles=modes.Find("RoleChoices");var firm=modes.Find("HooliganChoices");
        if((name=="HomeTerritory"||name=="AwayTrip")&&roles&&firm&&roles.gameObject.activeInHierarchy&&!firm.gameObject.activeSelf)
            roles.Find("Hooligan")?.GetComponent<Button>()?.onClick.Invoke();
        return modes.GetComponentsInChildren<Button>(true).FirstOrDefault(b=>b.name==name);
    }
    static GameObject Hit(Selectable button,out PointerEventData pointer)
    {
        pointer=null;
        if(!button||!button.gameObject.activeInHierarchy||!button.IsInteractable())return null;
        Canvas.ForceUpdateCanvases();
        var point=GuidedCityTutorial.ScreenRect((RectTransform)button.transform).center;
        pointer=new PointerEventData(EventSystem.current){position=point,button=PointerEventData.InputButton.Left};
        var hits=new List<RaycastResult>();
        EventSystem.current.RaycastAll(pointer,hits);
        var top=hits.FirstOrDefault().gameObject;
        return top&&ExecuteEvents.GetEventHandler<IPointerClickHandler>(top)==button.gameObject?top:null;
    }
    static bool Click(Selectable button)
    {
        var top=Hit(button,out var pointer);
        if(!top)return false;
        ExecuteEvents.ExecuteHierarchy(top,pointer,ExecuteEvents.pointerDownHandler);
        ExecuteEvents.ExecuteHierarchy(top,pointer,ExecuteEvents.pointerUpHandler);
        return ExecuteEvents.ExecuteHierarchy(top,pointer,ExecuteEvents.pointerClickHandler)==button.gameObject;
    }
    static Button Choice(string caption) => HooliganManager.UIKit.ResultModal.FindButton(caption) ?? WorldButtonLayer.ChoiceFrame().GetComponentsInChildren<Button>()
        .FirstOrDefault(button=>button.GetComponentInChildren<TextMeshProUGUI>()?.text==caption);
    static void Warp(AgentController actor,Vector3 position)
    {
        var nav=actor.GetComponent<NavMeshAgent>();
        if(nav&&NavMesh.SamplePosition(position,out var hit,8,nav.areaMask)&&nav.Warp(hit.position))
            actor.TryCommandMoveTo(hit.position,2);
    }
    static IEnumerator Run()
    {
        yield return new WaitForSecondsRealtime(2);SimpleShellLayout.ShowModes();yield return null;
        var data=GameManager.Data;int money=data.Money;var ids=data.RecruitedAgents.Select(a=>a.AgentId).ToArray();
        if(AutomaticOnly){yield return RunAutomaticMatchday();yield break;}
        if(AwayOnly){yield return RunAwayMatchday();yield break;}
        if(EscortOnly)
        {
            LandscapeSceneBuilder.SetGameViewSize("1280x720");
            yield return Until(()=>Hit(Mode("HomeTerritory"),out _),6);
            Check(Click(Mode("HomeTerritory")),"Home opens through its native mode button");
            yield return Until(()=>BattleManager.instance&&BattleManager.instance.BattleActive&&StadiumMatchdayControl.Instance);
            var stadiumControl=StadiumMatchdayControl.Instance;
            if(!stadiumControl){Check(false,"Stadium became available");yield break;}
            StadiumMatchdayActivity.Instance.AutomaticMatchdaysEnabled=false;
            stadiumControl.FocusAndOpen();
            yield return Until(()=>Hit(TutorialAnchor.Find("world.matchday.start"),out _),8);
            Check(Click(TutorialAnchor.Find("world.matchday.start")),"Matchday starts through the stadium action");
            var activity=StadiumMatchdayActivity.Instance;
            yield return Until(()=>activity.HasStarted&&activity.SimulatedGroupCount>0,15);
            yield return TestEscort(activity,BattleManager.instance.PlayerAgents.First());
            GameManager.Save();
            Check(SaveDataInLocal.DataLoad().MatchdayTactics.escortComplete,"Native save persists the completed escort");
            yield break;
        }
        Check(Mode("HomeTerritory")&&Mode("AwayTrip")&&Mode("PlayPolice"),"Three explicit modes are Home, Away and Police");
        Check(Mode("HomeTerritory").IsInteractable()&&Mode("PlayPolice").IsInteractable()&&!Mode("AwayTrip").IsInteractable(),"Fresh Home/Police are available while Away is genuinely locked");
        Check(Mode("AwayTrip").GetComponentInChildren<TextMeshProUGUI>().text.Contains("LOCKED"),"Away has a visible lock and Home requirement");
        Click(Mode("AwayTrip"));yield return null;
        Check(SceneManager.GetActiveScene().name=="MainMenu"&&data.Money==money&&ids.SequenceEqual(data.RecruitedAgents.Select(a=>a.AgentId)),"Tapping locked Away cannot create a new firm or leave the menu");
        Check(!GameManager.instance.EnterAwayMode()&&SceneManager.GetActiveScene().name=="MainMenu"&&!CampaignMissions.HomeCleared(data),"Away launch guard also rejects a direct call before Home unlock");
        if(GamePopup.AnyOpen)GamePopup.Instance.Hide();
        foreach(string size in new[]{"1280x720","2400x1080","1024x768"})
        {
            LandscapeSceneBuilder.SetGameViewSize(size);yield return new WaitForSecondsRealtime(.25f);Canvas.ForceUpdateCanvases();
            Check(new[]{Mode("HomeTerritory"),Mode("AwayTrip"),Mode("PlayPolice")}.All(b=>{var r=GuidedCityTutorial.ScreenRect((RectTransform)b.transform);return r.xMin>=0&&r.yMin>=0&&r.xMax<=Screen.width+1&&r.yMax<=Screen.height+1;}),"Mode choices fit "+size);
            var panel=Mode("HomeTerritory").transform.parent as RectTransform;var dim=panel?panel.Find("Dim") as RectTransform:null;
            // The current menu has no separate "Dim" backdrop; when present it must fill the panel.
            Check((!dim||Mathf.Abs(panel.rect.width-dim.rect.width)<1&&Mathf.Abs(panel.rect.height-dim.rect.height)<1)&&Mathf.Abs(GuidedCityTutorial.ScreenRect((RectTransform)Mode("HomeTerritory").transform).center.x-Screen.width*.5f)<2,"Mode choices centre in the viewport"+(dim?" over a full backdrop":"")+" at "+size);
            ScreenCapture.CaptureScreenshot("Artifacts/Recovery/modes-locked-"+size+".png");yield return null;
        }
        LandscapeSceneBuilder.SetGameViewSize("1280x720");yield return new WaitForSecondsRealtime(.2f);
        Check(Click(Mode("HomeTerritory")),"Home mode receives its actual menu click");
        yield return Until(()=>BattleManager.instance&&BattleManager.instance.BattleActive&&StadiumMatchdayControl.Instance);
        Check(CityGameplay.HomeMode&&data.Money==money&&ids.SequenceEqual(GameManager.Data.RecruitedAgents.Select(a=>a.AgentId)),"Home entry resumes the saved firm without replacing cash or roster");
        if(!StadiumMatchdayControl.Instance){Check(false,"Stadium event button became ready");yield break;}
        foreach(var rivalDirector in UnityEngine.Object.FindObjectsByType<LivingRivalDirector>(FindObjectsSortMode.None))
            rivalDirector.AutomaticDecisionsEnabled=false;
        if(CityTrainSchedule.Instance)CityTrainSchedule.Instance.AutomaticArrivalsEnabled=false;
        var frame=UnityEngine.Object.FindAnyObjectByType<LandscapeBattleHUD>().frame;
        Check(!frame.Find("AwayTrip")&&!frame.Find("MatchdayAccess"),"Stadium control stays in the world UI");
        var control=StadiumMatchdayControl.Instance;
        var owner=StadiumMatchdayActivity.Instance;
        owner.AutomaticMatchdaysEnabled=false;
        var selection=AgentSelectionManager.instance;
        var actor=BattleManager.instance.PlayerAgents.First();
        var camera=Camera.main;
        var rig=CameraPanTouchOnly.Instance;
        var building=UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None)
            .First(r=>RtsBuildingVisibility.IsBuildingName(r.name)&&r.bounds.size.y>6);
        var roadMesh=UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None)
            .First(r=>r.name.StartsWith("road",StringComparison.OrdinalIgnoreCase)&&r.enabled);
        bool roadWasHidden=roadMesh.forceRenderingOff;
        bool buildingWasHidden=building.forceRenderingOff;
        bool colliderWasEnabled=building.GetComponent<Collider>()?.enabled??false;
        rig.enabled=false;
        camera.transform.position=building.bounds.center;
        yield return new WaitForEndOfFrame();
        Check(building.forceRenderingOff&&roadMesh.forceRenderingOff==roadWasHidden,"Camera inside a real building hides only its building mesh");
        camera.transform.position=roadMesh.bounds.center;
        yield return new WaitForEndOfFrame();
        Check(building.forceRenderingOff==buildingWasHidden&&roadMesh.forceRenderingOff==roadWasHidden&&
            (building.GetComponent<Collider>()?.enabled??false)==colliderWasEnabled,"Camera exit restores building rendering and preserves road rendering/collision");
        rig.enabled=true;
        var city=CityGameplay.Instance;
        var director=LivingRivalDirector.Instance;
        var site=CityBusinessSystem.Instance.Sites.OrderBy(shop=>Vector3.Distance(shop.transform.position,city.Home))
            .FirstOrDefault(shop=>director.TryStartShopRaid(shop));
        Check(site,"A real rival raid creates a stock rescue opportunity");
        if(site)
        {
            var venue=CityBusinessLedger.Find(data,site.Definition.id);
            venue.controlled=true;
            var origin=site.transform.position;
            var nav=actor.GetComponent<NavMeshAgent>();
            var path=new NavMeshPath();
            for(int index=0;index<24;index++)
            {
                float angle=index*Mathf.PI/12;
                var point=origin+new Vector3(Mathf.Sin(angle),0,Mathf.Cos(angle))*17;
                if(!NavMesh.SamplePosition(point,out var hit,3,nav.areaMask)||
                    CityBusinessSystem.HorizontalDistance(origin,hit.position)<=12.3f||
                    !NavMesh.CalculatePath(hit.position,city.Home,nav.areaMask,path)||path.status!=NavMeshPathStatus.PathComplete)continue;
                nav.Warp(hit.position);
                break;
            }
            selection.DeselectAll();selection.Select(actor);
            site.OpenInteraction();yield return new WaitForSecondsRealtime(.25f);
            var rescue=WorldButtonLayer.MissionFrame().GetComponentsInChildren<Button>()
                .FirstOrDefault(button=>button.GetComponentInChildren<TextMeshProUGUI>()?.text.StartsWith("RESCUE STOCK")==true);
            int before=data.CitySupplies;
            Check(Click(rescue)&&data.ActiveStockRescue!=null&&data.CitySupplies==before,"Stock rescue uses the real venue action and grants no instant supplies");
            Time.timeScale=3;
            yield return Until(()=>data.ActiveStockRescue==null,65);
            Time.timeScale=1;
            Check(data.CitySupplies==before+2&&CityBusinessSystem.HorizontalDistance(actor.transform.position,city.Home)<10,
                "Supplies are earned only after the stock carrier actually reaches Home");
            Check(!director.TryRescueStock(site),"The same venue cannot pay stock rescue twice on one day");
        }
        rig.TutorialFocus(control.TapPoint);
        yield return new WaitForSecondsRealtime(.3f);
        var pin=TutorialAnchor.Find("world.matchday");
        var stadium=CityLandmarks.FindBuilding(new[]{"stadium_001"});
        var stadiumRenderers=stadium.GetComponentsInChildren<MeshRenderer>();
        var stadiumBounds=stadiumRenderers[0].bounds;
        foreach(var mesh in stadiumRenderers)stadiumBounds.Encapsulate(mesh.bounds);
        Check(Vector3.Distance(stadiumBounds.ClosestPoint(control.TapPoint),control.TapPoint)<23,
            "Matchday button is anchored beside the actual stadium apron");
        Check(pin&&pin.transform.parent==WorldButtonLayer.Frame(),"MATCHDAY uses the same native world UI as city pins");
        Check(Click(pin),"Actual Matchday button opens local actions");
        yield return new WaitForSecondsRealtime(.25f);
        Check(control.GetComponent<WorldChoiceBar>()?.IsOpen==true&&!MatchdayStrategySystem.Instance.IsOpen&&!owner.HasStarted,"Pin opens local choices without beginning the event");
        int prePlanCash=data.Money;
        data.CitySupplies=4;
        control.ShowPlans();
        yield return new WaitForSecondsRealtime(.25f);
        Check(Click(TutorialAnchor.Find("world.matchday.plan1")),"Native approach choice is available before kickoff");
        yield return new WaitForSecondsRealtime(.25f);
        Check(data.Money==prePlanCash,"Approach choice does not charge before kickoff");
        Check(Click(TutorialAnchor.Find("world.matchday.start")),"Actual START MATCHDAY action works with a viable crew");
        yield return Until(()=>owner.HasStarted&&data.MatchdayStreet?.arrivalWaves>0&&
            CityRoadIncidentSystem.Instance.ActiveIncidents.Count(road=>road.IsMatchdayCordon)>=3,24);
        var roads=CityRoadIncidentSystem.Instance.ActiveIncidents.Where(road=>road.IsMatchdayCordon).ToArray();
        Check(owner.HasStarted&&data.MatchdayStreet?.arrivalWaves>0&&owner.SimulatedGroupCount>0,"Live Matchday advances with a wave of real home and visiting supporters");
        Check(data.Money==prePlanCash-200&&data.CitySupplies==2,"Event commits the selected approach once");
        Check(roads.Select(road=>road.District).Distinct().Count()>=3,"Rail, pub and stadium road closures run concurrently");
        foreach(var road in roads)
        {
            var forward=road.Direction;
            Check(CityRoadIncidentSystem.TrafficSpeedMultiplier(road.Location-forward*8,forward)==0,
                road.District+" closure stops traffic");
        }
        rig.TutorialFocus(city.Locations[7]);
        yield return Until(()=>BattleManager.instance.EnemyAgents.Count(fan=>fan&&fan.IsAlive&&fan.gameObject.activeInHierarchy&&
            (fan.MatchdayRole==MatchdayUnitRole.HomeSupporter||fan.MatchdayRole==MatchdayUnitRole.RivalSupporter)&&
            CityBusinessSystem.HorizontalDistance(fan.transform.position,city.Locations[7])<75)>=12,14);
        var arriving=BattleManager.instance.EnemyAgents.Where(fan=>fan&&fan.IsAlive&&fan.gameObject.activeInHierarchy&&
            (fan.MatchdayRole==MatchdayUnitRole.HomeSupporter||fan.MatchdayRole==MatchdayUnitRole.RivalSupporter)&&
            CityBusinessSystem.HorizontalDistance(fan.transform.position,city.Locations[7])<75).ToArray();
        Check(arriving.Length>=12,"Home and away supporters are rendered near the rail arrival area");
        var startingPositions=arriving.Select(fan=>fan.transform.position).ToArray();
        yield return new WaitForSeconds(2);
        Check(arriving.Where((fan,index)=>fan&&fan.gameObject.activeInHierarchy&&
            Vector3.Distance(fan.transform.position,startingPositions[index])>1).Any(),
            "Supporters physically walk out of the rail arrival area");
        ScreenCapture.CaptureScreenshot("Artifacts/Recovery/matchday-street-rail-arrivals.png");yield return null;
        foreach(var districtRoad in roads)
        {
            rig.TutorialFocus(districtRoad.Location);
            var response=districtRoad.PoliceResponse;
            yield return Until(()=>response&&response.SirenPlayed,12);
            var audio=response&&response.Vehicle?response.Vehicle.GetComponent<AudioSource>():null;
            Check(response&&response.SirenPlayed&&audio&&audio.spatialBlend==1&&audio.clip,
                districtRoad.District+" sends a marked van with a playing spatial siren");
            yield return Until(()=>response&&response.OnSite&&response.Officers.Count==2,18);
            var props=CityRoadIncidentSystem.Instance.transform.Find("ROAD INCIDENT "+districtRoad.Id);
            Check(response&&response.OnSite&&response.Officers.Count==2&&props&&
                props.GetComponentsInChildren<MeshFilter>().Length>=13,
                districtRoad.District+" has officers, a van, and a full cordon of 3D cones and barriers");
            rows.Add($"Cordon {districtRoad.District}: site {districtRoad.Location}, van {response?.Vehicle?.position}, officers {response?.Officers.Count}.");
        }
        var strategy=MatchdayStrategySystem.Instance;
        rows.Add($"STADIUM: pin {control.TapPoint}; model {control.TutorialBounds.center}; gate {strategy.ResponsePoints[0]}; rail {CityGameplay.Instance.Locations[7]}; escort metres {strategy.EscortRouteMetres:0}");
        if(roads.Length>0)
        {
            var road=roads[0];
            rig.TutorialFocus(road.Location);
            yield return Until(()=>road.QueuedPeople>=3,20);
            var waiting=BattleManager.instance.EnemyAgents.Where(fan=>fan&&CityRoadIncidentSystem.IsQueued(fan)&&
                CityBusinessSystem.HorizontalDistance(fan.transform.position,road.WalkingBypassStart)<12)
                .Select(fan=>(fan,life:fan.LifeRevision,position:fan.transform.position)).ToArray();
            Check(road.QueuedPeople>=3&&waiting.Length>=3,"A visible supporter queue waits behind the district roadblock");
            ScreenCapture.CaptureScreenshot("Artifacts/Recovery/matchday-street-cordon.png");yield return null;
            Warp(actor,road.OfficerWorkPoint);
            selection.DeselectAll();selection.Select(actor);
            owner.StreetOperations.FocusEvent(1);
            yield return new WaitForSecondsRealtime(.25f);
            Check(Click(Choice(road.District.ToUpperInvariant())),"Road list opens the selected district closure");
            yield return Until(()=>Hit(Choice("OPEN ROAD"),out _),6);
            bool clicked=Click(Choice("OPEN ROAD"));
            bool requested=data.CityRoadIncidents.Any(record=>record.id==road.Id&&record.clearanceRequested);
            Check(clicked&&requested,"Crew on site can ask police to clear a real closure");
            if(requested)yield return Until(()=>road.IsCleared&&data.MatchdayStreet.routeReopened,110);
            Check(road.IsCleared&&data.MatchdayStreet.routeReopened&&
                CityRoadIncidentSystem.TrafficSpeedMultiplier(road.Location-road.Direction*8,road.Direction)>0,
                "Police physically reopen the requested road and release traffic before objective credit");
            yield return Until(()=>waiting.Count(entry=>entry.fan&&entry.fan.LifeRevision==entry.life&&
                !CityRoadIncidentSystem.IsQueued(entry.fan)&&Vector3.Distance(entry.position,entry.fan.transform.position)>4)>=2,16);
            Check(waiting.Count(entry=>entry.fan&&entry.fan.LifeRevision==entry.life&&
                !CityRoadIncidentSystem.IsQueued(entry.fan)&&Vector3.Distance(entry.position,entry.fan.transform.position)>4)>=2,
                "The same waiting supporters resume walking once police remove the roadblock");
        }
        var gates=owner.StreetOperations.Gates;
        Check(gates&&gates.Ready&&Vector3.Distance(gates.MainGate,gates.SideGate)>17,
            "Stadium has two distinct gates on reachable pedestrian approaches");
        if(gates&&gates.Ready)
        {
            Warp(actor,gates.QueuePoint);
            selection.DeselectAll();selection.Select(actor);
            owner.StreetOperations.FocusEvent(4);
            yield return Until(()=>Hit(Choice("SIDE · £80"),out _),6);
            int gateCash=data.Money;
            Check(Click(Choice("SIDE · £80"))&&data.MatchdayStreet.gateChoice==2&&
                !data.MatchdayStreet.gateAdmitted&&data.Money==gateCash-MatchdayGates.SideGateCost,
                "Real side gate action opens the lane and charges once before any admission credit");
            yield return Until(()=>data.MatchdayStreet.gateAdmitted,45);
            rows.Add($"Gates: queue {gates.QueuePoint}, main {gates.MainGate}, side {gates.SideGate}.");
            rows.Add("Gate supporters: "+string.Join(" | ",BattleManager.instance.EnemyAgents
                .Where(fan=>fan&&fan.MatchdayGroupName=="STADIUM GATE QUEUE")
                .Select(fan=>$"{fan.transform.position} {fan.LastEscortFailure}")));
            Check(data.MatchdayStreet.gateAdmitted&&owner.GateQueueAt(gates.SideGate)>=MatchdayGates.AdmissionTarget,
                "Stadium objective counts real fans after they walk through the selected gate");
            ScreenCapture.CaptureScreenshot("Artifacts/Recovery/matchday-stadium-side-gate.png");yield return null;
        }
        Warp(actor,CityGameplay.Instance.Locations[1]);
        selection.DeselectAll();selection.Select(actor);
        var yard=data.HomeBuildings.First(building=>building.site==1);
        yard.level=1;yard.complete=true;
        int stock=data.CitySupplies;
        owner.StreetOperations.FocusEvent(2);
        yield return new WaitForSecondsRealtime(.25f);
        Check(Click(Choice("USE 1 SUPPLY"))&&data.MatchdayStreet.pubStocked&&data.CitySupplies==stock-1,
            "A completed Home Supply Yard reduces the live Matchday pub restock to one supply");
        yield return Until(()=>data.MatchdayStreet.pubTrading,75);
        Check(data.MatchdayStreet.pubTrading,"Actual unobstructed pub trade completes the resupply objective");
        yield return TestEscort(owner,actor);
        rig.TutorialFocus(actor.transform.position);
        yield return Until(()=>owner.StreetPatrols().Any(officer=>officer&&!officer.IsEscorting),20);
        var patrol=owner.StreetPatrols().FirstOrDefault(officer=>officer&&!officer.IsEscorting);
        if(patrol)
        {
            Warp(actor,patrol.transform.position+Vector3.right);
            var rival=BattleManager.instance.EnemyAgents.FirstOrDefault(e=>e&&e.IsAlive&&e.gameObject.activeInHierarchy&&e.firmName!="POLICE"&&!e.IsHomeMatchdaySupporter);
            if(rival)
            {
                var nav=rival.GetComponent<NavMeshAgent>();
                var nearby=actor.transform.position+Vector3.right*1.6f;
                if(nav&&NavMesh.SamplePosition(nearby,out var hit,3,nav.areaMask)&&nav.Warp(hit.position))
                {
                    rival.EndEscort();
                    rival.HoldFire(false);
                    rival.SetCinematicIdle(false);
                    rival.isHostile=true;
                    rival.AlertToTarget(actor);
                    actor.CommandAttackTarget(rival);
                }
            }
            yield return Until(()=>data.MatchdayStreet.crewBooked>0,15);
            Check(data.MatchdayStreet.crewBooked>0&&actor.IsAlive&&actor.IsActivityLocked,"Police make contact and detain a fighting crew member without killing them");
        }
        else Check(false,"A streamed police patrol is available for custody verification");
        foreach(var role in new[]{MatchdayUnitRole.HomeSupporter,MatchdayUnitRole.RivalSupporter})
        {
            var officer=owner.StreetPatrols().FirstOrDefault(value=>value&&!value.IsEscorting);
            var fan=BattleManager.instance.EnemyAgents.FirstOrDefault(value=>value&&value.IsAlive&&value.gameObject.activeInHierarchy&&value.MatchdayRole==role);
            if(!officer||!fan){Check(false,"Streamed patrol and supporter available for "+role);continue;}
            var nav=fan.GetComponent<NavMeshAgent>();
            if(NavMesh.SamplePosition(officer.transform.position+Vector3.right*1.5f,out var meet,3,nav.areaMask))nav.Warp(meet.position);
            int bookings=role==MatchdayUnitRole.HomeSupporter?data.MatchdayStreet.homeBooked:data.MatchdayStreet.rivalBooked;
            fan.isHostile=true;
            yield return Until(()=>(role==MatchdayUnitRole.HomeSupporter?data.MatchdayStreet.homeBooked:data.MatchdayStreet.rivalBooked)>bookings,15);
            Check((role==MatchdayUnitRole.HomeSupporter?data.MatchdayStreet.homeBooked:data.MatchdayStreet.rivalBooked)>bookings,
                "Police book fighting "+role+" after local contact");
        }
        Time.timeScale=6;
        yield return Until(()=>owner.IsAftermath,95);
        Time.timeScale=1;
        Check(owner.IsAftermath&&data.MatchdayIncidentResolved&&CampaignMissions.ActionCount(data,1,"matchday")==1,
            "Aftermath grants one campaign result for two or more completed street objectives");
        int credit=data.MatchdayTravelCredit;
        Check(credit==420,"Road, pub and gate outcomes fund a £420 credit for the next Away trip");
        WorldChoiceBar.DismissCurrent();
        GameManager.Save();
        var loaded=SaveDataInLocal.DataLoad();
        Check(loaded.MatchdayStreet?.arrivalWaves>0&&loaded.MatchdayStreet.gateChoice==2&&loaded.MatchdayStreet.gateAdmitted&&loaded.MatchdayTactics.planCommitted&&
            loaded.CityRoadIncidents.Count(road=>road.matchdayCordon)>=3,"Native save retains live crowd, cordon and objective state");
        rig.TutorialFrame(control.TutorialBounds);
        yield return new WaitForEndOfFrame();
        ScreenCapture.CaptureScreenshot("Artifacts/Recovery/matchday-street-stadium.png");yield return null;
        SimpleShellLayout.ReturnToModes();yield return Until(()=>SceneManager.GetActiveScene().name=="MainMenu"&&Mode("AwayTrip"));yield return new WaitForSecondsRealtime(.4f);
        Check(!Mode("AwayTrip").IsInteractable(),"Starting Matchday alone does not unlock Away");
        data=GameManager.Data;data.CompletedCampaignMissions.Add(1);data.CurrentLevel=2;
        data.SelectedAwayAgentIds=data.RecruitedAgents.Where(member=>member.IsAlive).Select(member=>member.AgentId).ToList();
        data.DeploymentSelectionCustomized=true;
        GameManager.Save();SimpleShellLayout.RefreshModes();
        Check(Mode("AwayTrip").IsInteractable()&&CampaignMissions.HomeCleared(SaveDataInLocal.DataLoad()),"Earned Home completion unlocks Away and survives native serialization");
        Check(CampaignMissions.HomeCleared(new PlayerData{CurrentLevel=2}),"Legacy campaigns keep their previously unlocked Away access");
        ScreenCapture.CaptureScreenshot("Artifacts/Recovery/modes-unlocked.png");yield return null;
        int savedMoney=data.Money;Check(Click(Mode("AwayTrip")),"Unlocked Away mode receives its real menu click");
        yield return Until(()=>SceneManager.GetActiveScene().name=="DashboardScene"&&UnityEngine.Object.FindAnyObjectByType<LandscapeFrontEnd>());
        Check(GameManager.Data.LastSessionMode=="AwayPlan"&&GameManager.Data.Money==savedMoney&&GameManager.Data.CurrentLevel==2,"Away enters destination/traveller preparation without creating a new campaign");
        var shell=UnityEngine.Object.FindAnyObjectByType<LandscapeFrontEnd>();Check(shell.currentPage=="trips"&&shell.screenTitle.text=="AWAY MODE","Away has its own mode preparation screen");
        var planner=UnityEngine.Object.FindFirstObjectByType<PlanAwayTripController>(FindObjectsInactive.Include);
        if(planner&&planner.startTripBtn)
        {
            data=GameManager.Data;
            yield return new WaitForSecondsRealtime(.4f);
            var riverside=planner.destinations.First(destination=>destination.name=="Riverside");
            var fare=CampaignMissions.AwayFare(data,riverside.travelCost);
            var launch=planner.startTripBtn;
            Check(fare==riverside.travelCost-credit&&planner.detailTravelCostText.text.Contains(fare.ToString("N0")),
                "Away preparation shows the reduced fare earned by Matchday");
            Check(Click(launch),"Native planner launches the discounted Riverside trip");
            yield return Until(()=>SceneManager.GetActiveScene().name=="Gameplay"&&!CityGameplay.HomeMode&&
                BattleManager.instance&&BattleManager.instance.BattleActive&&AwayExtractionSystem.Instance,75);
            data=GameManager.Data;
            Check(!CityGameplay.HomeMode&&data.MatchdayTravelCredit==0&&data.Money==savedMoney-fare,
                "Actual Away departure consumes the earned credit exactly once");
            if(AwayExtractionSystem.Instance)
            {
                foreach(var step in CampaignMissions.Steps(data,2).Where(step=>step.operation.HasValue))
                    CampaignMissions.CompleteOperation(data,step.operation.Value);
                CampaignMissions.RecordRival(data,"Fixture rival A");CampaignMissions.RecordRival(data,"Fixture rival B");
                CampaignMissions.RecordTerritory(data,"Fixture zone");
                Check(!CampaignMissions.ReadyForExtraction(data),"Extraction waits for the Away Matchday");
                yield return AwayMatchdayChecks(data);
                var arrival=CityGameplay.Instance.Home;
                foreach(var traveller in BattleManager.instance.PlayerAgents.Where(member=>member&&member.IsAlive))Warp(traveller,arrival);
                int beforeReturn=data.CitySupplies;
                AwayExtractionSystem.Instance.RequestExtraction();
                yield return Until(()=>data.LastAwayStockMission==2,28);
                Check(data.LastAwayStockMission==2&&data.CitySupplies==beforeReturn+CampaignMissions.AwayStockDelivery&&
                    !CampaignMissions.TryComplete(data,out _),
                    "Physical Riverside extraction sends one supply delivery to Home and unlocks the next destination");
                GameManager.instance.ReturnToDashboard();
                yield return Until(()=>CityGameplay.HomeMode&&ModernCityHud.Instance&&BattleManager.instance&&BattleManager.instance.BattleActive&&
                    ModernCityHud.Instance.CurrentInstruction.Contains("RIVERSIDE SUPPLIES"),75);
                Check(GameManager.Data.CitySupplies>=beforeReturn+CampaignMissions.AwayStockDelivery&&GameManager.Data.CurrentLevel==3&&
                    ModernCityHud.Instance&&ModernCityHud.Instance.CurrentInstruction.Contains("RIVERSIDE SUPPLIES"),
                    "Returned Home shows the delivered Away supplies and the next operation");
                savedMoney=GameManager.Data.Money;
            }
        }
        else Check(false,"Native Away planner is available for linked campaign check");
        int levelBeforePolice=GameManager.Data.CurrentLevel;
        SimpleShellLayout.ReturnToModes();yield return Until(()=>SceneManager.GetActiveScene().name=="MainMenu"&&Mode("PlayPolice"));yield return new WaitForSecondsRealtime(.4f);
        Check(Click(Mode("PlayPolice")),"Police mode receives its actual menu click");yield return Until(()=>PoliceCityMode.Active&&PoliceCityMode.Instance&&PoliceCityMode.Instance.Ready);
        Check(PoliceCityMode.Active&&PoliceCityMode.Instance.Ready&&(!StadiumMatchdayControl.Instance||!StadiumMatchdayControl.Instance.Visible),"Police opens its own career and suppresses the firm Matchday sign");
        PoliceCityMode.ExitToMenu();yield return Until(()=>!PoliceCityMode.Active&&SceneManager.GetActiveScene().name=="MainMenu");yield return new WaitForSecondsRealtime(.3f);
        Check(GameManager.Data.Money==savedMoney&&GameManager.Data.CurrentLevel==levelBeforePolice&&CampaignMissions.HomeCleared(GameManager.Data),"Returning from Police preserves firm cash, Home progress and Away unlock");
    }

    static IEnumerator TestEscort(StadiumMatchdayActivity owner,AgentController guide)
    {
        var data=GameManager.Data;
        var strategy=MatchdayStrategySystem.Instance;
        var selection=AgentSelectionManager.instance;
        Warp(guide,strategy.EscortPickup);
        selection.DeselectAll();selection.Select(guide);
        owner.StreetOperations.FocusEvent(0);
        yield return Until(()=>Hit(Choice("RALLY FANS"),out _),8);
        Check(Click(Choice("RALLY FANS"))&&data.MatchdayTactics.escortPositioned,"Native rally action commits the supporter group");
        Check(guide.TryCommandMoveTo(strategy.ResponsePoints[0]),"A real walking path leads the escort from pickup to its gate");
        yield return Until(()=>data.MatchdayTactics.escortComplete,90);
        Check(data.MatchdayTactics.escortComplete,"Three or more real followers reach the gate before escort credit");
        rows.Add($"Escort gate {strategy.ResponsePoints[0]}; guide {guide.transform.position}; nearby clash {CityBusinessSystem.HostilesNear(strategy.ResponsePoints[0],12)}.");
        rows.Add("Escort followers: "+string.Join(" | ",BattleManager.instance.EnemyAgents
            .Where(fan=>fan&&fan.MatchdayGroupName=="PLAYER SUPPORTER ESCORT")
            .Select(fan=>$"{fan.transform.position} {fan.LastEscortFailure}")));
    }

    /// <summary>
    /// Owner report: "dragging the camera, the whole city is empty". Pans the real camera rig to spread-out points
    /// across the city and requires visible police and people at each one within a few seconds.
    /// </summary>
    static IEnumerator CameraDragActivityChecks(string context)
    {
        float scale=Time.timeScale;Time.timeScale=1;var rig=CameraPanTouchOnly.Instance;
        yield return Until(()=>MatchdayCheckpointNetwork.Instance&&MatchdayCheckpointNetwork.Instance.PlannedCount>=20,40);
        var net=MatchdayCheckpointNetwork.Instance;
        if(!rig||!net||net.PlannedCount==0){Check(false,$"{context}: camera drag finds street activity (no checkpoint plan)");Time.timeScale=scale;yield break;}
        yield return Until(()=>net.IsPlanned,40);
        var home=CityGameplay.Instance.Home;
        // Spread-out destinations: the farthest-apart planned sites, so the check covers the whole city.
        var picks=new List<Vector3>{net.Checkpoints.OrderByDescending(c=>CityBusinessSystem.HorizontalDistance(c.Point,home)).First().Point};
        while(picks.Count<5)
        {
            var next=net.Checkpoints.Select(c=>c.Point).OrderByDescending(p=>picks.Min(q=>CityBusinessSystem.HorizontalDistance(p,q))).First();
            picks.Add(next);
        }
        float keepHeight=rig.transform.position.y;
        rig.TutorialZoom(rig.transform.position.y-60f);
        int good=0;var detail=new List<string>();
        for(int i=0;i<picks.Count;i++)
        {
            // Pan in steps like a drag rather than a jump.
            var from=CityActivityStreaming.Focus;
            for(int step=1;step<=6;step++){rig.TutorialFocus(Vector3.Lerp(from,picks[i]+new Vector3(9,0,7),step/6f));yield return new WaitForSecondsRealtime(.12f);}
            float until=Time.realtimeSinceStartup+4f;int officers=0,people=0;
            while(Time.realtimeSinceStartup<until)
            {
                yield return null;
                officers=net.Checkpoints.Where(c=>c.Live).Sum(c=>c.Officers.Count(o=>o&&CityActivityStreaming.InView(o.transform.position,0)));
                people=net.Checkpoints.Where(c=>c.Live).Sum(c=>c.Fans.Count(f=>f&&CityActivityStreaming.InView(f.transform.position,0)));
                if(officers>=2&&people>=3)break;
            }
            float waited=4f-(until-Time.realtimeSinceStartup);
            detail.Add($"{picks[i].x:0},{picks[i].z:0}: officers={officers} people={people} after {waited:0.0}s live={net.LiveCount}");
            if(officers>=2&&people>=3)good++;
            if(i==1)ScreenCapture.CaptureScreenshot($"Artifacts/Recovery/camera-drag-{context.Replace(' ','-').ToLowerInvariant()}.png");
        }
        rows.Add($"Camera drag [{context}] planned={net.PlannedCount}: "+string.Join(" | ",detail));
        Check(good==picks.Count,$"{context}: everywhere the camera is dragged shows police and people within 4 s ({good}/{picks.Count} spots)");
        rig.TutorialZoom(rig.transform.position.y-keepHeight);rig.TutorialFocus(home);
        yield return new WaitForSecondsRealtime(1f);
        Time.timeScale=scale;
    }

    /// <summary>City-wide police checkpoints: planned everywhere, live only in camera range, and each cycle has an outcome.</summary>
    static IEnumerator CheckpointChecks()
    {
        float scale=Time.timeScale;Time.timeScale=1;var rig=CameraPanTouchOnly.Instance;
        yield return Until(()=>MatchdayCheckpointNetwork.Instance&&MatchdayCheckpointNetwork.Instance.IsPlanned,30);
        var net=MatchdayCheckpointNetwork.Instance;
        int planned=net?net.PlannedCount:0;
        rows.Add($"Checkpoints: planned={planned} live={net?.LiveCount} (Matchday cordons before this pass: at most {CityRoadIncidentSystem.MaximumMatchdayActive})");
        Check(planned>=30,$"Matchday plans police checkpoints across the city ({planned}, 5x+ the old cordon cap)");
        if(!net||planned==0){Time.timeScale=scale;yield break;}
        int liveAtHome=net.LiveCount;
        Check(liveAtHome<planned/3,$"Checkpoints out of camera range stay dormant (live {liveAtHome} of {planned})");
        var home=CityGameplay.Instance.Home;
        var target=net.Checkpoints.OrderByDescending(c=>CityBusinessSystem.HorizontalDistance(c.Point,home)).First();
        rig?.TutorialFocus(target.Point);
        yield return Until(()=>target.Live&&target.Officers.Count>0&&target.Fans.Count>0,8);
        rows.Add($"Checkpoint {target.Index} live={target.Live} officers={target.Officers.Count} fans={target.Fans.Count} phase={target.Phase}");
        Check(target.Live&&target.Officers.Count>=2,"Moving the camera to a far checkpoint brings it to life with police on the line");
        Check(CityRoadIncidentSystem.TrafficSpeedMultiplier(target.Point-target.Forward*8,target.Forward)==0,"A live checkpoint stops traffic at its closure");
        {
            // Owner report: the police van looked smaller than the people. The car must be the proper police
            // model and longer than a character is tall (a real car is ~2.4x a person's height).
            var carModel=UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsSortMode.None).FirstOrDefault(t=>t.name=="Police car model"&&CityBusinessSystem.HorizontalDistance(t.position,target.Point)<20);
            float carLength=0,carHeight=0;
            if(carModel){var rs=carModel.GetComponentsInChildren<Renderer>();if(rs.Length>0){var b=rs[0].bounds;foreach(var r in rs)b.Encapsulate(r.bounds);carLength=Mathf.Max(b.size.x,b.size.z);carHeight=b.size.y;}}
            var officer=target.Officers.FirstOrDefault(o=>o);float person=0;
            if(officer){var rs=officer.GetComponentsInChildren<SkinnedMeshRenderer>();if(rs.Length>0){var b=rs[0].bounds;foreach(var r in rs)b.Encapsulate(r.bounds);person=b.size.y;}}
            rows.Add($"Checkpoint car: model={(carModel?carModel.name:"none")} length={carLength:0.0}m height={carHeight:0.0}m officerHeight={person:0.0}m");
            Check(carModel&&person>0&&carLength>person*1.8f,"Checkpoint police car is the proper police model, sized against the characters");
            yield return new WaitForSecondsRealtime(.6f);
            int marks=LiveMiniMap.Instance?LiveMiniMap.Instance.RoadblockMarks:0;
            rows.Add($"Minimap roadblock markers: {marks} (checkpoints {planned})");
            Check(marks>=planned,"Every road closure and checkpoint shows a barricade marker on the minimap");
        }
        int released=net.TotalReleased,turned=net.TotalTurnedBack,cycle=target.Cycle;bool held=false;
        float until=Time.realtimeSinceStartup+75;
        while(Time.realtimeSinceStartup<until&&!(held&&target.Cycle>cycle))
        {
            if(target.Phase==MatchdayCheckpointNetwork.Phase.Holding&&target.Fans.Count>0&&!held)
            {
                held=true;yield return new WaitForSecondsRealtime(2f);
                ScreenCapture.CaptureScreenshot("Artifacts/Recovery/checkpoint-holding.png");
                var line=target.WalkA*.5f+target.WalkB*.5f;
                rows.Add($"Checkpoint hold: fans={target.Fans.Count} nearLine={target.Fans.Count(f=>f&&CityBusinessSystem.HorizontalDistance(f.transform.position,line)<9)} officers={target.Officers.Count}");
            }
            yield return null;
        }
        Check(held,"Police hold an arriving supporter group at the checkpoint line");
        Check(net.TotalReleased+net.TotalTurnedBack>released+turned,$"A held group is let through or sent back (released {released}->{net.TotalReleased}, turned back {turned}->{net.TotalTurnedBack})");
        rig?.TutorialFocus(home);
        yield return new WaitForSecondsRealtime(2f);
        Check(!target.Live&&target.Officers.Count==0&&target.Fans.Count==0,"Leaving its camera range despawns the checkpoint's people and props");
        Time.timeScale=scale;
    }

    /// <summary>
    /// Owner report: supporters' legs vanish or turn see-through in real play. Captures actual Matchday supporters through the
    /// real camera rig at play heights (where the far LOD is used), with zoomed crops and per-renderer visibility/LOD/material rows.
    /// </summary>
    static IEnumerator SupporterLegCapture()
    {
        float scale=Time.timeScale;Time.timeScale=1;var rig=CameraPanTouchOnly.Instance;var cam=Camera.main;
        EnemyController[] Fans()=>BattleManager.instance.EnemyAgents.Where(e=>e&&e.IsAlive&&e.gameObject.activeInHierarchy&&
            (e.MatchdayRole==MatchdayUnitRole.HomeSupporter||e.MatchdayRole==MatchdayUnitRole.RivalSupporter)).ToArray();
        yield return Until(()=>Fans().Length>=3,20);
        var fans=Fans();
        if(fans.Length==0||!rig||!cam){rows.Add("Leg capture: no supporters to capture");Time.timeScale=scale;yield break;}
        var anchor=fans.OrderByDescending(f=>fans.Count(o=>CityBusinessSystem.HorizontalDistance(o.transform.position,f.transform.position)<14)).First();
        Directory.CreateDirectory("Artifacts/Recovery/SupporterLegs");
        foreach(float height in new[]{110f,60f,32f})
        {
            rig.TutorialZoom(rig.transform.position.y-height);rig.TutorialFocus(anchor.transform.position);
            yield return new WaitForSecondsRealtime(.6f);
            var near=Fans().Where(f=>CityActivityStreaming.InView(f.transform.position,0)).OrderBy(f=>CityBusinessSystem.HorizontalDistance(f.transform.position,anchor.transform.position)).Take(4).ToArray();
            for(int frame=0;frame<4;frame++)
            {
                yield return new WaitForEndOfFrame();
                var shot=ScreenCapture.CaptureScreenshotAsTexture();
                if(frame==0)File.WriteAllBytes($"Artifacts/Recovery/SupporterLegs/h{height:0}-full.png",shot.EncodeToPNG());
                for(int i=0;i<near.Length;i++)
                {
                    var fan=near[i];if(!fan)continue;
                    var top=cam.WorldToScreenPoint(fan.transform.position+Vector3.up*4.2f);var foot=cam.WorldToScreenPoint(fan.transform.position);
                    int size=Mathf.Clamp(Mathf.RoundToInt(Mathf.Abs(top.y-foot.y)*1.6f),24,220);
                    int x=Mathf.Clamp(Mathf.RoundToInt(foot.x)-size/2,0,shot.width-size),y=Mathf.Clamp(Mathf.RoundToInt(foot.y)-size/4,0,shot.height-size);
                    var crop=new Texture2D(size,size,TextureFormat.RGB24,false);crop.SetPixels(shot.GetPixels(x,y,size,size));crop.Apply();
                    var big=Upscale(crop,256);
                    File.WriteAllBytes($"Artifacts/Recovery/SupporterLegs/h{height:0}-fan{i}-f{frame}.png",big.EncodeToPNG());
                    UnityEngine.Object.Destroy(crop);UnityEngine.Object.Destroy(big);
                    rows.Add($"LegCapture h={height:0} f={frame} fan{i} {fan.firmName} {DescribeRenderers(fan,cam)}");
                }
                UnityEngine.Object.Destroy(shot);
                yield return new WaitForSecondsRealtime(.15f);
            }
        }
        rig.TutorialFocus(CityGameplay.Instance.Home);
        Time.timeScale=scale;
    }

    /// <summary>
    /// Foot sliding: while a body walks or runs, its planted (lower) foot should be nearly still in the world.
    /// Reports planted-foot speed / body speed per actor (0 = perfectly planted, 1 = the foot skates with the body).
    /// </summary>
    static IEnumerator FootSlipProbe()
    {
        float scale=Time.timeScale;Time.timeScale=1;
        // Look at moving supporters from a close play height so their animators run and are measured.
        var walking=BattleManager.instance.EnemyAgents.Where(e=>e&&e.IsAlive&&e.gameObject.activeInHierarchy&&e.IsAmbientMatchdayUnit)
            .Select(e=>(e,nav:e.GetComponent<NavMeshAgent>())).Where(x=>x.nav&&x.nav.enabled&&x.nav.velocity.magnitude>.6f).Select(x=>x.e).ToArray();
        var rigProbe=CameraPanTouchOnly.Instance;
        if(rigProbe&&walking.Length>0)
        {
            var focus=walking.OrderByDescending(w=>walking.Count(o=>CityBusinessSystem.HorizontalDistance(o.transform.position,w.transform.position)<20)).First().transform.position;
            rigProbe.TutorialZoom(rigProbe.transform.position.y-36f);rigProbe.TutorialFocus(focus);
            foreach(var member in BattleManager.instance.PlayerAgents.Where(a=>a&&a.IsAlive).Take(3))Warp(member,focus+Vector3.right*6f);
            yield return new WaitForSecondsRealtime(.5f);
        }
        var movers=BattleManager.instance.EnemyAgents.Where(e=>e&&e.IsAlive&&e.gameObject.activeInHierarchy).Cast<Component>()
            .Concat(BattleManager.instance.PlayerAgents.Where(a=>a&&a.IsAlive).Cast<Component>())
            .Select(c=>(body:c,anim:c.GetComponentInChildren<Animator>())).Where(x=>x.anim&&x.anim.isHuman).ToArray();
        // Off-screen animators are culled (CullCompletely), so only bodies the player can see are measured.
        bool OnScreen(Component body)=>body&&CityActivityStreaming.InView(body.transform.position+Vector3.up,0f)&&body.GetComponentsInChildren<SkinnedMeshRenderer>().Any(s=>s.isVisible);
        // Give the crew somewhere to walk so player characters are measured too.
        var city=CityGameplay.Instance;
        foreach(var member in BattleManager.instance.PlayerAgents.Where(a=>a&&a.IsAlive).Take(3))member.TryCommandMoveTo(member.transform.position+(city.Home-member.transform.position).normalized*-25f+Vector3.right*6f);
        float before=-1,after=-1;
        foreach(var (matched,strideScale) in new[]{(false,1f),(true,.8f),(true,1.25f),(true,1f)})
        {
            AgentAnimController.StrideMatching=matched;AgentAnimController.StrideScale=strideScale;
            yield return new WaitForSecondsRealtime(.4f);
            var samples=new Dictionary<Component,(List<float> planted,List<float> body,Vector3 l,Vector3 r,Vector3 b,bool has)>();
            foreach(var m in movers)samples[m.body]=(new List<float>(),new List<float>(),default,default,default,false);
            float end=Time.realtimeSinceStartup+3f;
            while(Time.realtimeSinceStartup<end)
            {
                yield return null;float dt=Time.deltaTime;if(dt<=0)continue;
                foreach(var m in movers)
                {
                    if(!m.body||!m.anim||!OnScreen(m.body)){var reset=samples[m.body];samples[m.body]=(reset.planted,reset.body,default,default,default,false);continue;}
                    var lf=m.anim.GetBoneTransform(HumanBodyBones.LeftFoot);var rf=m.anim.GetBoneTransform(HumanBodyBones.RightFoot);if(!lf||!rf)continue;
                    var s=samples[m.body];var l=lf.position;var r=rf.position;var b=m.body.transform.position;
                    if(s.has)
                    {
                        float bodySpeed=Vector3.ProjectOnPlane(b-s.b,Vector3.up).magnitude/dt;
                        if(bodySpeed>.6f)
                        {
                            bool leftDown=l.y<=r.y;var now=leftDown?l:r;var was=leftDown?s.l:s.r;
                            s.planted.Add(Vector3.ProjectOnPlane(now-was,Vector3.up).magnitude/dt);s.body.Add(bodySpeed);
                        }
                    }
                    samples[m.body]=(s.planted,s.body,l,r,b,true);
                }
            }
            var ratios=new List<float>();string label=matched?$"stride-matched x{strideScale:0.00}":"old playback";
            foreach(var entry in samples.Where(e=>e.Key&&e.Value.planted.Count>=20))
            {
                var p=entry.Value.planted.OrderBy(v=>v).ToList();var bs=entry.Value.body.OrderBy(v=>v).ToList();
                float ratio=p[p.Count/2]/Mathf.Max(.1f,bs[bs.Count/2]);ratios.Add(ratio);
                if(ratios.Count<=8)rows.Add($"FootSlip [{label}] {entry.Key.name}: body={bs[bs.Count/2]:0.00}m/s plantedFoot={p[p.Count/2]:0.00}m/s ratio={ratio:0.00}");
            }
            if(ratios.Count==0){rows.Add($"FootSlip [{label}]: no on-screen movers measured");continue;}
            ratios.Sort();float median=ratios[ratios.Count/2];
            rows.Add($"FootSlip [{label}] summary: movers={ratios.Count} medianRatio={median:0.00} worst={ratios[ratios.Count-1]:0.00}");
            rows.Add($"FootSlip calibration x{strideScale:0.00}: {median:0.00}");if(matched&&Mathf.Approximately(strideScale,1f))after=median;else if(!matched)before=median;
        }
        AgentAnimController.StrideMatching=true;AgentAnimController.StrideScale=1f;
        if(after>=0)Check(after>0&&after<=.75f&&(before<.6f||after<before*.7f),$"Walking/running feet stay planted (median planted-foot/body speed {before:0.00} old -> {after:0.00} stride-matched)");
        else Check(false,"Walking/running feet stay planted (no on-screen movers measured)");
        foreach(var member in BattleManager.instance.PlayerAgents.Where(a=>a&&a.IsAlive).Take(3)){Warp(member,city.Home+Vector3.left*3f);member.TryCommandMoveTo(member.transform.position);}
        rigProbe?.TutorialFocus(city.Home);
        Time.timeScale=scale;
    }

    /// <summary>
    /// Legs see-through while walking: close-up of real walking supporters, rendering variants on the same frames:
    /// as shipped, 4-bone skinning (city actors use 2-bone), forced near LOD, and back faces drawn.
    /// </summary>
    static IEnumerator LegVariantProbe()
    {
        float scale=Time.timeScale;Time.timeScale=1;var cam=Camera.main;var rig=CameraPanTouchOnly.Instance;
        var walkers=BattleManager.instance.EnemyAgents.Where(e=>e&&e.IsAlive&&e.gameObject.activeInHierarchy&&
            (e.MatchdayRole==MatchdayUnitRole.HomeSupporter||e.MatchdayRole==MatchdayUnitRole.RivalSupporter))
            .Select(e=>(e,nav:e.GetComponent<NavMeshAgent>())).Where(x=>x.nav&&x.nav.enabled&&x.nav.velocity.magnitude>.5f).Select(x=>x.e).Take(1).ToArray();
        if(walkers.Length==0||!cam){rows.Add("LegVariants: no walking supporter found");Time.timeScale=scale;yield break;}
        var fan=walkers[0];bool rigOn=rig&&rig.enabled;if(rig)rig.enabled=false;
        var keepPos=cam.transform.position;var keepRot=cam.transform.rotation;
        var skins=fan.GetComponentsInChildren<SkinnedMeshRenderer>(true);var lod=fan.GetComponentInChildren<LODGroup>();
        var quality=skins.Select(s=>s.quality).ToArray();
        Directory.CreateDirectory("Artifacts/Recovery/SupporterLegs");
        string[] variants={"asis","bone4","near","cull-off","bone4-near"};
        for(int v=0;v<variants.Length;v++)
        {
            string name=variants[v];
            for(int i=0;i<skins.Length;i++)skins[i].quality=name.Contains("bone4")?SkinQuality.Bone4:quality[i];
            if(lod){if(name.Contains("near"))lod.ForceLOD(0);else lod.ForceLOD(-1);}
            var mats=new List<Material>();
            if(name=="cull-off")foreach(var s in skins){var m=s.materials;foreach(var x in m)if(x.HasProperty("_Cull")){x.SetFloat("_Cull",0);mats.Add(x);}}
            for(int frame=0;frame<3;frame++)
            {
                var p=fan.transform.position;var side=fan.transform.right;
                cam.transform.position=p+side*5.5f+Vector3.up*6.5f-fan.transform.forward*3f;cam.transform.LookAt(p+Vector3.up*1.6f);
                yield return new WaitForEndOfFrame();
                var shot=ScreenCapture.CaptureScreenshotAsTexture();
                int size=Mathf.Min(shot.height,420);var centre=cam.WorldToScreenPoint(p+Vector3.up*1.6f);
                int x=Mathf.Clamp((int)centre.x-size/2,0,shot.width-size),y=Mathf.Clamp((int)centre.y-size/2,0,shot.height-size);
                var crop=new Texture2D(size,size,TextureFormat.RGB24,false);crop.SetPixels(shot.GetPixels(x,y,size,size));crop.Apply();
                File.WriteAllBytes($"Artifacts/Recovery/SupporterLegs/close-{name}-f{frame}.png",crop.EncodeToPNG());
                UnityEngine.Object.Destroy(crop);UnityEngine.Object.Destroy(shot);
                yield return new WaitForSecondsRealtime(.18f);
            }
            foreach(var m in mats)m.SetFloat("_Cull",2);
        }
        for(int i=0;i<skins.Length;i++)skins[i].quality=quality[i];if(lod)lod.ForceLOD(-1);
        rows.Add($"LegVariants: {fan.firmName} skins={skins.Length} quality={string.Join(",",quality)} parts={string.Join(",",skins.Select(s=>s.name+":"+(s.sharedMesh?s.sharedMesh.vertexCount:0)+"v"))}");
        cam.transform.SetPositionAndRotation(keepPos,keepRot);if(rig)rig.enabled=rigOn;
        Time.timeScale=scale;
    }

    static Texture2D Upscale(Texture2D source,int size)
    {
        var target=new Texture2D(size,size,TextureFormat.RGB24,false);
        for(int y=0;y<size;y++)for(int x=0;x<size;x++)target.SetPixel(x,y,source.GetPixel(x*source.width/size,y*source.height/size));
        target.Apply();return target;
    }

    static string DescribeRenderers(EnemyController fan,Camera cam)
    {
        var parts=new List<string>();
        var lod=fan.GetComponentInChildren<LODGroup>();
        if(lod)
        {
            float distance=Vector3.Distance(cam.transform.position,lod.transform.TransformPoint(lod.localReferencePoint));
            float worldSize=lod.size*Mathf.Max(lod.transform.lossyScale.x,lod.transform.lossyScale.y);
            float relative=worldSize/(2f*distance*Mathf.Tan(cam.fieldOfView*.5f*Mathf.Deg2Rad))*QualitySettings.lodBias;
            var lods=lod.GetLODs();int index=lods.Length;for(int i=0;i<lods.Length;i++)if(relative>=lods[i].screenRelativeTransitionHeight){index=i;break;}
            parts.Add($"lodRel={relative:0.000} lod={index} lodEnabled={lod.enabled}");
        }
        var block=new MaterialPropertyBlock();
        foreach(var skin in fan.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            var mat=skin.sharedMaterial;
            string alpha=mat?$"{(mat.shader?mat.shader.name.Replace("Universal Render Pipeline/","URP/"):"none")}{(mat.IsKeywordEnabled("_ALPHATEST_ON")?" clip":"")}{(mat.HasProperty("_Surface")&&mat.GetFloat("_Surface")>.5f?" TRANSPARENT":"")} q{mat.renderQueue}":"no-mat";
            skin.GetPropertyBlock(block);
            parts.Add($"[{skin.name} vis={(skin.isVisible?1:0)} en={(skin.enabled?1:0)} off={(skin.forceRenderingOff?1:0)} active={(skin.gameObject.activeInHierarchy?1:0)} {alpha} bounds={skin.bounds.min.y-fan.transform.position.y:0.0}..{skin.bounds.max.y-fan.transform.position.y:0.0} offscreen={(skin.updateWhenOffscreen?1:0)}]");
        }
        return string.Join(" ",parts);
    }

    /// <summary>Police barriers at live cordons: Blender props, standing state, topple by rival fans, cordon held by a patrol.</summary>
    static IEnumerator BarrierChecks(AgentController[] crew)
    {
        var data=GameManager.Data;float scale=Time.timeScale;Time.timeScale=1;
        Check(Resources.Load<GameObject>("HooliganProps/PoliceRoadblock")&&Resources.Load<GameObject>("HooliganProps/PoliceCrowdBarrier")&&Resources.Load<GameObject>("HooliganProps/PoliceBarrierStack"),
            "Blender-built police barrier props import and load from Resources");
        yield return Until(()=>MatchdayBarrierLife.All.Any(life=>Enumerable.Range(0,life.SlotCount).Count(life.IsStanding)>=2),30);
        var life=MatchdayBarrierLife.All.OrderByDescending(l=>Enumerable.Range(0,l.SlotCount).Count(l.IsStanding)).FirstOrDefault();
        Check(life&&Enumerable.Range(0,life.SlotCount).Count(i=>life.IsStanding(i)&&life.ModelVisible(i))>=2,
            "Matchday cordons show standing police barriers (off-screen cordons are already set up)");
        if(!life){Time.timeScale=scale;yield break;}
        var homeCamera=Camera.main.transform.position;CameraPanTouchOnly.Instance?.TutorialFocus(life.SlotPosition(0));yield return new WaitForSecondsRealtime(1.5f);
        ScreenCapture.CaptureScreenshot("Artifacts/Recovery/matchday-barriers.png");yield return null;
        CameraPanTouchOnly.Instance?.TutorialFocus(CityGameplay.Instance.Home);yield return new WaitForSecondsRealtime(.5f);
        var rivals=BattleManager.instance.EnemyAgents.Where(e=>e&&e.IsAlive&&e.gameObject.activeInHierarchy&&e.firmName!="POLICE"&&!e.IsHomeMatchdaySupporter&&!RivalSettlement.IsSettled(e.firmName)).ToList();
        Check(rivals.Count>=2,"Rival fans are present on Matchday");
        if(rivals.Count<2){Time.timeScale=scale;yield break;}
        var free=Enumerable.Range(0,life.SlotCount).Where(i=>life.IsStanding(i)&&!life.PoliceCovers(i)).ToList();
        Check(free.Count>=2,"At least two barriers are outside the cordon officers' reach");
        if(free.Count<2){Time.timeScale=scale;yield break;}
        foreach(var c in crew)if(c&&CityBusinessSystem.HorizontalDistance(c.transform.position,life.SlotPosition(free[0]))<12)Warp(c,CityGameplay.Instance.Home);
        void Pin(EnemyController rival,Vector3 at){rival.HoldFire(true);rival.isHostile=true;var nav=rival.GetComponent<NavMeshAgent>();if(nav&&nav.enabled)nav.Warp(at);}
        int broken=data.MatchdayStreet.barriersBroken,held=data.MatchdayStreet.barriersHeld;
        // Unguarded: a rival fan beside the barrier pushes it over.
        float end=Time.realtimeSinceStartup+12;
        while(Time.realtimeSinceStartup<end&&!life.IsDown(free[0])){Pin(rivals[0],life.SlotPosition(free[0])+Vector3.forward*.8f);yield return new WaitForSecondsRealtime(.3f);}
        Check(life.IsDown(free[0])&&data.MatchdayStreet.barriersBroken==broken+1,"An unguarded barrier is pushed over by a rival fan and counted");
        // Live look: the toppled barrier, then police carrying it back and standing it up.
        CameraPanTouchOnly.Instance?.TutorialFrame(new Bounds(life.SlotPosition(free[0]),new Vector3(22,6,22)));
        yield return new WaitForSecondsRealtime(1.2f);
        ScreenCapture.CaptureScreenshot("Artifacts/Recovery/matchday-barrier-toppled.png");yield return null;
        {
            var rn=rivals[0].GetComponent<NavMeshAgent>();rivals[0].HoldFire(false);
            if(rn&&rn.enabled&&NavMesh.SamplePosition(StadiumMatchdayActivity.Instance.StadiumApproach,out var away0,8,NavMesh.AllAreas))rn.Warp(away0.position);
            bool carrySeen=false;float reset=Time.realtimeSinceStartup+40;
            while(Time.realtimeSinceStartup<reset&&!life.IsStanding(free[0]))
            {
                if(!carrySeen&&life.IsBeingCarried(free[0]))
                {
                    carrySeen=true;yield return new WaitForSecondsRealtime(.8f);
                    ScreenCapture.CaptureScreenshot("Artifacts/Recovery/matchday-barrier-carried.png");
                }
                yield return null;
            }
            rows.Add($"Barrier reset: carried={carrySeen} standing={life.IsStanding(free[0])}");
            Check(life.IsStanding(free[0]),"Police stand a toppled barrier back up (carried by an officer: "+carrySeen+")");
            CameraPanTouchOnly.Instance?.TutorialFrame(new Bounds(life.SlotPosition(free[0]),new Vector3(22,6,22)));
            yield return new WaitForSecondsRealtime(.6f);
            ScreenCapture.CaptureScreenshot("Artifacts/Recovery/matchday-barrier-restored.png");yield return null;
        }
        // Patrol beside the cordon: the same push is stopped and the cordon counts as held.
        var patroller=crew.FirstOrDefault(c=>c&&c.IsAlive&&!c.IsActivityLocked)??crew.FirstOrDefault(c=>c&&c.IsAlive);
        var post=life.SlotPosition(free[1]);
        foreach(var stop in UnityEngine.Object.FindObjectsByType<PoliceIntervention>(FindObjectsSortMode.None))stop.Release();
        patroller.CommandArea(patroller.transform.position,false); // clear a stale earlier Guard order
        Warp(patroller,post+Vector3.back*3);
        yield return null;yield return null; // let the agent settle on the walking mesh after the warp
        // Cordons are picked at random, so try each street direction for the far patrol point, for up to 3 s.
        bool patrolOk=false;string patrolFailure="";
        float patrolUntil=Time.realtimeSinceStartup+3;
        while(!patrolOk&&Time.realtimeSinceStartup<patrolUntil)
        {
            foreach(var dir in new[]{Vector3.right,Vector3.left,Vector3.forward,Vector3.back})
                if(patrolOk=patroller.CommandPatrol(post+Vector3.back*3,post+Vector3.back*3+dir*6))break;
            if(!patrolOk)
            {
                var pnav=patroller.GetComponent<NavMeshAgent>();
                patrolFailure=$"failure='{patroller.LastOrderFailure}' onMesh={pnav&&pnav.isOnNavMesh} enabled={pnav&&pnav.enabled} locked={patroller.IsActivityLocked} held={PoliceIntervention.HoldsCrew(patroller)} pos={patroller.transform.position} post={post}";
                yield return new WaitForSecondsRealtime(.3f);
            }
        }
        if(!patrolOk)rows.Add("Patrol start diagnostics: "+patrolFailure);
        Check(patrolOk&&patroller.CurrentOrder==AgentController.StandingOrder.Patrol,"Crew member starts a patrol beside the cordon");
        end=Time.realtimeSinceStartup+12;
        while(Time.realtimeSinceStartup<end&&data.MatchdayStreet.barriersHeld==held){Pin(rivals[1],post+Vector3.forward*.8f);yield return new WaitForSecondsRealtime(.3f);}
        Check(data.MatchdayStreet.barriersHeld==held+1&&life.IsStanding(free[1]),"A patrolling member near the cordon stops the rival fan: barrier stays up, cordon held counted");
        // Send the pinned fans back to the stadium: a hostile rival on the route is (correctly) a duty threat.
        foreach(var r in rivals.Take(2))if(r){r.EndEscort();var rn=r.GetComponent<NavMeshAgent>();if(rn&&rn.enabled&&NavMesh.SamplePosition(StadiumMatchdayActivity.Instance.StadiumApproach,out var away,8,NavMesh.AllAreas))rn.Warp(away.position);}
        foreach(var stop in UnityEngine.Object.FindObjectsByType<PoliceIntervention>(FindObjectsSortMode.None))stop.Release();
        bool loopWalked=false;var a=patroller.DutyStart;var b=patroller.DutyEnd;bool atB=false;
        end=Time.realtimeSinceStartup+40;
        while(Time.realtimeSinceStartup<end&&!loopWalked)
        {
            foreach(var stop in UnityEngine.Object.FindObjectsByType<PoliceIntervention>(FindObjectsSortMode.None))stop.Release();
            if(CityBusinessSystem.HorizontalDistance(patroller.transform.position,b)<1.6f)atB=true;
            if(atB&&CityBusinessSystem.HorizontalDistance(patroller.transform.position,a)<1.6f)loopWalked=true;
            yield return null;
        }
        rows.Add($"Patrol diagnostics: held={PoliceIntervention.HoldsCrew(patroller)} locked={patroller.IsActivityLocked} state={patroller.CurrentState} order={patroller.CurrentOrder} atB={atB} pos={patroller.transform.position} A={a} B={b}");
        Check(loopWalked&&patroller.CurrentOrder==AgentController.StandingOrder.Patrol,"Patrol keeps looping A to B and back after the stand-off");
        foreach(var r in rivals.Take(2))if(r){r.EndEscort();r.HoldFire(false);}
        patroller.TryCommandMoveTo(CityGameplay.Instance.Home,2);
        Time.timeScale=scale;
    }

    /// <summary>Mouse wheel zoom through the real Input System: in play and while paused.</summary>
    static IEnumerator WheelChecks()
    {
        var rig=CameraPanTouchOnly.Instance;if(!rig){Check(false,"Mouse wheel zooms the camera");yield break;}
        var mouse=UnityEngine.InputSystem.Mouse.current??UnityEngine.InputSystem.InputSystem.AddDevice<UnityEngine.InputSystem.Mouse>();
        var centre=new Vector2(Screen.width*.55f,Screen.height*.45f);float keep=Time.timeScale;
        // An unattended editor run usually has no Game view focus, and the default editor behaviour drops
        // pointer events then. Route device input to the game for this check only (a player's Game view has focus).
        var settings=UnityEngine.InputSystem.InputSystem.settings;var behaviour=settings.editorInputBehaviorInPlayMode;
        settings.editorInputBehaviorInPlayMode=UnityEngine.InputSystem.InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
        IEnumerator Wheel(float notches)
        {
            UnityEngine.InputSystem.InputSystem.QueueStateEvent(mouse,new UnityEngine.InputSystem.LowLevel.MouseState{position=centre,scroll=new Vector2(0,notches*120f)});
            yield return null;
            rows.Add("Wheel gate: "+CameraPanTouchOnly.DescribeWheelGate(centre));
            UnityEngine.InputSystem.InputSystem.QueueStateEvent(mouse,new UnityEngine.InputSystem.LowLevel.MouseState{position=centre});
            yield return new WaitForSecondsRealtime(.8f);
        }
        float before=rig.transform.position.y;int frame=rig.LastWheelZoomFrame;
        yield return Wheel(2);
        float zoomedIn=rig.transform.position.y;
        rows.Add($"Wheel: height {before:0.0}->{zoomedIn:0.0} handled={rig.LastWheelZoomFrame>frame}");
        Check(rig.LastWheelZoomFrame>frame&&zoomedIn<before-1f,"Mouse wheel up zooms the camera in");
        Time.timeScale=0;frame=rig.LastWheelZoomFrame;
        yield return Wheel(-3);
        float paused=rig.transform.position.y;
        rows.Add($"Wheel while paused: height {zoomedIn:0.0}->{paused:0.0} handled={rig.LastWheelZoomFrame>frame}");
        Check(rig.LastWheelZoomFrame>frame&&paused>zoomedIn+1f,"Mouse wheel down zooms out even while the game is paused");
        Time.timeScale=keep;settings.editorInputBehaviorInPlayMode=behaviour;
    }

    /// <summary>
    /// In-game character check (legless report): a close camera on real actors, plus each skinned part's lowest
    /// baked vertex against the ground under the actor, its LOD visibility and the playing clip.
    /// </summary>
    static IEnumerator LegProbe(IEnumerable<Component> actors,string file)
    {
        var list=actors.Where(a=>a).ToArray();var cam=Camera.main;if(list.Length==0||!cam)yield break;
        var rig=CameraPanTouchOnly.Instance;bool rigOn=rig&&rig.enabled;float keep=Time.timeScale;
        var target=list[0].transform.position;
        if(rig)rig.enabled=false;
        var keepPos=cam.transform.position;var keepRot=cam.transform.rotation;
        cam.transform.position=target+new Vector3(0,3.4f,-7.5f);cam.transform.LookAt(target+Vector3.up*1.3f);
        yield return null;yield return null;
        var mesh=new Mesh();
        foreach(var actor in list)
        {
            var root=actor.transform;float groundY=float.NaN;
            int mask=~LayerMask.GetMask("Agent","Ignore Raycast","UI");
            if(Physics.Raycast(root.position+Vector3.up*3f,Vector3.down,out var hit,10f,mask,QueryTriggerInteraction.Ignore))groundY=hit.point.y;
            var model=root.Find("CrewModel");var animator=model?model.GetComponent<Animator>():root.GetComponentInChildren<Animator>();
            var clips=animator&&animator.isActiveAndEnabled?animator.GetCurrentAnimatorClipInfo(0):new AnimatorClipInfo[0];
            var parts=new List<string>();float lowest=float.MaxValue;
            foreach(var skin in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if(!skin.sharedMesh)continue;
                skin.BakeMesh(mesh,true);float min=float.MaxValue;
                foreach(var v in mesh.vertices)min=Mathf.Min(min,(skin.transform.position+skin.transform.rotation*v).y);
                if(skin.isVisible)lowest=Mathf.Min(lowest,min);
                parts.Add($"{skin.name}[{(skin.isVisible?"V":"-")}{(skin.enabled?"":"off")}{(skin.forceRenderingOff?"forceOff":"")} min={min-root.position.y:0.00}]");
            }
            rows.Add($"Legs {actor.name}: root={root.position.y:0.00} ground={(float.IsNaN(groundY)?"none":(groundY-root.position.y).ToString("0.00"))} visibleFeet={(lowest<float.MaxValue?(lowest-root.position.y).ToString("0.00"):"none")} model={(model?model.localPosition.ToString("0.00")+"x"+model.localScale.x.ToString("0.00"):"none")} lod={(root.GetComponentInChildren<LODGroup>()?"yes":"no")} clip={(clips.Length>0?clips[0].clip.name:"none")} parts={string.Join(" ",parts)}");
        }
        UnityEngine.Object.Destroy(mesh);
        ScreenCapture.CaptureScreenshot($"Artifacts/Recovery/{file}.png");
        yield return null;yield return null;
        // A second view from gameplay height, where the report was made.
        cam.transform.position=target+new Vector3(0,14f,-14f);cam.transform.LookAt(target+Vector3.up);
        yield return null;yield return null;
        ScreenCapture.CaptureScreenshot($"Artifacts/Recovery/{file}-gameplay.png");
        yield return null;yield return null;
        cam.transform.SetPositionAndRotation(keepPos,keepRot);
        if(rig)rig.enabled=rigOn;Time.timeScale=keep;
    }

    /// <summary>
    /// The street war between matchdays: rival corners appear once HQ stands; crew beat the holders and take one;
    /// it pays income; a guarded corner beats a retake; an empty corner is lost. The Matchday clock is held meanwhile.
    /// </summary>
    static IEnumerator TurfChecks(AgentController[] crew)
    {
        var data=GameManager.Data;var city=CityGameplay.Instance;float keep=Time.timeScale;
        bool Hold(){data.HomeMatchdayWait=0;return false;}
        HomeTerritorySystem.Ensure(data);
        var hq=data.HomeBuildings.First(b=>b!=null&&b.site==0);if(hq.level<1){hq.level=1;hq.targetLevel=1;hq.complete=true;}
        Time.timeScale=4;
        yield return Until(()=>Hold()||StreetTurfDirector.Instance&&StreetTurfDirector.Instance.Corners.Count==3,8);
        var turf=StreetTurfDirector.Instance;
        Check(turf&&turf.Corners.Count==3&&turf.Corners.All(c=>!c.ours),"Three rival-held street corners appear once HQ is built");
        if(!turf||turf.Corners.Count==0){Time.timeScale=keep;yield break;}
        var corner=turf.Corners[0];
        var squad=crew.Where(c=>c&&c.IsAlive).ToArray();
        foreach(var c in squad){Warp(c,corner.point+(city.Home-corner.point).normalized*14f);c.CommandArea(corner.point,false);}
        CameraPanTouchOnly.Instance?.TutorialFocus(corner.point);
        yield return Until(()=>Hold()||corner.lads.Count>0||corner.cleared,10);
        int moneyBefore=data.Money;
        rows.Add($"Turf: {corner.name} held by {corner.firm} x{corner.size} spawned={corner.lads.Count} crewDistance={CityBusinessSystem.HorizontalDistance(squad[0].transform.position,corner.point):0}m");
        yield return LegProbe(corner.lads.Where(l=>l).Cast<Component>().Take(2).Concat(squad.Take(1)),"rival-closeup");
        yield return new WaitForSecondsRealtime(1.5f);
        ScreenCapture.CaptureScreenshot("Artifacts/Recovery/street-turf-fight.png");
        yield return Until(()=>Hold()||corner.ours,60);
        rows.Add($"Turf capture: ours={corner.ours} cleared={corner.cleared} capture={corner.capture:0.0} standing={corner.Standing} money {moneyBefore}->{data.Money}");
        Check(corner.ours&&data.Money>=moneyBefore+StreetTurfDirector.HomeCaptureCash&&CampaignMissions.Steps(data,1).First(s=>s.id=="turf").Complete,
            "Crew beat the corner's holders, take it for cash and tick Take a street corner");
        yield return null;ScreenCapture.CaptureScreenshot("Artifacts/Recovery/street-turf-taken.png");
        if(corner.ours)
        {
            int cash=data.Money;corner.nextIncome=Time.time;
            yield return Until(()=>Hold()||data.Money>=cash+StreetTurfDirector.Income,4);
            Check(data.Money>=cash+StreetTurfDirector.Income,"A held corner pays protection money every minute");
            // Guarded: the crew are still posted on it, so the corner pays the guard bonus.
            rows.Add($"Corner income: {turf.IncomePerMinute}/min (base {StreetTurfDirector.Income}, guard bonus {StreetTurfDirector.GuardBonus})");
            Check(turf.IncomePerMinute==StreetTurfDirector.Income+StreetTurfDirector.GuardBonus,"A guarded corner pays the guard bonus (HUD +£/min)");
            // Rivals announce the retake first: the warning gives the player time to move people.
            corner.nextRetake=Time.time;
            yield return Until(()=>Hold()||corner.warned||corner.retaking,6);
            bool warnedFirst=corner.warned&&!corner.retaking;
            turf.TryAlert(out var alert,out _);
            float lead=corner.nextRetake-Time.time;
            rows.Add($"Retake warning: warned={corner.warned} lead={lead:0}s alert='{alert}'");
            Check(warnedFirst&&lead>StreetTurfDirector.WarnSeconds-3f&&!string.IsNullOrEmpty(alert),"Rivals announce a retake 30 s ahead and the HUD shows the threat");
            corner.nextRetake=Time.time; // skip the rest of the warning
            yield return Until(()=>Hold()||corner.retaking,6);
            bool launched=corner.retaking;
            yield return Until(()=>Hold()||!corner.retaking||!corner.ours,60);
            rows.Add($"Guarded retake: launched={launched} ours={corner.ours} retaking={corner.retaking} occupied={corner.occupied:0}");
            Check(launched&&corner.ours&&!corner.retaking,"Crew posted on a corner beat the rival retake and keep it");
            // Unguarded: everyone back to HQ, then the rivals come again.
            foreach(var c in squad){Warp(c,city.Home);c.CommandArea(city.Home,false);}
            yield return new WaitForSecondsRealtime(.5f);
            corner.nextRetake=Time.time;
            yield return Until(()=>Hold()||corner.warned,6);
            corner.nextRetake=Time.time; // skip the warning
            yield return Until(()=>Hold()||!corner.ours,90);
            rows.Add($"Unguarded retake: ours={corner.ours} retaking={corner.retaking} occupied={corner.occupied:0} standing={corner.Standing}");
            Check(!corner.ours&&StreetTurfDirector.OwnedCount(data,1)==0,"An empty corner is lost to the retake crew and stops paying");
        }
        foreach(var c in squad){Warp(c,city.Home);c.CommandArea(city.Home,false);}
        Hold();Time.timeScale=keep;
    }

    /// <summary>The core Matchday loop: announced raids, undefended loss, defended repel, consequences.</summary>
    static IEnumerator RaidChecks(AgentController[] crew)
    {
        var data=GameManager.Data;var raids=MatchdayRaidDirector.Instance;float keep=Time.timeScale;
        Check(raids,"Matchday raid director runs with the automatic Matchday");
        if(!raids){yield break;}
        Time.timeScale=4;
        yield return Until(()=>raids.Raids.Count>0||data.MatchdayStreet.raidsRepelled+data.MatchdayStreet.raidsLost>0,40);
        var first=raids.Raids.FirstOrDefault();
        rows.Add("First raid: "+(first==null?"<none>":$"{first.firm} x{first.size} -> {first.TargetName} phase={first.phase} dist={MatchdayRaidDirector.Distance(first):0}m"));
        rows.Add($"Scheduled raids so far: repelled={data.MatchdayStreet.raidsRepelled} lost={data.MatchdayStreet.raidsLost}");
        Check(first!=null&&first.marker&&first.label||data.MatchdayStreet.raidsRepelled+data.MatchdayStreet.raidsLost>0,"Scheduled raids launch with a world marker and resolve during Matchday");
        // Undefended: send everyone away from the fan route, then raid it.
        var city=CityGameplay.Instance;
        int moraleBefore=data.FanMorale,moneyBefore=data.Money,lostBefore=data.MatchdayStreet.raidsLost,repelledAtStart=data.MatchdayStreet.raidsRepelled;
        var pub=raids.TargetPoint(MatchdayRaidDirector.Target.FanRoute);
        foreach(var c in crew)if(c&&c.IsAlive&&CityBusinessSystem.HorizontalDistance(c.transform.position,pub)<30)Warp(c,city.Home);
        var lost=raids.LaunchRaid(MatchdayRaidDirector.Target.FanRoute,2,null,pub+(pub-city.Home).normalized*25);
        Check(lost!=null&&lost.lads.Count==2,"A raid spawns from rival turf even when the camera is elsewhere");
        if(lost!=null)
        {
            yield return Until(()=>!lost.Active,40);
            rows.Add($"Undefended raid: phase={lost.phase} why={lost.resolution} dist={MatchdayRaidDirector.Distance(lost):0}m escort="+string.Join("/",lost.lads.Select(l=>l?$"{l.IsEscorting}:{l.LastEscortFailure}":"gone"))+$" morale {moraleBefore}->{data.FanMorale} money {moneyBefore}->{data.Money}");
            // Another raid repelled meanwhile adds +3 morale; the fan-route loss must still show (-8).
            Check(data.MatchdayStreet.raidsLost>=lostBefore+1&&data.FanMorale<moraleBefore+3*(data.MatchdayStreet.raidsRepelled-repelledAtStart),"An undefended fan route is attacked: raid lost, morale and reputation fall");
        }
        // Defended: three crew guarding the pub meet two raiders. Unanswered police stops from earlier fights are released first.
        foreach(var stop in UnityEngine.Object.FindObjectsByType<PoliceIntervention>(FindObjectsSortMode.None))stop.Release();
        var route=raids.TargetPoint(MatchdayRaidDirector.Target.Pub);
        // A player sends fresh members: earlier random HQ raids can leave some crew badly hurt.
        var defenders=crew.Where(c=>c&&c.IsAlive&&!c.IsActivityLocked).OrderByDescending(c=>c.CurrentHp).Take(3).ToArray();
        foreach(var c in defenders){Warp(c,route);c.CommandArea(route,false);}
        yield return new WaitForSecondsRealtime(1);
        int repelledBefore=data.MatchdayStreet.raidsRepelled,lostBeforeHeld=data.MatchdayStreet.raidsLost;int cashBefore=data.Money;
        var held=raids.LaunchRaid(MatchdayRaidDirector.Target.Pub,2,null,route+(route-city.Home).normalized*25);
        if(held!=null)
        {
            yield return Until(()=>!held.Active,45);
            rows.Add($"Defended raid: phase={held.phase} why={held.resolution} standing={held.Standing} money {cashBefore}->{data.Money} defenders="+string.Join(",",defenders.Select(d=>d?$"{d.CurrentState}/{d.CurrentHp:0}hp/held={PoliceIntervention.HoldsCrew(d)}/{CityBusinessSystem.HorizontalDistance(d.transform.position,held.point):0}m":"gone")));
            // A scheduled raid lost elsewhere in the same window (HQ loot up to £200) is allowed for; the repel itself must pay.
            int otherLosses=(data.MatchdayStreet.raidsLost-lostBeforeHeld)*200;
            Check(held.phase==MatchdayRaidDirector.Phase.Repelled&&data.MatchdayStreet.raidsRepelled>=repelledBefore+1&&data.Money>=cashBefore+MatchdayRaidDirector.RepelCash-otherLosses,"Crew guarding the pub repel the raid and earn the reward");
        }
        else Check(false,"Crew guarding the pub repel the raid and earn the reward");
        ScreenCapture.CaptureScreenshot("Artifacts/Recovery/matchday-raid.png");yield return null;
        Time.timeScale=keep;
    }

    /// <summary>Menu → Away planner → real Riverside trip → Away Matchday → extraction home.</summary>
    static IEnumerator RunAwayMatchday()
    {
        LandscapeSceneBuilder.SetGameViewSize("1280x720");
        yield return Until(()=>Hit(Mode("AwayTrip"),out _),10);
        var data=GameManager.Data;int money=data.Money;
        Check(Click(Mode("AwayTrip")),"Unlocked Away mode receives its real menu click");
        yield return Until(()=>SceneManager.GetActiveScene().name=="DashboardScene"&&UnityEngine.Object.FindAnyObjectByType<LandscapeFrontEnd>());
        var planner=UnityEngine.Object.FindFirstObjectByType<PlanAwayTripController>(FindObjectsInactive.Include);
        yield return new WaitForSecondsRealtime(.5f);
        if(!planner||!planner.startTripBtn){Check(false,"Native Away planner is available");yield break;}
        var riverside=planner.destinations.First(destination=>destination.name=="Riverside");
        Check(Click(planner.startTripBtn),"Native planner launches the Riverside trip");
        yield return Until(()=>SceneManager.GetActiveScene().name=="Gameplay"&&!CityGameplay.HomeMode&&
            BattleManager.instance&&BattleManager.instance.BattleActive&&AwayExtractionSystem.Instance,90);
        data=GameManager.Data;
        Check(!CityGameplay.HomeMode&&data.LastSelectedDestination=="Riverside"&&data.Money==money-CampaignMissions.AwayFare(data,riverside.travelCost),"Riverside trip departs and charges the fare once");
        var step=CampaignMissions.Steps(data,2).FirstOrDefault(s=>s.id=="awaymatchday");
        Check(step.id=="awaymatchday"&&!step.Complete,"Riverside lists WIN THE AWAY END as a chapter step");
        // Corners and firms are their own tasks (covered by the turf checks); record them so extraction depends only on the Away Matchday.
        CampaignMissions.RecordRival(data,"Fixture rival A");CampaignMissions.RecordRival(data,"Fixture rival B");CampaignMissions.RecordTerritory(data,"Fixture zone");
        Check(!CampaignMissions.ReadyForExtraction(data),"Extraction waits for the Away Matchday");
        yield return AwayMatchdayChecks(data);
        var arrival=CityGameplay.Instance.Home;
        foreach(var traveller in BattleManager.instance.PlayerAgents.Where(member=>member&&member.IsAlive))Warp(traveller,arrival);
        int supplies=data.CitySupplies;
        AwayExtractionSystem.Instance.RequestExtraction();
        yield return Until(()=>data.LastAwayStockMission==2,40);
        Check(data.LastAwayStockMission==2&&data.CitySupplies==supplies+CampaignMissions.AwayStockDelivery&&data.CurrentLevel==3,
            "Extraction after the Away Matchday clears Riverside, sends supplies Home and unlocks North End");
    }
    /// <summary>Away Matchday on the real Riverside trip: start, ambush, kick-off at the away end, two pushes, full time.</summary>
    static IEnumerator AwayMatchdayChecks(PlayerData data)
    {
        var director=AwayMatchdayDirector.Instance;
        if(!director){Check(false,"Away Matchday director runs on an Away trip");yield break;}
        float keep=Time.timeScale;Time.timeScale=4;
        yield return Until(()=>director.Running,40);
        var state=director.State;
        Check(director.Running&&!string.IsNullOrEmpty(state.firm),"Away Matchday starts by itself on arrival with a named home firm ("+state.firm+", "+RivalVoice.Leader(state.firm)+")");
        var end=director.AwayEnd;
        int penBarriers=UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsSortMode.None).Count(t=>t.name=="Police crowd barrier"&&CityBusinessSystem.HorizontalDistance(t.position,end)<30);
        Check(penBarriers>=2,"The away end is penned by police crowd barriers ("+penBarriers+")");
        var travellers=BattleManager.instance.PlayerAgents.Where(a=>a&&a.IsAlive).ToArray();
        yield return Until(()=>state.ambushLaunched,40);
        Check(state.ambushLaunched,"The home firm ambushes the travellers on the walk to the ground");
        yield return Until(()=>state.ambushResult!=0,90);
        rows.Add($"Ambush: result={state.ambushResult} money={data.Money} rep={data.Reputation}");
        Check(state.ambushResult!=0,"The ambush resolves (beaten or escaped)");
        // Walk to the away end and GUARD it, as a player would.
        travellers=BattleManager.instance.PlayerAgents.Where(a=>a&&a.IsAlive).ToArray();
        for(int i=0;i<travellers.Length;i++){Warp(travellers[i],end+new Vector3((i%3-1)*2f,0,(i/3)*2f));travellers[i].CommandArea(end,false);}
        yield return Until(()=>state.kickoffChecked,60);
        Check(state.kickoffChecked&&state.crewAtKickoff>0,"Travellers at the away end count at kick-off ("+state.crewAtKickoff+")");
        yield return Until(()=>state.pushesLaunched>0,60);
        var cam=CameraPanTouchOnly.Instance;if(cam)cam.TutorialFrame(new Bounds(end,new Vector3(40,8,40)));
        Time.timeScale=1;yield return new WaitForSecondsRealtime(1.2f);
        ScreenCapture.CaptureScreenshot("Artifacts/Recovery/away-matchday-push.png");yield return null;Time.timeScale=4;
        yield return Until(()=>state.done,150);
        rows.Add($"Away diagnostics: timeScale={Time.timeScale} suppressed={GuidedCityTutorial.CombatSuppressed} battle={BattleManager.instance&&BattleManager.instance.BattleActive} popup={GamePopup.AnyOpen} policeStops={UnityEngine.Object.FindObjectsByType<PoliceIntervention>(FindObjectsSortMode.None).Length} crewAlive={BattleManager.instance.PlayerAgents.Count(a=>a&&a.IsAlive)} director={(bool)AwayMatchdayDirector.Instance} enabled={AwayMatchdayDirector.Instance&&AwayMatchdayDirector.Instance.isActiveAndEnabled} scene={SceneManager.GetActiveScene().name}");
        rows.Add($"Away Matchday: elapsed={state.elapsed:0} launched={state.pushesLaunched} pushesHeld={state.pushesHeld} lost={state.pushesLost} ambush={state.ambushResult} atKickoff={state.crewAtKickoff} card={director.LastScorecard?.Replace("\n"," / ")}");
        Check(state.done&&state.pushesHeld+state.pushesLost==2,"Both pushes on the away end resolve before full time");
        Check(state.pushesHeld>=1,"Members guarding the away end hold at least one push");
        Check(director.ScorecardShown&&director.LastScorecard.Contains("PUSHES HELD"),"Full time posts the Away scorecard with EXTRACT");
        Check(CampaignMissions.ActionCount(data,2,"awaymatchday")==1&&CampaignMissions.Steps(data,2).First(s=>s.id=="awaymatchday").Complete,"WIN THE AWAY END completes the chapter step");
        Check(CampaignMissions.ReadyForExtraction(data),"Extraction unlocks after the Away Matchday");
        GameManager.Save();var saved=SaveDataInLocal.DataLoad();
        Check(saved.AwayMatchday!=null&&saved.AwayMatchday.done&&saved.AwayMatchday.pushesHeld==state.pushesHeld,"Away Matchday result survives native save");
        Time.timeScale=1;yield return new WaitForSecondsRealtime(.6f);
        ScreenCapture.CaptureScreenshot("Artifacts/Recovery/away-matchday-fulltime.png");yield return null;
        Time.timeScale=keep;
    }
    static IEnumerator RunAutomaticMatchday()
    {
        LandscapeSceneBuilder.SetGameViewSize("1280x720");
        yield return new WaitForSecondsRealtime(2);SimpleShellLayout.ShowModes();yield return null;
        yield return Until(()=>Hit(Mode("HomeTerritory"),out _),8);
        Check(Click(Mode("HomeTerritory")),"Home opens through the native mode button");
        yield return Until(()=>BattleManager.instance&&BattleManager.instance.BattleActive&&StadiumMatchdayControl.Instance&&ModernCityHud.Instance,75);
        var owner=StadiumMatchdayActivity.Instance;
        if(!owner||!ModernCityHud.Instance){Check(false,"Home and stadium loaded");yield break;}
        var control=StadiumMatchdayControl.Instance;
        int shows=control.ScorecardShows;
        var hud=ModernCityHud.Instance;
        var frame=UnityEngine.Object.FindAnyObjectByType<LandscapeBattleHUD>().frame;
        var rig=CameraPanTouchOnly.Instance;
        var data=GameManager.Data;
        var city=CityGameplay.Instance;
        var battle=BattleManager.instance;
        var crew=battle.PlayerAgents.Where(actor=>actor&&actor.IsAlive).ToArray();
        int day=data.MatchDay,wins=data.BattleWins;
        control.Focus();
        yield return Until(()=>Hit(TutorialAnchor.Find("world.matchday"),out _),8);
        Check(Click(TutorialAnchor.Find("world.matchday"))&&!owner.HasStarted&&!Choice("START MATCHDAY"),
            "Stadium opens as a camera location without a start or setup button");
        yield return TurfChecks(crew);
        wins=data.BattleWins;
        yield return WheelChecks();
        yield return CameraDragActivityChecks("Home day");
        rig.TutorialFocus(city.Home);
        Time.timeScale=0;
        float waitBeforePause=data.HomeMatchdayWait;
        yield return new WaitForSecondsRealtime(.65f);
        Check(data.HomeMatchdayWait==waitBeforePause,"Paused Home does not advance the Matchday clock");
        Time.timeScale=5;
        yield return Until(()=>data.HomeMatchdayWait>=StadiumMatchdayActivity.FirstMatchdayDelay-4,60);
        var cameraAtHome=Camera.main.transform.position;
        var hudText=hud.CurrentInstruction;
        int money=data.Money,stock=data.CitySupplies;
        yield return Until(()=>owner.HasStarted&&data.MatchdayStreet?.arrivalWaves>0,60);
        Check(owner.HasStarted&&owner.StreetOperations.Automatic&&data.MatchdayStreet.arrivalWaves>0,
            "First Matchday and rail arrivals start from active Home time");
        Check(Vector3.Distance(cameraAtHome,Camera.main.transform.position)<2,"Automatic start leaves the camera at Home");
        Check(hud.CurrentInstruction==hudText&&data.Money>=money&&data.CitySupplies>=stock&&!GamePopup.AnyOpen,
            "Automatic start preserves the Home goal with no setup charge or modal");
        yield return BarrierChecks(crew);
        {
            int cordonProps=UnityEngine.Object.FindObjectsByType<MatchdayBarrierLife>(FindObjectsSortMode.None)
                .Sum(life=>life.GetComponentsInChildren<Transform>(true).Count(t=>t.name=="MatchdayTrafficCone"||t.name=="MatchdayPoliceTape"||t.name=="MatchdayFloodlight"));
            Check(cordonProps>=4,"Live road cordons carry cones, police tape and a floodlight ("+cordonProps+" props)");
            var dressing=owner.GetComponent<MatchdayDressing>();
            rows.Add($"Matchday dressing: props={dressing?.PlacedProps} triangles={dressing?.Triangles} shown={dressing?.Shown}");
            Check(dressing&&dressing.Shown&&dressing.PlacedProps>=8&&dressing.Triangles<6000,
                "Blender Matchday dressing is placed on walkable ground around the stadium within a low-end triangle budget");
            float keep=Time.timeScale;Time.timeScale=1;
            rig.TutorialFrame(new Bounds(owner.StadiumApproach+owner.transform.forward*-16f,new Vector3(46,8,46)));
            yield return new WaitForSecondsRealtime(1.2f);
            ScreenCapture.CaptureScreenshot("Artifacts/Recovery/matchday-dressing-ingame.png");yield return null;
            var cordon=UnityEngine.Object.FindObjectsByType<MatchdayBarrierLife>(FindObjectsSortMode.None).FirstOrDefault();
            if(cordon)
            {
                rig.TutorialFrame(new Bounds(cordon.transform.position,new Vector3(26,6,26)));
                yield return new WaitForSecondsRealtime(1.2f);
                ScreenCapture.CaptureScreenshot("Artifacts/Recovery/matchday-cordon-ingame.png");yield return null;
            }
            rig.TutorialFocus(city.Home);Time.timeScale=keep;
        }
        // Run after the cordon checks: these stages take ~90 s and cordons clear on their own clock.
        yield return CheckpointChecks();
        yield return CameraDragActivityChecks("Matchday");
        yield return SupporterLegCapture();
        yield return LegVariantProbe();
        yield return FootSlipProbe();
        {
            float keep=Time.timeScale;Time.timeScale=1;
            yield return new WaitForSecondsRealtime(.6f);
            TextMeshProUGUI Title(int i)=>frame.GetComponentsInChildren<TextMeshProUGUI>(true).FirstOrDefault(t=>t.name=="ObjectiveTitle"+i);
            var titles=Enumerable.Range(0,4).Select(i=>Title(i)?.text??"").ToArray();rows.Add("Matchday objectives: "+string.Join(" | ",titles));
            Check(MatchdayDuties.Showing&&titles.Contains("Repel the raids")&&titles.Contains("Guard your HQ")&&titles.Any(t=>t.StartsWith("Patrol")||t.StartsWith("Defend")),
                "Matchday objectives show raids and live duties instead of onboarding chores");
            var headline=frame.Find("LiveMatchday/Headline")?.GetComponent<TextMeshProUGUI>();
            rows.Add("Matchday strip: "+(headline?headline.text:"<none>"));
            Check(headline&&headline.text.StartsWith("MATCHDAY · ")&&headline.text.Length>14,"Matchday strip carries one concrete instruction");
            var hqGuard=crew.Skip(1).FirstOrDefault(c=>c&&c.IsAlive)??crew[0];
            Warp(hqGuard,city.Home+Vector3.right*3);hqGuard.CommandArea(city.Home+Vector3.right*3,false);
            bool HqGuarded()=>MatchdayDuties.Current().Any(d=>d.title=="Guard your HQ"&&d.done);
            yield return Until(HqGuarded,10);
            Check(HqGuarded(),"Putting a member on GUARD at HQ ticks the Guard your HQ duty");
            ScreenCapture.CaptureScreenshot("Artifacts/Recovery/matchday-duties-hud.png");yield return null;
            Time.timeScale=keep;
        }
        yield return RaidChecks(crew);
        var strip=frame.Find("LiveMatchday");
        yield return Until(()=>strip&&strip.gameObject.activeInHierarchy,5);
        Check(strip&&strip.gameObject.activeInHierarchy&&strip.Find("View"),"Live Matchday uses one compact View action");
        ScreenCapture.CaptureScreenshot("Artifacts/Recovery/automatic-matchday-home.png");
        yield return Until(()=>owner.ElapsedSeconds>=125,65);
        Check(data.MatchdayStreet.gateChoice>0,"Stadium opens its gate automatically");
        Check(data.CityRoadIncidents.Any(road=>road.day==day&&road.matchdayCordon&&road.cleared&&!road.clearanceRequested),
            "Police automatically clear an unattended roadblock");
        yield return Until(()=>data.MatchdayStreet.guardResolved||owner.IsAftermath,50);
        owner.CaptureState();
        rows.Add($"Reinforcements: guarded={data.MatchdayStreet.guarded} firm={data.MatchdayStreet.reinforcedBy} groups="+string.Join(",",data.MatchdayGroups.Select(g=>g.name+":"+g.task)));
        // The task label moves on once the squad reaches the approach, so the dispatched firm is the durable evidence.
        Check(!data.MatchdayStreet.guarded&&(data.MatchdayGroups.Any(group=>group.task=="REINFORCEMENTS")||
            !string.IsNullOrEmpty(data.MatchdayStreet.reinforcedBy)&&data.MatchdayGroups.Any(group=>group.name==data.MatchdayStreet.reinforcedBy)),
            "Ignoring the optional guard dispatches a named rival group into the city");
        yield return Until(()=>control.ScorecardShows>shows||data.MatchDay>day,150);
        Time.timeScale=1;
        string scoreText=HooliganManager.UIKit.ResultModal.AllText;   // UI pass 22 Dec: the full-time card is the ResultModal now
        rows.Add($"Aftermath panel: shows={control.ScorecardShows - shows} open={control.ScorecardOpen} skip={control.ScorecardSkip} aftermath={owner.IsAftermath} day={data.MatchDay} text="+(control.LastScorecard??"<none>").Replace("\n"," / ")+
            " ui="+(scoreText.Length>0?scoreText.Replace("\n"," / "):"<none>"));
        string card=control.LastScorecard??"";
        Check(control.ScorecardShows>shows&&card.Contains("CORDONS HELD "+data.MatchdayStreet.barriersHeld)&&
            card.Contains("BROKEN "+data.MatchdayStreet.barriersBroken)&&card.Contains("RAIDS REPELLED")&&card.Contains("AWAY CREDIT"),
            "Full time opens the aftermath panel with raids, cordons held/broken and Away credit");
        Check(control.ScorecardOpen&&scoreText.Contains("CORDONS HELD")&&Choice("CONTINUE")!=null&&AgentSelectionManager.BlocksWorldTap(),
            "The aftermath panel is on screen with a CONTINUE action");
        if(owner.IsAftermath)
        {
            float keep=Time.timeScale;Time.timeScale=1;yield return new WaitForSecondsRealtime(.4f);
            ScreenCapture.CaptureScreenshot("Artifacts/Recovery/matchday-aftermath-home.png");yield return null;
            var viewButton=frame.Find("LiveMatchday/View")?.GetComponent<Button>();
            bool viewed=Click(viewButton);
            yield return new WaitForSecondsRealtime(1.2f);
            Check(viewed&&control.ScorecardOpen&&Choice("CONTINUE"),"VIEW at full time takes the camera to the stadium with the scorecard open");
            ScreenCapture.CaptureScreenshot("Artifacts/Recovery/matchday-aftermath-scorecard.png");yield return null;
        }
        Time.timeScale=5;
        yield return Until(()=>data.MatchDay>day,150);
        Check(!control.ScorecardOpen,"The aftermath scorecard closes when the calendar moves to the next day");
        rows.Add($"Calendar diagnostics: day={day} now={data.MatchDay} credit={data.MatchdayTravelCredit} actions={CampaignMissions.ActionCount(data,1,"matchday")} popup={GamePopup.AnyOpen} sameCity={CityGameplay.Instance==city} sameBattle={BattleManager.instance==battle} phaseAftermath={owner.IsAftermath} elapsed={owner.ElapsedSeconds:0} phaseSeconds={data.MatchdayPhaseSeconds:0} stockRescue={data.ActiveStockRescue!=null} atmosphere={owner.AtmosphereReady} automatic={owner.StreetOperations.Automatic} suppressed={GuidedCityTutorial.CombatSuppressed} resolved={data.MatchdayIncidentResolved} timeScale={Time.timeScale}");
        Check(data.MatchDay==day+1&&CityGameplay.Instance==city&&BattleManager.instance==battle&&
            data.MatchdayTravelCredit>=100&&CampaignMissions.ActionCount(data,1,"matchday")==1&&!GamePopup.AnyOpen,
            "Unattended Matchday completes once and advances the calendar in the same Home scene");
        Check(data.BattleWins==wins&&data.PoliceHeat<10,
            "Unattended crowd fights do not send idle crew on a citywide chase or max the player's heat");

        yield return Until(()=>owner.StreetOperations.GuardAvailable,80);
        Check(data.MatchDay==day+1&&owner.StreetOperations.GuardAvailable,"A second Matchday runs automatically");
        if(!owner.StreetOperations.GuardAvailable)yield break;
        Time.timeScale=1;
        var selection=AgentSelectionManager.instance;
        var guard=owner.StreetOperations.GuardPoint;
        var homePath=new NavMeshPath();
        var crewNav=crew[0].GetComponent<NavMeshAgent>();
        if(NavMesh.CalculatePath(crew[0].transform.position,guard,crewNav.areaMask,homePath)&&homePath.status==NavMeshPathStatus.PathComplete)
        {
            var corners=homePath.corners;
            float distance=0;
            for(int index=1;index<corners.Length;index++)distance+=Vector3.Distance(corners[index-1],corners[index]);
            rows.Add($"Crew to guard post is {distance:0}m on the walking mesh.");
        }
        Warp(crew[0],guard+Vector3.right*9);
        Warp(crew[1],city.Home);
        crew[1].CommandArea(city.Home,false);
        int homeOrder=crew[1].OrderRevision;
        selection.DeselectAll();selection.Select(crew[0]);
        var quick=frame.Find("ReferenceCommands/Command2")?.GetComponent<Button>();
        yield return Until(()=>Hit(quick,out _),6);
        Check(Click(quick)&&RtsGestureController.Instance.Mode==RtsGestureController.InputMode.GuardArea,
            "Selected crew can arm the real RTS Guard command directly from the HUD");
        RtsGestureController.Instance.Cancel();
        var view=strip.Find("View").GetComponent<Button>();
        Check(Click(view),"The Matchday View action opens the current guard opportunity");
        yield return Until(()=>Hit(Choice("GUARD HERE"),out _),8);
        Check(Click(Choice("GUARD HERE"))&&crew[0].CurrentOrder==AgentController.StandingOrder.Guard&&
            crew[1].OrderRevision==homeOrder,"Guard Here orders the chosen crew while the Home guard keeps working");
        yield return Until(()=>data.MatchdayStreet.guarded,35);
        Check(data.MatchdayStreet.guarded&&CityBusinessSystem.HorizontalDistance(crew[0].transform.position,guard)<12,
            "Actual guard presence protects home fans before resolving the optional event");
        ScreenCapture.CaptureScreenshot("Artifacts/Recovery/automatic-matchday-guard.png");
        GameManager.Save();
        var saved=SaveDataInLocal.DataLoad();
        Check(saved.MatchdayStreet.automatic&&saved.MatchdayStreet.guarded&&saved.MatchdayStartedDay==day+1,
            "Save retains the active fixture and resolved guard outcome");
    }
}
public sealed class ModeWorldTestRunner:MonoBehaviour{}
#endif
