using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>Playable police career: patrol, respond, detain, escort, book, complete shift.</summary>
public sealed class PoliceCityMode : MonoBehaviour
{
    public static bool Active {get;private set;}
    public static PoliceCityMode Instance {get;private set;}
    public static PoliceCampaignData Career {get;private set;}
    static PlayerData firm;
    static bool priorHome;
    public bool Ready {get;private set;}
    public bool IsDispatchOpen=>sheet&&sheet.activeInHierarchy;
    public Vector3 Station {get;private set;}
    public IReadOnlyList<Vector3> PatrolPoints=>patrolPoints;
    public IReadOnlyList<PoliceCallData> Calls=>Career?.calls;
    public string CurrentObjective=>Goal();
    public int SelectedOfficerCount=>AgentSelectionManager.instance?.SelectedAgents.Count(a=>a&&a.IsAlive&&!PolicePatrolVehicle.IsMounted(a))??0;
    public bool IsVanSelected=>PolicePatrolVehicle.Instance&&PolicePatrolVehicle.Instance.Selected;
    public PoliceCrowdOperations CrowdOperations {get;private set;}
    /// <summary>Story chapter director (Docs/Recovery/Police_Mode_Story.md) while an authored chapter is this shift.</summary>
    public PoliceChapterOne Story {get;private set;}
    bool StoryShift=>Career!=null&&Career.storyChapter==1&&!Career.completedShiftKeys.Contains("shift-"+Career.shift);
    public PoliceCallData PrimaryArrestCall=>Career?.calls.FirstOrDefault(c=>c.kind==1&&!c.id.Contains(":crowd:"));
    public int PrimaryArrestCallIndex=>PrimaryArrestCall!=null?Career.calls.IndexOf(PrimaryArrestCall):-1;
    public CityRoadIncidentSystem.RoadIncident TutorialRoadIncident=>CityRoadIncidentSystem.Instance?CityRoadIncidentSystem.Instance.GetIncident(Career.PoliceTutorialRoadId):null;
    public int TutorialRoadOfficerCount=>CityRoadIncidentSystem.Instance?CityRoadIncidentSystem.Instance.PresentOfficerCount(Career.PoliceTutorialRoadId):0;
    public string EnsureTutorialRoadIncident()
    {
        var system=CityRoadIncidentSystem.Ensure();var existing=TutorialRoadIncident;
        if(existing!=null)return existing.Id;
        existing=system.ActiveIncidents.FirstOrDefault(i=>i.RequiresTow);
        if(existing==null)for(int i=0;i<6&&existing==null;i++)system.TryCreateIncident(Station+new Vector3(i%2==0?35:-35,0,25+i*12),2,out existing);
        if(existing!=null){Career.PoliceTutorialRoadId=existing.Id;Save();}
        return existing?.Id;
    }
    public bool DriveVanToStation()
    {
        var van=PolicePatrolVehicle.Instance;if(!van)return false;
        bool accepted=van.DriveTo(Station);Report(accepted?"Patrol van returning to station. Park, then BOOK AT STATION to unload and walk the suspect to booking.":van.Status);return accepted;
    }
    readonly Vector3[] patrolPoints=new Vector3[3];
    readonly float[] patrolProgress=new float[3];
    readonly List<GameObject> markers=new List<GameObject>();
    readonly Dictionary<string,GameObject> callMarkers=new Dictionary<string,GameObject>();
    readonly Dictionary<string,EnemyController> suspects=new Dictionary<string,EnemyController>();
    readonly Dictionary<string,AgentController[]> responseCrews=new Dictionary<string,AgentController[]>();
    readonly Dictionary<string,int[]> responseRevisions=new Dictionary<string,int[]>();
    readonly Dictionary<string,int> escortRevisions=new Dictionary<string,int>();
    readonly Dictionary<string,float> escortNext=new Dictionary<string,float>();
    readonly List<TextMeshProUGUI> officerLabels=new List<TextMeshProUGUI>();
    readonly List<Button> officerButtons=new List<Button>();
    // M3: ARREST orders walking to a suspect; detentions that escort themselves; dispatch timeline state.
    readonly Dictionary<string,(AgentController officer,int revision)> pendingArrests=new Dictionary<string,(AgentController,int)>();
    readonly HashSet<string> autoEscort=new HashSet<string>(),announced=new HashSet<string>(),warned=new HashSet<string>();
    readonly List<string> log=new List<string>();
    // M3 Matchday calls: visible marching firms and fallen barriers.
    readonly Dictionary<string,List<EnemyController>> marchers=new Dictionary<string,List<EnemyController>>();
    readonly Dictionary<string,Vector3> marchOrigins=new Dictionary<string,Vector3>();
    readonly Dictionary<string,Transform> barriers=new Dictionary<string,Transform>();
    GameObject hqDecor;
    readonly TextMeshProUGUI[] logLines=new TextMeshProUGUI[3];
    readonly ReferenceObjectiveTick[] ticks=new ReferenceObjectiveTick[4];
    readonly TextMeshProUGUI[] taskTitles=new TextMeshProUGUI[4],taskProgress=new TextMeshProUGUI[4];
    RectTransform frame,coachStrip,commandDock;
    GameObject sheet;
    RectTransform callRows;
    TextMeshProUGUI caption,shiftTitle,coachText,coachLabel,commandHint,squadTitle;
    Button coachButton;
    Button vehicleSelect,vehicleAction,vehicleStop;
    TextMeshProUGUI vehicleStatus;
    float saveClock,uiClock;
    string lastReceipt;
    int focusedCall;
    string receipt="Tap an officer, then tap the street to MOVE. Tap another officer to add them.";

    public static void Launch(bool fresh=false)
    {
        if(Active){Instance?.OpenDispatch();return;}
        if(!GameData.instance){Debug.LogError("Police mode requires the loaded campaign service.");return;}
        if(BattleManager.instance)BattleManager.instance.PersistBattleProgress();
        firm=GameData.instance.PlayerData;priorHome=CityGameplay.HomeMode;
        Career=fresh?PoliceCampaignStore.Create():PoliceCampaignStore.LoadOrCreate();
        Active=true;CityGameplay.HomeMode=true;GameData.instance.PlayerData=Career.officers;
        var host=new GameObject("Police Career Session");DontDestroyOnLoad(host);host.AddComponent<PoliceCityMode>();
        GameManager.PendingBattleMode=BattleManager.BattleMode.RivalFight;GameManager.PendingEnemyCount=6;GameManager.PendingEnemyStrength=12;
        GameManager.PendingBattleReward=0;GameManager.PendingEnemyFirmName="CITY INCIDENTS";
        GameManager.LoadScene("Gameplay","POLICE PATROL","Your officers. Your patrol routes. Your dispatch decisions.");
    }
    void Awake(){Instance=this;SceneManager.sceneLoaded+=Loaded;}
    void Loaded(Scene scene,LoadSceneMode mode)
    {
        if(!Active)return;
        if(scene.name=="Gameplay"){Ready=false;StartCoroutine(PrepareCity());}
        else if(scene.name==GameManager.SCENE_MAIN_MENU)RestoreFirm();
    }
    IEnumerator PrepareCity()
    {
        float until=Time.realtimeSinceStartup+90;
        while((!BattleManager.instance||!BattleManager.instance.BattleActive||!CityGameplay.Instance||CityGameplay.Instance.Locations?.Length<9)&&Time.realtimeSinceStartup<until)yield return null;
        if(!BattleManager.instance||!CityGameplay.Instance){Debug.LogError("Police city did not become ready.");yield break;}
        var city=CityGameplay.Instance;
        Station=OpenPoint(CityLandmarks.Police(city.Home).Point,city.Home);
        // The first patrol is a short walk. Subsequent checks grow into the city.
        for(int i=0;i<3;i++)patrolPoints[i]=ConnectedPatrolPoint(i);
        foreach(var enemy in BattleManager.instance.EnemyAgents.ToArray())if(enemy)enemy.gameObject.SetActive(false);
        SuppressFirmPresentation();
        foreach(var member in BattleManager.instance.PlayerAgents)
        {
            if(!member)continue;member.SetCinematicIdle(false);member.SetActivityLocked(false,Station);
            CrewKit.PaintShirt(member.transform,new Color(.12f,.38f,.85f));
            UnitAffiliationMarker.Attach(member.transform,new Color(.15f,.65f,1f),1.25f,true);
            var saved=Career.positions.FirstOrDefault(p=>p.id==member.Data.AgentId);
            if(saved==null){var nav=member.GetComponent<NavMeshAgent>();if(nav&&nav.isOnNavMesh)nav.Warp(CityGameplay.ReachableApproach(Station,Station+Vector3.right*BattleManager.instance.PlayerAgents.ToList().IndexOf(member)*2));}
            if(saved!=null)
            {
                var point=CityGameplay.ReachableApproach(Station,saved.position);
                var nav=member.GetComponent<NavMeshAgent>();if(nav&&nav.isOnNavMesh)nav.Warp(point);
                if(saved.duty=="Guard")
                {
                    if(saved.dutyVersion>0&&saved.rectangularGuard)member.CommandGuard(new Bounds(saved.guardCenter,saved.guardSize),saved.guardPost);
                    else if(saved.dutyVersion>0)member.CommandArea(saved.guardPost,false);
                    else member.CommandGuard(new Bounds(saved.destination,new Vector3(12,8,12)));
                }
                else if(saved.duty=="Patrol")
                {
                    if(saved.dutyVersion>0)member.RestorePatrol(saved.patrolA,saved.patrolB,saved.patrolReturning);
                    else member.CommandPatrol(point,saved.destination);
                }
                else if(saved.duty=="MovingToPoint")member.TryCommandMoveTo(saved.destination);
            }
        }
        foreach(var call in Career.calls)if(call.state==2){call.state=1;call.progress=0;}
        AgentSelectionManager.instance?.DeselectAll();
        var car1=PolicePatrolVehicle.Create(this,Career.vehicle,0);
        var car2=Career.garage2?PolicePatrolVehicle.Create(this,Career.vehicle2,1):null;
        bool story=StoryShift;
        if(story)Career.PoliceTutorialRequired=false;
        BuildMarkers();
        if(car1)car1.RestoreSuspects(Career.vehicle?.suspectCallIds);
        if(car2)car2.RestoreSuspects(Career.vehicle2?.suspectCallIds);
        foreach(var call in Career.calls)if(call.inVehicle&&!PolicePatrolVehicle.AnyHasSuspect(call.id))call.inVehicle=false;
        BuildHqDecor();
        PoliceRecoveryVehicle.Restore(Career.recoveryVehicle);
        CrowdOperations=gameObject.GetComponent<PoliceCrowdOperations>();if(!CrowdOperations)CrowdOperations=gameObject.AddComponent<PoliceCrowdOperations>();CrowdOperations.Initialize(this);
        if(story){CrowdOperations.enabled=false;Story=PoliceChapterOne.Begin(this);PoliceStreetGangs.Begin(this);}
        BuildHud();
        CameraPanTouchOnly.Instance?.FocusOn(Station);
        Ready=true;Save();GuidedCityTutorial.Ensure();
    }
    void SuppressFirmPresentation()
    {
        // Keep scene, traffic, pedestrian ambience, free camera and input backend.
        foreach(var behaviour in FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None))
        {
            string type=behaviour.GetType().Name;
            if(type=="ModernCityHud"||type=="HomeTerritorySystem"||type=="CityMissionHUD"||type=="CityGameplay"||
                type=="CityOperationsSystem"||type=="CityBusinessSystem"||type=="CityDevelopmentSystem"||
                type=="LivePoliceSystem"||type=="StadiumMatchdayActivity"||
                type=="MatchdayStrategySystem"||type=="CityActionSystem"||type=="CityLifeActivity"||type=="CityLocationLabel"||
                type=="RecruitmentPin"||type=="RecoveryWardPin"||type=="GangArea"||type=="GangScreenChoice"||type=="TerritoryControlPoint")behaviour.enabled=false;
        }
        foreach(var bubble in FindObjectsByType<WorldInteractBubble>(FindObjectsSortMode.None))bubble.Hide();
        foreach(var bar in FindObjectsByType<WorldChoiceBar>(FindObjectsSortMode.None))bar.Hide();
        foreach(var hud in FindObjectsByType<LandscapeBattleHUD>(FindObjectsSortMode.None))if(hud.frame)hud.frame.gameObject.SetActive(false);
        foreach(var canvas in FindObjectsByType<Canvas>(FindObjectsSortMode.None))
            if(new[]{"WorldButtonCanvas","MissionPanelCanvas","CityOperationsCanvas","CityDevelopmentCanvas"}.Contains(canvas.name))canvas.gameObject.SetActive(false);
        foreach(var text in FindObjectsByType<TextMeshPro>(FindObjectsSortMode.None))
            if(text.name=="ZoneLabel")text.gameObject.SetActive(false);
        foreach(var marker in FindObjectsByType<LineRenderer>(FindObjectsSortMode.None))
            if(marker.name.Contains("Zone")||marker.name.Contains("Ring"))
                if(!marker.GetComponentInParent<AgentController>())marker.enabled=false;
        if(GamePopup.AnyOpen)GamePopup.Instance.Hide();CityUiSheets.CloseCurrent();
    }
    Vector3 ConnectedPatrolPoint(int ordinal)
    {
        for(int pass=0;pass<2;pass++)for(int ring=0;ring<5;ring++)for(int n=0;n<12;n++)
        {
            float angle=(ordinal*4+n)*Mathf.PI/6;
            var guess=Station+new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle))*(28+ring*18);
            var point=CityGameplay.ReachableApproach(Station,guess);
            if(CityBusinessSystem.HorizontalDistance(point,Station)<16)continue;
            if(pass==0&&!CameraClear(point))continue;
            bool distinct=true;for(int previous=0;previous<ordinal;previous++)if(CityBusinessSystem.HorizontalDistance(point,patrolPoints[previous])<12)distinct=false;
            if(distinct)return point;
        }
        Debug.LogError("No distinct connected police patrol point "+ordinal);return Station;
    }
    void BuildMarkers()
    {
        responseCrews.Clear();responseRevisions.Clear();escortRevisions.Clear();escortNext.Clear();Array.Clear(patrolProgress,0,patrolProgress.Length);
        foreach(var old in markers)if(old)Destroy(old);markers.Clear();barriers.Clear();callMarkers.Clear();suspects.Clear();
        AddMarker("POLICE STATION\nBOOKING & SHIFT BRIEF",Station,new Color(.12f,.5f,1f),8);
        // Story chapters replace the patrol checks with authored tasks.
        if(!StoryShift)for(int i=0;i<3;i++)AddMarker("PATROL CHECK "+(i+1),patrolPoints[i],new Color(.2f,.75f,1f),4);
        var city=CityGameplay.Instance;
        foreach(var call in Career.calls)
        {
            Vector3 location=CityGameplay.ReachableApproach(Station,city.Locations[Mathf.Clamp(call.location,0,city.Locations.Length-1)]);
            // Saved locations are validated; no mandatory target uses a one-way street.
            // Top-view rule: every call point is an open street the camera can see (no roof, canopy or wall in the way).
            if(!call.positioned){call.suspectPosition=OpenPoint(location);call.positioned=true;}
            else{call.suspectPosition=CityGameplay.ReachableApproach(Station,call.suspectPosition);if(call.state<2&&!CameraClear(call.suspectPosition))call.suspectPosition=OpenPoint(call.suspectPosition);}
            if(call.state>=4||!Reported(call))continue;
            announced.Add(call.id);
            callMarkers[call.id]=AddMarker(call.title,call.suspectPosition,new Color(1f,.72f,.15f),6);
            SpawnMatchdayProps(call);
            if(call.kind==1&&call.state>=1)SpawnSuspect(call);
        }
    }
    GameObject AddMarker(string label,Vector3 point,Color color,float radius)
    {
        var root=new GameObject("Police "+label);root.transform.position=point;markers.Add(root);
        ZoneVolumeFactory.Create(root.transform,color,radius,.08f);
        var text=ZoneLabelUtil.Create(root.transform,label,3.5f,5f);text.color=color;
        return root;
    }
    EnemyController SpawnSuspect(PoliceCallData call)
    {
        if(suspects.TryGetValue(call.id,out var existing)&&existing)return existing;
        var suspect=BattleManager.instance.SpawnMatchdayFighter(call.suspectPosition,"IDENTIFIED SUSPECT",new Color(.9f,.45f,.12f),100,0,MatchdayUnitRole.RivalSupporter,"REPORTED SHOPLIFTING");
        if(suspect){suspect.HoldFire(true);suspect.SetCinematicIdle(true);suspect.isHostile=false;var march=suspect.GetComponent<MatchdayMarch>();if(march)march.enabled=false;suspects[call.id]=suspect;}
        return suspect;
    }
    public EnemyController GetSuspect(PoliceCallData call)=>SpawnSuspect(call);
    public void SaveCareerProgress()=>Save();
    public string LastReport=>receipt;
    public void Report(string message){receipt=message;CityGameplay.Instance?.PostEvent(message);}
    public PoliceCallData RegisterCrowdSuspect(string id,EnemyController actor)
    {
        var existing=Career.calls.FirstOrDefault(c=>c.id==id);if(existing!=null)return existing;
        if(!actor||!actor.IsAlive)return null;
        var call=new PoliceCallData{id=id,title="CLASH SUSPECT",detail="Identified after crowd control. Arrest or accept the offered bribe with integrity consequences.",kind=1,state=1,positioned=true,suspectPosition=actor.transform.position,bribeOffer=240};
        Career.calls.Add(call);suspects[id]=actor;actor.HoldFire(true);actor.SetCinematicIdle(true);actor.isHostile=false;
        callMarkers[id]=AddMarker(call.title,call.suspectPosition,LandscapeUI.Gold,4);Save();return call;
    }
    public void CaptureState()
    {
        if(!Active||Career==null)return;
        foreach(var pair in suspects)if(pair.Value)
        {var call=Career.calls.Find(c=>c.id==pair.Key);if(call!=null)call.suspectPosition=pair.Value.transform.position;}
        if(BattleManager.instance&&Ready)
        {
            foreach(var car in PolicePatrolVehicle.All)if(car){if(car.Index==0)Career.vehicle=car.Capture();else Career.vehicle2=car.Capture();}
            if(PoliceRecoveryVehicle.Instance)Career.recoveryVehicle=PoliceRecoveryVehicle.Instance.Capture();
            Career.positions.Clear();
            foreach(var member in BattleManager.instance.PlayerAgents)if(member)
            {
                member.SyncHpToData();
                Career.positions.Add(new PoliceOfficerSave{id=member.Data.AgentId,position=member.transform.position,destination=member.CommandDestination,
                    duty=member.CurrentOrder!=AgentController.StandingOrder.None?member.CurrentOrder.ToString():member.CurrentState.ToString(),
                    dutyVersion=1,patrolA=member.DutyStart,patrolB=member.DutyEnd,patrolReturning=member.PatrolReturning,
                    rectangularGuard=member.IsRectangularGuard,guardCenter=member.GuardRegion.center,guardSize=member.GuardRegion.size,guardPost=member.DutyEnd});
            }
        }
    }
    static void Save(){if(Active)PoliceCampaignStore.Save(GameManager.Data);}
    void Update()
    {
        if(!Active||!Ready||Career==null||!BattleManager.instance)return;
        float dt=Time.deltaTime;
        foreach(var actor in BattleManager.instance.PlayerAgents)if(actor&&actor.IsAlive){actor.FightPace=Career.morale<35?.8f:1.05f;PoliceOfficerKit.Ensure(actor);}
        Career.officers.FanMorale=Career.morale;
        if(!Career.completedShiftKeys.Contains("shift-"+Career.shift))Career.shiftClock+=dt;
        if(!Story)PatrolTick(dt);CallTick(dt);ArrestTick();MatchdayTick(dt);saveClock+=dt;
        if(saveClock>=10){saveClock=0;Save();}
        if(Time.unscaledTime>=uiClock){uiClock=Time.unscaledTime+.2f;RefreshHud();}
    }
    void PatrolTick(float dt)
    {
        for(int i=0;i<3;i++)
        {
            if(Career.patrolChecks.Contains(i))continue;
            bool covered=BattleManager.instance.PlayerAgents.Any(a=>a&&a.IsAlive&&!PolicePatrolVehicle.IsMounted(a)&&Vector3.Distance(a.transform.position,patrolPoints[i])<9);
            if(covered)patrolProgress[i]+=dt;
            if(patrolProgress[i]<6)continue;
            Career.patrolChecks.Add(i);receipt="Patrol check "+(i+1)+" complete. Other officers keep their duties.";Save();
        }
    }
    AgentController Assigned(PoliceCallData call)=>BattleManager.instance.PlayerAgents.FirstOrDefault(a=>a&&a.IsAlive&&!PolicePatrolVehicle.IsMounted(a)&&a.Data.AgentId==call.assignedOfficerId);
    public Vector3 CallActionPoint(PoliceCallData call)
    {
        if(call==null)return Station;
        // Booking belongs at the station only while there is a living escort.
        // A handover belongs beside the waiting suspect, wherever they stopped.
        if(call.state==3&&Assigned(call))return Station;
        return suspects.TryGetValue(call.id,out var suspect)&&suspect?suspect.transform.position:call.suspectPosition;
    }
    void CallTick(float dt)
    {
        foreach(var call in Career.calls)
        {
            if(call.state>=4)continue;
            if(!Reported(call))
            {
                // Dispatch warns 15 s ahead so the player can free an officer in time.
                int lead=Career.cctvRoom?30:15;
                if(call.appearAt-Career.shiftClock<=lead&&warned.Add(call.id))Report((Career.cctvRoom?"CCTV: ":"DISPATCH: ")+call.title+" expected at "+PlaceName(call)+" in "+lead+"s. Keep an officer free.");
                continue;
            }
            if(announced.Add(call.id))
            {
                if(!callMarkers.ContainsKey(call.id))callMarkers[call.id]=AddMarker(call.title,call.suspectPosition,new Color(1f,.72f,.15f),6);
                SpawnMatchdayProps(call);
                Report("NEW CALL: "+call.title+" · "+PlaceName(call)+" · needs "+Need(call)+" · "+Mathf.RoundToInt(call.responseWindow)+"s to respond.");
                GameFeedback.Emit(GameFeedbackEvent.Warning,call.suspectPosition);Save();
            }
            if(call.state==0&&!call.late&&!responseCrews.ContainsKey(call.id)&&Career.shiftClock>call.appearAt+call.responseWindow)
            {
                // A late call costs trust and the grade, never a game over. It still needs officers.
                call.late=true;Career.trust=Mathf.Max(0,Career.trust-5);Report("LATE: "+call.title+" waited too long. Trust -5. It still needs officers.");Save();
            }
            if(call.state==0&&responseCrews.TryGetValue(call.id,out var crew))
            {
                bool revised=crew.Where((a,i)=>!a||!a.IsAlive||PolicePatrolVehicle.IsMounted(a)||a.OrderRevision!=responseRevisions[call.id][i]).Any();
                if(revised){responseCrews.Remove(call.id);call.progress=0;receipt="Response cancelled by a new order. Redispatch when ready.";continue;}
                bool nearby=crew.All(a=>Vector3.Distance(a.transform.position,call.suspectPosition)<10);
                if(!nearby)continue;
                call.progress+=dt;
                float duration=call.kind==2?15:call.kind==3?12:call.kind==4?6:8;
                if(call.progress<duration)continue;
                call.progress=0;
                if(call.kind==2){Resolve(call,"Station approach protected. Public trust +2.");}
                else if(call.kind==3){TurnBackMarch(call);Resolve(call,"Cordon held. The away firm turned back before the ground. Trust +2.");}
                else if(call.kind==4){RaiseBarrier(call);Resolve(call,"Barrier back up. The walk to the ground is safe again. Trust +2.");}
                else{call.state=1;SpawnSuspect(call);receipt="Report assessed. Suspect identified. Select a nearby officer and choose DETAIN.";Save();}
            }
            if(call.state==2)
            {
                var officer=Assigned(call);
                if(!officer||!suspects.TryGetValue(call.id,out var suspect)||!suspect||Vector3.Distance(officer.transform.position,suspect.transform.position)>6)
                {call.state=1;call.progress=0;receipt="Detention interrupted. Return to the identified suspect.";continue;}
                if(!escortRevisions.TryGetValue(call.id,out int revision)||officer.OrderRevision!=revision){call.state=1;call.progress=0;receipt="New order cancelled detention.";continue;}
                call.progress+=dt;if(call.progress<5)continue;
                call.state=3;Career.arrests++;call.progress=0;
                GameFeedback.Emit(GameFeedbackEvent.Arrest,suspect.transform.position);
                suspect.SetCinematicIdle(false);suspect.HoldFire(true);
                receipt="Suspect detained. The arresting officer walks them to the station for booking.";Save();
                // ARREST is one order end to end: detain, then escort. The van (DISPATCH > LOAD SUSPECT) stays optional.
                if(autoEscort.Remove(call.id))Escort(Career.calls.IndexOf(call));
            }
            if(call.state==3)
            {
                if(call.inVehicle)
                {
                    call.progress=0;
                    if(!PolicePatrolVehicle.AnyHasSuspect(call.id))call.inVehicle=false;
                    else continue;
                }
                var suspect=SpawnSuspect(call);if(!suspect)continue;
                var officer=Assigned(call);
                if(!officer)
                {
                    // A partial squad loss must not strand an already detained
                    // suspect. Keep the suspect visible and waiting for an
                    // explicit handover to another selected officer nearby.
                    suspect.SetCinematicIdle(true);call.progress=0;
                    receipt="Escort officer down. Bring another officer beside the detained suspect, select them, then TAKE OVER ESCORT.";
                    continue;
                }
                if(!escortNext.TryGetValue(call.id,out float followAt)||Time.time>=followAt){escortNext[call.id]=Time.time+.4f;suspect.SetCinematicIdle(false);suspect.BeginEscort(officer.transform.position+Vector3.back*2,true);}
                if(Vector3.Distance(officer.transform.position,Station)>12||Vector3.Distance(suspect.transform.position,Station)>15){call.progress=0;continue;}
                call.progress+=dt;
                if(call.progress<4)continue;
                Career.booked++;call.resolution="BOOKED";Career.integrity=Mathf.Min(100,Career.integrity+2);Career.morale=Mathf.Min(100,Career.morale+2);suspect.gameObject.SetActive(false);Resolve(call,"Suspect physically booked at the station. Integrity +2, morale +2; other patrols continue.");
            }
        }
    }
    float marchStep;
    void MatchdayTick(float dt)
    {
        // Medical room: officers standing at the station recover health.
        if(Career.medicalRoom)foreach(var a in BattleManager.instance.PlayerAgents)
            if(a&&a.IsAlive&&a.CurrentHp<a.Data.MaxHp&&CityBusinessSystem.HorizontalDistance(a.transform.position,Station)<12)a.HealAmount(8*dt);
        marchStep+=dt;if(marchStep<.5f)return;marchStep=0;
        foreach(var pair in marchers)
        {
            var call=Career.calls.Find(c=>c.id==pair.Key);if(call==null)continue;
            // Walk from the far end of the waterfront to the cordon point; arrival is timed by the response window.
            float t=call.state>=4?-1:Mathf.Clamp01((Career.shiftClock-call.appearAt)/Mathf.Max(1,call.responseWindow));
            var origin=marchOrigins[pair.Key];
            for(int i=0;i<pair.Value.Count;i++)
            {
                var m=pair.Value[i];if(!m||!m.gameObject.activeSelf)continue;
                var offset=new Vector3((i%3-1)*1.6f,0,(i/3)*1.6f);
                if(t<0){m.BeginEscort(origin+offset,false);if(CityBusinessSystem.HorizontalDistance(m.transform.position,origin)<4)m.gameObject.SetActive(false);}
                else m.BeginEscort(Vector3.Lerp(origin,call.suspectPosition,t)+offset,false);
            }
        }
    }
    void SpawnMatchdayProps(PoliceCallData call)
    {
        if(call.kind==3&&!marchers.ContainsKey(call.id)&&call.state<4)
        {
            var away=call.suspectPosition+(call.suspectPosition-Station).normalized*35f;
            if(!CameraClear(call.suspectPosition))call.suspectPosition=OpenPoint(call.suspectPosition);
            var origin=OpenPoint(CityGameplay.ReachableApproach(call.suspectPosition,away),call.suspectPosition);marchOrigins[call.id]=origin;
            var group=new List<EnemyController>();
            for(int i=0;i<6;i++)
            {
                var m=BattleManager.instance.SpawnMatchdayFighter(origin+new Vector3((i%3-1)*1.6f,0,(i/3)*1.6f),"AWAY FIRM",new Color(.75f,.15f,.15f),120,0,MatchdayUnitRole.RivalSupporter,"MARCHING",true,true);
                if(!m)continue;m.HoldFire(true);m.isHostile=false;var march=m.GetComponent<MatchdayMarch>();if(march)march.enabled=false;group.Add(m);
            }
            marchers[call.id]=group;
        }
        if(call.kind==4&&!barriers.ContainsKey(call.id))
        {
            // Low crowd barrier, primitives only and no collider so it never blocks the walking network.
            var root=new GameObject("Police Barrier "+call.id).transform;root.position=call.suspectPosition+Vector3.right*2.5f;
            var color=new Color(.95f,.95f,.95f);
            for(int i=0;i<3;i++)
            {
                var bar=GameObject.CreatePrimitive(PrimitiveType.Cube);Destroy(bar.GetComponent<Collider>());bar.transform.SetParent(root,false);
                bar.transform.localPosition=new Vector3(0,.35f+i*.3f,0);bar.transform.localScale=new Vector3(3.2f,.08f,.08f);
                bar.GetComponent<Renderer>().material.color=i==1?new Color(.1f,.35f,.85f):color;
            }
            for(int s=-1;s<=1;s+=2){var leg=GameObject.CreatePrimitive(PrimitiveType.Cube);Destroy(leg.GetComponent<Collider>());leg.transform.SetParent(root,false);leg.transform.localPosition=new Vector3(s*1.5f,.5f,0);leg.transform.localScale=new Vector3(.1f,1f,.6f);leg.GetComponent<Renderer>().material.color=color;}
            root.localRotation=call.state>=4?Quaternion.identity:Quaternion.Euler(0,0,82);
            barriers[call.id]=root;markers.Add(root.gameObject);
        }
    }
    void TurnBackMarch(PoliceCallData call){GameFeedback.Emit(GameFeedbackEvent.TaskComplete,call.suspectPosition);}
    void RaiseBarrier(PoliceCallData call){if(barriers.TryGetValue(call.id,out var b)&&b)b.localRotation=Quaternion.identity;GameFeedback.Emit(GameFeedbackEvent.TaskComplete,call.suspectPosition);}
    public Transform BarrierOf(string id)=>barriers.TryGetValue(id,out var b)?b:null;
    public int MarchersActive(string id)=>marchers.TryGetValue(id,out var g)?g.Count(m=>m&&m.gameObject.activeSelf):0;
    /// <summary>Visible HQ compound: parked spare car is the real second car; built rooms get a sign by the station.</summary>
    void BuildHqDecor()
    {
        if(hqDecor)Destroy(hqDecor);hqDecor=new GameObject("POLICE HQ COMPOUND");hqDecor.transform.position=Station;
        string rooms=(Career.medicalRoom?"MEDICAL ROOM\n":"")+(Career.cctvRoom?"CCTV ROOM\n":"")+(Career.garage2?"GARAGE BAY 2\n":"");
        if(rooms.Length>0){var sign=new GameObject("HQ Rooms");sign.transform.SetParent(hqDecor.transform,false);sign.transform.localPosition=new Vector3(-7,0,4);var t=ZoneLabelUtil.Create(sign.transform,rooms.TrimEnd(),2.4f,3.2f);t.color=new Color(.45f,.8f,1f);}
        if(Career.medicalRoom)ZoneVolumeFactory.Create(hqDecor.transform,new Color(.3f,1f,.55f),12,.04f);
    }
    public bool BuyStation(string item)
    {
        if(!Ready||!PoliceCampaignStore.BuyStation(Career,item)){Report("Not enough money, or already built. Shift grants pay for the station.");return false;}
        if(item=="garage"){var car=PolicePatrolVehicle.Create(this,null,1);if(car)car.Select(true);Report("GARAGE BAY 2 built. A second patrol car is parked at the station.");}
        else if(item=="medical")Report("MEDICAL ROOM built. Hurt officers heal while standing at the station.");
        else Report("CCTV ROOM built. Dispatch now warns 30 seconds before a call.");
        GameFeedback.Emit(GameFeedbackEvent.TaskComplete,Station);BuildHqDecor();Save();RefreshHud();return true;
    }
    public void SendCrowdTeam()
    {
        var team=FreeOfficers(CrowdOperations.Location).Take(2).ToArray();
        if(team.Length<2){Report("Two free officers are needed for the stadium clash.");return;}
        var s=AgentSelectionManager.instance;s.DeselectAll();foreach(var a in team)s.ToggleSelect(a);CrowdOperations.AssignSelected();
    }
    bool CrowdNeedsTeam=>CrowdOperations&&CrowdOperations.CurrentState==1&&(Career.crowdOperation?.officerIds==null||Career.crowdOperation.officerIds.Count<2);
    /// <summary>
    /// Top-view game: a police point counts only if the game camera can see it. Nothing taller than a
    /// car (roof, station canopy, car-park wall) may sit above it or between it and the camera.
    /// </summary>
    public static bool CameraClear(Vector3 point)
    {
        var cam=Camera.main;
        var back=cam?-cam.transform.forward:(Quaternion.Euler(0,CameraPanTouchOnly.CityDefaultYaw,0)*new Vector3(0,1,-1)).normalized;
        var origin=point+Vector3.up*1.2f;
        foreach(var dir in new[]{back,Vector3.up})
            foreach(var hit in Physics.RaycastAll(origin,dir,70f,~0,QueryTriggerInteraction.Ignore))
            {
                var c=hit.collider;if(!c||c.bounds.max.y<point.y+2.6f)continue;
                if(c.GetComponentInParent<AgentController>()||c.GetComponentInParent<EnemyController>()||c.GetComponentInParent<PolicePatrolVehicle>()||c.GetComponentInParent<PoliceRecoveryVehicle>())continue;
                return false;
            }
        return true;
    }
    /// <summary>Nearest connected street point to <paramref name="near"/> that the camera can see.</summary>
    public Vector3 OpenPoint(Vector3 near)=>OpenPoint(near,Station);
    public static Vector3 OpenPoint(Vector3 near,Vector3 from)
    {
        var first=CityGameplay.ReachableApproach(from,near);if(CameraClear(first))return first;
        for(int ring=1;ring<=8;ring++)for(int n=0;n<12;n++)
        {
            float a=n*Mathf.PI/6;var guess=near+new Vector3(Mathf.Cos(a),0,Mathf.Sin(a))*ring*5f;
            var candidate=CityGameplay.ReachableApproach(from,guess);
            if(CityBusinessSystem.HorizontalDistance(candidate,guess)<6&&CameraClear(candidate))return candidate;
        }
        return first;
    }
    void Resolve(PoliceCallData call,string message)
    {call.state=4;call.progress=0;Career.resolvedCalls++;Career.trust=Mathf.Min(100,Career.trust+2);receipt=message;Save();}
    public bool Respond(int index)
    {
        if(!Ready||index<0||index>=Career.calls.Count)return false;
        focusedCall=index;var call=Career.calls[index];
        var van=PolicePatrolVehicle.Instance;
        if(van&&van.Selected&&van.PassengerCount>0)
        {
            bool driven=van.DriveTo(CallActionPoint(call));
            receipt=driven?"Patrol van responding. EXIT OFFICERS at the curb, then select the team and assess the call.":van.Status;
            if(driven)CloseDispatch();return driven;
        }
        var selected=AgentSelectionManager.instance?.SelectedAgents.Where(a=>a&&a.IsAlive&&!a.IsActivityLocked).ToArray();
        if(selected==null||selected.Length==0){receipt="Select one or more officers first, or tap SEND.";return false;}
        return RespondWith(index,selected);
    }
    bool RespondWith(int index,AgentController[] officers)
    {
        var call=Career.calls[index];focusedCall=index;
        if(!Reported(call)){receipt="That call has not come in yet.";return false;}
        if(call.state!=0){receipt="This call is ready for "+(call.state==1?"ARREST.":call.state==3?"escort and booking.":"its next step.");return false;}
        var accepted=officers.Where(a=>a&&a.IsAlive&&!a.IsActivityLocked&&!PolicePatrolVehicle.IsMounted(a)&&a.TryCommandMoveTo(call.suspectPosition)).ToArray();
        if(accepted.Length==0){receipt="No selected officer has a complete route to this call.";return false;}
        responseCrews[call.id]=accepted;responseRevisions[call.id]=accepted.Select(a=>a.OrderRevision).ToArray();
        receipt=accepted.Length+" officers responding to "+call.title+". Other patrols continue.";
        CloseDispatch();Save();return true;
    }
    public bool Detain(int index)
    {
        if(!Ready||index<0||index>=Career.calls.Count)return false;
        var call=Career.calls[index];if(call.kind!=1||call.state!=1)return false;
        call.bribeDecisionMade=true;
        var suspect=SpawnSuspect(call);if(!suspect)return false;
        var officer=AgentSelectionManager.instance?.SelectedAgents.FirstOrDefault(a=>a&&a.IsAlive&&!a.IsActivityLocked&&Vector3.Distance(a.transform.position,suspect.transform.position)<=6);
        if(!officer){receipt="Select a living officer within 6 metres of the identified suspect, or use ARREST.";return false;}
        return DetainWith(call,officer);
    }
    bool DetainWith(PoliceCallData call,AgentController officer)
    {
        if(call.kind!=1||call.state!=1||!officer)return false;
        call.bribeDecisionMade=true;
        officer.TryCommandMoveTo(officer.transform.position);call.assignedOfficerId=officer.Data.AgentId;autoEscort.Add(call.id);
        escortRevisions[call.id]=officer.OrderRevision;call.state=2;call.progress=0;receipt=officer.Data.AgentName+" detaining the suspect - 5 seconds.";Save();return true;
    }

    // ── M3 dispatch helpers ──────────────────────────────────────────────────
    bool Reported(PoliceCallData call)=>call!=null&&Career!=null&&Career.shiftClock>=call.appearAt;
    static int Need(PoliceCallData call)=>call.kind==3||(call.id!=null&&call.id.EndsWith(":pub"))?2:1;
    /// <summary>Matchday phase from the shift clock (client: Preparation, Arrival, Match, Full time, Aftermath).</summary>
    public const float MatchPhaseStart=110;
    public string Phase=>Career==null?"":!(CrowdOperations&&CrowdOperations.enabled&&CrowdOperations.CurrentState<2)&&Career.calls.Count>0&&Career.calls.All(c=>c.state>=4)&&Career.shiftClock>=Career.calls.Max(c=>c.appearAt)?"AFTERMATH":
        Career.shiftClock<40?"PREPARATION":Career.shiftClock<MatchPhaseStart?"ARRIVALS":Career.shiftClock<180?"MATCH":"FULL TIME";
    string PlaceName(PoliceCallData call)
    {
        var names=CityGameplay.Instance?.LocationNames;
        return names!=null&&call.location>=0&&call.location<names.Length?names[call.location]:"THE CITY";
    }
    bool Busy(AgentController officer)=>Career.calls.Any(c=>c.state<4&&(
        (c.state>=2&&c.assignedOfficerId==officer.Data.AgentId)||
        (c.state==0&&responseCrews.TryGetValue(c.id,out var crew)&&crew.Contains(officer))))||
        pendingArrests.Values.Any(p=>p.officer==officer);
    /// <summary>Living on-foot officers not tied to a call; idle ones first, then patrol/guard.</summary>
    AgentController[] FreeOfficers(Vector3 near)=>BattleManager.instance.PlayerAgents
        .Where(a=>a&&a.IsAlive&&a.gameObject.activeInHierarchy&&!a.IsActivityLocked&&!PolicePatrolVehicle.IsMounted(a)&&!Busy(a))
        .OrderBy(a=>a.CurrentOrder==AgentController.StandingOrder.None?0:1).ThenBy(a=>(a.transform.position-near).sqrMagnitude).ToArray();
    PoliceCallData NextCallNeedingOfficers()=>Career.calls.Where(c=>c.state<4&&Reported(c)&&(
        (c.state==0&&!responseCrews.ContainsKey(c.id))||
        (c.state==1&&!pendingArrests.ContainsKey(c.id))||
        (c.state==3&&!c.inVehicle&&!Assigned(c)&&!pendingArrests.ContainsKey(c.id)))).OrderBy(c=>c.appearAt).FirstOrDefault();
    /// <summary>Coach SEND: the nearest free officers take the next call (or arrest/take over its suspect).</summary>
    public bool SendToNextCall()
    {
        if(!Ready)return false;
        return SendTo(NextCallNeedingOfficers());
    }
    public bool SendTo(PoliceCallData call)
    {
        if(!Ready)return false;
        if(call==null||call.state>=4){Report("No call needs officers right now.");return false;}
        int index=Career.calls.IndexOf(call);
        var free=FreeOfficers(CallActionPoint(call));
        if(free.Length==0){Report("Every officer is busy. Free one (STOP) or wait.");return false;}
        if(call.state==0)
        {
            // Nearest officers who can actually walk there (one stranded on a raised level must not block the call).
            var path=new UnityEngine.AI.NavMeshPath();
            var able=free.Where(a=>UnityEngine.AI.NavMesh.CalculatePath(a.transform.position,call.suspectPosition,UnityEngine.AI.NavMesh.AllAreas,path)&&path.status==UnityEngine.AI.NavMeshPathStatus.PathComplete).Take(Need(call)).ToArray();
            return RespondWith(index,able.Length>0?able:free.Take(Need(call)).ToArray());
        }
        return ArrestWith(call,free[0]);
    }
    /// <summary>ARREST order: the nearest selected officer (or nearest free officer) walks to the suspect, detains and escorts.</summary>
    /// <summary>
    /// A direct tap on any person (no selection needed, client 09 Dec). Story people get the chapter's
    /// ARREST/TALK bar, call suspects keep the call flow, every other gang member gets a street arrest.
    /// </summary>
    public bool PersonTapped(EnemyController e)
    {
        if(!Ready||!e||!e.IsAlive)return false;
        if(Story&&Story.Owns(e))return Story.OnPersonTap(e);
        if(suspects.Any(p=>p.Value==e))return ArrestTarget(e);
        PoliceStreetArrest.Offer(this,e);return true;
    }
    public bool ArrestTarget(EnemyController target)
    {
        if(!Ready||!target)return false;
        if(Story&&Story.Owns(target))return Story.OnTap(target);
        string id=suspects.FirstOrDefault(p=>p.Value==target).Key;
        var call=id!=null?Career.calls.Find(c=>c.id==id):null;
        if(call==null||call.state>=4||call.state==0){Report("ARREST works on marked (orange) suspects. Answer a call to find one.");return false;}
        if(call.state==2||call.state==3&&Assigned(call)){Report("That suspect is already in custody.");return false;}
        var selected=AgentSelectionManager.instance?.SelectedAgents.Where(a=>a&&a.IsAlive&&!a.IsActivityLocked&&!PolicePatrolVehicle.IsMounted(a)).ToArray();
        var officer=(selected!=null&&selected.Length>0?selected:FreeOfficers(target.transform.position)).OrderBy(a=>(a.transform.position-target.transform.position).sqrMagnitude).FirstOrDefault();
        if(!officer){Report("No officer available to arrest.");return false;}
        return ArrestWith(call,officer);
    }
    bool ArrestWith(PoliceCallData call,AgentController officer)
    {
        var suspect=SpawnSuspect(call);if(!suspect||!officer)return false;
        focusedCall=Career.calls.IndexOf(call);
        if(Vector3.Distance(officer.transform.position,suspect.transform.position)<=5.5f)return call.state==1?DetainWith(call,officer):TakeOver(call,officer,suspect);
        if(!officer.TryCommandMoveTo(suspect.transform.position)){Report("No route to the suspect from "+officer.Data.AgentName+".");return false;}
        pendingArrests[call.id]=(officer,officer.OrderRevision);
        RtsOrderVisual.Attack(suspect,new List<AgentController>{officer});
        Report(officer.Data.AgentName+" moving to ARREST · "+call.title+".");return true;
    }
    void ArrestTick()
    {
        if(pendingArrests.Count==0)return;
        foreach(var id in pendingArrests.Keys.ToArray())
        {
            var (officer,revision)=pendingArrests[id];var call=Career.calls.Find(c=>c.id==id);
            if(call==null||call.state>=4||call.state==2||call.state==3&&Assigned(call)||!officer||!officer.IsAlive||officer.OrderRevision!=revision)
            {
                if(officer&&officer.IsAlive&&officer.OrderRevision!=revision&&call!=null&&call.state<4)receipt="Arrest cancelled by a new order.";
                pendingArrests.Remove(id);continue;
            }
            var suspect=SpawnSuspect(call);if(!suspect){pendingArrests.Remove(id);continue;}
            if(Vector3.Distance(officer.transform.position,suspect.transform.position)>5.5f)
            {
                // Follow a moving suspect without spamming orders.
                if(Vector3.Distance(officer.CommandDestination,suspect.transform.position)>3&&officer.TryCommandMoveTo(suspect.transform.position))pendingArrests[id]=(officer,officer.OrderRevision);
                continue;
            }
            pendingArrests.Remove(id);
            if(call.state==1)DetainWith(call,officer);else if(call.state==3)TakeOver(call,officer,suspect);
        }
    }
    bool TakeOver(PoliceCallData call,AgentController officer,EnemyController suspect)
    {
        if(!officer.TryCommandMoveTo(Station)){receipt="Station route blocked. Move the escort onto a connected street.";return false;}
        call.assignedOfficerId=officer.Data.AgentId;call.progress=0;
        suspect.SetCinematicIdle(false);suspect.BeginEscort(officer.transform.position+Vector3.back*2,true);
        receipt="Escort handed over to "+officer.Data.AgentName+". The arrest stays recorded once.";Save();return true;
    }
    public bool TryAcceptBribe(int index)
    {
        if(!Ready||index<0||index>=Career.calls.Count)return false;
        var call=Career.calls[index];var suspect=call.state==1?SpawnSuspect(call):null;
        bool nearby=suspect&&AgentSelectionManager.instance&&AgentSelectionManager.instance.SelectedAgents.Any(a=>a&&a.IsAlive&&!a.IsActivityLocked&&!PolicePatrolVehicle.IsMounted(a)&&Vector3.Distance(a.transform.position,suspect.transform.position)<=6);
        if(!nearby){Report("Bring a selected on-foot officer within 6m of the identified suspect before deciding.");return false;}
        if(!PoliceCampaignStore.AcceptBribe(Career,call))return false;
        suspect.SetCinematicIdle(false);suspect.HoldFire(true);suspect.TryBeginEscort(CityGameplay.ReachableApproach(suspect.transform.position,suspect.transform.position+Vector3.right*18),true);
        Report($"Bribe +£{Mathf.Clamp(call.bribeOffer,80,600)} accepted once. Integrity -18, trust -8, morale -6; £150 disciplinary debt due at shift end. Low integrity blocks backup.");
        GameFeedback.Emit(GameFeedbackEvent.Warning,suspect.transform.position);Save();RefreshHud();return true;
    }
    public bool LoadSuspect(int index)
    {
        if(!Ready||index<0||index>=Career.calls.Count)return false;
        var call=Career.calls[index];
        var officer=Assigned(call);var suspect=SpawnSuspect(call);
        var van=officer?PolicePatrolVehicle.All.Where(v=>v).OrderBy(v=>(v.transform.position-officer.transform.position).sqrMagnitude).FirstOrDefault():PolicePatrolVehicle.Instance;
        if(call.state!=3||call.inVehicle||!van)return false;
        if(!officer||!suspect){Report("A living escort must take over beside the detained suspect before loading.");return false;}
        bool accepted=van.RequestSuspectLoading(call.id,suspect,officer);Report(van.Status);Save();return accepted;
    }
    public bool BookVanSuspects()
    {
        bool accepted=false;string status=null;
        foreach(var van in PolicePatrolVehicle.All.ToArray())if(van&&van.SuspectCount>0){accepted|=van.UnloadSuspectsAtStation();status=van.Status;}
        if(status!=null)Report(status);return accepted;
    }
    public bool RequestReinforcements()
    {
        if(!Ready||!PoliceCampaignStore.ReinforcementEligible(Career)){Report("Backup needs £500, integrity 55+, trust 55+, morale 35+, an open roster slot and no earlier backup this shift.");return false;}
        var data=new AgentData("Officer Backup "+(Career.officers.RecruitedAgents.Count+1),1,hp:160,strength:18,speed:5);
        BattleManager.instance.RestoreRecoveredAgent(data);var actor=BattleManager.instance.PlayerAgents.FirstOrDefault(a=>a&&a.Data==data);
        if(!actor){Report("Backup could not find a safe station spawn. No payment taken.");return false;}
        Career.officers.RecruitedAgents.Add(data);Career.officers.Money-=500;Career.reinforcementReceipts.Add("shift-"+Career.shift);
        var nav=actor.GetComponent<NavMeshAgent>();if(nav&&nav.isOnNavMesh)nav.Warp(CityGameplay.ReachableApproach(Station,Station+Vector3.right*4));
        CrewKit.PaintShirt(actor.transform,new Color(.12f,.38f,.85f));Report("Backup officer deployed at the station. £500 paid once; use the roster strip or world/map selection.");Save();BuildHud();return true;
    }
    public bool Escort(int index)
    {
        if(!Ready||index<0||index>=Career.calls.Count)return false;
        var call=Career.calls[index];if(call.state!=3||call.inVehicle)return false;
        var officer=Assigned(call);
        bool transfer=!officer;
        EnemyController suspect=null;
        if(transfer)
        {
            suspect=SpawnSuspect(call);
            if(!suspect){receipt="The detained suspect is not available yet. Focus the call and retry.";return false;}
            officer=AgentSelectionManager.instance?.SelectedAgents
                .Where(a=>a&&a.IsAlive&&!a.IsActivityLocked&&Vector3.Distance(a.transform.position,suspect.transform.position)<=6)
                .OrderBy(a=>(a.transform.position-suspect.transform.position).sqrMagnitude).FirstOrDefault();
            if(!officer){receipt="Bring a living officer within 6 metres of the detained suspect, select them, then TAKE OVER ESCORT.";return false;}
        }
        bool accepted=officer.TryCommandMoveTo(Station);
        if(!accepted){receipt="Station route blocked. Move the escort onto a connected street.";return false;}
        if(transfer)
        {
            call.assignedOfficerId=officer.Data.AgentId;call.progress=0;
            suspect.SetCinematicIdle(false);suspect.BeginEscort(officer.transform.position+Vector3.back*2,true);
            Save();
        }
        receipt=transfer?"Escort handed over. The existing detention stays recorded once. Return together to station for booking.":"Escort returning to station. Suspect follows on foot. Book inside the blue station area.";
        return true;
    }
    public bool AssignPatrol(int index)
    {
        if(!Ready||index<0||index>=3)return false;
        var van=PolicePatrolVehicle.Instance;
        if(van&&van.Selected&&van.PassengerCount>0)
        {
            bool driven=van.DriveTo(patrolPoints[index]);receipt=driven?"Drive the patrol team to the beat, then EXIT OFFICERS and hold the marked street on foot.":van.Status;
            if(driven)CloseDispatch();return driven;
        }
        var selected=AgentSelectionManager.instance?.SelectedAgents;if(selected==null)return false;int count=0;
        foreach(var officer in selected)if(officer&&officer.IsAlive&&officer.CommandPatrol(officer.transform.position,patrolPoints[index]))count++;
        receipt=count>0?count+" officers patrol the marked route and return automatically.":"Select an available officer and a connected street.";CloseDispatch();return count>0;
    }
    public bool CompleteShift()
    {
        if(Story){if(!Story.Finished)receipt="CHAPTER 1: finish the tasks on the left. The shift report comes when everyone is home.";return Story.Finished;}
        if(!PoliceCampaignStore.FinishShift(Career)){receipt="Complete three patrol checks, resolve both calls, and book the identified suspect before ending this shift.";return false;}
        receipt=$"SHIFT COMPLETE: £750 grant; £{Career.lastDisciplineCost} disciplinary deductions. Integrity {Career.integrity}, morale {Career.morale}. Continue when ready.";GameFeedback.Emit(GameFeedbackEvent.TaskComplete,Station);Save();RefreshHud();return true;
    }
    public void BeginNextShift()
    {
        if(!Career.completedShiftKeys.Contains("shift-"+Career.shift))return;
        // Healing is a saved transition. The previous live actors may still be
        // injured/down until scene unload; do not capture their old HP over it.
        Ready=false;
        PoliceCampaignStore.NextShift(Career);Save();
        GameManager.LoadScene("Gameplay","NEXT POLICE SHIFT","New dispatch calls. The same officer career.");
    }
    public void RecoverOfficers()
    {
        if(!Active||Career.officers.RecruitedAgents.Any(a=>a!=null&&a.IsAlive))return;
        Ready=false;Career.positions.Clear();Career.vehicle=null;
        foreach(var officer in Career.officers.RecruitedAgents)officer.FullHeal();Career.trust=Mathf.Max(20,Career.trust-10);
        Save();GameManager.LoadScene("Gameplay","REGROUP AT STATION","Officers recovered. Trust -10; your shift remains saved.");
    }
    public static void ExitToMenu()
    {if(!Active)return;Save();RestoreFirm();GameManager.LoadScene(GameManager.SCENE_MAIN_MENU,"SHIFT SAVED","Firm and police careers are stored separately.");}
    static void RestoreFirm()
    {
        if(!Active)return;Save();Active=false;
        if(GameData.instance&&firm!=null)GameData.instance.PlayerData=firm;
        CityGameplay.HomeMode=priorHome;firm=null;
        if(Instance){SceneManager.sceneLoaded-=Instance.Loaded;Destroy(Instance.gameObject);}Instance=null;Career=null;
    }
    void OnApplicationPause(bool paused){if(paused)Save();}
    void OnApplicationQuit(){Save();}
    void OnDestroy(){SceneManager.sceneLoaded-=Loaded;if(Instance==this)Instance=null;}

    // ── M3 HUD: same layout rules as the approved M2 HUD ─────────────────────
    // Top: status + DISPATCH/MENU. Top-left: shift tasks + dispatch log. Next to it: one coach strip
    // (next call, timer, SEND n). Bottom-left: selected officers. Bottom-centre: command bar.
    // Bottom-right: the existing minimap. Van controls sit top-right; everything else lives in DISPATCH.
    void BuildHud()
    {
        if(frame)Destroy(frame.GetComponentInParent<Canvas>().gameObject);
        var canvas=new GameObject("PoliceCommandCanvas",typeof(Canvas),typeof(CanvasScaler),typeof(GraphicRaycaster));
        var c=canvas.GetComponent<Canvas>();c.renderMode=RenderMode.ScreenSpaceOverlay;c.sortingOrder=19000;
        LandscapeUI.ConfigureLandscapeScaler(canvas.GetComponent<CanvasScaler>());
        var safe=LandscapeUI.Rect("Safe",canvas.transform,0,0,1600,900);LandscapeUI.Stretch(safe);
        frame=LandscapeUI.Rect("Frame",safe,0,0,1600,900);var viewport=safe.gameObject.AddComponent<LandscapeViewport>();viewport.frame=frame;viewport.Fit();

        var top=LandscapeUI.Panel("Top",frame,16,14,1568,58,true);ReferenceHudSkin.Card(top);
        caption=LandscapeUI.Text("Career",frame,"",36,22,1040,42,22,LandscapeUI.White,true);ReferenceHudSkin.Type(caption);
        Tag(LandscapeUI.Button("Dispatch",frame,"DISPATCH",1110,20,220,46),"police.dispatch").onClick.AddListener(()=>{AgentSelectionManager.ConsumeUiPointer();OpenDispatch();});
        LandscapeUI.Button("Menu",frame,"SAVE & MENU",1340,20,226,46).onClick.AddListener(ExitToMenu);

        // Shift tasks (top-left rail).
        var rail=LandscapeUI.Panel("ShiftTasks",frame,ReferenceHudSkin.RailX,ReferenceHudSkin.ObjectiveTop,ReferenceHudSkin.RailWidth,ReferenceHudSkin.ObjectiveHeight,true).rectTransform;
        ReferenceHudSkin.RailFrame(rail.GetComponent<Image>());ReferenceHudSkin.Header(rail,ReferenceHudSkin.HeaderHeight);
        shiftTitle=LandscapeUI.Text("Stage",rail,"",12,4,ReferenceHudSkin.RailWidth-24,31,21,LandscapeUI.White,true);ReferenceHudSkin.Type(shiftTitle);
        for(int i=0;i<taskTitles.Length;i++)
        {
            var slot=LandscapeUI.Rect("TaskRow"+i,rail,8,44+i*40,ReferenceHudSkin.RailWidth-16,38);
            ticks[i]=LandscapeUI.Rect("TaskCheck"+i,slot,5,9,20,20).gameObject.AddComponent<ReferenceObjectiveTick>();ticks[i].raycastTarget=false;
            taskTitles[i]=LandscapeUI.Text("TaskTitle"+i,slot,"",34,0,ReferenceHudSkin.RailWidth-104,38,19,LandscapeUI.White);ReferenceHudSkin.Type(taskTitles[i]);
            taskProgress[i]=LandscapeUI.Text("TaskProgress"+i,slot,"",ReferenceHudSkin.RailWidth-70,0,52,38,18,LandscapeUI.White,true,TextAlignmentOptions.Right);ReferenceHudSkin.Type(taskProgress[i]);
        }
        LandscapeUI.Button("ShowMe",rail,"SHOW ME",8,202,ReferenceHudSkin.RailWidth-16,33).onClick.AddListener(()=>{AgentSelectionManager.ConsumeUiPointer();FocusNext();});

        // Dispatch log: the last three results, newest first (no popups).
        var log=LandscapeUI.Panel("DispatchLog",frame,ReferenceHudSkin.RailX,ReferenceHudSkin.NewsTop,ReferenceHudSkin.RailWidth,170,true).rectTransform;
        ReferenceHudSkin.RailFrame(log.GetComponent<Image>());ReferenceHudSkin.Header(log,ReferenceHudSkin.HeaderHeight);
        var logTitle=LandscapeUI.Text("Heading",log,"DISPATCH LOG",12,4,ReferenceHudSkin.RailWidth-24,31,19,LandscapeUI.White,true);ReferenceHudSkin.Type(logTitle);
        for(int i=0;i<logLines.Length;i++)
        {
            logLines[i]=LandscapeUI.Text("Line"+i,log,"",10,42+i*42,ReferenceHudSkin.RailWidth-20,40,15,i==0?LandscapeUI.White:LandscapeUI.Muted);
            logLines[i].overflowMode=TextOverflowModes.Ellipsis;ReferenceHudSkin.Type(logLines[i]);
        }

        // Coach strip: the one thing to do next.
        coachStrip=LandscapeUI.Panel("Coach",frame,ReferenceHudSkin.RailX+ReferenceHudSkin.RailWidth+12,ReferenceHudSkin.ObjectiveTop,860,48,true).rectTransform;
        ReferenceHudSkin.Card(coachStrip.GetComponent<Image>());
        coachText=LandscapeUI.Text("Headline",coachStrip,"",12,4,600,40,20,LandscapeUI.White,true);coachText.richText=true;coachText.overflowMode=TextOverflowModes.Ellipsis;ReferenceHudSkin.Type(coachText);
        coachButton=Tag(LandscapeUI.Button("Send",coachStrip,"SEND",620,4,230,40,"dark"),"police.send");
        var sendImage=coachButton.GetComponent<Image>();if(sendImage)sendImage.color=new Color(.16f,.45f,.85f,1f);
        coachLabel=coachButton.GetComponentInChildren<TextMeshProUGUI>();
        coachButton.onClick.AddListener(()=>{AgentSelectionManager.ConsumeUiPointer();CoachAction();});

        // Patrol van (top-right; optional transport).
        var transport=LandscapeUI.Panel("Transport",frame,1312,84,274,150,true).rectTransform;ReferenceHudSkin.Card(transport.GetComponent<Image>());
        vehicleSelect=Tag(LandscapeUI.Button("SelectVan",transport,"PATROL VAN",10,8,254,40),"police.van");
        vehicleSelect.onClick.AddListener(()=>{AgentSelectionManager.ConsumeUiPointer();PolicePatrolVehicle.Instance?.Select(true);RefreshHud();});
        vehicleStatus=LandscapeUI.Text("VanState",transport,"",12,52,250,42,15,LandscapeUI.White);vehicleStatus.overflowMode=TextOverflowModes.Ellipsis;
        vehicleAction=Tag(LandscapeUI.Button("BoardExit",transport,"BOARD",10,98,160,42,"green"),"police.boardExit");
        vehicleAction.onClick.AddListener(()=>{AgentSelectionManager.ConsumeUiPointer();var van=PolicePatrolVehicle.Instance;if(van){if(van.PassengerCount>0)van.ExitAll();else van.BoardSelected();receipt=van.Status;}RefreshHud();});
        vehicleStop=LandscapeUI.Button("StopVan",transport,"STOP",176,98,88,42);
        vehicleStop.onClick.AddListener(()=>{AgentSelectionManager.ConsumeUiPointer();var van=PolicePatrolVehicle.Instance;if(van){van.Stop();van.CancelBoarding();receipt=van.Status;}RefreshHud();});

        // Selected officers (bottom-left).
        var squad=LandscapeUI.Panel("Officers",frame,ReferenceHudSkin.RailX,560,ReferenceHudSkin.SquadWidth,326,true).rectTransform;
        ReferenceHudSkin.RailFrame(squad.GetComponent<Image>());ReferenceHudSkin.Header(squad,44);
        squadTitle=LandscapeUI.Text("Selection",squad,"",11,6,ReferenceHudSkin.SquadWidth-22,34,19,LandscapeUI.White,true);ReferenceHudSkin.Type(squadTitle);
        officerLabels.Clear();officerButtons.Clear();
        var roster=LandscapeUI.Scroll("OfficerRoster",squad,8,50,ReferenceHudSkin.SquadWidth-16,222).content;
        var rosterLayout=roster.GetComponent<VerticalLayoutGroup>();if(rosterLayout)rosterLayout.spacing=6;
        for(int i=0;i<Mathf.Min(6,BattleManager.instance.PlayerAgents.Count);i++)
        {
            int index=i;var button=LandscapeUI.Button("Officer"+i,roster,"",0,0,ReferenceHudSkin.SquadWidth-36,50);LandscapeUI.LayoutSize(button.gameObject,ReferenceHudSkin.SquadWidth-36,50);Tag(button,"police.officer"+i);
            button.onClick.AddListener(()=>{AgentSelectionManager.ConsumeUiPointer();var agents=BattleManager.instance.PlayerAgents;if(index<agents.Count&&agents[index]&&agents[index].IsAlive&&!PolicePatrolVehicle.IsMounted(agents[index])){PolicePatrolVehicle.DeselectAll();AgentSelectionManager.instance.ToggleSelect(agents[index]);}});
            var label=button.GetComponentInChildren<TextMeshProUGUI>();label.fontSizeMax=18;label.fontSizeMin=13;
            officerLabels.Add(label);officerButtons.Add(button);
        }
        LandscapeUI.Button("SelectAll",squad,"SELECT ALL",8,280,140,38).onClick.AddListener(()=>{AgentSelectionManager.ConsumeUiPointer();PolicePatrolVehicle.DeselectAll();var s=AgentSelectionManager.instance;s.DeselectAll();foreach(var a in BattleManager.instance.PlayerAgents)if(a&&a.IsAlive&&!PolicePatrolVehicle.IsMounted(a))s.ToggleSelect(a);});
        LandscapeUI.Button("DeselectAll",squad,"DESELECT",ReferenceHudSkin.SquadWidth-148,280,140,38).onClick.AddListener(()=>{AgentSelectionManager.ConsumeUiPointer();AgentSelectionManager.instance.DeselectAll();});

        // Command bar (bottom-centre). ARREST replaces ATTACK: tap it, then tap an orange suspect.
        commandDock=LandscapeUI.Rect("PoliceCommands",frame,391,773,744,113);
        var hintCard=LandscapeUI.Panel("OrderFeedback",commandDock,0,0,744,37,true);ReferenceHudSkin.Card(hintCard);
        commandHint=LandscapeUI.Text("OrderInstruction",hintCard.transform,"",10,0,724,37,19,LandscapeUI.White,true,TextAlignmentOptions.Center);commandHint.fontSizeMin=15;
        var labels=new List<string>{"MOVE","ARREST","GUARD","PATROL","RETREAT","STOP"};
        var actions=new List<Action>
        {
            ()=>{AgentSelectionManager.instance?.ArmMoveCommand();receipt="MOVE · tap a street.";},
            ()=>{if(SelectedOfficerCount==0){receipt="Select an officer, then ARREST.";return;}AgentSelectionManager.instance?.CommandSelectedAttack();receipt="ARREST · tap an orange suspect.";},
            ()=>{if(SelectedOfficerCount==0){receipt="Select an officer before GUARD.";return;}RtsGestureController.Instance?.BeginGuard();receipt="GUARD · tap a post or drag an area.";},
            ()=>{if(SelectedOfficerCount==0){receipt="Select an officer before PATROL.";return;}RtsGestureController.Instance?.BeginPatrol();receipt="PATROL · tap point A, then point B.";},
            ()=>{AgentSelectionManager.instance?.CommandSelectedRetreat();receipt="RETREAT · selected officers return to the station.";},
            ()=>{AgentSelectionManager.instance?.CommandSelectedStop();receipt="STOP · selected officers drop their orders.";}
        };
        var colors=new List<Color>{new Color32(43,112,56,255),new Color32(40,92,170,255),new Color32(146,108,38,255),new Color32(44,82,141,255),new Color32(95,69,129,255),new Color32(55,68,76,255)};
        var glyphs=new List<int>{0,1,2,3,4,5};
        if(Story)
        {
            // Story verb TALK (de-escalate) sits next to ARREST: amber ring = TALK, red ring = ARREST.
            labels.Insert(2,"TALK");actions.Insert(2,()=>Story.ArmTalk());colors.Insert(2,new Color32(176,128,30,255));glyphs.Insert(2,6);
        }
        float pitch=labels.Count>6?106:125,width=labels.Count>6?100:119;
        for(int i=0;i<labels.Count;i++)
        {
            int index=i;var button=LandscapeUI.Button("Command"+glyphs[i],commandDock,labels[i],i*pitch,44,width,69);
            ReferenceHudSkin.Command(button,colors[i]);Tag(button,glyphs[i]==6?"police.cmdTalk":"police.cmd"+glyphs[i]);
            var label=button.transform.Find("Label").GetComponent<TextMeshProUGUI>();LandscapeUI.Place(label.rectTransform,4,39,width-8,26);label.fontSizeMin=15;label.fontSizeMax=21;
            var icon=LandscapeUI.Rect("OrderIcon",button.transform,width/2-16,5,32,32).gameObject.AddComponent<ReferenceCommandGlyph>();icon.Command=glyphs[i];icon.raycastTarget=false;
            button.onClick.AddListener(()=>{AgentSelectionManager.ConsumeUiPointer();PolicePatrolVehicle.DeselectAll();actions[index]();RefreshHud();});
        }

        // Dispatch sheet: secondary jobs (backup, bribe, van custody, crowd, road, recovery, guide).
        var panel=LandscapeUI.Panel("DispatchSheet",frame,290,150,1020,600,true).rectTransform;sheet=panel.gameObject;
        LandscapeUI.Text("Heading",panel,"POLICE DISPATCH",20,16,700,40,28,LandscapeUI.White,true);
        LandscapeUI.Button("Close",panel,"CLOSE",830,14,170,46).onClick.AddListener(CloseDispatch);
        callRows=LandscapeUI.Scroll("Calls",panel,20,74,980,442).content;
        LandscapeUI.Button("EndShift",panel,"END SHIFT",20,534,470,48,"green").onClick.AddListener(()=>{CompleteShift();OpenDispatch();});
        LandscapeUI.Button("NextShift",panel,"NEXT SHIFT",510,534,490,48).onClick.AddListener(BeginNextShift);
        sheet.SetActive(false);RefreshHud();
    }
    string Goal()
    {
        if(Career==null)return "Enter police patrol.";
        if(Career.officers.RecruitedAgents.All(a=>a==null||!a.IsAlive))return "All officers are down. RECOVER at the station.";
        if(Story)return System.Text.RegularExpressions.Regex.Replace(Story.Goal,"<.*?>","");
        if(Career.completedShiftKeys.Contains("shift-"+Career.shift))return "Shift complete. Tap NEXT SHIFT.";
        var van=PolicePatrolVehicle.Instance;
        if(van&&van.SuspectCount>0)return "CUSTODY VAN: drive to the station, then DISPATCH > BOOK AT STATION.";
        if(van&&van.Selected&&van.PassengerCount>0)return "VAN SELECTED: tap a road to drive. EXIT at the curb to work on foot.";
        var call=Career.calls.FirstOrDefault(x=>x.state<4&&Reported(x));
        if(call!=null)return call.state==0?"CALL: "+call.title+". SEND officers.":call.state==1?"SUSPECT FOUND: ARREST them (or a bribe in DISPATCH).":call.state==2?"DETAINING: stay beside the suspect for 5s.":!Assigned(call)?"ESCORT DOWN: bring an officer and ARREST to take over.":"CUSTODY: officer is walking the suspect to the station.";
        if(Career.patrolChecks.Count<3)return "PATROL YOUR BEAT: hold each blue check for 6s. "+Career.patrolChecks.Count+"/3.";
        if(Career.calls.Any(x=>x.state<4))return "Quiet for now. More calls are coming.";
        return "All calls closed. END SHIFT for your grade.";
    }
    void RefreshHud()
    {
        if(!frame||Career==null)return;
        foreach(var markerCall in Career.calls)
        {
            if(!callMarkers.TryGetValue(markerCall.id,out var marker)||!marker)continue;
            marker.SetActive(markerCall.state<4);
            if(markerCall.state<4)marker.transform.position=CallActionPoint(markerCall);
            // A booking marker can share the station ring without duplicating
            // the permanent station caption. A waiting handover needs its label.
            var markerLabel=marker.GetComponentInChildren<TextMeshPro>(true);
            if(markerLabel)markerLabel.gameObject.SetActive(!markerCall.inVehicle&&!(markerCall.state==3&&Assigned(markerCall)));
        }
        caption.text=$"POLICE · SHIFT {Career.shift:00} · £{Career.officers.Money:N0} · TRUST {Career.trust} · INTEGRITY {Career.integrity} · MORALE {Career.morale}";
        int clock=Mathf.FloorToInt(Career.shiftClock);
        shiftTitle.text=Story?Story.Title:$"SHIFT {Career.shift} · {Phase} · {clock/60}:{clock%60:00}";
        if(lastReceipt!=receipt){lastReceipt=receipt;if(!string.IsNullOrWhiteSpace(receipt)){log.Insert(0,receipt);if(log.Count>logLines.Length)log.RemoveAt(log.Count-1);}}
        for(int i=0;i<logLines.Length;i++)logLines[i].text=i<log.Count?log[i]:"";
        RefreshTasks();RefreshCoach();
        var select=AgentSelectionManager.instance;var van=PolicePatrolVehicle.Instance;
        int selectedCount=SelectedOfficerCount;
        squadTitle.text=$"SELECTED OFFICERS ({selectedCount})";
        var pending=select?select.PendingCommand:AgentSelectionManager.TargetCommand.Move;
        commandHint.text=van&&van.Selected?$"VAN · {van.PassengerCount}/{PolicePatrolVehicle.Capacity} aboard · tap a road to drive"
            :pending==AgentSelectionManager.TargetCommand.Attack?(Story&&Story.TalkArmed?"TALK · tap an amber lad":Story?"ARREST · tap a red-ring suspect":"ARREST · tap an orange suspect")
            :RtsGestureController.Instance&&(RtsGestureController.Instance.Mode==RtsGestureController.InputMode.GuardArea||RtsGestureController.Instance.Mode.ToString().StartsWith("Patrol"))?RtsGestureController.Instance.Mode.ToString().StartsWith("Patrol")?"PATROL · tap point A, then point B, then confirm":"GUARD · tap a post or drag an area"
            :selectedCount==0?"Tap an officer to select · drag to pan · pinch to zoom":"Tap a street = MOVE · tap a suspect = ARREST · tap an officer = add / remove";
        commandDock.gameObject.SetActive(!IsDispatchOpen&&!GamePopup.AnyOpen);
        if(vehicleStatus)vehicleStatus.text=van?$"{van.PassengerCount} aboard · {van.SuspectCount} in custody\n{van.Status}":"No van: work on foot.";
        if(vehicleAction){vehicleAction.interactable=van;vehicleAction.GetComponentInChildren<TextMeshProUGUI>().text=van&&van.PassengerCount>0?"EXIT":"BOARD";}
        if(vehicleStop)vehicleStop.interactable=van&&(van.IsDriving||van.BoardingCount>0);
        var agents=BattleManager.instance.PlayerAgents;
        for(int i=0;i<officerLabels.Count;i++)
        {
            var agent=i<agents.Count?agents[i]:null;
            string job=!agent?"":PolicePatrolVehicle.IsMounted(agent)?"IN VAN":!agent.IsAlive?"DOWN":JobOf(agent);
            officerLabels[i].text=agent?$"{agent.Data.AgentName.Replace("Officer ","").ToUpperInvariant()} · {job}\n<size=80%><color=#{ColorUtility.ToHtmlStringRGB(PoliceRoles.Badge(PoliceRoles.For(agent)))}>{PoliceRoles.Label(PoliceRoles.For(agent))}</color> · Health {agent.CurrentHp:0}/{agent.Data.MaxHp:0}</size>":"UNAVAILABLE";
            officerLabels[i].richText=true;
            officerLabels[i].color=agent&&agent.IsSelected?new Color(.35f,.8f,1f):agent&&!agent.IsAlive?LandscapeUI.Muted:LandscapeUI.White;
        }
    }
    string JobOf(AgentController officer)
    {
        foreach(var call in Career.calls)
        {
            if(call.state>=4)continue;
            if(call.assignedOfficerId==officer.Data.AgentId&&call.state>=2)return call.state==2?"DETAINING":"ESCORTING";
            if(pendingArrests.TryGetValue(call.id,out var p)&&p.officer==officer)return "ARRESTING";
            if(call.state==0&&responseCrews.TryGetValue(call.id,out var crew)&&crew.Contains(officer))return "ON CALL";
        }
        return officer.CurrentOrder==AgentController.StandingOrder.None?(officer.CurrentState.ToString()=="Idle"?"FREE":officer.CurrentState.ToString().ToUpperInvariant()):officer.CurrentOrder.ToString().ToUpperInvariant();
    }
    void RefreshTasks()
    {
        if(Story){Story.FillTasks(SetTask);return;}
        int total=Career.calls.Count,closed=Career.calls.Count(c=>c.state>=4);
        var arrestCalls=Career.calls.Where(c=>c.kind==1).ToArray();int booked=arrestCalls.Count(c=>c.resolution=="BOOKED");
        bool done=Career.completedShiftKeys.Contains("shift-"+Career.shift);
        SetTask(0,"Patrol your beat",Career.patrolChecks.Count+"/3",Career.patrolChecks.Count>=3,true);
        SetTask(1,"Answer every call",closed+"/"+total,closed>=total,true);
        SetTask(2,"Book suspects",booked+"/"+arrestCalls.Length,arrestCalls.Length>0&&booked>=arrestCalls.Length,true);
        SetTask(3,done?"Shift graded "+(Career.lastGrade??"-"):"End shift",done?"":"",done,Career.patrolChecks.Count>=3&&closed>=total);
    }
    void SetTask(int i,string title,string progress,bool complete,bool open)
    {
        ticks[i].SetComplete(complete);taskTitles[i].text=title;taskProgress[i].text=progress;
        taskTitles[i].color=open&&!complete?Color.white:LandscapeUI.Muted;
    }
    void RefreshCoach()
    {
        string text;string button=null;
        if(Career.officers.RecruitedAgents.All(a=>a==null||!a.IsAlive)){text="<b>ALL OFFICERS DOWN</b> · regroup at the station";button="RECOVER";}
        else if(Story){text=Story.CoachText;button=Story.CoachButton;}
        else if(Career.completedShiftKeys.Contains("shift-"+Career.shift)){text=$"<b>SHIFT {Career.shift} GRADE {Career.lastGrade??"-"}</b> · £750 grant · trust {Career.trust}";button="NEXT SHIFT";}
        else
        {
            var call=NextCallNeedingOfficers();
            if(call!=null)
            {
                string place=PlaceName(call);
                if(call.state==0){float left=call.appearAt+call.responseWindow-Career.shiftClock;text=$"<b>{call.title}</b> · {place} · "+(call.late?"<color=#FF6A5A>LATE</color>":$"{Mathf.CeilToInt(left)/60}:{Mathf.CeilToInt(left)%60:00} left");button="SEND "+Need(call);}
                else if(call.state==1){text=$"<b>SUSPECT FOUND</b> · {call.title} · {place}";button="ARREST";}
                else{text=$"<b>ESCORT DOWN</b> · {call.title} · the suspect is waiting";button="TAKE OVER";}
            }
            else if(CrowdNeedsTeam){text="<b>CLASH AT THE STADIUM</b> · separate the groups";button="SEND 2";}
            else
            {
                var busy=Career.calls.FirstOrDefault(c=>c.state<4&&Reported(c));
                var next=Career.calls.Where(c=>c.state<4&&!Reported(c)).OrderBy(c=>c.appearAt).FirstOrDefault();
                if(busy!=null)text=$"<b>OFFICERS ON IT</b> · {busy.title} · "+(busy.state==0?"assessing":busy.state==2?"detaining":busy.state==3?"walking to the station":"arresting");
                else if(next!=null){int t=Mathf.CeilToInt(next.appearAt-Career.shiftClock);text=$"<b>NEXT CALL</b> in {t/60}:{t%60:00} · keep a free officer near the station";}
                else if(Career.patrolChecks.Count<3)text=$"<b>PATROL YOUR BEAT</b> · {Career.patrolChecks.Count}/3 checks held";
                else{text="<b>ALL CALLS CLOSED</b> · end the shift for your grade";button="END SHIFT";}
            }
        }
        coachText.text=text;
        coachButton.gameObject.SetActive(button!=null);if(button!=null)coachLabel.text=button;
    }
    public string CoachHeadline=>coachText?coachText.text:"";
    public string CoachButton=>coachButton&&coachButton.gameObject.activeSelf?coachLabel.text:"";
    void CoachAction()
    {
        if(Career.officers.RecruitedAgents.All(a=>a==null||!a.IsAlive)){RecoverOfficers();return;}
        if(Story){Story.CoachAction();RefreshHud();return;}
        if(Career.completedShiftKeys.Contains("shift-"+Career.shift)){BeginNextShift();return;}
        if(NextCallNeedingOfficers()==null&&CrowdNeedsTeam){SendCrowdTeam();RefreshHud();return;}
        if(NextCallNeedingOfficers()==null&&Career.calls.All(c=>c.state>=4)){CompleteShift();RefreshHud();return;}
        SendToNextCall();RefreshHud();
    }
    public void FocusNext()
    {
        // SHOW ME: the call that needs officers, then any live call, then the next patrol check.
        if(Story){Story.Focus();return;}
        var call=NextCallNeedingOfficers()??Career.calls.FirstOrDefault(c=>c.state<4&&Reported(c));
        if(call!=null){focusedCall=Career.calls.IndexOf(call);CameraPanTouchOnly.Instance?.FocusOn(CallActionPoint(call));return;}
        if(Career.patrolChecks.Count<3){CameraPanTouchOnly.Instance?.FocusOn(patrolPoints[Enumerable.Range(0,3).First(i=>!Career.patrolChecks.Contains(i))]);return;}
        CameraPanTouchOnly.Instance?.FocusOn(Station);
    }
    public void OpenDispatch()
    {
        if(!sheet)return;sheet.SetActive(true);LandscapeUI.Clear(callRows);
        bool done=Career.completedShiftKeys.Contains("shift-"+Career.shift);sheet.transform.Find("EndShift").gameObject.SetActive(!done);sheet.transform.Find("NextShift").gameObject.SetActive(done);
        var station=DispatchRow("Station",150);
        LandscapeUI.Text("Text",station,$"POLICE STATION · £{Career.officers.Money}\nGarage bay 2 adds a second patrol car. Medical room heals officers at the station. CCTV warns of calls 30s earlier.",16,12,560,120,17,LandscapeUI.White,true);
        void Upgrade(string id,string label,int cost,bool owned,float x,float y){var b=Tag(LandscapeUI.Button("Buy"+id,station,owned?label+" BUILT":$"{label} £{cost}",x,y,170,54,owned?"dark":"green"),"police.station."+id);b.interactable=!owned&&Career.officers.Money>=cost;b.onClick.AddListener(()=>{BuyStation(id);OpenDispatch();});}
        Upgrade("garage","GARAGE 2",PoliceCampaignStore.GarageCost,Career.garage2,586,14);
        Upgrade("medical","MEDICAL",PoliceCampaignStore.MedicalCost,Career.medicalRoom,762,14);
        Upgrade("cctv","CCTV",PoliceCampaignStore.CctvCost,Career.cctvRoom,586,80);
        var support=DispatchRow("Support",150);
        LandscapeUI.Text("Text",support,$"Integrity {Career.integrity}/100 · morale {Career.morale}/100 · discipline debt £{Career.disciplineDebt}\nBackup: £500, integrity/trust 55+, morale 35+. One officer per shift, six maximum.",16,12,620,110,18,LandscapeUI.White,true);
        var backup=LandscapeUI.Button("Backup",support,"HIRE OFFICER £500",666,20,260,50);backup.interactable=PoliceCampaignStore.ReinforcementEligible(Career);backup.onClick.AddListener(()=>{RequestReinforcements();OpenDispatch();});
        if(PolicePatrolVehicle.TotalSuspects>0)Tag(LandscapeUI.Button("Book",support,"BOOK AT STATION",666,82,260,50,"green"),"police.book").onClick.AddListener(()=>{BookVanSuspects();CloseDispatch();});
        if(PolicePatrolVehicle.TotalSuspects>0)
        {
            var stationRow=DispatchRow("StationReturn",90);LandscapeUI.Text("Text",stationRow,"CUSTODY TRANSPORT\nDrive to station before unloading suspects for physical booking.",16,10,620,68,19,LandscapeUI.White,true);
            Tag(LandscapeUI.Button("Station",stationRow,"DRIVE TO STATION",666,18,260,54),"police.returnStation").onClick.AddListener(()=>{PolicePatrolVehicle.WithSuspects?.Select();DriveVanToStation();CloseDispatch();});
        }
        for(int i=0;i<3;i++)
        {
            int index=i;var row=LandscapeUI.Panel("Patrol"+i,callRows,0,0,944,90,true);LandscapeUI.LayoutSize(row.gameObject,944,90);
            LandscapeUI.Text("Text",row.transform,$"PATROL CHECK {i+1} · {(Career.patrolChecks.Contains(i)?"COMPLETE":"HOLD 6s")}",16,14,620,56,21,LandscapeUI.White,true);
            Tag(LandscapeUI.Button("Assign",row.transform,"ASSIGN PATROL",666,20,260,50),"police.patrolAssign"+i).onClick.AddListener(()=>AssignPatrol(index));
        }
        for(int i=0;i<Career.calls.Count;i++)
        {
            int index=i;var call=Career.calls[i];if(!Reported(call))continue;var row=LandscapeUI.Panel(call.id,callRows,0,0,944,174,true);LandscapeUI.LayoutSize(row.gameObject,944,174);
            string state=call.state==0?"AWAITING RESPONSE":call.state==1?"IDENTIFIED SUSPECT":call.state==2?"DETAINING":call.state==3?(!Assigned(call)?"ESCORT OFFICER DOWN - HANDOVER REQUIRED":"ESCORT TO STATION"):"RESOLVED";
            LandscapeUI.Text("Text",row.transform,call.title+" · "+state+"\n"+call.detail,16,14,620,140,19,LandscapeUI.White,true);
            var action=LandscapeUI.Button("Action",row.transform,call.state==0?"RESPOND":call.state==1?"ARREST":call.inVehicle?"SHOW VAN":call.state==3?(!Assigned(call)?"TAKE OVER ESCORT":"ESCORT"):"VIEW",666,30,260,54);
            Tag(action,"police.call"+i);
            action.onClick.AddListener(()=>{focusedCall=index;CameraPanTouchOnly.Instance?.FocusOn(CallActionPoint(call));if(call.state==0){if(SelectedOfficerCount==0||!Respond(index))SendTo(call);}else if(call.state==1){var s=SpawnSuspect(call);if(s)ArrestTarget(s);}else if(call.inVehicle)PolicePatrolVehicle.Instance?.Select(true);else if(call.state==3)Escort(index);CloseDispatch();});
            if(call.state==1)Tag(LandscapeUI.Button("Bribe",row.transform,$"BRIBE +£{call.bribeOffer} / INT -18",666,98,260,50),"police.bribe"+i).onClick.AddListener(()=>{TryAcceptBribe(index);CloseDispatch();});
            if(call.state==3&&!call.inVehicle)Tag(LandscapeUI.Button("Load",row.transform,"LOAD SUSPECT",666,98,260,50,"green"),"police.load"+i).onClick.AddListener(()=>{LoadSuspect(index);CloseDispatch();});
        }
        if(CrowdOperations)
        {
            var row=DispatchRow("CrowdOperation",156);LandscapeUI.Text("Text",row,"STADIUM PUBLIC ORDER\n"+CrowdOperations.Description,16,12,620,122,19,LandscapeUI.White,true);
            Tag(LandscapeUI.Button("AssignCrowd",row,"ASSIGN CROWD TEAM",666,18,260,50),"police.crowdAssign").onClick.AddListener(()=>{CrowdOperations.AssignSelected();CloseDispatch();});
            LandscapeUI.Button("FocusCrowd",row,"SHOW CLASH",666,82,260,50).onClick.AddListener(()=>{CameraPanTouchOnly.Instance?.FocusOn(CrowdOperations.Location);CloseDispatch();});
        }
        if(CityRoadIncidentSystem.Instance)foreach(var incident in CityRoadIncidentSystem.Instance.ActiveIncidents)
        {
            string id=incident.Id;var row=DispatchRow("Road "+id,156);
            LandscapeUI.Text("Text",row,"ROAD RESPONSE · "+id+"\nSelect an on-foot officer to secure the site. Recovery truck: £450 hire once + £75 dispatch; physical arrival and crew coverage required.",16,12,620,122,18,LandscapeUI.White,true);
            string anchorSuffix=id==Career.PoliceTutorialRoadId?"":":"+id;
            Tag(LandscapeUI.Button("SecureRoad",row,"ASSIGN ROAD TEAM",666,18,260,50),"police.roadAssign"+anchorSuffix).onClick.AddListener(()=>{CityRoadIncidentSystem.Instance.TryAssignOfficers(id,AgentSelectionManager.instance.SelectedAgents);CloseDispatch();});
            var tow=Tag(LandscapeUI.Button("Recovery",row,"DISPATCH RECOVERY",666,82,260,50,"green"),(PoliceRecoveryVehicle.Instance?"police.recoveryDispatch":"police.recoveryHire")+anchorSuffix);
            tow.onClick.AddListener(()=>{CityRoadIncidentSystem.Instance.TryDispatchTow(id);CloseDispatch();});
        }
        if(PoliceRecoveryVehicle.Instance)
        {
            var row=DispatchRow("RecoveryControl",118);LandscapeUI.Text("Text",row,"RECOVERY TRUCK\n"+PoliceRecoveryVehicle.Instance.Status,16,10,620,94,18,LandscapeUI.White,true);
            Tag(LandscapeUI.Button("SelectRecovery",row,"DRIVE RECOVERY",666,24,260,54),"police.recoverySelect").onClick.AddListener(()=>{PoliceRecoveryVehicle.Instance.Select(true);CloseDispatch();});
        }
        var help=DispatchRow("Guide",100);LandscapeUI.Text("Text",help,"POLICE FIELD GUIDE\nReplay controls and real station/dispatch tasks.",16,10,620,80,19,LandscapeUI.White,true);
        Tag(LandscapeUI.Button("Replay",help,"REPLAY GUIDE",666,22,260,54),"police.replay").onClick.AddListener(()=>{CloseDispatch();GuidedCityTutorial.Replay(true);});
    }
    RectTransform DispatchRow(string name,float height){var row=LandscapeUI.Panel(name,callRows,0,0,944,height,true);LandscapeUI.LayoutSize(row.gameObject,944,height);return row.rectTransform;}
    static Button Tag(Button button,string id){TutorialAnchor.Tag(button,id);return button;}
    public void CloseDispatch(){if(sheet)sheet.SetActive(false);}
}
